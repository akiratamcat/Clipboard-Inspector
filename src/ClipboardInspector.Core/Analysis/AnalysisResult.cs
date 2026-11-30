using ClipboardInspector.Core.Model;

namespace ClipboardInspector.Core.Analysis;

/// <summary>A named value produced by an analyzer.</summary>
public sealed record AnalysisProperty(string Name, string Value);

/// <summary>An image that can be shown as a preview.</summary>
/// <param name="EncodedData">Image file bytes (PNG, BMP, JPEG, GIF ...).</param>
/// <param name="Format">Image format name.</param>
/// <param name="Width">Width in pixels, if known.</param>
/// <param name="Height">Height in pixels, if known.</param>
public sealed record ImagePreview(byte[] EncodedData, string Format, int? Width, int? Height);

/// <summary>The result of analyzing one clipboard format.</summary>
public sealed record AnalysisResult(
    string Analyzer,
    string Summary,
    IReadOnlyList<AnalysisProperty> Properties,
    string? Text,
    ImagePreview? Image,
    IReadOnlyList<string> Warnings,
    string? Error)
{
    /// <summary>Creates a result that only reports an error.</summary>
    public static AnalysisResult Failed(string analyzer, string error) =>
        new(analyzer, error, [], null, null, [], error);
}

/// <summary>Analyzes the data of a clipboard format.</summary>
public interface IFormatAnalyzer
{
    /// <summary>Gets the analyzer name shown to the user.</summary>
    string Name { get; }

    /// <summary>Returns true when this analyzer understands <paramref name="entry"/>.</summary>
    bool CanAnalyze(ClipboardFormatEntry entry);

    /// <summary>Analyzes <paramref name="entry"/>. Implementations should not throw for malformed data.</summary>
    AnalysisResult Analyze(ClipboardFormatEntry entry);
}

/// <summary>Helper for building an <see cref="AnalysisResult"/>.</summary>
public sealed class ResultBuilder
{
    private readonly List<AnalysisProperty> _properties = [];
    private readonly List<string> _warnings = [];

    /// <summary>Gets or sets the one-line summary.</summary>
    public string Summary { get; set; } = string.Empty;

    /// <summary>Gets or sets text content (e.g. an HTML fragment).</summary>
    public string? Text { get; set; }

    /// <summary>Gets or sets an image preview.</summary>
    public ImagePreview? Image { get; set; }

    /// <summary>Adds a property.</summary>
    public ResultBuilder Add(string name, object? value)
    {
        _properties.Add(new AnalysisProperty(name, Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty));
        return this;
    }

    /// <summary>Adds a warning.</summary>
    public ResultBuilder Warn(string message)
    {
        _warnings.Add(message);
        return this;
    }

    /// <summary>Creates the result.</summary>
    public AnalysisResult Build(string analyzer) =>
        new(analyzer, Summary, _properties.ToArray(), Text, Image, _warnings.ToArray(), null);
}
