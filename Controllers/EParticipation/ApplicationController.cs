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
    [RoutePrefix("api/v1/eparticipation/applications")]
    public sealed class ApplicationController : ApiController
    {
        private readonly IEpApplicationService _service;

        public ApplicationController()
        {
            var factory = new OracleEpConnectionFactory();
            _service = new EpApplicationService(
                new EpApplicationRepository(factory));
        }

        [HttpPost]
        [Route("")]
        [AllowAnonymous]
        public IHttpActionResult Submit([FromBody] CreateApplicationRequest request)
        {
            string idempotencyKey = null;
            IEnumerable<string> values;
            if (Request.Headers.TryGetValues("Idempotency-Key", out values))
            {
                idempotencyKey = string.Join(",", values);
            }

            try
            {
                var acknowledgement = _service.Submit(idempotencyKey, request);
                var location = string.Format(
                    "/api/v1/eparticipation/applications/{0}",
                    Uri.EscapeDataString(
                        acknowledgement.ApplicationNumber));
                var response = Request.CreateResponse(
                    HttpStatusCode.Created,
                    acknowledgement);
                response.Headers.Location = new Uri(
                    location,
                    UriKind.Relative);
                return ResponseMessage(response);
            }
            catch (EpValidationException ex)
            {
                return Content(
                    HttpStatusCode.BadRequest,
                    new ApiErrorResponse(
                        "VALIDATION_ERROR",
                        ex.Message,
                        "विनंती सत्यापित करता आली नाही"));
            }
            catch (EpNotFoundException ex)
            {
                return Content(
                    HttpStatusCode.NotFound,
                    new ApiErrorResponse(
                        "APPLICATION_TARGET_NOT_FOUND",
                        ex.Message,
                        "कार्यक्रम किंवा अभ्यासक्रम आढळला नाही"));
            }
            catch (EpConflictException ex)
            {
                return Content(
                    HttpStatusCode.Conflict,
                    new ApiErrorResponse(
                        "APPLICATION_CONFLICT",
                        ex.Message,
                        "अर्जाच्या प्रक्रियेमध्ये संघर्ष आहे"));
            }
            catch (ArgumentException ex)
            {
                return Content(
                    HttpStatusCode.BadRequest,
                    new ApiErrorResponse(
                        "INVALID_REQUEST",
                        ex.Message,
                        "à¤…à¤µà¥ˆà¤§ à¤µà¤¿à¤¨à¤‚à¤¤à¥€"));
            }
        }
    }
}

