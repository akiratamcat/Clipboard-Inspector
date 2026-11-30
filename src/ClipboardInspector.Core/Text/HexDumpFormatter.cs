using System.Text;

namespace ClipboardInspector.Core.Text;

/// <summary>Formats bytes as a classic hex dump.</summary>
public static class HexDumpFormatter
{
    /// <summary>Default maximum number of bytes formatted (64 KiB).</summary>
    public const int DefaultMaxBytes = 64 * 1024;

    /// <summary>Number of bytes per line.</summary>
    public const int BytesPerLine = 16;

    /// <summary>
    /// Formats <paramref name="data"/> as lines of
    /// <c>00000000  48 65 6C 6C 6F 00 00 00  00 00 00 00 00 00 00 00  |Hello...........|</c>.
    /// When the data is longer than <paramref name="maxBytes"/>, a final line notes the omission.
    /// </summary>
    public static string Format(ReadOnlySpan<byte> data, int maxBytes = DefaultMaxBytes)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(maxBytes);
        var length = Math.Min(data.Length, maxBytes);
        var lines = (length + BytesPerLine - 1) / BytesPerLine;
        var sb = new StringBuilder(lines * 78 + 64);

        for (var offset = 0; offset < length; offset += BytesPerLine)
        {
            var count = Math.Min(BytesPerLine, length - offset);
            sb.Append(offset.ToString("X8", System.Globalization.CultureInfo.InvariantCulture)).Append("  ");
            for (var i = 0; i < BytesPerLine; i++)
            {
                if (i < count)
                {
                    sb.Append(ToHex(data[offset + i] >> 4)).Append(ToHex(data[offset + i] & 0xF)).Append(' ');
                }
                else
                {
                    sb.Append("   ");
                }

                if (i == 7)
                {
                    sb.Append(' ');
                }
            }

            sb.Append(" |");
            for (var i = 0; i < count; i++)
            {
                var b = data[offset + i];
                sb.Append(b is >= 0x20 and < 0x7F ? (char)b : '.');
            }

            sb.Append('|').Append('\n');
        }

        if (data.Length > length)
        {
            sb.Append(System.Globalization.CultureInfo.InvariantCulture, $"... {data.Length - length:N0} more bytes not shown (total {data.Length:N0} bytes)\n");
        }

        return sb.ToString();
    }

    private static char ToHex(int nibble) => (char)(nibble < 10 ? '0' + nibble : 'A' + nibble - 10);
}
