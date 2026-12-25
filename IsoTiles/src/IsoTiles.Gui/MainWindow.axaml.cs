using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using IsoTiles.Core.History;
using IsoTiles.Core.Models;
using IsoTiles.Core.Persistence;
using IsoTiles.Core.Projection;
using IsoTiles.Core.Rendering;
using IsoTiles.Core.Samples;
using SkiaSharp;
using RenderOptions = IsoTiles.Core.Rendering.RenderOptions;

namespace IsoTiles.Gui;

/// <summary>
/// Главное окно редактора: слева слои, в центре холст с изометрическим предпросмотром,
/// справа примитивы и их свойства. Логика — в IsoTiles.Core; здесь только отображение.
/// </summary>
public partial class MainWindow : Window
{
    private SceneDocument _scene = null!;
    private TilePlacement _activePlacement = null!;
    private TileDocument _document = null!;
    private UndoRedoManager _history = null!;
    private readonly AppSettingsStore _settings = App.SettingsStore;

    /// <summary>Текущий путь сохранения (тайл или сцена); null — ещё не сохранялось.</summary>
    private string? _currentPath;

    // Вид
    private double _zoom = 1.0;
    private double _panX, _panY;
    private bool _wireframe;

    /// <summary>Разворот ракурса в четверть-оборотах: 0, 1, 2, 3 (= 0/90/180/270°).</summary>
    private int _rotationQuarterTurns;

    // Выделение (по ссылке на слой — не слетает при перемещении; индекс примитива в слое)
    private Layer? _selectedLayerRef;
    private int _shapeIndex = -1;

    // Панорамирование
    private bool _panning;
    private Point _panStart;
    private (double X, double Y) _panOrigin;

    /// <summary>true, пока холст ни разу не подогнал масштаб под окно.</summary>
    private bool _fitPending = true;

    // Перетаскивание примитива мышью
    private bool _dragging;
    private ScreenPoint _dragStartScreen;
    private ShapeGeometry? _dragGeometry;

    // Перетаскивание конца линии (свободный угол и длина)
    private int? _dragLineEndpoint;
    private ScreenPoint _dragEndpointStartScreen;
    private GridPoint _dragEndpointOrigin;

    /// <summary>Ручки дуги на холсте: начало/конец по углу и внешний/внутренний радиус.</summary>
    private enum ArcHandle { Start, End, Outer, Inner }

    // Перетаскивание ручки дуги
    private ArcHandle? _dragArcHandle;
    private GridPoint _dragArcCenter;

    /// <summary>Подсказка о наведённой ручке — дописывается в статусбар.</summary>
    private string _hoverHint = string.Empty;

    private HelpWindow? _helpWindow;

    public MainWindow()
    {
        InitializeComponent();

        AttachScene(SceneDocument.FromTile(SampleTiles.CreateHouse()));

        // применяем сохранённое состояние
        ApplyThemeFromSettings();
        RestoreViewFromSettings();
        OpenTileFromSettings();

        AttachHotkeys();
        BuildSamplesMenu();
        BuildSceneMenu();
        Closed += (_, _) => SaveViewState(); // состояние приложения переживает перезапуск

        // палитры цветов для заливки и контура
        BuildPalette(FillPalette, isFill: true);
        BuildPalette(StrokePalette, isFill: false);

        RefreshAll();
    }

    // ===== Документ и файлы =====

    private void OpenTileFromSettings()
    {
        var last = _settings.Settings.LastTilePath;
        if (string.IsNullOrWhiteSpace(last) || !File.Exists(last)) return;
        try
        {
            var scene = SceneSerializer.LoadAny(last);
            AttachScene(scene);
            _currentPath = last;
            Title = $"IsoTiles — {Path.GetFileName(last)}";
            SetStatus($"Открыт {last}");
        }
        catch (Exception ex)
        {
            SetStatus($"Не удалось открыть последний тайл: {ex.Message}");
        }
    }

    private void OnNewClick(object? sender, RoutedEventArgs e) => NewTile();

    private void NewTile()
    {
        _currentPath = null;
        AttachScene(SceneDocument.FromTile(TileDocument.CreateNew()));
        _settings.Settings.LastTilePath = null;
        _settings.Save();
        Title = "IsoTiles — новый тайл";
        SetStatus("Создан новый тайл.");
    }

    private void ReplaceDocument(TileDocument document)
    {
        _currentPath = null;
        AttachScene(SceneDocument.FromTile(document));
    }

    private void ReplaceScene(SceneDocument scene, string? path = null)
    {
        _currentPath = path;
        AttachScene(scene);
        FitSceneToCanvas(updateStatus: false);
        if (path != null)
        {
            _settings.Settings.LastTilePath = path;
            _settings.Save();
            Title = $"IsoTiles — {Path.GetFileName(path)}";
        }
        else
        {
            Title = "IsoTiles — конструктор изометрических тайлов";
        }
    }

    private async void OnOpenClick(object? sender, RoutedEventArgs e) => await OpenTileAsync();

    private async Task OpenTileAsync()
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Открыть тайл или сцену IsoTiles",
            AllowMultiple = false,
            FileTypeFilter =
            [
                new FilePickerFileType("Тайлы и сцены IsoTiles")
                {
                    Patterns = ["*.isotile.json", "*.isoscene.json"]
                },
                new FilePickerFileType("Тайл IsoTiles") { Patterns = ["*.isotile.json"] },
                new FilePickerFileType("Сцена IsoTiles") { Patterns = ["*.isoscene.json"] }
            ]
        });

        if (files.Count == 0) return;

        try
        {
            var path = files[0].Path.LocalPath;
            var scene = SceneSerializer.LoadAny(path);
            ReplaceScene(scene, path);
            SetStatus($"Открыт {path}");
        }
        catch (Exception ex)
        {
            SetStatus($"Ошибка открытия: {ex.Message}");
        }
    }

    private async void OnSaveClick(object? sender, RoutedEventArgs e) => await SaveTileAsync();

    private async Task SaveTileAsync()
    {
        // Сцену из нескольких тайлов (или уже сохранённую как сцену) пишем в *.isoscene.json;
        // одиночный обычный тайл — в прежний *.isotile.json.
        var saveAsScene = !_scene.IsPlainSingleTile
                          || _currentPath?.EndsWith(SceneSerializer.FileExtension, StringComparison.OrdinalIgnoreCase) == true;

        var path = _currentPath;
        if (path != null)
        {
            var pathIsScene = path.EndsWith(SceneSerializer.FileExtension, StringComparison.OrdinalIgnoreCase);
            var pathIsTile = path.EndsWith(TileSerializer.FileExtension, StringComparison.OrdinalIgnoreCase);
            if ((saveAsScene && pathIsTile) || (!saveAsScene && pathIsScene))
                path = null; // формат сменился — попросим новый файл, не перезаписывая старый
        }

        if (string.IsNullOrWhiteSpace(path))
        {
            var suggested = saveAsScene
                ? $"{_scene.Name}{SceneSerializer.FileExtension}"
                : $"{_document.Name}{TileSerializer.FileExtension}";
            var types = saveAsScene
                ? new[] { new FilePickerFileType("Сцена IsoTiles") { Patterns = ["*.isoscene.json"] } }
                : new[] { new FilePickerFileType("Тайл IsoTiles") { Patterns = ["*.isotile.json"] } };

            var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = saveAsScene ? "Сохранить сцену IsoTiles" : "Сохранить тайл IsoTiles",
                SuggestedFileName = suggested,
                FileTypeChoices = types
            });
            if (file == null) return;
            path = file.Path.LocalPath;
        }

        if (saveAsScene)
            SceneSerializer.Save(_scene, path);
        else
            TileSerializer.Save(_document, path);

        _currentPath = path;
        _settings.Settings.LastTilePath = path;
        _settings.Save();
        Title = $"IsoTiles — {Path.GetFileName(path)}";
        SetStatus($"Сохранено: {path}");
    }

    private async void OnExportClick(object? sender, RoutedEventArgs e) => await ExportPngAsync();

    private async Task ExportPngAsync()
    {
        var initialBackground = _scene.Background;
        var dialog = new ExportOptionsWindow(initialBackground);
        var choice = await dialog.ShowDialog<ExportChoice?>(this);
        if (choice == null) return;

        var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = _scene.IsPlainSingleTile ? "Экспорт тайла в PNG" : "Экспорт сцены в PNG",
            SuggestedFileName = $"{(_scene.IsPlainSingleTile ? _document.Name : _scene.Name)}.png",
            FileTypeChoices = [new FilePickerFileType("PNG-изображение") { Patterns = ["*.png"] }]
        });
        if (file == null) return;

        var options = ViewRenderOptions(choice.Width, choice.Height);
        options.Zoom = choice.FitZoom
            ? TileRenderer.CalculateFitZoom(_scene, choice.Width, choice.Height, ExplodeSlider.Value)
            : _zoom;
        if (choice.FitZoom)
        {
            // авто-подгонка центрирует сцену в кадре — панорама холста не должна её сдвигать
            options.OffsetX = 0;
            options.OffsetY = 0;
        }
        options.Rotation = _rotationQuarterTurns * 90;
        options.Background = choice.TransparentBackground ? "transparent" : choice.Background;

        var png = TileRenderer.RenderToPng(_scene, options);
        await using var stream = await file.OpenWriteAsync();
        await stream.WriteAsync(png);
        var backgroundText = choice.TransparentBackground ? "прозрачный фон" : $"фон {choice.Background}";
        SetStatus($"Экспортирован PNG {choice.Width}×{choice.Height} ({backgroundText}, {png.Length:N0} байт) → {file.Path.LocalPath}");
    }

    private async void OnCopyPngClick(object? sender, RoutedEventArgs e)
    {
        // В Avalonia 12 clipboard API изменился; надёжный путь — экспорт в файл (Ctrl+E)
        await ExportPngAsync();
    }

    private void OnExitClick(object? sender, RoutedEventArgs e) => Close();

    // ===== Вид / режимы =====

    private RenderOptions ViewRenderOptions(int width, int height) => new()
    {
        PixelWidth = width,
        PixelHeight = height,
        Zoom = _zoom,
        OffsetX = _panX,
        OffsetY = _panY,
        Background = _scene.Background,
        ShowGrid = GridCheck.IsChecked == true,
        Wireframe = _wireframe,
        Explode = ExplodeSlider.Value,
        Rotation = _rotationQuarterTurns * 90
    };

    private void RestoreViewFromSettings()
    {
        var s = _settings.Settings;
        _zoom = Math.Clamp(s.Zoom, 0.1, 16);
        _wireframe = false; // каркас — сеансовый режим, не сохраняем
        _rotationQuarterTurns = IsoProjection.DegreesToQuarterTurns(s.ViewRotation);
        GridCheck.IsChecked = s.ShowGrid;
        WireframeCheck.IsChecked = false;
        ExplodeSlider.Value = Math.Clamp(s.Explode, 0, 1);
        ZoomSlider.Value = _zoom;
        Width = s.WindowWidth;
        Height = s.WindowHeight;
        UpdateRotationUi();
    }

    private void SaveViewState()
    {
        var s = _settings.Settings;
        s.Zoom = _zoom;
        s.ShowGrid = GridCheck.IsChecked == true;
        s.Explode = ExplodeSlider.Value;
        s.ViewRotation = _rotationQuarterTurns * 90;
        s.WindowWidth = Width;
        s.WindowHeight = Height;
        _settings.Save();
    }

    private void OnToggleGridClick(object? sender, RoutedEventArgs e) =>
        GridCheck.IsChecked = GridCheck.IsChecked != true;

    private void OnToggleWireframeClick(object? sender, RoutedEventArgs e) =>
        WireframeCheck.IsChecked = WireframeCheck.IsChecked != true;

    private void OnGridCheckChanged(object? sender, RoutedEventArgs e) => RefreshCanvas();

    private void OnWireframeCheckChanged(object? sender, RoutedEventArgs e)
    {
        _wireframe = WireframeCheck.IsChecked == true;
        RefreshCanvas();
    }

    private void OnExplodeSliderChanged(object? sender, RoutedEventArgs e) => RefreshCanvas();

    private void OnZoomSliderChanged(object? sender, RoutedEventArgs e)
    {
        _zoom = ZoomSlider.Value;
        RefreshCanvas();
    }

    private void OnZoomInClick(object? sender, RoutedEventArgs e) => ApplyZoom(_zoom * 1.2);
    private void OnZoomOutClick(object? sender, RoutedEventArgs e) => ApplyZoom(_zoom / 1.2);
    private void OnResetViewClick(object? sender, RoutedEventArgs e)
    {
        _zoom = 1;
        _panX = _panY = 0;
        _rotationQuarterTurns = 0;
        ZoomSlider.Value = 1;
        UpdateRotationUi();
        RefreshCanvas();
    }

    private void ApplyZoom(double zoom)
    {
        _zoom = Math.Clamp(zoom, 0.1, 16);
        ZoomSlider.Value = _zoom;
        RefreshCanvas();
    }

    // ===== Разворот ракурса =====

    private void OnRotateViewClick(object? sender, RoutedEventArgs e) => RotateView(_rotationQuarterTurns + 1);

    private void OnRotateView0Click(object? sender, RoutedEventArgs e) => RotateView(0);
    private void OnRotateView90Click(object? sender, RoutedEventArgs e) => RotateView(1);
    private void OnRotateView180Click(object? sender, RoutedEventArgs e) => RotateView(2);
    private void OnRotateView270Click(object? sender, RoutedEventArgs e) => RotateView(3);

    private void RotateView(int quarterTurns)
    {
        _rotationQuarterTurns = ((quarterTurns % 4) + 4) % 4;
        UpdateRotationUi();
        RefreshCanvas();
        SetStatus($"Ракурс: {_rotationQuarterTurns * 90}°.");
    }

    private void UpdateRotationUi()
    {
        var degrees = _rotationQuarterTurns * 90;
        if (RotateViewButton != null)
            RotateViewButton.Content = $"↻ Развернуть вид: {degrees}° (T)";
    }

    private void OnThemeSystemClick(object? sender, RoutedEventArgs e) => SwitchTheme("system");
    private void OnThemeLightClick(object? sender, RoutedEventArgs e) => SwitchTheme("light");
    private void OnThemeDarkClick(object? sender, RoutedEventArgs e) => SwitchTheme("dark");

    private void SwitchTheme(string theme)
    {
        _settings.Settings.Theme = theme;
        _settings.Save();
        ((App)Application.Current!).ApplyTheme();
        var поРусски = theme switch
        {
            "light" => "светлая",
            "dark" => "тёмная",
            _ => "системная"
        };
        SetStatus($"Тема: {поРусски}");
    }

    private void ApplyThemeFromSettings() => ((App)Application.Current!).ApplyTheme();

    // ===== Справка =====

    private void OnHelpClick(object? sender, RoutedEventArgs e) => ShowHelp();
    private void OnHelpCliClick(object? sender, RoutedEventArgs e) => ShowHelp();

    private void ShowHelp()
    {
        if (_helpWindow == null)
        {
            _helpWindow = new HelpWindow();
            _helpWindow.Closed += (_, _) => _helpWindow = null;
        }
        _helpWindow.Show();
        _helpWindow.Activate();
    }
}
