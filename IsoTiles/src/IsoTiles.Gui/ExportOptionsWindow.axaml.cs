using System.Globalization;
using Avalonia.Controls;
using Avalonia.Interactivity;

namespace IsoTiles.Gui;

/// <summary>Выбранные параметры экспорта PNG.</summary>
public sealed record ExportChoice(
    int Width,
    int Height,
    bool FitZoom,
    bool TransparentBackground,
    string Background);

/// <summary>
/// Диалог экспорта: пресеты размера картинки, произвольная ширина/высота
/// и режим фона (прозрачный PNG или заливка выбранным цветом).
/// Возвращает <see cref="ExportChoice"/> через <see cref="Window.ShowDialog{TResult}"/>.
/// </summary>
public partial class ExportOptionsWindow : Window
{
    private static readonly (string Label, int? Width, int? Height)[] Presets =
    [
        ("512 × 512", 512, 512),
        ("1024 × 1024", 1024, 1024),
        ("2048 × 2048", 2048, 2048),
        ("1280 × 720", 1280, 720),
        ("Свой размер", null, null)
    ];

    public ExportChoice? Result { get; private set; }

    public ExportOptionsWindow() : this("#FFFFFF")
    {
    }

    public ExportOptionsWindow(string initialBackground)
    {
        InitializeComponent();

        foreach (var preset in Presets)
            PresetBox.Items.Add(preset.Label);

        PresetBox.SelectedIndex = 1; // 1024 × 1024
        WidthBox.Text = "1024";
        HeightBox.Text = "1024";
        BackgroundBox.Text = string.IsNullOrWhiteSpace(initialBackground)
            || initialBackground.Equals("transparent", StringComparison.OrdinalIgnoreCase)
            ? "#FFFFFF"
            : initialBackground;

        Opened += (_, _) => WidthBox.Focus();
    }

    private void OnPresetChanged(object? sender, SelectionChangedEventArgs e)
    {
        var index = PresetBox.SelectedIndex;
        if (index < 0 || index >= Presets.Length) return;

        var preset = Presets[index];
        if (preset.Width is not int w || preset.Height is not int h) return;

        // TextBox может быть ещё не создан, если событие сработало при загрузке разметки
        if (WidthBox != null) WidthBox.Text = w.ToString(CultureInfo.InvariantCulture);
        if (HeightBox != null) HeightBox.Text = h.ToString(CultureInfo.InvariantCulture);
    }

    private void OnTransparentChanged(object? sender, RoutedEventArgs e)
    {
        if (BackgroundBox != null)
            BackgroundBox.IsEnabled = TransparentBox.IsChecked != true;
    }

    private void OnExportClick(object? sender, RoutedEventArgs e)
    {
        var width = ParseSize(WidthBox.Text, 1024);
        var height = ParseSize(HeightBox.Text, 1024);
        var transparent = TransparentBox.IsChecked == true;
        var background = string.IsNullOrWhiteSpace(BackgroundBox.Text)
            ? "#FFFFFF"
            : BackgroundBox.Text.Trim();

        Result = new ExportChoice(width, height, FitBox.IsChecked == true, transparent, background);
        Close(Result);
    }

    private void OnCancelClick(object? sender, RoutedEventArgs e) => Close(null);

    private static int ParseSize(string? text, int fallback)
    {
        if (!int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value))
            return fallback;
        return Math.Clamp(value, 16, 8192);
    }
}
