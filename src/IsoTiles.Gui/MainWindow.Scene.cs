using System.Globalization;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using IsoTiles.Core.History;
using IsoTiles.Core.Models;
using IsoTiles.Core.Persistence;
using IsoTiles.Core.Rendering;
using IsoTiles.Core.Samples;

namespace IsoTiles.Gui;

/// <summary>
/// Сцена из нескольких тайлов: жизненный цикл, выбор активного тайла,
/// добавление/дублирование/удаление/поворот/перемещение экземпляров.
/// </summary>
public partial class MainWindow
{
    private SceneDocument? _subscribedScene;
    private readonly List<TileDocument> _subscribedTiles = new();
    private readonly Dictionary<TilePlacement, UndoRedoManager> _tileHistories = new();
    private bool _suppressPlacementEvents;

    private void AttachScene(SceneDocument scene)
    {
        ArgumentNullException.ThrowIfNull(scene);

        DetachScene();

        _scene = scene;
        if (_scene.Placements.Count == 0)
        {
            _scene.Placements.Add(new TilePlacement { Tile = TileDocument.CreateNew("Новый тайл") });
        }

        foreach (var placement in _scene.Placements)
            placement.Tile ??= TileDocument.CreateNew("Новый тайл");

        _scene.Changed += OnSceneChanged;
        _subscribedScene = _scene;

        foreach (var placement in _scene.Placements)
            SubscribeTile(placement.Tile);

        ClearSelection();
        SetActivePlacement(_scene.Placements[0], resetSelection: true);
        RefreshAll();
    }

    private void DetachScene()
    {
        if (_subscribedScene != null)
        {
            _subscribedScene.Changed -= OnSceneChanged;
            _subscribedScene = null;
        }

        foreach (var tile in _subscribedTiles)
            tile.Changed -= OnAnyTileChanged;
        _subscribedTiles.Clear();
        _tileHistories.Clear();
    }

    private void SubscribeTile(TileDocument tile)
    {
        if (_subscribedTiles.Contains(tile)) return;
        tile.Changed += OnAnyTileChanged;
        _subscribedTiles.Add(tile);
    }

    private void UnsubscribeTile(TileDocument tile)
    {
        if (!_subscribedTiles.Remove(tile)) return;
        tile.Changed -= OnAnyTileChanged;
    }

    private void OnSceneChanged(object? sender, EventArgs e) => RefreshAll();

    private void OnAnyTileChanged(object? sender, EventArgs e) => RefreshAll();

    private void SetActivePlacement(TilePlacement placement, bool resetSelection)
    {
        ArgumentNullException.ThrowIfNull(placement);

        _activePlacement = placement;
        _document = placement.Tile;
        if (!_tileHistories.TryGetValue(placement, out var history))
        {
            history = new UndoRedoManager(placement.Tile);
            _tileHistories[placement] = history;
        }
        _history = history;

        if (resetSelection) ClearSelection();
    }

    private TilePlacement AddPlacementAndActivate(TileDocument tile, int gridX, int gridY, int rotation)
    {
        var placement = new TilePlacement
        {
            GridX = gridX,
            GridY = gridY,
            Rotation = rotation,
            Tile = tile
        };

        SubscribeTile(tile);
        _scene.Placements.Add(placement);
        SetActivePlacement(placement, resetSelection: true);
        _scene.NotifyChanged(); // RefreshAll через подписку на Changed
        return placement;
    }

    /// <summary>Ближайшая свободная клетка вокруг указанного тайла (поиск в ширину).</summary>
    private (int X, int Y) FindFreeCellNear(TilePlacement origin)
    {
        var start = (origin.GridX, origin.GridY);
        var queue = new Queue<(int X, int Y)>();
        var visited = new HashSet<(int X, int Y)>();
        queue.Enqueue(start);
        visited.Add(start);

        var directions = new[] { (1, 0), (0, 1), (-1, 0), (0, -1) };
        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            foreach (var (dx, dy) in directions)
            {
                var next = (current.X + dx, current.Y + dy);
                if (!visited.Add(next)) continue;
                if (_scene.IsCellFree(next.Item1, next.Item2))
                    return next;
                queue.Enqueue(next);
            }
        }

        // Недостижимо для конечной сцены, но оставим безопасный запасной вариант.
        return (start.Item1 + 1, start.Item2);
    }

    // ===== Панель и меню сцены =====

    private void RefreshPlacementUi()
    {
        if (PlacementBox == null) return;

        _suppressPlacementEvents = true;
        try
        {
            PlacementBox.Items.Clear();
            for (var i = 0; i < _scene.Placements.Count; i++)
            {
                var p = _scene.Placements[i];
                var tileName = string.IsNullOrWhiteSpace(p.Tile.Name) ? "Тайл" : p.Tile.Name;
                PlacementBox.Items.Add(
                    $"[{i + 1}] {tileName} — клетка ({p.GridX}; {p.GridY}), {p.Rotation}°");
            }

            var activeIndex = _scene.Placements.IndexOf(_activePlacement);
            if (activeIndex >= 0 && activeIndex < PlacementBox.ItemCount)
                PlacementBox.SelectedIndex = activeIndex;

            if (PlacementXBox != null)
                PlacementXBox.Text = _activePlacement.GridX.ToString(CultureInfo.InvariantCulture);
            if (PlacementYBox != null)
                PlacementYBox.Text = _activePlacement.GridY.ToString(CultureInfo.InvariantCulture);
        }
        finally
        {
            _suppressPlacementEvents = false;
        }
    }

    private void OnPlacementSelected(object? sender, SelectionChangedEventArgs e)
    {
        if (_suppressPlacementEvents) return;

        var index = PlacementBox.SelectedIndex;
        if (index < 0 || index >= _scene.Placements.Count) return;

        var placement = _scene.Placements[index];
        if (ReferenceEquals(placement, _activePlacement)) return;

        // Откладываем обновление списков на следующий цикл (как в списке слоёв).
        Dispatcher.UIThread.Post(() =>
        {
            SetActivePlacement(placement, resetSelection: true);
            RefreshAll();
            SetStatus($"Активный тайл: «{placement.Tile.Name}» (клетка {placement.GridX}; {placement.GridY}, {placement.Rotation}°).");
        });
    }

    private void OnPlacementDuplicateClick(object? sender, RoutedEventArgs e)
    {
        var clone = TileSerializer.Clone(_activePlacement.Tile);
        var (x, y) = FindFreeCellNear(_activePlacement);
        var placement = AddPlacementAndActivate(clone, x, y, _activePlacement.Rotation);
        SetStatus($"Копия тайла «{clone.Name}» добавлена в клетку ({placement.GridX}; {placement.GridY}).");
    }

    private void OnPlacementAddEmptyClick(object? sender, RoutedEventArgs e)
    {
        var tile = TileDocument.CreateNew("Новый тайл");
        var (x, y) = FindFreeCellNear(_activePlacement);
        var placement = AddPlacementAndActivate(tile, x, y, 0);
        SetStatus($"Пустой тайл добавлен в клетку ({placement.GridX}; {placement.GridY}). Выберите слой справа и добавляйте примитивы.");
    }

    private void OnPlacementDeleteClick(object? sender, RoutedEventArgs e)
    {
        if (_scene.Placements.Count <= 1)
        {
            SetStatus("В сцене должен остаться хотя бы один тайл.");
            return;
        }

        var index = _scene.Placements.IndexOf(_activePlacement);
        if (index < 0) return;

        var removed = _activePlacement;
        _scene.Placements.RemoveAt(index);
        UnsubscribeTile(removed.Tile);
        _tileHistories.Remove(removed);

        var nextIndex = Math.Min(index, _scene.Placements.Count - 1);
        SetActivePlacement(_scene.Placements[nextIndex], resetSelection: true);
        _scene.NotifyChanged();
        SetStatus($"Тайл «{removed.Tile.Name}» удалён из сцены.");
    }

    private void RotateActivePlacement(int deltaDegrees)
    {
        _activePlacement.Rotation = _activePlacement.Rotation + deltaDegrees;
        _scene.NotifyChanged();
        SetStatus($"Тайл «{_activePlacement.Tile.Name}» повёрнут в сцене: {_activePlacement.Rotation}°.");
    }

    private void OnPlacementRotateLeftClick(object? sender, RoutedEventArgs e) => RotateActivePlacement(-90);
    private void OnPlacementRotateRightClick(object? sender, RoutedEventArgs e) => RotateActivePlacement(90);

    private void OnTileMoveModeToggleClick(object? sender, RoutedEventArgs e)
    {
        var on = TileMoveModeToggle.IsChecked == true;
        _hoverHint = string.Empty;
        CanvasHost.Cursor = Cursor.Default;
        SetStatus(on
            ? "Режим «Двигать тайл»: тяните тайл мышью по холсту — он сдвинется по клеткам сцены."
            : "Режим «Двигать тайл» выключен. Ctrl/⌘ + перетаскивание тоже двигает тайл целиком.");
    }

    private void OnPlacementMoveClick(object? sender, RoutedEventArgs e)
    {
        if (!int.TryParse(PlacementXBox.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var x)
            || !int.TryParse(PlacementYBox.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var y))
        {
            SetStatus("Клетка задаётся целыми числами X и Y.");
            return;
        }

        var occupant = _scene.FindAt(x, y);
        if (occupant != null && !ReferenceEquals(occupant, _activePlacement))
        {
            SetStatus($"Клетка ({x}; {y}) уже занята тайлом «{occupant.Tile.Name}».");
            return;
        }

        if (!_scene.TryMovePlacement(_activePlacement, x, y))
        {
            SetStatus($"Не удалось переместить тайл в клетку ({x}; {y}).");
            return;
        }

        RefreshAll();
        SetStatus($"Тайл «{_activePlacement.Tile.Name}» перемещён в клетку ({x}; {y}).");
    }

    private void AddSampleToScene(SampleTileInfo sample)
    {
        var (x, y) = FindFreeCellNear(_activePlacement);
        var placement = AddPlacementAndActivate(sample.Create(), x, y, 0);
        SetStatus($"Пример «{sample.Title}» добавлен в сцену (клетка {placement.GridX}; {placement.GridY}).");
    }

    /// <summary>Вписать все тайлы сцены в видимую область холста.</summary>
    private void FitSceneToCanvas(bool updateStatus = true)
    {
        _panX = _panY = 0;
        var w = CanvasHost.Bounds.Width;
        var h = CanvasHost.Bounds.Height;
        if (w > 100 && h > 100 && _scene.Placements.Count > 0)
        {
            _zoom = TileRenderer.CalculateFitZoom(_scene, (int)w, (int)h, ExplodeSlider.Value);
            ZoomSlider.Value = _zoom;
        }
        RefreshCanvas();
        if (updateStatus)
            SetStatus($"Сцена вписана в окно: масштаб {_zoom:0.0#}×.");
    }

    private void BuildSceneMenu()
    {
        SceneMenu.Items.Clear();

        var fitScene = new MenuItem { Header = "Вписать сцену в окно" };
        fitScene.Click += (_, _) => FitSceneToCanvas();
        SceneMenu.Items.Add(fitScene);

        SceneMenu.Items.Add(new Separator());

        var duplicate = new MenuItem { Header = "Добавить копию текущего тайла (D)" };
        duplicate.Click += OnPlacementDuplicateClick;
        SceneMenu.Items.Add(duplicate);

        var empty = new MenuItem { Header = "Добавить пустой тайл" };
        empty.Click += OnPlacementAddEmptyClick;
        SceneMenu.Items.Add(empty);

        var addSampleMenu = new MenuItem { Header = "Добавить пример в сцену" };
        foreach (var group in SampleCatalog.All.GroupBy(x => x.Category))
        {
            var categoryItem = new MenuItem { Header = group.Key };
            foreach (var sample in group)
            {
                var item = new MenuItem { Header = sample.Title };
                item.Click += (_, _) => AddSampleToScene(sample);
                categoryItem.Items.Add(item);
            }
            addSampleMenu.Items.Add(categoryItem);
        }
        SceneMenu.Items.Add(addSampleMenu);

        SceneMenu.Items.Add(new Separator());

        var delete = new MenuItem { Header = "Удалить выбранный тайл" };
        delete.Click += OnPlacementDeleteClick;
        SceneMenu.Items.Add(delete);

        var rotateLeft = new MenuItem { Header = "Повернуть тайл в сцене на 90° против часовой" };
        rotateLeft.Click += OnPlacementRotateLeftClick;
        SceneMenu.Items.Add(rotateLeft);

        var rotateRight = new MenuItem { Header = "Повернуть тайл в сцене на 90° по часовой" };
        rotateRight.Click += OnPlacementRotateRightClick;
        SceneMenu.Items.Add(rotateRight);

        SceneMenu.Items.Add(new Separator());

        foreach (var sampleScene in SampleScenes.All)
        {
            var item = new MenuItem { Header = $"Пример сцены: {sampleScene.Title}" };
            item.Click += (_, _) =>
            {
                var scene = sampleScene.Create();
                ReplaceScene(scene);
                SetStatus($"Открыт пример сцены «{scene.Name}»: {scene.Placements.Count} тайлов на одном холсте.");
            };
            SceneMenu.Items.Add(item);
        }
    }
}
