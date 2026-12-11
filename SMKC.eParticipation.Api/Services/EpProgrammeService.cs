using System;
using System.Collections.Generic;
using SMKC.eParticipation.Api.Models;
using SMKC.eParticipation.Api.Repositories;

namespace SMKC.eParticipation.Api.Services
{
    public sealed class EpProgrammeService : IEpProgrammeService
    {
        private readonly IEpProgrammeRepository _repository;

        public EpProgrammeService(IEpProgrammeRepository repository)
        {
            _repository = repository;
        }

        public IReadOnlyList<ProgrammeResponse> GetProgrammes()
        {
            return _repository.GetProgrammes();
        }

        public ProgrammeResponse GetProgramme(string programmeCode)
        {
            if (string.IsNullOrWhiteSpace(programmeCode))
            {
                throw new ArgumentException("Programme code is required");
            }

            return _repository.GetProgramme(programmeCode.Trim().ToUpperInvariant());
        }

        public IReadOnlyList<CourseResponse> GetCourses(string programmeCode)
        {
            if (string.IsNullOrWhiteSpace(programmeCode))
            {
                throw new ArgumentException("Programme code is required");
            }

            return _repository.GetCourses(programmeCode.Trim().ToUpperInvariant());
        }

        public CourseResponse GetCourse(string slug)
        {
            if (string.IsNullOrWhiteSpace(slug))
            {
                throw new ArgumentException("Course slug is required");
            }

            return _repository.GetCourse(slug.Trim().ToLowerInvariant());
        }

        public bool IsDatabaseHealthy()
        {
            return _repository.IsDatabaseHealthy();
        }
    }
}
