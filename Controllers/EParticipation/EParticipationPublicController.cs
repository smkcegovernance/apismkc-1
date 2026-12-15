using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Web.Http;
using SmkcApi.EParticipation.Models;
using SmkcApi.EParticipation.Repositories;
using SmkcApi.EParticipation.Services;

namespace SmkcApi.EParticipation.Controllers
{
    [RoutePrefix("eparticipation/api/v1/eparticipation")]
    public sealed class EParticipationPublicController : ApiController
    {
        private readonly IEpProgrammeService _programmeService;
        private readonly IEpApplicationService _applicationService;

        public EParticipationPublicController()
        {
            var factory = new OracleEpConnectionFactory();
            _programmeService = new EpProgrammeService(new EpProgrammeRepository(factory));
            _applicationService = new EpApplicationService(new EpApplicationRepository(factory));
        }

        [HttpGet]
        [Route("health")]
        [AllowAnonymous]
        public IHttpActionResult Health()
        {
            var health = new HealthResponse("ok", "1.0.0");
            try
            {
                health.Database = new DependencyHealthResponse(
                    _programmeService.IsDatabaseHealthy() ? "healthy" : "unhealthy");
            }
            catch (Exception)
            {
                health.Database = new DependencyHealthResponse("unhealthy");
                health.Status = "degraded";
            }

            return Ok(health);
        }

        [HttpGet]
        [Route("programmes")]
        [AllowAnonymous]
        public IHttpActionResult GetProgrammes()
        {
            return Ok(_programmeService.GetProgrammes());
        }

        [HttpGet]
        [Route("programmes/{programmeCode}")]
        [AllowAnonymous]
        public IHttpActionResult GetProgramme(string programmeCode)
        {
            var programme = _programmeService.GetProgramme(programmeCode);
            return programme == null
                ? Content(HttpStatusCode.NotFound,
                    new ApiErrorResponse("PROGRAMME_NOT_FOUND", "Programme was not found", "कार्यक्रम आढळला नाही"))
                : (IHttpActionResult)Ok(programme);
        }

        [HttpGet]
        [Route("programmes/{programmeCode}/courses")]
        [AllowAnonymous]
        public IHttpActionResult GetCourses(string programmeCode)
        {
            return Ok(_programmeService.GetCourses(programmeCode));
        }

        [HttpGet]
        [Route("courses/{slug}")]
        [AllowAnonymous]
        public IHttpActionResult GetCourse(string slug)
        {
            var course = _programmeService.GetCourse(slug);
            return course == null
                ? Content(HttpStatusCode.NotFound,
                    new ApiErrorResponse("COURSE_NOT_FOUND", "Course was not found", "अभ्यासक्रम आढळला नाही"))
                : (IHttpActionResult)Ok(course);
        }

        [HttpGet]
        [Route("courses/{slug}/availability")]
        [AllowAnonymous]
        public IHttpActionResult GetAvailability(string slug)
        {
            var course = _programmeService.GetCourse(slug);
            if (course == null)
            {
                return Content(HttpStatusCode.NotFound,
                    new ApiErrorResponse("COURSE_NOT_FOUND", "Course was not found", "अभ्यासक्रम आढळला नाही"));
            }

            return Ok(new
            {
                course.Slug,
                course.RegistrationAvailable,
                course.ReceivedCount,
                course.ApprovedApplicationLimit,
                course.PermanentlyClosed
            });
        }

        [HttpPost]
        [Route("applications")]
        [AllowAnonymous]
        public IHttpActionResult SubmitApplication([FromBody] CreateApplicationRequest request)
        {
            string idempotencyKey = null;
            IEnumerable<string> values;
            if (Request.Headers.TryGetValues("Idempotency-Key", out values))
            {
                idempotencyKey = string.Join(",", values);
            }

            try
            {
                var acknowledgement = _applicationService.Submit(idempotencyKey, request);
                var location = string.Format(
                    "/eparticipation/api/v1/eparticipation/applications/{0}",
                    Uri.EscapeDataString(acknowledgement.ApplicationNumber));

                var response = Request.CreateResponse(HttpStatusCode.Created, acknowledgement);
                response.Headers.Location = new Uri(location, UriKind.Relative);
                return ResponseMessage(response);
            }
            catch (EpValidationException ex)
            {
                return Content(HttpStatusCode.BadRequest,
                    new ApiErrorResponse("VALIDATION_ERROR", ex.Message, "विनंती सत्यापित करता आली नाही"));
            }
            catch (EpNotFoundException ex)
            {
                return Content(HttpStatusCode.NotFound,
                    new ApiErrorResponse("APPLICATION_TARGET_NOT_FOUND", ex.Message, "कार्यक्रम किंवा अभ्यासक्रम आढळला नाही"));
            }
            catch (EpConflictException ex)
            {
                return Content(HttpStatusCode.Conflict,
                    new ApiErrorResponse("APPLICATION_CONFLICT", ex.Message, "अर्जाच्या प्रक्रियेमध्ये संघर्ष आहे"));
            }
            catch (ArgumentException ex)
            {
                return Content(HttpStatusCode.BadRequest,
                    new ApiErrorResponse("INVALID_REQUEST", ex.Message, "à¤…à¤µà¥ˆà¤§ à¤µà¤¿à¤¨à¤‚à¤¤à¥€"));
            }
        }
    }
}

