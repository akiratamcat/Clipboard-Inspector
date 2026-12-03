using Avalonia.Controls;
using ClipboardInspector.Core.Model;
using ClipboardInspector.Platform.MacOS;
using ClipboardInspector.Platform.Windows;

namespace ClipboardInspector.App.Services;

/// <summary>
/// Chooses the clipboard reader for the current operating system.
/// Native readers for other platforms (Linux, phase 2) are added here as new platform assemblies.
/// </summary>
public static class ClipboardReaderFactory
{
    /// <summary>
    /// Creates the native reader for the current operating system, or <c>null</c> when there is none yet.
    /// Native readers work without a window, so this is also used by the command line mode.
    /// </summary>
    public static IClipboardReader? TryCreateNative()
    {
        if (OperatingSystem.IsWindows())
        {
            return new Win32ClipboardReader();
        }

        if (OperatingSystem.IsMacOS())
        {
            return new AppKitClipboardReader();
        }

        return null;
    }

    /// <summary>Creates the reader used by the GUI.</summary>
    public static IClipboardReader Create(TopLevel topLevel)
    {
        ArgumentNullException.ThrowIfNull(topLevel);
        return TryCreateNative() ?? new AvaloniaClipboardReader(() => topLevel.Clipboard);
    }
}
