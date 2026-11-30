using System.Globalization;
using System.Text;
using ClipboardInspector.Core.Formats;
using ClipboardInspector.Core.Model;

namespace ClipboardInspector.Core.Text;

/// <summary>Text encodings the user can choose from.</summary>
public enum TextEncodingKind
{
    /// <summary>UTF-8.</summary>
    Utf8,

    /// <summary>UTF-16 little endian.</summary>
    Utf16LE,

    /// <summary>UTF-16 big endian.</summary>
    Utf16BE,

    /// <summary>The system ANSI code page (Windows only).</summary>
    Ansi,

    /// <summary>The system OEM code page (Windows only).</summary>
    Oem,

    /// <summary>ISO-8859-1.</summary>
    Latin1,
}

/// <summary>Result of decoding bytes as text.</summary>
/// <param name="Text">Decoded text.</param>
/// <param name="IsTruncated">True when the input was longer than the limit.</param>
/// <param name="HasTerminator">True when a NUL terminator was found.</param>
/// <param name="BomLength">Length of the byte order mark that was skipped.</param>
public sealed record DecodedText(string Text, bool IsTruncated, bool HasTerminator, int BomLength);

/// <summary>Decodes clipboard data as text.</summary>
public static class TextDecoder
{
    /// <summary>Default maximum number of bytes decoded for display (1 MiB).</summary>
    public const int DefaultMaxBytes = 1024 * 1024;

    static TextDecoder()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    }

    /// <summary>Gets the .NET encoding for <paramref name="kind"/>.</summary>
    public static Encoding GetEncoding(TextEncodingKind kind) => kind switch
    {
        TextEncodingKind.Utf8 => new UTF8Encoding(false, false),
        TextEncodingKind.Utf16LE => new UnicodeEncoding(false, false, false),
        TextEncodingKind.Utf16BE => new UnicodeEncoding(true, false, false),
        TextEncodingKind.Ansi => GetCodePage(CultureInfo.CurrentCulture.TextInfo.ANSICodePage),
        TextEncodingKind.Oem => GetCodePage(CultureInfo.CurrentCulture.TextInfo.OEMCodePage),
        TextEncodingKind.Latin1 => Encoding.Latin1,
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    /// <summary>
    /// Returns the encodings the user can choose. <see cref="TextEncodingKind.Ansi"/> and <see cref="TextEncodingKind.Oem"/>
    /// are Windows code page concepts and are offered only on Windows.
    /// </summary>
    public static IReadOnlyList<TextEncodingKind> GetSelectableEncodings(bool isWindows) =>
        isWindows
            ? Enum.GetValues<TextEncodingKind>()
            : [.. Enum.GetValues<TextEncodingKind>().Where(k => k is not (TextEncodingKind.Ansi or TextEncodingKind.Oem))];

    /// <summary>Returns the size in bytes of one code unit for <paramref name="kind"/>.</summary>
    public static int GetUnitSize(TextEncodingKind kind) =>
        kind is TextEncodingKind.Utf16LE or TextEncodingKind.Utf16BE ? 2 : 1;

    /// <summary>Chooses the most likely encoding for a clipboard format.</summary>
    public static TextEncodingKind DefaultFor(ClipboardFormatEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        switch (entry.Win32FormatId)
        {
            case Win32ClipboardFormats.CF_UNICODETEXT:
                return TextEncodingKind.Utf16LE;
            case Win32ClipboardFormats.CF_TEXT:
            case Win32ClipboardFormats.CF_DSPTEXT:
                return TextEncodingKind.Ansi;
            case Win32ClipboardFormats.CF_OEMTEXT:
                return TextEncodingKind.Oem;
        }

        var name = entry.Name;
        if (name.Equals("HTML Format", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("Rich Text Format", StringComparison.OrdinalIgnoreCase))
        {
            return TextEncodingKind.Utf8;
        }

        if (name is "FileNameW" or "UniformResourceLocatorW")
        {
            return TextEncodingKind.Utf16LE;
        }

        if (name is "FileName" or "UniformResourceLocator")
        {
            return TextEncodingKind.Ansi;
        }

        return Detect(entry.Data);
    }

    /// <summary>Guesses an encoding from the bytes (BOM or UTF-16 pattern); UTF-8 otherwise.</summary>
    public static TextEncodingKind Detect(ReadOnlySpan<byte> data)
    {
        if (data.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xFE]))
        {
            return TextEncodingKind.Utf16LE;
        }

        if (data.StartsWith((ReadOnlySpan<byte>)[0xFE, 0xFF]))
        {
            return TextEncodingKind.Utf16BE;
        }

        if (data.StartsWith((ReadOnlySpan<byte>)[0xEF, 0xBB, 0xBF]))
        {
            return TextEncodingKind.Utf8;
        }

        return LooksLikeUtf16LE(data) ? TextEncodingKind.Utf16LE : TextEncodingKind.Utf8;
    }

    /// <summary>Returns true when most odd bytes are zero and most even bytes are not (typical of ASCII-range UTF-16LE).</summary>
    public static bool LooksLikeUtf16LE(ReadOnlySpan<byte> data)
    {
        var length = Math.Min(data.Length, 4096) & ~1;
        if (length < 4)
        {
            return false;
        }

        int oddZero = 0, evenNonZero = 0, pairs = length / 2;
        for (var i = 0; i < length; i += 2)
        {
            if (data[i] != 0)
            {
                evenNonZero++;
            }

            if (data[i + 1] == 0)
            {
                oddZero++;
            }
        }

        return oddZero >= pairs * 0.7 && evenNonZero >= pairs * 0.5;
    }

    /// <summary>Decodes <paramref name="data"/>, skipping a matching BOM and stopping at the first NUL.</summary>
    public static DecodedText Decode(ReadOnlySpan<byte> data, TextEncodingKind kind, int maxBytes = DefaultMaxBytes)
    {
        var bom = GetBomLength(data, kind);
        var body = data[bom..];
        var unit = GetUnitSize(kind);

        var terminator = FindTerminator(body, unit);
        var hasTerminator = terminator >= 0;
        if (hasTerminator)
        {
            body = body[..terminator];
        }

        var truncated = false;
        if (body.Length > maxBytes)
        {
            body = body[..(maxBytes - (maxBytes % unit))];
            truncated = true;
        }

        if (unit == 2 && (body.Length & 1) == 1)
        {
            body = body[..^1];
        }

        var text = GetEncoding(kind).GetString(body);
        return new DecodedText(text, truncated, hasTerminator, bom);
    }

    /// <summary>Returns the index of the first NUL code unit, or -1.</summary>
    public static int FindTerminator(ReadOnlySpan<byte> data, int unitSize)
    {
        if (unitSize == 1)
        {
            return data.IndexOf((byte)0);
        }

        for (var i = 0; i + 1 < data.Length; i += 2)
        {
            if (data[i] == 0 && data[i + 1] == 0)
            {
                return i;
            }
        }

        return -1;
    }

    private static int GetBomLength(ReadOnlySpan<byte> data, TextEncodingKind kind) => kind switch
    {
        TextEncodingKind.Utf8 when data.StartsWith((ReadOnlySpan<byte>)[0xEF, 0xBB, 0xBF]) => 3,
        TextEncodingKind.Utf16LE when data.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xFE]) => 2,
        TextEncodingKind.Utf16BE when data.StartsWith((ReadOnlySpan<byte>)[0xFE, 0xFF]) => 2,
        _ => 0,
    };

    /// <summary>Gets the encoding for a Windows code page, falling back to Latin-1 when unavailable.</summary>
    public static Encoding GetCodePageEncoding(int codePage) => GetCodePage(codePage);

    private static Encoding GetCodePage(int codePage)
    {
        try
        {
            return Encoding.GetEncoding(codePage);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException)
        {
            return Encoding.Latin1;
        }
    }
}
