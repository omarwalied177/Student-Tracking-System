using Microsoft.AspNetCore.Http;

namespace StudentTrackingSystem.Pl.Services
{
    /// <summary>
    /// Stores uploaded files outside wwwroot, under a configurable root, and hands them
    /// back only through authorized controller actions. Rejects path segments in the
    /// client file name, disallowed extensions and files over the size limit.
    /// </summary>
    public class FileStorageService
    {
        public const long MaxBytes = 10 * 1024 * 1024;

        private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".pdf", ".doc", ".docx", ".ppt", ".pptx", ".xls", ".xlsx", ".txt",
            ".png", ".jpg", ".jpeg"
        };

        public const long MaxImageBytes = 5 * 1024 * 1024;

        private static readonly HashSet<string> AllowedImageExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".png", ".jpg", ".jpeg", ".webp"
        };

        private readonly string _root;

        public FileStorageService(IWebHostEnvironment environment, IConfiguration configuration)
        {
            var configured = configuration["FileStorage:RootPath"];
            _root = string.IsNullOrWhiteSpace(configured)
                ? Path.Combine(environment.ContentRootPath, "App_Data", "uploads")
                : Path.GetFullPath(configured);

            Directory.CreateDirectory(_root);
        }

        public string RootPath => _root;

        /// <summary>Returns null when the file is acceptable, otherwise the message to show the user.</summary>
        public string? Validate(IFormFile? file)
        {
            if (file == null || file.Length == 0)
                return "Choose a file to upload.";

            if (file.Length > MaxBytes)
                return $"The file is larger than {MaxBytes / (1024 * 1024)} MB.";

            var extension = Path.GetExtension(Path.GetFileName(file.FileName));
            if (string.IsNullOrEmpty(extension) || !AllowedExtensions.Contains(extension))
                return "That file type is not allowed. Allowed types: "
                    + string.Join(", ", AllowedExtensions.OrderBy(e => e, StringComparer.OrdinalIgnoreCase)) + ".";

            return SignatureProblem(extension, ReadHead(file));
        }

        /// <summary>Same contract as <see cref="Validate"/> but for profile images.</summary>
        public string? ValidateImage(IFormFile? file)
        {
            if (file == null || file.Length == 0)
                return "Choose an image to upload.";

            if (file.Length > MaxImageBytes)
                return $"The image is larger than {MaxImageBytes / (1024 * 1024)} MB.";

            var extension = Path.GetExtension(Path.GetFileName(file.FileName));
            if (string.IsNullOrEmpty(extension) || !AllowedImageExtensions.Contains(extension))
                return "That image type is not allowed. Allowed types: .png, .jpg, .jpeg, .webp.";

            return SignatureProblem(extension, ReadHead(file));
        }

        private static string? SignatureProblem(string extension, byte[] head) =>
            StudentTrackingSystem.BLL.Domain.UploadSignatures.Problem(extension, head);

        /// <summary>The first bytes of the upload, enough for every signature above.</summary>
        private static byte[] ReadHead(IFormFile file, int count = 512)
        {
            var wanted = (int)Math.Min(Math.Min(file.Length, count), int.MaxValue);
            if (wanted <= 0)
                return Array.Empty<byte>();

            using var stream = file.OpenReadStream();
            var buffer = new byte[wanted];
            var read = 0;
            while (read < buffer.Length)
            {
                var chunk = stream.Read(buffer, read, buffer.Length - read);
                if (chunk <= 0)
                    break;
                read += chunk;
            }

            return read == buffer.Length ? buffer : buffer[..read];
        }

        /// <summary>Validates and stores the file, returning the stored name.</summary>
        public async Task<string> SaveAsync(IFormFile file, string folder)
        {
            var error = Validate(file);
            if (error != null)
                throw new InvalidOperationException(error);

            var extension = Path.GetExtension(Path.GetFileName(file.FileName));
            var storedName = Guid.NewGuid().ToString("N") + extension;

            var directory = Path.Combine(_root, folder);
            Directory.CreateDirectory(directory);

            var fullPath = Path.GetFullPath(Path.Combine(directory, storedName));
            if (!fullPath.StartsWith(_root, StringComparison.Ordinal))
                throw new InvalidOperationException("Invalid file name.");

            await using var stream = new FileStream(fullPath, FileMode.CreateNew);
            await file.CopyToAsync(stream);

            return storedName;
        }

        /// <summary>Full path of a stored file, or null when it does not exist.</summary>
        public string? Resolve(string folder, string? storedName)
        {
            if (string.IsNullOrWhiteSpace(storedName))
                return null;

            var fullPath = Path.GetFullPath(Path.Combine(_root, folder, Path.GetFileName(storedName)));
            return fullPath.StartsWith(_root, StringComparison.Ordinal) && File.Exists(fullPath) ? fullPath : null;
        }

        public static string ContentTypeFor(string path) => Path.GetExtension(path).ToLowerInvariant() switch
        {
            ".pdf" => "application/pdf",
            ".png" => "image/png",
            ".jpg" or ".jpeg" => "image/jpeg",
            ".doc" => "application/msword",
            ".docx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
            ".xls" => "application/vnd.ms-excel",
            ".xlsx" => "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            ".ppt" => "application/vnd.ms-powerpoint",
            ".pptx" => "application/vnd.openxmlformats-officedocument.presentationml.presentation",
            ".txt" => "text/plain",
            _ => "application/octet-stream"
        };
    }
}
