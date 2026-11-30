using ClipboardInspector.Core.Model;

namespace ClipboardInspector.Core.Analysis.Analyzers;

/// <summary>Matches clipboard format names (case-insensitive) for analyzers.</summary>
internal static class FormatNames
{
    /// <summary>Returns true when the name of <paramref name="entry"/> equals one of <paramref name="names"/>.</summary>
    public static bool Is(ClipboardFormatEntry entry, params string[] names) =>
        names.Any(n => string.Equals(entry.Name, n, StringComparison.OrdinalIgnoreCase));
}
