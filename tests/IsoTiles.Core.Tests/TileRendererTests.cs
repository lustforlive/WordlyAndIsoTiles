using IsoTiles.Core.Models;
using IsoTiles.Core.Rendering;
using IsoTiles.Core.Samples;
using SkiaSharp;
using Xunit;

namespace IsoTiles.Core.Tests;

/// <summary>
/// Тесты рендера: PNG правильного размера, не пустой, фон и прозрачность
/// работают. Рендер без графики не нужен — Skia работает и в тестах.
/// </summary>
public class TileRendererTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(
        Path.GetTempPath(), "isotiles-tests", Guid.NewGuid().ToString("N"));

    public TileRendererTests() => Directory.CreateDirectory(_tempDir);
    public void Dispose()
    {
        try { Directory.Delete(_tempDir, true); } catch { /* ignore */ }
    }

    [Fact]
    public void Render_ProducesImageOfRequestedSize()
    {
        var png = TileRenderer.RenderToPng(SampleTiles.CreateHouse(), new RenderOptions
        {
            PixelWidth = 320,
            PixelHeight = 240
        });

        Assert.NotEmpty(png);
        Assert.True(png.Length > 500, "PNG подозрительно мал");

        // PNG-подпись
        Assert.Equal(0x89, png[0]);
        Assert.Equal((byte)'P', png[1]);
        Assert.Equal((byte)'N', png[2]);
        Assert.Equal((byte)'G', png[3]);

        // размеры из IHDR (байты 16..23, big-endian)
        var w = (png[16] << 24) | (png[17] << 16) | (png[18] << 8) | png[19];
        var h = (png[20] << 24) | (png[21] << 16) | (png[22] << 8) | png[23];
        Assert.Equal(320, w);
        Assert.Equal(240, h);
    }

    [Fact]
    public void Render_TransparentBackground_HasAlpha()
    {
        var png = TileRenderer.RenderToPng(SampleTiles.CreateHouse(), new RenderOptions
        {
            PixelWidth = 128,
            PixelHeight = 128,
            Background = "transparent"
        });

        using var image = Decode(png);
        var bitmap = SKBitmap.Decode(image.Encode().ToArray());
        Assert.NotNull(bitmap);

        // левый верхний угол вне ромба тайла должен быть прозрачным
        var corner = bitmap.GetPixel(2, 2);
        Assert.Equal(0, corner.Alpha);
    }

    [Fact]
    public void Render_SolidBackground_FillsCorner()
    {
        var png = TileRenderer.RenderToPng(SampleTiles.CreateHouse(), new RenderOptions
        {
            PixelWidth = 128,
            PixelHeight = 128,
            Background = "#FF00FF"
        });

        var bitmap = SKBitmap.Decode(png);
        Assert.NotNull(bitmap);
        var corner = bitmap.GetPixel(2, 2);
        Assert.Equal(255, corner.Alpha);
        Assert.Equal(255, corner.Red);
        Assert.Equal(0, corner.Green);
        Assert.Equal(255, corner.Blue);
    }

    [Fact]
    public void Render_AllRenderModes_Work()
    {
        var doc = SampleTiles.CreateHouse();
        foreach (var (grid, wireframe) in new[] { (true, false), (false, true), (true, true), (false, false) })
        {
            var png = TileRenderer.RenderToPng(doc, new RenderOptions
            {
                PixelWidth = 256,
                PixelHeight = 256,
                ShowGrid = grid,
                Wireframe = wireframe,
                Explode = 0.5
            });
            Assert.NotEmpty(png);
        }
    }

    private static SKImage Decode(byte[] png)
    {
        using var data = SKData.CreateCopy(png);
        return SKImage.FromEncodedData(data)!;
    }
}
