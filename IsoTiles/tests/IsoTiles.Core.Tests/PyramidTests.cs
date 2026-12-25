using IsoTiles.Core.Models;
using IsoTiles.Core.Persistence;
using IsoTiles.Core.Projection;
using IsoTiles.Core.Rendering;
using SkiaSharp;
using Xunit;

namespace IsoTiles.Core.Tests;

/// <summary>Тесты пирамиды: сериализация, рендер, выделение мышью.</summary>
public class PyramidTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(
        Path.GetTempPath(), "isotiles-tests", Guid.NewGuid().ToString("N"));

    public PyramidTests() => Directory.CreateDirectory(_tempDir);
    public void Dispose()
    {
        try { Directory.Delete(_tempDir, true); } catch { /* ignore */ }
    }

    [Fact]
    public void Serializer_RoundTrip_PreservesPyramid()
    {
        var doc = new TileDocument { Name = "pyramid" };
        var layer = doc.AddLayer("l", 0.2);
        doc.AddShape(layer, new PyramidShape
        {
            Name = "шпиль",
            Origin = new GridPoint(0.3, 0.35),
            Width = 0.4,
            Depth = 0.45,
            Height = 0.8,
            Fill = "#B0BEC5",
            Stroke = "#546E7A",
            StrokeThickness = 2
        });

        var path = Path.Combine(_tempDir, "pyramid.isotile.json");
        TileSerializer.Save(doc, path);
        var loaded = TileSerializer.Load(path);

        var pyramid = Assert.IsType<PyramidShape>(loaded.Layers[0].Shapes[0]);
        Assert.Equal(0.3, pyramid.Origin.X, 12);
        Assert.Equal(0.35, pyramid.Origin.Y, 12);
        Assert.Equal(0.4, pyramid.Width, 12);
        Assert.Equal(0.45, pyramid.Depth, 12);
        Assert.Equal(0.8, pyramid.Height, 12);
        Assert.Equal("#B0BEC5", pyramid.Fill);
        Assert.Equal(2, pyramid.StrokeThickness);
    }

    [Fact]
    public void Renderer_DrawsPyramid()
    {
        var doc = new TileDocument { Name = "pyramid" };
        var layer = doc.AddLayer("l", 0);
        doc.AddShape(layer, new PyramidShape { Origin = new(0.3, 0.3), Width = 0.4, Depth = 0.4, Height = 0.6 });

        var png = TileRenderer.RenderToPng(doc, new RenderOptions { PixelWidth = 256, PixelHeight = 256 });
        Assert.NotEmpty(png);
    }

    [Fact]
    public void HitTester_FindsPointOnFrontFace()
    {
        var doc = new TileDocument { Name = "t" };
        var layer = doc.AddLayer("l", 0);
        var pyramid = new PyramidShape { Origin = new(0.2, 0.2), Width = 0.6, Depth = 0.6, Height = 0.5 };
        doc.AddShape(layer, pyramid);

        var pr = new IsoProjection(64);

        // точка на передней грани: середина между базой (y=y1) и вершиной
        var frontMid = pr.ToScreen(0.5, 0.8, 0.25);
        var hit = HitTester.FindShape(doc, pr, frontMid);

        Assert.NotNull(hit);
        Assert.Same(pyramid, hit!.Value.Shape);
    }

    [Fact]
    public void HitTester_PointFarAway_Misses()
    {
        var doc = new TileDocument { Name = "t" };
        var layer = doc.AddLayer("l", 0);
        doc.AddShape(layer, new PyramidShape { Origin = new(0.3, 0.3), Width = 0.4, Depth = 0.4, Height = 0.5 });

        var pr = new IsoProjection(64);
        // далеко слева-сверху от тайла
        var miss = pr.ToScreen(-2, -2, 0);

        Assert.Null(HitTester.FindShape(doc, pr, miss));
    }
}
