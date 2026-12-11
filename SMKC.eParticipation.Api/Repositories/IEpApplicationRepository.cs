using System;
using SMKC.eParticipation.Api.Models;

namespace SMKC.eParticipation.Api.Repositories
{
    public interface IEpApplicationRepository
    {
        ApplicationAcknowledgement Submit(
            string idempotencyKey,
            string requestHash,
            CreateApplicationRequest request);
    }
}
