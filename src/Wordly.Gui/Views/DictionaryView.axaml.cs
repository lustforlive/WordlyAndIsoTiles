using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Wordly.Gui.ViewModels;

namespace Wordly.Gui.Views;

/// <summary>Раздел «Словарь»: поиск, список слов, карточка деталей.</summary>
public partial class DictionaryView : UserControl
{
    public DictionaryView()
    {
        InitializeComponent();

        // Фокус в поле поиска по запросу ViewModel (меню «Словарь → Найти слово»)
        DataContextChanged += (_, _) =>
        {
            if (DataContext is DictionaryViewModel vm)
                vm.SearchFocusRequested += () => SearchBox.Focus();
        };

        // Enter в поле поиска запускает поиск
        SearchBox.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter &&
                DataContext is DictionaryViewModel { SearchCommand: { } search } &&
                search.CanExecute(null))
            {
                search.Execute(null);
                e.Handled = true;
            }
        };
    }
}
