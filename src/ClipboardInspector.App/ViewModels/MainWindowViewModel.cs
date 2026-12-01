using System.Collections.ObjectModel;
using System.Globalization;
using ClipboardInspector.App.Localization;
using ClipboardInspector.App.Services;
using ClipboardInspector.Core.Analysis;
using ClipboardInspector.Core.Model;
using ClipboardInspector.Core.Reporting;
using ClipboardInspector.Core.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ClipboardInspector.App.ViewModels;

/// <summary>View model of the main window.</summary>
public sealed partial class MainWindowViewModel : ObservableObject
{
    private readonly IClipboardReader _reader;
    private readonly IUserInteraction _ui;
    private readonly AnalyzerRegistry _analyzers;
    private readonly CaptureOptions _options;
    private long? _lastSequenceNumber;
    private bool _refreshing;
    private bool _pendingRefresh;
    private Task _refreshTask = Task.CompletedTask;

    [ObservableProperty]
    private FormatEntryViewModel? _selectedFormat;

    [ObservableProperty]
    private ClipboardSnapshot? _snapshot;

    [ObservableProperty]
    private string _snapshotSummary = Strings.NotCaptured;

    [ObservableProperty]
    private bool _isAutoRefresh = true;

    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    private string _statusMessage = Strings.StatusReady;

    [ObservableProperty]
    private bool _hasError;

    [ObservableProperty]
    private bool _includeDataInReport;

    [ObservableProperty]
    private TextEncodingKind _selectedEncoding = TextEncodingKind.Utf8;

    [ObservableProperty]
    private string _hexText = string.Empty;

    [ObservableProperty]
    private string _textContent = string.Empty;

    [ObservableProperty]
    private IReadOnlyList<AnalysisProperty> _overviewProperties = [];

    [ObservableProperty]
    private AnalysisResult? _analysis;

    [ObservableProperty]
    private string _analysisWarnings = string.Empty;

    [ObservableProperty]
    private byte[]? _previewImageData;

    /// <summary>Wrapping of the Text tab (FR-16). Independent of the Analysis tab, not saved.</summary>
    [ObservableProperty]
    private bool _isTextWrapped;

    /// <summary>Wrapping of the "Text content" area of the Analysis tab (FR-16).</summary>
    [ObservableProperty]
    private bool _isAnalysisTextWrapped;

    /// <summary>Font size of the Text tab (FR-17). Independent per tab, not saved.</summary>
    [ObservableProperty]
    private double _textFontSize = 14;

    /// <summary>Font size of the Hex tab (FR-17).</summary>
    [ObservableProperty]
    private double _hexFontSize = 16;

    /// <summary>Font size of the Analysis tab: the property table and the analyzed text (FR-17).</summary>
    [ObservableProperty]
    private double _analysisFontSize = 14;

    /// <summary>Zoom level of the Preview tab, 1.0 = 100 % (FR-17; the preview has no text).</summary>
    [ObservableProperty]
    private double _previewZoom = 1.0;

    /// <summary>Initializes a new instance of the <see cref="MainWindowViewModel"/> class.</summary>
    public MainWindowViewModel(IClipboardReader reader, IUserInteraction ui, AnalyzerRegistry analyzers, CaptureOptions? options = null)
    {
        _reader = reader;
        _ui = ui;
        _analyzers = analyzers;
        _options = options ?? CaptureOptions.Default;
        if (!reader.SupportsChangeDetection)
        {
            _isAutoRefresh = false;
        }
    }

    /// <summary>Gets the formats of the current snapshot.</summary>
    public ObservableCollection<FormatEntryViewModel> Formats { get; } = [];

    /// <summary>Gets the encodings the user can choose.</summary>
    public IReadOnlyList<TextEncodingKind> Encodings { get; } = TextDecoder.GetSelectableEncodings(OperatingSystem.IsWindows());

    /// <summary>Gets a value indicating whether auto refresh can be used on this platform.</summary>
    public bool IsAutoRefreshAvailable => _reader.SupportsChangeDetection;

    /// <summary>Gets a value indicating whether a format is selected.</summary>
    public bool HasSelection => SelectedFormat is not null;

    /// <summary>Gets a value indicating whether the selected format has a preview image.</summary>
    public bool HasPreview => PreviewImageData is not null;

    /// <summary>Gets the font sizes the user can choose (FR-17, 8 to 32 px).</summary>
    public IReadOnlyList<double> FontSizes { get; } = [8, 9, 10, 11, 12, 13, 14, 16, 18, 20, 24, 28, 32];

    /// <summary>Gets the preview zoom levels the user can choose (FR-17, 25 % to 800 %).</summary>
    public IReadOnlyList<double> PreviewZooms { get; } = [0.25, 0.5, 0.75, 1, 1.5, 2, 3, 4, 6, 8];

    /// <summary>Gets the displayed width of the preview image, or NaN (natural size) when the image size is unknown.</summary>
    public double PreviewWidth => Analysis?.Image?.Width is { } w ? w * PreviewZoom : double.NaN;

    /// <summary>Gets the displayed height of the preview image, or NaN (natural size) when the image size is unknown.</summary>
    public double PreviewHeight => Analysis?.Image?.Height is { } h ? h * PreviewZoom : double.NaN;

    /// <summary>Gets a value indicating whether the preview is enlarged (drawn with nearest-neighbor interpolation).</summary>
    public bool IsPreviewEnlarged => PreviewZoom > 1;

    /// <summary>Gets a value indicating whether the selected format has analyzed text.</summary>
    public bool HasAnalysisText => !string.IsNullOrEmpty(Analysis?.Text);

    /// <summary>Gets a value indicating whether the analysis produced warnings or an error.</summary>
    public bool HasAnalysisWarnings => AnalysisWarnings.Length > 0;

    /// <summary>Gets the number of completed captures (for diagnostics and tests).</summary>
    public int CaptureCount { get; private set; }

    /// <summary>
    /// Reads the clipboard. Concurrent requests are coalesced into one follow-up refresh; the returned task
    /// completes only after the refresh that covers this request has finished.
    /// </summary>
    [RelayCommand]
    public Task RefreshAsync()
    {
        if (_refreshing)
        {
            _pendingRefresh = true;
            return _refreshTask;
        }

        _refreshTask = RunRefreshLoopAsync();
        return _refreshTask;
    }

    private async Task RunRefreshLoopAsync()
    {
        _refreshing = true;
        IsBusy = true;
        try
        {
            do
            {
                _pendingRefresh = false;
                await RefreshCoreAsync();
            }
            while (_pendingRefresh);
        }
        finally
        {
            _refreshing = false;
            IsBusy = false;
        }
    }

    /// <summary>Refreshes when auto refresh is on and the clipboard has changed. Called periodically by the view.</summary>
    public async Task CheckForChangesAsync()
    {
        if (!IsAutoRefresh || !_reader.SupportsChangeDetection || _refreshing)
        {
            return;
        }

        var sequenceNumber = _reader.GetSequenceNumber();
        if (sequenceNumber != _lastSequenceNumber)
        {
            await RefreshAsync();
        }
    }

    /// <summary>Saves the raw data of the selected format.</summary>
    [RelayCommand]
    public async Task SaveFormatDataAsync()
    {
        if (SelectedFormat is not { } selected || !selected.Entry.HasData)
        {
            return;
        }

        await SaveAsync(
            Strings.SaveDataTitle,
            selected.SuggestFileName("bin"),
            Strings.BinaryFileType,
            "bin",
            stream => stream.WriteAsync(selected.Entry.Data).AsTask());
    }

    /// <summary>Saves a JSON report of the whole snapshot.</summary>
    [RelayCommand]
    public async Task SaveReportAsync()
    {
        if (Snapshot is not { } snapshot)
        {
            return;
        }

        var name = $"clipboard-report-{snapshot.CapturedAt.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture)}.json";
        await SaveAsync(
            Strings.SaveReportTitle,
            name,
            Strings.JsonFileType,
            "json",
            stream => ReportBuilder.WriteAsync(stream, ReportBuilder.Build(snapshot, _analyzers, IncludeDataInReport)));
    }

    /// <summary>Copies the hex dump to the clipboard.</summary>
    [RelayCommand]
    public Task CopyHexAsync() => CopyAsync(HexText);

    /// <summary>Copies the decoded text to the clipboard.</summary>
    [RelayCommand]
    public Task CopyTextAsync() => CopyAsync(TextContent);

    /// <summary>Shows the About dialog (FR-18). Bound to the toolbar button and F1.</summary>
    [RelayCommand]
    public Task ShowAboutAsync() => _ui.ShowAboutAsync(AboutInfo.Create());

    partial void OnSelectedFormatChanged(FormatEntryViewModel? value)
    {
        if (value is not null)
        {
            // Setting the encoding updates the text; avoid decoding twice.
            var encoding = TextDecoder.DefaultFor(value.Entry);
            if (!Encodings.Contains(encoding))
            {
                encoding = TextEncodingKind.Utf8;
            }

            if (encoding != SelectedEncoding)
            {
                SelectedEncoding = encoding;
            }
            else
            {
                UpdateText();
            }
        }
        else
        {
            UpdateText();
        }

        UpdateDetails();
        OnPropertyChanged(nameof(HasSelection));
    }

    partial void OnSelectedEncodingChanged(TextEncodingKind value) => UpdateText();

    partial void OnPreviewImageDataChanged(byte[]? value) => OnPropertyChanged(nameof(HasPreview));

    partial void OnAnalysisChanged(AnalysisResult? value)
    {
        OnPropertyChanged(nameof(HasAnalysisText));
        OnPreviewSizeChanged();
    }

    partial void OnPreviewZoomChanged(double value)
    {
        OnPreviewSizeChanged();
        OnPropertyChanged(nameof(IsPreviewEnlarged));
    }

    private void OnPreviewSizeChanged()
    {
        OnPropertyChanged(nameof(PreviewWidth));
        OnPropertyChanged(nameof(PreviewHeight));
    }

    partial void OnAnalysisWarningsChanged(string value) => OnPropertyChanged(nameof(HasAnalysisWarnings));

    private async Task RefreshCoreAsync()
    {
        var previous = SelectedFormat?.Entry;
        StatusMessage = Strings.StatusReading;
        try
        {
            var snapshot = await _reader.CaptureAsync(_options);
            _lastSequenceNumber = _reader.SupportsChangeDetection ? snapshot.SequenceNumber ?? _reader.GetSequenceNumber() : null;

            // Analysis can be expensive for large data; run it off the UI thread.
            var rows = await Task.Run(() => snapshot.Formats.Select(f => new FormatEntryViewModel(f, _analyzers.Analyze(f))).ToList());

            Formats.Clear();
            foreach (var row in rows)
            {
                Formats.Add(row);
            }

            Snapshot = snapshot;
            SnapshotSummary = BuildSummary(snapshot);
            SelectedFormat = FindSameFormat(rows, previous) ?? rows.FirstOrDefault();
            CaptureCount++;
            HasError = false;
            StatusMessage = Strings.Format(Strings.StatusCaptured, snapshot.Formats.Count, snapshot.CapturedAt);
        }
#pragma warning disable CA1031 // Keep the previous result and show the error (FR-05).
        catch (Exception ex)
#pragma warning restore CA1031
        {
            HasError = true;
            StatusMessage = Strings.Format(Strings.StatusError, ex.Message);
        }
    }

    private static FormatEntryViewModel? FindSameFormat(IReadOnlyList<FormatEntryViewModel> rows, ClipboardFormatEntry? previous)
    {
        if (previous is null)
        {
            return null;
        }

        return previous.Win32FormatId is { } id
            ? rows.FirstOrDefault(r => r.Entry.Win32FormatId == id)
            : rows.FirstOrDefault(r => r.Entry.Name == previous.Name);
    }

    private static string BuildSummary(ClipboardSnapshot s)
    {
        var parts = new List<string>
        {
            $"{Strings.LabelCaptured}: {s.CapturedAt.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.CurrentCulture)}",
            $"{Strings.LabelPlatform}: {s.Platform}",
        };
        if (s.SequenceNumber is { } seq)
        {
            parts.Add($"{Strings.LabelSequence}: {seq}");
        }

        if (s.Owner is { } o)
        {
            var owner = o.ProcessName ?? Strings.Unknown;
            if (o.ProcessId is { } pid)
            {
                owner += $" (PID {pid})";
            }

            if (!string.IsNullOrEmpty(o.WindowClass))
            {
                owner += $" [{o.WindowClass}]";
            }

            parts.Add($"{Strings.LabelOwner}: {owner}");
        }

        parts.Add($"{Strings.LabelFormats}: {s.Formats.Count}");
        parts.Add($"{Strings.LabelTotal}: {s.TotalSize.ToString("N0", CultureInfo.CurrentCulture)} bytes");
        return string.Join("    ", parts);
    }

    private void UpdateText()
    {
        if (SelectedFormat is not { } selected || !selected.Entry.HasData)
        {
            TextContent = string.Empty;
            return;
        }

        var decoded = TextDecoder.Decode(selected.Entry.Data, SelectedEncoding);
        TextContent = decoded.IsTruncated
            ? decoded.Text + $"\n... ({TextDecoder.DefaultMaxBytes:N0} bytes shown)"
            : decoded.Text;
    }

    private void UpdateDetails()
    {
        if (SelectedFormat is not { } selected)
        {
            HexText = string.Empty;
            OverviewProperties = [];
            Analysis = null;
            AnalysisWarnings = string.Empty;
            PreviewImageData = null;
            return;
        }

        var e = selected.Entry;
        var a = selected.Analysis;
        HexText = HexDumpFormatter.Format(e.Data);
        var overview = new List<AnalysisProperty>
        {
            new(Strings.PropId, e.Win32FormatIdDisplay),
            new(Strings.PropName, e.Name),
            new(Strings.PropKind, Strings.KindName(e.Kind)),
            new(Strings.PropStorage, Strings.StorageName(e.Storage)),
            new(Strings.PropOriginalSize, e.OriginalSize >= 0 ? e.OriginalSize.ToString("N0", CultureInfo.CurrentCulture) : "-"),
            new(Strings.PropReadSize, e.Data.Length.ToString("N0", CultureInfo.CurrentCulture)),
            new(Strings.PropStatus, Strings.StatusName(e.Status)),
        };
        if (e.Message is not null)
        {
            overview.Add(new(Strings.PropMessage, e.Message));
        }

        overview.Add(new(Strings.PropAnalyzer, a.Analyzer));
        overview.Add(new(Strings.PropSummary, a.Summary));
        if (a.Error is not null)
        {
            overview.Add(new(Strings.PropError, a.Error));
        }

        OverviewProperties = overview;
        Analysis = a;
        AnalysisWarnings = string.Join(Environment.NewLine, (a.Error is null ? a.Warnings : a.Warnings.Prepend(a.Error)).Select(w => "• " + w));
        PreviewImageData = a.Image?.EncodedData;
    }

    private async Task SaveAsync(string title, string suggestedName, string typeName, string extension, Func<Stream, Task> write)
    {
        try
        {
            var target = await _ui.PickSaveFileAsync(title, suggestedName, typeName, extension);
            if (target is null)
            {
                return;
            }

            await using (target.Stream)
            {
                await write(target.Stream);
            }

            HasError = false;
            StatusMessage = Strings.Format(Strings.StatusSaved, target.DisplayName);
        }
#pragma warning disable CA1031 // Show I/O failures to the user.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            HasError = true;
            StatusMessage = Strings.Format(Strings.StatusError, ex.Message);
        }
    }

    private async Task CopyAsync(string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        try
        {
            await _ui.SetClipboardTextAsync(text);
            HasError = false;
            StatusMessage = Strings.StatusCopied;
        }
#pragma warning disable CA1031 // Show clipboard failures to the user.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            HasError = true;
            StatusMessage = Strings.Format(Strings.StatusError, ex.Message);
        }
    }
}
