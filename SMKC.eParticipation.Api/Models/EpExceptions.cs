using System;

namespace SMKC.eParticipation.Api.Models
{
    public sealed class EpValidationException : Exception
    {
        public EpValidationException(string message) : base(message) { }
    }

    public sealed class EpConflictException : Exception
    {
        public EpConflictException(string message) : base(message) { }
    }

    public sealed class EpNotFoundException : Exception
    {
        public EpNotFoundException(string message) : base(message) { }
    }
}
