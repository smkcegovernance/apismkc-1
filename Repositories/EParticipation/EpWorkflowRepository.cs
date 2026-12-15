using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Oracle.ManagedDataAccess.Client;
using SmkcApi.Infrastructure;
using SmkcApi.EParticipation.Models;
using SmkcApi.EParticipation.Services;

namespace SmkcApi.EParticipation.Repositories
{
    public sealed class EpWorkflowRepository
    {
        private readonly OracleEpConnectionFactory _factory;
        private readonly EpDocumentStorageService _documentStorage;
        private readonly ISmsSender _smsSender;

        public EpWorkflowRepository(
            OracleEpConnectionFactory factory,
            ISmsSender smsSender = null)
        {
            _factory = factory;
            _documentStorage = new EpDocumentStorageService();
            _smsSender = smsSender;
        }

        public ApiV1SubmitResponseDto Submit(ApiV1SubmitApplicationRequest request)
        {
            ValidateSubmission(request);
            var payloadHash = Sha256(JsonConvert.SerializeObject(request));

            using (var connection = _factory.Create())
            {
                connection.Open();
                using (var tx = connection.BeginTransaction())
                {
                    try
                    {
                        var previous = ReadIdempotency(connection, tx, request.IdempotencyKey);
                        if (previous != null)
                        {
                            if (previous.Item1 != payloadHash)
                            {
                                throw new EpConflictException(
                                    "The idempotency key has already been used with a different payload");
                            }

                            var replay = AckInternal(connection, tx, previous.Item2);
                            tx.Commit();
                            return new ApiV1SubmitResponseDto
                            {
                                ReplayedFromIdempotency = true,
                                Acknowledgement = replay
                            };
                        }

                        ReserveIdempotency(connection, tx, request.IdempotencyKey, payloadHash);
                        var course = LockCourse(connection, tx, request.ProgrammeCode, request.CourseSlug);
                        if (!course.RegistrationOpen)
                        {
                            throw new EpValidationException("Registration is not yet open");
                        }

                        if (course.PermanentlyClosed ||
                            course.ReceivedCount >= course.ApprovedLimit)
                        {
                            throw new EpConflictException("Course application capacity is closed");
                        }
                        EnsureNoDuplicateApplication(
                            connection, tx, course,
                            request.Applicant.MobileNumber);
                        EnsureMandatoryDocuments(
                            connection, tx, course.CourseId, request.Documents);

                        var applicationId = InsertApplication(connection, tx, course);
                        var applicationNumber = "SMKC-" + DateTime.UtcNow.Year + "-" +
                                                applicationId.ToString("D6");
                        SetApplicationNumber(connection, tx, applicationId, applicationNumber);
                        InsertApplicant(connection, tx, applicationId, request.Applicant);
                        ConsumeRegistrationOtp(
                            connection, tx, applicationId,
                            request.Applicant.MobileNumber,
                            request.MobileVerificationChallengeId);
                        InsertEligibility(connection, tx, applicationId, request.EligibilityResponses);
                        InsertDocuments(
                            connection, tx, applicationId, request, _documentStorage);
                        InsertDeclaration(connection, tx, applicationId);
                        InsertScrutiny(connection, tx, applicationId);
                        AddHistory(connection, tx, applicationId, null, "SUBMITTED",
                            "CITIZEN", null, null, null);
                        UpdateCapacity(connection, tx, course.CourseId, course.ReceivedCount + 1);
                        CompleteIdempotency(connection, tx, request.IdempotencyKey,
                            applicationId, applicationNumber);
                        AddAudit(connection, tx, applicationId, "APPLICATION_SUBMITTED");

                        tx.Commit();
                        var ack = GetAcknowledgement(applicationNumber);
                        return new ApiV1SubmitResponseDto
                        {
                            ReplayedFromIdempotency = false,
                            Acknowledgement = ack
                        };
                    }
                    catch
                    {
                        tx.Rollback();
                        throw;
                    }
                }
            }
        }

        public ApiV1DocumentUploadDto RegisterDocumentUpload(
                    string programmeCode,
                    string courseSlug,
                    string docRequirementId,
                    string originalFileName,
                    string contentType,
                    byte[] bytes)
                {
                    if (string.IsNullOrWhiteSpace(programmeCode) ||
                        string.IsNullOrWhiteSpace(courseSlug) ||
                        string.IsNullOrWhiteSpace(docRequirementId))
                        throw new EpValidationException("Document context is required");

                    using (var connection = _factory.Create())
                    {
                        connection.Open();
                        string courseCode;
                        using (var validate = connection.CreateCommand())
                        {
                            validate.BindByName = true;
                            validate.CommandText = @"
SELECT c.COURSE_CODE
  FROM WCWC.EP_PROGRAMME p
  JOIN WCWC.EP_COURSE c
    ON c.PROGRAMME_ID=p.PROGRAMME_ID
  JOIN WCWC.EP_DOCUMENT_REQUIREMENT r
    ON r.COURSE_ID=c.COURSE_ID
 WHERE (:programmeCode IS NULL OR p.PROGRAMME_CODE=:programmeCode)
   AND c.SLUG=:courseSlug
   AND r.REQUIREMENT_ID_CODE=:docRequirementId
   AND c.IS_ACTIVE=1";
                            validate.Parameters.Add("programmeCode", OracleDbType.Varchar2).Value =
                                programmeCode.Trim().ToUpperInvariant();
                            validate.Parameters.Add("courseSlug", OracleDbType.Varchar2).Value =
                                courseSlug.Trim().ToLowerInvariant();
                            validate.Parameters.Add("docRequirementId", OracleDbType.Varchar2).Value =
                                docRequirementId.Trim();
                            courseCode = Convert.ToString(validate.ExecuteScalar());
                            if (string.IsNullOrWhiteSpace(courseCode))
                                throw new EpValidationException(
                                    "Document requirement does not belong to this course");
                        }

                        var stored = _documentStorage.UploadQuarantine(
                            originalFileName, contentType, bytes);
                        var uploadId = Guid.NewGuid();
                        using (var command = connection.CreateCommand())
                        {
                            command.BindByName = true;
                            command.CommandText = @"
INSERT INTO WCWC.EP_UPLOAD_SESSION
 (UPLOAD_ID,PROGRAMME_CODE,COURSE_CODE,DOC_REQUIREMENT_ID_CODE,
  ORIGINAL_FILENAME,STORAGE_FILENAME,QUARANTINE_PATH,CONTENT_TYPE,
  FILE_SIZE_BYTES,SHA256_HASH,STATUS,EXPIRES_AT)
VALUES
 (:uploadId,:programmeCode,:courseCode,:docRequirementId,
  :originalFile,:storageFile,:quarantinePath,:contentType,
  :fileSize,:sha256,'QUARANTINED',SYSTIMESTAMP+INTERVAL '2' HOUR)";
                            command.Parameters.Add("uploadId", OracleDbType.Raw).Value =
                                uploadId.ToByteArray();
                            command.Parameters.Add("programmeCode", OracleDbType.Varchar2).Value =
                                programmeCode.Trim().ToUpperInvariant();
                            command.Parameters.Add("courseCode", OracleDbType.Varchar2).Value =
                                courseCode;
                            command.Parameters.Add("docRequirementId", OracleDbType.Varchar2).Value =
                                docRequirementId.Trim();
                            command.Parameters.Add("originalFile", OracleDbType.Varchar2).Value =
                                originalFileName;
                            command.Parameters.Add("storageFile", OracleDbType.Varchar2).Value =
                                stored.StorageFileName;
                            command.Parameters.Add("quarantinePath", OracleDbType.Varchar2).Value =
                                stored.RelativePath;
                            command.Parameters.Add("contentType", OracleDbType.Varchar2).Value =
                                contentType;
                            command.Parameters.Add("fileSize", OracleDbType.Int64).Value =
                                stored.Size;
                            command.Parameters.Add("sha256", OracleDbType.Varchar2).Value =
                                stored.Sha256;
                            command.ExecuteNonQuery();
                        }

                        return new ApiV1DocumentUploadDto
                        {
                            UploadId = uploadId.ToString("N"),
                            DocRequirementId = docRequirementId.Trim(),
                            OriginalFileName = originalFileName,
                            ContentType = contentType,
                            FileSizeBytes = stored.Size,
                            Sha256Digest = stored.Sha256
                        };
            }
        }

        public ApiV1AcknowledgementDto GetAcknowledgement(string applicationNumber)
        {
            using (var connection = _factory.Create())
            {
                connection.Open();
                return AckInternal(connection, null, applicationNumber);
            }
        }

        public ApiV1TrackingChallengeDto IssueChallenge(string applicationNumber)
        {
            if (string.IsNullOrWhiteSpace(applicationNumber))
            {
                throw new EpValidationException("Application number is required");
            }

            int applicationId;
            string mobile;
            using (var connection = _factory.Create())
            {
                connection.Open();
                using (var command = connection.CreateCommand())
                {
                    command.BindByName = true;
                    command.CommandText = @"
SELECT a.APPLICATION_ID, p.MOBILE_NUMBER
  FROM WCWC.EP_APPLICATION a
  JOIN WCWC.EP_APPLICANT p ON p.APPLICATION_ID = a.APPLICATION_ID
 WHERE a.APPLICATION_NUMBER = :applicationNumber";
                    command.Parameters.Add("applicationNumber", OracleDbType.Varchar2).Value =
                        applicationNumber.Trim();
                    using (var reader = command.ExecuteReader())
                    {
                        if (!reader.Read())
                        {
                            throw new EpNotFoundException("Application was not found");
                        }

                        applicationId = Convert.ToInt32(reader["APPLICATION_ID"]);
                        mobile = Convert.ToString(reader["MOBILE_NUMBER"]);
                    }
                }

                var otp = CreateRandomNumber(100000, 999999).ToString();
                var challengeHash = Sha256(applicationNumber.Trim() + ":" + otp);
                int challengeId;
                using (var command = connection.CreateCommand())
                {
                    command.BindByName = true;
                    command.CommandText = @"
INSERT INTO WCWC.EP_VERIFICATION_CHALLENGE
 (APPLICATION_ID, MOBILE_NUMBER, CHALLENGE_TYPE, CHALLENGE_HASH,
  EXPIRES_AT, ATTEMPTS)
VALUES
 (:applicationId, :mobile, 'CITIZEN_TRACKING', :challengeHash,
  SYSTIMESTAMP + INTERVAL '5' MINUTE, 0)
RETURNING CHALLENGE_ID INTO :challengeId";
                    command.Parameters.Add("applicationId", OracleDbType.Int32).Value =
                        applicationId;
                    command.Parameters.Add("mobile", OracleDbType.Varchar2).Value = mobile;
                    command.Parameters.Add("challengeHash", OracleDbType.Varchar2).Value =
                        challengeHash;
                    var id = command.Parameters.Add("challengeId", OracleDbType.Int32);
                    id.Direction = ParameterDirection.Output;
                    command.ExecuteNonQuery();
                    challengeId = int.Parse(Convert.ToString(id.Value));
                }

                return new ApiV1TrackingChallengeDto
                {
                    ChallengeId = "CH-" + challengeId,
                    SyntheticTestOtp = SyntheticAuthAllowed() ? otp : null
                };
            }
        }

                public async Task<ApiV1RegistrationOtpDto> IssueRegistrationOtp(
                    ApiV1RegistrationOtpRequest request)
                {
                    if (_smsSender == null)
                        throw new InvalidOperationException("SMS service is not configured");

                    var mobile = NormalizeMobile(request == null ? null : request.MobileNumber);
                    if (mobile == null)
                        throw new EpValidationException("A valid 10-digit mobile number is required");

                    var otp = CreateRandomNumber(100000, 999999).ToString();
                    var challengeHash = Sha256(mobile + ":" + otp);
                    int challengeId;
                    using (var connection = _factory.Create())
                    {
                        connection.Open();
                        using (var cooldown = connection.CreateCommand())
                        {
                            cooldown.BindByName = true;
                            cooldown.CommandText = @"
SELECT COUNT(*)
  FROM WCWC.EP_VERIFICATION_CHALLENGE
 WHERE MOBILE_NUMBER=:mobile
   AND CHALLENGE_TYPE='APPLICATION_REGISTRATION'
   AND CREATED_AT>SYSTIMESTAMP-INTERVAL '30' SECOND";
                            cooldown.Parameters.Add("mobile", OracleDbType.Varchar2).Value =
                                mobile;
                            if (Convert.ToInt32(cooldown.ExecuteScalar()) > 0)
                                throw new EpValidationException(
                                    "Please wait 30 seconds before requesting another OTP");
                        }
                        using (var command = connection.CreateCommand())
                        {
                            command.BindByName = true;
                            command.CommandText = @"
INSERT INTO WCWC.EP_VERIFICATION_CHALLENGE
 (APPLICATION_ID,MOBILE_NUMBER,CHALLENGE_TYPE,CHALLENGE_HASH,EXPIRES_AT,ATTEMPTS)
VALUES
 (NULL,:mobile,'APPLICATION_REGISTRATION',:challengeHash,
  SYSTIMESTAMP+INTERVAL '5' MINUTE,0)
RETURNING CHALLENGE_ID INTO :challengeId";
                            command.Parameters.Add("mobile", OracleDbType.Varchar2).Value = mobile;
                            command.Parameters.Add("challengeHash", OracleDbType.Varchar2).Value =
                                challengeHash;
                            var id = command.Parameters.Add("challengeId", OracleDbType.Int32);
                            id.Direction = ParameterDirection.Output;
                            command.ExecuteNonQuery();
                            challengeId = int.Parse(Convert.ToString(id.Value));
                        }
                    }

                    var serviceName = "E-Participation Registration";
                    var message = string.Format(
                        "Dear User, Your One Time Password for SMKC Municipal Corporation {0} is {1}. Please Do Not Share this with Anybody.",
                        serviceName, otp);
                    var providerResponse = await _smsSender.SendOtpSmsRawAsync(
                        new[] { mobile },
                        message,
                        false,
                        System.Configuration.ConfigurationManager.AppSettings["Sms_OtpChannel"],
                        System.Configuration.ConfigurationManager.AppSettings["Sms_OtpDcs"],
                        System.Configuration.ConfigurationManager.AppSettings["Sms_OtpRoute"],
                        System.Configuration.ConfigurationManager.AppSettings["Sms_EParticipationOtpTemplateId"]
                            ?? System.Configuration.ConfigurationManager.AppSettings["Sms_DisabilityOtpTemplateId"],
                        System.Configuration.ConfigurationManager.AppSettings["Sms_DefaultPeId"]);

                    if (!IsOtpSendSuccessful(providerResponse))
                    {
                        DeleteRegistrationChallenge(challengeId);
                        throw new InvalidOperationException("SMS gateway rejected the OTP request");
                    }

                    return new ApiV1RegistrationOtpDto
                    {
                        ChallengeId = "CH-" + challengeId,
                        SyntheticTestOtp = SyntheticAuthAllowed() ? otp : null
                    };
                }

                public ApiV1RegistrationOtpVerifiedDto VerifyRegistrationOtp(
                    ApiV1VerifyRegistrationOtpRequest request)
                {
                    var mobile = NormalizeMobile(
                        request == null ? null : request.MobileNumber);
                    var challengeId = ParseChallengeId(
                        request == null ? null : request.ChallengeId);
                    if (request == null)
                        throw new EpValidationException("Verification request is required");
                    if (mobile == null)
                        throw new EpValidationException("A valid mobile number is required");
                    if (challengeId == null)
                        throw new EpValidationException("A valid OTP challenge is required");
                    if (string.IsNullOrWhiteSpace(request.OtpCode) ||
                        request.OtpCode.Trim().Length != 6)
                        throw new EpValidationException("A six-digit OTP is required");

                    using (var connection = _factory.Create())
                    {
                        connection.Open();
                        using (var tx = connection.BeginTransaction())
                        {
                            var commitAttempt = false;
                            try
                            {
                                string storedHash;
                                int attempts;
                                bool expired;
                                using (var command = connection.CreateCommand())
                                {
                                    command.Transaction = tx;
                                    command.BindByName = true;
                                    command.CommandText = @"
SELECT CHALLENGE_HASH,ATTEMPTS,
       CASE WHEN EXPIRES_AT<SYSTIMESTAMP THEN 1 ELSE 0 END IS_EXPIRED
  FROM WCWC.EP_VERIFICATION_CHALLENGE
 WHERE CHALLENGE_ID=:challengeId
   AND APPLICATION_ID IS NULL
   AND MOBILE_NUMBER=:mobile
   AND CHALLENGE_TYPE='APPLICATION_REGISTRATION'
   AND VERIFIED_AT IS NULL
 FOR UPDATE";
                                    command.Parameters.Add("challengeId", OracleDbType.Int32).Value =
                                        challengeId.Value;
                                    command.Parameters.Add("mobile", OracleDbType.Varchar2).Value =
                                        mobile;
                                    using (var reader = command.ExecuteReader())
                                    {
                                        if (!reader.Read())
                                            throw new EpNotFoundException(
                                                "Registration OTP challenge was not found");
                                        storedHash = Convert.ToString(reader["CHALLENGE_HASH"]);
                                        attempts = Convert.ToInt32(reader["ATTEMPTS"]);
                                        expired = Convert.ToInt32(reader["IS_EXPIRED"]) == 1;
                                    }
                                }

                                if (expired)
                                    throw new EpValidationException("OTP has expired");
                                if (attempts >= 5)
                                    throw new EpValidationException("OTP attempt limit exceeded");

                                if (!FixedTimeEquals(
                                    storedHash, Sha256(mobile + ":" + request.OtpCode.Trim())))
                                {
                                    Execute(connection, tx,
                                        "UPDATE WCWC.EP_VERIFICATION_CHALLENGE SET ATTEMPTS=ATTEMPTS+1 WHERE CHALLENGE_ID=:id",
                                        "id", challengeId.Value);
                                    commitAttempt = true;
                                    throw new EpValidationException("Invalid OTP");
                                }

                                Execute(connection, tx,
                                    @"UPDATE WCWC.EP_VERIFICATION_CHALLENGE
                                         SET VERIFIED_AT=SYSTIMESTAMP,
                                             EXPIRES_AT=SYSTIMESTAMP+INTERVAL '30' MINUTE
                                       WHERE CHALLENGE_ID=:id",
                                    "id", challengeId.Value);
                                tx.Commit();
                                return new ApiV1RegistrationOtpVerifiedDto
                                {
                                    ChallengeId = "CH-" + challengeId.Value,
                                    MobileVerified = true
                                };
                            }
                            catch
                            {
                                if (commitAttempt)
                                    tx.Commit();
                                else
                                    tx.Rollback();
                                throw;
                            }
                        }
                    }
                }

        public ApiV1TrackingDto Track(ApiV1TrackRequest request)
        {
            if (request == null || string.IsNullOrWhiteSpace(request.ApplicationNumber) ||
                string.IsNullOrWhiteSpace(request.ChallengeId) ||
                string.IsNullOrWhiteSpace(request.OtpCode))
            {
                throw new EpValidationException("Tracking verification fields are required");
            }

            int challengeId;
            if (!int.TryParse(request.ChallengeId.Trim().Replace("CH-", ""), out challengeId))
            {
                throw new EpValidationException("Invalid challenge");
            }

            using (var connection = _factory.Create())
            {
                connection.Open();
                using (var tx = connection.BeginTransaction())
                {
                    try
                    {
                        string storedHash;
                        bool expired;
                        int attempts;
                        int applicationId;
                        using (var command = connection.CreateCommand())
                        {
                            command.Transaction = tx;
                            command.BindByName = true;
                            command.CommandText = @"
SELECT c.CHALLENGE_HASH,
       CASE WHEN c.EXPIRES_AT < SYSTIMESTAMP THEN 1 ELSE 0 END IS_EXPIRED,
       c.ATTEMPTS, c.APPLICATION_ID
  FROM WCWC.EP_VERIFICATION_CHALLENGE c
  JOIN WCWC.EP_APPLICATION a ON a.APPLICATION_ID = c.APPLICATION_ID
 WHERE c.CHALLENGE_ID = :challengeId
   AND a.APPLICATION_NUMBER = :applicationNumber
   AND c.VERIFIED_AT IS NULL
   FOR UPDATE";
                            command.Parameters.Add("challengeId", OracleDbType.Int32).Value =
                                challengeId;
                            command.Parameters.Add("applicationNumber", OracleDbType.Varchar2).Value =
                                request.ApplicationNumber.Trim();
                            using (var reader = command.ExecuteReader())
                            {
                                if (!reader.Read())
                                {
                                    throw new EpNotFoundException("Tracking challenge was not found");
                                }

                                storedHash = Convert.ToString(reader["CHALLENGE_HASH"]);
                                expired = Convert.ToInt32(reader["IS_EXPIRED"]) == 1;
                                attempts = Convert.ToInt32(reader["ATTEMPTS"]);
                                applicationId = Convert.ToInt32(reader["APPLICATION_ID"]);
                            }
                        }

                        if (expired)
                        {
                            throw new EpValidationException("Tracking challenge has expired");
                        }

                        if (attempts >= 5)
                        {
                            throw new EpValidationException("Tracking attempt limit exceeded");
                        }

                        var presentedHash =
                            Sha256(request.ApplicationNumber.Trim() + ":" + request.OtpCode.Trim());
                        if (!FixedTimeEquals(storedHash, presentedHash))
                        {
                            Execute(connection, tx,
                                "UPDATE WCWC.EP_VERIFICATION_CHALLENGE SET ATTEMPTS=ATTEMPTS+1 WHERE CHALLENGE_ID=:id",
                                "id", challengeId);
                            throw new EpValidationException("Invalid verification code");
                        }

                        Execute(connection, tx,
                            "UPDATE WCWC.EP_VERIFICATION_CHALLENGE SET VERIFIED_AT=SYSTIMESTAMP WHERE CHALLENGE_ID=:id",
                            "id", challengeId);
                        var tracking = TrackInternal(connection, tx, applicationId);
                        tx.Commit();
                        return tracking;
                    }
                    catch
                    {
                        tx.Rollback();
                        throw;
                    }
                }
            }
        }

        public ApiV1LoginResponseDto Login(ApiV1LoginRequest request, string ip, string userAgent)
        {
            if (request == null || string.IsNullOrWhiteSpace(request.Username) ||
                string.IsNullOrWhiteSpace(request.Password))
            {
                throw new EpValidationException("User ID and password are required");
            }

            using (var connection = _factory.Create())
            {
                connection.Open();
                int userId;
                bool synthetic;
                if (SyntheticAuthAllowed() &&
                    request.Username.Equals(
                        ConfigurationManager.AppSettings["Ep_SyntheticAdminUsername"] ?? "test.officer",
                        StringComparison.OrdinalIgnoreCase) &&
                    request.Password ==
                    (ConfigurationManager.AppSettings["Ep_SyntheticAdminPassword"] ?? "Test@1234"))
                {
                    userId = EnsureSyntheticUser(connection);
                    synthetic = true;
                }
                else
                {
                    userId = AuthenticateDatabaseUser(connection, request.Username, request.Password);
                    synthetic = false;
                }

                if (userId <= 0)
                {
                    AddLoginAttempt(connection, request.Username, false, "INVALID_CREDENTIALS", ip);
                    throw new EpValidationException("Invalid User ID or password");
                }

                var token = CreateToken();
                var csrf = CreateToken();
                using (var command = connection.CreateCommand())
                {
                    command.BindByName = true;
                    command.CommandText = @"
INSERT INTO WCWC.EP_SESSION
 (ADMIN_USER_ID, SESSION_TOKEN_HASH, CSRF_TOKEN, ISSUED_AT, EXPIRES_AT,
  IP_ADDRESS, USER_AGENT)
VALUES
 (:userId, :tokenHash, :csrf, SYSTIMESTAMP,
  SYSTIMESTAMP + INTERVAL '8' HOUR, :ip, :userAgent)";
                    command.Parameters.Add("userId", OracleDbType.Int32).Value = userId;
                    command.Parameters.Add("tokenHash", OracleDbType.Varchar2).Value =
                        Sha256(token);
                    command.Parameters.Add("csrf", OracleDbType.Varchar2).Value = csrf;
                    command.Parameters.Add("ip", OracleDbType.Varchar2).Value =
                        string.IsNullOrWhiteSpace(ip) ? (object)DBNull.Value : ip;
                    command.Parameters.Add("userAgent", OracleDbType.Varchar2).Value =
                        string.IsNullOrWhiteSpace(userAgent) ? (object)DBNull.Value : userAgent;
                    command.ExecuteNonQuery();
                }

                AddLoginAttempt(connection, request.Username, true, null, ip);
                var user = GetAdminUser(connection, userId, synthetic);
                return new ApiV1LoginResponseDto
                {
                    Authenticated = true,
                    Token = token,
                    CsrfToken = csrf,
                    User = user
                };
            }
        }

        public ApiV1SessionResponseDto ResolveSession(string token)
        {
            if (string.IsNullOrWhiteSpace(token))
            {
                throw new EpValidationException("Session token is required");
            }

            using (var connection = _factory.Create())
            {
                connection.Open();
                using (var command = connection.CreateCommand())
                {
                    command.BindByName = true;
                    command.CommandText = @"
SELECT s.ADMIN_USER_ID, u.IS_SYNTHETIC
  FROM WCWC.EP_SESSION s
  JOIN WCWC.EP_ADMIN_USER u ON u.ADMIN_USER_ID = s.ADMIN_USER_ID
 WHERE s.SESSION_TOKEN_HASH = :tokenHash
   AND s.REVOKED_AT IS NULL
   AND s.EXPIRES_AT > SYSTIMESTAMP";
                    command.Parameters.Add("tokenHash", OracleDbType.Varchar2).Value =
                        Sha256(token);
                    using (var reader = command.ExecuteReader())
                    {
                        if (!reader.Read())
                        {
                            throw new EpValidationException("Session is missing or expired");
                        }

                        var userId = Convert.ToInt32(reader["ADMIN_USER_ID"]);
                        var synthetic = Convert.ToInt32(reader["IS_SYNTHETIC"]) == 1;
                        return new ApiV1SessionResponseDto
                        {
                            Authenticated = true,
                            User = GetAdminUser(connection, userId, synthetic)
                        };
                    }
                }
            }
        }

        public void Logout(string token)
        {
            if (string.IsNullOrWhiteSpace(token))
            {
                return;
            }

            using (var connection = _factory.Create())
            {
                connection.Open();
                Execute(connection, null,
                    "UPDATE WCWC.EP_SESSION SET REVOKED_AT=SYSTIMESTAMP WHERE SESSION_TOKEN_HASH=:hash",
                    "hash", Sha256(token));
            }
        }

        public ApiV1DashboardDto GetDashboard(string programmeCode)
        {
            var courses = new List<ApiV1CourseReportDto>();
            using (var connection = _factory.Create())
            using (var command = connection.CreateCommand())
            {
                connection.Open();
                command.BindByName = true;
                command.CommandText = @"
SELECT c.SR_NO, c.COURSE_CODE, c.SLUG, c.NAME_EN COURSE_NAME, c.NAME_MR,
       cap.LISTED_CAPACITY, cap.RECEIVED_COUNT, cap.ACCEPTED_COUNT,
       cap.REJECTED_COUNT, cap.UNDER_REVIEW_COUNT,
       cap.APPROVED_APPLICATION_LIMIT, cap.PERMANENTLY_CLOSED,
       p.REGISTRATION_ENABLED,
       (SELECT COUNT(*) FROM WCWC.EP_APPLICATION a
         WHERE a.COURSE_ID=c.COURSE_ID AND a.STATUS='SUBMITTED') SUBMITTED_COUNT
  FROM WCWC.EP_COURSE c
  JOIN WCWC.EP_PROGRAMME p ON p.PROGRAMME_ID=c.PROGRAMME_ID
  JOIN WCWC.EP_COURSE_CAPACITY cap ON cap.COURSE_ID=c.COURSE_ID
 WHERE (:programmeCode IS NULL OR p.PROGRAMME_CODE=:programmeCode)
   AND c.IS_ACTIVE=1
 ORDER BY c.SR_NO";
                command.Parameters.Add("programmeCode", OracleDbType.Varchar2).Value =
                    string.IsNullOrWhiteSpace(programmeCode)
                        ? (object)DBNull.Value
                        : programmeCode.Trim().ToUpperInvariant();
                using (var reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        var listed = Convert.ToInt32(reader["LISTED_CAPACITY"]);
                        var received = Convert.ToInt32(reader["RECEIVED_COUNT"]);
                        var underReview = Convert.ToInt32(reader["UNDER_REVIEW_COUNT"]);
                        var programmeRegistrationOpen =
                            Convert.ToInt32(reader["REGISTRATION_ENABLED"]) == 1;
                        var permanentlyClosed =
                            Convert.ToInt32(reader["PERMANENTLY_CLOSED"]) == 1;
                        var applicationLimit =
                            Convert.ToInt32(reader["APPROVED_APPLICATION_LIMIT"]);
                        courses.Add(new ApiV1CourseReportDto
                        {
                            SrNo = Convert.ToInt32(reader["SR_NO"]),
                            CourseCode = Convert.ToString(reader["COURSE_CODE"]),
                            Slug = Convert.ToString(reader["SLUG"]),
                            CourseName = Convert.ToString(reader["COURSE_NAME"]),
                            CourseNameMr = Convert.ToString(reader["NAME_MR"]),
                            ListedSeatCapacity = listed,
                            ReceivedCount = received,
                            SubmittedCount = Convert.ToInt32(reader["SUBMITTED_COUNT"]),
                            UnderReviewCount = underReview,
                            AcceptedCount = Convert.ToInt32(reader["ACCEPTED_COUNT"]),
                            RejectedCount = Convert.ToInt32(reader["REJECTED_COUNT"]),
                            PendingScrutinyCount = Convert.ToInt32(reader["SUBMITTED_COUNT"]) +
                                                   underReview,
                            RemainingSeats = Math.Max(0, listed - received),
                            ProgrammeRegistrationOpen = programmeRegistrationOpen,
                            PermanentlyClosed = permanentlyClosed,
                            RegistrationOpen = programmeRegistrationOpen &&
                                               !permanentlyClosed &&
                                               received < applicationLimit
                        });
                    }
                }
            }

            var dashboard = new ApiV1DashboardDto
            {
                ProgrammeCode = programmeCode,
                Courses = courses
            };
            foreach (var course in courses)
            {
                dashboard.TotalCourses++;
                dashboard.TotalListedCapacity += course.ListedSeatCapacity;
                dashboard.TotalReceivedCount += course.ReceivedCount;
                dashboard.SubmittedCount += course.SubmittedCount;
                dashboard.UnderReviewCount += course.UnderReviewCount;
                dashboard.AcceptedCount += course.AcceptedCount;
                dashboard.RejectedCount += course.RejectedCount;
                dashboard.PendingScrutinyCount += course.PendingScrutinyCount;
            }
            return dashboard;
        }

        public ApiV1CourseReportDto UpdateCourseRegistration(
            string programmeCode,
            string slug,
            ApiV1UpdateCourseRegistrationRequest request)
        {
            if (request == null)
                throw new EpValidationException("Course registration payload is required");
            if (string.IsNullOrWhiteSpace(programmeCode) ||
                string.IsNullOrWhiteSpace(slug))
                throw new EpValidationException("Programme and course are required");

            using (var connection = _factory.Create())
            {
                connection.Open();
                using (var tx = connection.BeginTransaction())
                using (var command = connection.CreateCommand())
                {
                    command.Transaction = tx;
                    command.BindByName = true;
                    command.CommandText = @"
UPDATE WCWC.EP_COURSE_CAPACITY cap
   SET cap.PERMANENTLY_CLOSED=:permanentlyClosed,
       cap.UPDATED_AT=SYSTIMESTAMP
 WHERE cap.COURSE_ID=(
       SELECT c.COURSE_ID
         FROM WCWC.EP_COURSE c
         JOIN WCWC.EP_PROGRAMME p ON p.PROGRAMME_ID=c.PROGRAMME_ID
        WHERE c.SLUG=:slug
          AND c.IS_ACTIVE=1
          AND p.PROGRAMME_CODE=:programmeCode
          AND p.IS_ACTIVE=1
       )";
                    command.Parameters.Add(
                        "permanentlyClosed", OracleDbType.Int32).Value =
                        request.RegistrationOpen ? 0 : 1;
                    command.Parameters.Add("slug", OracleDbType.Varchar2).Value =
                        slug.Trim();
                    command.Parameters.Add(
                        "programmeCode", OracleDbType.Varchar2).Value =
                        programmeCode.Trim().ToUpperInvariant();
                    if (command.ExecuteNonQuery() != 1)
                        throw new EpNotFoundException("Course was not found");

                    if (request.RegistrationOpen)
                    {
                        using (var programmeCommand = connection.CreateCommand())
                        {
                            programmeCommand.Transaction = tx;
                            programmeCommand.BindByName = true;
                            programmeCommand.CommandText = @"
UPDATE WCWC.EP_PROGRAMME
   SET REGISTRATION_ENABLED=1,
       STATUS='OPEN',
       UPDATED_AT=SYSTIMESTAMP
 WHERE PROGRAMME_CODE=:programmeCode
   AND PARENT_PROGRAMME_ID IS NULL
   AND IS_ACTIVE=1";
                            programmeCommand.Parameters.Add(
                                "programmeCode", OracleDbType.Varchar2).Value =
                                programmeCode.Trim().ToUpperInvariant();
                            if (programmeCommand.ExecuteNonQuery() != 1)
                                throw new EpNotFoundException(
                                    "Programme was not found");
                        }
                    }

                    tx.Commit();
                }
            }

            var updated = GetDashboard(programmeCode)
                .Courses
                .FirstOrDefault(course =>
                    string.Equals(course.Slug, slug,
                        StringComparison.OrdinalIgnoreCase));
            if (updated == null)
                throw new EpNotFoundException("Course was not found");
            return updated;
        }

        public ApiV1SettingsDto GetSettings(string programmeCode)
        {
            var settings = new ApiV1SettingsDto
            {
                ProgrammeCode = programmeCode,
                SyntheticAuthEnabled = SyntheticAuthAllowed(),
                Policies = new List<ApiV1PolicySettingDto>()
            };

            using (var connection = _factory.Create())
            {
                connection.Open();
                using (var command = connection.CreateCommand())
                {
                    command.BindByName = true;
                    command.CommandText = @"
SELECT REGISTRATION_ENABLED, STATUS
  FROM WCWC.EP_PROGRAMME
 WHERE PROGRAMME_CODE=:programmeCode
   AND IS_ACTIVE=1";
                    command.Parameters.Add("programmeCode", OracleDbType.Varchar2).Value =
                        string.IsNullOrWhiteSpace(programmeCode)
                            ? (object)DBNull.Value
                            : programmeCode.Trim();
                    using (var reader = command.ExecuteReader())
                    {
                        if (!reader.Read())
                        {
                            throw new EpNotFoundException("Programme was not found");
                        }

                        settings.RegistrationOpen =
                            Convert.ToInt32(reader["REGISTRATION_ENABLED"]) == 1;
                        settings.RegistrationStatus =
                            Convert.ToString(reader["STATUS"]);
                    }
                }

                using (var command = connection.CreateCommand())
                {
                    command.CommandText = @"
SELECT CONFIG_KEY, CONFIG_VALUE, IS_ACTIVE, UPDATED_AT
  FROM WCWC.EP_POLICY_CONFIG
 ORDER BY CONFIG_KEY";
                    using (var reader = command.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            settings.Policies.Add(new ApiV1PolicySettingDto
                            {
                                Key = Convert.ToString(reader["CONFIG_KEY"]),
                                Value = reader["CONFIG_VALUE"] == DBNull.Value
                                    ? null
                                    : Convert.ToString(reader["CONFIG_VALUE"]),
                                IsActive = Convert.ToInt32(reader["IS_ACTIVE"]) == 1,
                                UpdatedAtIso = Convert
                                    .ToDateTime(reader["UPDATED_AT"])
                                    .ToUniversalTime()
                                    .ToString("o")
                            });
                        }
                    }
                }
            }

            return settings;
        }

        public IList<ApiV1AdminUserDto> ListAdminUsers()
        {
            var users = new List<ApiV1AdminUserDto>();
            var ids = new List<Tuple<int, bool>>();
            using (var connection = _factory.Create())
            {
                connection.Open();
                using (var command = connection.CreateCommand())
                {
                    command.CommandText = @"
SELECT ADMIN_USER_ID, IS_SYNTHETIC
  FROM WCWC.EP_ADMIN_USER
 ORDER BY ADMIN_USER_ID";
                    using (var reader = command.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            ids.Add(Tuple.Create(
                                Convert.ToInt32(reader["ADMIN_USER_ID"]),
                                Convert.ToInt32(reader["IS_SYNTHETIC"]) == 1));
                        }
                    }
                }

                foreach (var id in ids)
                {
                    users.Add(GetAdminUser(connection, id.Item1, id.Item2));
                }
            }

            return users;
        }

        public ApiV1AdminUserDto UpdateUserStatus(int userId, string status)
        {
            if (!AllowedAccountStatuses().Contains(status ?? ""))
            {
                throw new EpValidationException("Invalid account status");
            }

            using (var connection = _factory.Create())
            {
                connection.Open();
                Execute(connection, null,
                    "UPDATE WCWC.EP_ADMIN_USER SET ACCOUNT_STATUS=:status,UPDATED_AT=SYSTIMESTAMP WHERE ADMIN_USER_ID=:id",
                    new KeyValuePair<string, object>("status", status),
                    new KeyValuePair<string, object>("id", userId));
                var user = GetAdminUser(connection, userId, false);
                if (string.IsNullOrWhiteSpace(user.Username))
                {
                    throw new EpNotFoundException("Admin user was not found");
                }
                return user;
            }
        }

        public ApiV1AdminUserDto CreateAdminUser(ApiV1CreateAdminUserRequest request)
        {
            if (request == null)
                throw new EpValidationException("User payload is required");
            if (string.IsNullOrWhiteSpace(request.Username) ||
                string.IsNullOrWhiteSpace(request.DisplayNameEn))
                throw new EpValidationException("Username and display name are required");
            ValidatePasswordPolicy(request.InitialPassword);

            var status = string.IsNullOrWhiteSpace(request.AccountStatus)
                ? "ACTIVE"
                : request.AccountStatus.Trim().ToUpperInvariant();
            if (!AllowedAccountStatuses().Contains(status))
                throw new EpValidationException("Invalid account status");

            using (var connection = _factory.Create())
            {
                connection.Open();
                using (var tx = connection.BeginTransaction())
                {
                    try
                    {
                        using (var check = connection.CreateCommand())
                        {
                            check.Transaction = tx;
                            check.BindByName = true;
                            check.CommandText = @"
SELECT COUNT(*)
  FROM WCWC.EP_ADMIN_USER
 WHERE LOWER(USERNAME)=LOWER(:username)";
                            check.Parameters.Add("username", OracleDbType.Varchar2).Value =
                                request.Username.Trim();
                            if (Convert.ToInt32(check.ExecuteScalar()) > 0)
                                throw new EpConflictException("Username already exists");
                        }

                        var saltBytes = new byte[16];
                        using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(saltBytes);
                        var userId = InsertAdminUser(
                            connection, tx, request, status, saltBytes);
                        ReplaceUserRoles(
                            connection, tx, userId, request.Roles, true);
                        ReplaceUserProgrammes(
                            connection, tx, userId, request.AllowedProgrammeCodes, true);
                        tx.Commit();
                        return GetAdminUser(connection, userId, false);
                    }
                    catch
                    {
                        tx.Rollback();
                        throw;
                    }
                }
            }
        }

        public ApiV1AdminUserDto UpdateAdminUser(
            int userId,
            ApiV1UpdateAdminUserRequest request)
        {
            if (request == null)
                throw new EpValidationException("User payload is required");

            var status = string.IsNullOrWhiteSpace(request.AccountStatus)
                ? "ACTIVE"
                : request.AccountStatus.Trim().ToUpperInvariant();
            if (!AllowedAccountStatuses().Contains(status))
                throw new EpValidationException("Invalid account status");

            using (var connection = _factory.Create())
            {
                connection.Open();
                using (var tx = connection.BeginTransaction())
                {
                    try
                    {
                        using (var command = connection.CreateCommand())
                        {
                            command.Transaction = tx;
                            command.BindByName = true;
                            command.CommandText = @"
UPDATE WCWC.EP_ADMIN_USER
   SET DISPLAY_NAME_EN=:displayEn,
       DISPLAY_NAME_MR=:displayMr,
       DEPARTMENT_CODE=:departmentCode,
       ACCOUNT_STATUS=:accountStatus,
       PERMISSION_VERSION=NVL(PERMISSION_VERSION,1)+1,
       UPDATED_AT=SYSTIMESTAMP
 WHERE ADMIN_USER_ID=:userId
   AND IS_SYNTHETIC=0";
                            command.Parameters.Add("displayEn", OracleDbType.Varchar2).Value =
                                request.DisplayNameEn ?? "";
                            command.Parameters.Add("displayMr", OracleDbType.NVarchar2).Value =
                                DbValue(request.DisplayNameMr);
                            command.Parameters.Add("departmentCode", OracleDbType.Varchar2).Value =
                                DbValue(request.DepartmentCode) ?? "WCD";
                            command.Parameters.Add("accountStatus", OracleDbType.Varchar2).Value =
                                status;
                            command.Parameters.Add("userId", OracleDbType.Int32).Value = userId;
                            if (command.ExecuteNonQuery() != 1)
                                throw new EpNotFoundException("Admin user was not found");
                        }

                        if (request.Roles != null)
                            ReplaceUserRoles(connection, tx, userId, request.Roles, true);
                        if (request.AllowedProgrammeCodes != null)
                            ReplaceUserProgrammes(
                                connection, tx, userId, request.AllowedProgrammeCodes, true);

                        tx.Commit();
                        return GetAdminUser(connection, userId, false);
                    }
                    catch
                    {
                        tx.Rollback();
                        throw;
                    }
                }
            }
        }

        public ApiV1AdminUserDto ResetAdminUserPassword(int userId, string newPassword)
        {
            ValidatePasswordPolicy(newPassword);

            using (var connection = _factory.Create())
            {
                connection.Open();
                using (var tx = connection.BeginTransaction())
                {
                    try
                    {
                        var salt = new byte[16];
                        using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(salt);
                        var hash = HashPassword(newPassword, salt);
                        using (var command = connection.CreateCommand())
                        {
                            command.Transaction = tx;
                            command.BindByName = true;
                            command.CommandText = @"
UPDATE WCWC.EP_ADMIN_USER
   SET PASSWORD_HASH=:hash,
       PASSWORD_SALT=:salt,
       ACCOUNT_STATUS='PASSWORD_RESET_REQUIRED',
       FAILED_LOGIN_COUNT=0,
       LOCKED_UNTIL=NULL,
       PERMISSION_VERSION=NVL(PERMISSION_VERSION,1)+1,
       UPDATED_AT=SYSTIMESTAMP
 WHERE ADMIN_USER_ID=:userId
   AND IS_SYNTHETIC=0";
                            command.Parameters.Add("hash", OracleDbType.Varchar2).Value = hash;
                            command.Parameters.Add("salt", OracleDbType.Varchar2).Value =
                                Convert.ToBase64String(salt);
                            command.Parameters.Add("userId", OracleDbType.Int32).Value = userId;
                            if (command.ExecuteNonQuery() != 1)
                                throw new EpNotFoundException("Admin user was not found");
                        }
                        tx.Commit();
                        return GetAdminUser(connection, userId, false);
                    }
                    catch
                    {
                        tx.Rollback();
                        throw;
                    }
                }
            }
        }

        public void ChangeOwnPassword(
            int userId,
            ApiV1ChangePasswordRequest request)
        {
            if (request == null ||
                string.IsNullOrWhiteSpace(request.CurrentPassword))
                throw new EpValidationException("Current password is required");
            ValidatePasswordPolicy(request.NewPassword);

            using (var connection = _factory.Create())
            {
                connection.Open();
                using (var tx = connection.BeginTransaction())
                {
                    try
                    {
                        string hash;
                        string salt;
                        using (var command = connection.CreateCommand())
                        {
                            command.Transaction = tx;
                            command.BindByName = true;
                            command.CommandText = @"
SELECT PASSWORD_HASH,PASSWORD_SALT
  FROM WCWC.EP_ADMIN_USER
 WHERE ADMIN_USER_ID=:userId
   AND IS_SYNTHETIC=0
 FOR UPDATE";
                            command.Parameters.Add("userId", OracleDbType.Int32).Value = userId;
                            using (var reader = command.ExecuteReader())
                            {
                                if (!reader.Read())
                                    throw new EpNotFoundException("Admin user was not found");
                                hash = Convert.ToString(reader["PASSWORD_HASH"]);
                                salt = Convert.ToString(reader["PASSWORD_SALT"]);
                            }
                        }

                        var expected = HashPassword(
                            request.CurrentPassword, Convert.FromBase64String(salt));
                        if (!FixedTimeEquals(hash, expected))
                            throw new EpValidationException("Current password is incorrect");

                        var saltBytes = new byte[16];
                        using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(saltBytes);
                        Execute(connection, tx, @"
UPDATE WCWC.EP_ADMIN_USER
   SET PASSWORD_HASH=:hash,
       PASSWORD_SALT=:salt,
       ACCOUNT_STATUS='ACTIVE',
       FAILED_LOGIN_COUNT=0,
       LOCKED_UNTIL=NULL,
       PERMISSION_VERSION=NVL(PERMISSION_VERSION,1)+1,
       UPDATED_AT=SYSTIMESTAMP
 WHERE ADMIN_USER_ID=:userId",
                            new KeyValuePair<string, object>(
                                "hash", HashPassword(request.NewPassword, saltBytes)),
                            new KeyValuePair<string, object>(
                                "salt", Convert.ToBase64String(saltBytes)),
                            new KeyValuePair<string, object>("userId", userId));
                        tx.Commit();
                    }
                    catch
                    {
                        tx.Rollback();
                        throw;
                    }
                }
            }
        }

        public ApiV1SettingsDto UpdateSettings(
            string programmeCode,
            ApiV1UpdateSettingsRequest request)
        {
            if (request == null)
            {
                throw new EpValidationException("Settings payload is required");
            }

            using (var connection = _factory.Create())
            {
                connection.Open();
                using (var command = connection.CreateCommand())
                {
                    command.BindByName = true;
                    command.CommandText = @"
UPDATE WCWC.EP_PROGRAMME
   SET REGISTRATION_ENABLED=:registrationOpen,
       STATUS=:status,
       UPDATED_AT=SYSTIMESTAMP
 WHERE PROGRAMME_CODE=:programmeCode
   AND PARENT_PROGRAMME_ID IS NULL";
                    command.Parameters.Add(
                        "registrationOpen", OracleDbType.Int32).Value =
                        request.RegistrationOpen ? 1 : 0;
                    command.Parameters.Add("status", OracleDbType.Varchar2).Value =
                        request.RegistrationOpen ? "OPEN" : "INACTIVE";
                    command.Parameters.Add(
                        "programmeCode", OracleDbType.Varchar2).Value = programmeCode;
                    if (command.ExecuteNonQuery() != 1)
                    {
                        throw new EpNotFoundException("Programme was not found");
                    }
                }
            }

            return GetSettings(programmeCode);
        }

        public IList<ApiV1AdminApplicationDto> ListApplications(
            string programmeCode,
            string status)
        {
            var result = new List<ApiV1AdminApplicationDto>();
            using (var connection = _factory.Create())
            using (var command = connection.CreateCommand())
            {
                connection.Open();
                command.BindByName = true;
                command.CommandText = @"
SELECT a.APPLICATION_ID, a.APPLICATION_NUMBER, p.PROGRAMME_CODE,
       c.COURSE_ID, c.COURSE_CODE, c.NAME_EN COURSE_NAME,
       ap.FULL_NAME, a.SUBMITTED_AT, a.STATUS,
       d.DECIDED_AT, d.REASON
  FROM WCWC.EP_APPLICATION a
  JOIN WCWC.EP_PROGRAMME p ON p.PROGRAMME_ID=a.PROGRAMME_ID
  JOIN WCWC.EP_COURSE c ON c.COURSE_ID=a.COURSE_ID
  JOIN WCWC.EP_APPLICANT ap ON ap.APPLICATION_ID=a.APPLICATION_ID
  LEFT JOIN (
    SELECT d1.* FROM WCWC.EP_APPLICATION_DECISION d1
    WHERE d1.DECIDED_AT = (
      SELECT MAX(d2.DECIDED_AT)
      FROM WCWC.EP_APPLICATION_DECISION d2
      WHERE d2.APPLICATION_ID=d1.APPLICATION_ID)
  ) d ON d.APPLICATION_ID=a.APPLICATION_ID
 WHERE (:programmeCode IS NULL OR p.PROGRAMME_CODE=:programmeCode)
   AND (:status IS NULL OR a.STATUS=:status)
 ORDER BY a.SUBMITTED_AT DESC";
                command.Parameters.Add("programmeCode", OracleDbType.Varchar2).Value =
                    string.IsNullOrWhiteSpace(programmeCode)
                        ? (object)DBNull.Value
                        : programmeCode.Trim();
                command.Parameters.Add("status", OracleDbType.Varchar2).Value =
                    string.IsNullOrWhiteSpace(status) ? (object)DBNull.Value : status.Trim();
                using (var reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        result.Add(MapAdminApplication(reader));
                    }
                }
            }
            return result;
        }

        public ApiV1AdminApplicationDetailDto GetApplicationDetail(string reference)
        {
            using (var connection = _factory.Create())
            {
                connection.Open();
                var summary = GetAdminApplication(connection, reference);
                if (summary == null)
                {
                    throw new EpNotFoundException("Application was not found");
                }

                var detail = new ApiV1AdminApplicationDetailDto
                {
                    Application = summary,
                    Applicant = GetApplicant(connection, summary.ApplicationId),
                    Documents = GetDocuments(connection, summary.ApplicationId),
                    EligibilityVerifications = GetEligibilityVerifications(
                        connection, summary.ApplicationId),
                    DocumentVerifications = GetDocumentVerifications(
                        connection, summary.ApplicationId),
                    StatusHistory = GetAdminHistory(connection, summary.ApplicationId),
                    Decision = GetDecision(connection, summary.ApplicationId)
                };
                return detail;
            }
        }

        public ApiV1AdminApplicationDto StartScrutiny(string reference, int userId)
        {
            return ChangeStatus(reference, "UNDER_REVIEW", userId, null, "SCRUTINY_STARTED");
        }

        public EpDocumentDownloadDto GetApplicationDocument(
            string applicationReference, int documentId)
        {
            using (var connection = _factory.Create())
            {
                connection.Open();
                using (var command = connection.CreateCommand())
                {
                    command.BindByName = true;
                    command.CommandText = @"
SELECT d.FTP_RELATIVE_PATH,d.ORIGINAL_DISPLAY_FILENAME,d.CONTENT_TYPE
  FROM WCWC.EP_APPLICATION_DOCUMENT d
  JOIN WCWC.EP_APPLICATION a
    ON a.APPLICATION_ID=d.APPLICATION_ID
 WHERE a.APPLICATION_NUMBER=:reference
   AND d.APPLICATION_DOCUMENT_ID=:documentId";
                    command.Parameters.Add("reference", OracleDbType.Varchar2).Value =
                        applicationReference;
                    command.Parameters.Add("documentId", OracleDbType.Int32).Value =
                        documentId;
                    using (var reader = command.ExecuteReader())
                    {
                        if (!reader.Read())
                            throw new EpNotFoundException("Application document was not found");
                        return new EpDocumentDownloadDto
                        {
                            RelativePath = Convert.ToString(reader["FTP_RELATIVE_PATH"]),
                            FileName = Convert.ToString(
                                reader["ORIGINAL_DISPLAY_FILENAME"]),
                            ContentType = Convert.ToString(reader["CONTENT_TYPE"])
                        };
                    }
                }
            }
        }

        public byte[] DownloadApplicationDocument(string relativePath)
        {
            return _documentStorage.Download(relativePath);
        }

        public ApiV1VerificationDto VerifyEligibility(
            string reference,
            string criterionCode,
            ApiV1VerificationRequest request,
            int userId)
        {
            ValidateVerification(request);
            using (var connection = _factory.Create())
            {
                connection.Open();
                using (var tx = connection.BeginTransaction())
                {
                    try
                    {
                        var ids = ResolveVerificationIds(connection, tx, reference);
                        using (var command = connection.CreateCommand())
                        {
                            command.Transaction = tx;
                            command.BindByName = true;
                            command.CommandText = @"
MERGE INTO WCWC.EP_ELIGIBILITY_VERIFICATION v
USING (
 SELECT :scrutinyId SCRUTINY_ID, c.CRITERION_ID
 FROM WCWC.EP_ELIGIBILITY_CRITERION c
 WHERE c.CRITERION_CODE=:criterionCode
) s
ON (v.SCRUTINY_ID=s.SCRUTINY_ID AND v.CRITERION_ID=s.CRITERION_ID)
WHEN MATCHED THEN UPDATE SET v.STATUS=:status, v.VERIFIED_BY=:userId,
 v.VERIFIED_AT=SYSTIMESTAMP, v.REMARK=:remarks
WHEN NOT MATCHED THEN INSERT
 (SCRUTINY_ID,CRITERION_ID,STATUS,VERIFIED_BY,VERIFIED_AT,REMARK)
 VALUES (s.SCRUTINY_ID,s.CRITERION_ID,:status,:userId,SYSTIMESTAMP,:remarks)";
                            command.Parameters.Add("scrutinyId", OracleDbType.Int32).Value = ids.Item2;
                            command.Parameters.Add("criterionCode", OracleDbType.Varchar2).Value = criterionCode;
                            command.Parameters.Add("status", OracleDbType.Varchar2).Value = request.Status;
                            command.Parameters.Add("userId", OracleDbType.Int32).Value = userId;
                            command.Parameters.Add("remarks", OracleDbType.Clob).Value = request.Remarks;
                            command.ExecuteNonQuery();
                        }
                        tx.Commit();
                        return new ApiV1VerificationDto
                        {
                            ItemId = criterionCode,
                            VerificationStatus = request.Status,
                            Remarks = request.Remarks
                        };
                    }
                    catch
                    {
                        tx.Rollback();
                        throw;
                    }
                }
            }
        }

        public ApiV1VerificationDto VerifyDocument(
            string reference,
            string requirementId,
            ApiV1VerificationRequest request,
            int userId)
        {
            ValidateVerification(request);
            using (var connection = _factory.Create())
            {
                connection.Open();
                using (var tx = connection.BeginTransaction())
                {
                    try
                    {
                        var ids = ResolveVerificationIds(connection, tx, reference);
                        using (var command = connection.CreateCommand())
                        {
                            command.Transaction = tx;
                            command.BindByName = true;
                            command.CommandText = @"
MERGE INTO WCWC.EP_DOCUMENT_VERIFICATION v
USING (
 SELECT :scrutinyId SCRUTINY_ID, d.APPLICATION_DOCUMENT_ID
 FROM WCWC.EP_APPLICATION_DOCUMENT d
 JOIN WCWC.EP_DOCUMENT_REQUIREMENT r
   ON r.DOCUMENT_REQUIREMENT_ID=d.DOCUMENT_REQUIREMENT_ID
 WHERE d.APPLICATION_ID=:applicationId
   AND r.REQUIREMENT_ID_CODE=:requirementCode
) s
ON (v.SCRUTINY_ID=s.SCRUTINY_ID
 AND v.APPLICATION_DOCUMENT_ID=s.APPLICATION_DOCUMENT_ID)
WHEN MATCHED THEN UPDATE SET v.STATUS=:status, v.VERIFIED_BY=:userId,
 v.VERIFIED_AT=SYSTIMESTAMP, v.REMARK=:remarks
WHEN NOT MATCHED THEN INSERT
 (SCRUTINY_ID,APPLICATION_DOCUMENT_ID,STATUS,VERIFIED_BY,VERIFIED_AT,REMARK)
 VALUES (s.SCRUTINY_ID,s.APPLICATION_DOCUMENT_ID,:status,:userId,SYSTIMESTAMP,:remarks)";
                            command.Parameters.Add("scrutinyId", OracleDbType.Int32).Value = ids.Item2;
                            command.Parameters.Add("applicationId", OracleDbType.Int32).Value = ids.Item1;
                            command.Parameters.Add("requirementCode", OracleDbType.Varchar2).Value = requirementId;
                            command.Parameters.Add("status", OracleDbType.Varchar2).Value = request.Status;
                            command.Parameters.Add("userId", OracleDbType.Int32).Value = userId;
                            command.Parameters.Add("remarks", OracleDbType.Clob).Value = request.Remarks;
                            command.ExecuteNonQuery();
                        }
                        tx.Commit();
                        return new ApiV1VerificationDto
                        {
                            ItemId = requirementId,
                            VerificationStatus = request.Status,
                            Remarks = request.Remarks
                        };
                    }
                    catch
                    {
                        tx.Rollback();
                        throw;
                    }
                }
            }
        }

        public ApiV1AdminApplicationDto Accept(string reference, int userId)
        {
            return Decide(reference, userId, "ACCEPTED", null);
        }

        public ApiV1AdminApplicationDto Reject(string reference, int userId, string reason)
        {
            if (string.IsNullOrWhiteSpace(reason))
            {
                throw new EpValidationException("Rejection reason is required");
            }
            return Decide(reference, userId, "REJECTED", reason.Trim());
        }

        private ApiV1AdminApplicationDto Decide(
            string reference,
            int userId,
            string decision,
            string reason)
        {
            using (var connection = _factory.Create())
            {
                connection.Open();
                using (var tx = connection.BeginTransaction())
                {
                    try
                    {
                        int applicationId, courseId;
                        string current;
                        using (var command = connection.CreateCommand())
                        {
                            command.Transaction = tx;
                            command.BindByName = true;
                            command.CommandText = @"
SELECT APPLICATION_ID, COURSE_ID, STATUS
  FROM WCWC.EP_APPLICATION
 WHERE APPLICATION_NUMBER=:reference
   FOR UPDATE";
                            command.Parameters.Add("reference", OracleDbType.Varchar2).Value = reference;
                            using (var reader = command.ExecuteReader())
                            {
                                if (!reader.Read())
                                {
                                    throw new EpNotFoundException("Application was not found");
                                }
                                applicationId = Convert.ToInt32(reader["APPLICATION_ID"]);
                                courseId = Convert.ToInt32(reader["COURSE_ID"]);
                                current = Convert.ToString(reader["STATUS"]);
                            }
                        }

                        if (current != "UNDER_REVIEW")
                        {
                            throw new EpConflictException(
                                "Only an application under review can be decided");
                        }

                        using (var command = connection.CreateCommand())
                        {
                            command.Transaction = tx;
                            command.BindByName = true;
                            command.CommandText = @"
SELECT COURSE_ID FROM WCWC.EP_COURSE_CAPACITY
 WHERE COURSE_ID=:courseId FOR UPDATE";
                            command.Parameters.Add("courseId", OracleDbType.Int32).Value = courseId;
                            command.ExecuteScalar();
                        }

                        Execute(connection, tx,
                            "UPDATE WCWC.EP_APPLICATION SET STATUS=:decision,UPDATED_AT=SYSTIMESTAMP WHERE APPLICATION_ID=:id",
                            new KeyValuePair<string, object>("decision", decision),
                            new KeyValuePair<string, object>("id", applicationId));
                        Execute(connection, tx,
                            "UPDATE WCWC.EP_COURSE_CAPACITY SET UNDER_REVIEW_COUNT=GREATEST(0,UNDER_REVIEW_COUNT-1)," +
                            (decision == "ACCEPTED"
                                ? "ACCEPTED_COUNT=ACCEPTED_COUNT+1"
                                : "REJECTED_COUNT=REJECTED_COUNT+1") +
                            ",UPDATED_AT=SYSTIMESTAMP WHERE COURSE_ID=:id",
                            "id", courseId);

                        using (var command = connection.CreateCommand())
                        {
                            command.Transaction = tx;
                            command.BindByName = true;
                            command.CommandText = @"
INSERT INTO WCWC.EP_APPLICATION_DECISION
 (APPLICATION_ID,DECISION,REASON,DECIDED_BY)
VALUES (:applicationId,:decision,:reason,:userId)";
                            command.Parameters.Add("applicationId", OracleDbType.Int32).Value = applicationId;
                            command.Parameters.Add("decision", OracleDbType.Varchar2).Value = decision;
                            command.Parameters.Add("reason", OracleDbType.Clob).Value =
                                string.IsNullOrWhiteSpace(reason) ? (object)DBNull.Value : reason;
                            command.Parameters.Add("userId", OracleDbType.Int32).Value = userId;
                            command.ExecuteNonQuery();
                        }

                        AddHistory(connection, tx, applicationId, "UNDER_REVIEW", decision,
                            "OFFICER", userId, reason, reason);
                        AddAudit(connection, tx, applicationId, decision);
                        tx.Commit();
                        return GetAdminApplication(connection, reference);
                    }
                    catch
                    {
                        tx.Rollback();
                        throw;
                    }
                }
            }
        }

        private ApiV1AdminApplicationDto ChangeStatus(
            string reference,
            string newStatus,
            int userId,
            string reasonEn,
            string action)
        {
            using (var connection = _factory.Create())
            {
                connection.Open();
                using (var tx = connection.BeginTransaction())
                {
                    try
                    {
                        int applicationId, courseId;
                        string current;
                        using (var command = connection.CreateCommand())
                        {
                            command.Transaction = tx;
                            command.BindByName = true;
                            command.CommandText = @"
SELECT APPLICATION_ID,COURSE_ID,STATUS
  FROM WCWC.EP_APPLICATION
 WHERE APPLICATION_NUMBER=:reference FOR UPDATE";
                            command.Parameters.Add("reference", OracleDbType.Varchar2).Value = reference;
                            using (var reader = command.ExecuteReader())
                            {
                                if (!reader.Read()) throw new EpNotFoundException("Application was not found");
                                applicationId = Convert.ToInt32(reader["APPLICATION_ID"]);
                                courseId = Convert.ToInt32(reader["COURSE_ID"]);
                                current = Convert.ToString(reader["STATUS"]);
                            }
                        }
                        if (current != "SUBMITTED")
                        {
                            throw new EpConflictException("Scrutiny can only start from SUBMITTED");
                        }

                        Execute(connection, tx,
                            "UPDATE WCWC.EP_APPLICATION SET STATUS='UNDER_REVIEW',CURRENT_OFFICER_ID=:userId,UPDATED_AT=SYSTIMESTAMP WHERE APPLICATION_ID=:id",
                            new KeyValuePair<string, object>("userId", userId),
                            new KeyValuePair<string, object>("id", applicationId));
                        Execute(connection, tx,
                            "UPDATE WCWC.EP_SCRUTINY SET STATUS='IN_PROGRESS',ASSIGNED_OFFICER_ID=:userId,STARTED_AT=SYSTIMESTAMP WHERE APPLICATION_ID=:id",
                            new KeyValuePair<string, object>("userId", userId),
                            new KeyValuePair<string, object>("id", applicationId));
                        Execute(connection, tx,
                            "UPDATE WCWC.EP_COURSE_CAPACITY SET UNDER_REVIEW_COUNT=UNDER_REVIEW_COUNT+1,UPDATED_AT=SYSTIMESTAMP WHERE COURSE_ID=:id",
                            "id", courseId);
                        AddHistory(connection, tx, applicationId, current, newStatus,
                            "OFFICER", userId, reasonEn, reasonEn);
                        AddAudit(connection, tx, applicationId, action);
                        tx.Commit();
                        return GetAdminApplication(connection, reference);
                    }
                    catch
                    {
                        tx.Rollback();
                        throw;
                    }
                }
            }
        }

        // ---------- submission helpers ----------

        private sealed class LockedCourse
        {
            public int ProgrammeId;
            public int CourseId;
            public bool RegistrationOpen;
            public int ReceivedCount;
            public int ApprovedLimit;
            public bool PermanentlyClosed;
        }

        private static void ValidateSubmission(ApiV1SubmitApplicationRequest request)
        {
            if (request == null ||
                string.IsNullOrWhiteSpace(request.IdempotencyKey) ||
                string.IsNullOrWhiteSpace(request.MobileVerificationChallengeId) ||
                string.IsNullOrWhiteSpace(request.ProgrammeCode) ||
                string.IsNullOrWhiteSpace(request.CourseSlug) ||
                request.Applicant == null ||
                !request.DeclarationAccepted)
            {
                throw new EpValidationException("Application payload is incomplete");
            }
        }

        private static void ConsumeRegistrationOtp(
            OracleConnection connection,
            OracleTransaction tx,
            int applicationId,
            string mobileNumber,
            string challengeReference)
        {
            var mobile = NormalizeMobile(mobileNumber);
            var challengeId = ParseChallengeId(challengeReference);
            if (mobile == null || challengeId == null)
                throw new EpValidationException("Mobile verification is required");

            object verifiedChallenge;
            using (var command = connection.CreateCommand())
            {
                command.Transaction = tx;
                command.BindByName = true;
                command.CommandText = @"
SELECT CHALLENGE_ID
  FROM WCWC.EP_VERIFICATION_CHALLENGE
 WHERE CHALLENGE_ID=:challengeId
   AND APPLICATION_ID IS NULL
   AND MOBILE_NUMBER=:mobile
   AND CHALLENGE_TYPE='APPLICATION_REGISTRATION'
   AND VERIFIED_AT IS NOT NULL
   AND EXPIRES_AT>=SYSTIMESTAMP
 FOR UPDATE";
                command.Parameters.Add("challengeId", OracleDbType.Int32).Value =
                    challengeId.Value;
                command.Parameters.Add("mobile", OracleDbType.Varchar2).Value = mobile;
                verifiedChallenge = command.ExecuteScalar();
            }

            if (verifiedChallenge == null || verifiedChallenge == DBNull.Value)
                throw new EpValidationException(
                    "Mobile verification is missing, expired, or does not match the application");

            Execute(connection, tx, @"
UPDATE WCWC.EP_VERIFICATION_CHALLENGE
   SET APPLICATION_ID=:applicationId
 WHERE CHALLENGE_ID=:challengeId
   AND APPLICATION_ID IS NULL",
                new KeyValuePair<string, object>("applicationId", applicationId),
                new KeyValuePair<string, object>("challengeId", challengeId.Value));
        }

        private LockedCourse LockCourse(
            OracleConnection connection,
            OracleTransaction tx,
            string programmeCode,
            string slug)
        {
            using (var command = connection.CreateCommand())
            {
                command.Transaction = tx;
                command.BindByName = true;
                command.CommandText = @"
SELECT p.PROGRAMME_ID,c.COURSE_ID,p.REGISTRATION_ENABLED,
       cap.RECEIVED_COUNT,cap.APPROVED_APPLICATION_LIMIT,cap.PERMANENTLY_CLOSED
  FROM WCWC.EP_PROGRAMME p
  JOIN WCWC.EP_COURSE c ON c.PROGRAMME_ID=p.PROGRAMME_ID
  JOIN WCWC.EP_COURSE_CAPACITY cap ON cap.COURSE_ID=c.COURSE_ID
 WHERE p.PROGRAMME_CODE=:programmeCode AND c.SLUG=:slug
   AND p.IS_ACTIVE=1 AND c.IS_ACTIVE=1
 FOR UPDATE OF cap.COURSE_ID";
                command.Parameters.Add("programmeCode", OracleDbType.Varchar2).Value = programmeCode.Trim();
                command.Parameters.Add("slug", OracleDbType.Varchar2).Value = slug.Trim();
                using (var reader = command.ExecuteReader())
                {
                    if (!reader.Read())
                        throw new EpNotFoundException("Programme or course was not found");
                    return new LockedCourse
                    {
                        ProgrammeId = Convert.ToInt32(reader["PROGRAMME_ID"]),
                        CourseId = Convert.ToInt32(reader["COURSE_ID"]),
                        RegistrationOpen = Convert.ToInt32(reader["REGISTRATION_ENABLED"]) == 1,
                        ReceivedCount = Convert.ToInt32(reader["RECEIVED_COUNT"]),
                        ApprovedLimit = Convert.ToInt32(reader["APPROVED_APPLICATION_LIMIT"]),
                        PermanentlyClosed = Convert.ToInt32(reader["PERMANENTLY_CLOSED"]) == 1
                    };
                }
            }
        }

        private static void EnsureNoDuplicateApplication(
            OracleConnection connection,
            OracleTransaction tx,
            LockedCourse course,
            string mobileNumber)
        {
            var mobile = NormalizeMobile(mobileNumber);
            if (mobile == null)
                throw new EpValidationException("A valid mobile number is required");

            using (var command = connection.CreateCommand())
            {
                command.Transaction = tx;
                command.BindByName = true;
                command.CommandText = @"
SELECT COUNT(*)
  FROM WCWC.EP_APPLICATION a
  JOIN WCWC.EP_APPLICANT ap ON ap.APPLICATION_ID=a.APPLICATION_ID
 WHERE a.PROGRAMME_ID=:programmeId
   AND a.COURSE_ID=:courseId
   AND ap.MOBILE_NUMBER=:mobile";
                command.Parameters.Add("programmeId", OracleDbType.Int32).Value =
                    course.ProgrammeId;
                command.Parameters.Add("courseId", OracleDbType.Int32).Value =
                    course.CourseId;
                command.Parameters.Add("mobile", OracleDbType.Varchar2).Value = mobile;
                if (Convert.ToInt32(command.ExecuteScalar()) > 0)
                    throw new EpConflictException(
                        "This mobile number already has an application for the selected programme and course");
            }
        }

        private static void EnsureMandatoryDocuments(
            OracleConnection connection,
            OracleTransaction tx,
            int courseId,
            IList<ApiV1DocumentMetadata> documents)
        {
            var expected = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            using (var command = connection.CreateCommand())
            {
                command.Transaction = tx;
                command.BindByName = true;
                command.CommandText = @"
SELECT REQUIREMENT_ID_CODE
  FROM WCWC.EP_DOCUMENT_REQUIREMENT
 WHERE COURSE_ID=:courseId
 ORDER BY DISPLAY_ORDER";
                command.Parameters.Add("courseId", OracleDbType.Int32).Value = courseId;
                using (var reader = command.ExecuteReader())
                    while (reader.Read())
                        expected.Add(Convert.ToString(reader["REQUIREMENT_ID_CODE"]));
            }

            var provided = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var document in documents ?? new List<ApiV1DocumentMetadata>())
            {
                if (string.IsNullOrWhiteSpace(document.DocRequirementId))
                    throw new EpValidationException("Document requirement ID is required");
                provided.Add(document.DocRequirementId.Trim());
            }

            var missing = expected.Where(code => !provided.Contains(code)).ToList();
            if (missing.Count > 0)
                throw new EpValidationException(
                    "All required documents must be uploaded before submission");
        }

        private static int InsertApplication(
            OracleConnection connection,
            OracleTransaction tx,
            LockedCourse course)
        {
            using (var command = connection.CreateCommand())
            {
                command.Transaction = tx;
                command.BindByName = true;
                command.CommandText = @"
INSERT INTO WCWC.EP_APPLICATION
 (PROGRAMME_ID,COURSE_ID,APPLICATION_NUMBER,STATUS)
VALUES (:programmeId,:courseId,'PENDING','SUBMITTED')
RETURNING APPLICATION_ID INTO :id";
                command.Parameters.Add("programmeId", OracleDbType.Int32).Value = course.ProgrammeId;
                command.Parameters.Add("courseId", OracleDbType.Int32).Value = course.CourseId;
                var id = command.Parameters.Add("id", OracleDbType.Int32);
                id.Direction = ParameterDirection.Output;
                command.ExecuteNonQuery();
                return int.Parse(Convert.ToString(id.Value));
            }
        }

        private static void SetApplicationNumber(
            OracleConnection connection, OracleTransaction tx, int id, string number)
        {
            Execute(connection, tx,
                "UPDATE WCWC.EP_APPLICATION SET APPLICATION_NUMBER=:applicationNumber WHERE APPLICATION_ID=:id",
                new KeyValuePair<string, object>("applicationNumber", number),
                new KeyValuePair<string, object>("id", id));
        }

        private static void InsertApplicant(
            OracleConnection connection,
            OracleTransaction tx,
            int applicationId,
            ApiV1ApplicantRequest applicant)
        {
            DateTime dob;
            if (!DateTime.TryParse(applicant.DateOfBirthIso, out dob))
                throw new EpValidationException("Invalid date of birth");
            var age = DateTime.Today.Year - dob.Year;
            if (dob.Date > DateTime.Today.AddYears(-age)) age--;

            using (var command = connection.CreateCommand())
            {
                command.Transaction = tx;
                command.BindByName = true;
                command.CommandText = @"
INSERT INTO WCWC.EP_APPLICANT
 (APPLICATION_ID,FULL_NAME,MOBILE_NUMBER,EMAIL,ADDRESS,DOB,GENDER,
  HIGHEST_EDUCATION_CODE,CLAIMED_CITY_CODE,PIN_CODE,RESIDENCE_PROOF_TYPE,
  CALCULATED_AGE)
VALUES
 (:applicationId,:name,:mobile,:email,:address,:dob,:gender,
  :education,:city,:pin,:proof,:age)";
                command.Parameters.Add("applicationId", OracleDbType.Int32).Value = applicationId;
                command.Parameters.Add("name", OracleDbType.NVarchar2).Value = applicant.FullName;
                command.Parameters.Add("mobile", OracleDbType.Varchar2).Value = applicant.MobileNumber;
                command.Parameters.Add("email", OracleDbType.Varchar2).Value = DbValue(applicant.EmailAddress);
                command.Parameters.Add("address", OracleDbType.Clob).Value = applicant.AddressLine;
                command.Parameters.Add("dob", OracleDbType.Date).Value = dob.Date;
                command.Parameters.Add("gender", OracleDbType.Varchar2).Value = applicant.GenderCode;
                command.Parameters.Add("education", OracleDbType.Varchar2).Value = applicant.HighestEducationCode;
                command.Parameters.Add("city", OracleDbType.Varchar2).Value = applicant.ClaimedCityCode;
                command.Parameters.Add("pin", OracleDbType.Varchar2).Value = applicant.PinCode;
                command.Parameters.Add("proof", OracleDbType.Varchar2).Value = applicant.ResidenceProofType;
                command.Parameters.Add("age", OracleDbType.Int32).Value = age;
                command.ExecuteNonQuery();
            }
        }

        private static void InsertEligibility(
            OracleConnection connection,
            OracleTransaction tx,
            int applicationId,
            IList<ApiV1EligibilityAnswer> responses)
        {
            foreach (var response in responses ?? new List<ApiV1EligibilityAnswer>())
            {
                Execute(connection, tx, @"
INSERT INTO WCWC.EP_ELIGIBILITY_RESPONSE
 (APPLICATION_ID,CRITERION_ID,RESPONSE_VALUE)
SELECT :applicationId,CRITERION_ID,:answer
  FROM WCWC.EP_ELIGIBILITY_CRITERION
 WHERE CRITERION_CODE=:criterionCode",
                    new KeyValuePair<string, object>("applicationId", applicationId),
                    new KeyValuePair<string, object>("answer", response.AnswerCode),
                    new KeyValuePair<string, object>("criterionCode", response.CriterionId));
            }
        }

        private static void InsertDocuments(
            OracleConnection connection,
            OracleTransaction tx,
            int applicationId,
            ApiV1SubmitApplicationRequest request,
            EpDocumentStorageService documentStorage)
        {
            var fileOrdinal = 0;
            foreach (var document in request.Documents ?? new List<ApiV1DocumentMetadata>())
            {
                fileOrdinal++;
                if (string.IsNullOrWhiteSpace(document.UploadId))
                    throw new EpValidationException("Document must be uploaded before submission");

                Guid uploadId;
                if (!Guid.TryParseExact(document.UploadId, "N", out uploadId))
                    throw new EpValidationException("Invalid document upload ID");

                string storageName;
                string quarantinePath;
                string originalFileName;
                string contentType;
                long fileSize;
                string hash;
                using (var upload = connection.CreateCommand())
                {
                    upload.Transaction = tx;
                    upload.BindByName = true;
                    upload.CommandText = @"
SELECT STORAGE_FILENAME,QUARANTINE_PATH,ORIGINAL_FILENAME,CONTENT_TYPE,
       FILE_SIZE_BYTES,SHA256_HASH
  FROM WCWC.EP_UPLOAD_SESSION
 WHERE UPLOAD_ID=:uploadId
   AND PROGRAMME_CODE=:programmeCode
   AND DOC_REQUIREMENT_ID_CODE=:docRequirementId
   AND STATUS='QUARANTINED'
   AND EXPIRES_AT>SYSTIMESTAMP
 FOR UPDATE";
                    upload.Parameters.Add("uploadId", OracleDbType.Raw).Value =
                        uploadId.ToByteArray();
                    upload.Parameters.Add("programmeCode", OracleDbType.Varchar2).Value =
                        request.ProgrammeCode.Trim().ToUpperInvariant();
                    upload.Parameters.Add("docRequirementId", OracleDbType.Varchar2).Value =
                        document.DocRequirementId;
                    using (var reader = upload.ExecuteReader())
                    {
                        if (!reader.Read())
                            throw new EpValidationException(
                                "Uploaded document is missing, expired, or does not belong to this course");
                        storageName = Convert.ToString(reader["STORAGE_FILENAME"]);
                        quarantinePath = Convert.ToString(reader["QUARANTINE_PATH"]);
                        originalFileName = Convert.ToString(reader["ORIGINAL_FILENAME"]);
                        contentType = Convert.ToString(reader["CONTENT_TYPE"]);
                        fileSize = Convert.ToInt64(reader["FILE_SIZE_BYTES"]);
                        hash = Convert.ToString(reader["SHA256_HASH"]);
                    }
                }

                var relative = documentStorage.Finalize(
                    quarantinePath,
                    request.ProgrammeCode,
                    applicationId.ToString("D6"),
                    storageName);
                using (var command = connection.CreateCommand())
                {
                    command.Transaction = tx;
                    command.BindByName = true;
                    command.CommandText = @"
INSERT INTO WCWC.EP_APPLICATION_DOCUMENT
 (APPLICATION_ID,DOCUMENT_REQUIREMENT_ID,DOCUMENT_CODE,
  ORIGINAL_DISPLAY_FILENAME,STORAGE_FILENAME,FTP_RELATIVE_PATH,CONTENT_TYPE,
  FILE_SIZE_BYTES,SHA256_HASH,UPLOAD_STATUS,SCAN_STATUS,VERIFICATION_STATUS)
SELECT :applicationId,DOCUMENT_REQUIREMENT_ID,REQUIREMENT_CODE,
       :originalFile,:storageFile,:relativePath,:contentType,:fileSize,:hashDigest,
       'PENDING','PENDING','PENDING'
  FROM WCWC.EP_DOCUMENT_REQUIREMENT
 WHERE REQUIREMENT_ID_CODE=:requirementCode";
                    command.Parameters.Add("applicationId", OracleDbType.Int32).Value = applicationId;
                    command.Parameters.Add("originalFile", OracleDbType.Varchar2).Value = originalFileName;
                    command.Parameters.Add("storageFile", OracleDbType.Varchar2).Value = storageName;
                    command.Parameters.Add("relativePath", OracleDbType.Varchar2).Value = relative;
                    command.Parameters.Add("contentType", OracleDbType.Varchar2).Value = contentType;
                    command.Parameters.Add("fileSize", OracleDbType.Int64).Value = fileSize;
                    command.Parameters.Add("hashDigest", OracleDbType.Varchar2).Value = hash;
                    command.Parameters.Add("requirementCode", OracleDbType.Varchar2).Value = document.DocRequirementId;
                    command.ExecuteNonQuery();
                }

                Execute(connection, tx, @"
UPDATE WCWC.EP_UPLOAD_SESSION
   SET STATUS='CONSUMED',
       CONSUMED_BY_APPLICATION_ID=:applicationId,
       CONSUMED_AT=SYSTIMESTAMP
 WHERE UPLOAD_ID=:uploadId",
                    new KeyValuePair<string, object>("applicationId", applicationId),
                    new KeyValuePair<string, object>("uploadId", uploadId.ToByteArray()));
            }
        }

        private static void InsertDeclaration(
            OracleConnection connection, OracleTransaction tx, int applicationId)
        {
            Execute(connection, tx, @"
INSERT INTO WCWC.EP_DECLARATION
 (APPLICATION_ID,DECLARATION_CODE,ACCEPTED,ACCEPTED_AT)
VALUES (:applicationId,'PORTAL_TERMS',1,SYSTIMESTAMP)",
                "applicationId", applicationId);
        }

        private static void InsertScrutiny(
            OracleConnection connection, OracleTransaction tx, int applicationId)
        {
            Execute(connection, tx,
                "INSERT INTO WCWC.EP_SCRUTINY (APPLICATION_ID,STATUS) VALUES (:id,'PENDING')",
                "id", applicationId);
        }

        private static void UpdateCapacity(
            OracleConnection connection, OracleTransaction tx, int courseId, int count)
        {
            Execute(connection, tx, @"
UPDATE WCWC.EP_COURSE_CAPACITY
   SET RECEIVED_COUNT=:count,
       PERMANENTLY_CLOSED=CASE WHEN :count>=APPROVED_APPLICATION_LIMIT THEN 1 ELSE 0 END,
       UPDATED_AT=SYSTIMESTAMP
 WHERE COURSE_ID=:courseId",
                new KeyValuePair<string, object>("count", count),
                new KeyValuePair<string, object>("courseId", courseId));
        }

        // ---------- query helpers ----------

        private ApiV1AcknowledgementDto AckInternal(
            OracleConnection connection,
            OracleTransaction tx,
            string applicationNumber)
        {
            using (var command = connection.CreateCommand())
            {
                command.Transaction = tx;
                command.BindByName = true;
                command.CommandText = @"
SELECT a.APPLICATION_NUMBER,p.PROGRAMME_CODE,p.NAME_MR PROGRAMME_NAME_MR,
       p.NAME_EN PROGRAMME_NAME_EN,c.COURSE_CODE,c.SLUG,c.NAME_EN COURSE_NAME,
       ap.FULL_NAME,a.SUBMITTED_AT,a.STATUS
  FROM WCWC.EP_APPLICATION a
  JOIN WCWC.EP_PROGRAMME p ON p.PROGRAMME_ID=a.PROGRAMME_ID
  JOIN WCWC.EP_COURSE c ON c.COURSE_ID=a.COURSE_ID
  JOIN WCWC.EP_APPLICANT ap ON ap.APPLICATION_ID=a.APPLICATION_ID
 WHERE a.APPLICATION_NUMBER=:applicationNumber";
                command.Parameters.Add("applicationNumber", OracleDbType.Varchar2).Value =
                    applicationNumber;
                using (var reader = command.ExecuteReader())
                {
                    if (!reader.Read()) throw new EpNotFoundException("Application was not found");
                    return new ApiV1AcknowledgementDto
                    {
                        ApplicationNumber = Convert.ToString(reader["APPLICATION_NUMBER"]),
                        ProgrammeCode = Convert.ToString(reader["PROGRAMME_CODE"]),
                        ProgrammeNameMr = Convert.ToString(reader["PROGRAMME_NAME_MR"]),
                        ProgrammeNameEn = Convert.ToString(reader["PROGRAMME_NAME_EN"]),
                        CourseCode = Convert.ToString(reader["COURSE_CODE"]),
                        CourseSlug = Convert.ToString(reader["SLUG"]),
                        CourseName = Convert.ToString(reader["COURSE_NAME"]),
                        ApplicantDisplayName = Convert.ToString(reader["FULL_NAME"]),
                        SubmittedAtIso = Convert.ToDateTime(reader["SUBMITTED_AT"]).ToUniversalTime().ToString("o"),
                        Status = Convert.ToString(reader["STATUS"])
                    };
                }
            }
        }

        private ApiV1TrackingDto TrackInternal(
            OracleConnection connection, OracleTransaction tx, int applicationId)
        {
            using (var command = connection.CreateCommand())
            {
                command.Transaction = tx;
                command.BindByName = true;
                command.CommandText = @"
SELECT a.APPLICATION_NUMBER,p.PROGRAMME_CODE,c.COURSE_CODE,c.NAME_EN COURSE_NAME,
       a.SUBMITTED_AT,a.STATUS,d.DECIDED_AT,d.REASON
  FROM WCWC.EP_APPLICATION a
  JOIN WCWC.EP_PROGRAMME p ON p.PROGRAMME_ID=a.PROGRAMME_ID
  JOIN WCWC.EP_COURSE c ON c.COURSE_ID=a.COURSE_ID
  LEFT JOIN WCWC.EP_APPLICATION_DECISION d ON d.APPLICATION_ID=a.APPLICATION_ID
 WHERE a.APPLICATION_ID=:applicationId";
                command.Parameters.Add("applicationId", OracleDbType.Int32).Value = applicationId;
                ApiV1TrackingDto result;
                using (var reader = command.ExecuteReader())
                {
                    if (!reader.Read()) throw new EpNotFoundException("Application was not found");
                    result = new ApiV1TrackingDto
                    {
                        ApplicationNumber = Convert.ToString(reader["APPLICATION_NUMBER"]),
                        ProgrammeCode = Convert.ToString(reader["PROGRAMME_CODE"]),
                        CourseCode = Convert.ToString(reader["COURSE_CODE"]),
                        CourseName = Convert.ToString(reader["COURSE_NAME"]),
                        SubmittedAtIso = Convert.ToDateTime(reader["SUBMITTED_AT"]).ToUniversalTime().ToString("o"),
                        Status = Convert.ToString(reader["STATUS"]),
                        DecisionAtIso = NullableDateIso(reader["DECIDED_AT"]),
                        RejectionReasonEn = reader["REASON"] == DBNull.Value ? null : Convert.ToString(reader["REASON"]),
                        RejectionReasonMr = reader["REASON"] == DBNull.Value ? null : Convert.ToString(reader["REASON"]),
                        StatusHistory = new List<ApiV1StatusHistoryDto>()
                    };
                }
                using (var history = connection.CreateCommand())
                {
                    history.Transaction = tx;
                    history.BindByName = true;
                    history.CommandText = @"
SELECT FROM_STATUS,TO_STATUS,CHANGED_AT,REASON_EN,REASON_MR
  FROM WCWC.EP_STATUS_HISTORY
 WHERE APPLICATION_ID=:applicationId ORDER BY CHANGED_AT,STATUS_HISTORY_ID";
                    history.Parameters.Add("applicationId", OracleDbType.Int32).Value = applicationId;
                    using (var reader = history.ExecuteReader())
                    {
                        while (reader.Read())
                            result.StatusHistory.Add(new ApiV1StatusHistoryDto
                            {
                                FromStatus = NullString(reader["FROM_STATUS"]),
                                ToStatus = Convert.ToString(reader["TO_STATUS"]),
                                ChangedAtIso = Convert.ToDateTime(reader["CHANGED_AT"]).ToUniversalTime().ToString("o"),
                                RemarksEn = NullString(reader["REASON_EN"]),
                                RemarksMr = NullString(reader["REASON_MR"])
                            });
                    }
                }
                return result;
            }
        }

        private static Tuple<string, string> ReadIdempotency(
            OracleConnection connection, OracleTransaction tx, string key)
        {
            using (var command = connection.CreateCommand())
            {
                command.Transaction = tx;
                command.BindByName = true;
                command.CommandText = @"
SELECT REQUEST_HASH,APPLICATION_NUMBER
  FROM WCWC.EP_IDEMPOTENCY
 WHERE IDEMPOTENCY_KEY=:key FOR UPDATE";
                command.Parameters.Add("key", OracleDbType.Varchar2).Value = key;
                using (var reader = command.ExecuteReader())
                {
                    if (!reader.Read()) return null;
                    return Tuple.Create(Convert.ToString(reader["REQUEST_HASH"]),
                        NullString(reader["APPLICATION_NUMBER"]));
                }
            }
        }

        private static void ReserveIdempotency(
            OracleConnection connection, OracleTransaction tx, string key, string hash)
        {
            Execute(connection, tx, @"
INSERT INTO WCWC.EP_IDEMPOTENCY
 (IDEMPOTENCY_KEY,STATUS,REQUEST_HASH,EXPIRES_AT)
VALUES (:key,'IN_PROGRESS',:hash,SYSTIMESTAMP+INTERVAL '1' DAY)",
                new KeyValuePair<string, object>("key", key),
                new KeyValuePair<string, object>("hash", hash));
        }

        private static void CompleteIdempotency(
            OracleConnection connection, OracleTransaction tx, string key, int appId, string number)
        {
            Execute(connection, tx, @"
UPDATE WCWC.EP_IDEMPOTENCY
   SET STATUS='COMPLETED',APPLICATION_ID=:applicationId,
       APPLICATION_NUMBER=:applicationNumber,COMPLETED_AT=SYSTIMESTAMP
 WHERE IDEMPOTENCY_KEY=:key",
                new KeyValuePair<string, object>("applicationId", appId),
                new KeyValuePair<string, object>("applicationNumber", number),
                new KeyValuePair<string, object>("key", key));
        }

        // ---------- admin/auth helpers ----------

        private static ISet<string> AllowedAccountStatuses()
        {
            return new HashSet<string>(
                new[] { "ACTIVE", "DISABLED", "LOCKED_TEMP", "PASSWORD_RESET_REQUIRED" },
                StringComparer.OrdinalIgnoreCase);
        }

        private static void ValidatePasswordPolicy(string password)
        {
            if (string.IsNullOrWhiteSpace(password) || password.Length < 8)
                throw new EpValidationException(
                    "Password must be at least 8 characters long");
        }

        private static int InsertAdminUser(
            OracleConnection connection,
            OracleTransaction tx,
            ApiV1CreateAdminUserRequest request,
            string accountStatus,
            byte[] saltBytes)
        {
            using (var command = connection.CreateCommand())
            {
                command.Transaction = tx;
                command.BindByName = true;
                command.CommandText = @"
INSERT INTO WCWC.EP_ADMIN_USER
 (USERNAME,PASSWORD_HASH,PASSWORD_SALT,DISPLAY_NAME,DISPLAY_NAME_MR,
  DISPLAY_NAME_EN,ACCOUNT_STATUS,DEPARTMENT_CODE,PERMISSION_VERSION,IS_SYNTHETIC)
VALUES
 (:username,:hash,:salt,:display,:displayMr,:displayEn,:status,:departmentCode,1,0)
RETURNING ADMIN_USER_ID INTO :id";
                command.Parameters.Add("username", OracleDbType.Varchar2).Value =
                    request.Username.Trim();
                command.Parameters.Add("hash", OracleDbType.Varchar2).Value =
                    HashPassword(request.InitialPassword, saltBytes);
                command.Parameters.Add("salt", OracleDbType.Varchar2).Value =
                    Convert.ToBase64String(saltBytes);
                command.Parameters.Add("display", OracleDbType.Varchar2).Value =
                    request.DisplayNameEn.Trim();
                command.Parameters.Add("displayMr", OracleDbType.NVarchar2).Value =
                    DbValue(request.DisplayNameMr);
                command.Parameters.Add("displayEn", OracleDbType.Varchar2).Value =
                    request.DisplayNameEn.Trim();
                command.Parameters.Add("status", OracleDbType.Varchar2).Value = accountStatus;
                command.Parameters.Add("departmentCode", OracleDbType.Varchar2).Value =
                    (object)(string.IsNullOrWhiteSpace(request.DepartmentCode)
                        ? "WCD"
                        : request.DepartmentCode.Trim().ToUpperInvariant());
                var id = command.Parameters.Add("id", OracleDbType.Int32);
                id.Direction = ParameterDirection.Output;
                command.ExecuteNonQuery();
                return int.Parse(Convert.ToString(id.Value));
            }
        }

        private static void ReplaceUserRoles(
            OracleConnection connection,
            OracleTransaction tx,
            int userId,
            IList<string> roleCodes,
            bool requireAtLeastOne)
        {
            var normalized = (roleCodes ?? new List<string>())
                .Where(code => !string.IsNullOrWhiteSpace(code))
                .Select(code => code.Trim().ToUpperInvariant())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            if (requireAtLeastOne && normalized.Count == 0)
                throw new EpValidationException("At least one role is required");

            var roleIds = ResolveRoleIds(connection, tx, normalized);
            if (requireAtLeastOne && roleIds.Count == 0)
                throw new EpValidationException("No valid roles were provided");
            if (roleIds.Count != normalized.Count)
                throw new EpValidationException("One or more role codes are invalid");

            Execute(connection, tx,
                "DELETE FROM WCWC.EP_USER_ROLE WHERE ADMIN_USER_ID=:userId",
                "userId", userId);
            foreach (var roleId in roleIds)
            {
                Execute(connection, tx, @"
INSERT INTO WCWC.EP_USER_ROLE (ADMIN_USER_ID,ROLE_ID)
VALUES (:userId,:roleId)",
                    new KeyValuePair<string, object>("userId", userId),
                    new KeyValuePair<string, object>("roleId", roleId));
            }
        }

        private static void ReplaceUserProgrammes(
            OracleConnection connection,
            OracleTransaction tx,
            int userId,
            IList<string> programmeCodes,
            bool requireAtLeastOne)
        {
            var normalized = (programmeCodes ?? new List<string>())
                .Where(code => !string.IsNullOrWhiteSpace(code))
                .Select(code => code.Trim().ToUpperInvariant())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            if (requireAtLeastOne && normalized.Count == 0)
                throw new EpValidationException("At least one programme is required");

            var programmeIds = ResolveProgrammeIds(connection, tx, normalized);
            if (requireAtLeastOne && programmeIds.Count == 0)
                throw new EpValidationException("No valid programmes were provided");
            if (programmeIds.Count != normalized.Count)
                throw new EpValidationException("One or more programme codes are invalid");

            Execute(connection, tx,
                "DELETE FROM WCWC.EP_PROGRAMME_ACCESS WHERE ADMIN_USER_ID=:userId",
                "userId", userId);
            foreach (var programmeId in programmeIds)
            {
                Execute(connection, tx, @"
INSERT INTO WCWC.EP_PROGRAMME_ACCESS (ADMIN_USER_ID,PROGRAMME_ID)
VALUES (:userId,:programmeId)",
                    new KeyValuePair<string, object>("userId", userId),
                    new KeyValuePair<string, object>("programmeId", programmeId));
            }
        }

        private static IList<int> ResolveRoleIds(
            OracleConnection connection,
            OracleTransaction tx,
            IList<string> roleCodes)
        {
            var ids = new List<int>();
            foreach (var roleCode in roleCodes)
            {
                using (var command = connection.CreateCommand())
                {
                    command.Transaction = tx;
                    command.BindByName = true;
                    command.CommandText = @"
SELECT ROLE_ID
  FROM WCWC.EP_ROLE
 WHERE ROLE_CODE=:code
   AND IS_ACTIVE=1";
                    command.Parameters.Add("code", OracleDbType.Varchar2).Value = roleCode;
                    var value = command.ExecuteScalar();
                    if (value != null && value != DBNull.Value)
                        ids.Add(Convert.ToInt32(value));
                }
            }
            return ids;
        }

        private static IList<int> ResolveProgrammeIds(
            OracleConnection connection,
            OracleTransaction tx,
            IList<string> programmeCodes)
        {
            var ids = new List<int>();
            foreach (var programmeCode in programmeCodes)
            {
                using (var command = connection.CreateCommand())
                {
                    command.Transaction = tx;
                    command.BindByName = true;
                    command.CommandText = @"
SELECT PROGRAMME_ID
  FROM WCWC.EP_PROGRAMME
 WHERE PROGRAMME_CODE=:code
   AND PARENT_PROGRAMME_ID IS NULL
   AND IS_ACTIVE=1";
                    command.Parameters.Add("code", OracleDbType.Varchar2).Value = programmeCode;
                    var value = command.ExecuteScalar();
                    if (value != null && value != DBNull.Value)
                        ids.Add(Convert.ToInt32(value));
                }
            }
            return ids;
        }

        private int EnsureSyntheticUser(OracleConnection connection)
        {
            var username = ConfigurationManager.AppSettings["Ep_SyntheticAdminUsername"] ?? "test.officer";
            using (var find = connection.CreateCommand())
            {
                find.BindByName = true;
                find.CommandText = "SELECT ADMIN_USER_ID FROM WCWC.EP_ADMIN_USER WHERE USERNAME=:username";
                find.Parameters.Add("username", OracleDbType.Varchar2).Value = username;
                var existing = find.ExecuteScalar();
                if (existing != null && existing != DBNull.Value)
                {
                    var existingId = int.Parse(Convert.ToString(existing));
                    ExecuteSyntheticUserLinks(connection, existingId);
                    return existingId;
                }
            }

            var password = ConfigurationManager.AppSettings["Ep_SyntheticAdminPassword"] ?? "Test@1234";
            var saltBytes = new byte[16];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(saltBytes);
            var salt = Convert.ToBase64String(saltBytes);
            var passwordHash = HashPassword(password, saltBytes);
            using (var command = connection.CreateCommand())
            {
                command.BindByName = true;
                command.CommandText = @"
INSERT INTO WCWC.EP_ADMIN_USER
 (USERNAME,PASSWORD_HASH,PASSWORD_SALT,DISPLAY_NAME,DISPLAY_NAME_MR,
  DISPLAY_NAME_EN,ACCOUNT_STATUS,DEPARTMENT_CODE,PERMISSION_VERSION,IS_SYNTHETIC)
VALUES
 (:username,:hash,:salt,:display,:displayMr,
  'Departmental Test Officer','ACTIVE','WCD',1,1)
RETURNING ADMIN_USER_ID INTO :id";
                command.Parameters.Add("username", OracleDbType.Varchar2).Value = username;
                command.Parameters.Add("hash", OracleDbType.Varchar2).Value = passwordHash;
                command.Parameters.Add("salt", OracleDbType.Varchar2).Value = salt;
                command.Parameters.Add("display", OracleDbType.Varchar2).Value = "Departmental Test Officer";
                command.Parameters.Add("displayMr", OracleDbType.NVarchar2).Value =
                    "विभागीय परीक्षण अधिकारी";
                var id = command.Parameters.Add("id", OracleDbType.Int32);
                id.Direction = ParameterDirection.Output;
                command.ExecuteNonQuery();
                var userId = int.Parse(Convert.ToString(id.Value));
                ExecuteSyntheticUserLinks(connection, userId);
                return userId;
            }
        }

        private static void ExecuteSyntheticUserLinks(
            OracleConnection connection, int userId)
        {
            using (var updateNames = connection.CreateCommand())
            {
                updateNames.BindByName = true;
                updateNames.CommandText = @"
UPDATE WCWC.EP_ADMIN_USER
   SET DISPLAY_NAME_MR=:displayMr,
       DISPLAY_NAME_EN='Departmental Test Officer'
 WHERE ADMIN_USER_ID=:userId";
                updateNames.Parameters.Add("displayMr", OracleDbType.NVarchar2).Value =
                    "विभागीय परीक्षण अधिकारी";
                updateNames.Parameters.Add("userId", OracleDbType.Int32).Value = userId;
                updateNames.ExecuteNonQuery();
            }
            Execute(connection, null, @"
INSERT INTO WCWC.EP_USER_ROLE (ADMIN_USER_ID,ROLE_ID)
SELECT :userId,r.ROLE_ID
  FROM WCWC.EP_ROLE r
 WHERE r.ROLE_CODE='DEPARTMENT_ADMIN'
   AND NOT EXISTS (
     SELECT 1 FROM WCWC.EP_USER_ROLE ur
      WHERE ur.ADMIN_USER_ID=:userId AND ur.ROLE_ID=r.ROLE_ID)",
                "userId", userId);
            Execute(connection, null, @"
INSERT INTO WCWC.EP_PROGRAMME_ACCESS (ADMIN_USER_ID,PROGRAMME_ID)
SELECT :userId,p.PROGRAMME_ID
  FROM WCWC.EP_PROGRAMME p
 WHERE p.PROGRAMME_CODE='SMKC-WCD-SKILL-2026'
   AND NOT EXISTS (
     SELECT 1 FROM WCWC.EP_PROGRAMME_ACCESS pa
      WHERE pa.ADMIN_USER_ID=:userId AND pa.PROGRAMME_ID=p.PROGRAMME_ID)",
                "userId", userId);
        }

        private static int AuthenticateDatabaseUser(
            OracleConnection connection, string username, string password)
        {
            using (var command = connection.CreateCommand())
            {
                command.BindByName = true;
                command.CommandText = @"
SELECT ADMIN_USER_ID,PASSWORD_HASH,PASSWORD_SALT,ACCOUNT_STATUS
  FROM WCWC.EP_ADMIN_USER
 WHERE LOWER(USERNAME)=LOWER(:username)";
                command.Parameters.Add("username", OracleDbType.Varchar2).Value = username;
                using (var reader = command.ExecuteReader())
                {
                    if (!reader.Read() || Convert.ToString(reader["ACCOUNT_STATUS"]) != "ACTIVE")
                        return 0;
                    var salt = Convert.FromBase64String(Convert.ToString(reader["PASSWORD_SALT"]));
                    var expected = Convert.ToString(reader["PASSWORD_HASH"]);
                    return FixedTimeEquals(expected, HashPassword(password, salt))
                        ? Convert.ToInt32(reader["ADMIN_USER_ID"])
                        : 0;
                }
            }
        }

        private ApiV1AdminUserDto GetAdminUser(
            OracleConnection connection, int userId, bool synthetic)
        {
            var user = new ApiV1AdminUserDto
            {
                UserId = userId,
                AccountStatus = "ACTIVE",
                DepartmentCode = "WCD",
                PermissionVersion = 1,
                IsSynthetic = synthetic,
                Roles = new List<string>(),
                EffectivePermissions = new List<string>(),
                AllowedProgrammeCodes = new List<string>()
            };
            using (var command = connection.CreateCommand())
            {
                command.BindByName = true;
                command.CommandText = @"
SELECT USERNAME,DISPLAY_NAME_MR,DISPLAY_NAME_EN,ACCOUNT_STATUS,
       DEPARTMENT_CODE,PERMISSION_VERSION,IS_SYNTHETIC
  FROM WCWC.EP_ADMIN_USER WHERE ADMIN_USER_ID=:userId";
                command.Parameters.Add("userId", OracleDbType.Int32).Value = userId;
                using (var reader = command.ExecuteReader())
                {
                    if (reader.Read())
                    {
                        user.Username = Convert.ToString(reader["USERNAME"]);
                        user.DisplayNameMr = Convert.ToString(reader["DISPLAY_NAME_MR"]);
                        user.DisplayNameEn = Convert.ToString(reader["DISPLAY_NAME_EN"]);
                        user.AccountStatus = Convert.ToString(reader["ACCOUNT_STATUS"]);
                        user.DepartmentCode = NullString(reader["DEPARTMENT_CODE"]) ?? "WCD";
                        user.PermissionVersion = Convert.ToInt32(reader["PERMISSION_VERSION"]);
                        user.IsSynthetic = Convert.ToInt32(reader["IS_SYNTHETIC"]) == 1;
                    }
                }
            }
            LoadStringList(connection,
                @"SELECT r.ROLE_CODE FROM WCWC.EP_USER_ROLE ur
                  JOIN WCWC.EP_ROLE r ON r.ROLE_ID=ur.ROLE_ID WHERE ur.ADMIN_USER_ID=:userId",
                userId, user.Roles);
            LoadStringList(connection,
                @"SELECT DISTINCT p.PERMISSION_CODE
                  FROM WCWC.EP_USER_ROLE ur
                  JOIN WCWC.EP_ROLE_PERMISSION rp ON rp.ROLE_ID=ur.ROLE_ID
                  JOIN WCWC.EP_PERMISSION p ON p.PERMISSION_ID=rp.PERMISSION_ID
                  WHERE ur.ADMIN_USER_ID=:userId",
                userId, user.EffectivePermissions);
            LoadStringList(connection,
                @"SELECT p.PROGRAMME_CODE FROM WCWC.EP_PROGRAMME_ACCESS pa
                  JOIN WCWC.EP_PROGRAMME p ON p.PROGRAMME_ID=pa.PROGRAMME_ID
                  WHERE pa.ADMIN_USER_ID=:userId",
                userId, user.AllowedProgrammeCodes);
            return user;
        }

        private static void AddLoginAttempt(
            OracleConnection connection, string username, bool success, string reason, string ip)
        {
            Execute(connection, null, @"
INSERT INTO WCWC.EP_LOGIN_ATTEMPT
 (USERNAME,SUCCESS,IP_ADDRESS,FAILURE_REASON)
VALUES (:username,:success,:ip,:reason)",
                new KeyValuePair<string, object>("username", username),
                new KeyValuePair<string, object>("success", success ? 1 : 0),
                new KeyValuePair<string, object>("ip", DbValue(ip)),
                new KeyValuePair<string, object>("reason", DbValue(reason)));
        }

        private static void LoadStringList(
            OracleConnection connection, string sql, int userId, IList<string> target)
        {
            using (var command = connection.CreateCommand())
            {
                command.BindByName = true;
                command.CommandText = sql;
                command.Parameters.Add("userId", OracleDbType.Int32).Value = userId;
                using (var reader = command.ExecuteReader())
                    while (reader.Read()) target.Add(Convert.ToString(reader[0]));
            }
        }

        private Tuple<int, int> ResolveVerificationIds(
            OracleConnection connection, OracleTransaction tx, string reference)
        {
            using (var command = connection.CreateCommand())
            {
                command.Transaction = tx;
                command.BindByName = true;
                command.CommandText = @"
SELECT a.APPLICATION_ID,s.SCRUTINY_ID
  FROM WCWC.EP_APPLICATION a
  JOIN WCWC.EP_SCRUTINY s ON s.APPLICATION_ID=a.APPLICATION_ID
 WHERE a.APPLICATION_NUMBER=:reference AND a.STATUS='UNDER_REVIEW'
 FOR UPDATE";
                command.Parameters.Add("reference", OracleDbType.Varchar2).Value = reference;
                using (var reader = command.ExecuteReader())
                {
                    if (!reader.Read())
                        throw new EpConflictException("Application is not under review");
                    return Tuple.Create(Convert.ToInt32(reader["APPLICATION_ID"]),
                        Convert.ToInt32(reader["SCRUTINY_ID"]));
                }
            }
        }

        private static void ValidateVerification(ApiV1VerificationRequest request)
        {
            var allowed = new HashSet<string>(
                new[] { "PENDING", "VERIFIED", "DISCREPANCY", "NOT_APPLICABLE" });
            if (request == null || !allowed.Contains(request.Status ?? ""))
                throw new EpValidationException("Invalid verification status");
        }

        private ApiV1AdminApplicationDto GetAdminApplication(
            OracleConnection connection, string reference)
        {
            using (var command = connection.CreateCommand())
            {
                command.BindByName = true;
                command.CommandText = @"
SELECT a.APPLICATION_ID,a.APPLICATION_NUMBER,p.PROGRAMME_CODE,
       c.COURSE_ID,c.COURSE_CODE,c.NAME_EN COURSE_NAME,ap.FULL_NAME,
       a.SUBMITTED_AT,a.STATUS,d.DECIDED_AT,d.REASON
  FROM WCWC.EP_APPLICATION a
  JOIN WCWC.EP_PROGRAMME p ON p.PROGRAMME_ID=a.PROGRAMME_ID
  JOIN WCWC.EP_COURSE c ON c.COURSE_ID=a.COURSE_ID
  JOIN WCWC.EP_APPLICANT ap ON ap.APPLICATION_ID=a.APPLICATION_ID
  LEFT JOIN WCWC.EP_APPLICATION_DECISION d ON d.APPLICATION_ID=a.APPLICATION_ID
 WHERE a.APPLICATION_NUMBER=:reference";
                command.Parameters.Add("reference", OracleDbType.Varchar2).Value = reference;
                using (var reader = command.ExecuteReader())
                    return reader.Read() ? MapAdminApplication(reader) : null;
            }
        }

        private static ApiV1AdminApplicationDto MapAdminApplication(OracleDataReader reader)
        {
            var status = Convert.ToString(reader["STATUS"]);
            var reason = NullString(reader["REASON"]);
            return new ApiV1AdminApplicationDto
            {
                ApplicationId = Convert.ToInt32(reader["APPLICATION_ID"]),
                ApplicationNumber = Convert.ToString(reader["APPLICATION_NUMBER"]),
                ProgrammeCode = Convert.ToString(reader["PROGRAMME_CODE"]),
                CourseId = Convert.ToInt32(reader["COURSE_ID"]),
                CourseCode = Convert.ToString(reader["COURSE_CODE"]),
                CourseName = Convert.ToString(reader["COURSE_NAME"]),
                ApplicantName = Convert.ToString(reader["FULL_NAME"]),
                SubmittedAtIso = Convert.ToDateTime(reader["SUBMITTED_AT"]).ToUniversalTime().ToString("o"),
                StatusCode = status,
                DecisionAtIso = NullableDateIso(reader["DECIDED_AT"]),
                RejectionReasonEn = status == "REJECTED" ? reason : null,
                RejectionReasonMr = status == "REJECTED" ? reason : null
            };
        }

        private static ApiV1ApplicantRequest GetApplicant(
            OracleConnection connection, int applicationId)
        {
            using (var command = connection.CreateCommand())
            {
                command.BindByName = true;
                command.CommandText = @"
SELECT FULL_NAME,GENDER,DOB,MOBILE_NUMBER,EMAIL,HIGHEST_EDUCATION_CODE,
       ADDRESS,CLAIMED_CITY_CODE,PIN_CODE,RESIDENCE_PROOF_TYPE
  FROM WCWC.EP_APPLICANT WHERE APPLICATION_ID=:id";
                command.Parameters.Add("id", OracleDbType.Int32).Value = applicationId;
                using (var reader = command.ExecuteReader())
                {
                    if (!reader.Read()) return null;
                    return new ApiV1ApplicantRequest
                    {
                        FullName = Convert.ToString(reader["FULL_NAME"]),
                        GenderCode = Convert.ToString(reader["GENDER"]),
                        DateOfBirthIso = Convert.ToDateTime(reader["DOB"]).ToString("yyyy-MM-dd"),
                        MobileNumber = Convert.ToString(reader["MOBILE_NUMBER"]),
                        EmailAddress = NullString(reader["EMAIL"]),
                        HighestEducationCode = Convert.ToString(reader["HIGHEST_EDUCATION_CODE"]),
                        AddressLine = Convert.ToString(reader["ADDRESS"]),
                        ClaimedCityCode = Convert.ToString(reader["CLAIMED_CITY_CODE"]),
                        PinCode = Convert.ToString(reader["PIN_CODE"]),
                        ResidenceProofType = Convert.ToString(reader["RESIDENCE_PROOF_TYPE"])
                    };
                }
            }
        }

        private static IList<ApiV1AdminDocumentDto> GetDocuments(
            OracleConnection connection, int applicationId)
        {
            var result = new List<ApiV1AdminDocumentDto>();
            using (var command = connection.CreateCommand())
            {
                command.BindByName = true;
                command.CommandText = @"
SELECT d.APPLICATION_DOCUMENT_ID,r.REQUIREMENT_ID_CODE,
       d.STORAGE_FILENAME,d.CONTENT_TYPE,d.FILE_SIZE_BYTES,d.SHA256_HASH
  FROM WCWC.EP_APPLICATION_DOCUMENT d
  JOIN WCWC.EP_DOCUMENT_REQUIREMENT r
    ON r.DOCUMENT_REQUIREMENT_ID=d.DOCUMENT_REQUIREMENT_ID
 WHERE d.APPLICATION_ID=:id ORDER BY d.APPLICATION_DOCUMENT_ID";
                command.Parameters.Add("id", OracleDbType.Int32).Value = applicationId;
                using (var reader = command.ExecuteReader())
                    while (reader.Read())
                        result.Add(new ApiV1AdminDocumentDto
                        {
                            AppDocumentId = Convert.ToInt32(reader["APPLICATION_DOCUMENT_ID"]),
                            DocRequirementId = Convert.ToString(reader["REQUIREMENT_ID_CODE"]),
                            NormalizedFilename = Convert.ToString(reader["STORAGE_FILENAME"]),
                            DetectedContentType = Convert.ToString(reader["CONTENT_TYPE"]),
                            FileSizeBytes = Convert.ToInt64(reader["FILE_SIZE_BYTES"]),
                            Sha256Digest = Convert.ToString(reader["SHA256_HASH"]),
                            IsApplicable = true
                        });
            }
            return result;
        }

        private static IList<ApiV1VerificationDto> GetEligibilityVerifications(
            OracleConnection connection, int applicationId)
        {
            var result = new List<ApiV1VerificationDto>();
            using (var command = connection.CreateCommand())
            {
                command.BindByName = true;
                command.CommandText = @"
SELECT c.CRITERION_CODE,NVL(v.STATUS,'PENDING') STATUS,NVL(v.REMARK,'') REMARK
  FROM WCWC.EP_ELIGIBILITY_RESPONSE r
  JOIN WCWC.EP_ELIGIBILITY_CRITERION c ON c.CRITERION_ID=r.CRITERION_ID
  JOIN WCWC.EP_SCRUTINY s ON s.APPLICATION_ID=r.APPLICATION_ID
  LEFT JOIN WCWC.EP_ELIGIBILITY_VERIFICATION v
    ON v.SCRUTINY_ID=s.SCRUTINY_ID AND v.CRITERION_ID=c.CRITERION_ID
 WHERE r.APPLICATION_ID=:id ORDER BY c.SEQUENCE_NO";
                command.Parameters.Add("id", OracleDbType.Int32).Value = applicationId;
                using (var reader = command.ExecuteReader())
                    while (reader.Read())
                        result.Add(new ApiV1VerificationDto
                        {
                            ItemId = Convert.ToString(reader["CRITERION_CODE"]),
                            VerificationStatus = Convert.ToString(reader["STATUS"]),
                            Remarks = Convert.ToString(reader["REMARK"])
                        });
            }
            return result;
        }

        private static IList<ApiV1VerificationDto> GetDocumentVerifications(
            OracleConnection connection, int applicationId)
        {
            var result = new List<ApiV1VerificationDto>();
            using (var command = connection.CreateCommand())
            {
                command.BindByName = true;
                command.CommandText = @"
SELECT r.REQUIREMENT_ID_CODE,NVL(v.STATUS,'PENDING') STATUS,NVL(v.REMARK,'') REMARK
  FROM WCWC.EP_APPLICATION_DOCUMENT d
  JOIN WCWC.EP_DOCUMENT_REQUIREMENT r
    ON r.DOCUMENT_REQUIREMENT_ID=d.DOCUMENT_REQUIREMENT_ID
  JOIN WCWC.EP_SCRUTINY s ON s.APPLICATION_ID=d.APPLICATION_ID
  LEFT JOIN WCWC.EP_DOCUMENT_VERIFICATION v
    ON v.SCRUTINY_ID=s.SCRUTINY_ID
   AND v.APPLICATION_DOCUMENT_ID=d.APPLICATION_DOCUMENT_ID
 WHERE d.APPLICATION_ID=:id ORDER BY r.DISPLAY_ORDER";
                command.Parameters.Add("id", OracleDbType.Int32).Value = applicationId;
                using (var reader = command.ExecuteReader())
                    while (reader.Read())
                        result.Add(new ApiV1VerificationDto
                        {
                            ItemId = Convert.ToString(reader["REQUIREMENT_ID_CODE"]),
                            VerificationStatus = Convert.ToString(reader["STATUS"]),
                            Remarks = Convert.ToString(reader["REMARK"])
                        });
            }
            return result;
        }

        private static IList<ApiV1AdminHistoryDto> GetAdminHistory(
            OracleConnection connection, int applicationId)
        {
            var result = new List<ApiV1AdminHistoryDto>();
            using (var command = connection.CreateCommand())
            {
                command.BindByName = true;
                command.CommandText = @"
SELECT STATUS_HISTORY_ID,FROM_STATUS,TO_STATUS,CHANGED_AT,
       ACTOR_TYPE,ACTOR_ID,REASON_EN,REASON_MR
  FROM WCWC.EP_STATUS_HISTORY
 WHERE APPLICATION_ID=:id ORDER BY CHANGED_AT,STATUS_HISTORY_ID";
                command.Parameters.Add("id", OracleDbType.Int32).Value = applicationId;
                using (var reader = command.ExecuteReader())
                    while (reader.Read())
                        result.Add(new ApiV1AdminHistoryDto
                        {
                            HistoryId = Convert.ToInt32(reader["STATUS_HISTORY_ID"]),
                            PreviousStatus = NullString(reader["FROM_STATUS"]),
                            NewStatus = Convert.ToString(reader["TO_STATUS"]),
                            OccurredAtIso = Convert.ToDateTime(reader["CHANGED_AT"]).ToUniversalTime().ToString("o"),
                            ActorId = reader["ACTOR_ID"] == DBNull.Value
                                ? NullString(reader["ACTOR_TYPE"]) ?? "SYSTEM"
                                : Convert.ToString(reader["ACTOR_ID"]),
                            ReasonEn = NullString(reader["REASON_EN"]),
                            ReasonMr = NullString(reader["REASON_MR"])
                        });
            }
            return result;
        }

        private static ApiV1DecisionDto GetDecision(
            OracleConnection connection, int applicationId)
        {
            using (var command = connection.CreateCommand())
            {
                command.BindByName = true;
                command.CommandText = @"
SELECT DECISION,DECIDED_BY,DECIDED_AT,REASON
  FROM WCWC.EP_APPLICATION_DECISION
 WHERE APPLICATION_ID=:id ORDER BY DECIDED_AT DESC";
                command.Parameters.Add("id", OracleDbType.Int32).Value = applicationId;
                using (var reader = command.ExecuteReader())
                {
                    if (!reader.Read()) return null;
                    var reason = NullString(reader["REASON"]);
                    return new ApiV1DecisionDto
                    {
                        DecisionCode = Convert.ToString(reader["DECISION"]),
                        DecidedByUserId = Convert.ToString(reader["DECIDED_BY"]),
                        DecidedAtIso = Convert.ToDateTime(reader["DECIDED_AT"]).ToUniversalTime().ToString("o"),
                        RejectionReasonEn = reason,
                        RejectionReasonMr = reason
                    };
                }
            }
        }

        private static void AddHistory(
            OracleConnection connection,
            OracleTransaction tx,
            int applicationId,
            string from,
            string to,
            string actorType,
            int? actorId,
            string reasonEn,
            string reasonMr)
        {
            Execute(connection, tx, @"
INSERT INTO WCWC.EP_STATUS_HISTORY
 (APPLICATION_ID,FROM_STATUS,TO_STATUS,ACTOR_TYPE,ACTOR_ID,REASON_EN,REASON_MR)
VALUES (:applicationId,:fromStatus,:toStatus,:actorType,:actorId,:reasonEn,:reasonMr)",
                new KeyValuePair<string, object>("applicationId", applicationId),
                new KeyValuePair<string, object>("fromStatus", DbValue(from)),
                new KeyValuePair<string, object>("toStatus", to),
                new KeyValuePair<string, object>("actorType", actorType),
                new KeyValuePair<string, object>("actorId", actorId.HasValue ? (object)actorId.Value : DBNull.Value),
                new KeyValuePair<string, object>("reasonEn", DbValue(reasonEn)),
                new KeyValuePair<string, object>("reasonMr", DbValue(reasonMr)));
        }

        private static void AddAudit(
            OracleConnection connection, OracleTransaction tx, int applicationId, string action)
        {
            Execute(connection, tx, @"
INSERT INTO WCWC.EP_APPLICATION_AUDIT
 (APPLICATION_ID,ACTION,ACTOR_TYPE)
VALUES (:applicationId,:action,'SYSTEM')",
                new KeyValuePair<string, object>("applicationId", applicationId),
                new KeyValuePair<string, object>("action", action));
        }

        private static void Execute(
            OracleConnection connection,
            OracleTransaction tx,
            string sql,
            params KeyValuePair<string, object>[] values)
        {
            using (var command = connection.CreateCommand())
            {
                command.Transaction = tx;
                command.CommandText = sql;
                command.BindByName = true;
                foreach (var value in values)
                    command.Parameters.Add(value.Key, value.Value ?? DBNull.Value);
                command.ExecuteNonQuery();
            }
        }

        private static void Execute(
            OracleConnection connection,
            OracleTransaction tx,
            string sql,
            string name,
            object value)
        {
            Execute(connection, tx, sql, new KeyValuePair<string, object>(name, value));
        }

        private static string SafeExtension(string filename)
        {
            var extension = System.IO.Path.GetExtension(filename ?? "") ?? "";
            return extension.Length <= 10 ? extension.ToLowerInvariant() : "";
        }

        private void DeleteRegistrationChallenge(int challengeId)
        {
            using (var connection = _factory.Create())
            {
                connection.Open();
                Execute(connection, null, @"
DELETE FROM WCWC.EP_VERIFICATION_CHALLENGE
 WHERE CHALLENGE_ID=:challengeId
   AND CHALLENGE_TYPE='APPLICATION_REGISTRATION'
   AND APPLICATION_ID IS NULL
   AND VERIFIED_AT IS NULL",
                    "challengeId", challengeId);
            }
        }

        private static string NormalizeMobile(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return null;
            var digits = new string(raw.Where(char.IsDigit).ToArray());
            if (digits.Length == 12 && digits.StartsWith("91"))
                digits = digits.Substring(2);
            return digits.Length == 10 ? digits : null;
        }

        private static int? ParseChallengeId(string challengeReference)
        {
            int id;
            if (string.IsNullOrWhiteSpace(challengeReference)) return null;
            var normalized = challengeReference.Trim()
                .Replace("CH-", "")
                .Replace("ch-", "");
            return int.TryParse(normalized, out id) && id > 0
                ? (int?)id
                : null;
        }

        private static bool IsOtpSendSuccessful(string providerResponse)
        {
            if (string.IsNullOrWhiteSpace(providerResponse)) return false;
            try
            {
                var payload = JObject.Parse(providerResponse);
                var errorCode = payload.Value<string>("ErrorCode");
                return string.IsNullOrWhiteSpace(errorCode)
                    ? payload["Error"] == null
                    : string.Equals(
                        errorCode, "000", StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }

        private static object DbValue(string value)
        {
            return string.IsNullOrWhiteSpace(value) ? (object)DBNull.Value : value;
        }

        private static string NullString(object value)
        {
            return value == null || value == DBNull.Value ? null : Convert.ToString(value);
        }

        private static string NullableDateIso(object value)
        {
            return value == null || value == DBNull.Value
                ? null
                : Convert.ToDateTime(value).ToUniversalTime().ToString("o");
        }

        private static bool SyntheticAuthAllowed()
        {
            return string.Equals(
                ConfigurationManager.AppSettings["Ep_AllowSyntheticAuth"],
                "true",
                StringComparison.OrdinalIgnoreCase);
        }

        private static int CreateRandomNumber(int min, int max)
        {
            var bytes = new byte[4];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(bytes);
            var value = BitConverter.ToUInt32(bytes, 0);
            return min + (int)(value % (uint)(max - min + 1));
        }

        private static string CreateToken()
        {
            var bytes = new byte[32];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(bytes);
            return BitConverter.ToString(bytes).Replace("-", "").ToLowerInvariant();
        }

        private static string Sha256(string value)
        {
            using (var sha = SHA256.Create())
                return BitConverter.ToString(
                    sha.ComputeHash(Encoding.UTF8.GetBytes(value ?? "")))
                    .Replace("-", "").ToLowerInvariant();
        }

        private static string HashPassword(string password, byte[] salt)
        {
            using (var derive = new Rfc2898DeriveBytes(
                       Encoding.UTF8.GetBytes(password), salt, 100000))
                return "100000:" + Convert.ToBase64String(derive.GetBytes(32));
        }

        private static bool FixedTimeEquals(string left, string right)
        {
            var a = Encoding.UTF8.GetBytes(left ?? "");
            var b = Encoding.UTF8.GetBytes(right ?? "");
            if (a.Length != b.Length) return false;
            var result = 0;
            for (var i = 0; i < a.Length; i++) result |= a[i] ^ b[i];
            return result == 0;
        }
    }
}

