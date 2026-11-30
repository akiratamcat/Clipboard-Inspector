using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using ClipboardInspector.App.Services;
using ClipboardInspector.App.ViewModels;
using ClipboardInspector.App.Views;
using ClipboardInspector.Core.Analysis;

namespace ClipboardInspector.App;

/// <summary>The Avalonia application.</summary>
public sealed class App : Application
{
    /// <inheritdoc/>
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    /// <inheritdoc/>
    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var window = new MainWindow();
            window.DataContext = new MainWindowViewModel(
                ClipboardReaderFactory.Create(window),
                new AvaloniaUserInteraction(window),
                AnalyzerRegistry.CreateDefault());
            desktop.MainWindow = window;
        }

        base.OnFrameworkInitializationCompleted();
    }
}
