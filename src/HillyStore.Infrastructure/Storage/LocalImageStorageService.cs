using HillyStore.Application.Common.Exceptions;
using HillyStore.Application.Common.Interfaces;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SkiaSharp;

namespace HillyStore.Infrastructure.Storage;

public class LocalImageStorageService : IImageStorageService
{
    private readonly IHostEnvironment _environment;
    private readonly ILogger<LocalImageStorageService> _logger;
    private const string UploadsFolder = "uploads/products";
    private const int MaxWidth = 1200;
    private const long MaxFileSizeBytes = 10 * 1024 * 1024; // 10 MB límite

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

        using var memoryStream = new MemoryStream();
        await fileStream.CopyToAsync(memoryStream, cancellationToken);

        // 1. Validar tamaño máximo
        if (memoryStream.Length > MaxFileSizeBytes)
        {
            throw new ValidationException("file", "El archivo excede el tamaño máximo permitido de 10 MB.");
        }

        if (memoryStream.Length < 12)
        {
            throw new ValidationException("file", "El archivo es demasiado pequeño o no es una imagen válida.");
        }

        var buffer = memoryStream.ToArray();

        // 2. Blindaje con Magic Bytes: Rechazar cualquier formato que no sea JPEG, PNG o WebP
        if (!IsValidImageHeader(buffer))
        {
            throw new ValidationException("file", "Formato de imagen no permitido o no seguro. Solo se admiten archivos JPEG, PNG o WebP.");
        }

        // 3. Inspeccionar metadatos con SKCodec antes de descompresión en memoria
        using var codecStream = new MemoryStream(buffer);
        using var codec = SKCodec.Create(codecStream);
        if (codec == null)
        {
            throw new ValidationException("file", "No se pudo decodificar la imagen. El archivo puede estar dañado.");
        }

        // 4. Protección contra bombas de descompresión (dimensiones astronómicas)
        if (codec.Info.Width > 8000 || codec.Info.Height > 8000)
        {
            throw new ValidationException("file", "Las dimensiones de la imagen exceden el límite máximo permitido (8000x8000 px).");
        }

        // 5. Decodificar bitmap de forma segura con el motor Skia de Google
        using var originalBitmap = SKBitmap.Decode(codec);
        if (originalBitmap == null)
        {
            throw new ValidationException("file", "Error al procesar el mapa de bits de la imagen.");
        }

        var fileName = $"{Guid.NewGuid():N}.webp";
        var filePath = Path.Combine(targetDir, fileName);

        SKBitmap bitmapToEncode = originalBitmap;
        SKBitmap? resizedBitmap = null;
        SKBitmap? orientedBitmap = null;

        try
        {
            // 6. Redimensionar si supera 1200px de ancho (ya orientada) preservando aspect ratio
            var origin = codec.EncodedOrigin;
            var visibleWidth = SwapsAxes(origin) ? originalBitmap.Height : originalBitmap.Width;
            if (visibleWidth > MaxWidth)
            {
                var scale = (double)MaxWidth / visibleWidth;
                var newWidth = Math.Max(1, (int)Math.Round(originalBitmap.Width * scale));
                var newHeight = Math.Max(1, (int)Math.Round(originalBitmap.Height * scale));
                var imageInfo = new SKImageInfo(newWidth, newHeight, originalBitmap.ColorType, originalBitmap.AlphaType);
                resizedBitmap = originalBitmap.Resize(imageInfo, SKFilterQuality.High);
                if (resizedBitmap != null)
                {
                    bitmapToEncode = resizedBitmap;
                }
            }

            // 7. Aplicar la orientación EXIF: WebP se guarda sin esos metadatos
            if (origin != SKEncodedOrigin.TopLeft)
            {
                orientedBitmap = ApplyOrientation(bitmapToEncode, origin);
                bitmapToEncode = orientedBitmap;
            }

            // 8. Comprimir y codificar en formato WebP con calidad 85
            using var image = SKImage.FromBitmap(bitmapToEncode);
            using var encodedData = image.Encode(SKEncodedImageFormat.Webp, 85);
            if (encodedData == null)
            {
                throw new InvalidOperationException("No fue posible codificar la imagen en formato WebP.");
            }

            await using var outputStream = new FileStream(filePath, FileMode.Create, FileAccess.Write, FileShare.None, 4096, true);
            encodedData.SaveTo(outputStream);
            await outputStream.FlushAsync(cancellationToken);

            _logger.LogInformation("Foto guardada y optimizada en WebP mediante SkiaSharp: {FilePath}", filePath);
        }
        finally
        {
            resizedBitmap?.Dispose();
            orientedBitmap?.Dispose();
        }

        return $"/{UploadsFolder}/{fileName}".Replace('\\', '/');
    }

    public Task DeleteProductImageAsync(string imageUrl, CancellationToken cancellationToken = default)
    {
        try
        {
            var relativePath = imageUrl.TrimStart('/').Replace('/', Path.DirectorySeparatorChar);
            var filePath = Path.Combine(_environment.ContentRootPath, "wwwroot", relativePath);

            // Evitar Path Traversal asegurando que el archivo resida dentro de wwwroot
            var fullWwwroot = Path.GetFullPath(Path.Combine(_environment.ContentRootPath, "wwwroot"));
            var fullFilePath = Path.GetFullPath(filePath);

            if (!fullFilePath.StartsWith(fullWwwroot, StringComparison.OrdinalIgnoreCase))
            {
                _logger.LogWarning("Intento sospechoso de acceso fuera de wwwroot: {FilePath}", filePath);
                return Task.CompletedTask;
            }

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

    private static bool SwapsAxes(SKEncodedOrigin origin) => origin is
        SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop or SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;

    private static SKBitmap ApplyOrientation(SKBitmap source, SKEncodedOrigin origin)
    {
        float w = source.Width, h = source.Height;

        // (scaleX, skewX, transX, skewY, scaleY, transY): x' = scaleX*x + skewX*y + transX
        var matrix = origin switch
        {
            SKEncodedOrigin.TopRight => new SKMatrix(-1, 0, w, 0, 1, 0, 0, 0, 1),
            SKEncodedOrigin.BottomRight => new SKMatrix(-1, 0, w, 0, -1, h, 0, 0, 1),
            SKEncodedOrigin.BottomLeft => new SKMatrix(1, 0, 0, 0, -1, h, 0, 0, 1),
            SKEncodedOrigin.LeftTop => new SKMatrix(0, 1, 0, 1, 0, 0, 0, 0, 1),
            SKEncodedOrigin.RightTop => new SKMatrix(0, -1, h, 1, 0, 0, 0, 0, 1),
            SKEncodedOrigin.RightBottom => new SKMatrix(0, -1, h, -1, 0, w, 0, 0, 1),
            SKEncodedOrigin.LeftBottom => new SKMatrix(0, 1, 0, -1, 0, w, 0, 0, 1),
            _ => SKMatrix.Identity
        };

        var swap = SwapsAxes(origin);
        var result = new SKBitmap(swap ? source.Height : source.Width, swap ? source.Width : source.Height,
            SKImageInfo.PlatformColorType, SKAlphaType.Premul);
        using var canvas = new SKCanvas(result);
        canvas.Clear(SKColors.Transparent);
        canvas.SetMatrix(matrix);
        canvas.DrawBitmap(source, 0, 0);
        return result;
    }

    private static bool IsValidImageHeader(ReadOnlySpan<byte> header)
    {
        if (header.Length < 12)
            return false;

        // JPEG: FF D8 FF
        if (header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF)
            return true;

        // PNG: 89 50 4E 47 0D 0A 1A 0A
        if (header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47 &&
            header[4] == 0x0D && header[5] == 0x0A && header[6] == 0x1A && header[7] == 0x0A)
            return true;

        // WebP: RIFF....WEBP (0..3: RIFF, 8..11: WEBP)
        if (header[0] == 0x52 && header[1] == 0x49 && header[2] == 0x46 && header[3] == 0x46 &&
            header[8] == 0x57 && header[9] == 0x45 && header[10] == 0x42 && header[11] == 0x50)
            return true;

        return false;
    }
}
