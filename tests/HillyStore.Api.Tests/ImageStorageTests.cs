using HillyStore.Application.Common.Exceptions;
using HillyStore.Infrastructure.Storage;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using SkiaSharp;

namespace HillyStore.Api.Tests;

public sealed class ImageStorageTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("hillystore-tests-").FullName;

    private sealed class TestEnvironment(string root) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Test";
        public string ApplicationName { get; set; } = "Test";
        public string ContentRootPath { get; set; } = root;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private async Task<SKBitmap> SaveAsync(byte[] content)
    {
        var service = new LocalImageStorageService(new TestEnvironment(_root), NullLogger<LocalImageStorageService>.Instance);
        var url = await service.SaveProductImageAsync(new MemoryStream(content), "photo.jpg");
        return SKBitmap.Decode(Path.Combine(_root, "wwwroot", url.TrimStart('/')));
    }

    // Cuadrantes: rojo | verde / azul | blanco, con la etiqueta EXIF de orientación indicada
    private static byte[] Jpeg(int width, int height, byte orientation)
    {
        using var bitmap = new SKBitmap(width, height);
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(SKColors.White);
            using var paint = new SKPaint { Color = SKColors.Red };
            canvas.DrawRect(0, 0, width / 2f, height / 2f, paint);
            paint.Color = SKColors.Lime;
            canvas.DrawRect(width / 2f, 0, width / 2f, height / 2f, paint);
            paint.Color = SKColors.Blue;
            canvas.DrawRect(0, height / 2f, width / 2f, height / 2f, paint);
        }

        using var data = bitmap.Encode(SKEncodedImageFormat.Jpeg, 95);
        var jpeg = data.ToArray();
        byte[] exif =
        [
            0xFF, 0xE1, 0x00, 0x22, (byte)'E', (byte)'x', (byte)'i', (byte)'f', 0, 0,
            (byte)'M', (byte)'M', 0, 0x2A, 0, 0, 0, 8, 0, 1,
            0x01, 0x12, 0, 3, 0, 0, 0, 1, 0, orientation, 0, 0, 0, 0, 0, 0
        ];
        return [.. jpeg[..2], .. exif, .. jpeg[2..]];
    }

    private static char ColorAt(SKBitmap bitmap, double x, double y)
    {
        var c = bitmap.GetPixel((int)(bitmap.Width * x), (int)(bitmap.Height * y));
        return (c.Red > 128, c.Green > 128, c.Blue > 128) switch
        {
            (true, false, false) => 'R',
            (false, true, false) => 'G',
            (false, false, true) => 'B',
            (true, true, true) => 'W',
            _ => '?'
        };
    }

    // Resultado esperado según la especificación EXIF: arriba-izq, arriba-der, abajo-izq, abajo-der
    [Theory]
    [InlineData(1, "RGBW", false)]
    [InlineData(2, "GRWB", false)]
    [InlineData(3, "WBGR", false)]
    [InlineData(4, "BWRG", false)]
    [InlineData(5, "RBGW", true)]
    [InlineData(6, "BRWG", true)]
    [InlineData(7, "WGBR", true)]
    [InlineData(8, "GWRB", true)]
    public async Task Save_AppliesExifOrientation(byte orientation, string expected, bool swapped)
    {
        using var saved = await SaveAsync(Jpeg(400, 200, orientation));

        Assert.Equal(swapped ? (200, 400) : (400, 200), (saved.Width, saved.Height));
        var actual = string.Concat(ColorAt(saved, .25, .25), ColorAt(saved, .75, .25), ColorAt(saved, .25, .75), ColorAt(saved, .75, .75));
        Assert.Equal(expected, actual);
    }

    [Fact]
    public async Task Save_LimitsVisibleWidth_ForRotatedPhotos()
    {
        using var saved = await SaveAsync(Jpeg(4000, 3000, 6));
        Assert.Equal((1200, 1600), (saved.Width, saved.Height));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(64)]
    public async Task Save_RejectsFilesThatAreNotImages(int length)
    {
        await Assert.ThrowsAsync<ValidationException>(() => SaveAsync(new byte[length]));
    }
}
