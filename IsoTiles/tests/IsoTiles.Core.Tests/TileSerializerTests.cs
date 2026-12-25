using IsoTiles.Core.Models;
using IsoTiles.Core.Persistence;
using IsoTiles.Core.Samples;
using Xunit;

namespace IsoTiles.Core.Tests;

/// <summary>Тесты сохранения/загрузки тайла в JSON.</summary>
public class TileSerializerTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(
        Path.GetTempPath(), "isotiles-tests", Guid.NewGuid().ToString("N"));

    public TileSerializerTests() => Directory.CreateDirectory(_tempDir);
    public void Dispose()
    {
        try { Directory.Delete(_tempDir, true); } catch { /* ignore */ }
    }

    private string TempPath(string name) => Path.Combine(_tempDir, name);

    [Fact]
    public void SaveLoad_RoundTrip_PreservesDocument()
    {
        var doc = SampleTiles.CreateHouse();
        var path = TempPath("house.isotile.json");

        TileSerializer.Save(doc, path);
        var loaded = TileSerializer.Load(path);

        Assert.Equal(doc.Name, loaded.Name);
        Assert.Equal(doc.Background, loaded.Background);
        Assert.Equal(doc.Layers.Count, loaded.Layers.Count);
        Assert.Equal(doc.CountShapes(), loaded.CountShapes());

        // типы примитивов сохраняются
        Assert.IsType<PolygonShape>(loaded.Layers[0].Shapes[0]);
        Assert.IsType<BoxShape>(loaded.Layers[1].Shapes[0]);
        Assert.IsType<BoxShape>(loaded.Layers[3].Shapes[0]);
    }

    [Fact]
    public void SaveLoad_BoxShape_PreservesGeometry()
    {
        var doc = new TileDocument { Name = "boxes" };
        var layer = doc.AddLayer("l", 0.3);
        doc.AddShape(layer, new BoxShape
        {
            Name = "b1",
            Origin = new GridPoint(0.125, 0.25),
            Width = 0.4,
            Depth = 0.55,
            Height = 0.75,
            Fill = "#AB12CD",
            Stroke = "none",
            StrokeThickness = 2.5
        });

        var path = TempPath("box.isotile.json");
        TileSerializer.Save(doc, path);
        var loaded = TileSerializer.Load(path);

        var box = Assert.IsType<BoxShape>(loaded.Layers[0].Shapes[0]);
        Assert.Equal(0.125, box.Origin.X);
        Assert.Equal(0.25, box.Origin.Y);
        Assert.Equal(0.4, box.Width);
        Assert.Equal(0.55, box.Depth);
        Assert.Equal(0.75, box.Height);
        Assert.Equal("#AB12CD", box.Fill);
        Assert.Equal("none", box.Stroke);
        Assert.Equal(2.5, box.StrokeThickness);
        Assert.Equal(0.3, loaded.Layers[0].Elevation);
    }

    [Fact]
    public void FileContains_KindDiscriminators()
    {
        var path = TempPath("kinds.isotile.json");
        TileSerializer.Save(SampleTiles.CreateHouse(), path);

        var json = File.ReadAllText(path);
        Assert.Contains("\"kind\": \"polygon\"", json);
        Assert.Contains("\"kind\": \"box\"", json);
    }

    [Fact]
    public void Load_MissingFile_Throws()
    {
        Assert.Throws<FileNotFoundException>(() => TileSerializer.Load(TempPath("nope.json")));
    }

    [Fact]
    public void Load_UnknownKind_ThrowsWithClearMessage()
    {
        var path = TempPath("bad.isotile.json");
        File.WriteAllText(path,
            """
            {"Name":"bad","Background":"transparent","Layers":[{"Name":"l","Elevation":0,"IsVisible":true,"Shapes":[{"kind":"alien","Name":"x"}]}]}
            """);

        var ex = Assert.Throws<InvalidDataException>(() => TileSerializer.Load(path));
        Assert.Contains("alien", ex.Message);
    }

    [Fact]
    public void Save_CreatesMissingDirectories()
    {
        var path = TempPath("deep/nested/dir/tile.isotile.json");
        TileSerializer.Save(SampleTiles.CreateRoad(), path);
        Assert.True(File.Exists(path));
    }
}
