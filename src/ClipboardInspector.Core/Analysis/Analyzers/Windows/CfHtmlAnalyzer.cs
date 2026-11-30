using System.Globalization;
using System.Text;
using ClipboardInspector.Core.Model;
using ClipboardInspector.Core.Text;

namespace ClipboardInspector.Core.Analysis.Analyzers.Windows;

/// <summary>
/// Analyzes the Windows "HTML Format" (CF_HTML) clipboard format: a header with byte offsets followed by HTML.
/// Plain HTML on other platforms (text/html, public.html) has no header and is not handled here.
/// </summary>
public sealed class CfHtmlAnalyzer : IFormatAnalyzer
{
    private static readonly string[] OffsetKeys = ["StartHTML", "EndHTML", "StartFragment", "EndFragment", "StartSelection", "EndSelection"];

    /// <inheritdoc/>
    public string Name => "HTML Format";

    /// <inheritdoc/>
    public bool CanAnalyze(ClipboardFormatEntry entry) => FormatNames.Is(entry, "HTML Format");

    /// <inheritdoc/>
    public AnalysisResult Analyze(ClipboardFormatEntry entry)
    {
        var data = entry.Data;
        var length = TextDecoder.FindTerminator(data, 1) is var t and >= 0 ? t : data.Length;
        var headers = ParseHeader(data.AsSpan(0, length));
        var b = new ResultBuilder();

        foreach (var key in new[] { "Version" }.Concat(OffsetKeys).Append("SourceURL"))
        {
            if (headers.TryGetValue(key, out var value))
            {
                b.Add(key, value);
            }
        }

        foreach (var extra in headers.Keys.Except(new[] { "Version", "SourceURL" }.Concat(OffsetKeys), StringComparer.OrdinalIgnoreCase))
        {
            b.Add(extra, headers[extra]);
        }

        if (!headers.ContainsKey("Version"))
        {
            b.Warn("Missing 'Version' header.");
        }

        var offsets = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        foreach (var key in OffsetKeys)
        {
            if (!headers.TryGetValue(key, out var raw))
            {
                if (key is "StartHTML" or "EndHTML" or "StartFragment" or "EndFragment")
                {
                    b.Warn($"Missing '{key}' header.");
                }

                continue;
            }

            if (!long.TryParse(raw.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value))
            {
                b.Warn($"'{key}' is not a number: {raw}");
                continue;
            }

            if (value == -1 && key is "StartHTML" or "EndHTML" or "StartSelection" or "EndSelection")
            {
                continue; // -1 means "not present".
            }

            if (value < 0 || value > data.Length)
            {
                b.Warn($"'{key}' ({value}) is outside the data (length {data.Length}).");
                continue;
            }

            offsets[key] = value;
        }

        CheckOrder(b, offsets, "StartHTML", "EndHTML");
        CheckOrder(b, offsets, "StartFragment", "EndFragment");
        CheckOrder(b, offsets, "StartSelection", "EndSelection");
        CheckOrder(b, offsets, "StartHTML", "StartFragment");
        CheckOrder(b, offsets, "EndFragment", "EndHTML");

        string? fragment = null;
        if (offsets.TryGetValue("StartFragment", out var fs) && offsets.TryGetValue("EndFragment", out var fe) && fs <= fe)
        {
            fragment = Encoding.UTF8.GetString(data, (int)fs, (int)(fe - fs));
            var before = Encoding.UTF8.GetString(data, 0, (int)fs);
            if (!before.EndsWith("<!--StartFragment-->", StringComparison.OrdinalIgnoreCase))
            {
                b.Warn("StartFragment does not point just after '<!--StartFragment-->'.");
            }
        }
        else
        {
            var text = Encoding.UTF8.GetString(data, 0, length);
            var s = text.IndexOf("<!--StartFragment-->", StringComparison.OrdinalIgnoreCase);
            var e = text.IndexOf("<!--EndFragment-->", StringComparison.OrdinalIgnoreCase);
            if (s >= 0 && e > s)
            {
                s += "<!--StartFragment-->".Length;
                fragment = text[s..e];
                b.Warn("Fragment was located by comment markers instead of offsets.");
            }
        }

        b.Add("Fragment bytes", fragment is null ? "-" : Encoding.UTF8.GetByteCount(fragment));
        b.Text = fragment;
        var source = headers.GetValueOrDefault("SourceURL");
        b.Summary = fragment is null
            ? "HTML Format (fragment not found)"
            : $"HTML fragment, {Encoding.UTF8.GetByteCount(fragment):N0} bytes" + (source is null ? string.Empty : $", source: {source}");
        return b.Build(Name);
    }

    /// <summary>Parses "Key:Value" header lines up to the first line that is not a header.</summary>
    internal static Dictionary<string, string> ParseHeader(ReadOnlySpan<byte> data)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var limit = Math.Min(data.Length, 4096);
        var text = Encoding.ASCII.GetString(data[..limit]);
        foreach (var rawLine in text.Split('\n'))
        {
            var line = rawLine.TrimEnd('\r');
            if (line.StartsWith('<'))
            {
                break;
            }

            var colon = line.IndexOf(':', StringComparison.Ordinal);
            if (colon <= 0 || !line[..colon].All(char.IsAsciiLetterOrDigit))
            {
                break;
            }

            result.TryAdd(line[..colon], line[(colon + 1)..]);
        }

        return result;
    }

    private static void CheckOrder(ResultBuilder b, Dictionary<string, long> offsets, string first, string second)
    {
        if (offsets.TryGetValue(first, out var a) && offsets.TryGetValue(second, out var c) && a > c)
        {
            b.Warn($"'{first}' ({a}) is greater than '{second}' ({c}).");
        }
    }
}
