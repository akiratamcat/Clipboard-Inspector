using ClipboardInspector.Core.Analysis.Analyzers;
using ClipboardInspector.Core.Analysis.Analyzers.Windows;
using ClipboardInspector.Core.Model;

namespace ClipboardInspector.Core.Analysis;

/// <summary>Chooses and runs the analyzer for a clipboard format.</summary>
public sealed class AnalyzerRegistry
{
    private readonly IReadOnlyList<IFormatAnalyzer> _analyzers;
    private readonly IFormatAnalyzer _fallback;

    /// <summary>Initializes a new instance of the <see cref="AnalyzerRegistry"/> class.</summary>
    /// <param name="analyzers">Analyzers in priority order.</param>
    /// <param name="fallback">Analyzer used when no other analyzer matches.</param>
    public AnalyzerRegistry(IEnumerable<IFormatAnalyzer> analyzers, IFormatAnalyzer fallback)
    {
        _analyzers = analyzers.ToArray();
        _fallback = fallback;
    }

    /// <summary>Gets the analyzers in priority order (excluding the fallback).</summary>
    public IReadOnlyList<IFormatAnalyzer> Analyzers => _analyzers;

    /// <summary>Creates a registry with all built-in analyzers.</summary>
    public static AnalyzerRegistry CreateDefault() => new(
        [
            new BitmapHandleAnalyzer(),
            new EnhMetaFileAnalyzer(),
            new PaletteAnalyzer(),
            new TextAnalyzer(),
            new CfHtmlAnalyzer(),
            new HdropAnalyzer(),
            new FileNameAnalyzer(),
            new DibAnalyzer(),
            new MetafilePictAnalyzer(),
            new LocaleAnalyzer(),
            new DropEffectAnalyzer(),
            new RtfAnalyzer(),
            new UrlAnalyzer(),
            new ImageAnalyzer(),
        ],
        new SignatureSniffer());

    /// <summary>Returns the analyzer that would be used for <paramref name="entry"/>.</summary>
    public IFormatAnalyzer Select(ClipboardFormatEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        foreach (var analyzer in _analyzers)
        {
            try
            {
                if (analyzer.CanAnalyze(entry))
                {
                    return analyzer;
                }
            }
            catch (Exception)
            {
                // A misbehaving CanAnalyze must not break selection.
            }
        }

        return _fallback;
    }

    /// <summary>Analyzes <paramref name="entry"/>. Never throws for malformed data.</summary>
    public AnalysisResult Analyze(ClipboardFormatEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        if (!entry.HasData)
        {
            var reason = entry.Message ?? entry.Status.ToString();
            return new AnalysisResult("None", reason, [], null, null, [], entry.Status == EntryStatus.Error ? reason : null);
        }

        var analyzer = Select(entry);
        try
        {
            var result = analyzer.Analyze(entry);
            if (entry.Status == EntryStatus.Truncated)
            {
                result = result with { Warnings = [.. result.Warnings, "Data was truncated; the analysis covers only the bytes that were read."] };
            }

            return result;
        }
#pragma warning disable CA1031 // Analyzer failures are reported, not propagated (NFR-04).
        catch (Exception ex)
#pragma warning restore CA1031
        {
            return AnalysisResult.Failed(analyzer.Name, $"{ex.GetType().Name}: {ex.Message}");
        }
    }
}
