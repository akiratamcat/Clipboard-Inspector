using ClipboardInspector.Core.Model;
using ClipboardInspector.Core.Text;

namespace ClipboardInspector.Core.Analysis.Analyzers.Windows;

/// <summary>Analyzes the shell "FileName" / "FileNameW" formats.</summary>
public sealed class FileNameAnalyzer : IFormatAnalyzer
{
    /// <inheritdoc/>
    public string Name => "File name";

    /// <inheritdoc/>
    public bool CanAnalyze(ClipboardFormatEntry entry) => FormatNames.Is(entry, "FileName", "FileNameW");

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
