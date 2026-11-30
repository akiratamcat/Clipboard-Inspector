using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using ClipboardInspector.Core.Analysis;
using ClipboardInspector.Core.Model;

namespace ClipboardInspector.Core.Reporting;

/// <summary>Root of the JSON report (schema version 1).</summary>
public sealed record ReportDocument(
    int SchemaVersion,
    string Tool,
    string ToolVersion,
    string Platform,
    DateTimeOffset CapturedAt,
    long? SequenceNumber,
    ReportOwner? Owner,
    int FormatCount,
    long TotalSize,
    IReadOnlyList<ReportFormat> Formats);

/// <summary>Clipboard owner in the report.</summary>
public sealed record ReportOwner(int? ProcessId, string? ProcessName, string? WindowClass);

/// <summary>One format in the report.</summary>
/// <remarks>
/// <c>Id</c>/<c>IdHex</c> hold <see cref="ClipboardFormatEntry.Win32FormatId"/> (null on non-Windows platforms).
/// The JSON names are kept as <c>id</c>/<c>idHex</c> for compatibility with schema version 1.
/// </remarks>
public sealed record ReportFormat(
    int Index,
    uint? Id,
    string? IdHex,
    string Name,
    string Kind,
    string Storage,
    long OriginalSize,
    int ReadSize,
    string Status,
    string? Message,
    ReportAnalysis Analysis,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? DataBase64);

/// <summary>Analysis result in the report.</summary>
public sealed record ReportAnalysis(
    string Analyzer,
    string Summary,
    IReadOnlyList<AnalysisProperty> Properties,
    IReadOnlyList<string> Warnings,
    string? Error);

/// <summary>Source generated JSON metadata for the report types.</summary>
[JsonSourceGenerationOptions(
    WriteIndented = true,
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.Never)]
[JsonSerializable(typeof(ReportDocument))]
internal sealed partial class ReportJsonContext : JsonSerializerContext;

/// <summary>Builds and writes clipboard reports.</summary>
public static class ReportBuilder
{
    /// <summary>Current schema version.</summary>
    /// <remarks>
    /// 2: renamed enum values in <c>storage</c> (Memory → Bytes, Bitmap → GdiBitmap, EnhMetaFile → GdiEnhancedMetafile,
    /// Palette → GdiPalette) and <c>kind</c> (Private → Win32Private; new Unclassified for formats without a
    /// classification, Other is now limited to Windows identifiers outside the known ranges).
    /// </remarks>
    public const int SchemaVersion = 2;

    /// <summary>Gets the tool version (informational version without build metadata).</summary>
    public static string ToolVersion { get; } =
        (typeof(ReportBuilder).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0")
        .Split('+')[0];

    /// <summary>Builds a report document from a snapshot.</summary>
    public static ReportDocument Build(ClipboardSnapshot snapshot, AnalyzerRegistry analyzers, bool includeData)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(analyzers);
        var formats = snapshot.Formats.Select(f =>
        {
            var a = analyzers.Analyze(f);
            return new ReportFormat(
                f.Index,
                f.Win32FormatId,
                f.Win32FormatIdHex,
                f.Name,
                f.Kind.ToString(),
                f.Storage.ToString(),
                f.OriginalSize,
                f.Data.Length,
                f.Status.ToString(),
                f.Message,
                new ReportAnalysis(a.Analyzer, a.Summary, a.Properties, a.Warnings, a.Error),
                includeData && f.HasData ? Convert.ToBase64String(f.Data) : null);
        }).ToArray();

        var owner = snapshot.Owner is { } o ? new ReportOwner(o.ProcessId, o.ProcessName, o.WindowClass) : null;
        return new ReportDocument(
            SchemaVersion,
            "Clipboard Inspector",
            ToolVersion,
            snapshot.Platform,
            snapshot.CapturedAt,
            snapshot.SequenceNumber,
            owner,
            formats.Length,
            snapshot.TotalSize,
            formats);
    }

    /// <summary>Writes the report as indented JSON.</summary>
    public static Task WriteAsync(Stream stream, ReportDocument document, CancellationToken cancellationToken = default) =>
        JsonSerializer.SerializeAsync(stream, document, ReportJsonContext.Default.ReportDocument, cancellationToken);

    /// <summary>Serializes the report to a JSON string.</summary>
    public static string ToJson(ReportDocument document) =>
        JsonSerializer.Serialize(document, ReportJsonContext.Default.ReportDocument);

    /// <summary>Deserializes a report (used by tests and tools).</summary>
    public static ReportDocument? FromJson(string json) =>
        JsonSerializer.Deserialize(json, ReportJsonContext.Default.ReportDocument);
}
