using System;
using System.Collections.Generic;
using System.Data;
using Oracle.ManagedDataAccess.Client;
using SMKC.eParticipation.Api.Models;

namespace SMKC.eParticipation.Api.Repositories
{
    public sealed class EpProgrammeRepository : IEpProgrammeRepository
    {
        private readonly OracleEpConnectionFactory _connectionFactory;

        public EpProgrammeRepository(OracleEpConnectionFactory connectionFactory)
        {
            _connectionFactory = connectionFactory;
        }

        public IReadOnlyList<ProgrammeResponse> GetProgrammes()
        {
            var items = new List<ProgrammeResponse>();
            using (var connection = _connectionFactory.Create())
            using (var command = connection.CreateCommand())
            {
                command.CommandText = @"
SELECT PROGRAMME_ID, PROGRAMME_CODE, NAME_EN, NAME_MR, STATUS,
       REGISTRATION_ENABLED, REGISTRATION_STARTS_AT, REGISTRATION_ENDS_AT
  FROM WCWC.EP_PROGRAMME
 WHERE IS_ACTIVE = 1
 ORDER BY PROGRAMME_ID";
                connection.Open();
                using (var reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        items.Add(MapProgramme(reader));
                    }
                }
            }

            return items;
        }

        public ProgrammeResponse GetProgramme(string programmeCode)
        {
            using (var connection = _connectionFactory.Create())
            using (var command = connection.CreateCommand())
            {
                command.CommandText = @"
SELECT PROGRAMME_ID, PROGRAMME_CODE, NAME_EN, NAME_MR, STATUS,
       REGISTRATION_ENABLED, REGISTRATION_STARTS_AT, REGISTRATION_ENDS_AT
  FROM WCWC.EP_PROGRAMME
 WHERE PROGRAMME_CODE = :programmeCode
   AND IS_ACTIVE = 1";
                command.BindByName = true;
                command.Parameters.Add("programmeCode", OracleDbType.Varchar2).Value =
                    programmeCode;
                connection.Open();
                using (var reader = command.ExecuteReader())
                {
                    return reader.Read() ? MapProgramme(reader) : null;
                }
            }
        }

        public IReadOnlyList<CourseResponse> GetCourses(string programmeCode)
        {
            var items = new List<CourseResponse>();
            using (var connection = _connectionFactory.Create())
            using (var command = connection.CreateCommand())
            {
                command.CommandText = @"
SELECT c.COURSE_ID, c.SLUG, c.NAME_MR, c.NAME_EN,
       cap.LISTED_CAPACITY, cap.APPROVED_APPLICATION_LIMIT,
       cap.RECEIVED_COUNT, cap.ACCEPTED_COUNT, cap.UNDER_REVIEW_COUNT,
       cap.REJECTED_COUNT, cap.PERMANENTLY_CLOSED
  FROM WCWC.EP_COURSE c
  JOIN WCWC.EP_PROGRAMME p ON p.PROGRAMME_ID = c.PROGRAMME_ID
  JOIN WCWC.EP_COURSE_CAPACITY cap ON cap.COURSE_ID = c.COURSE_ID
 WHERE p.PROGRAMME_CODE = :programmeCode
   AND c.IS_ACTIVE = 1
 ORDER BY c.DISPLAY_ORDER, c.COURSE_ID";
                command.BindByName = true;
                command.Parameters.Add("programmeCode", OracleDbType.Varchar2).Value =
                    programmeCode;
                connection.Open();
                using (var reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        items.Add(MapCourse(reader));
                    }
                }
            }

            return items;
        }

        public CourseResponse GetCourse(string slug)
        {
            using (var connection = _connectionFactory.Create())
            using (var command = connection.CreateCommand())
            {
                command.CommandText = @"
SELECT c.COURSE_ID, c.SLUG, c.NAME_MR, c.NAME_EN,
       cap.LISTED_CAPACITY, cap.APPROVED_APPLICATION_LIMIT,
       cap.RECEIVED_COUNT, cap.ACCEPTED_COUNT, cap.UNDER_REVIEW_COUNT,
       cap.REJECTED_COUNT, cap.PERMANENTLY_CLOSED
  FROM WCWC.EP_COURSE c
  JOIN WCWC.EP_COURSE_CAPACITY cap ON cap.COURSE_ID = c.COURSE_ID
 WHERE c.SLUG = :slug
   AND c.IS_ACTIVE = 1";
                command.BindByName = true;
                command.Parameters.Add("slug", OracleDbType.Varchar2).Value = slug;
                connection.Open();
                using (var reader = command.ExecuteReader())
                {
                    return reader.Read() ? MapCourse(reader) : null;
                }
            }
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

        private static ProgrammeResponse MapProgramme(OracleDataReader reader)
        {
            var starts = reader["REGISTRATION_STARTS_AT"] == DBNull.Value
                ? (DateTimeOffset?)null
                : new DateTimeOffset(Convert.ToDateTime(reader["REGISTRATION_STARTS_AT"]));
            var ends = reader["REGISTRATION_ENDS_AT"] == DBNull.Value
                ? (DateTimeOffset?)null
                : new DateTimeOffset(Convert.ToDateTime(reader["REGISTRATION_ENDS_AT"]));

            return new ProgrammeResponse
            {
                ProgrammeId = Convert.ToInt32(reader["PROGRAMME_ID"]),
                ProgrammeCode = Convert.ToString(reader["PROGRAMME_CODE"]),
                NameEn = Convert.ToString(reader["NAME_EN"]),
                NameMr = Convert.ToString(reader["NAME_MR"]),
                Status = Convert.ToString(reader["STATUS"]),
                RegistrationEnabled = Convert.ToInt32(reader["REGISTRATION_ENABLED"]) == 1,
                RegistrationStartsAt = starts,
                RegistrationEndsAt = ends
            };
        }

        private static CourseResponse MapCourse(OracleDataReader reader)
        {
            var listed = Convert.ToInt32(reader["LISTED_CAPACITY"]);
            var limit = Convert.ToInt32(reader["APPROVED_APPLICATION_LIMIT"]);
            var received = Convert.ToInt32(reader["RECEIVED_COUNT"]);
            var permanentlyClosed =
                Convert.ToInt32(reader["PERMANENTLY_CLOSED"]) == 1;

            return new CourseResponse
            {
                CourseId = Convert.ToInt32(reader["COURSE_ID"]),
                Slug = Convert.ToString(reader["SLUG"]),
                NameMr = Convert.ToString(reader["NAME_MR"]),
                NameEn = Convert.ToString(reader["NAME_EN"]),
                ListedCapacity = listed,
                ApprovedApplicationLimit = limit,
                ReceivedCount = received,
                AcceptedCount = Convert.ToInt32(reader["ACCEPTED_COUNT"]),
                UnderReviewCount = Convert.ToInt32(reader["UNDER_REVIEW_COUNT"]),
                RejectedCount = Convert.ToInt32(reader["REJECTED_COUNT"]),
                PermanentlyClosed = permanentlyClosed,
                RegistrationAvailable =
                    !permanentlyClosed && received < limit
            };
        }
    }
}
