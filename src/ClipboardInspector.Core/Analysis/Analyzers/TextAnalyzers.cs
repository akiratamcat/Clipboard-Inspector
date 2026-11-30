using ClipboardInspector.Core.Formats;
using ClipboardInspector.Core.Model;
using ClipboardInspector.Core.Text;

namespace ClipboardInspector.Core.Analysis.Analyzers;

/// <summary>Helpers for matching format names.</summary>
internal static class Names
{
    public static bool Is(ClipboardFormatEntry entry, params string[] names) =>
        names.Any(n => string.Equals(entry.Name, n, StringComparison.OrdinalIgnoreCase));

    public static int CountLines(string text)
    {
        if (text.Length == 0)
        {
            return 0;
        }

        var lines = 1;
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] == '\n' || (text[i] == '\r' && (i + 1 >= text.Length || text[i + 1] != '\n')))
            {
                lines++;
            }
        }

        return text[^1] is '\n' or '\r' ? lines - 1 : lines;
    }
}

/// <summary>Analyzes plain text formats (CF_TEXT, CF_OEMTEXT, CF_UNICODETEXT and MIME text).</summary>
public sealed class TextAnalyzer : IFormatAnalyzer
{
    /// <inheritdoc/>
    public string Name => "Text";

    /// <inheritdoc/>
    public bool CanAnalyze(ClipboardFormatEntry entry) =>
        entry.Win32FormatId is Win32ClipboardFormats.CF_TEXT or Win32ClipboardFormats.CF_OEMTEXT or Win32ClipboardFormats.CF_UNICODETEXT or Win32ClipboardFormats.CF_DSPTEXT ||
        entry.Name.StartsWith("text/plain", StringComparison.OrdinalIgnoreCase) ||
        Names.Is(entry, "UTF8_STRING", "STRING", "TEXT", "public.utf8-plain-text", "public.utf16-plain-text", "Text", "UnicodeText");

    /// <inheritdoc/>
    public AnalysisResult Analyze(ClipboardFormatEntry entry)
    {
        var encoding = TextDecoder.DefaultFor(entry);
        var decoded = TextDecoder.Decode(entry.Data, encoding);
        var lines = Names.CountLines(decoded.Text);
        var b = new ResultBuilder
        {
            Summary = $"{decoded.Text.Length:N0} characters, {lines:N0} lines ({encoding})",
            Text = decoded.Text,
        };
        b.Add("Encoding", encoding)
            .Add("Byte length", entry.Data.Length)
            .Add("Characters", decoded.Text.Length)
            .Add("Lines", lines)
            .Add("NUL terminated", decoded.HasTerminator)
            .Add("BOM length", decoded.BomLength);
        if (decoded.IsTruncated)
        {
            b.Warn($"Only the first {TextDecoder.DefaultMaxBytes:N0} bytes are shown.");
        }

        if (!decoded.HasTerminator && entry.Win32FormatId is Win32ClipboardFormats.CF_TEXT or Win32ClipboardFormats.CF_OEMTEXT or Win32ClipboardFormats.CF_UNICODETEXT)
        {
            b.Warn("Text is not NUL terminated.");
        }

        return b.Build(Name);
    }
}

/// <summary>Analyzes the shell "FileName" / "FileNameW" formats.</summary>
public sealed class FileNameAnalyzer : IFormatAnalyzer
{
    /// <inheritdoc/>
    public string Name => "File name";

    /// <inheritdoc/>
    public bool CanAnalyze(ClipboardFormatEntry entry) => Names.Is(entry, "FileName", "FileNameW");

    /// <inheritdoc/>
    public AnalysisResult Analyze(ClipboardFormatEntry entry)
    {
        var encoding = TextDecoder.DefaultFor(entry);
        var path = TextDecoder.Decode(entry.Data, encoding).Text;
        var b = new ResultBuilder { Summary = path, Text = path };
        b.Add("Encoding", encoding).Add("Path", path);
        return b.Build(Name);
    }
}

/// <summary>Analyzes URL formats (UniformResourceLocator(W), text/uri-list, text/x-moz-url).</summary>
public sealed class UrlAnalyzer : IFormatAnalyzer
{
    /// <inheritdoc/>
    public string Name => "URL";

    /// <inheritdoc/>
    public bool CanAnalyze(ClipboardFormatEntry entry) =>
        Names.Is(entry, "UniformResourceLocator", "UniformResourceLocatorW", "text/uri-list", "text/x-moz-url", "public.url");

    /// <inheritdoc/>
    public AnalysisResult Analyze(ClipboardFormatEntry entry)
    {
        var encoding = Names.Is(entry, "text/x-moz-url")
            ? TextEncodingKind.Utf16LE
            : Names.Is(entry, "text/uri-list", "public.url") ? TextEncodingKind.Utf8 : TextDecoder.DefaultFor(entry);
        var text = TextDecoder.Decode(entry.Data, encoding).Text;
        var lines = text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        string[] urls;
        if (Names.Is(entry, "text/x-moz-url"))
        {
            // Pairs of URL and title.
            urls = lines.Where((_, i) => i % 2 == 0).ToArray();
        }
        else
        {
            urls = lines.Where(l => !l.StartsWith('#')).ToArray();
        }

        var b = new ResultBuilder { Summary = urls.FirstOrDefault() ?? "(empty)", Text = text };
        b.Add("Encoding", encoding).Add("URL count", urls.Length);
        for (var i = 0; i < urls.Length; i++)
        {
            b.Add($"URL[{i}]", urls[i]);
        }

        return b.Build(Name);
    }
}
