namespace ClipboardInspector.Core.Model;

/// <summary>Category of a clipboard format identifier.</summary>
public enum FormatKind
{
    /// <summary>Predefined by the operating system (e.g. CF_UNICODETEXT).</summary>
    Standard,

    /// <summary>Registered at runtime by an application (Windows: 0xC000-0xFFFF).</summary>
    Registered,

    /// <summary>Application private range (Windows: 0x0200-0x02FF).</summary>
    Private,

    /// <summary>GDI object range (Windows: 0x0300-0x03FF).</summary>
    GdiObject,

    /// <summary>Anything else, including platforms without numeric identifiers.</summary>
    Other,
}

/// <summary>How the data of a format is stored on the clipboard.</summary>
public enum StorageKind
{
    /// <summary>A block of memory (Windows: HGLOBAL).</summary>
    Memory,

    /// <summary>A GDI bitmap handle (HBITMAP).</summary>
    Bitmap,

    /// <summary>An enhanced metafile handle (HENHMETAFILE).</summary>
    EnhMetaFile,

    /// <summary>A GDI palette handle (HPALETTE).</summary>
    Palette,

    /// <summary>No data is read.</summary>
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
