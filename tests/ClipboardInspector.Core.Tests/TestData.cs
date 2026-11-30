using System.Buffers.Binary;
using System.Globalization;
using System.Text;
using ClipboardInspector.Core.Formats;
using ClipboardInspector.Core.Model;

namespace ClipboardInspector.Core.Tests;

/// <summary>Builders for test clipboard data.</summary>
internal static class TestData
{
    public static ClipboardFormatEntry Entry(uint? id, string? name, byte[] data, StorageKind? storage = null, EntryStatus status = EntryStatus.Ok) =>
        new(
            0,
            id,
            name ?? (id is { } i ? Win32ClipboardFormats.GetStandardName(i) ?? Win32ClipboardFormats.GetFallbackName(i) : "test"),
            id is { } k ? Win32ClipboardFormats.Classify(k) : FormatKind.Unclassified,
            storage ?? (id is { } s ? Win32ClipboardFormats.GetStorage(s) : StorageKind.Bytes),
            data.Length,
            data,
            status);

    public static ClipboardFormatEntry Named(string name, byte[] data) => Entry(0xC123, name, data);

    public static byte[] Utf16Z(string text) => Encoding.Unicode.GetBytes(text + "\0");

    public static byte[] Utf8Z(string text) => Encoding.UTF8.GetBytes(text + "\0");

    /// <summary>Builds a CF_HTML payload with correct offsets.</summary>
    public static byte[] HtmlFormat(string fragment, string? sourceUrl = "https://example.com/")
    {
        const string header =
            "Version:0.9\r\nStartHTML:{0:D10}\r\nEndHTML:{1:D10}\r\nStartFragment:{2:D10}\r\nEndFragment:{3:D10}\r\n";
        var sourceLine = sourceUrl is null ? string.Empty : $"SourceURL:{sourceUrl}\r\n";
        var prefix = "<html><body>\r\n<!--StartFragment-->";
        var suffix = "<!--EndFragment-->\r\n</body></html>";
        var headerLength = string.Format(CultureInfo.InvariantCulture, header, 0, 0, 0, 0).Length + sourceLine.Length;
        var startHtml = headerLength;
        var startFragment = startHtml + Encoding.UTF8.GetByteCount(prefix);
        var endFragment = startFragment + Encoding.UTF8.GetByteCount(fragment);
        var endHtml = endFragment + Encoding.UTF8.GetByteCount(suffix);
        var text = string.Format(CultureInfo.InvariantCulture, header, startHtml, endHtml, startFragment, endFragment)
                   + sourceLine + prefix + fragment + suffix;
        return Encoding.UTF8.GetBytes(text);
    }

    /// <summary>Builds a 32bpp BI_RGB BITMAPINFOHEADER DIB.</summary>
    public static byte[] Dib32(int width, int height, uint compression = 0, int headerSize = 40)
    {
        var masks = compression == 3 && headerSize == 40 ? 12 : 0;
        var pixels = width * Math.Abs(height) * 4;
        var d = new byte[headerSize + masks + pixels];
        var s = d.AsSpan();
        BinaryPrimitives.WriteInt32LittleEndian(s, headerSize);
        BinaryPrimitives.WriteInt32LittleEndian(s[4..], width);
        BinaryPrimitives.WriteInt32LittleEndian(s[8..], height);
        BinaryPrimitives.WriteUInt16LittleEndian(s[12..], 1);
        BinaryPrimitives.WriteUInt16LittleEndian(s[14..], 32);
        BinaryPrimitives.WriteUInt32LittleEndian(s[16..], compression);
        BinaryPrimitives.WriteInt32LittleEndian(s[20..], pixels);
        if (compression == 3)
        {
            BinaryPrimitives.WriteUInt32LittleEndian(s[40..], 0x00FF0000);
            BinaryPrimitives.WriteUInt32LittleEndian(s[44..], 0x0000FF00);
            BinaryPrimitives.WriteUInt32LittleEndian(s[48..], 0x000000FF);
            if (headerSize >= 56)
            {
                BinaryPrimitives.WriteUInt32LittleEndian(s[52..], 0xFF000000);
            }
        }

        if (headerSize >= 108)
        {
            BinaryPrimitives.WriteUInt32LittleEndian(s[56..], 0x73524742); // LCS_sRGB
        }

        for (var i = headerSize + masks; i < d.Length; i++)
        {
            d[i] = 0x80;
        }

        return d;
    }

    /// <summary>A valid 1x1 PNG image.</summary>
    public static byte[] Png1x1 { get; } = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==");

    /// <summary>A valid 1x1 GIF image.</summary>
    public static byte[] Gif1x1 { get; } = Convert.FromBase64String("R0lGODlhAQABAIAAAP///wAAACH5BAEAAAAALAAAAAABAAEAAAICRAEAOw==");

    /// <summary>A minimal JPEG header with an SOF0 segment (2x3, 3 components).</summary>
    public static byte[] JpegHeader { get; } =
    [
        0xFF, 0xD8, // SOI
        0xFF, 0xE0, 0x00, 0x10, (byte)'J', (byte)'F', (byte)'I', (byte)'F', 0x00, 0x01, 0x01, 0x00, 0x00, 0x01, 0x00, 0x01, 0x00, 0x00, // APP0
        0xFF, 0xC0, 0x00, 0x11, 0x08, 0x00, 0x03, 0x00, 0x02, 0x03, 0x01, 0x22, 0x00, 0x02, 0x11, 0x01, 0x03, 0x11, 0x01, // SOF0 h=3 w=2
        0xFF, 0xD9,
    ];

    /// <summary>Builds a CF_HDROP payload.</summary>
    public static byte[] Hdrop(bool wide, params string[] files)
    {
        var encoding = wide ? Encoding.Unicode : Encoding.Latin1;
        var terminator = wide ? 2 : 1;
        using var ms = new MemoryStream();
        var header = new byte[20];
        BinaryPrimitives.WriteUInt32LittleEndian(header, 20);
        BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(16), wide ? 1u : 0u);
        ms.Write(header);
        foreach (var f in files)
        {
            ms.Write(encoding.GetBytes(f));
            ms.Write(new byte[terminator]);
        }

        ms.Write(new byte[terminator]);
        return ms.ToArray();
    }

    public static byte[] UInt32(uint value)
    {
        var b = new byte[4];
        BinaryPrimitives.WriteUInt32LittleEndian(b, value);
        return b;
    }
}
