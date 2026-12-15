using System.Collections.Generic;

namespace SmkcApi.EParticipation.Models
{
    public sealed class ApiV1Envelope<T>
    {
        public ApiV1Envelope(T data, string correlationId)
        {
            Ok = true;
            Data = data;
            CorrelationId = correlationId;
        }

        public bool Ok { get; private set; }
        public T Data { get; private set; }
        public string CorrelationId { get; private set; }
    }

    public sealed class ApiV1ProgrammeDto
    {
        public string ProgrammeCode { get; set; }
        public string DepartmentCode { get; set; }
        public string Slug { get; set; }
        public string ProgrammeType { get; set; }
        public string NameMr { get; set; }
        public string NameEn { get; set; }
        public bool RegistrationOpen { get; set; }
        public string RegistrationStatus { get; set; }
        public bool IsActive { get; set; }
    }

    public sealed class ApiV1ProgrammeSummaryDto
    {
        public ApiV1ProgrammeDto Programme { get; set; }
        public int CourseCount { get; set; }
        public int TotalListedSeatCapacity { get; set; }
    }

    public sealed class ApiV1CourseSummaryDto
    {
        public int CourseId { get; set; }
        public string CourseCode { get; set; }
        public string ProgrammeCode { get; set; }
        public int SrNo { get; set; }
        public string Slug { get; set; }
        public string CourseName { get; set; }
        public string CourseLabelMr { get; set; }
        public string DurationOriginal { get; set; }
        public int DurationDays { get; set; }
        public string DurationMr { get; set; }
        public string DurationEn { get; set; }
        public int ListedSeatCapacity { get; set; }
        public int ApplicationLimit { get; set; }
        public string QualificationBlock { get; set; }
        public bool IsActive { get; set; }
    }

    public sealed class ApiV1CourseCriterionDto
    {
        public string CriterionId { get; set; }
        public int CourseId { get; set; }
        public int DisplayOrder { get; set; }
        public string EntryType { get; set; }
        public string RequirementClass { get; set; }
        public string MarathiKeyword { get; set; }
        public string RawLineMr { get; set; }
        public string CriterionTextMr { get; set; }
        public string CriterionTextEn { get; set; }
        public string EnReviewStatus { get; set; }
    }

    public sealed class ApiV1DocumentRequirementDto
    {
        public string DocRequirementId { get; set; }
        public int CourseId { get; set; }
        public string DocumentCode { get; set; }
        public string Category { get; set; }
        public string RequirementStatus { get; set; }
        public string TitleMr { get; set; }
        public string TitleEn { get; set; }
        public string DescriptionMr { get; set; }
        public string DescriptionEn { get; set; }
        public int DisplayOrder { get; set; }
    }

    public sealed class ApiV1CourseDetailDto
    {
        public ApiV1CourseDetailDto()
        {
            Criteria = new List<ApiV1CourseCriterionDto>();
            DocumentRequirements = new List<ApiV1DocumentRequirementDto>();
        }

        public ApiV1CourseSummaryDto Course { get; set; }
        public IList<ApiV1CourseCriterionDto> Criteria { get; private set; }
        public IList<ApiV1DocumentRequirementDto> DocumentRequirements { get; private set; }
    }

    public sealed class ApiV1CourseAvailabilityDto
    {
        public string CourseSlug { get; set; }
        public bool IsOpen { get; set; }
        public string ReasonCode { get; set; }
    }

    public sealed class ApiV1HealthDto
    {
        public string Status { get; set; }
        public string ApiVersion { get; set; }
        public bool DatabaseHealthy { get; set; }
    }

    public sealed class ApiV1ContactDto
    {
        public string DepartmentCode { get; set; }
        public string DepartmentNameMr { get; set; }
        public string DepartmentNameEn { get; set; }
        public string OfficeAddressMr { get; set; }
        public string OfficeAddressEn { get; set; }
        public string Phone { get; set; }
        public string Email { get; set; }
        public string HelpdeskHours { get; set; }
        public bool DetailsConfirmed { get; set; }
    }
}

