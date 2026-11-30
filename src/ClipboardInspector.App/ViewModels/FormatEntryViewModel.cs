using System.Globalization;
using ClipboardInspector.App.Localization;
using ClipboardInspector.Core.Analysis;
using ClipboardInspector.Core.Model;

namespace ClipboardInspector.App.ViewModels;

/// <summary>One row of the format list.</summary>
public sealed class FormatEntryViewModel
{
    /// <summary>Initializes a new instance of the <see cref="FormatEntryViewModel"/> class.</summary>
    public FormatEntryViewModel(ClipboardFormatEntry entry, AnalysisResult analysis)
    {
        Entry = entry;
        Analysis = analysis;
    }

    /// <summary>Gets the underlying entry.</summary>
    public ClipboardFormatEntry Entry { get; }

    /// <summary>Gets the analysis result.</summary>
    public AnalysisResult Analysis { get; }

    /// <summary>Gets the 1-based position for display.</summary>
    public int Number => Entry.Index + 1;

    /// <summary>Gets the identifier for display.</summary>
    public string IdText => Entry.Win32FormatIdDisplay;

    /// <summary>Gets the identifier for sorting.</summary>
    public long SortId => Entry.Win32FormatId is { } id ? id : -1L;

    /// <summary>Gets the format name.</summary>
    public string Name => Entry.Name;

    /// <summary>Gets the localized kind.</summary>
    public string KindText => Strings.KindName(Entry.Kind);

    /// <summary>Gets the localized storage kind.</summary>
    public string StorageText => Strings.StorageName(Entry.Storage);

    /// <summary>Gets the size for display.</summary>
    public string SizeText => Entry.OriginalSize >= 0 ? Entry.OriginalSize.ToString("N0", CultureInfo.CurrentCulture) : "-";

    /// <summary>Gets the size for sorting.</summary>
    public long SortSize => Entry.OriginalSize;

    /// <summary>Gets the localized status.</summary>
    public string StatusText => Strings.StatusName(Entry.Status);

    /// <summary>Gets a value indicating whether the entry has a problem.</summary>
    public bool IsProblem => Entry.Status is EntryStatus.Error or EntryStatus.Unreadable || Analysis.Error is not null;

    /// <summary>Gets the one-line summary of the content.</summary>
    public string Summary => Analysis.Summary.ReplaceLineEndings(" ");

    /// <summary>Returns a file name suggestion for saving the data.</summary>
    public string SuggestFileName(string extension)
    {
        var invalid = Path.GetInvalidFileNameChars().Concat(['/', '\\', ':', '*', '?', '"', '<', '>', '|']).ToHashSet();
        var safe = new string(Name.Select(c => invalid.Contains(c) || char.IsControl(c) ? '_' : c).ToArray()).Trim();
        if (safe.Length == 0)
        {
            safe = "format";
        }

        return $"clipboard-{Number:D2}-{safe}.{extension}";
    }
}
