using System.Globalization;
using Avalonia;
using ClipboardInspector.App.Localization;
using ClipboardInspector.App.Services;
using ClipboardInspector.Core.Analysis;
using ClipboardInspector.Core.Cli;
using ClipboardInspector.Platform.Windows;

namespace ClipboardInspector.App;

/// <summary>Entry point.</summary>
public static class Program
{
    /// <summary>Starts the GUI, or runs the command line mode when arguments are given (FR-23).</summary>
    [STAThread]
    public static int Main(string[] args)
    {
        var options = CommandLineParser.Parse(args);
        if (options.Mode != RunMode.Gui)
        {
            return RunCommandLine(options);
        }

        Strings.Initialize(CultureInfo.CurrentUICulture);
        return BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    /// <summary>Configures Avalonia. Also used by the visual designer.</summary>
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .WithInterFont()
            .LogToTrace();

    private static int RunCommandLine(CommandLineOptions options)
    {
        if (OperatingSystem.IsWindows())
        {
            ConsoleAttacher.AttachToParent();
        }

        return CliRunner.RunAsync(
                options,
                ClipboardReaderFactory.TryCreateNative(),
                AnalyzerRegistry.CreateDefault(),
                Console.Out,
                Console.Error)
            .GetAwaiter()
            .GetResult();
    }
}
