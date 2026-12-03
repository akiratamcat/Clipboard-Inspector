using ClipboardInspector.Core.Model;

namespace ClipboardInspector.Platform.MacOS;

/// <summary>Platform-independent rules for macOS pasteboard types, kept apart from the AppKit calls so they can be tested on any OS.</summary>
public static class PasteboardTypes
{
    /// <summary>Classifies a pasteboard type identifier.</summary>
    /// <remarks>
    /// <c>public.*</c> types are defined by Apple (<see cref="FormatKind.Standard"/>); <c>dyn.*</c> types are generated
    /// by the system for identifiers it does not know (<see cref="FormatKind.Unclassified"/>); all others are declared
    /// by applications, usually in reverse-DNS form (<see cref="FormatKind.Registered"/>).
    /// </remarks>
    public static FormatKind Classify(string type)
    {
        ArgumentNullException.ThrowIfNull(type);
        if (type.StartsWith("public.", StringComparison.Ordinal))
        {
            return FormatKind.Standard;
        }

        if (type.StartsWith("dyn.", StringComparison.Ordinal) || type.Length == 0)
        {
            return FormatKind.Unclassified;
        }

        return FormatKind.Registered;
    }

    /// <summary>Returns the note that tells which pasteboard item an entry belongs to, or null for a single item.</summary>
    public static string? ItemNote(int itemIndex, int itemCount) =>
        itemCount > 1 ? $"Pasteboard item {itemIndex + 1} of {itemCount}." : null;
}
