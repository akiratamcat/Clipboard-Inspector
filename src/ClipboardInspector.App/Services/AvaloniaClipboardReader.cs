using System.Text;
using Avalonia.Input.Platform;
using Avalonia.Threading;
using ClipboardInspector.Core.Model;

namespace ClipboardInspector.App.Services;

/// <summary>
/// Basic clipboard reader built on the cross-platform Avalonia API (phase 1 for macOS/Linux).
/// It cannot see numeric identifiers, owners or change notifications.
/// </summary>
public sealed class AvaloniaClipboardReader : IClipboardReader
{
    private readonly Func<IClipboard?> _clipboard;

    /// <summary>Initializes a new instance of the <see cref="AvaloniaClipboardReader"/> class.</summary>
    public AvaloniaClipboardReader(Func<IClipboard?> clipboard)
    {
        _clipboard = clipboard;
    }

    /// <inheritdoc/>
    public string PlatformName => OperatingSystem.IsMacOS() ? "macOS" : OperatingSystem.IsLinux() ? "Linux" : "Other";

    /// <inheritdoc/>
    public bool SupportsChangeDetection => false;

    /// <inheritdoc/>
    public long? GetSequenceNumber() => null;

    /// <inheritdoc/>
    public Task<ClipboardSnapshot> CaptureAsync(CaptureOptions options, CancellationToken cancellationToken = default) =>
        Dispatcher.UIThread.InvokeAsync(() => CaptureOnUiThreadAsync(options, cancellationToken));

    private async Task<ClipboardSnapshot> CaptureOnUiThreadAsync(CaptureOptions options, CancellationToken cancellationToken)
    {
        var clipboard = _clipboard() ?? throw new ClipboardAccessException("The clipboard is not available.");
        var capturedAt = DateTimeOffset.Now;
        var entries = new List<ClipboardFormatEntry>();
#pragma warning disable CS0618 // The classic format API is the only way to enumerate formats in Avalonia 11.
        var formats = await clipboard.GetFormatsAsync() ?? [];
        foreach (var name in formats)
        {
            cancellationToken.ThrowIfCancellationRequested();
            object? value;
            try
            {
                value = await clipboard.GetDataAsync(name);
            }
#pragma warning disable CA1031 // Report per-format failures instead of aborting.
            catch (Exception ex)
#pragma warning restore CA1031
            {
                entries.Add(new ClipboardFormatEntry(entries.Count, null, name, FormatKind.Unclassified, StorageKind.None, -1, [], EntryStatus.Error, ex.Message));
                continue;
            }

            entries.Add(ToEntry(entries.Count, name, value, options));
        }
#pragma warning restore CS0618

        return new ClipboardSnapshot(capturedAt, PlatformName, null, null, entries);
    }

    /// <summary>Converts a value returned by Avalonia into an entry.</summary>
    internal static ClipboardFormatEntry ToEntry(int index, string name, object? value, CaptureOptions options)
    {
        byte[] data;
        string? message = null;
        switch (value)
        {
            case byte[] bytes:
                data = bytes;
                break;
            case string text:
                data = Encoding.UTF8.GetBytes(text);
                message = "Returned as a string; shown as UTF-8.";
                break;
            case null:
                return new ClipboardFormatEntry(index, null, name, FormatKind.Unclassified, StorageKind.Bytes, 0, [], EntryStatus.Ok, "No data.");
            default:
                return new ClipboardFormatEntry(index, null, name, FormatKind.Unclassified, StorageKind.None, -1, [], EntryStatus.Unreadable, $"Unsupported data type: {value.GetType().Name}");
        }

        var size = data.LongLength;
        if (size > options.MaxBytesPerFormat)
        {
            data = data.AsSpan(0, (int)options.MaxBytesPerFormat).ToArray();
            return new ClipboardFormatEntry(index, null, name, FormatKind.Unclassified, StorageKind.Bytes, size, data, EntryStatus.Truncated, message);
        }

        return new ClipboardFormatEntry(index, null, name, FormatKind.Unclassified, StorageKind.Bytes, size, data, EntryStatus.Ok, message);
    }
}
