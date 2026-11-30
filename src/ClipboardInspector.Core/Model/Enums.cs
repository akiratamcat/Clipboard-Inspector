namespace ClipboardInspector.Core.Model;

/// <summary>Category of a clipboard format.</summary>
/// <remarks>
/// <see cref="Win32Private"/>, <see cref="GdiObject"/> and <see cref="Other"/> are Windows only.
/// Readers that have no classification for a format use <see cref="Unclassified"/>.
/// </remarks>
public enum FormatKind
{
    /// <summary>Predefined by the operating system (e.g. CF_UNICODETEXT).</summary>
    Standard,

    /// <summary>Registered at runtime by an application (Windows: 0xC000-0xFFFF).</summary>
    Registered,

    /// <summary>Windows application private range (0x0200-0x02FF).</summary>
    Win32Private,

    /// <summary>Windows GDI object range (0x0300-0x03FF).</summary>
    GdiObject,

    /// <summary>A Windows format identifier outside all known ranges.</summary>
    Other,

    /// <summary>The reader has no classification for this format (e.g. the basic reader on macOS/Linux).</summary>
    Unclassified,
}

/// <summary>How the data of a format is stored on the clipboard.</summary>
/// <remarks>The <c>Gdi*</c> values are Windows only; formats on other platforms are always <see cref="Bytes"/> or <see cref="None"/>.</remarks>
public enum StorageKind
{
    /// <summary>A sequence of bytes (Windows: HGLOBAL memory block; other platforms: the data returned by the clipboard API).</summary>
    Bytes,

    /// <summary>Windows GDI bitmap handle (HBITMAP).</summary>
    GdiBitmap,

    /// <summary>Windows GDI enhanced metafile handle (HENHMETAFILE).</summary>
    GdiEnhancedMetafile,

    /// <summary>Windows GDI palette handle (HPALETTE).</summary>
    GdiPalette,

    /// <summary>No data is read (the format has no data, or it cannot be read).</summary>
    None,
}

/// <summary>Result of reading a single format.</summary>
public enum EntryStatus
{
    /// <summary>The data was read completely.</summary>
    Ok,

    /// <summary>Only the beginning of the data was read because it exceeded the size limit.</summary>
    Truncated,

    /// <summary>The data was intentionally not read because it cannot be read safely.</summary>
    Unreadable,

    /// <summary>Reading the data failed.</summary>
    Error,
}
