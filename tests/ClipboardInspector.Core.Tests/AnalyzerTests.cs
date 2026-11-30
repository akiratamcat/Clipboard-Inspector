using System.Buffers.Binary;
using System.Text;
using ClipboardInspector.Core.Analysis;
using ClipboardInspector.Core.Analysis.Analyzers;
using ClipboardInspector.Core.Analysis.Analyzers.Windows;
using ClipboardInspector.Core.Formats;
using ClipboardInspector.Core.Model;

namespace ClipboardInspector.Core.Tests;

public class AnalyzerTests
{
    private readonly AnalyzerRegistry _registry = AnalyzerRegistry.CreateDefault();

    private static string Prop(AnalysisResult r, string name) =>
        r.Properties.Single(p => p.Name == name).Value;

    [Fact]
    public void Text_unicode()
    {
        var r = _registry.Analyze(TestData.Entry(Win32ClipboardFormats.CF_UNICODETEXT, null, TestData.Utf16Z("こんにちは\r\nworld")));
        Assert.Equal("Text", r.Analyzer);
        Assert.Equal("こんにちは\r\nworld", r.Text);
        Assert.Equal("12", Prop(r, "Characters"));
        Assert.Equal("2", Prop(r, "Lines"));
        Assert.Equal("True", Prop(r, "NUL terminated"));
        Assert.Empty(r.Warnings);
    }

    [Fact]
    public void Text_without_terminator_warns()
    {
        var r = _registry.Analyze(TestData.Entry(Win32ClipboardFormats.CF_TEXT, null, "abc"u8.ToArray()));
        Assert.Contains(r.Warnings, w => w.Contains("NUL", StringComparison.Ordinal));
    }

    [Fact]
    public void Text_mime_name_is_supported()
    {
        var r = _registry.Analyze(TestData.Entry(null, "text/plain;charset=utf-8", "héllo"u8.ToArray()));
        Assert.Equal("Text", r.Analyzer);
        Assert.Equal("héllo", r.Text);
    }

    [Fact]
    public void Html_format_valid()
    {
        var r = _registry.Analyze(TestData.Named("HTML Format", TestData.HtmlFormat("<b>太字</b>")));
        Assert.Equal("HTML Format", r.Analyzer);
        Assert.Equal("<b>太字</b>", r.Text);
        Assert.Equal("0.9", Prop(r, "Version"));
        Assert.Equal("https://example.com/", Prop(r, "SourceURL"));
        Assert.Empty(r.Warnings);
        Assert.Contains("example.com", r.Summary, StringComparison.Ordinal);
    }

    [Fact]
    public void Html_format_bad_offsets_warns_and_falls_back_to_markers()
    {
        var text = "Version:0.9\r\nStartHTML:9999\r\nEndHTML:abc\r\nStartFragment:0000000500\r\nEndFragment:0000000100\r\n<html><!--StartFragment-->x<!--EndFragment--></html>";
        var r = _registry.Analyze(TestData.Named("HTML Format", Encoding.UTF8.GetBytes(text)));
        Assert.Contains(r.Warnings, w => w.Contains("StartHTML", StringComparison.Ordinal));
        Assert.Contains(r.Warnings, w => w.Contains("EndHTML", StringComparison.Ordinal));
        Assert.Contains(r.Warnings, w => w.Contains("comment markers", StringComparison.Ordinal));
        Assert.Equal("x", r.Text);
    }

    [Fact]
    public void Html_format_missing_headers()
    {
        var r = _registry.Analyze(TestData.Named("HTML Format", "<html>no header</html>"u8.ToArray()));
        Assert.Contains(r.Warnings, w => w.Contains("Version", StringComparison.Ordinal));
        Assert.Null(r.Text);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Hdrop_lists_files(bool wide)
    {
        var r = _registry.Analyze(TestData.Entry(Win32ClipboardFormats.CF_HDROP, null, TestData.Hdrop(wide, @"C:\a.txt", @"C:\dir\b.png")));
        Assert.Equal("CF_HDROP", r.Analyzer);
        Assert.Equal("2", Prop(r, "File count"));
        Assert.Equal(@"C:\a.txt", Prop(r, "File[0]"));
        Assert.Equal(@"C:\dir\b.png", Prop(r, "File[1]"));
        Assert.Equal(wide.ToString(), Prop(r, "fWide"));
        Assert.Empty(r.Warnings);
    }

    [Fact]
    public void Hdrop_invalid()
    {
        Assert.NotEmpty(_registry.Analyze(TestData.Entry(Win32ClipboardFormats.CF_HDROP, null, new byte[5])).Warnings);
        var bad = TestData.Hdrop(true, "x");
        BinaryPrimitives.WriteUInt32LittleEndian(bad, 9999);
        Assert.Contains(_registry.Analyze(TestData.Entry(Win32ClipboardFormats.CF_HDROP, null, bad)).Warnings, w => w.Contains("pFiles", StringComparison.Ordinal));
    }

    [Fact]
    public void FileName_formats()
    {
        Assert.Equal(@"C:\x.txt", _registry.Analyze(TestData.Named("FileNameW", TestData.Utf16Z(@"C:\x.txt"))).Text);
        Assert.Equal(@"C:\X.TXT", _registry.Analyze(TestData.Named("FileName", Encoding.ASCII.GetBytes("C:\\X.TXT\0"))).Text);
    }

    [Fact]
    public void Dib_32bpp_produces_bmp_preview()
    {
        var r = _registry.Analyze(TestData.Entry(Win32ClipboardFormats.CF_DIB, null, TestData.Dib32(3, 2)));
        Assert.Equal("DIB", r.Analyzer);
        Assert.Equal("3", Prop(r, "biWidth"));
        Assert.Equal("BI_RGB", Prop(r, "biCompression"));
        Assert.NotNull(r.Image);
        Assert.Equal("BMP", r.Image!.Format);
        Assert.Equal(3, r.Image.Width);
        Assert.Equal(2, r.Image.Height);
        var bmp = r.Image.EncodedData;
        Assert.Equal((byte)'B', bmp[0]);
        Assert.Equal(14 + 40, (int)BinaryPrimitives.ReadUInt32LittleEndian(bmp.AsSpan(10)));
        Assert.Equal(bmp.Length, (int)BinaryPrimitives.ReadUInt32LittleEndian(bmp.AsSpan(2)));
    }

    [Fact]
    public void Dib_bitfields_offset_includes_masks()
    {
        var bmp = DibAnalyzer.ToBmpFile(TestData.Dib32(1, 1, compression: 3))!;
        Assert.Equal(14 + 40 + 12, (int)BinaryPrimitives.ReadUInt32LittleEndian(bmp.AsSpan(10)));
    }

    [Fact]
    public void Dib_v5_header()
    {
        var r = _registry.Analyze(TestData.Entry(Win32ClipboardFormats.CF_DIBV5, null, TestData.Dib32(2, -2, compression: 3, headerSize: 124)));
        Assert.Contains("BITMAPV5HEADER", Prop(r, "Header"), StringComparison.Ordinal);
        Assert.Equal("0xFF000000", Prop(r, "AlphaMask"));
        Assert.Equal("LCS_sRGB", Prop(r, "CSType"));
        Assert.Contains("top-down", Prop(r, "biHeight"), StringComparison.Ordinal);
        Assert.Equal(14 + 124, (int)BinaryPrimitives.ReadUInt32LittleEndian(r.Image!.EncodedData.AsSpan(10)));
    }

    [Fact]
    public void Dib_8bpp_color_table()
    {
        var d = TestData.Dib32(1, 1);
        BinaryPrimitives.WriteUInt16LittleEndian(d.AsSpan(14), 8);
        var extended = d.Concat(new byte[1024]).ToArray();
        var bmp = DibAnalyzer.ToBmpFile(extended)!;
        Assert.Equal(14 + 40 + 1024, (int)BinaryPrimitives.ReadUInt32LittleEndian(bmp.AsSpan(10)));
        Assert.Null(DibAnalyzer.ToBmpFile(d)); // color table exceeds the data
    }

    [Fact]
    public void Dib_invalid_header()
    {
        var r = _registry.Analyze(TestData.Entry(Win32ClipboardFormats.CF_DIB, null, [1, 2, 3]));
        Assert.Equal("Invalid DIB", r.Summary);
        Assert.Null(r.Image);
    }

    [Fact]
    public void Png_by_name()
    {
        var r = _registry.Analyze(TestData.Named("PNG", TestData.Png1x1));
        Assert.Equal("Image", r.Analyzer);
        Assert.Equal("1", Prop(r, "Width"));
        Assert.Equal("6 (RGBA)", Prop(r, "Color type"));
        Assert.Equal("PNG", r.Image!.Format);
    }

    [Fact]
    public void Gif_and_jpeg_dimensions()
    {
        var gif = _registry.Analyze(TestData.Named("GIF", TestData.Gif1x1));
        Assert.Equal("GIF89a", Prop(gif, "Version"));
        var jpeg = _registry.Analyze(TestData.Named("JFIF", TestData.JpegHeader));
        Assert.Equal("2", Prop(jpeg, "Width"));
        Assert.Equal("3", Prop(jpeg, "Height"));
        Assert.Equal("3", Prop(jpeg, "Components"));
    }

    [Fact]
    public void Image_name_with_wrong_signature_warns()
    {
        var r = _registry.Analyze(TestData.Named("PNG", [1, 2, 3, 4]));
        Assert.NotEmpty(r.Warnings);
        Assert.Null(r.Image);
    }

    [Fact]
    public void Image_detected_by_signature_in_unknown_format()
    {
        var r = _registry.Analyze(TestData.Named("My Private Image", TestData.Png1x1));
        Assert.Equal("Image", r.Analyzer);
    }

    [Fact]
    public void Locale()
    {
        var r = _registry.Analyze(TestData.Entry(Win32ClipboardFormats.CF_LOCALE, null, TestData.UInt32(0x0411)));
        Assert.Contains("ja-JP", Prop(r, "Culture"), StringComparison.Ordinal);
        Assert.Contains("0x0411", Prop(r, "LCID"), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(1u, "DROPEFFECT_COPY")]
    [InlineData(2u, "DROPEFFECT_MOVE")]
    [InlineData(5u, "DROPEFFECT_COPY | DROPEFFECT_LINK")]
    [InlineData(0u, "DROPEFFECT_NONE")]
    [InlineData(0x80000010u, "DROPEFFECT_SCROLL | 0x10")]
    public void DropEffect(uint value, string expected)
    {
        var r = _registry.Analyze(TestData.Named("Preferred DropEffect", TestData.UInt32(value)));
        Assert.Equal("DropEffect", r.Analyzer);
        Assert.Equal(expected, Prop(r, "Flags"));
    }

    [Fact]
    public void Rtf_extracts_text_and_header()
    {
        var rtf = @"{\rtf1\ansi\ansicpg932\deff0{\fonttbl{\f0 MS Gothic;}}{\*\generator Riched20 10.0;}\pard Hello \b bold\b0\par \u12354?\'82\'a2 end\par}";
        var r = _registry.Analyze(TestData.Named("Rich Text Format", Encoding.ASCII.GetBytes(rtf)));
        Assert.Equal("RTF", r.Analyzer);
        Assert.Equal("1", Prop(r, "Version"));
        Assert.Equal("ansi", Prop(r, "Charset"));
        Assert.Equal("932", Prop(r, "ANSI code page"));
        Assert.Equal("Riched20 10.0", Prop(r, "Generator"));
        Assert.Equal("Hello bold\nあい end", r.Text);
    }

    [Fact]
    public void Url_formats()
    {
        var r = _registry.Analyze(TestData.Named("UniformResourceLocatorW", TestData.Utf16Z("https://example.com/a")));
        Assert.Equal("URL", r.Analyzer);
        Assert.Equal("https://example.com/a", Prop(r, "URL[0]"));

        var list = _registry.Analyze(TestData.Entry(null, "text/uri-list", "# comment\r\nfile:///a\r\nfile:///b\r\n"u8.ToArray()));
        Assert.Equal("2", Prop(list, "URL count"));
    }

    [Fact]
    public void Bitmap_handle_structure()
    {
        var d = new byte[32];
        BinaryPrimitives.WriteInt32LittleEndian(d.AsSpan(4), 640);
        BinaryPrimitives.WriteInt32LittleEndian(d.AsSpan(8), 480);
        BinaryPrimitives.WriteUInt16LittleEndian(d.AsSpan(18), 32);
        var r = _registry.Analyze(TestData.Entry(Win32ClipboardFormats.CF_BITMAP, null, d));
        Assert.Equal("BITMAP", r.Analyzer);
        Assert.Equal("640", Prop(r, "bmWidth"));
        Assert.Equal("32", Prop(r, "bmBitsPixel"));
    }

    [Fact]
    public void Enhanced_metafile_header()
    {
        var d = new byte[108];
        BinaryPrimitives.WriteUInt32LittleEndian(d, 1);
        BinaryPrimitives.WriteUInt32LittleEndian(d.AsSpan(4), 108);
        BinaryPrimitives.WriteInt32LittleEndian(d.AsSpan(16), 100);
        BinaryPrimitives.WriteUInt32LittleEndian(d.AsSpan(40), EnhMetaFileAnalyzer.EmfSignature);
        BinaryPrimitives.WriteUInt32LittleEndian(d.AsSpan(48), 108);
        BinaryPrimitives.WriteUInt32LittleEndian(d.AsSpan(52), 3);
        BinaryPrimitives.WriteUInt32LittleEndian(d.AsSpan(60), 4); // nDescription
        BinaryPrimitives.WriteUInt32LittleEndian(d.AsSpan(64), 88); // offDescription
        Encoding.Unicode.GetBytes("ab\0c").CopyTo(d, 88);
        var r = _registry.Analyze(TestData.Entry(Win32ClipboardFormats.CF_ENHMETAFILE, null, d));
        Assert.Equal("EMF", r.Analyzer);
        Assert.Equal("3", Prop(r, "nRecords"));
        Assert.Equal("ab/c", Prop(r, "Description"));
        Assert.Empty(r.Warnings);
    }

    [Fact]
    public void Palette_entries()
    {
        var r = _registry.Analyze(TestData.Entry(Win32ClipboardFormats.CF_PALETTE, null, [0xFF, 0x00, 0x80, 0x00, 1, 2, 3, 4]));
        Assert.Equal("2", Prop(r, "Entry count"));
        Assert.Equal("#FF0080 flags=0x00", Prop(r, "Entry[0]"));
    }

    [Fact]
    public void Metafilepict()
    {
        var d = new byte[24];
        BinaryPrimitives.WriteInt32LittleEndian(d, 8);
        BinaryPrimitives.WriteInt32LittleEndian(d.AsSpan(4), 1000);
        var r = _registry.Analyze(TestData.Entry(Win32ClipboardFormats.CF_METAFILEPICT, null, d));
        Assert.Equal("8 (MM_ANISOTROPIC)", Prop(r, "mm"));
    }

    [Theory]
    [InlineData(new byte[] { 0x50, 0x4B, 0x03, 0x04, 0 }, "ZIP")]
    [InlineData(new byte[] { 0x25, 0x50, 0x44, 0x46, 0x2D, 0x31 }, "PDF")]
    [InlineData(new byte[] { 0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1 }, "OLE")]
    [InlineData(new byte[] { 0x3C, 0x3F, 0x78, 0x6D, 0x6C, 0x20 }, "XML")]
    [InlineData(new byte[] { 0x7B, 0x22, 0x61, 0x22, 0x3A, 0x31, 0x7D, 0 }, "JSON")]
    [InlineData(new byte[] { 0x01, 0x02, 0x03, 0x00, 0x05 }, "Binary")]
    [InlineData(new byte[] { 0x68, 0x00, 0x69, 0x00, 0x21, 0x00 }, "UTF-16LE")]
    [InlineData(new byte[0], "Empty")]
    public void Sniffer_detects_content(byte[] data, string expected)
    {
        var r = _registry.Analyze(TestData.Named("Unknown Custom", data));
        Assert.Equal("Signature", r.Analyzer);
        Assert.Contains(expected, r.Summary, StringComparison.Ordinal);
    }

    [Fact]
    public void Sniffer_does_not_treat_text_starting_with_BM_as_bitmap()
    {
        var r = _registry.Analyze(TestData.Named("Custom", Encoding.ASCII.GetBytes("BMW is a car brand made in Germany.")));
        Assert.Contains("text", r.Summary, StringComparison.Ordinal);
    }

    [Fact]
    public void Unreadable_entries_are_not_analyzed()
    {
        var entry = TestData.Entry(0x0200, null, [], status: EntryStatus.Unreadable) with { Message = "Private" };
        var r = _registry.Analyze(entry);
        Assert.Equal("None", r.Analyzer);
        Assert.Equal("Private", r.Summary);
        Assert.Null(r.Error);

        var error = _registry.Analyze(entry with { Status = EntryStatus.Error, Message = "boom" });
        Assert.Equal("boom", error.Error);
    }

    [Fact]
    public void Truncated_entries_get_a_warning()
    {
        var entry = TestData.Entry(Win32ClipboardFormats.CF_UNICODETEXT, null, TestData.Utf16Z("a"), status: EntryStatus.Truncated);
        Assert.Contains(_registry.Analyze(entry).Warnings, w => w.Contains("truncated", StringComparison.Ordinal));
    }

    [Fact]
    public void Throwing_analyzer_is_reported_as_error()
    {
        var registry = new AnalyzerRegistry([new ThrowingAnalyzer()], new SignatureSniffer());
        var r = registry.Analyze(TestData.Named("x", [1]));
        Assert.Equal("Throwing", r.Analyzer);
        Assert.Contains("InvalidOperationException", r.Error, StringComparison.Ordinal);
    }

    [Fact]
    public void Select_skips_analyzer_whose_CanAnalyze_throws()
    {
        var registry = new AnalyzerRegistry([new ThrowingAnalyzer { ThrowInCanAnalyze = true }], new SignatureSniffer());
        Assert.IsType<SignatureSniffer>(registry.Select(TestData.Named("x", [1])));
    }

    [Theory]
    [InlineData(Win32ClipboardFormats.CF_TEXT)]
    [InlineData(Win32ClipboardFormats.CF_UNICODETEXT)]
    [InlineData(Win32ClipboardFormats.CF_HDROP)]
    [InlineData(Win32ClipboardFormats.CF_DIB)]
    [InlineData(Win32ClipboardFormats.CF_DIBV5)]
    [InlineData(Win32ClipboardFormats.CF_LOCALE)]
    [InlineData(Win32ClipboardFormats.CF_METAFILEPICT)]
    public void Entries_without_a_Win32_format_id_are_not_matched_by_Windows_ids(uint id)
    {
        // Readers for other platforms leave Win32FormatId null (even when they have numeric ids such as X11
        // atoms), so analyzers keyed on CF_* identifiers must not pick these entries up.
        var data = Enumerable.Repeat((byte)0x41, 64).ToArray();
        var windows = TestData.Entry(id, null, data);
        var other = windows with { Win32FormatId = null, Name = "x-test/format", Kind = FormatKind.Unclassified, Storage = StorageKind.Bytes };

        Assert.IsNotType<SignatureSniffer>(AnalyzerRegistry.CreateDefault().Select(windows));
        Assert.IsType<SignatureSniffer>(AnalyzerRegistry.CreateDefault().Select(other));
    }

    private sealed class ThrowingAnalyzer : IFormatAnalyzer
    {
        public bool ThrowInCanAnalyze { get; init; }

        public string Name => "Throwing";

        public bool CanAnalyze(ClipboardFormatEntry entry) => ThrowInCanAnalyze ? throw new InvalidOperationException() : true;

        public AnalysisResult Analyze(ClipboardFormatEntry entry) => throw new InvalidOperationException("bad");
    }
}

/// <summary>NFR-04: malformed data must never escape as an exception.</summary>
public class RobustnessTests
{
    public static TheoryData<uint?, string> Formats() => new()
    {
        { Win32ClipboardFormats.CF_TEXT, "CF_TEXT" },
        { Win32ClipboardFormats.CF_UNICODETEXT, "CF_UNICODETEXT" },
        { Win32ClipboardFormats.CF_HDROP, "CF_HDROP" },
        { Win32ClipboardFormats.CF_DIB, "CF_DIB" },
        { Win32ClipboardFormats.CF_DIBV5, "CF_DIBV5" },
        { Win32ClipboardFormats.CF_LOCALE, "CF_LOCALE" },
        { Win32ClipboardFormats.CF_METAFILEPICT, "CF_METAFILEPICT" },
        { Win32ClipboardFormats.CF_BITMAP, "CF_BITMAP" },
        { Win32ClipboardFormats.CF_ENHMETAFILE, "CF_ENHMETAFILE" },
        { Win32ClipboardFormats.CF_PALETTE, "CF_PALETTE" },
        { 0xC001, "HTML Format" },
        { 0xC002, "Rich Text Format" },
        { 0xC003, "PNG" },
        { 0xC004, "JFIF" },
        { 0xC005, "GIF" },
        { 0xC006, "FileNameW" },
        { 0xC007, "UniformResourceLocatorW" },
        { 0xC008, "Preferred DropEffect" },
        { null, "text/x-moz-url" },
        { 0xC009, "Something" },
    };

    [Theory]
    [MemberData(nameof(Formats))]
    public void Random_and_truncated_data_never_throws(uint? id, string name)
    {
        var registry = AnalyzerRegistry.CreateDefault();
        var random = new Random(12345);
        var seeds = new List<byte[]>
        {
            TestData.HtmlFormat("<p>x</p>"),
            TestData.Dib32(4, 4, 3, 124),
            TestData.Hdrop(true, "a", "b"),
            TestData.Png1x1,
            TestData.JpegHeader,
            Encoding.ASCII.GetBytes(@"{\rtf1\ansi{\fonttbl{\f0 A;}}\u-200?\'zz\'8"),
        };

        for (var i = 0; i < 200; i++)
        {
            var data = new byte[random.Next(0, 300)];
            random.NextBytes(data);
            seeds.Add(data);
        }

        foreach (var seed in seeds.ToArray())
        {
            for (var cut = 0; cut < Math.Min(seed.Length, 64); cut += 7)
            {
                seeds.Add(seed[..cut]);
            }
        }

        foreach (var data in seeds)
        {
            var entry = TestData.Entry(id, name, data);
            var result = registry.Analyze(entry);
            Assert.Null(result.Error);
        }
    }
}
