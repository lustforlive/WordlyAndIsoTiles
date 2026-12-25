using System.ComponentModel;

namespace Wordly.Gui;

/// <summary>Индекс вкладки главного окна.</summary>
public enum TabKind
{
    Dictionary,
    Flashcards,
    Stats,
    Settings,
    Help
}

/// <summary>
/// Общий источник текста статусбара: любой ViewModel пишет сюда,
/// окно показывает. Одиночка, чтобы не тянуть события через окна.
/// </summary>
public class StatusService : INotifyPropertyChanged
{
    public static StatusService Instance { get; } = new();

    private string _status = "Готово";

    public string Status
    {
        get => _status;
        set
        {
            if (_status == value) return;
            _status = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Status)));
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
}
