using Avalonia.Controls;
using IsoTiles.Core.Samples;

namespace IsoTiles.Gui;

/// <summary>Меню «Примеры» строится из общего каталога, чтобы GUI и CLI не расходились.</summary>
public partial class MainWindow
{
    private void BuildSamplesMenu()
    {
        SamplesMenu.Items.Clear();

        foreach (var group in SampleCatalog.All.GroupBy(x => x.Category))
        {
            var categoryItem = new MenuItem { Header = group.Key };

            foreach (var sample in group)
            {
                var item = new MenuItem { Header = sample.Title };
                item.Click += (_, _) =>
                {
                    ReplaceDocument(sample.Create());
                    SetStatus($"Пример: {sample.Title}");
                };
                categoryItem.Items.Add(item);
            }

            SamplesMenu.Items.Add(categoryItem);
        }
    }
}
