using HillyStore.Application.Common.Interfaces;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Webp;
using SixLabors.ImageSharp.Processing;

namespace HillyStore.Infrastructure.Storage;

public class LocalImageStorageService : IImageStorageService
{
    private readonly IHostEnvironment _environment;
    private readonly ILogger<LocalImageStorageService> _logger;
    private const string UploadsFolder = "uploads/products";

    public LocalImageStorageService(IHostEnvironment environment, ILogger<LocalImageStorageService> logger)
    {
        _environment = environment;
        _logger = logger;
    }

    public async Task<string> SaveProductImageAsync(Stream fileStream, string originalFileName, CancellationToken cancellationToken = default)
    {
        var targetDir = Path.Combine(_environment.ContentRootPath, "wwwroot", UploadsFolder);
        if (!Directory.Exists(targetDir))
        {
            Directory.CreateDirectory(targetDir);
        }

        var fileName = $"{Guid.NewGuid():N}.webp";
        var filePath = Path.Combine(targetDir, fileName);

        using var image = await Image.LoadAsync(fileStream, cancellationToken);

        // Redimensionar si supera 1200px de ancho preservando aspect ratio
        if (image.Width > 1200)
        {
            var newHeight = (int)((1200.0 / image.Width) * image.Height);
            image.Mutate(x => x.Resize(1200, newHeight));
        }

        var encoder = new WebpEncoder
        {
            Quality = 85
        };

        await image.SaveAsWebpAsync(filePath, encoder, cancellationToken);
        _logger.LogInformation("Foto guardada y optimizada en WebP: {FilePath}", filePath);

        return $"/{UploadsFolder}/{fileName}".Replace('\\', '/');
    }

    public Task DeleteProductImageAsync(string imageUrl, CancellationToken cancellationToken = default)
    {
        try
        {
            var relativePath = imageUrl.TrimStart('/').Replace('/', Path.DirectorySeparatorChar);
            var filePath = Path.Combine(_environment.ContentRootPath, "wwwroot", relativePath);

            if (File.Exists(filePath))
            {
                File.Delete(filePath);
                _logger.LogInformation("Foto eliminada de disco: {FilePath}", filePath);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "No se pudo eliminar el archivo físico de la foto: {ImageUrl}", imageUrl);
        }

        return Task.CompletedTask;
    }
}
