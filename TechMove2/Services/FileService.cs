namespace TechMove2.Services
{
    public interface IFileService
    {
 
        void ValidatePdf(IFormFile file);

        Task<(string relativePath, string fileName)> SavePdfAsync(IFormFile file, string subFolder);
    }

    public class FileService : IFileService
    {
        private static readonly string[] AllowedExtensions = { ".pdf" };
        private static readonly string[] AllowedMimeTypes = { "application/pdf" };
        private const long MaxFileSizeBytes = 10 * 1024 * 1024; // 10 MB

        private readonly IWebHostEnvironment _env;
        private readonly ILogger<FileService> _logger;

        public FileService(IWebHostEnvironment env, ILogger<FileService> logger)
        {
            _env = env;
            _logger = logger;
        }

        public void ValidatePdf(IFormFile file)
        {
            if (file == null || file.Length == 0)
                throw new InvalidOperationException("No file was provided or the file is empty.");

            if (file.Length > MaxFileSizeBytes)
                throw new InvalidOperationException($"File exceeds maximum size of {MaxFileSizeBytes / (1024 * 1024)} MB.");

            var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
            if (!AllowedExtensions.Contains(extension))
                throw new InvalidOperationException(
                    $"Invalid file type '{extension}'. Only PDF files are permitted.");

            if (!AllowedMimeTypes.Contains(file.ContentType.ToLowerInvariant()))
                throw new InvalidOperationException(
                    $"Invalid MIME type '{file.ContentType}'. Only application/pdf is permitted.");
        }

        public async Task<(string relativePath, string fileName)> SavePdfAsync(IFormFile file, string subFolder)
        {
            ValidatePdf(file);

            var uploadsRoot = Path.Combine(_env.WebRootPath, "uploads", subFolder);
            Directory.CreateDirectory(uploadsRoot);

            // Unique filename to avoid collisions
            var uniqueName = $"{Guid.NewGuid():N}_{Path.GetFileName(file.FileName)}";
            var fullPath = Path.Combine(uploadsRoot, uniqueName);

            await using var stream = new FileStream(fullPath, FileMode.Create);
            await file.CopyToAsync(stream);

            _logger.LogInformation("PDF saved: {Path}", fullPath);

            var relativePath = $"/uploads/{subFolder}/{uniqueName}";
            return (relativePath, file.FileName);
        }
    }
}
