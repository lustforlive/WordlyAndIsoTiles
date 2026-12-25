using IsoTiles.Core.Models;
using Xunit;

namespace IsoTiles.Core.Tests;

/// <summary>
/// Тесты перетаскивания: снимок геометрии + применение смещения.
/// Ключевое свойство — смещение считается от исходного снимка, поэтому
/// позиция не «уплывает» при длинных перетаскиваниях.
/// </summary>
public class ShapeGeometryTests
{
    [Fact]
    public void Polygon_ShiftsAllPointsByDelta()
    {
        var polygon = new PolygonShape
        {
            Points = [new(0.1, 0.1), new(0.5, 0.1), new(0.5, 0.5)]
        };
        var snapshot = ShapeGeometry.Capture(polygon);

        snapshot.ApplyDelta(polygon, dx: 0.2, dy: -0.1);

        Assert.Equal(0.3, polygon.Points[0].X, 12);
        Assert.Equal(0.0, polygon.Points[0].Y, 12);
        Assert.Equal(0.7, polygon.Points[1].X, 12);
        Assert.Equal(0.4, polygon.Points[2].Y, 12);
    }

    [Fact]
    public void RepeatedDeltas_DoNotAccumulateError()
    {
        // «Длинное перетаскивание»: GUI каждый раз передаёт ПОЛНЫЙ сдвиг от точки
        // захвата (dx = текущая позиция − стартовая), а не инкремент.
        // Поэтому даже после сотни ходов позиция остаётся точной.
        var line = new LineShape { Points = [new(0.0, 0.0), new(0.5, 0.5)] };
        var snapshot = ShapeGeometry.Capture(line);

        for (var i = 1; i <= 100; i++)
            snapshot.ApplyDelta(line, 0.001 * i, 0.001 * i);

        Assert.Equal(0.1, line.Points[0].X, 12);
        Assert.Equal(0.1, line.Points[0].Y, 12);
        Assert.Equal(0.6, line.Points[1].X, 12);
    }

    [Fact]
    public void Ellipse_MovesCenter_KeepsRadii()
    {
        var ellipse = new EllipseShape { Center = new(0.5, 0.5), RadiusX = 0.2, RadiusY = 0.3 };
        var snapshot = ShapeGeometry.Capture(ellipse);

        snapshot.ApplyDelta(ellipse, -0.25, 0.4);

        Assert.Equal(0.25, ellipse.Center.X, 12);
        Assert.Equal(0.9, ellipse.Center.Y, 12);
        Assert.Equal(0.2, ellipse.RadiusX, 12);
        Assert.Equal(0.3, ellipse.RadiusY, 12);
    }

    [Fact]
    public void Box_MovesOrigin_KeepsSize()
    {
        var box = new BoxShape { Origin = new(0.2, 0.2), Width = 0.5, Depth = 0.6, Height = 0.4 };
        var snapshot = ShapeGeometry.Capture(box);

        snapshot.ApplyDelta(box, 0.1, 0.3);

        Assert.Equal(0.3, box.Origin.X, 12);
        Assert.Equal(0.5, box.Origin.Y, 12);
        Assert.Equal(0.5, box.Width, 12);
        Assert.Equal(0.6, box.Depth, 12);
        Assert.Equal(0.4, box.Height, 12);
    }

    [Fact]
    public void Capture_IsIndependentCopy()
    {
        // правка примитива после захвата не должна менять снимок
        var polygon = new PolygonShape { Points = [new(0.1, 0.1)] };
        var snapshot = ShapeGeometry.Capture(polygon);
        polygon.Points[0] = new GridPoint(0.9, 0.9);

        snapshot.ApplyDelta(polygon, 0.05, 0.05);

        // сдвиг от исходного снимка (0.1;0.1), а не от (0.9;0.9)
        Assert.Equal(0.15, polygon.Points[0].X, 12);
        Assert.Equal(0.15, polygon.Points[0].Y, 12);
    }

    [Fact]
    public void ApplyDelta_NullShape_Throws()
    {
        var snapshot = ShapeGeometry.Capture(new PolygonShape());
        Assert.Throws<ArgumentNullException>(() => snapshot.ApplyDelta(null!, 0, 0));
    }
}
