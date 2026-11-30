using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.LogicalTree;
using PullList.App.ViewModels;

namespace PullList.App.Tests;

public sealed class MainWindowTests
{
    [AvaloniaFact]
    public void Shown_window_binds_title_and_welcome_text()
    {
        var viewModel = new MainWindowViewModel();
        var window = new MainWindow { DataContext = viewModel };

        window.Show();
        try
        {
            Assert.Equal(AppInfo.DisplayName, window.Title);
            var textBlocks = window.GetLogicalDescendants().OfType<TextBlock>();
            Assert.Contains(textBlocks, t => t.Text == viewModel.Welcome);
        }
        finally
        {
            window.Close();
        }
    }
}
