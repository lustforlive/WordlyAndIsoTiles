using IsoTiles.Core.Models;

namespace IsoTiles.Core.Spatial;

/// <summary>
/// Операции над примитивами. Rotate90 — поворот на 90° по часовой стрелке
/// вокруг центра примитива (в системе сетки). Для боксов и пирамид это
/// перестановка ширины и глубины с сохранением центра; для полигонов и
/// линий — поворот точек; для эллипсов — перестановка радиусов.
/// </summary>
public static class ShapeOps
{
    public static void Rotate90(ShapeBase shape)
    {
        ArgumentNullException.ThrowIfNull(shape);

        switch (shape)
        {
            case PolygonShape polygon:
                var pc = Centroid(polygon.Points);
                polygon.Points = polygon.Points.Select(p => RotatePoint(p, pc)).ToList();
                break;

            case LineShape line:
                var lc = Centroid(line.Points);
                line.Points = line.Points.Select(p => RotatePoint(p, lc)).ToList();
                break;

            case EllipseShape ellipse:
                (ellipse.RadiusX, ellipse.RadiusY) = (ellipse.RadiusY, ellipse.RadiusX);
                break;

            case BoxShape box:
                SwapFootprint(box.Origin, box.Width, box.Depth, (nx, ny) => box.Origin = new GridPoint(nx, ny),
                    () => (box.Width, box.Depth),
                    (w, d) => { box.Width = w; box.Depth = d; });
                break;

            case PyramidShape pyramid:
                SwapFootprint(pyramid.Origin, pyramid.Width, pyramid.Depth, (nx, ny) => pyramid.Origin = new GridPoint(nx, ny),
                    () => (pyramid.Width, pyramid.Depth),
                    (w, d) => { pyramid.Width = w; pyramid.Depth = d; });
                break;

            case WallShape wall:
                var wc = Centroid([wall.A, wall.B]);
                wall.A = RotatePoint(wall.A, wc);
                wall.B = RotatePoint(wall.B, wc);
                break;

            case ArcShape arc:
                // поворот по часовой сдвигает начальный угол на −90°, дуга не меняется
                arc.StartAngleDeg -= 90;
                break;
        }
    }

    private static void SwapFootprint(GridPoint origin, double width, double depth,
        Action<double, double> setOrigin,
        Func<(double W, double D)> getSize,
        Action<double, double> setSize)
    {
        var centerX = origin.X + width / 2;
        var centerY = origin.Y + depth / 2;

        setSize(depth, width);
        setOrigin(centerX - depth / 2, centerY - width / 2);
    }

    private static GridPoint Centroid(List<GridPoint> points)
    {
        if (points.Count == 0) return GridPoint.Center;
        return new GridPoint(points.Average(p => p.X), points.Average(p => p.Y));
    }

    /// <summary>Поворот точки на 90° по часовой вокруг центра: (dx, dy) → (dy, −dx).</summary>
    private static GridPoint RotatePoint(GridPoint p, GridPoint center) =>
        new(center.X + (p.Y - center.Y), center.Y - (p.X - center.X));
}
