using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using IsoTiles.Core.Models;

namespace IsoTiles.Gui;

/// <summary>Синхронизация панелей слоёв/примитивов и их обработчиков.</summary>
public partial class MainWindow
{
    /// <summary>Флаг: списки перестраиваются программно — события выделения игнорируются.</summary>
    private bool _suppressSelectionEvents;

    /// <summary>Полное обновление всех панелей и холста.</summary>
    private void RefreshAll()
    {
        // нормализуем выделение: слой-ссылка должна существовать в документе
        if (_selectedLayerRef != null && !_document.Layers.Contains(_selectedLayerRef))
            _selectedLayerRef = null;
        if (_selectedLayerRef == null && _document.Layers.Count > 0)
            _selectedLayerRef = _document.Layers[0];

        var selLayer = SelectedLayer;
        if (selLayer == null) _shapeIndex = -1;
        else if (_shapeIndex >= selLayer.Shapes.Count) _shapeIndex = -1;

        RefreshPlacementUi();
        RefreshLayersList();
        RefreshShapesList();
        SyncPropertyPanels();
        RefreshCanvas();
    }

    private void SetStatus(string text) => StatusBar.Text = text;

    // ===== Панель слоёв =====

    private void RefreshLayersList()
    {
        _suppressSelectionEvents = true;
        try
        {
            LayersList.Items.Clear();

            // показываем слои в порядке «пирога» — по возрастанию высоты
            var ordered = _document.Layers
                .Select((layer, rawIndex) => (layer, rawIndex))
                .OrderBy(x => x.layer.Elevation)
                .ToList();

            for (var pos = 0; pos < ordered.Count; pos++)
            {
                var layer = ordered[pos].layer;
                var hidden = layer.IsVisible ? string.Empty : " (скрыт)";
                LayersList.Items.Add($"[{pos + 1}] {layer.Name} @ {layer.Elevation:0.##}{hidden}");
            }

            // держим выделение на выбранном слое (позиция в отсортированном списке)
            var selPos = ordered.FindIndex(x => ReferenceEquals(x.layer, _selectedLayerRef));
            if (selPos >= 0)
                LayersList.SelectedIndex = selPos;
        }
        finally
        {
            _suppressSelectionEvents = false;
        }
    }

    private void OnLayerSelected(object? sender, SelectionChangedEventArgs e)
    {
        if (_suppressSelectionEvents) return;

        var sel = LayersList.SelectedIndex;
        if (sel >= 0)
        {
            // список показан в порядке «пирога» — восстанавливаем слой по позиции
            var ordered = _document.Layers
                .Select((layer, rawIndex) => (layer, rawIndex))
                .OrderBy(x => x.layer.Elevation)
                .ToList();
            if (sel < ordered.Count) _selectedLayerRef = ordered[sel].layer;
        }

        _shapeIndex = -1; // слой сменился — примитив сбрасывается

        // Нельзя перестраивать Items списка внутри его же SelectionChanged —
        // Avalonia падает с ArgumentOutOfRangeException. Откладываем на следующий цикл.
        Dispatcher.UIThread.Post(RefreshAll);
    }

    private void SyncLayerEditor()
    {
        var layer = SelectedLayer;
        if (layer == null)
        {
            LayerNameBox.Text = string.Empty;
            LayerElevationBox.Text = string.Empty;
            LayerVisibleBox.IsChecked = false;
            return;
        }

        LayerNameBox.Text = layer.Name;
        LayerElevationBox.Text = layer.Elevation.ToString("0.##", CultureInfo.InvariantCulture);
        LayerVisibleBox.IsChecked = layer.IsVisible;
    }

    private void OnLayerAddClick(object? sender, RoutedEventArgs e)
    {
        _history.SavePoint();
        var layer = _document.AddLayer($"Слой {_document.Layers.Count + 1}", 0.1);
        _selectedLayerRef = layer;
        _shapeIndex = -1;
        SetStatus($"Слой «{layer.Name}» добавлен (высота {layer.Elevation:0.##}).");
    }

    private void OnLayerDeleteClick(object? sender, RoutedEventArgs e)
    {
        var layer = SelectedLayer;
        if (layer == null) return;

        _history.SavePoint();
        _document.RemoveLayer(layer);
        ClearSelection();
        SetStatus($"Слой «{layer.Name}» удалён.");
    }

    private void OnLayerUpClick(object? sender, RoutedEventArgs e)
    {
        var layer = SelectedLayer;
        if (layer == null)
        {
            SetStatus("Выберите слой в списке слева.");
            return;
        }

        _history.SavePoint();
        layer.Elevation += 0.1; // выше = позже в наложении «пирога»
        _document.NotifyChanged();
        SetStatus($"Слой «{layer.Name}»: высота {layer.Elevation:0.##}.");
    }

    private void OnLayerDownClick(object? sender, RoutedEventArgs e)
    {
        var layer = SelectedLayer;
        if (layer == null)
        {
            SetStatus("Выберите слой в списке слева.");
            return;
        }

        if (layer.Elevation <= 0)
        {
            SetStatus("Слой уже на основании (высота 0).");
            return;
        }

        _history.SavePoint();
        layer.Elevation = Math.Max(0, layer.Elevation - 0.1);
        _document.NotifyChanged();
        SetStatus($"Слой «{layer.Name}»: высота {layer.Elevation:0.##}.");
    }

    private void OnLayerApplyClick(object? sender, RoutedEventArgs e)
    {
        var layer = SelectedLayer;
        if (layer == null) return;

        _history.SavePoint();

        var name = LayerNameBox.Text;
        if (!string.IsNullOrWhiteSpace(name)) layer.Name = name.Trim();

        layer.Elevation = Math.Max(0, ParseOr(LayerElevationBox.Text, layer.Elevation));
        layer.IsVisible = LayerVisibleBox.IsChecked == true;
        _document.NotifyChanged();

        SetStatus($"Слой «{layer.Name}»: высота {layer.Elevation:0.##}.");
    }

    private void OnLayerVisibleChanged(object? sender, RoutedEventArgs e)
    {
        if (_suppressSelectionEvents) return; // это программная синхронизация, не действие пользователя

        var layer = SelectedLayer;
        if (layer == null)
        {
            SetStatus("Выберите слой в списке слева — галочка управляет его видимостью.");
            return;
        }
        layer.IsVisible = LayerVisibleBox.IsChecked == true;
        _document.NotifyChanged();
    }

    /// <summary>Кнопка «Скрыть / показать»: переключает видимость выделенного слоя.</summary>
    private void OnLayerToggleVisibleClick(object? sender, RoutedEventArgs e)
    {
        var layer = SelectedLayer;
        if (layer == null)
        {
            SetStatus("Выберите слой в списке слева.");
            return;
        }

        _history.SavePoint();
        layer.IsVisible = !layer.IsVisible;
        _document.NotifyChanged();
        SetStatus(layer.IsVisible
            ? $"Слой «{layer.Name}» показан."
            : $"Слой «{layer.Name}» скрыт с холста.");
    }

    // ===== Панель примитивов =====

    private void RefreshShapesList()
    {
        _suppressSelectionEvents = true;
        try
        {
            ShapesList.Items.Clear();
            var layer = SelectedLayer;
            if (layer == null)
            {
                ShapesList.IsEnabled = false;
                return;
            }

            ShapesList.IsEnabled = true;
            for (var i = 0; i < layer.Shapes.Count; i++)
            {
                var shape = layer.Shapes[i];
                var name = string.IsNullOrWhiteSpace(shape.Name) ? KindRu(shape) : shape.Name;
                ShapesList.Items.Add($"[{i}] {KindRu(shape),-8} \"{name}\"");
            }

            if (_shapeIndex >= 0 && _shapeIndex < layer.Shapes.Count)
                ShapesList.SelectedIndex = _shapeIndex;
        }
        finally
        {
            _suppressSelectionEvents = false;
        }
    }

    private void OnShapeSelected(object? sender, SelectionChangedEventArgs e)
    {
        if (_suppressSelectionEvents) return;

        if (ShapesList.SelectedIndex >= 0)
            _shapeIndex = ShapesList.SelectedIndex;

        // Аналогично: отложенное обновление (см. OnLayerSelected)
        Dispatcher.UIThread.Post(() =>
        {
            SyncPropertyPanels();
            RefreshCanvas();
        });
    }

    private void SyncPropertyPanels()
    {
        // подавляем события контролов: мы синхронизируем их с моделью,
        // а не реагируем на пользователя
        _suppressSelectionEvents = true;
        try
        {
            SyncLayerEditor();

            var shape = SelectedShape;
            ShapePropsPanel.IsVisible = shape != null;
            if (shape == null)
            {
                BoxPropsGrid.IsVisible = false;
                EllipsePropsGrid.IsVisible = false;
                BoxPropsHeader.IsVisible = false;
                EllipsePropsHeader.IsVisible = false;
                return;
            }

            ShapeNameBox.Text = shape.Name;
            ShapeFillBox.Text = shape.Fill;
            ShapeStrokeBox.Text = shape.Stroke;
            ShapeThicknessBox.Text = shape.StrokeThickness.ToString("0.##", CultureInfo.InvariantCulture);

            BoxPropsGrid.IsVisible = shape is BoxShape;
            BoxPropsHeader.IsVisible = shape is BoxShape;
            PyramidPropsGrid.IsVisible = shape is PyramidShape;
            PyramidPropsHeader.IsVisible = shape is PyramidShape;
            LinePropsGrid.IsVisible = shape is LineShape;
            LinePropsHeader.IsVisible = shape is LineShape;
            WallPropsGrid.IsVisible = shape is WallShape;
            WallPropsHeader.IsVisible = shape is WallShape;
            ArcPropsGrid.IsVisible = shape is ArcShape;
            ArcPropsHeader.IsVisible = shape is ArcShape;
            EllipsePropsGrid.IsVisible = shape is EllipseShape;
            EllipsePropsHeader.IsVisible = shape is EllipseShape;

            if (shape is BoxShape box)
            {
                BoxXBox.Text = box.Origin.X.ToString("0.##", CultureInfo.InvariantCulture);
                BoxYBox.Text = box.Origin.Y.ToString("0.##", CultureInfo.InvariantCulture);
                BoxWBox.Text = box.Width.ToString("0.##", CultureInfo.InvariantCulture);
                BoxDBox.Text = box.Depth.ToString("0.##", CultureInfo.InvariantCulture);
                BoxHBox.Text = box.Height.ToString("0.##", CultureInfo.InvariantCulture);
            }

            if (shape is PyramidShape pyramid)
            {
                PyrXBox.Text = pyramid.Origin.X.ToString("0.##", CultureInfo.InvariantCulture);
                PyrYBox.Text = pyramid.Origin.Y.ToString("0.##", CultureInfo.InvariantCulture);
                PyrWBox.Text = pyramid.Width.ToString("0.##", CultureInfo.InvariantCulture);
                PyrDBox.Text = pyramid.Depth.ToString("0.##", CultureInfo.InvariantCulture);
                PyrHBox.Text = pyramid.Height.ToString("0.##", CultureInfo.InvariantCulture);
            }

            if (shape is LineShape line)
            {
                var a = line.Points.Count > 0 ? line.Points[0] : new GridPoint(0, 0);
                var b = line.Points.Count > 1 ? line.Points[1] : a;
                LineAxBox.Text = a.X.ToString("0.###", CultureInfo.InvariantCulture);
                LineAyBox.Text = a.Y.ToString("0.###", CultureInfo.InvariantCulture);
                LineBxBox.Text = b.X.ToString("0.###", CultureInfo.InvariantCulture);
                LineByBox.Text = b.Y.ToString("0.###", CultureInfo.InvariantCulture);
            }

            if (shape is WallShape wall)
            {
                WallAxBox.Text = wall.A.X.ToString("0.##", CultureInfo.InvariantCulture);
                WallAyBox.Text = wall.A.Y.ToString("0.##", CultureInfo.InvariantCulture);
                WallBxBox.Text = wall.B.X.ToString("0.##", CultureInfo.InvariantCulture);
                WallByBox.Text = wall.B.Y.ToString("0.##", CultureInfo.InvariantCulture);
                WallBaseBox.Text = wall.Base.ToString("0.##", CultureInfo.InvariantCulture);
                WallHBox.Text = wall.Height.ToString("0.##", CultureInfo.InvariantCulture);
            }

            if (shape is ArcShape arc)
            {
                ArcCxBox.Text = arc.Center.X.ToString("0.##", CultureInfo.InvariantCulture);
                ArcCyBox.Text = arc.Center.Y.ToString("0.##", CultureInfo.InvariantCulture);
                ArcOuterBox.Text = arc.OuterRadius.ToString("0.##", CultureInfo.InvariantCulture);
                ArcInnerBox.Text = arc.InnerRadius.ToString("0.##", CultureInfo.InvariantCulture);
                ArcStartBox.Text = arc.StartAngleDeg.ToString("0.#", CultureInfo.InvariantCulture);
                ArcSweepBox.Text = arc.SweepAngleDeg.ToString("0.#", CultureInfo.InvariantCulture);
            }

            if (shape is EllipseShape ellipse)
            {
                EllCxBox.Text = ellipse.Center.X.ToString("0.##", CultureInfo.InvariantCulture);
                EllCyBox.Text = ellipse.Center.Y.ToString("0.##", CultureInfo.InvariantCulture);
                EllRxBox.Text = ellipse.RadiusX.ToString("0.##", CultureInfo.InvariantCulture);
                EllRyBox.Text = ellipse.RadiusY.ToString("0.##", CultureInfo.InvariantCulture);
            }
        }
        finally
        {
            _suppressSelectionEvents = false;
        }
    }

    private void OnAddPolygonClick(object? sender, RoutedEventArgs e) => AddShape(new PolygonShape
    {
        Name = "Полигон",
        Fill = "#42A5F5",
        Stroke = "#1565C0",
        StrokeThickness = 1,
        Points = [new(0.3, 0.3), new(0.7, 0.3), new(0.7, 0.7), new(0.3, 0.7)]
    });

    private void OnAddLineClick(object? sender, RoutedEventArgs e) => AddShape(new LineShape
    {
        Name = "Линия",
        Stroke = "#333333",
        StrokeThickness = 2,
        Points = [new(0.2, 0.2), new(0.8, 0.8)]
    });

    private void OnAddEllipseClick(object? sender, RoutedEventArgs e) => AddShape(new EllipseShape
    {
        Name = "Эллипс",
        Fill = "#66BB6A",
        Stroke = "#2E7D32",
        StrokeThickness = 1,
        Center = GridPoint.Center,
        RadiusX = 0.2,
        RadiusY = 0.2
    });

    private void OnAddBoxClick(object? sender, RoutedEventArgs e) => AddShape(new BoxShape
    {
        Name = "Куб",
        Origin = new GridPoint(0.3, 0.3),
        Width = 0.4,
        Depth = 0.4,
        Height = 0.3,
        Fill = "#FFB74D",
        Stroke = "#E65100",
        StrokeThickness = 1
    });

    private void OnAddPyramidClick(object? sender, RoutedEventArgs e) => AddShape(new PyramidShape
    {
        Name = "Пирамида",
        Origin = new GridPoint(0.3, 0.3),
        Width = 0.4,
        Depth = 0.4,
        Height = 0.5,
        Fill = "#9575CD",
        Stroke = "#4527A0",
        StrokeThickness = 1
    });

    private void OnAddWallClick(object? sender, RoutedEventArgs e) => AddShape(new WallShape
    {
        Name = "На стене",
        A = new GridPoint(0.35, 0.78),
        B = new GridPoint(0.65, 0.78),
        Base = 0.1,
        Height = 0.2,
        Fill = "#7FA7C9",
        Stroke = "#4A6B8A",
        StrokeThickness = 1
    });

    private void OnAddArcClick(object? sender, RoutedEventArgs e) => AddShape(new ArcShape
    {
        Name = "Поворот",
        Center = new GridPoint(0, 0),
        OuterRadius = 0.8,
        InnerRadius = 0.3,
        StartAngleDeg = 0,
        SweepAngleDeg = 90,
        Fill = "#4D4D4D",
        Stroke = "#333333",
        StrokeThickness = 1
    });

    private void AddShape(ShapeBase shape)
    {
        var layer = SelectedLayer;
        if (layer == null)
        {
            SetStatus("Сначала выберите слой.");
            return;
        }

        _history.SavePoint();
        _document.AddShape(layer, shape);
        _selectedLayerRef = layer;
        _shapeIndex = layer.Shapes.IndexOf(shape);
        if (shape is LineShape)
            SetStatus("Линия добавлена: тяните оранжевые точки A и B на холсте — угол и длина любые.");
        else if (shape is ArcShape)
            SetStatus("Дуга добавлена: тяните кружки A/B (углы) и кружки на кольце (радиусы).");
        else
            SetStatus($"{KindRu(shape)} добавлен. Тяните его мышью; стрелки — точный сдвиг.");
    }

    private void OnShapeDeleteClick(object? sender, RoutedEventArgs e)
    {
        var layer = SelectedLayer;
        var shape = SelectedShape;
        if (layer == null || shape == null) return;

        _history.SavePoint();
        _document.RemoveShape(layer, shape);
        ClearSelection();
        SetStatus($"{KindRu(shape)} удалён.");
    }

    private void OnShapeUpClick(object? sender, RoutedEventArgs e)
    {
        var layer = SelectedLayer;
        var shape = SelectedShape;
        if (layer == null || shape == null) return;

        var index = layer.Shapes.IndexOf(shape);
        if (index == layer.Shapes.Count - 1)
        {
            SetStatus("Примитив уже верхний в слое.");
            return;
        }

        _history.SavePoint();

        // Сначала переносим выделение на новую позицию: MoveShapeUp поднимает
        // Changed, RefreshAll перестраивает список и выбирает элемент по _shapeIndex.
        // Если обновить индекс после вызова, список успевает выделить соседний примитив.
        _shapeIndex = index + 1;
        _document.MoveShapeUp(layer, shape);
        _shapeIndex = layer.Shapes.IndexOf(shape);
        SetStatus($"«{shape.Name}»: позиция {_shapeIndex + 1} из {layer.Shapes.Count}.");
    }

    private void OnShapeDownClick(object? sender, RoutedEventArgs e)
    {
        var layer = SelectedLayer;
        var shape = SelectedShape;
        if (layer == null || shape == null) return;

        if (layer.Shapes.IndexOf(shape) == 0)
        {
            SetStatus("Примитив уже нижний в слое.");
            return;
        }

        _history.SavePoint();

        // Аналогично «▲ выше»: выделение переезжает вместе с примитивом.
        _shapeIndex = layer.Shapes.IndexOf(shape) - 1;
        _document.MoveShapeDown(layer, shape);
        _shapeIndex = layer.Shapes.IndexOf(shape);
        SetStatus($"«{shape.Name}»: позиция {_shapeIndex + 1} из {layer.Shapes.Count}.");
    }

    private void OnShapeApplyClick(object? sender, RoutedEventArgs e)    {
        var layer = SelectedLayer;
        var shape = SelectedShape;
        if (layer == null || shape == null) return;

        _history.SavePoint();

        if (!string.IsNullOrWhiteSpace(ShapeNameBox.Text)) shape.Name = ShapeNameBox.Text.Trim();
        shape.Fill = ShapeFillBox.Text?.Trim() ?? "none";
        shape.Stroke = ShapeStrokeBox.Text?.Trim() ?? "none";
        if (double.TryParse(ShapeThicknessBox.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out var thickness))
            shape.StrokeThickness = Math.Max(0, thickness);

        if (shape is BoxShape box)
        {
            box.Origin = new GridPoint(ParseOr(BoxXBox.Text, box.Origin.X), ParseOr(BoxYBox.Text, box.Origin.Y));
            box.Width = ParseOr(BoxWBox.Text, box.Width);
            box.Depth = ParseOr(BoxDBox.Text, box.Depth);
            box.Height = ParseOr(BoxHBox.Text, box.Height);
        }

        if (shape is PyramidShape pyramid)
        {
            pyramid.Origin = new GridPoint(ParseOr(PyrXBox.Text, pyramid.Origin.X), ParseOr(PyrYBox.Text, pyramid.Origin.Y));
            pyramid.Width = ParseOr(PyrWBox.Text, pyramid.Width);
            pyramid.Depth = ParseOr(PyrDBox.Text, pyramid.Depth);
            pyramid.Height = ParseOr(PyrHBox.Text, pyramid.Height);
        }

        if (shape is LineShape line)
        {
            var a = line.Points.Count > 0 ? line.Points[0] : new GridPoint(0, 0);
            var b = line.Points.Count > 1 ? line.Points[1] : a;
            var nextA = new GridPoint(ParseOr(LineAxBox.Text, a.X), ParseOr(LineAyBox.Text, a.Y));
            var nextB = new GridPoint(ParseOr(LineBxBox.Text, b.X), ParseOr(LineByBox.Text, b.Y));

            if (line.Points.Count >= 2)
            {
                line.Points[0] = nextA;
                line.Points[1] = nextB;
            }
            else
            {
                line.Points = [nextA, nextB];
            }
        }

        if (shape is WallShape wall)
        {
            wall.A = new GridPoint(ParseOr(WallAxBox.Text, wall.A.X), ParseOr(WallAyBox.Text, wall.A.Y));
            wall.B = new GridPoint(ParseOr(WallBxBox.Text, wall.B.X), ParseOr(WallByBox.Text, wall.B.Y));
            wall.Base = Math.Max(0, ParseOr(WallBaseBox.Text, wall.Base));
            wall.Height = Math.Max(0, ParseOr(WallHBox.Text, wall.Height));
        }

        if (shape is ArcShape arc)
        {
            arc.Center = new GridPoint(ParseOr(ArcCxBox.Text, arc.Center.X), ParseOr(ArcCyBox.Text, arc.Center.Y));
            arc.OuterRadius = Math.Max(0.01, ParseOr(ArcOuterBox.Text, arc.OuterRadius));
            arc.InnerRadius = Math.Max(0, ParseOr(ArcInnerBox.Text, arc.InnerRadius));
            arc.StartAngleDeg = ParseOr(ArcStartBox.Text, arc.StartAngleDeg);
            arc.SweepAngleDeg = ParseOr(ArcSweepBox.Text, arc.SweepAngleDeg);
        }

        if (shape is EllipseShape ellipse)
        {
            ellipse.Center = new GridPoint(ParseOr(EllCxBox.Text, ellipse.Center.X), ParseOr(EllCyBox.Text, ellipse.Center.Y));
            ellipse.RadiusX = ParseOr(EllRxBox.Text, ellipse.RadiusX);
            ellipse.RadiusY = ParseOr(EllRyBox.Text, ellipse.RadiusY);
        }

        _document.NotifyChanged();
        SetStatus("Свойства примитива применены.");
    }

    /// <summary>Русское название типа примитива (Kind используется в JSON и не переводится).</summary>
    private static string KindRu(ShapeBase shape) => shape switch
    {
        PolygonShape => "Полигон",
        LineShape => "Линия",
        EllipseShape => "Эллипс",
        BoxShape => "Куб",
        PyramidShape => "Пирамида",
        WallShape => "На стене",
        ArcShape => "Дуга",
        _ => shape.Kind
    };

    // ===== Палитра цветов =====

    /// <summary>Базовая палитра: бел/черн + основные цвета.</summary>
    private static readonly string[] PaletteColors =
    {
        "#FFFFFF", "#212121", "#E53935", "#FB8C00", "#FDD835", "#43A047",
        "#1E88E5", "#8E24AA", "#8D6E63", "#90A4AE", "#F06292", "#26C6DA"
    };

    private void BuildPalette(WrapPanel container, bool isFill)
    {
        container.Children.Clear();

        // кнопка «прозрачный»
        AddPaletteButton(container, "none", isFill, "✕", new SolidColorBrush(Color.FromArgb(30, 128, 128, 128)));

        foreach (var hex in PaletteColors)
            AddPaletteButton(container, hex, isFill, null, BrushFromHex(hex, Brushes.Gray)!);
    }

    private void AddPaletteButton(WrapPanel container, string hex, bool isFill, string? content, IBrush background)
    {
        var button = new Button
        {
            Width = 26,
            Height = 26,
            Margin = new Thickness(0, 0, 3, 3),
            Background = background,
            BorderThickness = new Thickness(1),
            BorderBrush = Brushes.DimGray,
            Content = content,
            FontSize = 12
        };
        button.Click += (_, _) => ApplyPaletteColor(hex, isFill);
        ToolTip.SetTip(button, hex == "none" ? "Прозрачный (none)" : hex);
        container.Children.Add(button);
    }

    /// <summary>Поворот выделенного примитива на 90° по часовой (кнопка или клавиша R).</summary>
    private void OnShapeRotateClick(object? sender, RoutedEventArgs e) => RotateSelected();

    private void RotateSelected()
    {
        var layer = SelectedLayer;
        var shape = SelectedShape;
        if (layer == null || shape == null)
        {
            SetStatus("Выберите примитив — поворот применяется к нему.");
            return;
        }

        _history.SavePoint();
        IsoTiles.Core.Spatial.ShapeOps.Rotate90(shape);
        _document.NotifyChanged();
        SetStatus($"{KindRu(shape)} повёрнут на 90°.");
    }

    /// <summary>Клик по цвету палитры: сразу применяем к выделенному примитиву.</summary>
    private void ApplyPaletteColor(string hex, bool isFill)
    {
        var layer = SelectedLayer;
        var shape = SelectedShape;
        if (layer == null || shape == null)
        {
            SetStatus("Выберите примитив на холсте или в списке справа.");
            return;
        }

        _history.SavePoint();
        if (isFill) shape.Fill = hex;
        else shape.Stroke = hex;

        _document.NotifyChanged();
        SetStatus($"{KindRu(shape)}: {(isFill ? "заливка" : "контур")} = {hex}");
    }

    private static double ParseOr(string? text, double fallback)
    {
        if (string.IsNullOrWhiteSpace(text)) return fallback;

        // принимаем и точку, и запятую (русская раскладка)
        var normalized = text.Trim().Replace(',', '.');
        return double.TryParse(normalized, NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
            ? value
            : fallback;
    }
}
