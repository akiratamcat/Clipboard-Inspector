using System.Buffers.Binary;
using ClipboardInspector.Core.Formats;
using ClipboardInspector.Core.Model;

namespace ClipboardInspector.Core.Analysis.Analyzers;

/// <summary>Image signature detection and header parsing shared by image analyzers.</summary>
public static class ImageSignatures
{
    /// <summary>Returns the image format detected from the leading bytes ("PNG", "JPEG", "GIF", "BMP"), or <c>null</c>.</summary>
    public static string? Detect(ReadOnlySpan<byte> d)
    {
        if (d.StartsWith((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]))
        {
            return "PNG";
        }

        if (d.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xD8, 0xFF]))
        {
            return "JPEG";
        }

        if (d.StartsWith("GIF87a"u8) || d.StartsWith("GIF89a"u8))
        {
            return "GIF";
        }

        if (d.Length >= 26 && d.StartsWith("BM"u8) &&
            Bin.U32(d, 14) is 12 or 40 or 52 or 56 or 108 or 124 &&
            Bin.U32(d, 10) is { } offBits && offBits <= d.Length)
        {
            return "BMP";
        }

        return null;
    }

    /// <summary>Adds format specific header properties and returns the dimensions.</summary>
    internal static (int? Width, int? Height) Describe(string format, byte[] d, ResultBuilder b)
    {
        switch (format)
        {
            case "PNG":
                {
                    if (Bin.U32BE(d, 8) is not 13 || !d.AsSpan(12).StartsWith("IHDR"u8))
                    {
                        b.Warn("IHDR chunk not found at the expected position.");
                        return (null, null);
                    }

                    var w = (int?)Bin.U32BE(d, 16);
                    var h = (int?)Bin.U32BE(d, 20);
                    b.Add("Width", w).Add("Height", h)
                        .Add("Bit depth", d.Length > 24 ? d[24] : null)
                        .Add("Color type", d.Length > 25 ? PngColorType(d[25]) : null)
                        .Add("Interlace", d.Length > 28 ? (d[28] == 1 ? "Adam7" : "None") : null);
                    return (w, h);
                }

            case "GIF":
                {
                    var w = (int?)Bin.U16(d, 6);
                    var h = (int?)Bin.U16(d, 8);
                    b.Add("Version", System.Text.Encoding.ASCII.GetString(d, 0, 6)).Add("Width", w).Add("Height", h);
                    return (w, h);
                }

            case "JPEG":
                return DescribeJpeg(d, b);

            case "BMP":
                {
                    var w = Bin.I32(d, 18);
                    var h = Bin.I32(d, 22);
                    b.Add("File size", Bin.U32(d, 2)).Add("Pixel data offset", Bin.U32(d, 10))
                        .Add("Width", w).Add("Height", h).Add("Bit count", Bin.U16(d, 28));
                    return (w, h is { } hh ? Math.Abs(hh) : null);
                }
        }

        return (null, null);
    }

    private static (int? Width, int? Height) DescribeJpeg(byte[] d, ResultBuilder b)
    {
        var i = 2;
        while (i + 4 <= d.Length)
        {
            if (d[i] != 0xFF)
            {
                b.Warn($"Invalid JPEG marker at offset {i}.");
                break;
            }

            var marker = d[i + 1];
            if (marker == 0xFF)
            {
                i++;
                continue;
            }

            if (marker is 0xD8 or 0x01 or (>= 0xD0 and <= 0xD7))
            {
                i += 2;
                continue;
            }

            if (marker == 0xD9 || marker == 0xDA)
            {
                break;
            }

            var segmentLength = BinaryPrimitives.ReadUInt16BigEndian(d.AsSpan(i + 2));
            if (marker is >= 0xC0 and <= 0xCF and not 0xC4 and not 0xC8 and not 0xCC && i + 9 < d.Length)
            {
                var h = (int)BinaryPrimitives.ReadUInt16BigEndian(d.AsSpan(i + 5));
                var w = (int)BinaryPrimitives.ReadUInt16BigEndian(d.AsSpan(i + 7));
                b.Add("Width", w).Add("Height", h).Add("Precision", d[i + 4]).Add("Components", d[i + 9])
                    .Add("Process", marker == 0xC2 ? "Progressive" : $"SOF{marker - 0xC0}");
                return (w, h);
            }

            if (segmentLength < 2)
            {
                b.Warn($"Invalid JPEG segment length at offset {i}.");
                break;
            }

            i += 2 + segmentLength;
        }

        b.Warn("JPEG frame header (SOF) not found.");
        return (null, null);
    }

    private static string PngColorType(byte value) => value switch
    {
        0 => "0 (Grayscale)",
        2 => "2 (RGB)",
        3 => "3 (Indexed)",
        4 => "4 (Grayscale + alpha)",
        6 => "6 (RGBA)",
        _ => $"{value} (Unknown)",
    };
}

/// <summary>Analyzes encoded image formats (PNG, JPEG, GIF, BMP).</summary>
public sealed class ImageAnalyzer : IFormatAnalyzer
{
    /// <inheritdoc/>
    public string Name => "Image";

    /// <inheritdoc/>
    public bool CanAnalyze(ClipboardFormatEntry entry) =>
        Names.Is(entry, "PNG", "JFIF", "GIF", "JPEG", "JPG") ||
        entry.Name.StartsWith("image/", StringComparison.OrdinalIgnoreCase) ||
        entry.Name.StartsWith("public.png", StringComparison.OrdinalIgnoreCase) ||
        entry.Name.StartsWith("public.jpeg", StringComparison.OrdinalIgnoreCase) ||
        ImageSignatures.Detect(entry.Data) is not null;

    /// <inheritdoc/>
    public AnalysisResult Analyze(ClipboardFormatEntry entry)
    {
        var b = new ResultBuilder();
        var format = ImageSignatures.Detect(entry.Data);
        if (format is null)
        {
            b.Warn("Data does not start with a known image signature.");
            b.Summary = "Unknown image data";
            return b.Build(Name);
        }

        b.Add("Format", format).Add("Size", entry.Data.Length);
        var (w, h) = ImageSignatures.Describe(format, entry.Data, b);
        b.Image = new ImagePreview(entry.Data, format, w, h);
        b.Summary = w is not null && h is not null ? $"{format} {w} x {h}" : format;
        return b.Build(Name);
    }
}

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
