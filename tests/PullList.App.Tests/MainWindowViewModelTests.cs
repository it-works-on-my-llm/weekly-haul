using PullList.App.ViewModels;

namespace PullList.App.Tests;

public sealed class MainWindowViewModelTests
{
    [Fact]
    public void Title_is_display_name_and_welcome_is_set()
    {
        var viewModel = new MainWindowViewModel();

        Assert.Equal(AppInfo.DisplayName, viewModel.Title);
        Assert.False(string.IsNullOrWhiteSpace(viewModel.Welcome));
    }
}
