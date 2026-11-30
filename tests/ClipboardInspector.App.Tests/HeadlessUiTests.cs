using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using ClipboardInspector.App.Converters;
using ClipboardInspector.App.Tests;
using ClipboardInspector.App.ViewModels;
using ClipboardInspector.App.Views;
using ClipboardInspector.Core.Analysis;

[assembly: AvaloniaTestApplication(typeof(TestAppBuilder))]

namespace ClipboardInspector.App.Tests;

public static class TestAppBuilder
{
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UseSkia()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
}

[Collection(StringsCollection.Name)]
public class HeadlessUiTests
{
    private static async Task<(MainWindow Window, MainWindowViewModel Vm)> ShowAsync()
    {
        var vm = new MainWindowViewModel(new FakeReader(), new FakeUi(), AnalyzerRegistry.CreateDefault());
        var window = new MainWindow { DataContext = vm, Width = 1200, Height = 700 };
        window.Show();
        await vm.RefreshAsync();
        Dispatcher.UIThread.RunJobs();
        return (window, vm);
    }

    private static void SaveScreenshot(Window window, string name)
    {
        Dispatcher.UIThread.RunJobs();
        using var frame = window.CaptureRenderedFrame();
        if (frame is null)
        {
            return;
        }

        var dir = Path.Combine(AppContext.BaseDirectory, "screenshots");
        Directory.CreateDirectory(dir);
        frame.Save(Path.Combine(dir, name));
    }

    [AvaloniaFact]
    public async Task Main_window_shows_formats_and_details()
    {
        var (window, vm) = await ShowAsync();
        Assert.NotNull(window.Icon); // Assets/app.ico is embedded as an Avalonia resource

        var grid = window.FindControl<DataGrid>("FormatGrid")!;
        Assert.Equal(4, grid.ItemsSource!.Cast<object>().Count());
        Assert.Same(vm.Formats[0], grid.SelectedItem);

        var summary = window.FindControl<SelectableTextBlock>("SnapshotSummaryText")!;
        Assert.Contains("notepad", summary.Text, StringComparison.Ordinal);

        var tabs = window.FindControl<TabControl>("DetailTabs")!;
        Assert.True(tabs.IsVisible);

        tabs.SelectedItem = window.FindControl<TabItem>("TextTab");
        Dispatcher.UIThread.RunJobs();
        Assert.Equal("Hello クリップボード", window.FindControl<TextBox>("TextContentBox")!.Text);
        SaveScreenshot(window, "text-tab.png");

        tabs.SelectedItem = window.FindControl<TabItem>("HexTab");
        Dispatcher.UIThread.RunJobs();
        Assert.StartsWith("00000000", window.FindControl<TextBox>("HexBox")!.Text, StringComparison.Ordinal);
        SaveScreenshot(window, "hex-tab.png");

        window.Close();
    }

    [AvaloniaFact]
    public async Task Selecting_png_shows_preview_image()
    {
        var (window, vm) = await ShowAsync();
        vm.SelectedFormat = vm.Formats[1];
        var tabs = window.FindControl<TabControl>("DetailTabs")!;
        tabs.SelectedItem = window.FindControl<TabItem>("PreviewTab");
        Dispatcher.UIThread.RunJobs();

        var image = window.FindControl<Image>("PreviewImage")!;
        Assert.IsType<Bitmap>(image.Source);
        Assert.Equal(1, ((Bitmap)image.Source!).PixelSize.Width);

        tabs.SelectedItem = window.FindControl<TabItem>("AnalysisTab");
        SaveScreenshot(window, "analysis-tab.png");
        window.Close();
    }

    [AvaloniaFact]
    public async Task Overview_tab_lists_properties()
    {
        var (window, vm) = await ShowAsync();
        vm.SelectedFormat = vm.Formats[3];
        Dispatcher.UIThread.RunJobs();
        var overview = window.FindControl<DataGrid>("OverviewGrid")!;
        Assert.NotEmpty(overview.ItemsSource!.Cast<object>());
        SaveScreenshot(window, "overview-unreadable.png");
        window.Close();
    }

    [AvaloniaFact]
    public void Bitmap_converter_handles_valid_and_invalid_data()
    {
        var converter = BytesToBitmapConverter.Instance;
        Assert.IsType<Bitmap>(converter.Convert(Samples.Png1x1, typeof(object), null, System.Globalization.CultureInfo.InvariantCulture));
        Assert.Null(converter.Convert(new byte[] { 1, 2, 3 }, typeof(object), null, System.Globalization.CultureInfo.InvariantCulture));
        Assert.Null(converter.Convert(null, typeof(object), null, System.Globalization.CultureInfo.InvariantCulture));
    }
}
