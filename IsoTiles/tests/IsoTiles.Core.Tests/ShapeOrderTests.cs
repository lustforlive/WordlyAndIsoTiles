using IsoTiles.Core.Models;
using Xunit;

namespace IsoTiles.Core.Tests;

/// <summary>
/// Тесты порядка примитивов внутри слоя: кнопки «▲ выше» / «▼ ниже»
/// в GUI вызывают именно эти операции документа.
/// </summary>
public class ShapeOrderTests
{
    private static (TileDocument Doc, Layer Layer, PolygonShape[] Shapes) NewLayerWithShapes()
    {
        var doc = TileDocument.CreateNew();
        var layer = doc.Layers[0];
        var shapes = new[]
        {
            new PolygonShape { Name = "A" },
            new PolygonShape { Name = "B" },
            new PolygonShape { Name = "C" }
        };

        foreach (var shape in shapes) doc.AddShape(layer, shape);
        return (doc, layer, shapes);
    }

    [Fact]
    public void MoveShapeUp_MovesShapeOnePositionTowardsTop()
    {
        var (doc, layer, shapes) = NewLayerWithShapes();

        Assert.True(doc.MoveShapeUp(layer, shapes[1]));

        Assert.Equal(["A", "C", "B"], layer.Shapes.Select(s => s.Name));
    }

    [Fact]
    public void MoveShapeDown_MovesShapeOnePositionTowardsBottom()
    {
        var (doc, layer, shapes) = NewLayerWithShapes();

        Assert.True(doc.MoveShapeDown(layer, shapes[1]));

        Assert.Equal(["B", "A", "C"], layer.Shapes.Select(s => s.Name));
    }

    [Fact]
    public void MoveShapeUp_OnTopShape_ReturnsFalseAndKeepsOrder()
    {
        var (doc, layer, shapes) = NewLayerWithShapes();

        Assert.False(doc.MoveShapeUp(layer, shapes[2]));

        Assert.Equal(["A", "B", "C"], layer.Shapes.Select(s => s.Name));
    }

    [Fact]
    public void MoveShapeDown_OnBottomShape_ReturnsFalseAndKeepsOrder()
    {
        var (doc, layer, shapes) = NewLayerWithShapes();

        Assert.False(doc.MoveShapeDown(layer, shapes[0]));

        Assert.Equal(["A", "B", "C"], layer.Shapes.Select(s => s.Name));
    }

    [Fact]
    public void MoveShape_UnknownShape_ReturnsFalseAndKeepsOrder()
    {
        var (doc, layer, _) = NewLayerWithShapes();
        var stranger = new PolygonShape { Name = "X" };

        Assert.False(doc.MoveShapeUp(layer, stranger));
        Assert.False(doc.MoveShapeDown(layer, stranger));

        Assert.Equal(["A", "B", "C"], layer.Shapes.Select(s => s.Name));
    }
}
