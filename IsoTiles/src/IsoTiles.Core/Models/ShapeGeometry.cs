namespace IsoTiles.Core.Models;

/// <summary>
/// Снимок геометрии примитива. Используется при перетаскивании мышью:
/// запоминаем исходные координаты, затем применяем к ним накопленное смещение —
/// так позиция не «уплывает» из-за накопления ошибок при инкрементальных сдвигах.
/// </summary>
public sealed class ShapeGeometry
{
    private List<GridPoint>? _points;      // Polygon / Line
    private GridPoint _center;             // Ellipse
    private double _radiusX, _radiusY;
    private GridPoint _origin;             // Box / Pyramid
    private double _width, _depth, _height;
    private GridPoint _wallA, _wallB;      // Wall
    private double _wallBase, _wallHeight;
    private GridPoint _arcCenter;          // Arc
    private double _arcOuter, _arcInner, _arcStart, _arcSweep;

    public static ShapeGeometry Capture(ShapeBase shape)
    {
        ArgumentNullException.ThrowIfNull(shape);

        var snapshot = new ShapeGeometry();

        switch (shape)
        {
            case PolygonShape polygon:
                snapshot._points = polygon.Points.Select(p => p).ToList();
                break;
            case LineShape line:
                snapshot._points = line.Points.Select(p => p).ToList();
                break;
            case EllipseShape ellipse:
                snapshot._center = ellipse.Center;
                snapshot._radiusX = ellipse.RadiusX;
                snapshot._radiusY = ellipse.RadiusY;
                break;
            case BoxShape box:
                snapshot._origin = box.Origin;
                snapshot._width = box.Width;
                snapshot._depth = box.Depth;
                snapshot._height = box.Height;
                break;
            case PyramidShape pyramid:
                snapshot._origin = pyramid.Origin;
                snapshot._width = pyramid.Width;
                snapshot._depth = pyramid.Depth;
                snapshot._height = pyramid.Height;
                break;
            case WallShape wall:
                snapshot._wallA = wall.A;
                snapshot._wallB = wall.B;
                snapshot._wallBase = wall.Base;
                snapshot._wallHeight = wall.Height;
                break;
            case ArcShape arc:
                snapshot._arcCenter = arc.Center;
                snapshot._arcOuter = arc.OuterRadius;
                snapshot._arcInner = arc.InnerRadius;
                snapshot._arcStart = arc.StartAngleDeg;
                snapshot._arcSweep = arc.SweepAngleDeg;
                break;
        }

        return snapshot;
    }

    /// <summary>Применяет к примитиву смещение относительно захваченного снимка.</summary>
    public void ApplyDelta(ShapeBase shape, double dx, double dy)
    {
        ArgumentNullException.ThrowIfNull(shape);

        switch (shape)
        {
            case PolygonShape polygon when _points != null:
                for (var i = 0; i < polygon.Points.Count && i < _points.Count; i++)
                    polygon.Points[i] = new GridPoint(_points[i].X + dx, _points[i].Y + dy);
                break;

            case LineShape line when _points != null:
                for (var i = 0; i < line.Points.Count && i < _points.Count; i++)
                    line.Points[i] = new GridPoint(_points[i].X + dx, _points[i].Y + dy);
                break;

            case EllipseShape ellipse:
                ellipse.Center = new GridPoint(_center.X + dx, _center.Y + dy);
                break;

            case BoxShape box:
                box.Origin = new GridPoint(_origin.X + dx, _origin.Y + dy);
                break;

            case PyramidShape pyramid:
                pyramid.Origin = new GridPoint(_origin.X + dx, _origin.Y + dy);
                break;

            case WallShape wall:
                wall.A = new GridPoint(_wallA.X + dx, _wallA.Y + dy);
                wall.B = new GridPoint(_wallB.X + dx, _wallB.Y + dy);
                break;

            case ArcShape arc:
                arc.Center = new GridPoint(_arcCenter.X + dx, _arcCenter.Y + dy);
                break;
        }
    }
}
