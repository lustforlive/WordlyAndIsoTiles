using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Media;
using IsoTiles.Core.Models;
using IsoTiles.Core.Projection;
using IsoTiles.Core.Rendering;
using SkiaSharp;

namespace IsoTiles.Gui;

/// <summary>
/// Отрисовка тайла на холсте Avalonia: векторные примитивы превращаются
/// в Polygon/Polyline/Ellipse. Математика проекции — в IsoTiles.Core.
/// </summary>
public partial class MainWindow
{
    private const double BaseUnit = 64.0; // ширина единицы сетки при масштабе 1
    private const double LineHandleHitRadius = 12.0; // зона захвата кружка-ручки (px)
    private static readonly Cursor LineHandleCursor = new(StandardCursorType.Cross);
    private static readonly Cursor TileMoveCursor = new(StandardCursorType.SizeAll);

    // Перетаскивание тайла целиком (Ctrl/⌘ + мышь): клетка и проекция на старте
    private TilePlacement? _dragPlacement;
    private IsoProjection? _dragPlacementView;
    private (int X, int Y) _dragPlacementStartCell;
    private GridPoint _dragPlacementStartGrid;

    /// <summary>Проекция активного экземпляра тайла: локальные координаты → экран.</summary>
    private IsoProjection Projection
    {
        get
        {
            var (centerX, centerY) = SceneViewCenter;
            return IsoProjection.ForPlacement(
                BaseUnit * _zoom, _rotationQuarterTurns, centerX, centerY, _activePlacement);
        }
    }

    /// <summary>Проекция всей сцены: мировые координаты сетки → экран.</summary>
    private IsoProjection ViewProjection => _dragPlacementView
        ?? IsoProjection.ForSceneView(
            BaseUnit * _zoom, _rotationQuarterTurns, _scene.RotationCenter.X, _scene.RotationCenter.Y);

    /// <summary>
    /// Центр сцены для проекции: при перетаскивании тайла целиком заморожен,
    /// чтобы пересчёт границ сцены не сдвигал картинку под курсором.
    /// </summary>
    private (double X, double Y) SceneViewCenter => _dragPlacementView is { } dragView
        ? (dragView.RotationCenterX, dragView.RotationCenterY)
        : _scene.RotationCenter;

    private static bool IsTileMoveModifier(KeyModifiers modifiers) =>
        modifiers.HasFlag(KeyModifiers.Control) || modifiers.HasFlag(KeyModifiers.Meta); // Ctrl или ⌘

    private bool IsTileMoveMode(KeyModifiers modifiers) =>
        IsTileMoveModifier(modifiers) || TileMoveModeToggle.IsChecked == true;

    private (double X, double Y) CanvasCenter =>
        (CanvasHost.Bounds.Width / 2 + _panX, CanvasHost.Bounds.Height / 2 + _panY);

    private void OnCanvasSizeChanged(object? sender, SizeChangedEventArgs e)
    {
        // первый показ: вписываем тайл/сцену в размер окна (пока пользователь не задал свой масштаб)
        if (_fitPending && e.NewSize.Width > 100 && _scene.Placements.Count > 0)
        {
            _zoom = TileRenderer.CalculateFitZoom(_scene, (int)e.NewSize.Width, (int)e.NewSize.Height, ExplodeSlider.Value);
            ZoomSlider.Value = _zoom;
            _fitPending = false;
        }
        RefreshCanvas();
    }

    /// <summary>Полная перерисовка холста.</summary>
    private void RefreshCanvas() => RebuildCanvas();

    private void RebuildCanvas()
    {
        TileCanvas.Children.Clear();

        var viewPr = ViewProjection;
        var (cx, cy) = CanvasCenter;
        var gridVisible = GridCheck.IsChecked == true;

        // порядок наложения по высоте (физика «пирога»): выше — рисуется поверх;
        // при равной высоте — от дальних тайлов/слоёв к ближним с учётом ракурса
        var (viewCenterX, viewCenterY) = SceneViewCenter;
        var ordered = TileRenderer.OrderSceneLayers(
            _scene, BaseUnit * _zoom, _rotationQuarterTurns, viewCenterX, viewCenterY);

        for (var pos = 0; pos < ordered.Count; pos++)
        {
            var entry = ordered[pos];
            var layer = entry.Layer;
            if (!layer.IsVisible) continue;

            var pr = entry.Projection;
            var explodeShift = ExplodeSlider.Value * 0.35 * pos;
            var z = layer.Elevation + explodeShift;
            var isActiveTile = ReferenceEquals(entry.Placement, _activePlacement);

            foreach (var shape in layer.Shapes)
            {
                var selected = isActiveTile && SelectedIndicesMatch(entry.LayerIndex, shape);
                switch (shape)
                {
                    case BoxShape box:
                        DrawBoxVisual(box, z, pr, cx, cy, selected);
                        break;
                    case PyramidShape pyramid:
                        DrawPyramidVisual(pyramid, z, pr, cx, cy, selected);
                        break;
                    case WallShape wall:
                        DrawWallVisual(wall, z, pr, cx, cy, selected);
                        break;
                    case ArcShape arc:
                        AddScreenPolygon(pr, arc.BuildPoints(), z, arc.Fill, arc.Stroke, arc.StrokeThickness, cx, cy, selected);
                        if (selected)
                            AddArcHandles(arc, pr, z, cx, cy);
                        break;
                    case PolygonShape polygon:
                        AddScreenPolygon(pr, polygon.Points, z, shape.Fill, shape.Stroke, shape.StrokeThickness, cx, cy, selected);
                        break;
                    case LineShape line:
                        AddScreenPolyline(pr, line.Points, z, shape.Stroke, shape.StrokeThickness, cx, cy, selected);
                        break;
                    case EllipseShape ellipse:
                        AddEllipseVisual(pr, ellipse, z, cx, cy, selected);
                        break;
                }
            }
        }

        // Сетка поверх примитивов: тусклая — на всю рабочую область,
        // контуры — у всех тайлов сцены
        if (gridVisible)
            DrawGridOverlay(viewPr, cx, cy);

        UpdateStatusBarCoords();
    }

    /// <summary>Сетка: мелкая (четверть тайла) на всю рабочую область; рабочий тайл выделен контуром.</summary>
    private void DrawGridOverlay(IsoProjection pr, double cx, double cy)
    {
        var brightBrush = new SolidColorBrush(Color.FromArgb(170, 60, 60, 75));
        var outlineBrush = new SolidColorBrush(Color.FromArgb(220, 40, 40, 55));

        void AddGridLine(GridPoint a, GridPoint b, IBrush brush, double thickness)
        {
            var sa = pr.ToScreen(a, 0);
            var sb = pr.ToScreen(b, 0);
            TileCanvas.Children.Add(new Avalonia.Controls.Shapes.Line
            {
                StartPoint = new Point(sa.X + cx, sa.Y + cy),
                EndPoint = new Point(sb.X + cx, sb.Y + cy),
                Stroke = brush,
                StrokeThickness = thickness,
                IsHitTestVisible = false
            });
        }

        // границы холста в координатах сетки
        var w = CanvasHost.Bounds.Width;
        var h = CanvasHost.Bounds.Height;
        var corners = new[]
        {
            new Point(0, 0), new Point(w, 0), new Point(w, h), new Point(0, h)
        };
        var minGX = double.MaxValue; var maxGX = double.MinValue;
        var minGY = double.MaxValue; var maxGY = double.MinValue;
        foreach (var c in corners)
        {
            var g = pr.FromScreen(new ScreenPoint(c.X - cx, c.Y - cy));
            minGX = Math.Min(minGX, g.X); maxGX = Math.Max(maxGX, g.X);
            minGY = Math.Min(minGY, g.Y); maxGY = Math.Max(maxGY, g.Y);
        }
        minGX = Math.Floor(minGX) - 1; maxGX = Math.Ceiling(maxGX) + 1;
        minGY = Math.Floor(minGY) - 1; maxGY = Math.Ceiling(maxGY) + 1;

        // мелкая сетка (четверти тайла) на всю рабочую область
        var qMin = (int)Math.Floor(minGX * 4);
        var qMax = (int)Math.Ceiling(maxGX * 4);
        for (var q = qMin; q <= qMax; q++)
        {
            var t = q / 4.0;
            AddGridLine(new GridPoint(t, minGY), new GridPoint(t, maxGY), brightBrush, 1);
            AddGridLine(new GridPoint(minGX, t), new GridPoint(maxGX, t), brightBrush, 1);
        }

        // контуры всех тайлов сцены; активный — заметнее
        var centerX = pr.RotationCenterX;
        var centerY = pr.RotationCenterY;
        foreach (var placement in _scene.Placements)
        {
            var placementProjection = IsoProjection.ForPlacement(
                pr.UnitWidth, pr.QuarterTurns, centerX, centerY, placement);
            var stroke = ReferenceEquals(placement, _activePlacement) ? "#CC282837" : "#44282837";
            TileCanvas.Children.Add(MakePolygon(placementProjection.TileOutline(), null, stroke, 1.6, cx, cy));
        }
    }

    private bool SelectedIndicesMatch(int layerIndex, ShapeBase shape)
    {
        if (!ReferenceEquals(_document.Layers.ElementAtOrDefault(layerIndex), _selectedLayerRef)) return false;
        var layer = _document.Layers[layerIndex];
        return _shapeIndex >= 0 && _shapeIndex < layer.Shapes.Count
            && ReferenceEquals(layer.Shapes[_shapeIndex], shape);
    }

    // ===== Примитивы Avalonia =====

    private void AddScreenPolygon(IsoProjection pr, List<GridPoint> points, double z,
        string fillHex, string strokeHex, double thickness, double cx, double cy, bool selected)
    {
        if (points.Count < 2) return;
        var screen = points.Select(p => pr.ToScreen(p, z)).ToList();
        TileCanvas.Children.Add(MakePolygon(screen, _wireframe ? null : fillHex, strokeHex, thickness, cx, cy));
        if (selected)
            AddSelectionOutline(screen.Select(p => new Point(p.X + cx, p.Y + cy)).ToList());
    }

    private void AddScreenPolyline(IsoProjection pr, List<GridPoint> points, double z,
        string strokeHex, double thickness, double cx, double cy, bool selected)
    {
        if (points.Count < 2) return;
        var screen = points.Select(p => pr.ToScreen(p, z)).ToList();
        var poly = new Polyline
        {
            Points = ToPoints(screen.Select(p => new Point(p.X + cx, p.Y + cy))),
            Stroke = BrushFromHex(strokeHex, Brushes.Black),
            StrokeThickness = thickness,
            IsHitTestVisible = false
        };
        TileCanvas.Children.Add(poly);
        if (selected)
        {
            AddSelectionOutline(screen.Select(p => new Point(p.X + cx, p.Y + cy)).ToList());
            // Ручки A и B: за них линию можно свободно повернуть и растянуть мышью
            for (var i = 0; i < Math.Min(2, screen.Count); i++)
                AddHandleDot(screen[i], cx, cy);
        }
    }

    private void AddHandleDot(ScreenPoint p, double cx, double cy)
    {
        const double radius = 5.5;
        var dot = new Ellipse
        {
            Width = radius * 2,
            Height = radius * 2,
            Fill = new SolidColorBrush(Color.FromRgb(255, 136, 0)),
            Stroke = Brushes.White,
            StrokeThickness = 2,
            IsHitTestVisible = false
        };
        Canvas.SetLeft(dot, p.X + cx - radius);
        Canvas.SetTop(dot, p.Y + cy - radius);
        TileCanvas.Children.Add(dot);
    }

    private void AddEllipseVisual(IsoProjection pr, EllipseShape ellipse, double z, double cx, double cy, bool selected)
    {
        var (c, rx, ry) = pr.EllipseToScreen(ellipse.Center, ellipse.RadiusX, ellipse.RadiusY, z);

        var visual = new Ellipse
        {
            Width = rx * 2,
            Height = ry * 2,
            Fill = _wireframe ? null : BrushFromHex(ellipse.Fill, Brushes.Gray),
            Stroke = BrushFromHex(ellipse.Stroke, Brushes.Black),
            StrokeThickness = ellipse.StrokeThickness,
            IsHitTestVisible = false
        };
        Canvas.SetLeft(visual, c.X + cx - rx);
        Canvas.SetTop(visual, c.Y + cy - ry);
        TileCanvas.Children.Add(visual);

        if (selected)
        {
            var bbox = new List<Point>
            {
                new(c.X + cx - rx, c.Y + cy - ry),
                new(c.X + cx + rx, c.Y + cy - ry),
                new(c.X + cx + rx, c.Y + cy + ry),
                new(c.X + cx - rx, c.Y + cy + ry)
            };
            AddSelectionOutline(bbox);
        }
    }

    private void DrawBoxVisual(BoxShape box, double layerZ, IsoProjection pr, double cx, double cy, bool selected)
    {
        var x0 = box.Origin.X;
        var y0 = box.Origin.Y;
        var x1 = x0 + box.Width;
        var y1 = y0 + box.Depth;
        var zTop = layerZ + box.Height;

        var nearX = pr.NearXIsMax ? x1 : x0;
        var nearY = pr.NearYIsMax ? y1 : y0;

        var rightFace = new[]
        {
            pr.ToScreen(nearX, y0, layerZ), pr.ToScreen(nearX, y1, layerZ),
            pr.ToScreen(nearX, y1, zTop), pr.ToScreen(nearX, y0, zTop)
        };
        var frontFace = new[]
        {
            pr.ToScreen(x0, nearY, layerZ), pr.ToScreen(x1, nearY, layerZ),
            pr.ToScreen(x1, nearY, zTop), pr.ToScreen(x0, nearY, zTop)
        };
        var topFace = new[]
        {
            pr.ToScreen(x0, y0, zTop), pr.ToScreen(x1, y0, zTop),
            pr.ToScreen(x1, y1, zTop), pr.ToScreen(x0, y1, zTop)
        };

        TileCanvas.Children.Add(MakePolygon(rightFace, DarkenHex(box.Fill, 0.75), box.Stroke, box.StrokeThickness, cx, cy, wireframe: _wireframe));
        TileCanvas.Children.Add(MakePolygon(frontFace, DarkenHex(box.Fill, 0.85), box.Stroke, box.StrokeThickness, cx, cy, wireframe: _wireframe));
        TileCanvas.Children.Add(MakePolygon(topFace, box.Fill, box.Stroke, box.StrokeThickness, cx, cy, wireframe: _wireframe));

        if (selected)
        {
            var sel = topFace.Select(p => new Point(p.X + cx, p.Y + cy)).ToList();
            AddSelectionOutline(sel);
        }
    }

    /// <summary>Пирамида: две видимые грани с разным затенением (или каркас).</summary>
    private void DrawPyramidVisual(PyramidShape pyramid, double layerZ, IsoProjection pr, double cx, double cy, bool selected)
    {
        var x0 = pyramid.Origin.X;
        var y0 = pyramid.Origin.Y;
        var x1 = x0 + pyramid.Width;
        var y1 = y0 + pyramid.Depth;
        var apex = pr.ToScreen((x0 + x1) / 2, (y0 + y1) / 2, layerZ + pyramid.Height);

        ScreenPoint[] Face(ScreenPoint a, ScreenPoint b) => [a, b, apex];

        var nearX = pr.NearXIsMax ? x1 : x0;
        var farX = pr.NearXIsMax ? x0 : x1;
        var nearY = pr.NearYIsMax ? y1 : y0;
        var farY = pr.NearYIsMax ? y0 : y1;

        var backA = Face(pr.ToScreen(x0, farY, layerZ), pr.ToScreen(x1, farY, layerZ));
        var backB = Face(pr.ToScreen(farX, y0, layerZ), pr.ToScreen(farX, y1, layerZ));
        var right = Face(pr.ToScreen(nearX, y0, layerZ), pr.ToScreen(nearX, y1, layerZ));
        var front = Face(pr.ToScreen(x0, nearY, layerZ), pr.ToScreen(x1, nearY, layerZ));

        TileCanvas.Children.Add(MakePolygon(backA, _wireframe ? null : DarkenHex(pyramid.Fill, 0.6), pyramid.Stroke, pyramid.StrokeThickness, cx, cy, wireframe: _wireframe));
        TileCanvas.Children.Add(MakePolygon(backB, _wireframe ? null : DarkenHex(pyramid.Fill, 0.6), pyramid.Stroke, pyramid.StrokeThickness, cx, cy, wireframe: _wireframe));
        TileCanvas.Children.Add(MakePolygon(right, _wireframe ? null : DarkenHex(pyramid.Fill, 0.75), pyramid.Stroke, pyramid.StrokeThickness, cx, cy, wireframe: _wireframe));
        TileCanvas.Children.Add(MakePolygon(front, _wireframe ? null : DarkenHex(pyramid.Fill, 0.85), pyramid.Stroke, pyramid.StrokeThickness, cx, cy, wireframe: _wireframe));

        if (selected)
        {
            AddSelectionOutline(right.Select(p => new Point(p.X + cx, p.Y + cy)).ToList());
            AddSelectionOutline(front.Select(p => new Point(p.X + cx, p.Y + cy)).ToList());
        }
    }

    /// <summary>Вертикальный прямоугольник на стене (окно/дверь/витрина).</summary>
    private void DrawWallVisual(WallShape wall, double layerZ, IsoProjection pr, double cx, double cy, bool selected)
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

        TileCanvas.Children.Add(MakePolygon(quad, _wireframe ? null : wall.Fill, wall.Stroke, wall.StrokeThickness, cx, cy, wireframe: _wireframe));

        if (selected)
            AddSelectionOutline(quad.Select(p => new Point(p.X + cx, p.Y + cy)).ToList());
    }

    private Polygon MakePolygon(IEnumerable<ScreenPoint> screen, string? fillHex, string strokeHex,
        double thickness, double cx = 0, double cy = 0, bool wireframe = false)
    {
        var polygon = new Polygon
        {
            Points = ToPoints(screen.Select(p => new Point(p.X + cx, p.Y + cy))),
            Stroke = BrushFromHex(strokeHex, Brushes.Black),
            StrokeThickness = thickness,
            IsHitTestVisible = false
        };
        var fill = wireframe ? null : BrushFromHex(fillHex ?? "none", null);
        if (fill != null) polygon.Fill = fill;
        return polygon;
    }

    private void AddSelectionOutline(List<Point> points)
    {
        var outline = new Polygon
        {
            Points = ToPoints(points),
            Fill = null,
            Stroke = new SolidColorBrush(Color.FromRgb(255, 136, 0)),
            StrokeThickness = 2.5,
            IsHitTestVisible = false
        };
        TileCanvas.Children.Add(outline);
    }

    private static Points ToPoints(IEnumerable<Point> source) =>
        [.. source];

    private static IBrush? BrushFromHex(string? hex, IBrush? fallback)
    {
        if (string.IsNullOrWhiteSpace(hex) || hex.Trim().Equals("none", StringComparison.OrdinalIgnoreCase))
            return fallback;

        var sk = TileRenderer.ParseColor(hex, new SKColor(128, 128, 128));
        return new SolidColorBrush(Color.FromArgb(sk.Alpha, sk.Red, sk.Green, sk.Blue));
    }

    private static string DarkenHex(string hex, double factor)
    {
        var sk = TileRenderer.ParseColor(hex, new SKColor(128, 128, 128));
        return $"#{(byte)(sk.Red * factor):X2}{(byte)(sk.Green * factor):X2}{(byte)(sk.Blue * factor):X2}";
    }

    // ===== Мышь на холсте =====

    private static readonly ArcHandle[] ArcHandleOrder =
        [ArcHandle.Start, ArcHandle.End, ArcHandle.Outer, ArcHandle.Inner];

    /// <summary>Точка ручки дуги в координатах сетки (до проекции).</summary>
    private static GridPoint ArcHandleGrid(ArcShape arc, ArcHandle handle)
    {
        var start = arc.StartAngleDeg * Math.PI / 180.0;
        var sweep = arc.SweepAngleDeg * Math.PI / 180.0;
        var mid = start + sweep / 2.0;
        var ring = Math.Max(0, (arc.OuterRadius + arc.InnerRadius) / 2.0);

        (double Radius, double Angle) polar = handle switch
        {
            ArcHandle.Start => (ring, start),
            ArcHandle.End => (ring, start + sweep),
            ArcHandle.Outer => (arc.OuterRadius, mid),
            ArcHandle.Inner => (arc.InnerRadius, mid),
            _ => (0, 0)
        };

        return new GridPoint(
            arc.Center.X + polar.Radius * Math.Cos(polar.Angle),
            arc.Center.Y + polar.Radius * Math.Sin(polar.Angle));
    }

    private void AddArcHandles(ArcShape arc, IsoProjection pr, double z, double cx, double cy)
    {
        foreach (var handle in ArcHandleOrder)
            AddHandleDot(pr.ToScreen(ArcHandleGrid(arc, handle), z), cx, cy);
    }

    private static ArcHandle? FindArcHandle(ArcShape arc, IsoProjection pr, double z, ScreenPoint local)
    {
        ArcHandle? hit = null;
        var best = LineHandleHitRadius;

        foreach (var handle in ArcHandleOrder)
        {
            var sp = pr.ToScreen(ArcHandleGrid(arc, handle), z);
            var dx = sp.X - local.X;
            var dy = sp.Y - local.Y;
            var dist = Math.Sqrt(dx * dx + dy * dy);
            if (dist <= best)
            {
                best = dist;
                hit = handle;
            }
        }

        return hit;
    }

    private ArcHandle? HitArcHandle(ScreenPoint local)
    {
        if (SelectedShape is not ArcShape arc) return null;
        var layer = SelectedLayer;
        if (layer == null || !layer.IsVisible) return null;

        var pr = Projection;
        var z = SelectedLayerDrawZ(layer, pr);
        return FindArcHandle(arc, pr, z, local);
    }

    private static string ArcHandleHint(ArcHandle handle) => handle switch
    {
        ArcHandle.Start => "Дуга: тяните конец A — начальный угол",
        ArcHandle.End => "Дуга: тяните конец B — угол и раствор",
        ArcHandle.Outer => "Дуга: тяните — внешний радиус",
        ArcHandle.Inner => "Дуга: тяните — внутренний радиус",
        _ => string.Empty
    };

    private static double ShortestAngleDelta(double fromDeg, double toDeg)
    {
        var delta = (toDeg - fromDeg) % 360.0;
        if (delta > 180.0) delta -= 360.0;
        if (delta < -180.0) delta += 360.0;
        return delta;
    }

    /// <summary>Какой конец (0 — A, 1 — B) выделенной линии находится под курсором.</summary>
    private int? HitLineHandle(ScreenPoint local)
    {
        if (SelectedShape is not LineShape line || line.Points.Count < 2) return null;
        var layer = SelectedLayer;
        if (layer == null || !layer.IsVisible) return null;

        var pr = Projection;
        var z = SelectedLayerDrawZ(layer, pr);
        int? hit = null;
        var best = LineHandleHitRadius;

        for (var i = 0; i < Math.Min(2, line.Points.Count); i++)
        {
            var s = pr.ToScreen(line.Points[i], z);
            var dx = s.X - local.X;
            var dy = s.Y - local.Y;
            var dist = Math.Sqrt(dx * dx + dy * dy);
            if (dist <= best)
            {
                best = dist;
                hit = i;
            }
        }

        return hit;
    }

    /// <summary>Высота, на которой реально нарисован слой (elevation + explode) в активном тайле.</summary>
    private double SelectedLayerDrawZ(Layer layer, IsoProjection pr)
    {
        var ordered = TileRenderer.OrderSceneLayers(
            _scene, pr.UnitWidth, _rotationQuarterTurns, pr.RotationCenterX, pr.RotationCenterY);
        for (var pos = 0; pos < ordered.Count; pos++)
        {
            var entry = ordered[pos];
            if (ReferenceEquals(entry.Placement, _activePlacement) && ReferenceEquals(entry.Layer, layer))
                return layer.Elevation + ExplodeSlider.Value * 0.35 * pos;
        }
        return layer.Elevation;
    }

    private void OnCanvasWheel(object? sender, PointerWheelEventArgs e)
    {
        ApplyZoom(_zoom * (e.Delta.Y > 0 ? 1.1 : 1 / 1.1));
        e.Handled = true;
    }

    private void OnCanvasPressed(object? sender, PointerPressedEventArgs e)
    {
        var point = e.GetCurrentPoint(CanvasHost);

        // Правая/средняя кнопка — панорамирование
        if (point.Properties.IsRightButtonPressed || point.Properties.IsMiddleButtonPressed)
        {
            _panning = true;
            _panStart = point.Position;
            _panOrigin = (_panX, _panY);
            e.Pointer.Capture(CanvasHost);
            e.Handled = true;
            return;
        }

        if (!point.Properties.IsLeftButtonPressed) return;

        // Клик по холсту забирает фокус у текстовых полей — работают G, стрелки и т.д.
        CanvasHost.Focus();

        // Левый клик — hit-test; если попали в примитив, сразу начинаем его перетаскивать
        var pr = Projection;
        var (cx, cy) = CanvasCenter;
        var local = new ScreenPoint(point.Position.X - cx, point.Position.Y - cy);

        // Ctrl/⌘ (или включённый режим «Двигать тайл») + перетаскивание —
        // двигаем тайл целиком по клеткам сцены, а не отдельные примитивы внутри него.
        if (IsTileMoveMode(e.KeyModifiers))
        {
            // сначала точный hit-test по примитивам (важно для высоких зданий),
            // затем запасной вариант — клетка под плоскостью z=0
            var hitPlacement = HitTester.FindShape(
                _scene, BaseUnit * _zoom, _rotationQuarterTurns, local)?.Placement;
            if (hitPlacement == null)
            {
                var world = ViewProjection.FromScreen(local);
                hitPlacement = _scene.FindAt((int)Math.Floor(world.X), (int)Math.Floor(world.Y));
            }

            if (hitPlacement != null)
            {
                var viewPr = ViewProjection;
                var world = viewPr.FromScreen(local);
                if (!ReferenceEquals(hitPlacement, _activePlacement))
                    SetActivePlacement(hitPlacement, resetSelection: true);

                _dragPlacement = hitPlacement;
                _dragPlacementView = viewPr;
                _dragPlacementStartCell = (hitPlacement.GridX, hitPlacement.GridY);
                _dragPlacementStartGrid = world;
                _hoverHint = "Тайл целиком: тяните — сдвиг по клеткам сцены";
                RefreshAll();
                UpdateStatusBarCoords(point.Position);
                CanvasHost.Cursor = TileMoveCursor;
                e.Pointer.Capture(CanvasHost);
                e.Handled = true;
                return;
            }
        }

        // Ручки выделенной линии важнее перетаскивания всей линии
        var handle = HitLineHandle(local);
        if (handle is int endpoint && SelectedShape is LineShape line && endpoint < line.Points.Count)
        {
            _history.SavePoint();
            _dragLineEndpoint = endpoint;
            _dragEndpointStartScreen = local;
            _dragEndpointOrigin = line.Points[endpoint];
            _hoverHint = endpoint == 0
                ? "Линия: тяните конец A"
                : "Линия: тяните конец B";
            SetStatus(endpoint == 0
                ? "Тяните точку A линии — угол и длина любые. Ctrl+Z отменит."
                : "Тяните точку B линии — угол и длина любые. Ctrl+Z отменит.");
            e.Pointer.Capture(CanvasHost);
            e.Handled = true;
            return;
        }

        // Ручки выделенной дуги: углы начала/конца и внешний/внутренний радиус
        var arcHandle = HitArcHandle(local);
        if (arcHandle is ArcHandle ah && SelectedShape is ArcShape arc)
        {
            _history.SavePoint();
            _dragArcHandle = ah;
            _dragArcCenter = arc.Center;
            _hoverHint = ArcHandleHint(ah);
            SetStatus($"{ArcHandleHint(ah)}. Ctrl+Z отменит.");
            e.Pointer.Capture(CanvasHost);
            e.Handled = true;
            return;
        }

        _hoverHint = string.Empty;
        var hit = HitTester.FindShape(_scene, BaseUnit * _zoom, _rotationQuarterTurns, local);
        if (hit != null)
        {
            var hitPlacement = hit.Value.Placement;
            if (!ReferenceEquals(hitPlacement, _activePlacement))
                SetActivePlacement(hitPlacement, resetSelection: true);

            _selectedLayerRef = hit.Value.Layer;
            _shapeIndex = hit.Value.Layer.Shapes.IndexOf(hit.Value.Shape);
            var dragHint = hit.Value.Shape switch
            {
                LineShape => "тяните саму линию или оранжевые точки A/B",
                ArcShape => "тяните дугу или её оранжевые кружки",
                _ => "тяните мышью"
            };
            SetStatus($"Выбран {KindRu(hit.Value.Shape)} (тайл «{hitPlacement.Tile.Name}», слой «{hit.Value.Layer.Name}») — {dragHint}");

            // начало перетаскивания: запоминаем исходную геометрию
            _history.SavePoint();
            _dragging = true;
            _dragStartScreen = local;
            _dragGeometry = ShapeGeometry.Capture(hit.Value.Shape);
            e.Pointer.Capture(CanvasHost);
        }
        else
        {
            ClearSelection();
            SetStatus("Выделение снято.");
        }

        RefreshAll();
    }

    private static string _shapeName(ShapeBase shape) =>
        string.IsNullOrWhiteSpace(shape.Name) ? KindRu(shape) : $"«{shape.Name}» ({KindRu(shape)})";

    private void OnCanvasMoved(object? sender, PointerEventArgs e)
    {
        if (_dragPlacement != null && _dragPlacementView != null)
        {
            var dragPos = e.GetPosition(CanvasHost);
            var (dragCx, dragCy) = CanvasCenter;
            var dragLocal = new ScreenPoint(dragPos.X - dragCx, dragPos.Y - dragCy);
            var world = _dragPlacementView.FromScreen(dragLocal);

            // сдвиг тайла целиком с привязкой к клеткам сцены
            var dx = (int)Math.Round(world.X - _dragPlacementStartGrid.X, MidpointRounding.AwayFromZero);
            var dy = (int)Math.Round(world.Y - _dragPlacementStartGrid.Y, MidpointRounding.AwayFromZero);
            var targetX = _dragPlacementStartCell.X + dx;
            var targetY = _dragPlacementStartCell.Y + dy;

            if (targetX != _dragPlacement.GridX || targetY != _dragPlacement.GridY)
            {
                if (_scene.TryMovePlacement(_dragPlacement, targetX, targetY))
                {
                    _hoverHint = $"Тайл целиком: клетка ({targetX}; {targetY}) — тяните";
                }
                else
                {
                    _hoverHint = $"Клетка ({targetX}; {targetY}) занята — тайл остаётся в ({_dragPlacement.GridX}; {_dragPlacement.GridY})";
                    RefreshCanvas();
                }
            }
            else
            {
                _hoverHint = $"Тайл целиком: клетка ({_dragPlacement.GridX}; {_dragPlacement.GridY}) — тяните";
            }

            UpdateStatusBarCoords(dragPos);
            return;
        }

        if (_panning)
        {
            var pos = e.GetPosition(CanvasHost);
            _panX = _panOrigin.X + (pos.X - _panStart.X);
            _panY = _panOrigin.Y + (pos.Y - _panStart.Y);
            RefreshCanvas();
            return;
        }

        if (_dragLineEndpoint is int endpoint && SelectedShape is LineShape line && endpoint < line.Points.Count)
        {
            var endProjection = Projection;
            var (endCx, endCy) = CanvasCenter;
            var endPos = e.GetPosition(CanvasHost);
            var current = new ScreenPoint(endPos.X - endCx, endPos.Y - endCy);

            // сдвиг конца в координатах сетки через обратную проекцию — без дрейфа при любом ракурсе
            var startGrid = endProjection.FromScreen(_dragEndpointStartScreen);
            var nowGrid = endProjection.FromScreen(current);
            line.Points[endpoint] = new GridPoint(
                _dragEndpointOrigin.X + nowGrid.X - startGrid.X,
                _dragEndpointOrigin.Y + nowGrid.Y - startGrid.Y);

            _document.NotifyChanged();
            UpdateStatusBarCoords(endPos);
            return;
        }

        if (_dragArcHandle is ArcHandle arcHandle && SelectedShape is ArcShape arc)
        {
            var arcPos = e.GetPosition(CanvasHost);
            var (arcCx, arcCy) = CanvasCenter;
            var pointerLocal = new ScreenPoint(arcPos.X - arcCx, arcPos.Y - arcCy);

            var arcProjection = Projection;
            var arcLayer = SelectedLayer;
            var arcZ = arcLayer != null ? SelectedLayerDrawZ(arcLayer, arcProjection) : 0;
            var centerScreen = arcProjection.ToScreen(_dragArcCenter, arcZ);
            var pointerGrid = arcProjection.FromScreen(pointerLocal);
            var centerGrid = arcProjection.FromScreen(centerScreen);
            var vx = pointerGrid.X - centerGrid.X;
            var vy = pointerGrid.Y - centerGrid.Y;
            var dist = Math.Sqrt(vx * vx + vy * vy);
            var pointerAngle = Math.Atan2(vy, vx) * 180.0 / Math.PI;

            switch (arcHandle)
            {
                case ArcHandle.Start when dist > 1e-9:
                    // начало следует за курсором, конец остаётся на месте
                    var curStart = arc.StartAngleDeg;
                    var newStart = curStart + ShortestAngleDelta(curStart, pointerAngle);
                    var fixedEnd = curStart + arc.SweepAngleDeg;
                    arc.StartAngleDeg = newStart;
                    arc.SweepAngleDeg = fixedEnd - newStart;
                    break;

                case ArcHandle.End when dist > 1e-9:
                    // конец следует за курсором, начало остаётся на месте
                    var curEnd = arc.StartAngleDeg + arc.SweepAngleDeg;
                    var newEnd = curEnd + ShortestAngleDelta(curEnd, pointerAngle);
                    arc.SweepAngleDeg = newEnd - arc.StartAngleDeg;
                    break;

                case ArcHandle.Outer:
                    arc.OuterRadius = Math.Max(arc.InnerRadius + 0.01, dist);
                    break;

                case ArcHandle.Inner:
                    arc.InnerRadius = Math.Clamp(dist, 0, Math.Max(0, arc.OuterRadius - 0.01));
                    break;
            }

            _document.NotifyChanged();
            UpdateStatusBarCoords(arcPos);
            return;
        }

        if (_dragging && _dragGeometry != null && SelectedShape != null)
        {
            var pr = Projection;
            var (cx, cy) = CanvasCenter;
            var pos = e.GetPosition(CanvasHost);
            var current = new ScreenPoint(pos.X - cx, pos.Y - cy);

            // сдвиг в координатах сетки через обратную проекцию плоскости z=0
            var startGrid = pr.FromScreen(_dragStartScreen);
            var nowGrid = pr.FromScreen(current);
            var dx = nowGrid.X - startGrid.X;
            var dy = nowGrid.Y - startGrid.Y;

            _dragGeometry.ApplyDelta(SelectedShape, dx, dy);
            _document.NotifyChanged(); // перерисовка + обновление _currentState в истории
            UpdateStatusBarCoords(pos);
            return;
        }

        var hoverPos = e.GetPosition(CanvasHost);
        var (hoverCx, hoverCy) = CanvasCenter;
        var hoverLocal = new ScreenPoint(hoverPos.X - hoverCx, hoverPos.Y - hoverCy);

        // Подсказка и курсор «двигать тайл целиком» при зажатом Ctrl/⌘ или режиме кнопки
        if (IsTileMoveMode(e.KeyModifiers))
        {
            var hoverPlacement = HitTester.FindShape(
                _scene, BaseUnit * _zoom, _rotationQuarterTurns, hoverLocal)?.Placement;
            if (hoverPlacement == null)
            {
                var hoverWorld = ViewProjection.FromScreen(hoverLocal);
                hoverPlacement = _scene.FindAt((int)Math.Floor(hoverWorld.X), (int)Math.Floor(hoverWorld.Y));
            }
            if (hoverPlacement != null)
            {
                _hoverHint = IsTileMoveModifier(e.KeyModifiers)
                    ? "Тайл целиком: тяните мышью — сдвиг по клеткам сцены"
                    : "Режим «Двигать тайл»: тяните мышью — сдвиг по клеткам сцены";
                CanvasHost.Cursor = TileMoveCursor;
                UpdateStatusBarCoords(hoverPos);
                return;
            }

            _hoverHint = string.Empty;
            CanvasHost.Cursor = Cursor.Default;
            UpdateStatusBarCoords(hoverPos);
            return;
        }

        var hoverHandle = HitLineHandle(hoverLocal);
        var hoverArcHandle = hoverHandle == null ? HitArcHandle(hoverLocal) : null;

        _hoverHint = hoverHandle switch
        {
            0 => "Линия: тяните конец A",
            1 => "Линия: тяните конец B",
            _ => hoverArcHandle is ArcHandle ah ? ArcHandleHint(ah) : string.Empty
        };
        CanvasHost.Cursor = hoverHandle != null || hoverArcHandle != null
            ? LineHandleCursor
            : Cursor.Default;
        UpdateStatusBarCoords(hoverPos);
    }

    private void OnCanvasExited(object? sender, PointerEventArgs e)
    {
        if (_dragging || _dragLineEndpoint != null || _dragArcHandle != null || _panning || _dragPlacement != null) return;
        _hoverHint = string.Empty;
        CanvasHost.Cursor = Cursor.Default;
    }

    private void OnCanvasReleased(object? sender, PointerReleasedEventArgs e)
    {
        _hoverHint = string.Empty;

        if (_dragPlacement != null)
        {
            var placement = _dragPlacement;
            var moved = placement.GridX != _dragPlacementStartCell.X
                        || placement.GridY != _dragPlacementStartCell.Y;
            _dragPlacement = null;
            _dragPlacementView = null;
            CanvasHost.Cursor = Cursor.Default;
            e.Pointer.Capture(null);
            RefreshAll();
            SetStatus(moved
                ? $"Тайл «{placement.Tile.Name}» перемещён целиком в клетку ({placement.GridX}; {placement.GridY})."
                : $"Тайл «{placement.Tile.Name}» остался в клетке ({placement.GridX}; {placement.GridY}).");
            return;
        }

        if (_dragArcHandle != null)
        {
            _dragArcHandle = null;
            if (SelectedShape is ArcShape)
                SetStatus("Форма дуги изменена. Ctrl+Z вернёт прежние параметры.");
            e.Pointer.Capture(null);
        }

        if (_dragLineEndpoint != null)
        {
            _dragLineEndpoint = null;
            if (SelectedShape is LineShape)
                SetStatus("Угол и длина линии изменены. Ctrl+Z вернёт прежние точки.");
            e.Pointer.Capture(null);
        }

        if (_dragging)
        {
            _dragging = false;
            _dragGeometry = null;
            if (SelectedShape != null)
                SetStatus($"{KindRu(SelectedShape)} перемещён. Ctrl+Z вернёт прежнюю позицию.");
            e.Pointer.Capture(null);
        }

        if (_panning)
        {
            _panning = false;
            e.Pointer.Capture(null);
        }
    }

    private void UpdateStatusBarCoords(Point? pointer = null)
    {
        var pr = ViewProjection;
        var (cx, cy) = CanvasCenter;
        var local = new ScreenPoint(
            (pointer?.X ?? 0) - cx,
            (pointer?.Y ?? 0) - cy);
        var grid = pr.FromScreen(local); // мировые координаты сетки сцены

        var selection = SelectedLayer != null
            ? $" | слой: {SelectedLayer.Name}"
            : string.Empty;

        StatusBar.Text = $"Масштаб: {_zoom:0.0#}× | ракурс: {_rotationQuarterTurns * 90}° | сетка: ({grid.X:0.00}; {grid.Y:0.00}) | тайлов: {_scene.Placements.Count} (активный «{_document.Name}»: клетка {_activePlacement.GridX};{_activePlacement.GridY}, {_activePlacement.Rotation}°) | слоёв: {_document.Layers.Count}, примитивов: {_scene.CountShapes()}{selection}{(_hoverHint.Length > 0 ? " | " + _hoverHint : string.Empty)}";
    }

    // ===== Выделение =====

    private void ClearSelection()
    {
        _selectedLayerRef = null;
        _shapeIndex = -1;
        _hoverHint = string.Empty;
    }

    /// <summary>Выделенный слой (по ссылке; null — ничего не выбрано).</summary>
    private Layer? SelectedLayer
    {
        get
        {
            if (_selectedLayerRef != null && _document.Layers.Contains(_selectedLayerRef))
                return _selectedLayerRef;
            return null;
        }
    }

    private ShapeBase? SelectedShape
    {
        get
        {
            var layer = SelectedLayer;
            if (layer == null || _shapeIndex < 0 || _shapeIndex >= layer.Shapes.Count) return null;
            return layer.Shapes[_shapeIndex];
        }
    }
}
