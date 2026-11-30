using ClipboardInspector.Core.Model;

namespace ClipboardInspector.Core.Formats;

/// <summary>
/// Windows (Win32) clipboard format identifiers (<c>CF_*</c>) and helpers to name and classify them.
/// Used by the Windows reader and by analyzers that match <see cref="ClipboardFormatEntry.Win32FormatId"/>;
/// formats of other platforms are identified by name instead.
/// </summary>
public static class Win32ClipboardFormats
{
#pragma warning disable SA1310, CS1591 // Win32 names are kept as-is.
    public const uint CF_TEXT = 1;
    public const uint CF_BITMAP = 2;
    public const uint CF_METAFILEPICT = 3;
    public const uint CF_SYLK = 4;
    public const uint CF_DIF = 5;
    public const uint CF_TIFF = 6;
    public const uint CF_OEMTEXT = 7;
    public const uint CF_DIB = 8;
    public const uint CF_PALETTE = 9;
    public const uint CF_PENDATA = 10;
    public const uint CF_RIFF = 11;
    public const uint CF_WAVE = 12;
    public const uint CF_UNICODETEXT = 13;
    public const uint CF_ENHMETAFILE = 14;
    public const uint CF_HDROP = 15;
    public const uint CF_LOCALE = 16;
    public const uint CF_DIBV5 = 17;
    public const uint CF_OWNERDISPLAY = 0x0080;
    public const uint CF_DSPTEXT = 0x0081;
    public const uint CF_DSPBITMAP = 0x0082;
    public const uint CF_DSPMETAFILEPICT = 0x0083;
    public const uint CF_DSPENHMETAFILE = 0x008E;
    public const uint CF_PRIVATEFIRST = 0x0200;
    public const uint CF_PRIVATELAST = 0x02FF;
    public const uint CF_GDIOBJFIRST = 0x0300;
    public const uint CF_GDIOBJLAST = 0x03FF;
    public const uint RegisteredFirst = 0xC000;
    public const uint RegisteredLast = 0xFFFF;
#pragma warning restore SA1310, CS1591

    private static readonly Dictionary<uint, string> Names = new()
    {
        [CF_TEXT] = "CF_TEXT",
        [CF_BITMAP] = "CF_BITMAP",
        [CF_METAFILEPICT] = "CF_METAFILEPICT",
        [CF_SYLK] = "CF_SYLK",
        [CF_DIF] = "CF_DIF",
        [CF_TIFF] = "CF_TIFF",
        [CF_OEMTEXT] = "CF_OEMTEXT",
        [CF_DIB] = "CF_DIB",
        [CF_PALETTE] = "CF_PALETTE",
        [CF_PENDATA] = "CF_PENDATA",
        [CF_RIFF] = "CF_RIFF",
        [CF_WAVE] = "CF_WAVE",
        [CF_UNICODETEXT] = "CF_UNICODETEXT",
        [CF_ENHMETAFILE] = "CF_ENHMETAFILE",
        [CF_HDROP] = "CF_HDROP",
        [CF_LOCALE] = "CF_LOCALE",
        [CF_DIBV5] = "CF_DIBV5",
        [CF_OWNERDISPLAY] = "CF_OWNERDISPLAY",
        [CF_DSPTEXT] = "CF_DSPTEXT",
        [CF_DSPBITMAP] = "CF_DSPBITMAP",
        [CF_DSPMETAFILEPICT] = "CF_DSPMETAFILEPICT",
        [CF_DSPENHMETAFILE] = "CF_DSPENHMETAFILE",
    };

    /// <summary>Returns the name of a standard format, or <c>null</c> if <paramref name="id"/> is not standard.</summary>
    public static string? GetStandardName(uint id) => Names.GetValueOrDefault(id);

    /// <summary>Classifies a Windows clipboard format identifier.</summary>
    public static FormatKind Classify(uint id) => id switch
    {
        _ when Names.ContainsKey(id) => FormatKind.Standard,
        >= CF_PRIVATEFIRST and <= CF_PRIVATELAST => FormatKind.Win32Private,
        >= CF_GDIOBJFIRST and <= CF_GDIOBJLAST => FormatKind.GdiObject,
        >= RegisteredFirst and <= RegisteredLast => FormatKind.Registered,
        _ => FormatKind.Other,
    };

    /// <summary>Determines how the data of a Windows format is stored.</summary>
    public static StorageKind GetStorage(uint id) => id switch
    {
        CF_BITMAP or CF_DSPBITMAP => StorageKind.GdiBitmap,
        CF_ENHMETAFILE or CF_DSPENHMETAFILE => StorageKind.GdiEnhancedMetafile,
        CF_PALETTE => StorageKind.GdiPalette,
        CF_OWNERDISPLAY => StorageKind.None,
        >= CF_PRIVATEFIRST and <= CF_GDIOBJLAST => StorageKind.None,
        _ => StorageKind.Bytes,
    };

    /// <summary>Returns the reason why a format is not read, or <c>null</c> if it is readable.</summary>
    public static string? GetUnreadableReason(uint id) => id switch
    {
        CF_OWNERDISPLAY => "Owner-display format has no data.",
        >= CF_PRIVATEFIRST and <= CF_PRIVATELAST => "Private format: the handle type is application-defined and cannot be read safely.",
        >= CF_GDIOBJFIRST and <= CF_GDIOBJLAST => "GDI object format: the handle type is application-defined and cannot be read safely.",
        _ => null,
    };

    /// <summary>Returns the name used for formats that have no standard or registered name.</summary>
    public static string GetFallbackName(uint id) => Classify(id) switch
    {
        FormatKind.Win32Private => $"Private 0x{id:X4}",
        FormatKind.GdiObject => $"GDI object 0x{id:X4}",
        FormatKind.Registered => $"Registered 0x{id:X4}",
        _ => $"Unknown 0x{id:X4}",
    };
}
