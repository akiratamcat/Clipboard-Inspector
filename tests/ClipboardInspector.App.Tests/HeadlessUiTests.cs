using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ClipboardInspector.App.Converters;
using ClipboardInspector.App.Localization;
using ClipboardInspector.App.Services;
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
        AvaloniaHeadlessPlatform.ForceRenderTimerTick(); // render the latest state before capturing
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
    public async Task Scroll_bars_are_always_expanded()
    {
        // FR-15: no auto-hide (thin until mouse over); every scroll bar is shown wide, including DataGrid's own.
        var (window, _) = await ShowAsync();
        var tabs = window.FindControl<TabControl>("DetailTabs")!;
        tabs.SelectedItem = window.FindControl<TabItem>("TextTab");
        Dispatcher.UIThread.RunJobs();

        var scrollBars = window.GetVisualDescendants().OfType<ScrollBar>().ToList();
        Assert.NotEmpty(scrollBars);
        Assert.Contains(scrollBars, s => s.FindAncestorOfType<DataGrid>() is not null);
        Assert.All(scrollBars, s =>
        {
            var owner = s.GetVisualAncestors().OfType<Control>().FirstOrDefault(a => a is TextBox or DataGrid or ScrollViewer);
            Assert.False(s.AllowAutoHide, $"AllowAutoHide is true for a scroll bar in {owner?.GetType().Name} {owner?.Name}");
            Assert.True(s.IsExpanded);
        });
        Assert.All(window.GetVisualDescendants().OfType<ScrollViewer>(), v =>
        {
            var owner = v.GetVisualAncestors().OfType<Control>().FirstOrDefault(a => a is TextBox or DataGrid or TabControl);
            Assert.False(v.AllowAutoHide, $"AllowAutoHide is true for a scroll viewer in {owner?.GetType().Name} {owner?.Name}");
        });
        window.Close();
    }

    [AvaloniaFact]
    public async Task Wrap_check_boxes_switch_wrapping_per_area()
    {
        // FR-16: off by default; the Text tab and the Analysis "Text content" area are independent.
        var (window, vm) = await ShowAsync();
        var tabs = window.FindControl<TabControl>("DetailTabs")!;
        tabs.SelectedItem = window.FindControl<TabItem>("TextTab");
        Dispatcher.UIThread.RunJobs();

        var textBox = window.FindControl<TextBox>("TextContentBox")!;
        var textCheck = window.FindControl<CheckBox>("TextWrapCheckBox")!;
        Assert.Equal(TextWrapping.NoWrap, textBox.TextWrapping);
        Assert.False(textCheck.IsChecked);

        textCheck.IsChecked = true;
        Dispatcher.UIThread.RunJobs();
        Assert.True(vm.IsTextWrapped);
        Assert.Equal(TextWrapping.Wrap, textBox.TextWrapping);
        SaveScreenshot(window, "text-tab-wrapped.png");

        // The HTML Format entry has analyzed text (the fragment).
        vm.SelectedFormat = vm.Formats[2];
        tabs.SelectedItem = window.FindControl<TabItem>("AnalysisTab");
        Dispatcher.UIThread.RunJobs();
        var analysisBox = window.FindControl<TextBox>("AnalysisTextBox")!;
        var analysisCheck = window.FindControl<CheckBox>("AnalysisWrapCheckBox")!;
        Assert.True(analysisBox.IsVisible);
        Assert.Equal(TextWrapping.NoWrap, analysisBox.TextWrapping);
        Assert.False(analysisCheck.IsChecked);

        analysisCheck.IsChecked = true;
        Dispatcher.UIThread.RunJobs();
        Assert.True(vm.IsAnalysisTextWrapped);
        Assert.Equal(TextWrapping.Wrap, analysisBox.TextWrapping);

        textCheck.IsChecked = false;
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(TextWrapping.NoWrap, textBox.TextWrapping);
        Assert.Equal(TextWrapping.Wrap, analysisBox.TextWrapping);
        window.Close();
    }

    [AvaloniaTheory]
    [InlineData("TextTab", "TextFontSizeComboBox", "TextContentBox", 14d)]
    [InlineData("HexTab", "HexFontSizeComboBox", "HexBox", 16d)]
    [InlineData("AnalysisTab", "AnalysisFontSizeComboBox", "AnalysisTextBox", 14d)]
    public async Task Font_size_box_of_each_tab_changes_its_text(string tab, string comboName, string textBoxName, double expectedDefault)
    {
        // FR-17: each tab has its own font size selection; the default is applied first.
        var (window, vm) = await ShowAsync();
        vm.SelectedFormat = vm.Formats[2]; // HTML Format: has text, hex and analyzed text
        var tabs = window.FindControl<TabControl>("DetailTabs")!;
        tabs.SelectedItem = window.FindControl<TabItem>(tab);
        Dispatcher.UIThread.RunJobs();

        var combo = window.FindControl<ComboBox>(comboName)!;
        var box = window.FindControl<TextBox>(textBoxName)!;
        Assert.Equal(expectedDefault, combo.SelectedItem);
        Assert.Equal(expectedDefault, box.FontSize);

        combo.SelectedItem = 24d;
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(24, box.FontSize);
        if (tab == "AnalysisTab")
        {
            Assert.Equal(24, window.FindControl<DataGrid>("AnalysisGrid")!.FontSize);
        }

        SaveScreenshot(window, $"font-size-{tab}.png");
        window.Close();
    }

    [AvaloniaFact]
    public async Task Font_sizes_are_independent_and_hex_never_wraps()
    {
        var (window, vm) = await ShowAsync();
        vm.TextFontSize = 20;
        vm.IsTextWrapped = true;
        vm.IsAnalysisTextWrapped = true;
        var tabs = window.FindControl<TabControl>("DetailTabs")!;
        tabs.SelectedItem = window.FindControl<TabItem>("HexTab");
        Dispatcher.UIThread.RunJobs();

        var hex = window.FindControl<TextBox>("HexBox")!;
        Assert.Equal(16, hex.FontSize);
        Assert.Equal(TextWrapping.NoWrap, hex.TextWrapping);
        window.Close();
    }

    [AvaloniaFact]
    public async Task Preview_zoom_scales_the_image()
    {
        // FR-17: the Preview tab has no text, so it offers a zoom level instead of a font size.
        var (window, vm) = await ShowAsync();
        vm.SelectedFormat = vm.Formats[1]; // 1x1 PNG
        var tabs = window.FindControl<TabControl>("DetailTabs")!;
        tabs.SelectedItem = window.FindControl<TabItem>("PreviewTab");
        Dispatcher.UIThread.RunJobs();

        var combo = window.FindControl<ComboBox>("PreviewZoomComboBox")!;
        var image = window.FindControl<Image>("PreviewImage")!;
        Assert.Equal(1d, combo.SelectedItem);
        Assert.Equal(1, image.Width);
        Assert.False(ImageScaling.GetNearestNeighbor(image));

        combo.SelectedItem = 8d;
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(8, image.Width);
        Assert.Equal(8, image.Height);
        Assert.True(ImageScaling.GetNearestNeighbor(image));
        Assert.Equal(BitmapInterpolationMode.None, RenderOptions.GetBitmapInterpolationMode(image));
        window.Close();
    }

    [AvaloniaFact]
    public async Task About_is_bound_to_toolbar_button_and_F1()
    {
        var (window, vm) = await ShowAsync();
        Assert.Same(vm.ShowAboutCommand, window.FindControl<Button>("AboutButton")!.Command);
        var f1 = Assert.Single(window.KeyBindings, k => k.Gesture == new KeyGesture(Key.F1));
        Assert.Same(vm.ShowAboutCommand, f1.Command);
        window.Close();
    }

    [AvaloniaFact]
    public async Task About_dialog_shows_information_and_closes()
    {
        // FR-18: shown modally by AvaloniaUserInteraction; Close button closes it.
        var owner = new Window { Width = 800, Height = 600 };
        owner.Show();
        var info = AboutInfo.Create();
        var shown = new AvaloniaUserInteraction(owner).ShowAboutAsync(info);
        Dispatcher.UIThread.RunJobs();

        var dialog = Assert.Single(owner.OwnedWindows.OfType<AboutWindow>());
        Assert.Equal(Strings.AboutTitle, dialog.Title);
        Assert.NotNull(dialog.Icon);
        Assert.False(dialog.CanResize);
        Assert.Equal("Clipboard Inspector", dialog.FindControl<TextBlock>("ProductNameText")!.Text);
        Assert.Equal(info.Version, dialog.FindControl<SelectableTextBlock>("VersionText")!.Text);
        Assert.Equal(info.Platform, dialog.FindControl<SelectableTextBlock>("PlatformText")!.Text);
        Assert.Equal("MIT License", dialog.FindControl<SelectableTextBlock>("LicenseText")!.Text);
        Assert.Contains("akiratamcat", dialog.FindControl<TextBlock>("CopyrightText")!.Text, StringComparison.Ordinal);
        Assert.Equal(AboutInfo.GitHubRepository, dialog.FindControl<HyperlinkButton>("RepositoryLink")!.NavigateUri);
        SaveScreenshot(dialog, "about-dialog.png");

        var close = dialog.FindControl<Button>("CloseButton")!;
        Assert.True(close.IsDefault);
        Assert.True(close.IsCancel);
        close.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
        Assert.True(shown.IsCompleted);
        Assert.Empty(owner.OwnedWindows);
        owner.Close();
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
