using SMKC.eParticipation.Api.Models;

namespace SMKC.eParticipation.Api.Services
{
    public interface IEpApplicationService
    {
        ApplicationAcknowledgement Submit(
            string idempotencyKey,
            CreateApplicationRequest request);
    }
}
