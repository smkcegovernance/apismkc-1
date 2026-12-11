using System;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace SMKC.eParticipation.Api.Security
{
    public sealed class CorrelationIdHandler : DelegatingHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            string correlationId;
            var values = request.Headers.Where(h =>
                h.Key.Equals("X-Correlation-ID", StringComparison.OrdinalIgnoreCase));

            correlationId = values.SelectMany(v => v.Value).FirstOrDefault();
            if (string.IsNullOrWhiteSpace(correlationId))
            {
                correlationId = Guid.NewGuid().ToString("N");
            }

            request.Properties["EpCorrelationId"] = correlationId;
            var response = await base.SendAsync(request, cancellationToken);
            response.Headers.TryAddWithoutValidation("X-Correlation-ID", correlationId);
            return response;
        }
    }
}
