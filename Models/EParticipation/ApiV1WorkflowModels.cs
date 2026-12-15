using System.Collections.Generic;

namespace SmkcApi.EParticipation.Models
{
    public sealed class ApiV1SubmitApplicationRequest
    {
        public string IdempotencyKey { get; set; }
        public string MobileVerificationChallengeId { get; set; }
        public string ProgrammeCode { get; set; }
        public string CourseSlug { get; set; }
        public ApiV1ApplicantRequest Applicant { get; set; }
        public IList<ApiV1EligibilityAnswer> EligibilityResponses { get; set; }
        public IList<ApiV1DocumentMetadata> Documents { get; set; }
        public bool DeclarationAccepted { get; set; }
    }

    public sealed class ApiV1ApplicantRequest
    {
        public string FullName { get; set; }
        public string GenderCode { get; set; }
        public string DateOfBirthIso { get; set; }
        public string MobileNumber { get; set; }
        public string EmailAddress { get; set; }
        public string HighestEducationCode { get; set; }
        public string AddressLine { get; set; }
        public string ClaimedCityCode { get; set; }
        public string PinCode { get; set; }
        public string ResidenceProofType { get; set; }
    }

    public sealed class ApiV1EligibilityAnswer
    {
        public string CriterionId { get; set; }
        public string AnswerCode { get; set; }
        public string SelectedEducationCode { get; set; }
    }

    public sealed class ApiV1DocumentMetadata
    {
        public string UploadId { get; set; }
        public string DocRequirementId { get; set; }
        public string OriginalFileName { get; set; }
        public string ContentType { get; set; }
        public long FileSizeBytes { get; set; }
        public string Sha256Digest { get; set; }
        public bool? IsApplicable { get; set; }
    }

    public sealed class ApiV1DocumentUploadDto
    {
        public string UploadId { get; set; }
        public string DocRequirementId { get; set; }
        public string OriginalFileName { get; set; }
        public string ContentType { get; set; }
        public long FileSizeBytes { get; set; }
        public string Sha256Digest { get; set; }
    }

    public sealed class ApiV1AcknowledgementDto
    {
        public string ApplicationNumber { get; set; }
        public string ProgrammeCode { get; set; }
        public string ProgrammeNameMr { get; set; }
        public string ProgrammeNameEn { get; set; }
        public string CourseCode { get; set; }
        public string CourseSlug { get; set; }
        public string CourseName { get; set; }
        public string ApplicantDisplayName { get; set; }
        public string SubmittedAtIso { get; set; }
        public string Status { get; set; }
        public string CorrelationId { get; set; }
    }

    public sealed class ApiV1SubmitResponseDto
    {
        public bool ReplayedFromIdempotency { get; set; }
        public ApiV1AcknowledgementDto Acknowledgement { get; set; }
    }

    public sealed class ApiV1TrackingChallengeRequest
    {
        public string ApplicationNumber { get; set; }
    }

    public sealed class ApiV1RegistrationOtpRequest
    {
        public string MobileNumber { get; set; }
    }

    public sealed class ApiV1RegistrationOtpDto
    {
        public string ChallengeId { get; set; }
        public string SyntheticTestOtp { get; set; }
    }

    public sealed class ApiV1VerifyRegistrationOtpRequest
    {
        public string MobileNumber { get; set; }
        public string ChallengeId { get; set; }
        public string OtpCode { get; set; }
    }

    public sealed class ApiV1RegistrationOtpVerifiedDto
    {
        public string ChallengeId { get; set; }
        public bool MobileVerified { get; set; }
    }

    public sealed class ApiV1TrackingChallengeDto
    {
        public string ChallengeId { get; set; }
        public string SyntheticTestOtp { get; set; }
    }

    public sealed class ApiV1TrackRequest
    {
        public string ApplicationNumber { get; set; }
        public string ChallengeId { get; set; }
        public string OtpCode { get; set; }
    }

    public sealed class ApiV1StatusHistoryDto
    {
        public string FromStatus { get; set; }
        public string ToStatus { get; set; }
        public string ChangedAtIso { get; set; }
        public string RemarksEn { get; set; }
        public string RemarksMr { get; set; }
    }

    public sealed class ApiV1TrackingDto
    {
        public string ApplicationNumber { get; set; }
        public string ProgrammeCode { get; set; }
        public string CourseCode { get; set; }
        public string CourseName { get; set; }
        public string SubmittedAtIso { get; set; }
        public string Status { get; set; }
        public string DecisionAtIso { get; set; }
        public string RejectionReasonEn { get; set; }
        public string RejectionReasonMr { get; set; }
        public IList<ApiV1StatusHistoryDto> StatusHistory { get; set; }
    }

    public sealed class ApiV1LoginRequest
    {
        public string Username { get; set; }
        public string Password { get; set; }
    }

    public sealed class ApiV1AdminUserDto
    {
        public int UserId { get; set; }
        public string Username { get; set; }
        public string DisplayNameMr { get; set; }
        public string DisplayNameEn { get; set; }
        public string AccountStatus { get; set; }
        public string DepartmentCode { get; set; }
        public int PermissionVersion { get; set; }
        public bool IsSynthetic { get; set; }
        public IList<string> Roles { get; set; }
        public IList<string> EffectivePermissions { get; set; }
        public IList<string> AllowedProgrammeCodes { get; set; }
    }

    public sealed class ApiV1LoginResponseDto
    {
        public bool Authenticated { get; set; }
        public string Token { get; set; }
        public string CsrfToken { get; set; }
        public ApiV1AdminUserDto User { get; set; }
    }

    public sealed class ApiV1SessionResponseDto
    {
        public bool Authenticated { get; set; }
        public ApiV1AdminUserDto User { get; set; }
    }

    public sealed class ApiV1AdminApplicationDto
    {
        public int ApplicationId { get; set; }
        public string ApplicationNumber { get; set; }
        public string ProgrammeCode { get; set; }
        public int CourseId { get; set; }
        public string CourseCode { get; set; }
        public string CourseName { get; set; }
        public string ApplicantName { get; set; }
        public string SubmittedAtIso { get; set; }
        public string StatusCode { get; set; }
        public string DecisionAtIso { get; set; }
        public string RejectionReasonEn { get; set; }
        public string RejectionReasonMr { get; set; }
    }

    public sealed class ApiV1VerificationDto
    {
        public string ItemId { get; set; }
        public string VerificationStatus { get; set; }
        public string Remarks { get; set; }
    }

    public sealed class ApiV1AdminApplicationDetailDto
    {
        public ApiV1AdminApplicationDto Application { get; set; }
        public ApiV1ApplicantRequest Applicant { get; set; }
        public IList<ApiV1AdminDocumentDto> Documents { get; set; }
        public IList<ApiV1VerificationDto> EligibilityVerifications { get; set; }
        public IList<ApiV1VerificationDto> DocumentVerifications { get; set; }
        public IList<ApiV1AdminHistoryDto> StatusHistory { get; set; }
        public ApiV1DecisionDto Decision { get; set; }
    }

    public sealed class ApiV1AdminDocumentDto
    {
        public int AppDocumentId { get; set; }
        public string DocRequirementId { get; set; }
        public string NormalizedFilename { get; set; }
        public string DetectedContentType { get; set; }
        public long FileSizeBytes { get; set; }
        public string Sha256Digest { get; set; }
        public bool IsApplicable { get; set; }
    }

    public sealed class EpDocumentDownloadDto
    {
        public string RelativePath { get; set; }
        public string FileName { get; set; }
        public string ContentType { get; set; }
    }

    public sealed class ApiV1AdminHistoryDto
    {
        public int HistoryId { get; set; }
        public string PreviousStatus { get; set; }
        public string NewStatus { get; set; }
        public string OccurredAtIso { get; set; }
        public string ActorId { get; set; }
        public string ReasonEn { get; set; }
        public string ReasonMr { get; set; }
    }

    public sealed class ApiV1DecisionDto
    {
        public string DecisionCode { get; set; }
        public string DecidedByUserId { get; set; }
        public string DecidedAtIso { get; set; }
        public string RejectionReasonEn { get; set; }
        public string RejectionReasonMr { get; set; }
    }

    public sealed class ApiV1VerificationRequest
    {
        public string Status { get; set; }
        public string Remarks { get; set; }
    }

    public sealed class ApiV1RejectRequest
    {
        public string RejectionReason { get; set; }
    }

    public sealed class ApiV1CourseReportDto
    {
        public int SrNo { get; set; }
        public string CourseCode { get; set; }
        public string Slug { get; set; }
        public string CourseName { get; set; }
        public string CourseNameMr { get; set; }
        public int ListedSeatCapacity { get; set; }
        public int ReceivedCount { get; set; }
        public int SubmittedCount { get; set; }
        public int UnderReviewCount { get; set; }
        public int AcceptedCount { get; set; }
        public int RejectedCount { get; set; }
        public int PendingScrutinyCount { get; set; }
        public int RemainingSeats { get; set; }
        public bool ProgrammeRegistrationOpen { get; set; }
        public bool PermanentlyClosed { get; set; }
        public bool RegistrationOpen { get; set; }
    }

    public sealed class ApiV1DashboardDto
    {
        public string ProgrammeCode { get; set; }
        public int TotalCourses { get; set; }
        public int TotalListedCapacity { get; set; }
        public int TotalReceivedCount { get; set; }
        public int SubmittedCount { get; set; }
        public int UnderReviewCount { get; set; }
        public int AcceptedCount { get; set; }
        public int RejectedCount { get; set; }
        public int PendingScrutinyCount { get; set; }
        public IList<ApiV1CourseReportDto> Courses { get; set; }
    }

    public sealed class ApiV1PolicySettingDto
    {
        public string Key { get; set; }
        public string Value { get; set; }
        public bool IsActive { get; set; }
        public string UpdatedAtIso { get; set; }
    }

    public sealed class ApiV1SettingsDto
    {
        public string ProgrammeCode { get; set; }
        public bool RegistrationOpen { get; set; }
        public string RegistrationStatus { get; set; }
        public bool SyntheticAuthEnabled { get; set; }
        public IList<ApiV1PolicySettingDto> Policies { get; set; }
    }

    public sealed class ApiV1UpdateUserStatusRequest
    {
        public string AccountStatus { get; set; }
    }

    public sealed class ApiV1CreateAdminUserRequest
    {
        public string Username { get; set; }
        public string DisplayNameMr { get; set; }
        public string DisplayNameEn { get; set; }
        public string DepartmentCode { get; set; }
        public string InitialPassword { get; set; }
        public string AccountStatus { get; set; }
        public IList<string> Roles { get; set; }
        public IList<string> AllowedProgrammeCodes { get; set; }
    }

    public sealed class ApiV1UpdateAdminUserRequest
    {
        public string DisplayNameMr { get; set; }
        public string DisplayNameEn { get; set; }
        public string DepartmentCode { get; set; }
        public string AccountStatus { get; set; }
        public IList<string> Roles { get; set; }
        public IList<string> AllowedProgrammeCodes { get; set; }
    }

    public sealed class ApiV1ResetAdminUserPasswordRequest
    {
        public string NewPassword { get; set; }
    }

    public sealed class ApiV1ChangePasswordRequest
    {
        public string CurrentPassword { get; set; }
        public string NewPassword { get; set; }
    }

    public sealed class ApiV1UpdateSettingsRequest
    {
        public bool RegistrationOpen { get; set; }
    }

    public sealed class ApiV1UpdateCourseRegistrationRequest
    {
        public bool RegistrationOpen { get; set; }
    }
}

