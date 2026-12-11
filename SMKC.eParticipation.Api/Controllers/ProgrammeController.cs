using System;
using System.Net;
using System.Web.Http;
using SMKC.eParticipation.Api.Models;
using SMKC.eParticipation.Api.Repositories;
using SMKC.eParticipation.Api.Services;

namespace SMKC.eParticipation.Api.Controllers
{
    [RoutePrefix("api/v1/eparticipation")]
    public sealed class ProgrammeController : ApiController
    {
        private readonly IEpProgrammeService _service;

        public ProgrammeController()
        {
            var factory = new OracleEpConnectionFactory();
            _service = new EpProgrammeService(new EpProgrammeRepository(factory));
        }

        [HttpGet]
        [Route("programmes")]
        [AllowAnonymous]
        public IHttpActionResult GetProgrammes()
        {
            return Ok(_service.GetProgrammes());
        }

        [HttpGet]
        [Route("programmes/{programmeCode}")]
        [AllowAnonymous]
        public IHttpActionResult GetProgramme(string programmeCode)
        {
            var programme = _service.GetProgramme(programmeCode);
            return programme == null
                ? Content(HttpStatusCode.NotFound,
                    new ApiErrorResponse("PROGRAMME_NOT_FOUND",
                        "Programme was not found",
                        "कार्यक्रम आढळला नाही"))
                : (IHttpActionResult)Ok(programme);
        }

        [HttpGet]
        [Route("programmes/{programmeCode}/courses")]
        [AllowAnonymous]
        public IHttpActionResult GetCourses(string programmeCode)
        {
            return Ok(_service.GetCourses(programmeCode));
        }

        [HttpGet]
        [Route("courses/{slug}")]
        [AllowAnonymous]
        public IHttpActionResult GetCourse(string slug)
        {
            var course = _service.GetCourse(slug);
            return course == null
                ? Content(HttpStatusCode.NotFound,
                    new ApiErrorResponse("COURSE_NOT_FOUND",
                        "Course was not found",
                        "अभ्यासक्रम आढळला नाही"))
                : (IHttpActionResult)Ok(course);
        }

        [HttpGet]
        [Route("courses/{slug}/availability")]
        [AllowAnonymous]
        public IHttpActionResult GetAvailability(string slug)
        {
            var course = _service.GetCourse(slug);
            if (course == null)
            {
                return Content(HttpStatusCode.NotFound,
                    new ApiErrorResponse("COURSE_NOT_FOUND",
                        "Course was not found",
                        "अभ्यासक्रम आढळला नाही"));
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
    }
}
