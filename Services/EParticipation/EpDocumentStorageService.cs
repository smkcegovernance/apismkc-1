using System;
using System.Configuration;
using System.IO;
using System.Net;
using System.Security.Cryptography;

namespace SmkcApi.EParticipation.Services
{
    public sealed class EpDocumentStoredFile
    {
        public string StorageFileName { get; set; }
        public string RelativePath { get; set; }
        public string Sha256 { get; set; }
        public long Size { get; set; }
    }

    public sealed class EpDocumentStorageService
    {
        private readonly string _host;
        private readonly int _port;
        private readonly string _user;
        private readonly string _password;
        private readonly string _basePath;

        public EpDocumentStorageService()
        {
            _host = Setting("Ep_FtpHost", Setting("Ftp_Host", "192.168.40.47"));
            _port = ParseInt(Setting("Ep_FtpPort", Setting("Ftp_Port", "21")), 21);
            _user = Setting("Ep_FtpUser", Setting("Ftp_User", string.Empty));
            _password = Setting("Ep_FtpPassword", Setting("Ftp_Password", string.Empty));
            _basePath = Setting("Ep_FtpBasePath", "/e-participation").TrimEnd('/');
        }

        public static bool IsAllowedFile(string originalFileName, string contentType, byte[] bytes)
        {
            if (bytes == null || bytes.Length == 0)
                return false;

            var maxBytes = ParseInt(
                ConfigurationManager.AppSettings["Ep_MaxUploadBytes"], 5 * 1024 * 1024);
            if (bytes.LongLength > maxBytes)
                return false;

            var extension = Path.GetExtension(originalFileName ?? "").ToLowerInvariant();
            if (extension == ".pdf" && contentType == "application/pdf")
                return StartsWith(bytes, 0x25, 0x50, 0x44, 0x46);
            if ((extension == ".jpg" || extension == ".jpeg") &&
                (contentType == "image/jpeg" || contentType == "image/jpg"))
                return StartsWith(bytes, 0xff, 0xd8, 0xff);
            if (extension == ".png" && contentType == "image/png")
                return StartsWith(bytes, 0x89, 0x50, 0x4e, 0x47);

            return false;
        }

        public EpDocumentStoredFile UploadQuarantine(
            string originalFileName,
            string contentType,
            byte[] bytes)
        {
            if (!IsAllowedFile(originalFileName, contentType, bytes))
                throw new ArgumentException("File signature, type, extension, or size is invalid");

            var extension = Path.GetExtension(originalFileName).ToLowerInvariant();
            var storageName = Guid.NewGuid().ToString("N") + extension;
            var relativePath =
                _basePath + "/quarantine/" + DateTime.UtcNow.ToString("yyyyMMdd") + "/" + storageName;

            EnsureDirectory(Path.GetDirectoryName(relativePath).Replace('\\', '/'));
            Upload(relativePath, bytes);

            return new EpDocumentStoredFile
            {
                StorageFileName = storageName,
                RelativePath = relativePath,
                Sha256 = ComputeHash(bytes),
                Size = bytes.LongLength
            };
        }

        public string Finalize(
            string quarantinePath,
            string programmeCode,
            string applicationNumber,
            string storageFileName)
        {
            var finalPath = string.Join("/", new[]
            {
                _basePath,
                Uri.EscapeDataString(programmeCode),
                DateTime.UtcNow.Year.ToString(),
                Uri.EscapeDataString(applicationNumber),
                storageFileName
            });
            EnsureDirectory(Path.GetDirectoryName(finalPath).Replace('\\', '/'));
            var bytes = Download(quarantinePath);
            Upload(finalPath, bytes);
            Delete(quarantinePath);
            return finalPath;
        }

        public byte[] Download(string relativePath)
        {
            if (string.IsNullOrWhiteSpace(relativePath) ||
                !relativePath.StartsWith(_basePath + "/", StringComparison.Ordinal))
                throw new InvalidOperationException("Invalid document path");

            var request = CreateRequest(relativePath, WebRequestMethods.Ftp.DownloadFile);
            using (var response = (FtpWebResponse)request.GetResponse())
            using (var stream = response.GetResponseStream())
            using (var memory = new MemoryStream())
            {
                stream.CopyTo(memory);
                return memory.ToArray();
            }
        }

        public void Delete(string relativePath)
        {
            var request = CreateRequest(relativePath, WebRequestMethods.Ftp.DeleteFile);
            using (var response = (FtpWebResponse)request.GetResponse()) { }
        }

        private void Upload(string relativePath, byte[] bytes)
        {
            var request = CreateRequest(relativePath, WebRequestMethods.Ftp.UploadFile);
            request.ContentLength = bytes.Length;
            using (var stream = request.GetRequestStream())
                stream.Write(bytes, 0, bytes.Length);
            using (var response = (FtpWebResponse)request.GetResponse()) { }
        }

        private void Rename(string source, string destination)
        {
            var request = CreateRequest(source, WebRequestMethods.Ftp.Rename);
            request.RenameTo = Path.GetFileName(destination);
            using (var response = (FtpWebResponse)request.GetResponse()) { }
        }

        private void EnsureDirectory(string path)
        {
            var normalized = "";
            foreach (var segment in path.Trim('/').Split('/'))
            {
                if (string.IsNullOrWhiteSpace(segment)) continue;
                normalized += "/" + segment;
                try
                {
                    using (var response =
                        (FtpWebResponse)CreateRequest(
                            normalized, WebRequestMethods.Ftp.MakeDirectory).GetResponse()) { }
                }
                catch (WebException ex)
                {
                    var ftp = ex.Response as FtpWebResponse;
                    if (ftp == null ||
                        ftp.StatusCode != FtpStatusCode.ActionNotTakenFileUnavailable)
                        throw;
                }
            }
        }

        private FtpWebRequest CreateRequest(string path, string method)
        {
            var request = (FtpWebRequest)WebRequest.Create(
                new Uri(string.Format("ftp://{0}:{1}{2}", _host, _port, path)));
            request.Method = method;
            request.Credentials = new NetworkCredential(_user, _password);
            request.UseBinary = true;
            request.UsePassive = true;
            request.KeepAlive = false;
            request.Timeout = 30000;
            request.ReadWriteTimeout = 30000;
            return request;
        }

        private static bool StartsWith(byte[] bytes, params byte[] prefix)
        {
            if (bytes.Length < prefix.Length) return false;
            for (var i = 0; i < prefix.Length; i++)
                if (bytes[i] != prefix[i]) return false;
            return true;
        }

        private static string ComputeHash(byte[] bytes)
        {
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(bytes))
                    .Replace("-", "").ToLowerInvariant();
        }

        private static string Setting(string key, string fallback)
        {
            var value = ConfigurationManager.AppSettings[key];
            return string.IsNullOrWhiteSpace(value) ? fallback : value;
        }

        private static int ParseInt(string value, int fallback)
        {
            int result;
            return int.TryParse(value, out result) ? result : fallback;
        }
    }
}
