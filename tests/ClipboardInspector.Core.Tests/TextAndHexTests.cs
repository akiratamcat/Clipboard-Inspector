using System.Text;
using ClipboardInspector.Core.Formats;
using ClipboardInspector.Core.Model;
using ClipboardInspector.Core.Text;

namespace ClipboardInspector.Core.Tests;

public class HexDumpFormatterTests
{
    [Fact]
    public void Formats_offset_hex_and_ascii_columns()
    {
        var text = HexDumpFormatter.Format("Hello, World!\0\x01\x7F"u8.ToArray());
        Assert.Equal(
            "00000000  48 65 6C 6C 6F 2C 20 57  6F 72 6C 64 21 00 01 7F  |Hello, World!...|\n",
            text);
    }

    [Fact]
    public void Pads_partial_last_line()
    {
        var lines = HexDumpFormatter.Format(new byte[18]).Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(2, lines.Length);
        Assert.StartsWith("00000010  00 00 ", lines[1], StringComparison.Ordinal);
        Assert.Equal(lines[0].IndexOf('|', StringComparison.Ordinal), lines[1].IndexOf('|', StringComparison.Ordinal));
        Assert.EndsWith("|..|", lines[1], StringComparison.Ordinal);
    }

    [Fact]
    public void Empty_input_gives_empty_output() => Assert.Equal(string.Empty, HexDumpFormatter.Format([]));

    [Fact]
    public void Notes_bytes_beyond_the_limit()
    {
        var text = HexDumpFormatter.Format(new byte[100], 32);
        var lines = text.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(3, lines.Length);
        Assert.Contains("68", lines[2], StringComparison.Ordinal);
        Assert.Contains("100", lines[2], StringComparison.Ordinal);
    }

    [Fact]
    public void Default_limit_is_64_KiB()
    {
        var text = HexDumpFormatter.Format(new byte[(64 * 1024) + 16]);
        Assert.Equal(4097, text.Split('\n', StringSplitOptions.RemoveEmptyEntries).Length);
    }
}

public class TextDecoderTests
{
    [Fact]
    public void Utf16_stops_at_terminator()
    {
        var bytes = Encoding.Unicode.GetBytes("あいう\0garbage");
        var decoded = TextDecoder.Decode(bytes, TextEncodingKind.Utf16LE);
        Assert.Equal("あいう", decoded.Text);
        Assert.True(decoded.HasTerminator);
    }

    [Fact]
    public void Utf16_terminator_is_aligned_to_code_units()
    {
        // 'Ā' (U+0100) is 00 01 in UTF-16LE; the 00 00 straddling two units must not be treated as NUL.
        var bytes = new byte[] { 0x41, 0x00, 0x00, 0x01, 0x42, 0x00 };
        Assert.Equal("AĀB", TextDecoder.Decode(bytes, TextEncodingKind.Utf16LE).Text);
    }

    [Fact]
    public void Utf8_bom_is_skipped()
    {
        var decoded = TextDecoder.Decode([0xEF, 0xBB, 0xBF, (byte)'a'], TextEncodingKind.Utf8);
        Assert.Equal("a", decoded.Text);
        Assert.Equal(3, decoded.BomLength);
        Assert.False(decoded.HasTerminator);
    }

    [Fact]
    public void Utf16BE_is_supported()
    {
        Assert.Equal("Hi", TextDecoder.Decode([0xFE, 0xFF, 0x00, 0x48, 0x00, 0x69], TextEncodingKind.Utf16BE).Text);
    }

    [Fact]
    public void Latin1_maps_bytes_directly() =>
        Assert.Equal("é", TextDecoder.Decode([0xE9], TextEncodingKind.Latin1).Text);

    [Fact]
    public void Ansi_and_oem_encodings_are_available()
    {
        Assert.NotNull(TextDecoder.GetEncoding(TextEncodingKind.Ansi));
        Assert.NotNull(TextDecoder.GetEncoding(TextEncodingKind.Oem));
        Assert.Equal("abc", TextDecoder.Decode("abc\0"u8, TextEncodingKind.Ansi).Text);
    }

    [Fact]
    public void Long_input_is_truncated()
    {
        var decoded = TextDecoder.Decode(new byte[10].AsSpan().ToArray().Select(_ => (byte)'x').ToArray(), TextEncodingKind.Utf8, 4);
        Assert.Equal("xxxx", decoded.Text);
        Assert.True(decoded.IsTruncated);
    }

    [Fact]
    public void Odd_length_utf16_drops_last_byte()
    {
        Assert.Equal("A", TextDecoder.Decode([0x41, 0x00, 0x42], TextEncodingKind.Utf16LE).Text);
    }

    [Theory]
    [InlineData(Win32ClipboardFormats.CF_UNICODETEXT, null, TextEncodingKind.Utf16LE)]
    [InlineData(Win32ClipboardFormats.CF_TEXT, null, TextEncodingKind.Ansi)]
    [InlineData(Win32ClipboardFormats.CF_OEMTEXT, null, TextEncodingKind.Oem)]
    [InlineData(0xC001u, "HTML Format", TextEncodingKind.Utf8)]
    [InlineData(0xC002u, "Rich Text Format", TextEncodingKind.Utf8)]
    [InlineData(0xC003u, "FileNameW", TextEncodingKind.Utf16LE)]
    [InlineData(0xC004u, "FileName", TextEncodingKind.Ansi)]
    public void Default_encoding_depends_on_format(uint id, string? name, TextEncodingKind expected)
    {
        Assert.Equal(expected, TextDecoder.DefaultFor(TestData.Entry(id, name, [])));
    }

    [Fact]
    public void Default_encoding_detects_utf16_pattern_for_unknown_formats()
    {
        var entry = TestData.Named("Custom", Encoding.Unicode.GetBytes("hello world"));
        Assert.Equal(TextEncodingKind.Utf16LE, TextDecoder.DefaultFor(entry));
        Assert.Equal(TextEncodingKind.Utf8, TextDecoder.DefaultFor(TestData.Named("Custom", "hello"u8.ToArray())));
    }

    [Theory]
    [InlineData(new byte[] { 0xFF, 0xFE, 0x41, 0x00 }, TextEncodingKind.Utf16LE)]
    [InlineData(new byte[] { 0xFE, 0xFF, 0x00, 0x41 }, TextEncodingKind.Utf16BE)]
    [InlineData(new byte[] { 0xEF, 0xBB, 0xBF, 0x41 }, TextEncodingKind.Utf8)]
    public void Detect_uses_bom(byte[] data, TextEncodingKind expected) => Assert.Equal(expected, TextDecoder.Detect(data));
}

public class SelectableEncodingTests
{
    [Fact]
    public void Ansi_and_Oem_are_offered_only_on_Windows()
    {
        Assert.Equal(Enum.GetValues<TextEncodingKind>(), TextDecoder.GetSelectableEncodings(isWindows: true));

        var others = TextDecoder.GetSelectableEncodings(isWindows: false);
        Assert.DoesNotContain(TextEncodingKind.Ansi, others);
        Assert.DoesNotContain(TextEncodingKind.Oem, others);
        Assert.Contains(TextEncodingKind.Utf8, others);
        Assert.Contains(TextEncodingKind.Utf16LE, others);
        Assert.Contains(TextEncodingKind.Latin1, others);
    }
}

public class Win32ClipboardFormatsTests
{
    [Theory]
    [InlineData(13u, FormatKind.Standard)]
    [InlineData(0x0081u, FormatKind.Standard)]
    [InlineData(0x0200u, FormatKind.Win32Private)]
    [InlineData(0x02FFu, FormatKind.Win32Private)]
    [InlineData(0x0300u, FormatKind.GdiObject)]
    [InlineData(0x03FFu, FormatKind.GdiObject)]
    [InlineData(0xC000u, FormatKind.Registered)]
    [InlineData(0xFFFFu, FormatKind.Registered)]
    [InlineData(0x0042u, FormatKind.Other)]
    public void Classify(uint id, FormatKind expected) => Assert.Equal(expected, Win32ClipboardFormats.Classify(id));

    [Theory]
    [InlineData(2u, StorageKind.GdiBitmap)]
    [InlineData(0x82u, StorageKind.GdiBitmap)]
    [InlineData(14u, StorageKind.GdiEnhancedMetafile)]
    [InlineData(0x8Eu, StorageKind.GdiEnhancedMetafile)]
    [InlineData(9u, StorageKind.GdiPalette)]
    [InlineData(0x80u, StorageKind.None)]
    [InlineData(0x250u, StorageKind.None)]
    [InlineData(0x350u, StorageKind.None)]
    [InlineData(13u, StorageKind.Bytes)]
    [InlineData(0xC100u, StorageKind.Bytes)]
    public void Storage(uint id, StorageKind expected) => Assert.Equal(expected, Win32ClipboardFormats.GetStorage(id));

    [Fact]
    public void Unreadable_reasons()
    {
        Assert.NotNull(Win32ClipboardFormats.GetUnreadableReason(0x0200));
        Assert.NotNull(Win32ClipboardFormats.GetUnreadableReason(0x0300));
        Assert.NotNull(Win32ClipboardFormats.GetUnreadableReason(0x0080));
        Assert.Null(Win32ClipboardFormats.GetUnreadableReason(13));
    }

    [Fact]
    public void Names()
    {
        Assert.Equal("CF_UNICODETEXT", Win32ClipboardFormats.GetStandardName(13));
        Assert.Null(Win32ClipboardFormats.GetStandardName(0xC000));
        Assert.Equal("Private 0x0201", Win32ClipboardFormats.GetFallbackName(0x0201));
        Assert.Equal("GDI object 0x0301", Win32ClipboardFormats.GetFallbackName(0x0301));
        Assert.Equal("Unknown 0x0042", Win32ClipboardFormats.GetFallbackName(0x0042));
    }

    [Fact]
    public void Entry_display_helpers()
    {
        var entry = TestData.Entry(13, null, [1, 2]);
        Assert.Equal("13 (0x000D)", entry.Win32FormatIdDisplay);
        Assert.Equal("0x000D", entry.Win32FormatIdHex);
        Assert.True(entry.HasData);

        var noId = entry with { Win32FormatId = null, Status = EntryStatus.Unreadable };
        Assert.Equal(string.Empty, noId.Win32FormatIdDisplay);
        Assert.Null(noId.Win32FormatIdHex);
        Assert.False(noId.HasData);
    }

    [Fact]
    public void Snapshot_total_ignores_unknown_sizes()
    {
        var s = new ClipboardSnapshot(DateTimeOffset.Now, "Test", null, null,
            [TestData.Entry(13, null, new byte[10]), TestData.Entry(1, null, new byte[5]) with { OriginalSize = -1 }]);
        Assert.Equal(10, s.TotalSize);
    }
}
