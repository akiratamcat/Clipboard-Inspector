using System.Runtime.Versioning;

namespace ClipboardInspector.Platform.Windows;

/// <summary>Connects a GUI-subsystem (WinExe) process to the console of its parent, if any.</summary>
[SupportedOSPlatform("windows")]
public static class ConsoleAttacher
{
    /// <summary>Attaches to the parent console so that command line output is visible. Returns true on success.</summary>
    public static bool AttachToParent()
    {
        if (!NativeMethods.AttachConsole(NativeMethods.AttachParentProcess))
        {
            return false;
        }

        // Re-open the standard streams on the attached console.
        var stdout = new StreamWriter(Console.OpenStandardOutput()) { AutoFlush = true };
        var stderr = new StreamWriter(Console.OpenStandardError()) { AutoFlush = true };
        Console.SetOut(stdout);
        Console.SetError(stderr);
        return true;
    }
}
