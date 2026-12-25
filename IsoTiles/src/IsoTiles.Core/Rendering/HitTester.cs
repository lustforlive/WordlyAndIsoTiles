using IsoTiles.Core.Models;
using IsoTiles.Core.Projection;

namespace IsoTiles.Core.Rendering;

/// <summary>
/// Определение примитива под курсором (hit-test).
/// Работает с той же проекцией и тем же смещением/масштабом, что и рендер,
/// поэтому выделение в GUI совпадает с тем, что пользователь видит.
/// </summary>
public static class HitTester
{
    /// <summary>
    /// Возвращает примитив под экранной точкой и его слой.
    /// Проверка идёт сверху вниз: от верхнего слоя к нижнему, внутри слоя —
    /// от последних нарисованных примитивов к первым.
    /// </summary>
    /// <param name="localPoint">Точка в системе холста (после вычета центра и сдвига).</param>
    public static (Layer Layer, ShapeBase Shape)? FindShape(
        TileDocument document, IsoProjection projection, ScreenPoint localPoint)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(projection);

        var ordered = TileRenderer.OrderLayers(document, projection);
        for (var li = ordered.Count - 1; li >= 0; li--)
        {
            var layer = ordered[li].Layer;
            if (!layer.IsVisible) continue;

            for (var si = layer.Shapes.Count - 1; si >= 0; si--)
            {
                var shape = layer.Shapes[si];
                if (HitsShape(localPoint, projection, layer, shape))
                    return (layer, shape);
            }
        }

        return null;
    }

    /// <summary>
    /// Поиск примитива под точкой во всей сцене. Возвращает также экземпляр
    /// тайла, которому принадлежит примитив, — чтобы GUI мог переключиться на него.
    /// </summary>
    public static (TilePlacement Placement, Layer Layer, ShapeBase Shape)? FindShape(
        SceneDocument scene, double unitWidth, int viewQuarterTurns, ScreenPoint localPoint)
    {
        ArgumentNullException.ThrowIfNull(scene);

        var ordered = TileRenderer.OrderSceneLayers(scene, unitWidth, viewQuarterTurns);
        for (var i = ordered.Count - 1; i >= 0; i--)
        {
            var entry = ordered[i];
            var layer = entry.Layer;
            if (!layer.IsVisible) continue;

            for (var si = layer.Shapes.Count - 1; si >= 0; si--)
            {
                var shape = layer.Shapes[si];
                if (HitsShape(localPoint, entry.Projection, layer, shape))
                    return (entry.Placement, layer, shape);
            }
        }

        return null;
    }

    private static bool HitsShape(ScreenPoint p, IsoProjection projection, Layer layer, ShapeBase shape) =>
        shape switch
        {
            BoxShape box => PointInBox(p, projection, box, layer.Elevation),
            PyramidShape pyramid => PointInPyramid(p, projection, pyramid, layer.Elevation),
            WallShape wall => PointInWall(p, projection, wall, layer.Elevation),
            ArcShape arc => PointInPolygon(p, projection, arc.BuildPoints(), layer.Elevation),
            PolygonShape polygon => PointInPolygon(p, projection, polygon.Points, layer.Elevation),
            EllipseShape ellipse => PointInEllipse(p, projection, ellipse, layer.Elevation),
            LineShape line => PointNearLine(p, projection, line, layer.Elevation),
            _ => false
        };

    private static bool PointInBox(ScreenPoint p, IsoProjection pr, BoxShape box, double layerZ)
    {
        // Верхняя грань
        var z = layerZ + box.Height;
        var top = new List<GridPoint>
        {
            new(box.Origin.X, box.Origin.Y),
            new(box.Origin.X + box.Width, box.Origin.Y),
            new(box.Origin.X + box.Width, box.Origin.Y + box.Depth),
            new(box.Origin.X, box.Origin.Y + box.Depth)
        };
        if (PointInPolygon(p, pr, top, z)) return true;

        // Боковые грани (четыре стенки — проверяем обе видимые и две невидимые,
        // т.к. в изометрии открыты две, но проверка всех четырёх дешевле перебора правил)
        var corners = new[]
        {
            (box.Origin.X, box.Origin.Y),
            (box.Origin.X + box.Width, box.Origin.Y),
            (box.Origin.X + box.Width, box.Origin.Y + box.Depth),
            (box.Origin.X, box.Origin.Y + box.Depth)
        };

        for (var i = 0; i < corners.Length; i++)
        {
            var (x0, y0) = corners[i];
            var (x1, y1) = corners[(i + 1) % corners.Length];
            // Стенка как четырёхугольник: два угла основания (z низ) и два верхних
            var a = pr.ToScreen(x0, y0, layerZ);
            var b = pr.ToScreen(x1, y1, layerZ);
            var bTop = pr.ToScreen(x1, y1, z);
            var aTop = pr.ToScreen(x0, y0, z);

            if (PointInQuad(p, a, b, bTop, aTop)) return true;
        }

        return false;
    }

    private static bool PointInPyramid(ScreenPoint p, IsoProjection pr, PyramidShape pyr, double layerZ)
    {
        var x0 = pyr.Origin.X;
        var y0 = pyr.Origin.Y;
        var x1 = x0 + pyr.Width;
        var y1 = y0 + pyr.Depth;
        var apex = pr.ToScreen((x0 + x1) / 2, (y0 + y1) / 2, layerZ + pyr.Height);

        // две видимые грани зависят от ракурса
        var nearX = pr.NearXIsMax ? x1 : x0;
        var nearY = pr.NearYIsMax ? y1 : y0;
        var right = new[] { pr.ToScreen(nearX, y0, layerZ), pr.ToScreen(nearX, y1, layerZ), apex };
        var front = new[] { pr.ToScreen(x0, nearY, layerZ), pr.ToScreen(x1, nearY, layerZ), apex };

        return PointInPolygonScreen(p, right.ToList()) || PointInPolygonScreen(p, front.ToList());
    }

    private static bool PointInWall(ScreenPoint p, IsoProjection pr, WallShape wall, double layerZ)
    {
        var zBottom = layerZ + wall.Base;
        var zTop = layerZ + wall.Base + wall.Height;
        var quad = new[]
        {
            pr.ToScreen(wall.A, zBottom),
            pr.ToScreen(wall.B, zBottom),
            pr.ToScreen(wall.B, zTop),
            pr.ToScreen(wall.A, zTop)
        };
        return PointInPolygonScreen(p, quad.ToList());
    }

    private static bool PointInPolygon(ScreenPoint p, IsoProjection pr, List<GridPoint> gridPoints, double z)
    {
        if (gridPoints.Count < 3) return false;
        var screen = gridPoints.Select(g => pr.ToScreen(g, z)).ToList();
        return PointInPolygonScreen(p, screen);
    }

    private static bool PointInEllipse(ScreenPoint p, IsoProjection pr, EllipseShape e, double z)
    {
        var (c, rx, ry) = pr.EllipseToScreen(e.Center, e.RadiusX, e.RadiusY, z);
        if (rx < 1e-9 || ry < 1e-9) return false;

        var dx = (p.X - c.X) / rx;
        var dy = (p.Y - c.Y) / ry;
        return dx * dx + dy * dy <= 1;
    }

    private static bool PointNearLine(ScreenPoint p, IsoProjection pr, LineShape line, double z)
    {
        const double tolerance = 4.0;
        for (var i = 0; i < line.Points.Count - 1; i++)
        {
            var a = pr.ToScreen(line.Points[i], z);
            var b = pr.ToScreen(line.Points[i + 1], z);
            if (DistanceToSegment(p, a, b) <= tolerance) return true;
        }
        return false;
    }

    private static double DistanceToSegment(ScreenPoint p, ScreenPoint a, ScreenPoint b)
    {
        var vx = b.X - a.X;
        var vy = b.Y - a.Y;
        var lengthSq = vx * vx + vy * vy;
        if (lengthSq < 1e-12)
        {
            var dx0 = p.X - a.X;
            var dy0 = p.Y - a.Y;
            return Math.Sqrt(dx0 * dx0 + dy0 * dy0);
        }

        var t = Math.Clamp(((p.X - a.X) * vx + (p.Y - a.Y) * vy) / lengthSq, 0, 1);
        var closest = new ScreenPoint(a.X + t * vx, a.Y + t * vy);
        var dx = p.X - closest.X;
        var dy = p.Y - closest.Y;
        return Math.Sqrt(dx * dx + dy * dy);
    }

    /// <summary>Лучевой тест точки в выпуклом/невыпуклом многоугольнике.</summary>
    private static bool PointInPolygonScreen(ScreenPoint p, List<ScreenPoint> poly)
    {
        var inside = false;
        for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
        {
            var pi = poly[i];
            var pj = poly[j];

            if ((pi.Y > p.Y) != (pj.Y > p.Y))
            {
                var xIntersect = (pj.X - pi.X) * (p.Y - pi.Y) / (pj.Y - pi.Y) + pi.X;
                if (p.X < xIntersect) inside = !inside;
            }
        }
        return inside;
    }

    private static bool PointInQuad(ScreenPoint p, ScreenPoint a, ScreenPoint b, ScreenPoint c, ScreenPoint d) =>
        PointInPolygonScreen(p, [a, b, c, d]);
}
