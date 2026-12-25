using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using IsoTiles.Core.Models;

namespace IsoTiles.Gui;

/// <summary>
/// Горячие клавиши редактора (требование курса: клавиша F1 — справка).
/// На macOS работают и Ctrl-сочетания, и ⌘ (Cmd): перехват идёт на туннелировании,
/// то есть раньше текстовых полей, которые иначе «съедают» Ctrl+Z и стрелки.
/// </summary>
public partial class MainWindow
{
    private void AttachHotkeys()
    {
        // Туннелирование (сверху вниз): окно получает клавишу раньше TextBox/ListBox
        AddHandler(KeyDownEvent, OnPreviewKeyDown, RoutingStrategies.Tunnel);
    }

    private void OnPreviewKeyDown(object? sender, KeyEventArgs e)
    {
        var cmdOrCtrl = e.KeyModifiers.HasFlag(KeyModifiers.Control)
                        || e.KeyModifiers.HasFlag(KeyModifiers.Meta); // ⌘ на macOS

        var inTextBox = FocusIn<TextBox>();
        var inListBox = FocusIn<ListBox>();

        // ===== Сочетания с Ctrl/⌘ и F1 — работают всегда =====
        if (cmdOrCtrl)
        {
            switch (e.Key)
            {
                case Key.N: NewTile(); e.Handled = true; return;
                case Key.O: _ = OpenTileAsync(); e.Handled = true; return;
                case Key.S: _ = SaveTileAsync(); e.Handled = true; return;
                case Key.E: _ = ExportPngAsync(); e.Handled = true; return;
                case Key.Z:
                    if (_history.Undo()) SetStatus("Отменено.");
                    else SetStatus("Нечего отменять.");
                    e.Handled = true;
                    return;
                case Key.Y:
                    if (_history.Redo()) SetStatus("Повторено.");
                    else SetStatus("Нечего повторять.");
                    e.Handled = true;
                    return;
            }
        }

        if (e.Key == Key.F1)
        {
            ShowHelp();
            e.Handled = true;
            return;
        }

        // ===== Одиночные клавиши — только когда фокус не в текстовом поле =====
        if (inTextBox) return;

        switch (e.Key)
        {
            case Key.Delete:
                OnShapeDeleteClick(this, new RoutedEventArgs());
                e.Handled = true;
                return;

            case Key.R:
                RotateSelected();
                e.Handled = true;
                return;

            case Key.D:
                // продублировать активный тайл в соседнюю свободную клетку сцены
                OnPlacementDuplicateClick(this, new RoutedEventArgs());
                e.Handled = true;
                return;

            case Key.T:
                // разворот ракурса; Shift+T — в обратную сторону
                RotateView(_rotationQuarterTurns + (e.KeyModifiers.HasFlag(KeyModifiers.Shift) ? -1 : 1));
                e.Handled = true;
                return;

            case Key.G:
                GridCheck.IsChecked = GridCheck.IsChecked != true;
                e.Handled = true;
                return;

            case Key.OemPlus or Key.Add:
                ApplyZoom(_zoom * 1.2);
                e.Handled = true;
                return;

            case Key.OemMinus or Key.Subtract:
                ApplyZoom(_zoom / 1.2);
                e.Handled = true;
                return;

            case Key.PageUp when SelectedLayer != null && !inListBox:
                OnLayerUpClick(this, new RoutedEventArgs());
                e.Handled = true;
                return;

            case Key.PageDown when SelectedLayer != null && !inListBox:
                OnLayerDownClick(this, new RoutedEventArgs());
                e.Handled = true;
                return;

            case Key.Up or Key.Down or Key.Left or Key.Right:
                // стрелки отдаём спискам для навигации; если выделен примитив — сдвигаем его
                if (SelectedShape != null && !inListBox)
                {
                    NudgeSelected(e.Key, e.KeyModifiers.HasFlag(KeyModifiers.Shift));
                    e.Handled = true;
                }
                return;
        }
    }

    /// <summary>Находится ли клавиатурный фокус в текстовом поле.</summary>
    private bool FocusIn<T>() where T : class
    {
        var focused = TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement();
        // TemplatedParent — потому что фокус часто стоит на внутреннем элементе контрола
        return focused is T
            || (focused as Avalonia.Controls.Control)?.TemplatedParent is T;
    }

    /// <summary>
    /// Сдвиг выделенного примитива стрелками: 0.01 единицы сетки (Shift — 0.05).
    /// </summary>
    private void NudgeSelected(Key key, bool fast)
    {
        var layer = SelectedLayer;
        var shape = SelectedShape;
        if (layer == null || shape == null) return;

        var step = fast ? 0.05 : 0.01;
        var dx = key switch { Key.Right => step, Key.Left => -step, _ => 0 };
        var dy = key switch { Key.Down => step, Key.Up => -step, _ => 0 };

        _history.SavePoint();

        switch (shape)
        {
            case BoxShape box:
                box.Origin = new GridPoint(box.Origin.X + dx, box.Origin.Y + dy);
                break;
            case EllipseShape ellipse:
                ellipse.Center = new GridPoint(ellipse.Center.X + dx, ellipse.Center.Y + dy);
                break;
            case PolygonShape polygon:
                for (var i = 0; i < polygon.Points.Count; i++)
                    polygon.Points[i] = new GridPoint(polygon.Points[i].X + dx, polygon.Points[i].Y + dy);
                break;
            case LineShape line:
                for (var i = 0; i < line.Points.Count; i++)
                    line.Points[i] = new GridPoint(line.Points[i].X + dx, line.Points[i].Y + dy);
                break;
        }

        _document.NotifyChanged();
        SetStatus($"{KindRu(shape)} сдвинут на ({dx:+0.##;-0.##}; {dy:+0.##;-0.##}).");
    }
}
