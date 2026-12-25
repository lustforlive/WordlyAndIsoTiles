using IsoTiles.Core.Models;
using IsoTiles.Core.Projection;
using SkiaSharp;

namespace IsoTiles.Core.Rendering;

/// <summary>Параметры отрисовки тайла.</summary>
public sealed class RenderOptions
{
    public int PixelWidth { get; set; } = 512;
    public int PixelHeight { get; set; } = 512;

    /// <summary>Масштаб: 1 = тайл шириной <see cref="IsoProjection"/> по умолчанию.</summary>
    public double Zoom { get; set; } = 1.0;

    /// <summary>Сдвиг центра тайла от центра картинки, в пикселях.</summary>
    public double OffsetX { get; set; }
    public double OffsetY { get; set; }

    /// <summary>Цвет фона: "transparent", "#RRGGBB", "#AARRGGBB".</summary>
    public string Background { get; set; } = "transparent";

    /// <summary>Показывать контур сетки тайла.</summary>
    public bool ShowGrid { get; set; }

    /// <summary>
    /// «Разнесённые» слои: 0 — обычный вид, 1 — слои раздвинуты по высоте
    /// (удобно видеть структуру «пирога»).
    /// </summary>
    public double Explode { get; set; }

    /// <summary>Каркасный режим: только контуры примитивов.</summary>
    public bool Wireframe { get; set; }

    /// <summary>
    /// Разворот ракурса в градусах: 0, 90, 180 или 270.
    /// Значение приводится к четверть-оборотам (деление на 90 и нормализация 0..3).
    /// </summary>
    public int Rotation { get; set; }
}

/// <summary>Слой конкретного экземпляра тайла сцены, готовый к отрисовке.</summary>
public sealed record SceneLayerDraw(
    TilePlacement Placement,
    int PlacementIndex,
    Layer Layer,
    int LayerIndex,
    IsoProjection Projection,
    double Depth);

/// <summary>
/// Рендер тайла в растр через SkiaSharp.
/// Используется CLI-экспортом, экспортом из GUI и демо-ноутбуком,
/// поэтому итоговое изображение везде получается одним и тем же кодом.
/// </summary>
public static class TileRenderer
{
    /// <summary>Высота одного слоя «пирога» в единицах сетки при разнесении.</summary>
    private const double ExplodeStep = 0.35;

    /// <summary>Ширина ромба тайла при unit=1 (экранная ширина = UnitWidth).</summary>
    private const double RhombusWidthUnits = 1.0;

    /// <summary>
    /// Подбирает масштаб так, чтобы тайл занимал ~72% картинки с учётом высоты
    /// слоёв «пирога». Используется CLI и экспортом по умолчанию.
    /// </summary>
    public static double CalculateFitZoom(TileDocument document, int pixelWidth, int pixelHeight, double explode = 0)
    {
        ArgumentNullException.ThrowIfNull(document);
        return CalculateFitZoom(SceneDocument.FromTile(document), pixelWidth, pixelHeight, explode);
    }

    /// <summary>
    /// Подбирает масштаб для всей сцены: учитывает размер занятой сетки
    /// (ширина + глубина в клетках) и максимальную высоту слоёв/фигур.
    /// </summary>
    public static double CalculateFitZoom(SceneDocument scene, int pixelWidth, int pixelHeight, double explode = 0)
    {
        ArgumentNullException.ThrowIfNull(scene);

        // Максимальная высота содержимого в единицах сетки
        var maxZ = 0.0;
        var totalLayers = 0;
        foreach (var placement in scene.Placements)
        {
            var tile = placement.Tile;
            if (tile == null) continue;

            totalLayers += tile.Layers.Count;
            foreach (var layer in tile.Layers)
            {
                maxZ = Math.Max(maxZ, layer.Elevation);
                foreach (var shape in layer.Shapes)
                {
                    var height = shape switch
                    {
                        BoxShape box => box.Height,
                        PyramidShape pyramid => pyramid.Height,
                        _ => 0
                    };
                    maxZ = Math.Max(maxZ, layer.Elevation + height);
                }
            }
        }

        var (gridWidth, gridHeight) = scene.GridSize;
        var contentWidthUnits = (gridWidth + gridHeight) / 2.0;
        var groundHeightUnits = (gridWidth + gridHeight) / 4.0;
        var explodeShift = explode * ExplodeStep * Math.Max(0, totalLayers - 1);
        var contentHeight = groundHeightUnits + maxZ + explodeShift;

        const double margin = 0.72;
        var fitByWidth = pixelWidth * margin / (contentWidthUnits * 64);
        var fitByHeight = pixelHeight * margin / (Math.Max(0.1, contentHeight) * 64);

        var zoom = Math.Min(fitByWidth, fitByHeight);
        return Math.Clamp(zoom, 0.05, 16);
    }

    /// <summary>Шаг группировки слоёв «почти одной высоты» (например, стены и окна).</summary>
    private const double ElevationGroup = 0.02;

    /// <summary>
    /// Порядок отрисовки слоёв: по возрастанию высоты (пирог), а внутри близких
    /// по высоте слоёв — от дальних к ближним с учётом разворота ракурса.
    /// Группировка нужна, чтобы окна/двери, лежащие чуть выше стены, при
    /// развороте уходили за стену, а не рисовались поверх неё.
    /// Возвращает слой вместе с его исходным индексом в документе.
    /// </summary>
    public static List<(Layer Layer, int Index)> OrderLayers(TileDocument document, IsoProjection projection)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(projection);

        return document.Layers
            .Select((layer, index) => (Layer: layer, Index: index, Depth: AverageDepth(layer, projection)))
            .OrderBy(x => Math.Round(x.Layer.Elevation / ElevationGroup))
            .ThenBy(x => x.Depth)
            .ThenBy(x => x.Index)
            .Select(x => (x.Layer, x.Index))
            .ToList();
    }

    private static double AverageDepth(Layer layer, IsoProjection projection) =>
        layer.Shapes.Count == 0
            ? 0.5
            : layer.Shapes.Average(projection.ShapeDepth);

    /// <summary>
    /// Порядок отрисовки слоёв всей сцены: по возрастанию высоты (пирог),
    /// при равной высоте — от дальних тайлов/слоёв к ближним с учётом
    /// общего разворота ракурса и локальных поворотов экземпляров.
    /// </summary>
    public static List<SceneLayerDraw> OrderSceneLayers(
        SceneDocument scene, double unitWidth, int viewQuarterTurns,
        double? centerX = null, double? centerY = null)
    {
        ArgumentNullException.ThrowIfNull(scene);

        var (defaultCenterX, defaultCenterY) = scene.RotationCenter;
        var cx = centerX ?? defaultCenterX;
        var cy = centerY ?? defaultCenterY;
        var result = new List<SceneLayerDraw>();

        for (var pi = 0; pi < scene.Placements.Count; pi++)
        {
            var placement = scene.Placements[pi];
            var tile = placement.Tile;
            if (tile == null) continue;

            var projection = IsoProjection.ForPlacement(
                unitWidth, viewQuarterTurns, cx, cy, placement);

            for (var li = 0; li < tile.Layers.Count; li++)
            {
                var layer = tile.Layers[li];
                result.Add(new SceneLayerDraw(
                    placement, pi, layer, li, projection, AverageDepth(layer, projection)));
            }
        }

        return result
            .OrderBy(x => Math.Round(x.Layer.Elevation / ElevationGroup))
            .ThenBy(x => x.Depth)
            .ThenBy(x => x.PlacementIndex)
            .ThenBy(x => x.LayerIndex)
            .ToList();
    }

    public static SKImage Render(TileDocument document, RenderOptions options)
    {
        ArgumentNullException.ThrowIfNull(document);
        return Render(SceneDocument.FromTile(document), options);
    }

    public static SKImage Render(SceneDocument scene, RenderOptions options)
    {
        ArgumentNullException.ThrowIfNull(scene);
        ArgumentNullException.ThrowIfNull(options);

        var info = new SKImageInfo(options.PixelWidth, options.PixelHeight, SKColorType.Bgra8888, SKAlphaType.Premul);
        using var surface = SKSurface.Create(info);
        var canvas = surface.Canvas;
        canvas.Clear(ParseColor(options.Background, SKColors.Transparent));

        var unit = 64.0 * options.Zoom;
        var turns = IsoProjection.DegreesToQuarterTurns(options.Rotation);
        var (centerX, centerY) = scene.RotationCenter;
        var viewProjection = IsoProjection.ForSceneView(unit, turns, centerX, centerY);

        // Центр сцены/тайла (z=0) кладём в центр картинки со сдвигом
        var screenX = options.PixelWidth / 2.0 + options.OffsetX;
        var screenY = options.PixelHeight / 2.0 + options.OffsetY;
        canvas.Translate((float)screenX, (float)screenY);

        var ordered = OrderSceneLayers(scene, unit, turns);
        DrawSceneLayers(canvas, ordered, options);
        DrawGridOverlay(canvas, viewProjection, options, scene);

        return surface.Snapshot();
    }

    /// <summary>Рендер и кодирование в PNG — удобно для CLI и ноутбука.</summary>
    public static byte[] RenderToPng(TileDocument document, RenderOptions options)
    {
        using var image = Render(document, options);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }

    /// <summary>Рендер сцены и кодирование в PNG.</summary>
    public static byte[] RenderToPng(SceneDocument scene, RenderOptions options)
    {
        using var image = Render(scene, options);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }

    // ===== Внутренняя отрисовка =====

    /// <summary>
    /// Сетка на всю рабочую область: тусклые линии целых тайлов по всему холсту,
    /// яркие четвертные линии и контур — в рабочем тайле 1×1.
    /// Рисуется поверх примитивов (полупрозрачно).
    /// </summary>
    private static void DrawGridOverlay(SKCanvas canvas, IsoProjection projection, RenderOptions options, SceneDocument scene)
    {
        if (!options.ShowGrid) return;

        // границы картинки в координатах сетки
        var corners = new[]
        {
            new SKPoint(0, 0), new SKPoint(options.PixelWidth, 0),
            new SKPoint(options.PixelWidth, options.PixelHeight), new SKPoint(0, options.PixelHeight)
        };
        var minGX = double.MaxValue; var maxGX = double.MinValue;
        var minGY = double.MaxValue; var maxGY = double.MinValue;
        foreach (var c in corners)
        {
            var g = projection.FromScreen(new ScreenPoint(c.X - options.PixelWidth / 2.0, c.Y - options.PixelHeight / 2.0));
            minGX = Math.Min(minGX, g.X); maxGX = Math.Max(maxGX, g.X);
            minGY = Math.Min(minGY, g.Y); maxGY = Math.Max(maxGY, g.Y);
        }
        minGX = Math.Floor(minGX) - 1; maxGX = Math.Ceiling(maxGX) + 1;
        minGY = Math.Floor(minGY) - 1; maxGY = Math.Ceiling(maxGY) + 1;

        void Line(double x0, double y0, double x1, double y1, SKPaint paint)
        {
            var a = projection.ToScreen(x0, y0, 0);
            var b = projection.ToScreen(x1, y1, 0);
            canvas.DrawLine((float)a.X, (float)a.Y, (float)b.X, (float)b.Y, paint);
        }

        // мелкая сетка (четверти тайла) по всей рабочей поверхности
        using var bright = new SKPaint
        {
            Style = SKPaintStyle.Stroke,
            Color = new SKColor(60, 60, 75, 170),
            StrokeWidth = 1,
            IsAntialias = true
        };
        var qMin = (int)Math.Floor(minGX * 4);
        var qMax = (int)Math.Ceiling(maxGX * 4);
        for (var q = qMin; q <= qMax; q++)
        {
            var t = q / 4.0;
            Line(t, minGY, t, maxGY, bright);
            Line(minGX, t, maxGX, t, bright);
        }

        // контуры всех размещённых тайлов (у одиночного тайла — один рабочий контур)
        using var outline = new SKPaint
        {
            Style = SKPaintStyle.Stroke,
            Color = new SKColor(40, 40, 55, 220),
            StrokeWidth = 1.6f,
            IsAntialias = true
        };
        var (centerX, centerY) = scene.RotationCenter;
        foreach (var placement in scene.Placements)
        {
            var placementProjection = IsoProjection.ForPlacement(
                projection.UnitWidth, projection.QuarterTurns, centerX, centerY, placement);
            using var path = new SKPath();
            var first = true;
            foreach (var p in placementProjection.TileOutline())
            {
                if (first) { path.MoveTo((float)p.X, (float)p.Y); first = false; }
                else path.LineTo((float)p.X, (float)p.Y);
            }
            path.Close();
            canvas.DrawPath(path, outline);
        }
    }

    private static void DrawSceneLayers(SKCanvas canvas, List<SceneLayerDraw> ordered, RenderOptions options)
    {
        for (var pos = 0; pos < ordered.Count; pos++)
        {
            var entry = ordered[pos];
            var layer = entry.Layer;
            if (!layer.IsVisible) continue;

            var explodeShift = options.Explode * ExplodeStep * pos;
            var z = layer.Elevation + explodeShift;
            var projection = entry.Projection;

            foreach (var shape in layer.Shapes)
            {
                switch (shape)
                {
                    case BoxShape box:
                        DrawBox(canvas, projection, box, z, options);
                        break;
                    case PyramidShape pyramid:
                        DrawPyramid(canvas, projection, pyramid, z, options);
                        break;
                    case WallShape wall:
                        DrawWall(canvas, projection, wall, z, options);
                        break;
                    case ArcShape arc:
                        DrawPolygon(canvas, projection, arc.BuildPoints(), z, arc, options.Wireframe);
                        break;
                    case PolygonShape polygon:
                        DrawPolygon(canvas, projection, polygon.Points, z, shape, options.Wireframe);
                        break;
                    case LineShape line:
                        DrawLine(canvas, projection, line.Points, z, shape, options.Wireframe);
                        break;
                    case EllipseShape ellipse:
                        DrawEllipse(canvas, projection, ellipse, z, options.Wireframe);
                        break;
                }
            }
        }
    }

    private static void DrawBox(SKCanvas canvas, IsoProjection projection, BoxShape box, double layerZ, RenderOptions options)
    {
        var x0 = box.Origin.X;
        var y0 = box.Origin.Y;
        var x1 = x0 + box.Width;
        var y1 = y0 + box.Depth;
        var zTop = layerZ + box.Height;

        // видимые боковые грани зависят от ракурса: при развороте на 90°
        // камера видит противоположную грань куба
        var nearX = projection.NearXIsMax ? x1 : x0;
        var nearY = projection.NearYIsMax ? y1 : y0;

        // Видимые боковые грани рисуем до верхней плоскости
        var rightFace = new[] { projection.ToScreen(nearX, y0, layerZ), projection.ToScreen(nearX, y1, layerZ), projection.ToScreen(nearX, y1, zTop), projection.ToScreen(nearX, y0, zTop) };
        var frontFace = new[] { projection.ToScreen(x0, nearY, layerZ), projection.ToScreen(x1, nearY, layerZ), projection.ToScreen(x1, nearY, zTop), projection.ToScreen(x0, nearY, zTop) };

        DrawPolygonPoints(canvas, rightFace, Darken(box.Fill, 0.75), box.Stroke, box.StrokeThickness, options.Wireframe);
        DrawPolygonPoints(canvas, frontFace, Darken(box.Fill, 0.85), box.Stroke, box.StrokeThickness, options.Wireframe);
        DrawPolygonPoints(canvas, [projection.ToScreen(x0, y0, zTop), projection.ToScreen(x1, y0, zTop), projection.ToScreen(x1, y1, zTop), projection.ToScreen(x0, y1, zTop)], box.Fill, box.Stroke, box.StrokeThickness, options.Wireframe);
    }

    private static void DrawPyramid(SKCanvas canvas, IsoProjection projection, PyramidShape pyramid, double layerZ, RenderOptions options)
    {
        var x0 = pyramid.Origin.X;
        var y0 = pyramid.Origin.Y;
        var x1 = x0 + pyramid.Width;
        var y1 = y0 + pyramid.Depth;
        var apexX = (x0 + x1) / 2;
        var apexY = (y0 + y1) / 2;

        var apex = projection.ToScreen(apexX, apexY, layerZ + pyramid.Height);

        // видимые/скрытые грани зависят от ракурса
        var nearX = projection.NearXIsMax ? x1 : x0;
        var farX = projection.NearXIsMax ? x0 : x1;
        var nearY = projection.NearYIsMax ? y1 : y0;
        var farY = projection.NearYIsMax ? y0 : y1;

        // задние грани — рисуем первыми, чуть темнее (видны только у «широких» пирамид)
        var backA = new[] { projection.ToScreen(x0, farY, layerZ), projection.ToScreen(x1, farY, layerZ), apex };
        var backB = new[] { projection.ToScreen(farX, y0, layerZ), projection.ToScreen(farX, y1, layerZ), apex };

        // видимые грани: со стороны камеры по x и по y
        var right = new[] { projection.ToScreen(nearX, y0, layerZ), projection.ToScreen(nearX, y1, layerZ), apex };
        var front = new[] { projection.ToScreen(x0, nearY, layerZ), projection.ToScreen(x1, nearY, layerZ), apex };

        if (options.Wireframe)
        {
            // каркас: основание + четыре ребра к вершине
            DrawPolygonPoints(canvas, backA, "none", pyramid.Stroke, pyramid.StrokeThickness, wireframe: true);
            DrawPolygonPoints(canvas, backB, "none", pyramid.Stroke, pyramid.StrokeThickness, wireframe: true);
            DrawPolygonPoints(canvas, right, "none", pyramid.Stroke, pyramid.StrokeThickness, wireframe: true);
            DrawPolygonPoints(canvas, front, "none", pyramid.Stroke, pyramid.StrokeThickness, wireframe: true);
            return;
        }

        DrawPolygonPoints(canvas, backA, Darken(pyramid.Fill, 0.6), pyramid.Stroke, pyramid.StrokeThickness, wireframe: false);
        DrawPolygonPoints(canvas, backB, Darken(pyramid.Fill, 0.6), pyramid.Stroke, pyramid.StrokeThickness, wireframe: false);
        DrawPolygonPoints(canvas, right, Darken(pyramid.Fill, 0.75), pyramid.Stroke, pyramid.StrokeThickness, wireframe: false);
        DrawPolygonPoints(canvas, front, Darken(pyramid.Fill, 0.85), pyramid.Stroke, pyramid.StrokeThickness, wireframe: false);
    }

    /// <summary>Вертикальный прямоугольник на линии A–B (окно, дверь, витрина).</summary>
    private static void DrawWall(SKCanvas canvas, IsoProjection projection, WallShape wall, double layerZ, RenderOptions options)
    {
        var zBottom = layerZ + wall.Base;
        var zTop = layerZ + wall.Base + wall.Height;

        var quad = new[]
        {
            projection.ToScreen(wall.A, zBottom),
            projection.ToScreen(wall.B, zBottom),
            projection.ToScreen(wall.B, zTop),
            projection.ToScreen(wall.A, zTop)
        };

        DrawPolygonPoints(canvas, quad, wall.Fill, wall.Stroke, wall.StrokeThickness, options.Wireframe);
    }

    private static void DrawPolygon(SKCanvas canvas, IsoProjection projection, List<GridPoint> points, double z, ShapeBase style, bool wireframe)
    {
        if (points.Count < 2) return;
        var screen = points.Select(p => projection.ToScreen(p, z)).ToArray();
        DrawPolygonPoints(canvas, screen, style.Fill, style.Stroke, style.StrokeThickness, wireframe);
    }

    private static void DrawPolygonPoints(SKCanvas canvas, ScreenPoint[] points, string fillHex, string strokeHex, double thickness, bool wireframe)
    {
        using var path = new SKPath();
        for (var i = 0; i < points.Length; i++)
        {
            if (i == 0) path.MoveTo((float)points[i].X, (float)points[i].Y);
            else path.LineTo((float)points[i].X, (float)points[i].Y);
        }
        path.Close();

        using var paint = new SKPaint { IsAntialias = true };

        if (!wireframe && !IsNone(fillHex))
        {
            paint.Style = SKPaintStyle.Fill;
            paint.Color = ParseColor(fillHex, SKColors.Gray);
            canvas.DrawPath(path, paint);
        }

        if (!IsNone(strokeHex))
        {
            paint.Style = SKPaintStyle.Stroke;
            paint.Color = ParseColor(strokeHex, SKColors.Black);
            paint.StrokeWidth = (float)(thickness < 0.1 ? 0.1 : thickness);
            canvas.DrawPath(path, paint);
        }
    }

    private static void DrawLine(SKCanvas canvas, IsoProjection projection, List<GridPoint> points, double z, ShapeBase style, bool wireframe)
    {
        if (points.Count < 2) return;
        using var path = new SKPath();
        for (var i = 0; i < points.Count; i++)
        {
            var p = projection.ToScreen(points[i], z);
            if (i == 0) path.MoveTo((float)p.X, (float)p.Y);
            else path.LineTo((float)p.X, (float)p.Y);
        }

        using var paint = new SKPaint
        {
            IsAntialias = true,
            Style = SKPaintStyle.Stroke,
            Color = ParseColor(style.Stroke, SKColors.Black),
            StrokeWidth = (float)(style.StrokeThickness < 0.1 ? 0.1 : style.StrokeThickness)
        };
        canvas.DrawPath(path, paint);
    }

    private static void DrawEllipse(SKCanvas canvas, IsoProjection projection, EllipseShape ellipse, double z, bool wireframe)
    {
        // Эллипс лежит в плоскости слоя: полуоси пересчитываются с учётом разворота ракурса
        var (c, screenRx, screenRy) = projection.EllipseToScreen(
            ellipse.Center, ellipse.RadiusX, ellipse.RadiusY, z);

        var rect = new SKRect((float)(c.X - screenRx), (float)(c.Y - screenRy), (float)(c.X + screenRx), (float)(c.Y + screenRy));

        using var paint = new SKPaint { IsAntialias = true };

        if (!wireframe && !IsNone(ellipse.Fill))
        {
            paint.Style = SKPaintStyle.Fill;
            paint.Color = ParseColor(ellipse.Fill, SKColors.Gray);
            canvas.DrawOval(rect, paint);
        }

        if (!IsNone(ellipse.Stroke))
        {
            paint.Style = SKPaintStyle.Stroke;
            paint.Color = ParseColor(ellipse.Stroke, SKColors.Black);
            paint.StrokeWidth = (float)(ellipse.StrokeThickness < 0.1 ? 0.1 : ellipse.StrokeThickness);
            canvas.DrawOval(rect, paint);
        }
    }

    // ===== Утилиты цветов =====

    private static bool IsNone(string color) =>
        string.IsNullOrWhiteSpace(color) || color.Trim().Equals("none", StringComparison.OrdinalIgnoreCase);

    public static SKColor ParseColor(string hex, SKColor fallback)
    {
        if (IsNone(hex)) return fallback;

        var s = hex.Trim().TrimStart('#');
        try
        {
            return s.Length switch
            {
                6 => new SKColor(Convert.ToByte(s[..2], 16), Convert.ToByte(s[2..4], 16), Convert.ToByte(s[4..6], 16)),
                8 => new SKColor(Convert.ToByte(s[2..4], 16), Convert.ToByte(s[4..6], 16), Convert.ToByte(s[6..8], 16), Convert.ToByte(s[..2], 16)),
                _ => fallback
            };
        }
        catch (FormatException)
        {
            return fallback;
        }
    }

    private static string Darken(string hex, double factor)
    {
        var color = ParseColor(hex, SKColors.Gray);
        return $"#{(byte)(color.Red * factor):X2}{(byte)(color.Green * factor):X2}{(byte)(color.Blue * factor):X2}";
    }
}
