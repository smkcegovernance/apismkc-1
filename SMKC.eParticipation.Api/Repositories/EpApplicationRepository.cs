using System;
using System.Data;
using System.Linq;
using Oracle.ManagedDataAccess.Client;
using SMKC.eParticipation.Api.Models;

namespace SMKC.eParticipation.Api.Repositories
{
    public sealed class EpApplicationRepository : IEpApplicationRepository
    {
        private readonly OracleEpConnectionFactory _connectionFactory;

        public EpApplicationRepository(OracleEpConnectionFactory connectionFactory)
        {
            _connectionFactory = connectionFactory;
        }

        public ApplicationAcknowledgement Submit(
            string idempotencyKey,
            string requestHash,
            CreateApplicationRequest request)
        {
            using (var connection = _connectionFactory.Create())
            {
                connection.Open();
                using (var transaction = connection.BeginTransaction())
                {
                    try
                    {
                        var existing = FindIdempotency(
                            connection, transaction, idempotencyKey);
                        if (existing != null)
                        {
                            if (!string.Equals(existing.RequestHash,
                                requestHash, StringComparison.OrdinalIgnoreCase))
                            {
                                throw new EpConflictException(
                                    "The Idempotency-Key was already used with different data");
                            }

                            if (existing.Status == "COMPLETED")
                            {
                                transaction.Commit();
                                return new ApplicationAcknowledgement
                                {
                                    ApplicationId = existing.ApplicationId,
                                    ApplicationNumber = existing.ApplicationNumber,
                                    Status = "SUBMITTED",
                                    SubmittedAt = DateTimeOffset.UtcNow,
                                    Replayed = true
                                };
                            }

                            throw new EpConflictException(
                                "The application for this Idempotency-Key is already in progress");
                        }

                        ReserveIdempotency(
                            connection, transaction, idempotencyKey, requestHash);

                        CourseCapacityRow capacity =
                            LockCourseCapacity(
                                connection,
                                transaction,
                                request.ProgrammeCode,
                                request.CourseSlug);

                        if (!capacity.RegistrationEnabled)
                        {
                            throw new EpValidationException(
                                "Registration for this programme is not yet open");
                        }

                        if (capacity.PermanentlyClosed ||
                            capacity.ReceivedCount >= capacity.ApprovedLimit)
                        {
                            throw new EpConflictException(
                                "The course capacity is permanently closed");
                        }

                        var applicationId = InsertApplication(
                            connection, transaction, capacity);
                        var applicationNumber =
                            CreateApplicationNumber(
                                request.ProgrammeCode,
                                request.CourseSlug,
                                applicationId);

                        UpdateApplicationNumber(
                            connection, transaction,
                            applicationId, applicationNumber);

                        InsertApplicant(
                            connection, transaction,
                            applicationId, request.Applicant);

                        if (request.EligibilityResponses != null)
                        {
                            foreach (var response in request.EligibilityResponses)
                            {
                                InsertEligibilityResponse(
                                    connection, transaction,
                                    applicationId, response);
                            }
                        }

                        if (request.Declarations != null)
                        {
                            foreach (var declaration in request.Declarations)
                            {
                                if (!declaration.Accepted)
                                {
                                    throw new EpValidationException(
                                        "All required declarations must be accepted");
                                }

                                InsertDeclaration(
                                    connection, transaction,
                                    applicationId, declaration);
                            }
                        }

                        InsertStatusHistory(
                            connection, transaction,
                            applicationId);

                        InsertScrutiny(
                            connection, transaction,
                            applicationId);

                        UpdateCapacity(
                            connection, transaction,
                            capacity.CourseId,
                            capacity.ReceivedCount + 1);

                        InsertAudit(
                            connection, transaction,
                            applicationId,
                            "APPLICATION_SUBMITTED",
                            "CITIZEN",
                            null);

                        CompleteIdempotency(
                            connection, transaction,
                            idempotencyKey,
                            applicationId,
                            applicationNumber);

                        transaction.Commit();

                        return new ApplicationAcknowledgement
                        {
                            ApplicationId = applicationId,
                            ApplicationNumber = applicationNumber,
                            Status = "SUBMITTED",
                            SubmittedAt = DateTimeOffset.UtcNow,
                            Replayed = false
                        };
                    }
                    catch
                    {
                        transaction.Rollback();
                        throw;
                    }
                }
            }
        }

        private sealed class IdempotencyRow
        {
            public string RequestHash { get; set; }
            public string Status { get; set; }
            public int ApplicationId { get; set; }
            public string ApplicationNumber { get; set; }
        }

        private sealed class CourseCapacityRow
        {
            public int ProgrammeId { get; set; }
            public int CourseId { get; set; }
            public int ReceivedCount { get; set; }
            public int ApprovedLimit { get; set; }
            public bool RegistrationEnabled { get; set; }
            public bool PermanentlyClosed { get; set; }
        }

        private static IdempotencyRow FindIdempotency(
            OracleConnection connection,
            OracleTransaction transaction,
            string key)
        {
            using (var command = connection.CreateCommand())
            {
                command.Transaction = transaction;
                command.BindByName = true;
                command.CommandText = @"
SELECT REQUEST_HASH, STATUS, APPLICATION_ID, APPLICATION_NUMBER
  FROM WCWC.EP_IDEMPOTENCY
 WHERE IDEMPOTENCY_KEY = :key
   FOR UPDATE";
                command.Parameters.Add("key", OracleDbType.Varchar2).Value = key;
                using (var reader = command.ExecuteReader())
                {
                    if (!reader.Read())
                    {
                        return null;
                    }

                    return new IdempotencyRow
                    {
                        RequestHash = Convert.ToString(reader["REQUEST_HASH"]),
                        Status = Convert.ToString(reader["STATUS"]),
                        ApplicationId =
                            reader["APPLICATION_ID"] == DBNull.Value
                                ? 0
                                : Convert.ToInt32(reader["APPLICATION_ID"]),
                        ApplicationNumber =
                            reader["APPLICATION_NUMBER"] == DBNull.Value
                                ? null
                                : Convert.ToString(reader["APPLICATION_NUMBER"])
                    };
                }
            }
        }

        private static void ReserveIdempotency(
            OracleConnection connection,
            OracleTransaction transaction,
            string key,
            string requestHash)
        {
            using (var command = connection.CreateCommand())
            {
                command.Transaction = transaction;
                command.BindByName = true;
                command.CommandText = @"
INSERT INTO WCWC.EP_IDEMPOTENCY
 (IDEMPOTENCY_KEY, STATUS, REQUEST_HASH, EXPIRES_AT)
VALUES
 (:key, 'IN_PROGRESS', :requestHash,
  SYSTIMESTAMP + INTERVAL '1' DAY)";
                command.Parameters.Add("key", OracleDbType.Varchar2).Value = key;
                command.Parameters.Add("requestHash", OracleDbType.Varchar2).Value =
                    requestHash;
                command.ExecuteNonQuery();
            }
        }

        private static CourseCapacityRow LockCourseCapacity(
            OracleConnection connection,
            OracleTransaction transaction,
            string programmeCode,
            string courseSlug)
        {
            using (var command = connection.CreateCommand())
            {
                command.Transaction = transaction;
                command.BindByName = true;
                command.CommandText = @"
SELECT p.PROGRAMME_ID,
       c.COURSE_ID,
       p.REGISTRATION_ENABLED,
       cap.APPROVED_APPLICATION_LIMIT,
       cap.RECEIVED_COUNT,
       cap.PERMANENTLY_CLOSED
  FROM WCWC.EP_PROGRAMME p
  JOIN WCWC.EP_COURSE c ON c.PROGRAMME_ID = p.PROGRAMME_ID
  JOIN WCWC.EP_COURSE_CAPACITY cap ON cap.COURSE_ID = c.COURSE_ID
 WHERE p.PROGRAMME_CODE = :programmeCode
   AND c.SLUG = :courseSlug
   AND p.IS_ACTIVE = 1
   AND c.IS_ACTIVE = 1
   FOR UPDATE OF cap.COURSE_ID";
                command.Parameters.Add("programmeCode", OracleDbType.Varchar2).Value =
                    programmeCode.Trim().ToUpperInvariant();
                command.Parameters.Add("courseSlug", OracleDbType.Varchar2).Value =
                    courseSlug.Trim().ToLowerInvariant();

                using (var reader = command.ExecuteReader())
                {
                    if (!reader.Read())
                    {
                        throw new EpNotFoundException(
                            "The programme or course was not found");
                    }

                    return new CourseCapacityRow
                    {
                        ProgrammeId = Convert.ToInt32(reader["PROGRAMME_ID"]),
                        CourseId = Convert.ToInt32(reader["COURSE_ID"]),
                        RegistrationEnabled =
                            Convert.ToInt32(reader["REGISTRATION_ENABLED"]) == 1,
                        ApprovedLimit =
                            Convert.ToInt32(reader["APPROVED_APPLICATION_LIMIT"]),
                        ReceivedCount =
                            Convert.ToInt32(reader["RECEIVED_COUNT"]),
                        PermanentlyClosed =
                            Convert.ToInt32(reader["PERMANENTLY_CLOSED"]) == 1
                    };
                }
            }
        }

        private static int InsertApplication(
            OracleConnection connection,
            OracleTransaction transaction,
            CourseCapacityRow capacity)
        {
            using (var command = connection.CreateCommand())
            {
                command.Transaction = transaction;
                command.BindByName = true;
                command.CommandText = @"
INSERT INTO WCWC.EP_APPLICATION
 (PROGRAMME_ID, COURSE_ID, APPLICATION_NUMBER, STATUS)
VALUES
 (:programmeId, :courseId, 'PENDING', 'SUBMITTED')
RETURNING APPLICATION_ID INTO :applicationId";
                command.Parameters.Add("programmeId", OracleDbType.Int32).Value =
                    capacity.ProgrammeId;
                command.Parameters.Add("courseId", OracleDbType.Int32).Value =
                    capacity.CourseId;
                var applicationId = command.Parameters.Add(
                    "applicationId", OracleDbType.Int32);
                applicationId.Direction = ParameterDirection.Output;
                command.ExecuteNonQuery();
                return Convert.ToInt32(applicationId.Value);
            }
        }

        private static string CreateApplicationNumber(
            string programmeCode,
            string courseSlug,
            int applicationId)
        {
            var safeCourse = new string(
                (courseSlug ?? "COURSE").ToUpperInvariant()
                    .Where(c => char.IsLetterOrDigit(c))
                    .ToArray());
            if (safeCourse.Length > 30)
            {
                safeCourse = safeCourse.Substring(0, 30);
            }

            return string.Format(
                "{0}-{1}-{2:D6}",
                programmeCode.Trim().ToUpperInvariant(),
                DateTime.UtcNow.Year,
                applicationId);
        }

        private static void UpdateApplicationNumber(
            OracleConnection connection,
            OracleTransaction transaction,
            int applicationId,
            string applicationNumber)
        {
            using (var command = connection.CreateCommand())
            {
                command.Transaction = transaction;
                command.BindByName = true;
                command.CommandText = @"
UPDATE WCWC.EP_APPLICATION
   SET APPLICATION_NUMBER = :applicationNumber
 WHERE APPLICATION_ID = :applicationId";
                command.Parameters.Add("applicationNumber", OracleDbType.Varchar2).Value =
                    applicationNumber;
                command.Parameters.Add("applicationId", OracleDbType.Int32).Value =
                    applicationId;
                command.ExecuteNonQuery();
            }
        }

        private static void InsertApplicant(
            OracleConnection connection,
            OracleTransaction transaction,
            int applicationId,
            ApplicantSubmission applicant)
        {
            using (var command = connection.CreateCommand())
            {
                command.Transaction = transaction;
                command.BindByName = true;
                command.CommandText = @"
INSERT INTO WCWC.EP_APPLICANT
 (APPLICATION_ID, FULL_NAME, FULL_NAME_MR, MOBILE_NUMBER, EMAIL,
  ADDRESS, DOB, GENDER)
VALUES
 (:applicationId, :fullName, :fullNameMr, :mobile, :email,
  :address, :dob, :gender)";
                command.Parameters.Add("applicationId", OracleDbType.Int32).Value =
                    applicationId;
                command.Parameters.Add("fullName", OracleDbType.Varchar2).Value =
                    DbValue(applicant.FullName);
                command.Parameters.Add("fullNameMr", OracleDbType.NVarchar2).Value =
                    DbValue(applicant.FullNameMr);
                command.Parameters.Add("mobile", OracleDbType.Varchar2).Value =
                    DbValue(applicant.MobileNumber);
                command.Parameters.Add("email", OracleDbType.Varchar2).Value =
                    DbValue(applicant.Email);
                command.Parameters.Add("address", OracleDbType.Clob).Value =
                    DbValue(applicant.Address);
                command.Parameters.Add("dob", OracleDbType.Date).Value =
                    applicant.DateOfBirth.HasValue
                        ? applicant.DateOfBirth.Value.DateTime
                        : (object)DBNull.Value;
                command.Parameters.Add("gender", OracleDbType.Varchar2).Value =
                    DbValue(applicant.Gender);
                command.ExecuteNonQuery();
            }
        }

        private static void InsertEligibilityResponse(
            OracleConnection connection,
            OracleTransaction transaction,
            int applicationId,
            EligibilityResponseSubmission response)
        {
            using (var command = connection.CreateCommand())
            {
                command.Transaction = transaction;
                command.BindByName = true;
                command.CommandText = @"
INSERT INTO WCWC.EP_ELIGIBILITY_RESPONSE
 (APPLICATION_ID, CRITERION_ID, RESPONSE_VALUE, RESPONSE_BOOLEAN)
VALUES
 (:applicationId, :criterionId, :responseValue, :responseBoolean)";
                command.Parameters.Add("applicationId", OracleDbType.Int32).Value =
                    applicationId;
                command.Parameters.Add("criterionId", OracleDbType.Int32).Value =
                    response.CriterionId;
                command.Parameters.Add("responseValue", OracleDbType.Varchar2).Value =
                    DbValue(response.ResponseValue);
                command.Parameters.Add("responseBoolean", OracleDbType.Int32).Value =
                    response.ResponseBoolean.HasValue
                        ? (object)(response.ResponseBoolean.Value ? 1 : 0)
                        : DBNull.Value;
                command.ExecuteNonQuery();
            }
        }

        private static void InsertDeclaration(
            OracleConnection connection,
            OracleTransaction transaction,
            int applicationId,
            DeclarationSubmission declaration)
        {
            using (var command = connection.CreateCommand())
            {
                command.Transaction = transaction;
                command.BindByName = true;
                command.CommandText = @"
INSERT INTO WCWC.EP_DECLARATION
 (APPLICATION_ID, DECLARATION_CODE, ACCEPTED, ACCEPTED_AT, ACCEPTED_TEXT)
VALUES
 (:applicationId, :code, 1, SYSTIMESTAMP, :text)";
                command.Parameters.Add("applicationId", OracleDbType.Int32).Value =
                    applicationId;
                command.Parameters.Add("code", OracleDbType.Varchar2).Value =
                    declaration.DeclarationCode;
                command.Parameters.Add("text", OracleDbType.NVarchar2).Value =
                    DbValue(declaration.AcceptedText);
                command.ExecuteNonQuery();
            }
        }

        private static void InsertStatusHistory(
            OracleConnection connection,
            OracleTransaction transaction,
            int applicationId)
        {
            using (var command = connection.CreateCommand())
            {
                command.Transaction = transaction;
                command.BindByName = true;
                command.CommandText = @"
INSERT INTO WCWC.EP_STATUS_HISTORY
 (APPLICATION_ID, FROM_STATUS, TO_STATUS, ACTOR_TYPE)
VALUES
 (:applicationId, NULL, 'SUBMITTED', 'CITIZEN')";
                command.Parameters.Add("applicationId", OracleDbType.Int32).Value =
                    applicationId;
                command.ExecuteNonQuery();
            }
        }

        private static void InsertScrutiny(
            OracleConnection connection,
            OracleTransaction transaction,
            int applicationId)
        {
            using (var command = connection.CreateCommand())
            {
                command.Transaction = transaction;
                command.CommandText = @"
INSERT INTO WCWC.EP_SCRUTINY
 (APPLICATION_ID, STATUS)
VALUES
 (:applicationId, 'PENDING')";
                command.BindByName = true;
                command.Parameters.Add("applicationId", OracleDbType.Int32).Value =
                    applicationId;
                command.ExecuteNonQuery();
            }
        }

        private static void UpdateCapacity(
            OracleConnection connection,
            OracleTransaction transaction,
            int courseId,
            int newReceivedCount)
        {
            using (var command = connection.CreateCommand())
            {
                command.Transaction = transaction;
                command.BindByName = true;
                command.CommandText = @"
UPDATE WCWC.EP_COURSE_CAPACITY
   SET RECEIVED_COUNT = :received,
       PERMANENTLY_CLOSED =
         CASE WHEN :received >= APPROVED_APPLICATION_LIMIT
              THEN 1 ELSE PERMANENTLY_CLOSED END,
       UPDATED_AT = SYSTIMESTAMP
 WHERE COURSE_ID = :courseId";
                command.Parameters.Add("received", OracleDbType.Int32).Value =
                    newReceivedCount;
                command.Parameters.Add("courseId", OracleDbType.Int32).Value =
                    courseId;
                command.ExecuteNonQuery();
            }
        }

        private static void InsertAudit(
            OracleConnection connection,
            OracleTransaction transaction,
            int applicationId,
            string action,
            string actorType,
            int? actorId)
        {
            using (var command = connection.CreateCommand())
            {
                command.Transaction = transaction;
                command.BindByName = true;
                command.CommandText = @"
INSERT INTO WCWC.EP_APPLICATION_AUDIT
 (APPLICATION_ID, ACTION, ACTOR_TYPE, ACTOR_ID)
VALUES
 (:applicationId, :action, :actorType, :actorId)";
                command.Parameters.Add("applicationId", OracleDbType.Int32).Value =
                    applicationId;
                command.Parameters.Add("action", OracleDbType.Varchar2).Value =
                    action;
                command.Parameters.Add("actorType", OracleDbType.Varchar2).Value =
                    actorType;
                command.Parameters.Add("actorId", OracleDbType.Int32).Value =
                    actorId.HasValue ? (object)actorId.Value : DBNull.Value;
                command.ExecuteNonQuery();
            }
        }

        private static void CompleteIdempotency(
            OracleConnection connection,
            OracleTransaction transaction,
            string key,
            int applicationId,
            string applicationNumber)
        {
            using (var command = connection.CreateCommand())
            {
                command.Transaction = transaction;
                command.BindByName = true;
                command.CommandText = @"
UPDATE WCWC.EP_IDEMPOTENCY
   SET STATUS = 'COMPLETED',
       APPLICATION_ID = :applicationId,
       APPLICATION_NUMBER = :applicationNumber,
       COMPLETED_AT = SYSTIMESTAMP
 WHERE IDEMPOTENCY_KEY = :key";
                command.Parameters.Add("applicationId", OracleDbType.Int32).Value =
                    applicationId;
                command.Parameters.Add("applicationNumber", OracleDbType.Varchar2).Value =
                    applicationNumber;
                command.Parameters.Add("key", OracleDbType.Varchar2).Value = key;
                command.ExecuteNonQuery();
            }
        }

        private static object DbValue(string value)
        {
            return string.IsNullOrWhiteSpace(value) ? (object)DBNull.Value : value;
        }
    }
}
