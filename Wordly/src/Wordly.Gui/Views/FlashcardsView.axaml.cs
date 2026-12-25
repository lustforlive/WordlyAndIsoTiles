using Avalonia.Controls;
using Avalonia.Input;
using Wordly.Gui.ViewModels;

namespace Wordly.Gui.Views;

/// <summary>
/// Раздел «Флешкарты». Enter в поле перевода: на фазе вопроса — проверить,
/// на фазе отзыва — следующая карточка.
/// </summary>
public partial class FlashcardsView : UserControl
{
    public FlashcardsView() => InitializeComponent();

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);

        if (this.FindControl<TextBox>("AnswerBox") is { } box &&
            DataContext is FlashcardsViewModel vm)
        {
            box.KeyDown += (_, key) =>
            {
                if (key.Key != Key.Enter) return;

                if (vm.Phase == ReviewPhase.Question &&
                    vm.CheckCommand.CanExecute(null))
                {
                    vm.CheckCommand.Execute(null);
                    key.Handled = true;
                }
                else if (vm.Phase == ReviewPhase.Feedback)
                {
                    vm.NextCommand.Execute(null);
                    key.Handled = true;
                }
            };

            // фокус в поле перевода при показе вопроса
            vm.PropertyChanged += (_, args) =>
            {
                if (args.PropertyName == nameof(FlashcardsViewModel.ShowTypingQuestion) &&
                    vm.ShowTypingQuestion)
                    box.Focus();
            };
        }
    }
}
