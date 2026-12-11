using System;
using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json;
using SMKC.eParticipation.Api.Models;
using SMKC.eParticipation.Api.Repositories;

namespace SMKC.eParticipation.Api.Services
{
    public sealed class EpApplicationService : IEpApplicationService
    {
        private readonly IEpApplicationRepository _repository;

        public EpApplicationService(IEpApplicationRepository repository)
        {
            _repository = repository;
        }

        public ApplicationAcknowledgement Submit(
            string idempotencyKey,
            CreateApplicationRequest request)
        {
            if (string.IsNullOrWhiteSpace(idempotencyKey) ||
                idempotencyKey.Trim().Length < 16)
            {
                throw new ArgumentException(
                    "A unique Idempotency-Key of at least 16 characters is required");
            }

            if (request == null)
            {
                throw new ArgumentException("Application payload is required");
            }

            if (string.IsNullOrWhiteSpace(request.ProgrammeCode) ||
                string.IsNullOrWhiteSpace(request.CourseSlug) ||
                request.Applicant == null)
            {
                throw new ArgumentException(
                    "Programme code, course slug, and applicant data are required");
            }

            var json = JsonConvert.SerializeObject(request);
            string requestHash;
            using (var sha = SHA256.Create())
            {
                requestHash = BitConverter.ToString(
                    sha.ComputeHash(Encoding.UTF8.GetBytes(json))).Replace("-", "").ToLowerInvariant();
            }

            return _repository.Submit(
                idempotencyKey.Trim(),
                requestHash,
                request);
        }
    }
}
