using System;
using System.Web.Http;
using SmkcApi.EParticipation.Models;
using SmkcApi.EParticipation.Repositories;
using SmkcApi.EParticipation.Services;

namespace SmkcApi.EParticipation.Controllers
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

