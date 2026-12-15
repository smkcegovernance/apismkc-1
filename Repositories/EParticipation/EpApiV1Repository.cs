using System;
using System.Collections.Generic;
using System.Text;
using Oracle.ManagedDataAccess.Client;
using SmkcApi.EParticipation.Models;

namespace SmkcApi.EParticipation.Repositories
{
    public sealed class EpApiV1Repository : IEpApiV1Repository
    {
        private readonly OracleEpConnectionFactory _connectionFactory;

        public EpApiV1Repository(OracleEpConnectionFactory connectionFactory)
        {
            _connectionFactory = connectionFactory;
        }

        public bool IsDatabaseHealthy()
        {
            using (var connection = _connectionFactory.Create())
            using (var command = connection.CreateCommand())
            {
                command.CommandText = "SELECT 1 FROM DUAL";
                connection.Open();
                return Convert.ToInt32(command.ExecuteScalar()) == 1;
            }
        }

        public ApiV1ContactDto GetContact()
        {
            using (var connection = _connectionFactory.Create())
            {
                connection.Open();
                ApiV1ContactDto contact;
                using (var command = connection.CreateCommand())
                {
                    command.CommandText = @"
SELECT d.DEPARTMENT_CODE,
       d.NAME_MR,
       d.NAME_EN
  FROM WCWC.EP_DEPARTMENT d
 WHERE d.DEPARTMENT_CODE='WCD'
   AND d.IS_ACTIVE=1";
                    using (var reader = command.ExecuteReader())
                    {
                        if (!reader.Read())
                        {
                            return null;
                        }

                        contact = new ApiV1ContactDto
                        {
                            DepartmentCode = Convert.ToString(reader["DEPARTMENT_CODE"]),
                            DepartmentNameMr = Convert.ToString(reader["NAME_MR"]),
                            DepartmentNameEn = Convert.ToString(reader["NAME_EN"]),
                            DetailsConfirmed = false
                        };
                    }
                }

                using (var command = connection.CreateCommand())
                {
                    command.CommandText = @"
SELECT CONFIG_KEY, TO_CHAR(SUBSTR(CONFIG_VALUE, 1, 4000)) CONFIG_VALUE
  FROM WCWC.EP_POLICY_CONFIG
 WHERE IS_ACTIVE = 1
   AND CONFIG_KEY IN (
     'contact.officeAddressMr',
     'contact.officeAddressMrBase64',
     'contact.officeAddressEn',
     'contact.phone',
     'contact.email',
     'contact.helpdeskHours')";
                    using (var reader = command.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            var key = Convert.ToString(reader["CONFIG_KEY"]);
                            var value = Convert.ToString(reader["CONFIG_VALUE"]);
                            if (key == "contact.officeAddressMrBase64")
                            {
                                contact.OfficeAddressMr =
                                    Encoding.UTF8.GetString(Convert.FromBase64String(value));
                            }
                            if (key == "contact.officeAddressEn") contact.OfficeAddressEn = value;
                            if (key == "contact.phone") contact.Phone = value;
                            if (key == "contact.email") contact.Email = value;
                            if (key == "contact.helpdeskHours") contact.HelpdeskHours = value;
                        }
                    }
                }

                contact.DetailsConfirmed =
                    !string.IsNullOrWhiteSpace(contact.OfficeAddressMr) &&
                    !string.IsNullOrWhiteSpace(contact.OfficeAddressEn) &&
                    !string.IsNullOrWhiteSpace(contact.Phone) &&
                    !string.IsNullOrWhiteSpace(contact.Email) &&
                    !string.IsNullOrWhiteSpace(contact.HelpdeskHours);
                return contact;
            }
        }

        public IList<ApiV1ProgrammeDto> GetProgrammes()
        {
            var result = new List<ApiV1ProgrammeDto>();
            using (var connection = _connectionFactory.Create())
            using (var command = connection.CreateCommand())
            {
                command.CommandText = @"
SELECT p.PROGRAMME_CODE,
       d.DEPARTMENT_CODE,
       p.SLUG,
       p.PROGRAMME_TYPE,
       p.NAME_MR,
       p.NAME_EN,
       p.REGISTRATION_ENABLED,
       p.STATUS,
       p.IS_ACTIVE
  FROM WCWC.EP_PROGRAMME p
  JOIN WCWC.EP_DEPARTMENT d ON d.DEPARTMENT_ID = p.DEPARTMENT_ID
 WHERE p.IS_ACTIVE = 1
   AND p.PARENT_PROGRAMME_ID IS NULL
 ORDER BY p.PROGRAMME_ID";
                connection.Open();
                using (var reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        result.Add(MapProgramme(reader));
                    }
                }
            }

            return result;
        }

        public ApiV1ProgrammeSummaryDto GetProgramme(string programmeCode)
        {
            using (var connection = _connectionFactory.Create())
            using (var command = connection.CreateCommand())
            {
                command.BindByName = true;
                command.CommandText = @"
SELECT p.PROGRAMME_CODE,
       d.DEPARTMENT_CODE,
       p.SLUG,
       p.PROGRAMME_TYPE,
       p.NAME_MR,
       p.NAME_EN,
       p.REGISTRATION_ENABLED,
       p.STATUS,
       p.IS_ACTIVE,
       COUNT(child.PROGRAMME_ID) COURSE_COUNT,
       COALESCE(SUM(child.LISTED_CAPACITY), 0) TOTAL_CAPACITY
  FROM WCWC.EP_PROGRAMME p
  JOIN WCWC.EP_DEPARTMENT d ON d.DEPARTMENT_ID = p.DEPARTMENT_ID
  LEFT JOIN WCWC.EP_PROGRAMME child
    ON child.PARENT_PROGRAMME_ID = p.PROGRAMME_ID
   AND child.IS_ACTIVE = 1
 WHERE p.PROGRAMME_CODE = :programmeCode
   AND p.PARENT_PROGRAMME_ID IS NULL
   AND p.IS_ACTIVE = 1
 GROUP BY p.PROGRAMME_CODE, d.DEPARTMENT_CODE, p.SLUG, p.PROGRAMME_TYPE,
          p.NAME_MR, p.NAME_EN, p.REGISTRATION_ENABLED, p.STATUS, p.IS_ACTIVE";
                command.Parameters.Add("programmeCode", OracleDbType.Varchar2).Value =
                    programmeCode;
                connection.Open();
                using (var reader = command.ExecuteReader())
                {
                    if (!reader.Read())
                    {
                        return null;
                    }

                    return new ApiV1ProgrammeSummaryDto
                    {
                        Programme = MapProgramme(reader),
                        CourseCount = Convert.ToInt32(reader["COURSE_COUNT"]),
                        TotalListedSeatCapacity = Convert.ToInt32(reader["TOTAL_CAPACITY"])
                    };
                }
            }
        }

        public IList<ApiV1CourseSummaryDto> GetProgrammeCourses(string programmeCode)
        {
            var result = new List<ApiV1CourseSummaryDto>();
            using (var connection = _connectionFactory.Create())
            using (var command = connection.CreateCommand())
            {
                command.BindByName = true;
                command.CommandText = @"
SELECT c.COURSE_ID,
       child.COURSE_CODE,
       p.PROGRAMME_CODE,
       child.SR_NO,
       child.SLUG,
       child.NAME_EN AS COURSE_NAME,
       child.NAME_MR AS COURSE_LABEL_MR,
       child.DURATION_ORIGINAL,
       child.DURATION_DAYS,
       c.DURATION_MR,
       c.DURATION_EN,
       child.LISTED_CAPACITY,
       child.APPROVED_APPLICATION_LIMIT,
       child.QUALIFICATION_BLOCK,
       child.IS_ACTIVE
  FROM WCWC.EP_PROGRAMME p
  JOIN WCWC.EP_PROGRAMME child ON child.PARENT_PROGRAMME_ID = p.PROGRAMME_ID
  JOIN WCWC.EP_COURSE c ON c.PROGRAMME_ID = p.PROGRAMME_ID
                       AND c.COURSE_CODE = child.COURSE_CODE
 WHERE p.PROGRAMME_CODE = :programmeCode
   AND p.PARENT_PROGRAMME_ID IS NULL
   AND child.IS_ACTIVE = 1
 ORDER BY child.SR_NO";
                command.Parameters.Add("programmeCode", OracleDbType.Varchar2).Value =
                    programmeCode;
                connection.Open();
                using (var reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        result.Add(MapCourse(reader));
                    }
                }
            }

            return result;
        }

        public ApiV1CourseDetailDto GetCourseDetail(string slug)
        {
            var detail = new ApiV1CourseDetailDto();
            using (var connection = _connectionFactory.Create())
            {
                connection.Open();
                using (var command = connection.CreateCommand())
                {
                    command.BindByName = true;
                    command.CommandText = @"
SELECT c.COURSE_ID,
       child.COURSE_CODE,
       p.PROGRAMME_CODE,
       child.SR_NO,
       child.SLUG,
       child.NAME_EN AS COURSE_NAME,
       child.NAME_MR AS COURSE_LABEL_MR,
       child.DURATION_ORIGINAL,
       child.DURATION_DAYS,
       c.DURATION_MR,
       c.DURATION_EN,
       child.LISTED_CAPACITY,
       child.APPROVED_APPLICATION_LIMIT,
       child.QUALIFICATION_BLOCK,
       child.IS_ACTIVE
  FROM WCWC.EP_PROGRAMME p
  JOIN WCWC.EP_PROGRAMME child ON child.PARENT_PROGRAMME_ID = p.PROGRAMME_ID
  JOIN WCWC.EP_COURSE c ON c.PROGRAMME_ID = p.PROGRAMME_ID
                       AND c.COURSE_CODE = child.COURSE_CODE
 WHERE child.SLUG = :slug
   AND child.IS_ACTIVE = 1";
                    command.Parameters.Add("slug", OracleDbType.Varchar2).Value = slug;
                    using (var reader = command.ExecuteReader())
                    {
                        if (!reader.Read())
                        {
                            return null;
                        }

                        detail.Course = MapCourse(reader);
                    }
                }

                LoadCriteria(connection, detail.Course.CourseId, detail.Criteria);
                LoadDocumentRequirements(
                    connection,
                    detail.Course.CourseId,
                    detail.DocumentRequirements);
            }

            return detail;
        }

        public ApiV1CourseAvailabilityDto GetCourseAvailability(string slug)
        {
            using (var connection = _connectionFactory.Create())
            using (var command = connection.CreateCommand())
            {
                command.BindByName = true;
                command.CommandText = @"
SELECT c.SLUG,
       p.REGISTRATION_ENABLED,
       p.STATUS,
       cap.RECEIVED_COUNT,
       cap.APPROVED_APPLICATION_LIMIT,
       cap.PERMANENTLY_CLOSED
  FROM WCWC.EP_COURSE c
  JOIN WCWC.EP_PROGRAMME p ON p.PROGRAMME_ID = c.PROGRAMME_ID
  JOIN WCWC.EP_COURSE_CAPACITY cap ON cap.COURSE_ID = c.COURSE_ID
 WHERE c.SLUG = :slug
   AND c.IS_ACTIVE = 1";
                command.Parameters.Add("slug", OracleDbType.Varchar2).Value = slug;
                connection.Open();
                using (var reader = command.ExecuteReader())
                {
                    if (!reader.Read())
                    {
                        return null;
                    }

                    var registrationOpen =
                        Convert.ToInt32(reader["REGISTRATION_ENABLED"]) == 1;
                    var capacityClosed =
                        Convert.ToInt32(reader["PERMANENTLY_CLOSED"]) == 1
                        || Convert.ToInt32(reader["RECEIVED_COUNT"])
                            >= Convert.ToInt32(reader["APPROVED_APPLICATION_LIMIT"]);

                    return new ApiV1CourseAvailabilityDto
                    {
                        CourseSlug = Convert.ToString(reader["SLUG"]),
                        IsOpen = registrationOpen && !capacityClosed,
                        ReasonCode = !registrationOpen
                            ? "NOT_YET_OPEN"
                            : capacityClosed
                                ? "CAPACITY_EXHAUSTED"
                                : "OPEN"
                    };
                }
            }
        }

        private static void LoadCriteria(
            OracleConnection connection,
            int courseId,
            IList<ApiV1CourseCriterionDto> target)
        {
            using (var command = connection.CreateCommand())
            {
                command.BindByName = true;
                command.CommandText = @"
SELECT CRITERION_CODE, COURSE_ID, SEQUENCE_NO, ENTRY_TYPE,
       REQUIREMENT_CLASS, MARATHI_KEYWORD, RAW_LINE_MR, TEXT_MR,
       CRITERION_TEXT_EN, EN_REVIEW_STATUS
  FROM WCWC.EP_ELIGIBILITY_CRITERION
 WHERE COURSE_ID = :courseId
   AND IS_ACTIVE = 1
 ORDER BY SEQUENCE_NO, CRITERION_ID";
                command.Parameters.Add("courseId", OracleDbType.Int32).Value = courseId;
                using (var reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        target.Add(new ApiV1CourseCriterionDto
                        {
                            CriterionId = Convert.ToString(reader["CRITERION_CODE"]),
                            CourseId = Convert.ToInt32(reader["COURSE_ID"]),
                            DisplayOrder = Convert.ToInt32(reader["SEQUENCE_NO"]),
                            EntryType = Convert.ToString(reader["ENTRY_TYPE"]),
                            RequirementClass = Convert.ToString(reader["REQUIREMENT_CLASS"]),
                            MarathiKeyword = Convert.ToString(reader["MARATHI_KEYWORD"]),
                            RawLineMr = Convert.ToString(reader["RAW_LINE_MR"]),
                            CriterionTextMr = Convert.ToString(reader["TEXT_MR"]),
                            CriterionTextEn = Convert.ToString(reader["CRITERION_TEXT_EN"]),
                            EnReviewStatus = Convert.ToString(reader["EN_REVIEW_STATUS"])
                        });
                    }
                }
            }
        }

        private static void LoadDocumentRequirements(
            OracleConnection connection,
            int courseId,
            IList<ApiV1DocumentRequirementDto> target)
        {
            using (var command = connection.CreateCommand())
            {
                command.BindByName = true;
                command.CommandText = @"
SELECT REQUIREMENT_ID_CODE, COURSE_ID, REQUIREMENT_CODE, CATEGORY,
       REQUIREMENT_STATUS, NAME_MR, NAME_EN, DESCRIPTION_MR,
       DESCRIPTION_EN, DISPLAY_ORDER
  FROM WCWC.EP_DOCUMENT_REQUIREMENT
 WHERE COURSE_ID = :courseId
   AND IS_ACTIVE = 1
 ORDER BY DISPLAY_ORDER, DOCUMENT_REQUIREMENT_ID";
                command.Parameters.Add("courseId", OracleDbType.Int32).Value = courseId;
                using (var reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        target.Add(new ApiV1DocumentRequirementDto
                        {
                            DocRequirementId = Convert.ToString(reader["REQUIREMENT_ID_CODE"]),
                            CourseId = Convert.ToInt32(reader["COURSE_ID"]),
                            DocumentCode = Convert.ToString(reader["REQUIREMENT_CODE"]),
                            Category = Convert.ToString(reader["CATEGORY"]),
                            RequirementStatus = Convert.ToString(reader["REQUIREMENT_STATUS"]),
                            TitleMr = Convert.ToString(reader["NAME_MR"]),
                            TitleEn = Convert.ToString(reader["NAME_EN"]),
                            DescriptionMr = Convert.ToString(reader["DESCRIPTION_MR"]),
                            DescriptionEn = Convert.ToString(reader["DESCRIPTION_EN"]),
                            DisplayOrder = Convert.ToInt32(reader["DISPLAY_ORDER"])
                        });
                    }
                }
            }
        }

        private static ApiV1ProgrammeDto MapProgramme(OracleDataReader reader)
        {
            return new ApiV1ProgrammeDto
            {
                ProgrammeCode = Convert.ToString(reader["PROGRAMME_CODE"]),
                DepartmentCode = Convert.ToString(reader["DEPARTMENT_CODE"]),
                Slug = Convert.ToString(reader["SLUG"]),
                ProgrammeType = Convert.ToString(reader["PROGRAMME_TYPE"]),
                NameMr = Convert.ToString(reader["NAME_MR"]),
                NameEn = Convert.ToString(reader["NAME_EN"]),
                RegistrationOpen = Convert.ToInt32(reader["REGISTRATION_ENABLED"]) == 1,
                RegistrationStatus = Convert.ToInt32(reader["REGISTRATION_ENABLED"]) == 1
                    ? "OPEN"
                    : "NOT_YET_OPEN",
                IsActive = Convert.ToInt32(reader["IS_ACTIVE"]) == 1
            };
        }

        private static ApiV1CourseSummaryDto MapCourse(OracleDataReader reader)
        {
            return new ApiV1CourseSummaryDto
            {
                CourseId = Convert.ToInt32(reader["COURSE_ID"]),
                CourseCode = Convert.ToString(reader["COURSE_CODE"]),
                ProgrammeCode = Convert.ToString(reader["PROGRAMME_CODE"]),
                SrNo = Convert.ToInt32(reader["SR_NO"]),
                Slug = Convert.ToString(reader["SLUG"]),
                CourseName = Convert.ToString(reader["COURSE_NAME"]),
                CourseLabelMr = Convert.ToString(reader["COURSE_LABEL_MR"]),
                DurationOriginal = Convert.ToString(reader["DURATION_ORIGINAL"]),
                DurationDays = Convert.ToInt32(reader["DURATION_DAYS"]),
                DurationMr = Convert.ToString(reader["DURATION_MR"]),
                DurationEn = Convert.ToString(reader["DURATION_EN"]),
                ListedSeatCapacity = Convert.ToInt32(reader["LISTED_CAPACITY"]),
                ApplicationLimit = Convert.ToInt32(reader["APPROVED_APPLICATION_LIMIT"]),
                QualificationBlock = reader["QUALIFICATION_BLOCK"] == DBNull.Value
                    ? null
                    : Convert.ToString(reader["QUALIFICATION_BLOCK"]),
                IsActive = Convert.ToInt32(reader["IS_ACTIVE"]) == 1
            };
        }
    }
}

