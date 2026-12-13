using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Logging;

namespace GymManagementBLL.Services.AttachmentService
{
    public class AttachmentService : IAttachmentService
    {
        private readonly long _maxFileSize = 5 * 1024 * 1024; // 5 MB
        private readonly string[] _allowedExtensions = { ".jpg", ".jpeg", ".png" };

        private readonly IWebHostEnvironment _env;
        private readonly ILogger<AttachmentService> _logger;

        public AttachmentService(IWebHostEnvironment env, ILogger<AttachmentService> logger)

        {
            _env = env;
            _logger = logger;

        }
        public bool Delete(string fileName, string folderName)
        {

            if (string.IsNullOrEmpty(fileName) || string.IsNullOrEmpty(folderName)) return false;

            try
            {
                var fullPath = Path.Combine(_env.WebRootPath, folderName, fileName);

                if (!File.Exists(fullPath)) return false;
                File.Delete(fullPath);
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to delete attachment {File}.", fileName);
                return false;
            }
        }

        public async Task<string?> UploadAsync(Stream fileStream, string fileName, string folderName, CancellationToken ct = default)
        {
            if (fileStream is null || !fileStream.CanRead) return null;
            var extension = Path.GetExtension(fileName).ToLowerInvariant();
            if (!_allowedExtensions.Contains(extension)) return null;

            using var content = new MemoryStream();
            var buffer = new byte[81920];
            int read;
            while ((read = await fileStream.ReadAsync(buffer.AsMemory(), ct)) > 0)
            {
                if (content.Length + read > _maxFileSize) return null;
                await content.WriteAsync(buffer.AsMemory(0, read), ct);
            }
            var bytes = content.ToArray();
            if (!IsValidImage(bytes, extension)) return null;

            var uploadsFolder = Path.Combine(_env.ContentRootPath, folderName);
            Directory.CreateDirectory(uploadsFolder);
            var storedFileName = $"{Guid.NewGuid()}{extension}";
            var filePath = Path.Combine(uploadsFolder, storedFileName);
            try
            {
                await using var fs = new FileStream(filePath, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                await fs.WriteAsync(bytes.AsMemory(), ct);
                return storedFileName;
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to upload file {FileName}.", fileName);
                return null;
            }
        }

        private static bool IsValidImage(byte[] bytes, string extension)
        {
            var png = extension == ".png";
            if (png)
            {
                byte[] signature = { 137, 80, 78, 71, 13, 10, 26, 10 };
                byte[] end = { 0, 0, 0, 0, 73, 69, 78, 68, 174, 66, 96, 130 };
                if (bytes.Length < 33 || !bytes.AsSpan(0, 8).SequenceEqual(signature) ||
                    !bytes.AsSpan(bytes.Length - end.Length).SequenceEqual(end)) return false;
            }
            else if (extension is ".jpg" or ".jpeg")
            {
                if (bytes.Length < 4 || bytes[0] != 255 || bytes[1] != 216 || bytes[2] != 255 ||
                    bytes[^2] != 255 || bytes[^1] != 217) return false;
            }
            else return false;

            try
            {
                using var stream = new MemoryStream(bytes, false);
                var info = StbImageSharp.ImageInfo.FromStream(stream);
                if (info is null || info.Value.Width <= 0 || info.Value.Height <= 0 ||
                    (long)info.Value.Width * info.Value.Height > 16_000_000) return false;
                stream.Position = 0;
                var decoded = StbImageSharp.ImageResult.FromStream(stream, StbImageSharp.ColorComponents.RedGreenBlueAlpha);
                return decoded.Width == info.Value.Width && decoded.Height == info.Value.Height &&
                    decoded.Data.LongLength == (long)decoded.Width * decoded.Height * 4;
            }
            catch (Exception ex) when (ex is not OutOfMemoryException && ex is not OperationCanceledException)
            {
                return false;
            }
        }

        public (Stream Stream, string ContentType)? GetFile(string fileName, string folderName)
        {
            if (string.IsNullOrEmpty(fileName) || string.IsNullOrEmpty(folderName)) return null;

            var fullPath = Path.Combine(_env.ContentRootPath, folderName, fileName);

            if (!File.Exists(fullPath)) return null;

            var contentType = Path.GetExtension(fullPath).ToLowerInvariant() switch
            {
                ".jpg" or ".jpeg" => "image/jpeg",
                ".png" => "image/png",
                _ => "application/octet-stream"
            };

            var stream = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read);
            return (stream, contentType);
        }
    }
}
