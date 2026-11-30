using System.Text;
using ClipboardInspector.Core.Formats;
using ClipboardInspector.Core.Model;
using ClipboardInspector.Core.Text;

namespace ClipboardInspector.Core.Analysis.Analyzers.Windows;

/// <summary>Analyzes CF_HDROP (DROPFILES structure followed by a double-NUL terminated file list).</summary>
public sealed class HdropAnalyzer : IFormatAnalyzer
{
    /// <summary>Size of the DROPFILES structure.</summary>
    public const int DropFilesSize = 20;

    /// <inheritdoc/>
    public string Name => "CF_HDROP";

    /// <inheritdoc/>
    public bool CanAnalyze(ClipboardFormatEntry entry) => entry.Win32FormatId == Win32ClipboardFormats.CF_HDROP;

    /// <inheritdoc/>
    public AnalysisResult Analyze(ClipboardFormatEntry entry)
    {
        var d = entry.Data;
        var b = new ResultBuilder();
        if (d.Length < DropFilesSize)
        {
            b.Warn($"Data is shorter than DROPFILES ({DropFilesSize} bytes).");
            b.Summary = "Invalid DROPFILES";
            return b.Build(Name);
        }

        var pFiles = Bin.U32(d, 0)!.Value;
        var wide = Bin.U32(d, 16)!.Value != 0;
        b.Add("pFiles", pFiles)
            .Add("pt.x", Bin.I32(d, 4))
            .Add("pt.y", Bin.I32(d, 8))
            .Add("fNC", Bin.U32(d, 12) != 0)
            .Add("fWide", wide);

        var files = new List<string>();
        if (pFiles < DropFilesSize || pFiles > d.Length)
        {
            b.Warn($"pFiles ({pFiles}) is outside the data.");
        }
        else
        {
            files = ParseList(d.AsSpan((int)pFiles), wide, out var terminated);
            if (!terminated)
            {
                b.Warn("File list is not double-NUL terminated.");
            }
        }

        b.Add("File count", files.Count);
        for (var i = 0; i < files.Count; i++)
        {
            b.Add($"File[{i}]", files[i]);
        }

        b.Text = string.Join(Environment.NewLine, files);
        b.Summary = files.Count == 1 ? files[0] : $"{files.Count} files";
        return b.Build(Name);
    }

    private static List<string> ParseList(ReadOnlySpan<byte> data, bool wide, out bool terminated)
    {
        var unit = wide ? 2 : 1;
        var encoding = wide ? TextDecoder.GetEncoding(TextEncodingKind.Utf16LE) : TextDecoder.GetEncoding(TextEncodingKind.Ansi);
        var result = new List<string>();
        terminated = false;
        while (data.Length >= unit)
        {
            var end = TextDecoder.FindTerminator(data, unit);
            if (end == 0)
            {
                terminated = true;
                break;
            }

            if (end < 0)
            {
                result.Add(Decode(encoding, data[..(data.Length - (data.Length % unit))]));
                break;
            }

            result.Add(Decode(encoding, data[..end]));
            data = data[(end + unit)..];
        }

        return result;
    }

    private static string Decode(Encoding encoding, ReadOnlySpan<byte> bytes) => encoding.GetString(bytes);
}
