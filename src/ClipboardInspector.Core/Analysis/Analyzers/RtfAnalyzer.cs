using System.Globalization;
using System.Text;
using ClipboardInspector.Core.Model;
using ClipboardInspector.Core.Text;

namespace ClipboardInspector.Core.Analysis.Analyzers;

/// <summary>Analyzes Rich Text Format data and extracts an approximate plain text.</summary>
public sealed class RtfAnalyzer : IFormatAnalyzer
{
    private const int MaxInputChars = 4 * 1024 * 1024;
    private const int MaxOutputChars = 1024 * 1024;

    private static readonly HashSet<string> SkippedDestinations = new(StringComparer.Ordinal)
    {
        "fonttbl", "colortbl", "stylesheet", "info", "pict", "header", "footer", "headerl", "headerr", "headerf",
        "footerl", "footerr", "footerf", "object", "themedata", "colorschememapping", "latentstyles", "datastore",
        "xmlnstbl", "listtable", "listoverridetable", "rsidtbl", "generator", "mmathPr", "filetbl", "revtbl",
        "pgdsctbl", "fldinst", "bkmkstart", "bkmkend", "nonshppict", "shppict", "wgrffmtfilter",
    };

    /// <inheritdoc/>
    public string Name => "RTF";

    /// <inheritdoc/>
    public bool CanAnalyze(ClipboardFormatEntry entry) =>
        entry.Name.Contains("Rich Text Format", StringComparison.OrdinalIgnoreCase) ||
        FormatNames.Is(entry, "text/rtf", "text/richtext", "public.rtf", "application/rtf") ||
        entry.Data.AsSpan().StartsWith(@"{\rtf"u8);

    /// <inheritdoc/>
    public AnalysisResult Analyze(ClipboardFormatEntry entry)
    {
        var d = entry.Data;
        var length = TextDecoder.FindTerminator(d, 1) is var t and >= 0 ? t : d.Length;
        var source = Encoding.Latin1.GetString(d, 0, Math.Min(length, MaxInputChars));
        var b = new ResultBuilder();

        if (!source.StartsWith(@"{\rtf", StringComparison.Ordinal))
        {
            b.Warn(@"Data does not start with '{\rtf'.");
        }

        b.Add("Version", Param(source, "rtf"))
            .Add("Charset", new[] { "ansi", "mac", "pca", "pc" }.FirstOrDefault(c => HasWord(source, c)) ?? "-")
            .Add("ANSI code page", Param(source, "ansicpg") ?? "-")
            .Add("Default font", Param(source, "deff") ?? "-")
            .Add("Generator", Generator(source) ?? "-")
            .Add("Contains pictures", source.Contains(@"\pict", StringComparison.Ordinal))
            .Add("Length", length);

        var codePage = int.TryParse(Param(source, "ansicpg"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var cp) ? cp : 1252;
        var text = ExtractText(source, codePage, out var truncated);
        if (truncated)
        {
            b.Warn($"Plain text is limited to {MaxOutputChars:N0} characters.");
        }

        b.Text = text;
        b.Add("Plain text characters", text.Length);
        var firstLine = text.Split('\n', 2)[0].Trim();
        b.Summary = $"RTF, {text.Length:N0} characters: {(firstLine.Length > 60 ? firstLine[..60] + "..." : firstLine)}";
        return b.Build(Name);
    }

    /// <summary>Extracts an approximate plain text from RTF.</summary>
    internal static string ExtractText(string rtf, int codePage, out bool truncated)
    {
        var encoding = TextDecoder.GetCodePageEncoding(codePage);
        var output = new StringBuilder();
        var pendingBytes = new List<byte>();
        var stack = new Stack<(bool Skip, int UcSkip)>();
        var skip = false;
        var ucSkip = 1;
        var fallbackToSkip = 0;
        var i = 0;
        truncated = false;

        void Flush()
        {
            if (pendingBytes.Count > 0)
            {
                if (!skip)
                {
                    output.Append(encoding.GetString(pendingBytes.ToArray()));
                }

                pendingBytes.Clear();
            }
        }

        void Emit(string s)
        {
            Flush();
            if (!skip)
            {
                output.Append(s);
            }
        }

        while (i < rtf.Length)
        {
            if (output.Length > MaxOutputChars)
            {
                truncated = true;
                break;
            }

            var c = rtf[i];
            if (c == '{')
            {
                Flush();
                stack.Push((skip, ucSkip));
                i++;
                continue;
            }

            if (c == '}')
            {
                Flush();
                (skip, ucSkip) = stack.Count > 0 ? stack.Pop() : (false, 1);
                fallbackToSkip = 0;
                i++;
                continue;
            }

            if (c is '\r' or '\n')
            {
                i++;
                continue;
            }

            if (c != '\\')
            {
                if (fallbackToSkip > 0)
                {
                    fallbackToSkip--;
                }
                else
                {
                    Emit(c.ToString());
                }

                i++;
                continue;
            }

            // Control symbol or word.
            i++;
            if (i >= rtf.Length)
            {
                break;
            }

            var next = rtf[i];
            if (next == '\'')
            {
                if (i + 2 < rtf.Length && byte.TryParse(rtf.AsSpan(i + 1, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var value))
                {
                    if (fallbackToSkip > 0)
                    {
                        fallbackToSkip--;
                    }
                    else
                    {
                        pendingBytes.Add(value);
                    }
                }

                i += 3;
                continue;
            }

            if (!char.IsAsciiLetter(next))
            {
                i++;
                switch (next)
                {
                    case '\\' or '{' or '}':
                        Emit(next.ToString());
                        break;
                    case '~':
                        Emit(" ");
                        break;
                    case '_':
                        Emit("-");
                        break;
                    case '*':
                        skip = true;
                        break;
                }

                continue;
            }

            var start = i;
            while (i < rtf.Length && char.IsAsciiLetter(rtf[i]))
            {
                i++;
            }

            var word = rtf[start..i];
            var paramStart = i;
            if (i < rtf.Length && rtf[i] == '-')
            {
                i++;
            }

            while (i < rtf.Length && char.IsAsciiDigit(rtf[i]))
            {
                i++;
            }

            int? param = i > paramStart && int.TryParse(rtf.AsSpan(paramStart, i - paramStart), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var p) ? p : null;
            if (i < rtf.Length && rtf[i] == ' ')
            {
                i++;
            }

            switch (word)
            {
                case "par" or "line" or "sect" or "page" or "row":
                    Emit("\n");
                    break;
                case "tab" or "cell":
                    Emit("\t");
                    break;
                case "emdash":
                    Emit("—");
                    break;
                case "endash":
                    Emit("–");
                    break;
                case "bullet":
                    Emit("•");
                    break;
                case "lquote":
                    Emit("‘");
                    break;
                case "rquote":
                    Emit("’");
                    break;
                case "ldblquote":
                    Emit("“");
                    break;
                case "rdblquote":
                    Emit("”");
                    break;
                case "uc":
                    ucSkip = Math.Max(0, param ?? 1);
                    break;
                case "u" when param is { } code:
                    Emit(((char)(code < 0 ? code + 65536 : code)).ToString());
                    fallbackToSkip = ucSkip;
                    break;
                default:
                    if (SkippedDestinations.Contains(word))
                    {
                        Flush();
                        skip = true;
                    }

                    break;
            }
        }

        Flush();
        return output.ToString().Trim('\n', ' ');
    }

    private static string? Param(string rtf, string word)
    {
        var index = 0;
        while ((index = rtf.IndexOf('\\' + word, index, StringComparison.Ordinal)) >= 0)
        {
            var i = index + word.Length + 1;
            var start = i;
            while (i < rtf.Length && (char.IsAsciiDigit(rtf[i]) || (i == start && rtf[i] == '-')))
            {
                i++;
            }

            if (i > start && (i >= rtf.Length || !char.IsAsciiLetter(rtf[i])))
            {
                return rtf[start..i];
            }

            index = i;
        }

        return null;
    }

    private static bool HasWord(string rtf, string word)
    {
        var index = 0;
        while ((index = rtf.IndexOf('\\' + word, index, StringComparison.Ordinal)) >= 0)
        {
            var end = index + word.Length + 1;
            if (end >= rtf.Length || !char.IsAsciiLetterOrDigit(rtf[end]))
            {
                return true;
            }

            index = end;
        }

        return false;
    }

    private static string? Generator(string rtf)
    {
        const string marker = @"{\*\generator ";
        var s = rtf.IndexOf(marker, StringComparison.Ordinal);
        if (s < 0)
        {
            return null;
        }

        s += marker.Length;
        var e = rtf.IndexOf('}', s);
        return e < 0 ? null : rtf[s..e].TrimEnd(';').Trim();
    }
}
