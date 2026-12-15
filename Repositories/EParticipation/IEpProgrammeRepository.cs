using System;
using System.Collections.Generic;
using SmkcApi.EParticipation.Models;

namespace SmkcApi.EParticipation.Repositories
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

