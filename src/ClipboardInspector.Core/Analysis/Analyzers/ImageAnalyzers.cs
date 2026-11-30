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
        FormatNames.Is(entry, "PNG", "JFIF", "GIF", "JPEG", "JPG") ||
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
