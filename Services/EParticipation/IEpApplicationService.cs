using SmkcApi.EParticipation.Models;

namespace SmkcApi.EParticipation.Services
{
    public interface IEpApplicationService
    {
        ApplicationAcknowledgement Submit(
            string idempotencyKey,
            CreateApplicationRequest request);
    }
}

