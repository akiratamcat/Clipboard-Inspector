using System.Globalization;
using ClipboardInspector.App.Localization;
using ClipboardInspector.App.Services;
using ClipboardInspector.App.ViewModels;
using ClipboardInspector.Core.Analysis;
using ClipboardInspector.Core.Formats;
using ClipboardInspector.Core.Model;
using ClipboardInspector.Core.Reporting;
using ClipboardInspector.Core.Text;

namespace ClipboardInspector.App.Tests;

public class MainWindowViewModelTests
{
    private readonly FakeReader _reader = new();
    private readonly FakeUi _ui = new();

    private MainWindowViewModel CreateVm() => new(_reader, _ui, AnalyzerRegistry.CreateDefault());

    [Fact]
    public async Task Refresh_populates_formats_and_selects_first()
    {
        var vm = CreateVm();
        await vm.RefreshAsync();

        Assert.Equal(4, vm.Formats.Count);
        Assert.Same(vm.Formats[0], vm.SelectedFormat);
        Assert.False(vm.HasError);
        Assert.False(vm.IsBusy);
        Assert.Contains("notepad (PID 4321)", vm.SnapshotSummary, StringComparison.Ordinal);
        Assert.Contains("1", vm.SnapshotSummary, StringComparison.Ordinal);
        Assert.Equal(1, vm.CaptureCount);
    }

    [Fact]
    public async Task Selecting_text_entry_fills_text_hex_and_overview()
    {
        var vm = CreateVm();
        await vm.RefreshAsync();

        Assert.Equal(TextEncodingKind.Utf16LE, vm.SelectedEncoding);
        Assert.Equal("Hello クリップボード", vm.TextContent);
        Assert.StartsWith("00000000  48 00 65 00", vm.HexText, StringComparison.Ordinal);
        Assert.Contains(vm.OverviewProperties, p => p.Value == "CF_UNICODETEXT");
        Assert.Equal("Text", vm.Analysis!.Analyzer);
        Assert.False(vm.HasPreview);
    }

    [Fact]
    public async Task Changing_encoding_re_decodes_text()
    {
        var vm = CreateVm();
        await vm.RefreshAsync();
        vm.SelectedEncoding = TextEncodingKind.Latin1;
        Assert.Equal("H", vm.TextContent); // stops at the first 00 byte
    }

    [Fact]
    public async Task Png_entry_has_preview_data()
    {
        var vm = CreateVm();
        await vm.RefreshAsync();
        vm.SelectedFormat = vm.Formats[1];
        Assert.True(vm.HasPreview);
        Assert.Equal(Samples.Png1x1, vm.PreviewImageData);
    }

    [Fact]
    public async Task Html_entry_shows_fragment_and_warnings()
    {
        var vm = CreateVm();
        await vm.RefreshAsync();
        vm.SelectedFormat = vm.Formats[2];
        Assert.Equal("HTML Format", vm.Analysis!.Analyzer);
        Assert.True(vm.HasAnalysisText);
        Assert.Equal("<b>bold</b>", vm.Analysis.Text);
    }

    [Fact]
    public async Task Unreadable_entry_has_no_text_or_hex()
    {
        var vm = CreateVm();
        await vm.RefreshAsync();
        vm.SelectedFormat = vm.Formats[3];
        Assert.True(vm.Formats[3].IsProblem);
        Assert.Equal(string.Empty, vm.TextContent);
        Assert.Equal(string.Empty, vm.HexText);
        Assert.Contains(vm.OverviewProperties, p => p.Value == "Private format");
    }

    [Fact]
    public async Task Selection_is_kept_by_format_id_after_refresh()
    {
        var vm = CreateVm();
        await vm.RefreshAsync();
        vm.SelectedFormat = vm.Formats[2];

        _reader.Enqueue(Samples.Snapshot(2, "changed"));
        await vm.RefreshAsync();

        Assert.Equal(0xC0A1u, vm.SelectedFormat!.Entry.Win32FormatId);
        Assert.NotSame(vm.Formats[0], vm.SelectedFormat);
    }

    [Fact]
    public async Task Selection_falls_back_to_first_when_format_disappears()
    {
        var vm = CreateVm();
        await vm.RefreshAsync();
        vm.SelectedFormat = vm.Formats[1];

        var single = Samples.Snapshot(2) with { Formats = [Samples.Snapshot(2).Formats[0]] };
        _reader.Enqueue(single);
        await vm.RefreshAsync();

        Assert.Equal(Win32ClipboardFormats.CF_UNICODETEXT, vm.SelectedFormat!.Entry.Win32FormatId);
    }

    [Fact]
    public async Task Error_keeps_previous_result()
    {
        var vm = CreateVm();
        await vm.RefreshAsync();
        _reader.Enqueue(new ClipboardAccessException("locked by another app", 5));
        await vm.RefreshAsync();

        Assert.True(vm.HasError);
        Assert.Contains("locked by another app", vm.StatusMessage, StringComparison.Ordinal);
        Assert.Equal(4, vm.Formats.Count);
        Assert.NotNull(vm.Snapshot);

        await vm.RefreshAsync();
        Assert.False(vm.HasError);
    }

    [Fact]
    public async Task Concurrent_refresh_requests_are_coalesced()
    {
        var vm = CreateVm();
        var gate = new TaskCompletionSource<ClipboardSnapshot>();
        _reader.Enqueue(() => gate.Task);

        var first = vm.RefreshAsync();
        Assert.True(vm.IsBusy);
        var second = vm.RefreshAsync(); // schedules one follow-up
        var third = vm.RefreshAsync();
        Assert.Equal(1, _reader.CaptureCalls);

        // Awaiting a coalesced request must wait for the refresh that covers it (not return early).
        Assert.False(second.IsCompleted);
        Assert.False(third.IsCompleted);

        gate.SetResult(Samples.Snapshot(5));
        await Task.WhenAll(first, second, third);

        Assert.Equal(2, _reader.CaptureCalls);
        Assert.NotEmpty(vm.Formats);
        Assert.False(vm.IsBusy);
    }

    [Fact]
    public async Task CheckForChanges_refreshes_only_when_sequence_number_changes()
    {
        var vm = CreateVm();
        _reader.CurrentSequenceNumber = 1;
        await vm.RefreshAsync(); // snapshot sequence 1 becomes the baseline
        await vm.CheckForChangesAsync();
        Assert.Equal(1, _reader.CaptureCalls);

        _reader.CurrentSequenceNumber = 2;
        _reader.Default = Samples.Snapshot(2);
        await vm.CheckForChangesAsync();
        Assert.Equal(2, _reader.CaptureCalls);

        await vm.CheckForChangesAsync();
        Assert.Equal(2, _reader.CaptureCalls);
    }

    [Fact]
    public async Task CheckForChanges_does_nothing_when_auto_refresh_is_off()
    {
        var vm = CreateVm();
        await vm.RefreshAsync();
        vm.IsAutoRefresh = false;
        _reader.CurrentSequenceNumber = 99;
        await vm.CheckForChangesAsync();
        Assert.Equal(1, _reader.CaptureCalls);
    }

    [Fact]
    public void Auto_refresh_is_disabled_without_change_detection()
    {
        var vm = new MainWindowViewModel(new FakeReader { SupportsChangeDetection = false }, _ui, AnalyzerRegistry.CreateDefault());
        Assert.False(vm.IsAutoRefresh);
        Assert.False(vm.IsAutoRefreshAvailable);
    }

    [Fact]
    public async Task Save_format_data_writes_raw_bytes()
    {
        var vm = CreateVm();
        await vm.RefreshAsync();
        vm.SelectedFormat = vm.Formats[1];
        await vm.SaveFormatDataCommand.ExecuteAsync(null);

        Assert.Equal(Samples.Png1x1, _ui.LastStream!.ToArray());
        Assert.Equal("clipboard-02-PNG.bin", _ui.LastSuggestedName);
        Assert.Contains("memory://", vm.StatusMessage, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Save_is_skipped_when_cancelled_or_unreadable()
    {
        var vm = CreateVm();
        await vm.RefreshAsync();
        _ui.Cancel = true;
        await vm.SaveFormatDataAsync();
        Assert.Null(_ui.LastStream);

        _ui.Cancel = false;
        vm.SelectedFormat = vm.Formats[3]; // unreadable
        await vm.SaveFormatDataAsync();
        Assert.Null(_ui.LastStream);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Save_report_writes_json(bool includeData)
    {
        var vm = CreateVm();
        await vm.RefreshAsync();
        vm.IncludeDataInReport = includeData;
        await vm.SaveReportAsync();

        var json = System.Text.Encoding.UTF8.GetString(_ui.LastStream!.ToArray());
        var doc = ReportBuilder.FromJson(json)!;
        Assert.Equal(4, doc.FormatCount);
        Assert.Equal(includeData, doc.Formats[0].DataBase64 is not null);
        Assert.StartsWith("clipboard-report-20261130-", _ui.LastSuggestedName, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Save_report_before_capture_does_nothing()
    {
        await CreateVm().SaveReportAsync();
        Assert.Null(_ui.LastStream);
    }

    [Fact]
    public async Task Copy_commands_write_text_to_clipboard()
    {
        var vm = CreateVm();
        await vm.RefreshAsync();
        await vm.CopyTextAsync();
        await vm.CopyHexAsync();
        Assert.Equal(["Hello クリップボード", vm.HexText], _ui.ClipboardTexts);
        Assert.Equal(Strings.StatusCopied, vm.StatusMessage);
    }

    [Fact]
    public void Suggested_file_name_is_sanitized()
    {
        var row = new FormatEntryViewModel(
            Samples.Entry(4, 0xC100, "a/b:c*?\"<>|", [1]),
            AnalyzerRegistry.CreateDefault().Analyze(Samples.Entry(4, 0xC100, "x", [1])));
        Assert.Equal("clipboard-05-a_b_c______.bin", row.SuggestFileName("bin"));
    }

    [Fact]
    public async Task Wrapping_is_off_by_default_and_independent_per_area()
    {
        // FR-16: default off, Text tab and Analysis tab are switched independently, refresh does not reset them.
        var vm = CreateVm();
        Assert.False(vm.IsTextWrapped);
        Assert.False(vm.IsAnalysisTextWrapped);

        vm.IsTextWrapped = true;
        Assert.False(vm.IsAnalysisTextWrapped);

        vm.IsAnalysisTextWrapped = true;
        vm.IsTextWrapped = false;
        Assert.True(vm.IsAnalysisTextWrapped);

        await vm.RefreshAsync();
        Assert.False(vm.IsTextWrapped);
        Assert.True(vm.IsAnalysisTextWrapped);
    }

    [Fact]
    public async Task Font_sizes_and_zoom_have_defaults_and_are_independent()
    {
        // FR-17: Text 14, Hex 16, Analysis 14, Preview 100 %; independent per tab; refresh does not reset them.
        var vm = CreateVm();
        Assert.Equal(14, vm.TextFontSize);
        Assert.Equal(16, vm.HexFontSize);
        Assert.Equal(14, vm.AnalysisFontSize);
        Assert.Equal(1, vm.PreviewZoom);
        Assert.Equal(8, vm.FontSizes[0]);
        Assert.Equal(32, vm.FontSizes[^1]);
        Assert.Equal(0.25, vm.PreviewZooms[0]);
        Assert.Equal(8, vm.PreviewZooms[^1]);
        Assert.All(new[] { vm.TextFontSize, vm.HexFontSize, vm.AnalysisFontSize }, size => Assert.Contains(size, vm.FontSizes));

        vm.HexFontSize = 24;
        Assert.Equal(14, vm.TextFontSize);
        Assert.Equal(14, vm.AnalysisFontSize);

        await vm.RefreshAsync();
        Assert.Equal(24, vm.HexFontSize);
    }

    [Fact]
    public async Task Preview_size_follows_zoom()
    {
        var vm = CreateVm();
        await vm.RefreshAsync();
        Assert.True(double.IsNaN(vm.PreviewWidth)); // text: no image

        vm.SelectedFormat = vm.Formats[1]; // 1x1 PNG
        var changed = new List<string?>();
        vm.PropertyChanged += (_, e) => changed.Add(e.PropertyName);
        vm.PreviewZoom = 4;

        Assert.Equal(4, vm.PreviewWidth);
        Assert.Equal(4, vm.PreviewHeight);
        Assert.True(vm.IsPreviewEnlarged);
        Assert.Contains(nameof(vm.PreviewWidth), changed);
        Assert.Contains(nameof(vm.IsPreviewEnlarged), changed);

        vm.PreviewZoom = 0.5;
        Assert.Equal(0.5, vm.PreviewWidth);
        Assert.False(vm.IsPreviewEnlarged);
    }

    [Fact]
    public async Task ShowAbout_shows_application_information()
    {
        // FR-18: name, version (same as --version), platform, license with copyright, GitHub URL.
        var vm = CreateVm();
        await vm.ShowAboutCommand.ExecuteAsync(null);

        var info = Assert.Single(_ui.AboutShown);
        Assert.Equal("Clipboard Inspector", info.ProductName);
        Assert.Equal(ReportBuilder.ToolVersion, info.Version);
        Assert.Matches(@"^\d+\.\d+\.\d+", info.Version);
        Assert.Contains(System.Runtime.InteropServices.RuntimeInformation.OSDescription, info.Platform, StringComparison.Ordinal);
        Assert.EndsWith($"({System.Runtime.InteropServices.RuntimeInformation.OSArchitecture})", info.Platform, StringComparison.Ordinal);
        Assert.Equal("MIT License", info.License);
        Assert.Contains("akiratamcat", info.Copyright, StringComparison.Ordinal);
        Assert.Equal(new Uri("https://github.com/akiratamcat/Clipboard-Inspector"), info.RepositoryUrl);
    }
}

public class AvaloniaClipboardReaderTests
{
    [Fact]
    public void Converts_avalonia_values_to_entries()
    {
        var options = CaptureOptions.Default;
        var bytes = AvaloniaClipboardReader.ToEntry(0, "image/png", new byte[] { 1, 2 }, options);
        Assert.Equal(EntryStatus.Ok, bytes.Status);
        Assert.Null(bytes.Win32FormatId);
        Assert.Equal(FormatKind.Unclassified, bytes.Kind);

        var text = AvaloniaClipboardReader.ToEntry(1, "text/plain", "héllo", options);
        Assert.Equal("héllo"u8.ToArray(), text.Data);
        Assert.NotNull(text.Message);

        Assert.Equal(EntryStatus.Unreadable, AvaloniaClipboardReader.ToEntry(2, "x", new object(), options).Status);
        Assert.Equal(0, AvaloniaClipboardReader.ToEntry(3, "x", null, options).OriginalSize);

        var truncated = AvaloniaClipboardReader.ToEntry(4, "x", new byte[100], options with { MaxBytesPerFormat = 10 });
        Assert.Equal(EntryStatus.Truncated, truncated.Status);
        Assert.Equal(10, truncated.Data.Length);
        Assert.Equal(100, truncated.OriginalSize);
    }
}

[Collection(StringsCollection.Name)]
public class StringsTests
{
    [Fact]
    public void Language_follows_ui_culture()
    {
        var original = Strings.IsJapanese;
        try
        {
            Strings.Initialize(CultureInfo.GetCultureInfo("ja-JP"));
            Assert.True(Strings.IsJapanese);
            Assert.Equal("更新", Strings.Refresh);
            Assert.Equal("読み取り不可", Strings.StatusName(EntryStatus.Unreadable));
            Assert.Equal("バージョン情報", Strings.About);
            Assert.Equal("折り返す", Strings.Wrap);
            Assert.Equal("閉じる", Strings.Close);

            Strings.Initialize(CultureInfo.GetCultureInfo("en-US"));
            Assert.Equal("Refresh", Strings.Refresh);
            Assert.Equal("Registered", Strings.KindName(FormatKind.Registered));
            Assert.Equal("About", Strings.About);
            Assert.Equal("Wrap", Strings.Wrap);
            Assert.Equal("Close", Strings.Close);

            Strings.Initialize(CultureInfo.GetCultureInfo("fr-FR"));
            Assert.Equal("Refresh", Strings.Refresh);
        }
        finally
        {
            Strings.Initialize(CultureInfo.GetCultureInfo(original ? "ja-JP" : "en-US"));
        }
    }
}

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class StringsCollection
{
    public const string Name = "Strings";
}
