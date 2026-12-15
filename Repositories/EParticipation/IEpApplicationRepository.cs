using System;
using SmkcApi.EParticipation.Models;

namespace SmkcApi.EParticipation.Repositories
{
    public interface IEpApplicationRepository
    {
        ApplicationAcknowledgement Submit(
            string idempotencyKey,
            string requestHash,
            CreateApplicationRequest request);
    }
}

