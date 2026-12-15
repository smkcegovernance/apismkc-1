using System.Collections.Generic;
using SmkcApi.EParticipation.Models;

namespace SmkcApi.EParticipation.Repositories
{
    public interface IEpApiV1Repository
    {
        bool IsDatabaseHealthy();
        ApiV1ContactDto GetContact();
        IList<ApiV1ProgrammeDto> GetProgrammes();
        ApiV1ProgrammeSummaryDto GetProgramme(string programmeCode);
        IList<ApiV1CourseSummaryDto> GetProgrammeCourses(string programmeCode);
        ApiV1CourseDetailDto GetCourseDetail(string slug);
        ApiV1CourseAvailabilityDto GetCourseAvailability(string slug);
    }
}

