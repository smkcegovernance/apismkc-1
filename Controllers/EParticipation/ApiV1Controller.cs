using System;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading.Tasks;
using System.Web.Http;
using SmkcApi.Infrastructure;
using SmkcApi.EParticipation.Models;
using SmkcApi.EParticipation.Repositories;

namespace SmkcApi.EParticipation.Controllers
{
    [RoutePrefix("api/v1")]
    public sealed class ApiV1Controller : ApiController
    {
        private readonly IEpApiV1Repository _repository;
        private readonly EpWorkflowRepository _workflow;

        public ApiV1Controller()
        {
            _repository = new EpApiV1Repository(new OracleEpConnectionFactory());
            _workflow = new EpWorkflowRepository(
                new OracleEpConnectionFactory(),
                GlobalConfiguration.Configuration.DependencyResolver
                    .GetService(typeof(ISmsSender)) as ISmsSender);
        }

        [HttpGet]
        [Route("health")]
        [AllowAnonymous]
        public IHttpActionResult Health()
        {
            var healthy = false;
            try
            {
                healthy = _repository.IsDatabaseHealthy();
            }
            catch (Exception)
            {
                healthy = false;
            }

            return Ok(Envelope(new ApiV1HealthDto
            {
                Status = healthy ? "available" : "degraded",
                ApiVersion = "v1",
                DatabaseHealthy = healthy
            }));
        }

        [HttpGet]
        [Route("contact")]
        [AllowAnonymous]
        public IHttpActionResult Contact()
        {
            var contact = _repository.GetContact();
            return contact == null
                ? Error(HttpStatusCode.ServiceUnavailable, "CONTACT_UNAVAILABLE",
                    "Official departmental contact information is unavailable",
                    "अधिकृत विभागीय संपर्क माहिती उपलब्ध नाही")
                : (IHttpActionResult)Ok(Envelope(contact));
        }

        [HttpGet]
        [Route("programmes")]
        [AllowAnonymous]
        public IHttpActionResult GetProgrammes()
        {
            return Ok(Envelope(_repository.GetProgrammes()));
        }

        [HttpGet]
        [Route("programmes/{programmeCode}")]
        [AllowAnonymous]
        public IHttpActionResult GetProgramme(string programmeCode)
        {
            var programme = _repository.GetProgramme(
                programmeCode.Trim().ToUpperInvariant());
            return programme == null
                ? NotFound("PROGRAMME_NOT_FOUND",
                    "Programme was not found",
                    "कार्यक्रम आढळला नाही")
                : (IHttpActionResult)Ok(Envelope(programme));
        }

        [HttpGet]
        [Route("programmes/{programmeCode}/courses")]
        [AllowAnonymous]
        public IHttpActionResult GetProgrammeCourses(string programmeCode)
        {
            return Ok(Envelope(_repository.GetProgrammeCourses(
                programmeCode.Trim().ToUpperInvariant())));
        }

        [HttpGet]
        [Route("courses/{slug}")]
        [AllowAnonymous]
        public IHttpActionResult GetCourse(string slug)
        {
            var course = _repository.GetCourseDetail(slug.Trim().ToLowerInvariant());
            return course == null
                ? NotFound("UNKNOWN_COURSE",
                    "Course was not found",
                    "अभ्यासक्रम आढळला नाही")
                : (IHttpActionResult)Ok(Envelope(course));
        }

        [HttpGet]
        [Route("courses/{slug}/availability")]
        [AllowAnonymous]
        public IHttpActionResult GetAvailability(string slug)
        {
            var availability = _repository.GetCourseAvailability(
                slug.Trim().ToLowerInvariant());
            return availability == null
                ? NotFound("UNKNOWN_COURSE",
                    "Course was not found",
                    "अभ्यासक्रम आढळला नाही")
                : (IHttpActionResult)Ok(Envelope(availability));
        }

        [HttpPost]
        [Route("applications")]
        public IHttpActionResult SubmitApplication(
            [FromBody] ApiV1SubmitApplicationRequest request)
        {
            try
            {
                var result = _workflow.Submit(request);
                return Content(HttpStatusCode.Created, Envelope(result));
            }
            catch (EpValidationException ex)
            {
                return Error(HttpStatusCode.BadRequest, "VALIDATION_ERROR", ex.Message, ex.Message);
            }
            catch (EpNotFoundException ex)
            {
                return Error(HttpStatusCode.NotFound, "RESOURCE_NOT_FOUND", ex.Message, ex.Message);
            }
            catch (EpConflictException ex)
            {
                return Error(HttpStatusCode.Conflict, "CAPACITY_OR_IDEMPOTENCY_CONFLICT", ex.Message, ex.Message);
            }
        }

        [HttpPost]
        [Route("applications/documents/upload")]
        public async Task<IHttpActionResult> UploadApplicationDocument()
        {
            if (Request.Content == null ||
                !Request.Content.IsMimeMultipartContent("form-data"))
                return Error(HttpStatusCode.BadRequest, "INVALID_CONTENT_TYPE",
                    "A multipart form-data request is required",
                    "मल्टिपार्ट फाइल अपलोड आवश्यक आहे");

            try
            {
                var provider = await Request.Content.ReadAsMultipartAsync(
                    new MultipartMemoryStreamProvider());
                var form = provider.Contents
                    .Where(c => string.IsNullOrWhiteSpace(c.Headers.ContentDisposition.FileName))
                    .ToDictionary(
                        c => (c.Headers.ContentDisposition.Name ?? "").Trim('"'),
                        c => c.ReadAsStringAsync().GetAwaiter().GetResult(),
                        StringComparer.OrdinalIgnoreCase);
                var file = provider.Contents.FirstOrDefault(
                    c => !string.IsNullOrWhiteSpace(c.Headers.ContentDisposition.FileName));

                string programmeCode;
                string courseSlug;
                string requirementId;
                if (file == null ||
                    !form.TryGetValue("programmeCode", out programmeCode) ||
                    !form.TryGetValue("courseSlug", out courseSlug) ||
                    !form.TryGetValue("documentRequirementId", out requirementId))
                    return Error(HttpStatusCode.BadRequest, "MISSING_DOCUMENT_CONTEXT",
                        "Programme, course, document requirement and file are required",
                        "कार्यक्रम, अभ्यासक्रम, कागदपत्र प्रकार आणि फाइल आवश्यक आहेत");

                var bytes = await file.ReadAsByteArrayAsync();
                var originalFileName = (file.Headers.ContentDisposition.FileName ?? "")
                    .Trim('"');
                originalFileName = System.IO.Path.GetFileName(originalFileName.Replace('\\', '/'));
                var contentType = file.Headers.ContentType == null
                    ? string.Empty
                    : file.Headers.ContentType.MediaType;
                if (!Services.EpDocumentStorageService.IsAllowedFile(
                    originalFileName, contentType, bytes))
                    return Error(HttpStatusCode.BadRequest, "INVALID_DOCUMENT",
                        "Only valid PDF, JPG/JPEG or PNG files up to 5 MB are accepted",
                        "फक्त वैध PDF, JPG/JPEG किंवा PNG फाइल (कमाल 5 MB) स्वीकारल्या जातात");

                var result = _workflow.RegisterDocumentUpload(
                    programmeCode, courseSlug, requirementId,
                    originalFileName, contentType, bytes);
                return Content(HttpStatusCode.Created, Envelope(result));
            }
            catch (EpValidationException ex)
            {
                return Error(HttpStatusCode.BadRequest,
                    "INVALID_DOCUMENT_UPLOAD", ex.Message, ex.Message);
            }
        }

        [HttpGet]
        [Route("applications/{reference}/acknowledgement")]
        [AllowAnonymous]
        public IHttpActionResult GetAcknowledgement(string reference)
        {
            try
            {
                var result = _workflow.GetAcknowledgement(reference);
                result.CorrelationId = CorrelationId();
                return Ok(Envelope(result));
            }
            catch (EpNotFoundException ex)
            {
                return Error(
                    HttpStatusCode.NotFound,
                    "INVALID_APPLICATION_REFERENCE",
                    ex.Message,
                    "विनंती केलेला अर्ज क्रमांक आढळला नाही");
            }
        }

        [HttpPost]
        [Route("applications/registration-otp")]
        public async Task<IHttpActionResult> SendRegistrationOtp(
            [FromBody] ApiV1RegistrationOtpRequest request)
        {
            try
            {
                return Content(
                    HttpStatusCode.Accepted,
                    Envelope(await _workflow.IssueRegistrationOtp(request)));
            }
            catch (EpValidationException ex)
            {
                return Error(HttpStatusCode.BadRequest, "OTP_VALIDATION", ex.Message, ex.Message);
            }
            catch (InvalidOperationException ex)
            {
                return Error(HttpStatusCode.BadGateway, "OTP_SEND_FAILED",
                    ex.Message, "OTP पाठवता आला नाही");
            }
        }

        [HttpPost]
        [Route("applications/registration-otp/verify")]
        public IHttpActionResult VerifyRegistrationOtp(
            [FromBody] ApiV1VerifyRegistrationOtpRequest request)
        {
            try
            {
                return Ok(Envelope(_workflow.VerifyRegistrationOtp(request)));
            }
            catch (EpValidationException ex)
            {
                return Error(HttpStatusCode.BadRequest, "OTP_VERIFICATION_FAILED",
                    ex.Message, ex.Message);
            }
            catch (EpNotFoundException ex)
            {
                return Error(HttpStatusCode.NotFound, "OTP_CHALLENGE_NOT_FOUND",
                    ex.Message, ex.Message);
            }
        }

        [HttpPost]
        [Route("applications/track/challenge")]
        public IHttpActionResult TrackingChallenge(
            [FromBody] ApiV1TrackingChallengeRequest request)
        {
            return Error(HttpStatusCode.Forbidden,
                "APPLICANT_ACTIVITY_DISABLED",
                "Applicant tracking is disabled. Applicant can only submit and receive acknowledgement.",
                "अर्जदारासाठी ट्रॅकिंग बंद आहे. अर्जदार फक्त अर्ज सादर करू शकतो आणि पावती मिळवू शकतो.");
        }

        [HttpPost]
        [Route("applications/track")]
        public IHttpActionResult Track([FromBody] ApiV1TrackRequest request)
        {
            return Error(HttpStatusCode.Forbidden,
                "APPLICANT_ACTIVITY_DISABLED",
                "Applicant tracking is disabled. Applicant can only submit and receive acknowledgement.",
                "अर्जदारासाठी ट्रॅकिंग बंद आहे. अर्जदार फक्त अर्ज सादर करू शकतो आणि पावती मिळवू शकतो.");
        }

        [HttpPost]
        [Route("auth/login")]
        public IHttpActionResult Login([FromBody] ApiV1LoginRequest request)
        {
            try
            {
                var forwardedFor = Request.Headers.Contains("X-Forwarded-For")
                    ? Request.Headers.GetValues("X-Forwarded-For").FirstOrDefault()
                    : null;
                var ip = string.IsNullOrWhiteSpace(forwardedFor)
                    ? null
                    : forwardedFor.Split(',')[0].Trim();
                var userAgent = Request.Headers.UserAgent != null
                    ? Request.Headers.UserAgent.ToString()
                    : null;
                return Ok(Envelope(_workflow.Login(request, ip, userAgent)));
            }
            catch (EpValidationException ex)
            {
                return Error(HttpStatusCode.Unauthorized, "AUTHENTICATION_FAILED", ex.Message, ex.Message);
            }
        }

        [HttpGet]
        [Route("auth/session")]
        public IHttpActionResult Session()
        {
            try
            {
                return Ok(Envelope(_workflow.ResolveSession(BearerToken())));
            }
            catch (EpValidationException ex)
            {
                return Error(HttpStatusCode.Unauthorized, "UNAUTHORIZED_OPERATION", ex.Message, ex.Message);
            }
        }

        [HttpPost]
        [Route("auth/logout")]
        public IHttpActionResult Logout()
        {
            _workflow.Logout(BearerToken());
            return Ok(Envelope(new { authenticated = false }));
        }

        [HttpGet]
        [Route("admin/dashboard")]
        public IHttpActionResult Dashboard(string programmeCode = "SMKC-WCD-SKILL-2026")
        {
            var auth = AuthUser("dashboard:view");
            if (auth.Result != null) return auth.Result;
            return Ok(Envelope(_workflow.GetDashboard(programmeCode)));
        }

        [HttpGet]
        [Route("admin/applications")]
        public IHttpActionResult AdminApplications(
            string programmeCode = null,
            string status = null)
        {
            var auth = AuthUser("applications:view");
            if (auth.Result != null) return auth.Result;
            return Ok(Envelope(_workflow.ListApplications(
                string.IsNullOrWhiteSpace(programmeCode) ||
                string.Equals(programmeCode, "all", StringComparison.OrdinalIgnoreCase)
                    ? null
                    : programmeCode.Trim(),
                status)));
        }

        [HttpGet]
        [Route("admin/applications/{reference}")]
        public IHttpActionResult AdminApplication(string reference)
        {
            var auth = AuthUser("applications:view");
            if (auth.Result != null) return auth.Result;
            try
            {
                return Ok(Envelope(_workflow.GetApplicationDetail(
                    NormalizeApplicationReference(reference))));
            }
            catch (EpNotFoundException ex)
            {
                return Error(
                    HttpStatusCode.NotFound,
                    "INVALID_APPLICATION_REFERENCE",
                    ex.Message,
                    "विनंती केलेला अर्ज क्रमांक आढळला नाही");
            }
        }

        [HttpGet]
        [Route("admin/applications/{reference}/documents/{documentId:int}/download")]
        public IHttpActionResult DownloadApplicationDocument(
            string reference, int documentId)
        {
            var auth = AuthUser("applications:view");
            if (auth.Result != null) return auth.Result;
            try
            {
                var document = _workflow.GetApplicationDocument(
                    NormalizeApplicationReference(reference), documentId);
                var response = new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new ByteArrayContent(
                        _workflow.DownloadApplicationDocument(document.RelativePath))
                };
                response.Content.Headers.ContentType =
                    new MediaTypeHeaderValue(
                        string.IsNullOrWhiteSpace(document.ContentType)
                            ? "application/octet-stream"
                            : document.ContentType);
                response.Content.Headers.ContentDisposition =
                    new ContentDispositionHeaderValue("inline")
                    {
                        FileNameStar = System.IO.Path.GetFileName(document.FileName)
                    };
                response.Headers.Add("X-Content-Type-Options", "nosniff");
                return ResponseMessage(response);
            }
            catch (EpNotFoundException ex)
            {
                return Error(HttpStatusCode.NotFound, "DOCUMENT_NOT_FOUND",
                    ex.Message, "कागदपत्र आढळले नाही");
            }
        }

        [HttpPost]
        [Route("admin/applications/{reference}/start-scrutiny")]
        public IHttpActionResult StartScrutiny(string reference)
        {
            var auth = AuthUser("scrutiny:start");
            if (auth.Result != null) return auth.Result;
            return Ok(Envelope(_workflow.StartScrutiny(
                NormalizeApplicationReference(reference), auth.User.UserId)));
        }

        [HttpPut]
        [Route("admin/applications/{reference}/eligibility/{criterionId}")]
        public IHttpActionResult VerifyEligibility(
            string reference,
            string criterionId,
            [FromBody] ApiV1VerificationRequest request)
        {
            var auth = AuthUser("scrutiny:verify_eligibility");
            if (auth.Result != null) return auth.Result;
            return Ok(Envelope(_workflow.VerifyEligibility(
                NormalizeApplicationReference(reference),
                criterionId,
                request,
                auth.User.UserId)));
        }

        [HttpPut]
        [Route("admin/applications/{reference}/documents/{documentId}")]
        public IHttpActionResult VerifyDocument(
            string reference,
            string documentId,
            [FromBody] ApiV1VerificationRequest request)
        {
            var auth = AuthUser("scrutiny:verify_documents");
            if (auth.Result != null) return auth.Result;
            return Ok(Envelope(_workflow.VerifyDocument(
                NormalizeApplicationReference(reference),
                documentId,
                request,
                auth.User.UserId)));
        }

        [HttpPost]
        [Route("admin/applications/{reference}/accept")]
        public IHttpActionResult AcceptApplication(string reference)
        {
            var auth = AuthUser("applications:accept");
            if (auth.Result != null) return auth.Result;
            return Ok(Envelope(_workflow.Accept(
                NormalizeApplicationReference(reference), auth.User.UserId)));
        }

        [HttpPost]
        [Route("admin/applications/{reference}/reject")]
        public IHttpActionResult RejectApplication(
            string reference,
            [FromBody] ApiV1RejectRequest request)
        {
            var auth = AuthUser("applications:reject");
            if (auth.Result != null) return auth.Result;
            return Ok(Envelope(_workflow.Reject(
                NormalizeApplicationReference(reference),
                auth.User.UserId,
                request.RejectionReason)));
        }

        [HttpGet]
        [Route("admin/users")]
        public IHttpActionResult Users()
        {
            var auth = AuthUser("dashboard:view");
            if (auth.Result != null) return auth.Result;
            return Ok(Envelope(_workflow.ListAdminUsers()));
        }

        [HttpPost]
        [Route("admin/users")]
        public IHttpActionResult CreateUser(
            [FromBody] ApiV1CreateAdminUserRequest request)
        {
            var auth = AuthUser("users:manage");
            if (auth.Result != null) return auth.Result;
            try
            {
                return Content(HttpStatusCode.Created,
                    Envelope(_workflow.CreateAdminUser(request)));
            }
            catch (EpValidationException ex)
            {
                return Error(HttpStatusCode.BadRequest, "VALIDATION_ERROR",
                    ex.Message, ex.Message);
            }
            catch (EpConflictException ex)
            {
                return Error(HttpStatusCode.Conflict, "USER_CONFLICT",
                    ex.Message, ex.Message);
            }
        }

        [HttpPut]
        [Route("admin/users/{userId:int}")]
        public IHttpActionResult UpdateUser(
            int userId,
            [FromBody] ApiV1UpdateAdminUserRequest request)
        {
            var auth = AuthUser("users:manage");
            if (auth.Result != null) return auth.Result;
            try
            {
                return Ok(Envelope(_workflow.UpdateAdminUser(userId, request)));
            }
            catch (EpValidationException ex)
            {
                return Error(HttpStatusCode.BadRequest, "VALIDATION_ERROR",
                    ex.Message, ex.Message);
            }
            catch (EpNotFoundException ex)
            {
                return Error(HttpStatusCode.NotFound, "USER_NOT_FOUND",
                    ex.Message, "वापरकर्ता आढळला नाही");
            }
        }

        [HttpPut]
        [Route("admin/users/{userId:int}/status")]
        public IHttpActionResult UpdateUserStatus(
            int userId,
            [FromBody] ApiV1UpdateUserStatusRequest request)
        {
            var auth = AuthUser("users:manage");
            if (auth.Result != null) return auth.Result;
            try
            {
                return Ok(Envelope(_workflow.UpdateUserStatus(
                    userId, request.AccountStatus)));
            }
            catch (EpValidationException ex)
            {
                return Error(HttpStatusCode.BadRequest, "VALIDATION_ERROR",
                    ex.Message, ex.Message);
            }
            catch (EpNotFoundException ex)
            {
                return Error(HttpStatusCode.NotFound, "USER_NOT_FOUND",
                    ex.Message, "वापरकर्ता आढळला नाही");
            }
        }

        [HttpPost]
        [Route("admin/users/{userId:int}/reset-password")]
        public IHttpActionResult ResetUserPassword(
            int userId,
            [FromBody] ApiV1ResetAdminUserPasswordRequest request)
        {
            var auth = AuthUser("users:manage");
            if (auth.Result != null) return auth.Result;
            try
            {
                return Ok(Envelope(_workflow.ResetAdminUserPassword(
                    userId, request == null ? null : request.NewPassword)));
            }
            catch (EpValidationException ex)
            {
                return Error(HttpStatusCode.BadRequest, "VALIDATION_ERROR",
                    ex.Message, ex.Message);
            }
            catch (EpNotFoundException ex)
            {
                return Error(HttpStatusCode.NotFound, "USER_NOT_FOUND",
                    ex.Message, "वापरकर्ता आढळला नाही");
            }
        }

        [HttpPost]
        [Route("auth/change-password")]
        public IHttpActionResult ChangeOwnPassword(
            [FromBody] ApiV1ChangePasswordRequest request)
        {
            try
            {
                var session = _workflow.ResolveSession(BearerToken());
                _workflow.ChangeOwnPassword(session.User.UserId, request);
                return Ok(Envelope(new { changed = true }));
            }
            catch (EpValidationException ex)
            {
                return Error(HttpStatusCode.BadRequest, "VALIDATION_ERROR",
                    ex.Message, ex.Message);
            }
            catch (EpNotFoundException ex)
            {
                return Error(HttpStatusCode.NotFound, "USER_NOT_FOUND",
                    ex.Message, "वापरकर्ता आढळला नाही");
            }
        }

        [HttpGet]
        [Route("admin/settings")]
        public IHttpActionResult Settings(
            string programmeCode = "SMKC-WCD-SKILL-2026")
        {
            var auth = AuthUser("dashboard:view");
            if (auth.Result != null) return auth.Result;
            try
            {
                return Ok(Envelope(_workflow.GetSettings(programmeCode)));
            }
            catch (EpNotFoundException ex)
            {
                return Error(
                    HttpStatusCode.NotFound,
                    "PROGRAMME_NOT_FOUND",
                    ex.Message,
                    "कार्यक्रम आढळला नाही");
            }
        }

        [HttpPut]
        [Route("admin/settings")]
        public IHttpActionResult UpdateSettings(
            [FromBody] ApiV1UpdateSettingsRequest request,
            string programmeCode = "SMKC-WCD-SKILL-2026")
        {
            var auth = AuthUser("settings:manage");
            if (auth.Result != null) return auth.Result;
            try
            {
                return Ok(Envelope(_workflow.UpdateSettings(
                    programmeCode, request)));
            }
            catch (EpValidationException ex)
            {
                return Error(HttpStatusCode.BadRequest, "VALIDATION_ERROR",
                    ex.Message, ex.Message);
            }
            catch (EpNotFoundException ex)
            {
                return Error(HttpStatusCode.NotFound, "PROGRAMME_NOT_FOUND",
                    ex.Message, "कार्यक्रम आढळला नाही");
            }
        }

        [HttpGet]
        [Route("admin/reports/programme")]
        public IHttpActionResult ProgrammeReport(
            string programmeCode = "SMKC-WCD-SKILL-2026")
        {
            var auth = AuthUser("reports:view");
            if (auth.Result != null) return auth.Result;
            return Ok(Envelope(_workflow.GetDashboard(programmeCode)));
        }

        [HttpPut]
        [Route("admin/courses/{slug}/registration")]
        public IHttpActionResult UpdateCourseRegistration(
            string slug,
            [FromBody] ApiV1UpdateCourseRegistrationRequest request,
            string programmeCode = "SMKC-WCD-SKILL-2026")
        {
            var auth = AuthUser("settings:manage");
            if (auth.Result != null) return auth.Result;
            try
            {
                return Ok(Envelope(_workflow.UpdateCourseRegistration(
                    programmeCode, slug, request)));
            }
            catch (EpValidationException ex)
            {
                return Error(HttpStatusCode.BadRequest, "VALIDATION_ERROR",
                    ex.Message, ex.Message);
            }
            catch (EpNotFoundException ex)
            {
                return Error(HttpStatusCode.NotFound, "COURSE_NOT_FOUND",
                    ex.Message, "अभ्यासक्रम आढळला नाही");
            }
        }

        [HttpGet]
        [Route("admin/reports/courses")]
        public IHttpActionResult CourseReport(
            string programmeCode = "SMKC-WCD-SKILL-2026")
        {
            var auth = AuthUser("reports:view");
            if (auth.Result != null) return auth.Result;
            return Ok(Envelope(_workflow.GetDashboard(programmeCode).Courses));
        }

        [HttpGet]
        [Route("admin/reports/courses.csv")]
        public HttpResponseMessage CourseReportCsv(
            string programmeCode = "SMKC-WCD-SKILL-2026")
        {
            var auth = AuthUser("reports:export");
            if (auth.Result != null)
            {
                return Request.CreateResponse(HttpStatusCode.Forbidden,
                    new ApiErrorResponse("FORBIDDEN_OPERATION",
                        "Report export permission is required",
                        "अहवाल निर्यात परवानगी आवश्यक आहे"));
            }

            var rows = _workflow.GetDashboard(programmeCode).Courses;
            var csv = new System.Text.StringBuilder();
            csv.AppendLine("SrNo,CourseCode,Slug,CourseName,ListedCapacity,Received,Submitted,UnderReview,Accepted,Rejected,Remaining");
            foreach (var row in rows)
            {
                csv.Append(row.SrNo).Append(',')
                   .Append(Csv(row.CourseCode)).Append(',')
                   .Append(Csv(row.Slug)).Append(',')
                   .Append(Csv(row.CourseName)).Append(',')
                   .Append(row.ListedSeatCapacity).Append(',')
                   .Append(row.ReceivedCount).Append(',')
                   .Append(row.SubmittedCount).Append(',')
                   .Append(row.UnderReviewCount).Append(',')
                   .Append(row.AcceptedCount).Append(',')
                   .Append(row.RejectedCount).Append(',')
                   .Append(row.RemainingSeats).AppendLine();
            }

            var response = Request.CreateResponse(HttpStatusCode.OK);
            response.Content = new StringContent(
                csv.ToString(), Encoding.UTF8, "text/csv");
            response.Content.Headers.ContentDisposition =
                new ContentDispositionHeaderValue("attachment")
                {
                    FileName = "smkc-course-report-" + DateTime.UtcNow.ToString("yyyyMMdd") + ".csv"
                };
            return response;
        }

        [HttpGet]
        [Route("admin/reports/courses.pdf")]
        public HttpResponseMessage CourseReportPdf(
            string programmeCode = "SMKC-WCD-SKILL-2026")
        {
            var auth = AuthUser("reports:export");
            if (auth.Result != null)
            {
                return Request.CreateResponse(HttpStatusCode.Forbidden,
                    new ApiErrorResponse("FORBIDDEN_OPERATION",
                        "Report export permission is required",
                        "अहवाल निर्यात परवानगी आवश्यक आहे"));
            }

            var rows = _workflow.GetDashboard(programmeCode).Courses;
            var lines = new System.Collections.Generic.List<string>
            {
                "SMKC e-Participation - Course Report",
                "Programme: " + programmeCode,
                "Generated At (UTC): " + DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss"),
                ""
            };
            foreach (var row in rows)
            {
                lines.Add(string.Format(
                    "{0}. {1} | Listed: {2} | Received: {3} | Submitted: {4} | UnderReview: {5} | Accepted: {6} | Rejected: {7} | Remaining: {8}",
                    row.SrNo,
                    row.CourseName,
                    row.ListedSeatCapacity,
                    row.ReceivedCount,
                    row.SubmittedCount,
                    row.UnderReviewCount,
                    row.AcceptedCount,
                    row.RejectedCount,
                    row.RemainingSeats));
            }

            var pdfBytes = BuildSimplePdf(lines);
            var response = Request.CreateResponse(HttpStatusCode.OK);
            response.Content = new ByteArrayContent(pdfBytes);
            response.Content.Headers.ContentType =
                new MediaTypeHeaderValue("application/pdf");
            response.Content.Headers.ContentDisposition =
                new ContentDispositionHeaderValue("attachment")
                {
                    FileName = "smkc-course-report-" + DateTime.UtcNow.ToString("yyyyMMdd") + ".pdf"
                };
            return response;
        }

        private ApiV1Envelope<T> Envelope<T>(T data)
        {
            return new ApiV1Envelope<T>(data, CorrelationId());
        }

        private IHttpActionResult NotFound(
            string code,
            string messageEn,
            string messageMr)
        {
            return Content(HttpStatusCode.NotFound, new
            {
                ok = false,
                error = new
                {
                    code,
                    messageEn,
                    messageMr,
                    correlationId = CorrelationId(),
                    fieldErrors = new { }
                }
            });
        }

        private string CorrelationId()
        {
            object correlationId;
            if (Request != null &&
                Request.Properties.TryGetValue("EpCorrelationId", out correlationId))
            {
                return Convert.ToString(correlationId);
            }

            return Guid.NewGuid().ToString("N");
        }

        private static string NormalizeApplicationReference(string reference)
        {
            if (string.IsNullOrWhiteSpace(reference))
            {
                throw new EpValidationException("Application reference is required");
            }

            return reference.Trim().ToUpperInvariant();
        }

        private static string Csv(string value)
        {
            var safe = (value ?? "").Replace("\"", "\"\"");
            return "\"" + safe + "\"";
        }

        private static byte[] BuildSimplePdf(
            System.Collections.Generic.IList<string> lines)
        {
            var sanitized = lines == null
                ? new string[0]
                : lines.Select(line => (line ?? "")
                    .Replace("\\", "\\\\")
                    .Replace("(", "\\(")
                    .Replace(")", "\\)"))
                    .ToArray();

            var stream = new StringBuilder();
            stream.Append("BT /F1 9 Tf 50 790 Td 12 TL ");
            foreach (var line in sanitized)
            {
                stream.Append("(").Append(line).Append(") Tj T* ");
            }
            stream.Append("ET");
            var streamContent = stream.ToString();

            var objects = new System.Collections.Generic.List<string>
            {
                "<< /Type /Catalog /Pages 2 0 R >>",
                "<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
                "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] /Resources << /Font << /F1 4 0 R >> >> /Contents 5 0 R >>",
                "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>",
                "<< /Length " + Encoding.ASCII.GetByteCount(streamContent) + " >>\nstream\n" + streamContent + "\nendstream"
            };

            var pdf = new StringBuilder();
            pdf.Append("%PDF-1.4\n");
            var offsets = new System.Collections.Generic.List<int> { 0 };
            for (var i = 0; i < objects.Count; i++)
            {
                offsets.Add(Encoding.ASCII.GetByteCount(pdf.ToString()));
                pdf.Append(i + 1).Append(" 0 obj\n")
                   .Append(objects[i]).Append("\nendobj\n");
            }

            var xrefOffset = Encoding.ASCII.GetByteCount(pdf.ToString());
            pdf.Append("xref\n0 ").Append(objects.Count + 1).Append("\n")
               .Append("0000000000 65535 f \n");
            for (var i = 1; i < offsets.Count; i++)
            {
                pdf.Append(offsets[i].ToString("D10")).Append(" 00000 n \n");
            }
            pdf.Append("trailer << /Size ").Append(objects.Count + 1)
               .Append(" /Root 1 0 R >>\nstartxref\n")
               .Append(xrefOffset).Append("\n%%EOF");

            return Encoding.ASCII.GetBytes(pdf.ToString());
        }

        private string BearerToken()
        {
            var authorization = Request != null ? Request.Headers.Authorization : null;
            if (authorization == null ||
                !string.Equals(authorization.Scheme, "Bearer", StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            return authorization.Parameter;
        }

        private sealed class AuthorizationContext
        {
            public ApiV1AdminUserDto User;
            public IHttpActionResult Result;
        }

        private AuthorizationContext AuthUser(string permission)
        {
            try
            {
                var session = _workflow.ResolveSession(BearerToken());
                if (!session.User.EffectivePermissions.Contains(permission))
                {
                    return new AuthorizationContext
                    {
                        Result = Error(HttpStatusCode.Forbidden, "FORBIDDEN_OPERATION",
                            "Permission denied", "à¤ªà¤°à¤µà¤¾à¤¨à¤—à¥€ à¤¨à¤¾à¤¹à¥€")
                    };
                }

                return new AuthorizationContext { User = session.User };
            }
            catch (EpValidationException ex)
            {
                return new AuthorizationContext
                {
                    Result = Error(HttpStatusCode.Unauthorized, "UNAUTHORIZED_OPERATION",
                        ex.Message, ex.Message)
                };
            }
        }

        private IHttpActionResult Error(
            HttpStatusCode status,
            string code,
            string messageEn,
            string messageMr)
        {
            return Content(status, new
            {
                ok = false,
                error = new
                {
                    code,
                    messageEn,
                    messageMr,
                    correlationId = CorrelationId(),
                    fieldErrors = new { }
                }
            });
        }
    }
}

