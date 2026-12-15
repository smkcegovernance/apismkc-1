using System;
using System.Collections.Generic;

namespace SmkcApi.EParticipation.Models
{
    /// <summary>Health status for one external dependency.</summary>
    public sealed class DependencyHealthResponse
    {
        public DependencyHealthResponse(string status)
        {
            Status = status;
        }

        public string Status { get; set; }
    }

    /// <summary>Safe e-Participation health response.</summary>
    public sealed class HealthResponse
    {
        public HealthResponse(string status, string version)
        {
            Status = status;
            Version = version;
            Database = new DependencyHealthResponse("unknown");
            Ftp = new DependencyHealthResponse("not_configured");
        }

        public string Status { get; set; }
        public string Version { get; private set; }
        public DependencyHealthResponse Database { get; set; }
        public DependencyHealthResponse Ftp { get; set; }
    }

    /// <summary>Public programme summary.</summary>
    public sealed class ProgrammeResponse
    {
        public int ProgrammeId { get; set; }
        public string ProgrammeCode { get; set; }
        public string NameEn { get; set; }
        public string NameMr { get; set; }
        public string Status { get; set; }
        public bool RegistrationEnabled { get; set; }
        public DateTimeOffset? RegistrationStartsAt { get; set; }
        public DateTimeOffset? RegistrationEndsAt { get; set; }
    }

    /// <summary>Public course summary and capacity.</summary>
    public sealed class CourseResponse
    {
        public int CourseId { get; set; }
        public string Slug { get; set; }
        public string NameMr { get; set; }
        public string NameEn { get; set; }
        public int ListedCapacity { get; set; }
        public int ApprovedApplicationLimit { get; set; }
        public int ReceivedCount { get; set; }
        public int AcceptedCount { get; set; }
        public int UnderReviewCount { get; set; }
        public int RejectedCount { get; set; }
        public bool PermanentlyClosed { get; set; }
        public bool RegistrationAvailable { get; set; }
    }

    /// <summary>Applicant data submitted for a course application.</summary>
    public sealed class ApplicantSubmission
    {
        public string FullName { get; set; }
        public string FullNameMr { get; set; }
        public string MobileNumber { get; set; }
        public string Email { get; set; }
        public string Address { get; set; }
        public DateTimeOffset? DateOfBirth { get; set; }
        public string Gender { get; set; }
    }

    /// <summary>Eligibility answer submitted for an application.</summary>
    public sealed class EligibilityResponseSubmission
    {
        public int CriterionId { get; set; }
        public string ResponseValue { get; set; }
        public bool? ResponseBoolean { get; set; }
    }

    /// <summary>Declaration acceptance submitted for an application.</summary>
    public sealed class DeclarationSubmission
    {
        public string DeclarationCode { get; set; }
        public bool Accepted { get; set; }
        public string AcceptedText { get; set; }
    }

    /// <summary>Request to submit a new e-Participation application.</summary>
    public sealed class CreateApplicationRequest
    {
        public string ProgrammeCode { get; set; }
        public string CourseSlug { get; set; }
        public ApplicantSubmission Applicant { get; set; }
        public IList<EligibilityResponseSubmission> EligibilityResponses { get; set; }
        public IList<DeclarationSubmission> Declarations { get; set; }
    }

    /// <summary>Acknowledgement returned after a successful committed application.</summary>
    public sealed class ApplicationAcknowledgement
    {
        public int ApplicationId { get; set; }
        public string ApplicationNumber { get; set; }
        public string Status { get; set; }
        public DateTimeOffset SubmittedAt { get; set; }
        public bool Replayed { get; set; }
    }
}

