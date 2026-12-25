using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Wordly.Core.Data;

namespace Wordly.Gui.ViewModels;

/// <summary>ViewModel раздела «Статистика»: итоги изучения.</summary>
public partial class StatsViewModel : ObservableObject
{
    private readonly IWordRepository _db;

    [ObservableProperty] private string _totalWordsText = "0";
    [ObservableProperty] private string _learnedWordsText = "0";
    [ObservableProperty] private string _dueTodayText = "0";
    [ObservableProperty] private string _streakDaysText = "0";
    [ObservableProperty] private string _accuracyText = "—";
    [ObservableProperty] private bool _isBusy;

    public StatsViewModel(IWordRepository db) => _db = db;

    /// <summary>Заново читает статистику из базы (вызывается при открытии вкладки).</summary>
    [RelayCommand]
    private async Task LoadAsync()
    {
        IsBusy = true;
        try
        {
            var all = await _db.GetAllWordsAsync();
            var shown = all.Sum(w => w.TimesShown);
            var correct = all.Sum(w => w.TimesCorrect);

            TotalWordsText = (await _db.GetTotalWordsAsync()).ToString();
            LearnedWordsText = (await _db.GetLearnedWordsAsync()).ToString();
            DueTodayText = (await _db.GetDueCountAsync()).ToString();
            StreakDaysText = (await _db.GetStreakDaysAsync()).ToString();
            AccuracyText = shown > 0
                ? $"{100.0 * correct / shown:F0}% ({correct} из {shown})"
                : "—";
        }
        finally
        {
            IsBusy = false;
        }
    }
}
