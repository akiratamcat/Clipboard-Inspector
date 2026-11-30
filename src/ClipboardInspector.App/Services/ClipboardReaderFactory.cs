using Avalonia.Controls;
using ClipboardInspector.Core.Model;
using ClipboardInspector.Platform.Windows;

namespace ClipboardInspector.App.Services;

/// <summary>
/// Chooses the clipboard reader for the current operating system.
/// Native readers for macOS/Linux (phase 2) are added here as new platform assemblies.
/// </summary>
public static class ClipboardReaderFactory
{
    /// <summary>Creates a reader usable without a window (command line mode), or <c>null</c> if unsupported.</summary>
    public static IClipboardReader? CreateHeadless()
    {
        if (OperatingSystem.IsWindows())
        {
            return new Win32ClipboardReader();
        }

        return null;
    }

    /// <summary>Creates the reader used by the GUI.</summary>
    public static IClipboardReader Create(TopLevel topLevel)
    {
        ArgumentNullException.ThrowIfNull(topLevel);
        return CreateHeadless() ?? new AvaloniaClipboardReader(() => topLevel.Clipboard);
    }
}
