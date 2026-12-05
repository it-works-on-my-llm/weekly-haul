using Avalonia;
using PullList.Data;
using PullList.Import;

namespace PullList.App;

internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        // Used by CI to prove the published AOT app works; not a user feature.
        if (args.Contains("--self-check", StringComparer.Ordinal))
        {
            // Shipped files first, so "self-check passed" stays the last line.
            return PublisherConfigs.CheckShipped(Console.Out) && LabelRules.CheckShipped(Console.Out) && SelfCheck.Run(Console.Out) ? 0 : 1;
        }

        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
        return 0;
    }

    /// <summary>Builds the app. The XAML previewer and tests use this too.</summary>
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .LogToTrace();
}
