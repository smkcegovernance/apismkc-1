using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Net.Http.Formatting;
using System.Web.Http.Filters;
using SMKC.eParticipation.Api.Models;

namespace SMKC.eParticipation.Api
{
    public sealed class EpUnhandledExceptionFilter : ExceptionFilterAttribute
    {
        public override void OnException(HttpActionExecutedContext context)
        {
            Trace.TraceError("e-Participation request failed: {0}", context.Exception);
            context.Response = context.Request.CreateResponse(
                HttpStatusCode.InternalServerError,
                new ApiErrorResponse(
                    "INTERNAL_ERROR",
                    "The request could not be completed",
                    "विनंती पूर्ण करता आली नाही"));
        }
    }
}
