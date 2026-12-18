using System;
using System.Configuration;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using SmkcApi.EParticipation.Models;

namespace SmkcApi.EParticipation.Security
{
    public sealed class PortalAuthenticationHandler : DelegatingHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            if (!RequiresServiceIdentity(request))
            {
                return base.SendAsync(request, cancellationToken);
            }

            var configuredClientId = ConfigurationManager.AppSettings["Ep_PortalClientId"];
            var configuredSecretHash = ConfigurationManager.AppSettings["Ep_PortalClientSecretHash"];
            var allowSyntheticAuth =
                string.Equals(
                    ConfigurationManager.AppSettings["Ep_AllowSyntheticAuth"],
                    "true",
                    StringComparison.OrdinalIgnoreCase);

            if (allowSyntheticAuth && IsLoopbackRequest(request))
            {
                return base.SendAsync(request, cancellationToken);
            }

            string clientId;
            string secret;
            request.Headers.TryGetValues("X-EP-Client-ID", out var clientIdValues);
            request.Headers.TryGetValues("X-EP-Client-Secret", out var secretValues);
            clientId = clientIdValues == null ? null : Join(clientIdValues);
            secret = secretValues == null ? null : Join(secretValues);

            if (string.IsNullOrWhiteSpace(configuredClientId)
                || string.IsNullOrWhiteSpace(configuredSecretHash)
                || !string.Equals(clientId, configuredClientId, StringComparison.Ordinal)
                || !SecretMatches(secret, configuredSecretHash))
            {
                var response = request.CreateResponse(
                    HttpStatusCode.Unauthorized,
                    new ApiErrorResponse("PORTAL_UNAUTHORIZED",
                        "Authorized e-Participation portal identity is required",
                        "मान्य पोर्टल ओळख आवश्यक आहे"));
                return Task.FromResult(response);
            }

            return base.SendAsync(request, cancellationToken);
        }

        private static bool RequiresServiceIdentity(HttpRequestMessage request)
        {
            var absolutePath = request.RequestUri.AbsolutePath;
            if (!absolutePath.StartsWith("/api/v1", StringComparison.OrdinalIgnoreCase)
                && !absolutePath.StartsWith("/eparticipation", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            if (absolutePath.EndsWith("/health", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            return request.Method != HttpMethod.Get
                || absolutePath.Contains("/applications")
                || absolutePath.Contains("/admin");
        }

        private static bool IsLoopbackRequest(HttpRequestMessage request)
        {
            if (request == null || request.RequestUri == null)
            {
                return false;
            }

            var host = request.RequestUri.DnsSafeHost;
            return string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase)
                || string.Equals(host, "127.0.0.1", StringComparison.Ordinal)
                || string.Equals(host, "::1", StringComparison.Ordinal);
        }

        private static bool SecretMatches(string secret, string configuredHash)
        {
            if (string.IsNullOrWhiteSpace(secret))
            {
                return false;
            }

            using (var sha = SHA256.Create())
            {
                var actual = sha.ComputeHash(Encoding.UTF8.GetBytes(secret));
                var expected = ConvertFromHex(configuredHash);
                if (expected == null || actual.Length != expected.Length)
                {
                    return false;
                }

                var diff = 0;
                for (var i = 0; i < actual.Length; i++)
                {
                    diff |= actual[i] ^ expected[i];
                }

                return diff == 0;
            }
        }

        private static byte[] ConvertFromHex(string value)
        {
            if (value == null || value.Length != 64)
            {
                return null;
            }

            var bytes = new byte[32];
            try
            {
                for (var i = 0; i < bytes.Length; i++)
                {
                    bytes[i] = Convert.ToByte(value.Substring(i * 2, 2), 16);
                }

                return bytes;
            }
            catch (FormatException)
            {
                return null;
            }
        }

        private static string Join(System.Collections.Generic.IEnumerable<string> values)
        {
            return string.Join(",", values);
        }
    }
}

