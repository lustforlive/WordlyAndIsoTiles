using IsoTiles.Core.Models;
using IsoTiles.Core.Projection;
using IsoTiles.Core.Rendering;
using Xunit;

namespace IsoTiles.Core.Tests;

/// <summary>
/// Разворот ракурса: hit-test и рендер должны согласованно работать
/// при всех четырёх положениях (0/90/180/270°).
/// </summary>
public class RotationTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void HitTest_FindsBox_AtProjectedTopCenter(int quarterTurns)
    {
        var document = new TileDocument();
        var layer = new Layer("Слой", 0.1);
        var box = new BoxShape
        {
            Origin = new GridPoint(0.25, 0.25),
            Width = 0.5,
            Depth = 0.5,
            Height = 0.2,
            Fill = "#CCCCCC",
            Stroke = "#000000"
        };
        layer.Shapes.Add(box);
        document.Layers.Add(layer);

        var projection = new IsoProjection(64, quarterTurns);
        var topCenter = projection.ToScreen(0.5, 0.5, layer.Elevation + box.Height);

        var hit = HitTester.FindShape(document, projection, topCenter);

        Assert.NotNull(hit);
        Assert.Same(box, hit.Value.Shape);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void HitTest_FindsEllipse_AtProjectedCenter(int quarterTurns)
    {
        var document = new TileDocument();
        var layer = new Layer("Слой", 0.1);
        var ellipse = new EllipseShape
        {
            Center = new GridPoint(0.5, 0.5),
            RadiusX = 0.2,
            RadiusY = 0.1,
            Fill = "#88CCEE",
            Stroke = "#000000"
        };
        layer.Shapes.Add(ellipse);
        document.Layers.Add(layer);

        var projection = new IsoProjection(64, quarterTurns);
        var center = projection.ToScreen(ellipse.Center, layer.Elevation);

        var hit = HitTester.FindShape(document, projection, center);

        Assert.NotNull(hit);
        Assert.Same(ellipse, hit.Value.Shape);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void HitTest_FindsVisiblePyramidFace_AtEveryQuarterTurn(int quarterTurns)
    {
        var document = new TileDocument();
        var layer = new Layer("Слой", 0.1);
        var pyramid = new PyramidShape
        {
            Origin = new GridPoint(0.25, 0.25),
            Width = 0.5,
            Depth = 0.5,
            Height = 0.3,
            Fill = "#CCCCCC",
            Stroke = "#000000"
        };
        layer.Shapes.Add(pyramid);
        document.Layers.Add(layer);

        var projection = new IsoProjection(64, quarterTurns);

        // центроид видимой грани, обращённой к камере по оси Y
        var nearY = projection.NearYIsMax ? 0.75 : 0.25;
        var baseZ = layer.Elevation;
        var centroid = new GridPoint(0.5, (nearY * 2 + 0.5) / 3);
        var screen = projection.ToScreen(centroid.X, centroid.Y, baseZ + pyramid.Height / 3);

        var hit = HitTester.FindShape(document, projection, screen);

        Assert.NotNull(hit);
        Assert.Same(pyramid, hit.Value.Shape);
    }

    [Fact]
    public void OrderLayers_PutsFarLayerFirst_WhenElevationIsNearlyEqual()
    {
        var document = new TileDocument();

        var far = new Layer("Дальний", 0.120);
        far.Shapes.Add(new BoxShape { Origin = new GridPoint(0.05, 0.05), Width = 0.2, Depth = 0.2, Height = 0.1 });
        document.Layers.Add(far);

        var near = new Layer("Ближний", 0.121);
        near.Shapes.Add(new BoxShape { Origin = new GridPoint(0.7, 0.7), Width = 0.2, Depth = 0.2, Height = 0.1 });
        document.Layers.Add(near);

        var ordered = TileRenderer.OrderLayers(document, new IsoProjection(64));

        Assert.Same(far, ordered[0].Layer);
        Assert.Same(near, ordered[1].Layer);
    }
}
