using Avalonia;
using Avalonia.Headless;
using PullList.App.Tests;

[assembly: AvaloniaTestApplication(typeof(TestAppBuilder))]

namespace PullList.App.Tests;

/// <summary>Starts the app on Avalonia's headless platform for UI tests.</summary>
public static class TestAppBuilder
{
    /// <summary>Called by the headless test runner.</summary>
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>().UseHeadless(new AvaloniaHeadlessPlatformOptions());
}
