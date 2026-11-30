using System.Globalization;
using ClipboardInspector.Core.Formats;
using ClipboardInspector.Core.Model;

namespace ClipboardInspector.Core.Analysis.Analyzers.Windows;

/// <summary>Analyzes CF_LOCALE (an LCID).</summary>
public sealed class LocaleAnalyzer : IFormatAnalyzer
{
    /// <inheritdoc/>
    public string Name => "Locale";

    /// <inheritdoc/>
    public bool CanAnalyze(ClipboardFormatEntry entry) => entry.Win32FormatId == Win32ClipboardFormats.CF_LOCALE;

    /// <inheritdoc/>
    public AnalysisResult Analyze(ClipboardFormatEntry entry)
    {
        var b = new ResultBuilder();
        if (Bin.U32(entry.Data, 0) is not { } lcid)
        {
            b.Warn("Data is shorter than 4 bytes.");
            b.Summary = "Invalid LCID";
            return b.Build(Name);
        }

        string culture;
        try
        {
            var ci = CultureInfo.GetCultureInfo((int)lcid);
            culture = string.IsNullOrEmpty(ci.Name) ? "(invariant)" : $"{ci.Name} ({ci.EnglishName})";
        }
        catch (ArgumentException)
        {
            // CultureNotFoundException, or ArgumentOutOfRangeException for values outside the LCID range.
            culture = "(unknown)";
        }

        b.Add("LCID", $"{lcid} (0x{lcid:X4})").Add("Culture", culture);
        b.Summary = $"LCID 0x{lcid:X4} {culture}";
        return b.Build(Name);
    }
}

/// <summary>Analyzes DWORD DROPEFFECT formats such as "Preferred DropEffect".</summary>
public sealed class DropEffectAnalyzer : IFormatAnalyzer
{
    /// <inheritdoc/>
    public string Name => "DropEffect";

    /// <summary>Returns the DROPEFFECT flag names for <paramref name="value"/>.</summary>
    public static string Describe(uint value)
    {
        if (value == 0)
        {
            return "DROPEFFECT_NONE";
        }

        var names = new List<string>();
        if ((value & 1) != 0)
        {
            names.Add("DROPEFFECT_COPY");
        }

        if ((value & 2) != 0)
        {
            names.Add("DROPEFFECT_MOVE");
        }

        if ((value & 4) != 0)
        {
            names.Add("DROPEFFECT_LINK");
        }

        if ((value & 0x80000000) != 0)
        {
            names.Add("DROPEFFECT_SCROLL");
        }

        var unknown = value & ~0x80000007u;
        if (unknown != 0)
        {
            names.Add($"0x{unknown:X}");
        }

        return string.Join(" | ", names);
    }

    /// <inheritdoc/>
    public bool CanAnalyze(ClipboardFormatEntry entry) =>
        entry.Name.Contains("DropEffect", StringComparison.OrdinalIgnoreCase) || FormatNames.Is(entry, "Paste Succeeded");

    /// <inheritdoc/>
    public AnalysisResult Analyze(ClipboardFormatEntry entry)
    {
        var b = new ResultBuilder();
        if (Bin.U32(entry.Data, 0) is not { } value)
        {
            b.Warn("Data is shorter than 4 bytes.");
            b.Summary = "Invalid DWORD";
            return b.Build(Name);
        }

        var flags = Describe(value);
        b.Add("Value", $"{value} (0x{value:X8})").Add("Flags", flags);
        if (entry.Data.Length != 4)
        {
            b.Warn($"Expected 4 bytes but found {entry.Data.Length}.");
        }

        b.Summary = flags;
        return b.Build(Name);
    }
}
