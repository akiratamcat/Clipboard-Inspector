using System.Text;
using ClipboardInspector.Core.Formats;
using ClipboardInspector.Core.Model;

namespace ClipboardInspector.Core.Analysis.Analyzers.Windows;

/// <summary>Analyzes CF_BITMAP data (the BITMAP structure obtained with GetObject).</summary>
public sealed class BitmapHandleAnalyzer : IFormatAnalyzer
{
    /// <inheritdoc/>
    public string Name => "BITMAP";

    /// <inheritdoc/>
    public bool CanAnalyze(ClipboardFormatEntry entry) => entry.Storage == StorageKind.GdiBitmap;

    /// <inheritdoc/>
    public AnalysisResult Analyze(ClipboardFormatEntry entry)
    {
        var d = entry.Data;
        var b = new ResultBuilder();
        if (d.Length < 20)
        {
            b.Warn("BITMAP structure is shorter than 20 bytes.");
            b.Summary = "Invalid BITMAP";
            return b.Build(Name);
        }

        // Only the fields before the bmBits pointer are parsed, because the pointer size differs by process bitness.
        b.Add("bmType", Bin.I32(d, 0))
            .Add("bmWidth", Bin.I32(d, 4))
            .Add("bmHeight", Bin.I32(d, 8))
            .Add("bmWidthBytes", Bin.I32(d, 12))
            .Add("bmPlanes", Bin.U16(d, 16))
            .Add("bmBitsPixel", Bin.U16(d, 18));
        b.Summary = $"HBITMAP {Bin.I32(d, 4)} x {Bin.I32(d, 8)}, {Bin.U16(d, 18)} bpp (pixel data: see CF_DIB)";
        return b.Build(Name);
    }
}

/// <summary>Analyzes enhanced metafiles (ENHMETAHEADER).</summary>
public sealed class EnhMetaFileAnalyzer : IFormatAnalyzer
{
    /// <summary>ENHMETAHEADER dSignature value (" EMF").</summary>
    public const uint EmfSignature = 0x464D4520;

    /// <inheritdoc/>
    public string Name => "EMF";

    /// <inheritdoc/>
    public bool CanAnalyze(ClipboardFormatEntry entry) =>
        entry.Storage == StorageKind.GdiEnhancedMetafile ||
        (Bin.U32(entry.Data, 0) == 1 && Bin.U32(entry.Data, 40) == EmfSignature);

    /// <inheritdoc/>
    public AnalysisResult Analyze(ClipboardFormatEntry entry)
    {
        var d = entry.Data;
        var b = new ResultBuilder();
        if (d.Length < 88)
        {
            b.Warn("ENHMETAHEADER is shorter than 88 bytes.");
            b.Summary = "Invalid EMF";
            return b.Build(Name);
        }

        if (Bin.U32(d, 40) != EmfSignature)
        {
            b.Warn("dSignature is not ' EMF'.");
        }

        b.Add("iType", Bin.U32(d, 0))
            .Add("nSize", Bin.U32(d, 4))
            .Add("rclBounds", Rect(d, 8))
            .Add("rclFrame (0.01 mm)", Rect(d, 24))
            .Add("dSignature", Bin.Hex(Bin.U32(d, 40)!.Value))
            .Add("nVersion", Bin.Hex(Bin.U32(d, 44)!.Value))
            .Add("nBytes", Bin.U32(d, 48))
            .Add("nRecords", Bin.U32(d, 52))
            .Add("nHandles", Bin.U16(d, 56))
            .Add("nPalEntries", Bin.U32(d, 68))
            .Add("szlDevice", $"{Bin.I32(d, 72)} x {Bin.I32(d, 76)}")
            .Add("szlMillimeters", $"{Bin.I32(d, 80)} x {Bin.I32(d, 84)}");

        var nDesc = Bin.U32(d, 60) ?? 0;
        var offDesc = Bin.U32(d, 64) ?? 0;
        if (nDesc > 0)
        {
            if (Bin.InRange(d, offDesc, nDesc * 2L))
            {
                var desc = Encoding.Unicode.GetString(d, (int)offDesc, (int)nDesc * 2).TrimEnd('\0').Replace('\0', '/');
                b.Add("Description", desc);
            }
            else
            {
                b.Warn("Description is outside the data.");
            }
        }

        if (Bin.U32(d, 48) is { } nBytes && nBytes != d.Length)
        {
            b.Warn($"nBytes ({nBytes}) differs from the data length ({d.Length}).");
        }

        b.Summary = $"EMF, {Bin.U32(d, 52)} records, bounds {Rect(d, 8)}";
        return b.Build(Name);
    }

    private static string Rect(byte[] d, int offset) =>
        $"({Bin.I32(d, offset)}, {Bin.I32(d, offset + 4)}) - ({Bin.I32(d, offset + 8)}, {Bin.I32(d, offset + 12)})";
}

/// <summary>Analyzes CF_PALETTE data (an array of PALETTEENTRY).</summary>
public sealed class PaletteAnalyzer : IFormatAnalyzer
{
    private const int MaxListed = 16;

    /// <inheritdoc/>
    public string Name => "Palette";

    /// <inheritdoc/>
    public bool CanAnalyze(ClipboardFormatEntry entry) => entry.Storage == StorageKind.GdiPalette;

    /// <inheritdoc/>
    public AnalysisResult Analyze(ClipboardFormatEntry entry)
    {
        var d = entry.Data;
        var count = d.Length / 4;
        var b = new ResultBuilder { Summary = $"{count} palette entries" };
        b.Add("Entry count", count);
        for (var i = 0; i < Math.Min(count, MaxListed); i++)
        {
            b.Add($"Entry[{i}]", $"#{d[i * 4]:X2}{d[(i * 4) + 1]:X2}{d[(i * 4) + 2]:X2} flags=0x{d[(i * 4) + 3]:X2}");
        }

        if (count > MaxListed)
        {
            b.Warn($"Only the first {MaxListed} entries are listed.");
        }

        return b.Build(Name);
    }
}

/// <summary>Analyzes CF_METAFILEPICT (METAFILEPICT structure).</summary>
public sealed class MetafilePictAnalyzer : IFormatAnalyzer
{
    /// <inheritdoc/>
    public string Name => "METAFILEPICT";

    /// <inheritdoc/>
    public bool CanAnalyze(ClipboardFormatEntry entry) =>
        entry.Win32FormatId is Win32ClipboardFormats.CF_METAFILEPICT or Win32ClipboardFormats.CF_DSPMETAFILEPICT;

    /// <inheritdoc/>
    public AnalysisResult Analyze(ClipboardFormatEntry entry)
    {
        var d = entry.Data;
        var b = new ResultBuilder();
        if (d.Length < 12)
        {
            b.Warn("METAFILEPICT is shorter than 12 bytes.");
            b.Summary = "Invalid METAFILEPICT";
            return b.Build(Name);
        }

        var mm = Bin.I32(d, 0)!.Value;
        var mode = mm switch
        {
            1 => "MM_TEXT",
            2 => "MM_LOMETRIC",
            3 => "MM_HIMETRIC",
            4 => "MM_LOENGLISH",
            5 => "MM_HIENGLISH",
            6 => "MM_TWIPS",
            7 => "MM_ISOTROPIC",
            8 => "MM_ANISOTROPIC",
            _ => "Unknown",
        };
        b.Add("mm", $"{mm} ({mode})").Add("xExt", Bin.I32(d, 4)).Add("yExt", Bin.I32(d, 8));
        b.Summary = $"{mode}, {Bin.I32(d, 4)} x {Bin.I32(d, 8)} (hMF handle is not readable)";
        return b.Build(Name);
    }
}
