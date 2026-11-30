namespace ClipboardInspector.Core.Model;

/// <summary>Information about the window/process that owns the clipboard.</summary>
public sealed record ClipboardOwnerInfo(int? ProcessId, string? ProcessName, string? WindowClass);

/// <summary>The result of reading the whole clipboard at one point in time.</summary>
public sealed record ClipboardSnapshot(
    DateTimeOffset CapturedAt,
    string Platform,
    long? SequenceNumber,
    ClipboardOwnerInfo? Owner,
    IReadOnlyList<ClipboardFormatEntry> Formats)
{
    /// <summary>Sum of the known original sizes of all formats.</summary>
    public long TotalSize => Formats.Where(f => f.OriginalSize > 0).Sum(f => f.OriginalSize);
}
