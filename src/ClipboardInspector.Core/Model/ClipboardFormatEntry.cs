namespace ClipboardInspector.Core.Model;

/// <summary>One data representation (format) found on the clipboard.</summary>
/// <param name="Index">Zero-based position in enumeration order.</param>
/// <param name="Win32FormatId">
/// Windows clipboard format identifier (<c>CF_*</c> or a registered format), or <c>null</c> on other platforms.
/// Analyzers compare it with the <c>CF_*</c> constants, so readers for other platforms must leave it <c>null</c>
/// even when the platform has numeric identifiers of its own (for example X11 atoms); use <paramref name="Name"/> there.
/// </param>
/// <param name="Name">Format name.</param>
/// <param name="Kind">Category of the identifier.</param>
/// <param name="Storage">How the data is stored.</param>
/// <param name="OriginalSize">Size of the data on the clipboard in bytes, or -1 when unknown.</param>
/// <param name="Data">Bytes that were read. Empty when nothing was read.</param>
/// <param name="Status">Result of reading.</param>
/// <param name="Message">Reason for Unreadable/Error, or a note.</param>
public sealed record ClipboardFormatEntry(
    int Index,
    uint? Win32FormatId,
    string Name,
    FormatKind Kind,
    StorageKind Storage,
    long OriginalSize,
    byte[] Data,
    EntryStatus Status,
    string? Message = null)
{
    /// <summary>Formats the Windows format identifier as <c>13 (0x000D)</c>; empty when there is none.</summary>
    public string Win32FormatIdDisplay => Win32FormatId is { } id ? $"{id} (0x{id:X4})" : string.Empty;

    /// <summary>Windows format identifier in hexadecimal (<c>0x000D</c>), or <c>null</c>.</summary>
    public string? Win32FormatIdHex => Win32FormatId is { } id ? $"0x{id:X4}" : null;

    /// <summary>True when the data has been read (fully or partially).</summary>
    public bool HasData => Status is EntryStatus.Ok or EntryStatus.Truncated;
}
