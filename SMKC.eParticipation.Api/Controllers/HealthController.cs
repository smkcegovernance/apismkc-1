using System;
using System.Web.Http;
using SMKC.eParticipation.Api.Models;
using SMKC.eParticipation.Api.Repositories;
using SMKC.eParticipation.Api.Services;

namespace SMKC.eParticipation.Api.Controllers
{
    [RoutePrefix("api/v1/eparticipation")]
    public sealed class HealthController : ApiController
    {
        [HttpGet]
        [Route("health")]
        [AllowAnonymous]
        public IHttpActionResult Get()
        {
            var factory = new OracleEpConnectionFactory();
            var repository = new EpProgrammeRepository(factory);
            var service = new EpProgrammeService(repository);
            var health = new HealthResponse("ok", "1.0.0");

            try
            {
                health.Database = new DependencyHealthResponse(
                    service.IsDatabaseHealthy() ? "healthy" : "unhealthy");
            }
            catch (Exception)
            {
                health.Database = new DependencyHealthResponse("unhealthy");
                health.Status = "degraded";
            }

            return Ok(health);
        }
    }
}
