
using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Web.Hosting;

namespace SmkcApi.Helpers
{
    public class RazorpayCurlResult
    {
        public int StatusCode { get; set; }
        public string Body { get; set; }
    }

    public static class RazorpayCurlClient
    {
        private const string StatusMarker =
            "\n__RAZORPAY_CURL_HTTP_STATUS__:";

        public static Task<RazorpayCurlResult> PostJsonAsync(
            string url,
            string keyId,
            string keySecret,
            string jsonBody)
        {
            return Task.Run(() =>
                ExecutePost(url, keyId, keySecret, jsonBody));
        }

        private static RazorpayCurlResult ExecutePost(
            string url,
            string keyId,
            string keySecret,
            string jsonBody)
        {
            // Do not permit arbitrary destinations for credentials.
            Uri uri;
            if (!Uri.TryCreate(url, UriKind.Absolute, out uri) ||
                uri.Scheme != Uri.UriSchemeHttps ||
                !uri.Host.Equals("api.razorpay.com",
                    StringComparison.OrdinalIgnoreCase) ||
                uri.Port != 443 ||
                uri.AbsolutePath.TrimEnd('/') !=
                    "/v1/payment_links" ||
                !string.IsNullOrEmpty(uri.Query) ||
                !string.IsNullOrEmpty(uri.Fragment) ||
                !string.IsNullOrEmpty(uri.UserInfo))
            {
                throw new ArgumentException(
                    "Invalid Razorpay payment-link URL.");
            }

            if (string.IsNullOrWhiteSpace(keyId) ||
                string.IsNullOrWhiteSpace(keySecret))
            {
                throw new ArgumentException(
                    "Razorpay credentials are missing.");
            }

            string curlPath = HostingEnvironment.MapPath(
                "~/Tools/bin/curl.exe");

            string caBundlePath = HostingEnvironment.MapPath(
                "~/Tools/bin/cacert.pem");

            if (string.IsNullOrEmpty(curlPath) ||
                !File.Exists(curlPath))
            {
                throw new FileNotFoundException(
                    "curl.exe not found", curlPath);
            }

            if (string.IsNullOrEmpty(caBundlePath) ||
                !File.Exists(caBundlePath))
            {
                throw new FileNotFoundException(
                    "Razorpay CA bundle not found", caBundlePath);
            }

            // Config is supplied through standard input.
            // Credentials and JSON are not process arguments.
            var config = new StringBuilder();

            config.AppendLine("silent");
            config.AppendLine("show-error");
            config.AppendLine("basic");
            config.AppendLine("tlsv1.2");
            config.AppendLine("tls-max = \"1.2\"");
            config.AppendLine("connect-timeout = 10");
            config.AppendLine("max-time = 35");
            config.AppendLine("request = \"POST\"");
            config.AppendLine("url = " + QuoteConfig(
                "https://api.razorpay.com/v1/payment_links"));
            config.AppendLine("cacert = " +
                QuoteConfig(caBundlePath));
            config.AppendLine(
                "header = \"Content-Type: application/json\"");
            config.AppendLine(
                "header = \"Accept: application/json\"");
            config.AppendLine("user = " +
                QuoteConfig(keyId + ":" + keySecret));
            config.AppendLine("data-binary = " +
                QuoteConfig(jsonBody));
            config.AppendLine("write-out = " +
                QuoteConfig(
                    StatusMarker + "%{http_code}"));

            var startInfo = new ProcessStartInfo
            {
                FileName = curlPath,
                WorkingDirectory =
                    Path.GetDirectoryName(curlPath),
                Arguments = "-q --config -",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            };

            using (var process = new Process())
            {
                process.StartInfo = startInfo;

                if (!process.Start())
                    throw new InvalidOperationException(
                        "Unable to start curl.");

                Task<string> outputTask =
                    process.StandardOutput.ReadToEndAsync();

                Task<string> errorTask =
                    process.StandardError.ReadToEndAsync();

                // Keep JSON compact and ASCII-safe when
                // calling this method (see controller below).
                process.StandardInput.Write(config.ToString());
                process.StandardInput.Close();

                if (!process.WaitForExit(45000))
                {
                    try { process.Kill(); }
                    catch { }

                    process.WaitForExit();

                    throw new TimeoutException(
                        "Razorpay request timed out. " +
                        "Payment-link creation status is unknown.");
                }

                string output =
                    outputTask.GetAwaiter().GetResult();
                string error =
                    errorTask.GetAwaiter().GetResult();

                if (process.ExitCode != 0)
                {
                    Trace.TraceError(
                        "[RazorpayCurl] Transport exit code: " +
                        process.ExitCode);

                    // Do not log raw stderr: it could contain
                    // sensitive request or authentication data.
                    throw new InvalidOperationException(
                        "Razorpay transport failed. curl exit code: " +
                        process.ExitCode);
                }

                int markerIndex = output.LastIndexOf(
                    StatusMarker,
                    StringComparison.Ordinal);

                if (markerIndex < 0)
                    throw new InvalidOperationException(
                        "Razorpay HTTP status was not returned.");

                string responseBody =
                    output.Substring(0, markerIndex);

                string statusText =
                    output.Substring(
                        markerIndex + StatusMarker.Length).Trim();

                int statusCode;
                if (!int.TryParse(
                    statusText,
                    NumberStyles.None,
                    CultureInfo.InvariantCulture,
                    out statusCode) ||
                    statusCode < 100 ||
                    statusCode > 599)
                {
                    throw new InvalidOperationException(
                        "Invalid Razorpay HTTP status.");
                }

                return new RazorpayCurlResult
                {
                    StatusCode = statusCode,
                    Body = responseBody
                };
            }
        }

        private static string QuoteConfig(string value)
        {
            if (value == null)
                throw new ArgumentNullException("value");

            return "\"" + value
                .Replace("\\", "\\\\")
                .Replace("\"", "\\\"")
                .Replace("\r", "\\r")
                .Replace("\n", "\\n")
                .Replace("\t", "\\t") + "\"";
        }
    }
}
