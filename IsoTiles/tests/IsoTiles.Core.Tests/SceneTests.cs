using IsoTiles.Core.Models;
using IsoTiles.Core.Persistence;
using IsoTiles.Core.Projection;
using IsoTiles.Core.Rendering;
using IsoTiles.Core.Samples;
using SkiaSharp;
using Xunit;

namespace IsoTiles.Core.Tests;

/// <summary>
/// Сцены из нескольких тайлов: сериялизация *.isoscene.json,
/// рендер, hit-test и подбор масштаба.
/// </summary>
public class SceneTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(
        Path.GetTempPath(), "isotiles-tests", Guid.NewGuid().ToString("N"));

    public SceneTests() => Directory.CreateDirectory(_tempDir);
    public void Dispose()
    {
        try { Directory.Delete(_tempDir, true); } catch { /* ignore */ }
    }

    private string TempPath(string name) => Path.Combine(_tempDir, name);

    private static TileDocument CreateSingleBoxTile(string name)
    {
        var doc = new TileDocument { Name = name, Background = "transparent" };
        var layer = new Layer("Куб", 0);
        layer.Shapes.Add(new BoxShape
        {
            Name = "Куб",
            Origin = new GridPoint(0.25, 0.25),
            Width = 0.5,
            Depth = 0.5,
            Height = 0.3,
            Fill = "#CC8844",
            Stroke = "#333333"
        });
        doc.Layers.Add(layer);
        return doc;
    }

    [Fact]
    public void SceneSerializer_RoundTrip_PreservesPlacementsAndRotation()
    {
        var scene = SampleScenes.CreateRoadScene();
        var path = TempPath("road.isoscene.json");

        SceneSerializer.Save(scene, path);
        var json = File.ReadAllText(path);
        var loaded = SceneSerializer.Load(path);

        Assert.Contains(SceneDocument.FormatMarker, json);
        Assert.DoesNotContain("\"IsPlainSingleTile\"", json);
        Assert.DoesNotContain("\"RotationCenter\"", json);

        Assert.Equal(scene.Name, loaded.Name);
        Assert.Equal(scene.Background, loaded.Background);
        Assert.Equal(scene.Placements.Count, loaded.Placements.Count);
        Assert.Equal(scene.CountShapes(), loaded.CountShapes());

        for (var i = 0; i < scene.Placements.Count; i++)
        {
            var expected = scene.Placements[i];
            var actual = loaded.Placements[i];
            Assert.Equal(expected.GridX, actual.GridX);
            Assert.Equal(expected.GridY, actual.GridY);
            Assert.Equal(expected.Rotation, actual.Rotation);
            Assert.Equal(expected.Tile.Name, actual.Tile.Name);
            Assert.Equal(expected.Tile.Layers.Count, actual.Tile.Layers.Count);
        }
    }

    [Fact]
    public void LoadAny_LoadsPlainTileAsSinglePlacementScene()
    {
        var tilePath = TempPath("house.isotile.json");
        TileSerializer.Save(SampleTiles.CreateHouse(), tilePath);

        Assert.False(SceneSerializer.LooksLikeScene(tilePath));

        var scene = SceneSerializer.LoadAny(tilePath);
        Assert.True(scene.IsPlainSingleTile);
        Assert.Single(scene.Placements);
        Assert.Equal(0, scene.Placements[0].GridX);
        Assert.Equal(0, scene.Placements[0].GridY);
        Assert.Equal(0, scene.Placements[0].Rotation);
        Assert.Equal(scene.CountShapes(), SampleTiles.CreateHouse().CountShapes());
    }

    [Fact]
    public void LooksLikeScene_DetectsByContent_EvenWithoutSceneExtension()
    {
        var path = TempPath("road.json");
        SceneSerializer.Save(SampleScenes.CreateRoadScene(), path);
        Assert.True(SceneSerializer.LooksLikeScene(path));
    }

    [Fact]
    public void FromTile_IsPlainSingle_UntilSecondPlacementAdded()
    {
        var scene = SceneDocument.FromTile(TileDocument.CreateNew("Тайл"));
        Assert.True(scene.IsPlainSingleTile);

        scene.AddPlacement(TileDocument.CreateNew("Второй"), gridX: 1, gridY: 0);
        Assert.False(scene.IsPlainSingleTile);
        Assert.Equal(2, scene.Placements.Count);
        Assert.True(scene.IsCellFree(2, 0));
        Assert.False(scene.IsCellFree(1, 0));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(90, 90)]
    [InlineData(180, 180)]
    [InlineData(270, 270)]
    [InlineData(360, 0)]
    [InlineData(-90, 270)]
    [InlineData(450, 90)]
    public void TilePlacement_NormalizesRotationToQuarterTurns(int input, int expected)
    {
        var placement = new TilePlacement { Rotation = input };
        Assert.Equal(expected, placement.Rotation);
        Assert.Equal(expected / 90, placement.QuarterTurns);
    }

    [Fact]
    public void Scene_BoundsAndGridSize_UseOccupiedCells()
    {
        var scene = SampleScenes.CreateRoadScene();
        Assert.Equal((0, -2, 3, 0), scene.Bounds());
        Assert.Equal((4, 3), scene.GridSize);
        Assert.Equal((2.0, -0.5), scene.RotationCenter);
    }

    [Fact]
    public void CityScene_IsFullCityWithConnectedRoads_AndRenders()
    {
        Assert.Contains("city-scene", SampleScenes.KeyList);
        Assert.Equal("city-scene", SampleScenes.Find("CITY-SCENE")?.Key);

        var scene = SampleScenes.CreateCityScene();
        Assert.Equal(SampleScenes.CitySceneTitle, scene.Name);
        Assert.Equal((0, 0, 6, 4), scene.Bounds());
        Assert.Equal(35, scene.Placements.Count);
        Assert.Equal(scene.Placements.Count, scene.Placements.Select(p => (p.GridX, p.GridY)).Distinct().Count());

        var tileNames = scene.Placements.Select(p => p.Tile.Name).ToList();
        Assert.Contains("Перекрёсток на плите", tileNames);
        Assert.Contains("Т-образный перекрёсток", tileNames);
        Assert.Contains("Поворот дороги", tileNames);
        Assert.Contains("Прямая дорога", tileNames);
        Assert.Contains("Городской дом", tileNames);
        Assert.Contains("Фонтан", tileNames);
        Assert.Contains("Дерево", tileNames);

        var png = TileRenderer.RenderToPng(scene, new RenderOptions
        {
            PixelWidth = 320,
            PixelHeight = 240,
            Zoom = 0.8,
            Background = scene.Background
        });
        using var bitmap = SKBitmap.Decode(png);
        Assert.NotNull(bitmap);
        Assert.True(CountOpaque(bitmap) > 1000);
    }

    [Fact]
    public void AllSampleScenes_HaveUniqueKeysAndNonEmptySerializablePlacements()
    {
        Assert.NotEmpty(SampleScenes.All);
        Assert.Equal(
            SampleScenes.All.Count,
            SampleScenes.All.Select(x => x.Key).Distinct(StringComparer.OrdinalIgnoreCase).Count());

        foreach (var info in SampleScenes.All)
        {
            var scene = info.Create();
            Assert.False(string.IsNullOrWhiteSpace(scene.Name));
            Assert.NotEmpty(scene.Placements);
            Assert.Equal(
                scene.Placements.Count,
                scene.Placements.Select(p => (p.GridX, p.GridY)).Distinct().Count());

            var path = TempPath($"{info.Key}.isoscene.json");
            SceneSerializer.Save(scene, path);
            var loaded = SceneSerializer.Load(path);
            Assert.Equal(scene.Placements.Count, loaded.Placements.Count);
            Assert.Equal(scene.CountShapes(), loaded.CountShapes());
        }
    }

    [Fact]
    public void TryMovePlacement_MovesToFreeCell_RejectsOccupiedAndForeign()
    {
        var scene = new SceneDocument();
        var a = scene.AddPlacement(CreateSingleBoxTile("A"), 0, 0);
        var b = scene.AddPlacement(CreateSingleBoxTile("B"), 1, 0);

        Assert.True(scene.TryMovePlacement(a, 0, 1));
        Assert.Equal((0, 1), (a.GridX, a.GridY));
        Assert.Null(scene.FindAt(0, 0));
        Assert.Same(a, scene.FindAt(0, 1));

        Assert.False(scene.TryMovePlacement(a, 1, 0));
        Assert.Equal((0, 1), (a.GridX, a.GridY));
        Assert.Same(b, scene.FindAt(1, 0));

        Assert.True(scene.TryMovePlacement(a, 0, 1)); // та же клетка — допустимо
        var foreign = new TilePlacement { GridX = 5, GridY = 5, Tile = CreateSingleBoxTile("Чужой") };
        Assert.False(scene.TryMovePlacement(foreign, 2, 2));
        Assert.Equal((5, 5), (foreign.GridX, foreign.GridY));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void ForPlacement_MatchesSingleTileProjection_ForDefaultPlacement(int viewTurns)
    {
        var scene = SceneDocument.FromTile(SampleTiles.CreateHouse());
        var placement = scene.Placements[0];
        var single = new IsoProjection(64, viewTurns);
        var sceneProjection = IsoProjection.ForPlacement(
            64, viewTurns, scene.RotationCenter.X, scene.RotationCenter.Y, placement);

        var original = new GridPoint(0.25, 0.75);
        var expected = single.ToScreen(original, 0.4);
        var actual = sceneProjection.ToScreen(original, 0.4);

        Assert.Equal(expected.X, actual.X, 12);
        Assert.Equal(expected.Y, actual.Y, 12);
        // FromScreen — обратная к проекции плоскости z = 0
        var inverse = sceneProjection.FromScreen(sceneProjection.ToScreen(original));
        Assert.Equal(original.X, inverse.X, 12);
        Assert.Equal(original.Y, inverse.Y, 12);
    }

    [Fact]
    public void Render_Scene_TransparentBackground_HasAlphaAndMoreOpaquePixels()
    {
        var doc = CreateSingleBoxTile("Квадрат");
        var single = SceneDocument.FromTile(doc);
        var multi = new SceneDocument { Name = "Два тайла" };
        multi.Placements.Add(new TilePlacement { GridX = 0, GridY = 0, Tile = CreateSingleBoxTile("A") });
        multi.Placements.Add(new TilePlacement { GridX = 1, GridY = 0, Tile = CreateSingleBoxTile("B") });

        var options = new RenderOptions
        {
            PixelWidth = 320,
            PixelHeight = 240,
            Zoom = 1.0,
            Background = "transparent"
        };

        var singlePng = TileRenderer.RenderToPng(single, options);
        var multiPng = TileRenderer.RenderToPng(multi, options);

        using var singleBitmap = SKBitmap.Decode(singlePng);
        using var multiBitmap = SKBitmap.Decode(multiPng);
        Assert.NotNull(singleBitmap);
        Assert.NotNull(multiBitmap);

        Assert.Equal(0, multiBitmap.GetPixel(2, 2).Alpha);

        var singleOpaque = CountOpaque(singleBitmap);
        var multiOpaque = CountOpaque(multiBitmap);
        Assert.True(singleOpaque > 0, "Одиночный тайл не отрисовался.");
        Assert.True(multiOpaque > singleOpaque * 1.4,
            $"Сцена из двух тайлов должна занимать заметно больше пикселей ({multiOpaque} vs {singleOpaque}).");
    }

    [Fact]
    public void Render_Scene_WithSolidBackground_FillsCorner()
    {
        var scene = new SceneDocument { Background = "#112233" };
        scene.Placements.Add(new TilePlacement { Tile = CreateSingleBoxTile("A") });

        var png = TileRenderer.RenderToPng(scene, new RenderOptions
        {
            PixelWidth = 160,
            PixelHeight = 160,
            Background = scene.Background
        });

        using var bitmap = SKBitmap.Decode(png);
        Assert.NotNull(bitmap);
        var corner = bitmap.GetPixel(2, 2);
        Assert.Equal(255, corner.Alpha);
        Assert.Equal(0x11, corner.Red);
        Assert.Equal(0x22, corner.Green);
        Assert.Equal(0x33, corner.Blue);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(90)]
    [InlineData(180)]
    [InlineData(270)]
    public void Render_RoadScene_AtEveryViewRotation_ProducesImage(int degrees)
    {
        var scene = SampleScenes.CreateRoadScene();
        var png = TileRenderer.RenderToPng(scene, new RenderOptions
        {
            PixelWidth = 320,
            PixelHeight = 240,
            Zoom = 1.0,
            Background = "transparent",
            Rotation = degrees
        });

        using var bitmap = SKBitmap.Decode(png);
        Assert.NotNull(bitmap);
        Assert.True(CountOpaque(bitmap) > 0);
    }

    [Fact]
    public void CalculateFitZoom_LargerScene_GetsSmallerZoom()
    {
        var single = SceneDocument.FromTile(CreateSingleBoxTile("A"));
        var scene = SampleScenes.CreateRoadScene();

        var singleZoom = TileRenderer.CalculateFitZoom(single, 512, 512);
        var sceneZoom = TileRenderer.CalculateFitZoom(scene, 512, 512);

        Assert.True(singleZoom > 0);
        Assert.True(sceneZoom > 0);
        Assert.True(sceneZoom < singleZoom,
            $"Сцена из нескольких клеток должна вписываться меньшим масштабом ({sceneZoom} vs {singleZoom}).");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void HitTest_FindsShapeInSecondPlacement_WithLocalAndViewRotation(int viewQuarterTurns)
    {
        var scene = new SceneDocument();
        var tileA = CreateSingleBoxTile("A");
        var tileB = CreateSingleBoxTile("B");
        var placementA = new TilePlacement { GridX = 0, GridY = 0, Rotation = 0, Tile = tileA };
        var placementB = new TilePlacement { GridX = 2, GridY = 0, Rotation = 90, Tile = tileB };
        scene.Placements.Add(placementA);
        scene.Placements.Add(placementB);

        var projectionB = IsoProjection.ForPlacement(
            64, viewQuarterTurns, scene.RotationCenter.X, scene.RotationCenter.Y, placementB);
        var boxB = (BoxShape)tileB.Layers[0].Shapes[0];
        var topCenter = projectionB.ToScreen(0.5, 0.5, boxB.Height);

        var hit = HitTester.FindShape(scene, 64, viewQuarterTurns, topCenter);

        Assert.NotNull(hit);
        Assert.Same(placementB, hit.Value.Placement);
        Assert.Same(boxB, hit.Value.Shape);
    }

    private static int CountOpaque(SKBitmap bitmap)
    {
        var count = 0;
        for (var y = 0; y < bitmap.Height; y++)
            for (var x = 0; x < bitmap.Width; x++)
                if (bitmap.GetPixel(x, y).Alpha > 0) count++;
        return count;
    }
}
