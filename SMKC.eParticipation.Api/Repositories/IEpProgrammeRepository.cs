using System;
using System.Collections.Generic;
using SMKC.eParticipation.Api.Models;

namespace SMKC.eParticipation.Api.Repositories
{
    public interface IEpProgrammeRepository
    {
        IReadOnlyList<ProgrammeResponse> GetProgrammes();
        ProgrammeResponse GetProgramme(string programmeCode);
        IReadOnlyList<CourseResponse> GetCourses(string programmeCode);
        CourseResponse GetCourse(string slug);
        bool IsDatabaseHealthy();
    }
}
