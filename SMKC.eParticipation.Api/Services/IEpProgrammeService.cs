using System.Collections.Generic;
using SMKC.eParticipation.Api.Models;

namespace SMKC.eParticipation.Api.Services
{
    public interface IEpProgrammeService
    {
        IReadOnlyList<ProgrammeResponse> GetProgrammes();
        ProgrammeResponse GetProgramme(string programmeCode);
        IReadOnlyList<CourseResponse> GetCourses(string programmeCode);
        CourseResponse GetCourse(string slug);
        bool IsDatabaseHealthy();
    }
}
