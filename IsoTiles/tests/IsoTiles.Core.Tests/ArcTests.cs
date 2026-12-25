using IsoTiles.Core.Models;
using IsoTiles.Core.Persistence;
using IsoTiles.Core.Rendering;
using IsoTiles.Core.Spatial;
using SkiaSharp;
using Xunit;

namespace IsoTiles.Core.Tests;

/// <summary>Тесты дуги (криволинейные дороги-повороты).</summary>
public class ArcTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(
        Path.GetTempPath(), "isotiles-tests", Guid.NewGuid().ToString("N"));

    public ArcTests() => Directory.CreateDirectory(_tempDir);
    public void Dispose()
    {
        try { Directory.Delete(_tempDir, true); } catch { /* ignore */ }
    }

    [Fact]
    public void BuildPoints_CreatesClosedBand()
    {
        var arc = new ArcShape
        {
            Center = new GridPoint(0, 0),
            OuterRadius = 0.8,
            InnerRadius = 0.3,
            StartAngleDeg = 0,
            SweepAngleDeg = 90
        };

        var points = arc.BuildPoints();

        // внешняя (33 точки) + внутренняя (33) = 66; контур замкнут отрисовкой
        Assert.Equal(66, points.Count);
        // первая точка — начало внешней дуги (0 + 0.8*cos(0), 0.8*sin(0))
        Assert.Equal(0.8, points[0].X, 12);
        Assert.Equal(0.0, points[0].Y, 12);
    }

    [Fact]
    public void Serializer_RoundTrip_PreservesArc()
    {
        var doc = new TileDocument { Name = "turn" };
        var layer = doc.AddLayer("l", 0.12);
        doc.AddShape(layer, new ArcShape
        {
            Name = "Поворот",
            Center = new GridPoint(0, 0),
            OuterRadius = 0.85,
            InnerRadius = 0.3,
            StartAngleDeg = 90,
            SweepAngleDeg = 90,
            Fill = "#4D4D4D",
            Stroke = "#333333"
        });

        var path = Path.Combine(_tempDir, "turn.isotile.json");
        TileSerializer.Save(doc, path);
        var loaded = TileSerializer.Load(path);

        var arc = Assert.IsType<ArcShape>(loaded.Layers[0].Shapes[0]);
        Assert.Equal(0.85, arc.OuterRadius, 12);
        Assert.Equal(0.3, arc.InnerRadius, 12);
        Assert.Equal(90, arc.StartAngleDeg, 12);
        Assert.Equal(90, arc.SweepAngleDeg, 12);
    }

    [Fact]
    public void Renderer_DrawsArc()
    {
        var doc = SampleTilesHelper();
        var png = TileRenderer.RenderToPng(doc, new RenderOptions { PixelWidth = 256, PixelHeight = 256, ShowGrid = true });
        Assert.NotEmpty(png);
    }

    [Fact]
    public void Rotate90_ShiftsStartAngle()
    {
        var arc = new ArcShape { StartAngleDeg = 0, SweepAngleDeg = 90 };
        IsoTiles.Core.Spatial.ShapeOps.Rotate90(arc);
        Assert.Equal(-90, arc.StartAngleDeg, 12);
        Assert.Equal(90, arc.SweepAngleDeg, 12);
    }

    private static TileDocument SampleTilesHelper()
    {
        var doc = new TileDocument { Name = "arc" };
        var layer = doc.AddLayer("l", 0);
        doc.AddShape(layer, new ArcShape { Center = new GridPoint(0, 0), OuterRadius = 0.8, InnerRadius = 0.3 });
        return doc;
    }
}
