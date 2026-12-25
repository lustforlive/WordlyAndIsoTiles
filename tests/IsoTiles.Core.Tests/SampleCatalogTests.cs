using IsoTiles.Core.Models;
using IsoTiles.Core.Persistence;
using IsoTiles.Core.Rendering;
using IsoTiles.Core.Samples;
using Xunit;

namespace IsoTiles.Core.Tests;

/// <summary>
/// Каталог встроенных примеров: все тайлы создаются, сериализуются
/// и рендерятся без ошибок — значит, меню GUI и CLI показывают рабочие тайлы.
/// </summary>
public class SampleCatalogTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(
        Path.GetTempPath(), "isotiles-tests", Guid.NewGuid().ToString("N"));

    public SampleCatalogTests() => Directory.CreateDirectory(_tempDir);

    public void Dispose()
    {
        try { Directory.Delete(_tempDir, true); } catch { /* ignore */ }
    }

    [Fact]
    public void Catalog_HasUniqueKeysAndNonEmptyTiles()
    {
        Assert.NotEmpty(SampleCatalog.All);
        Assert.Equal(
            SampleCatalog.All.Count,
            SampleCatalog.All.Select(x => x.Key).Distinct(StringComparer.OrdinalIgnoreCase).Count());

        foreach (var info in SampleCatalog.All)
        {
            Assert.False(string.IsNullOrWhiteSpace(info.Key));
            Assert.False(string.IsNullOrWhiteSpace(info.Title));
            Assert.False(string.IsNullOrWhiteSpace(info.Category));

            var doc = info.Create();
            Assert.False(string.IsNullOrWhiteSpace(doc.Name));
            Assert.NotEmpty(doc.Layers);
            Assert.True(doc.CountShapes() > 0, $"В примере «{info.Key}» нет примитивов.");
        }
    }

    [Fact]
    public void Catalog_AllSamples_RoundTripThroughSerializer()
    {
        foreach (var info in SampleCatalog.All)
        {
            var original = info.Create();
            var path = Path.Combine(_tempDir, $"{info.Key}.isotile.json");

            TileSerializer.Save(original, path);
            var loaded = TileSerializer.Load(path);

            Assert.Equal(original.Name, loaded.Name);
            Assert.Equal(original.Layers.Count, loaded.Layers.Count);
            Assert.Equal(original.CountShapes(), loaded.CountShapes());

            for (var i = 0; i < original.Layers.Count; i++)
            {
                Assert.Equal(original.Layers[i].Name, loaded.Layers[i].Name);
                Assert.Equal(
                    original.Layers[i].Shapes.Select(s => s.GetType()),
                    loaded.Layers[i].Shapes.Select(s => s.GetType()));
            }
        }
    }

    [Fact]
    public void Catalog_AllSamples_RenderToPng()
    {
        foreach (var info in SampleCatalog.All)
        {
            var png = TileRenderer.RenderToPng(info.Create(), new RenderOptions
            {
                PixelWidth = 160,
                PixelHeight = 160,
                ShowGrid = true
            });

            Assert.NotEmpty(png);
            Assert.True(png.Length > 500, $"Пример «{info.Key}» отрендерился подозрительно малым.");
        }
    }

    [Fact]
    public void RoadTurn_HasDashedCenterMarkingAlongTheArc()
    {
        var document = SampleTiles.CreateRoadTurn();
        var markings = document.Layers
            .SelectMany(layer => layer.Shapes)
            .OfType<LineShape>()
            .Where(line => line.Name.Contains("Разметка", StringComparison.OrdinalIgnoreCase))
            .ToList();

        Assert.True(markings.Count >= 4, "На дуговой дороге должен быть пунктир.");
        Assert.All(markings, line =>
        {
            Assert.Equal("#FFFFFF", line.Stroke);
            Assert.Equal(2, line.Points.Count);
        });

        // все штрихи лежат на средней линии дуги (радиус 0.5 от центра тайла)
        Assert.All(markings, line =>
            Assert.All(line.Points, point =>
                Assert.Equal(0.5, Math.Sqrt(point.X * point.X + point.Y * point.Y), 6)));
    }

    [Fact]
    public void RoadTurn_ArcWidthMatchesStraightRoad_SoTilesConnect()
    {
        var straight = SampleTiles.CreateRoadStraight();
        var straightAsphalt = straight.Layers
            .SelectMany(layer => layer.Shapes)
            .OfType<PolygonShape>()
            .Single(shape => shape.Name == "Асфальт");
        var laneNear = straightAsphalt.Points.Min(p => p.Y);
        var laneFar = straightAsphalt.Points.Max(p => p.Y);

        var turn = SampleTiles.CreateRoadTurn();
        var arc = turn.Layers
            .SelectMany(layer => layer.Shapes)
            .OfType<ArcShape>()
            .Single();
        Assert.Equal(laneNear, arc.InnerRadius, 6);
        Assert.Equal(laneFar, arc.OuterRadius, 6);

        // На кромке x=0 (угол 90°) и y=0 (угол 0°) дуга занимает те же 0.3…0.7,
        // что и прямая полоса, поэтому стыкуется с прямой, Т-образной и крестом.
        var innerAtStart = arc.Center.X + arc.InnerRadius * Math.Cos(arc.StartAngleDeg * Math.PI / 180);
        var outerAtStart = arc.Center.X + arc.OuterRadius * Math.Cos(arc.StartAngleDeg * Math.PI / 180);
        Assert.Equal(laneNear, innerAtStart, 6);
        Assert.Equal(laneFar, outerAtStart, 6);

        var endRad = (arc.StartAngleDeg + arc.SweepAngleDeg) * Math.PI / 180;
        var innerAtEnd = arc.Center.Y + arc.InnerRadius * Math.Sin(endRad);
        var outerAtEnd = arc.Center.Y + arc.OuterRadius * Math.Sin(endRad);
        Assert.Equal(laneNear, innerAtEnd, 6);
        Assert.Equal(laneFar, outerAtEnd, 6);

        // Заливка и обводка дуги одного цвета: на стыке с соседним тайлом нет
        // тёмного радиального шва (он рисовался контуром замкнутой дуги).
        Assert.Equal(arc.Fill, arc.Stroke);

        // Светлые бордюры дуги используют тот же цвет, что и бордюры прямой.
        var straightCurbColor = straight.Layers
            .SelectMany(layer => layer.Shapes)
            .OfType<LineShape>()
            .First(line => line.Name.StartsWith("Бордюр", StringComparison.Ordinal))
            .Stroke;
        var turnCurbs = turn.Layers
            .SelectMany(layer => layer.Shapes)
            .OfType<LineShape>()
            .Where(line => line.Name.StartsWith("Бордюр", StringComparison.Ordinal))
            .ToList();

        Assert.Equal(2, turnCurbs.Count);
        Assert.All(turnCurbs, curb =>
        {
            Assert.Equal(straightCurbColor, curb.Stroke);
            Assert.Equal(2, curb.StrokeThickness);
        });
    }

    [Fact]
    public void Find_IsCaseInsensitive_AndUnknownReturnsNull()
    {
        Assert.Equal("house", SampleCatalog.Find("HOUSE")?.Key);
        Assert.Null(SampleCatalog.Find("no-such-tile"));

        foreach (var info in SampleCatalog.All)
            Assert.Contains(info.Key, SampleCatalog.KeyList);
    }
}
