using System;
using System.Collections.Generic;

namespace SmkcApi.EParticipation.Models
{
    /// <summary>Safe bilingual API error response.</summary>
    public sealed class ApiErrorResponse
    {
        public ApiErrorResponse(string code, string messageEn, string messageMr)
        {
            Code = code;
            MessageEn = messageEn;
            MessageMr = messageMr;
            FieldErrors = new Dictionary<string, string>();
        }

        public string Code { get; private set; }
        public string MessageEn { get; private set; }
        public string MessageMr { get; private set; }
        public IDictionary<string, string> FieldErrors { get; private set; }
        public string CorrelationId { get; set; }
    }
}

