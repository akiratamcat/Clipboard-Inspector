using System.Buffers.Binary;
using ClipboardInspector.Core.Formats;
using ClipboardInspector.Core.Model;

namespace ClipboardInspector.Core.Analysis.Analyzers.Windows;

/// <summary>Analyzes CF_DIB / CF_DIBV5 (device independent bitmap without file header).</summary>
public sealed class DibAnalyzer : IFormatAnalyzer
{
    private const uint BiRgb = 0, BiBitfields = 3, BiJpeg = 4, BiPng = 5, BiAlphaBitfields = 6;

    /// <inheritdoc/>
    public string Name => "DIB";

    /// <inheritdoc/>
    public bool CanAnalyze(ClipboardFormatEntry entry) => entry.Win32FormatId is Win32ClipboardFormats.CF_DIB or Win32ClipboardFormats.CF_DIBV5;

    /// <summary>Returns the name of a BITMAPINFOHEADER compression value.</summary>
    public static string CompressionName(uint value) => value switch
    {
        BiRgb => "BI_RGB",
        1 => "BI_RLE8",
        2 => "BI_RLE4",
        BiBitfields => "BI_BITFIELDS",
        BiJpeg => "BI_JPEG",
        BiPng => "BI_PNG",
        BiAlphaBitfields => "BI_ALPHABITFIELDS",
        11 => "BI_CMYK",
        12 => "BI_CMYKRLE8",
        13 => "BI_CMYKRLE4",
        _ => $"0x{value:X}",
    };

    /// <summary>Creates a BMP file image by prepending a BITMAPFILEHEADER. Returns <c>null</c> if the header is invalid.</summary>
    public static byte[]? ToBmpFile(byte[] dib)
    {
        var headerSize = Bin.U32(dib, 0);
        if (headerSize is null or < 12 || headerSize > dib.Length)
        {
            return null;
        }

        long colorTableBytes;
        long masks = 0;
        if (headerSize == 12)
        {
            var bitCount = Bin.U16(dib, 10) ?? 0;
            colorTableBytes = bitCount <= 8 ? (1L << bitCount) * 3 : 0;
        }
        else
        {
            var bitCount = Bin.U16(dib, 14) ?? 0;
            var compression = Bin.U32(dib, 16) ?? 0;
            var clrUsed = Bin.U32(dib, 32) ?? 0;
            if (headerSize == 40)
            {
                masks = compression switch { BiBitfields => 12, BiAlphaBitfields => 16, _ => 0 };
            }

            var colors = clrUsed != 0 ? clrUsed : (bitCount is > 0 and <= 8 ? 1L << bitCount : 0);
            colorTableBytes = colors * 4;
        }

        var offBits = 14 + headerSize.Value + masks + colorTableBytes;
        if (offBits > 14 + dib.Length)
        {
            return null;
        }

        var file = new byte[14 + dib.Length];
        file[0] = (byte)'B';
        file[1] = (byte)'M';
        BinaryPrimitives.WriteUInt32LittleEndian(file.AsSpan(2), (uint)file.Length);
        BinaryPrimitives.WriteUInt32LittleEndian(file.AsSpan(10), (uint)offBits);
        dib.CopyTo(file, 14);
        return file;
    }

    /// <inheritdoc/>
    public AnalysisResult Analyze(ClipboardFormatEntry entry)
    {
        var d = entry.Data;
        var b = new ResultBuilder();
        var size = Bin.U32(d, 0);
        if (size is null || size < 12 || size > d.Length)
        {
            b.Warn($"Invalid header size: {size?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "(missing)"}.");
            b.Summary = "Invalid DIB";
            return b.Build(Name);
        }

        var headerName = size switch
        {
            12 => "BITMAPCOREHEADER",
            40 => "BITMAPINFOHEADER",
            52 => "BITMAPV2INFOHEADER",
            56 => "BITMAPV3INFOHEADER",
            108 => "BITMAPV4HEADER",
            124 => "BITMAPV5HEADER",
            _ => "Unknown header",
        };
        b.Add("Header", $"{headerName} ({size} bytes)");

        int? width, height;
        ushort? bitCount;
        uint compression = BiRgb;
        if (size == 12)
        {
            width = Bin.U16(d, 4);
            height = Bin.I16(d, 6);
            bitCount = Bin.U16(d, 10);
            b.Add("bcWidth", width).Add("bcHeight", height).Add("bcPlanes", Bin.U16(d, 8)).Add("bcBitCount", bitCount);
        }
        else
        {
            width = Bin.I32(d, 4);
            height = Bin.I32(d, 8);
            bitCount = Bin.U16(d, 14);
            compression = Bin.U32(d, 16) ?? 0;
            b.Add("biWidth", width)
                .Add("biHeight", height is { } hv ? $"{hv} ({(hv < 0 ? "top-down" : "bottom-up")})" : null)
                .Add("biPlanes", Bin.U16(d, 12))
                .Add("biBitCount", bitCount)
                .Add("biCompression", CompressionName(compression))
                .Add("biSizeImage", Bin.U32(d, 20))
                .Add("biXPelsPerMeter", Bin.I32(d, 24))
                .Add("biYPelsPerMeter", Bin.I32(d, 28))
                .Add("biClrUsed", Bin.U32(d, 32))
                .Add("biClrImportant", Bin.U32(d, 36));

            if (size >= 52 || compression is BiBitfields or BiAlphaBitfields)
            {
                var maskBase = 40;
                b.Add("RedMask", Hex(Bin.U32(d, maskBase)))
                    .Add("GreenMask", Hex(Bin.U32(d, maskBase + 4)))
                    .Add("BlueMask", Hex(Bin.U32(d, maskBase + 8)));
                if (size >= 56 || compression == BiAlphaBitfields)
                {
                    b.Add("AlphaMask", Hex(Bin.U32(d, maskBase + 12)));
                }
            }

            if (size >= 108)
            {
                b.Add("CSType", CsType(Bin.U32(d, 56)));
            }

            if (size >= 124)
            {
                b.Add("Intent", Bin.U32(d, 108)).Add("ProfileData", Bin.U32(d, 112)).Add("ProfileSize", Bin.U32(d, 116));
            }
        }

        var h = height is { } hh ? Math.Abs(hh) : (int?)null;
        b.Summary = $"{width} x {h}, {bitCount} bpp, {(size == 12 ? "BI_RGB" : CompressionName(compression))}";

        if (compression is BiJpeg or BiPng)
        {
            var embedded = d.AsSpan((int)size.Value).ToArray();
            var fmt = ImageSignatures.Detect(embedded);
            if (fmt is not null)
            {
                b.Image = new ImagePreview(embedded, fmt, width, h);
            }
            else
            {
                b.Warn("Embedded JPEG/PNG data has no valid signature.");
            }
        }
        else if (ToBmpFile(d) is { } bmp)
        {
            b.Image = new ImagePreview(bmp, "BMP", width, h);
        }
        else
        {
            b.Warn("Color table or masks exceed the data; preview is not available.");
        }

        return b.Build(Name);
    }

    private static string? Hex(uint? value) => value is { } v ? Bin.Hex(v) : null;

    private static string? CsType(uint? value) => value switch
    {
        null => null,
        0 => "LCS_CALIBRATED_RGB",
        0x73524742 => "LCS_sRGB",
        0x57696E20 => "LCS_WINDOWS_COLOR_SPACE",
        0x4C494E4B => "PROFILE_LINKED",
        0x4D424544 => "PROFILE_EMBEDDED",
        { } v => Bin.Hex(v),
    };
}
