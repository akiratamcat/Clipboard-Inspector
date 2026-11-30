using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using ClipboardInspector.Core.Model;

namespace ClipboardInspector.Platform.Windows.Tests;

/// <summary>
/// A fact that runs only on Windows with clipboard access. When the clipboard cannot be opened
/// (e.g. a restricted job or service session), the test is skipped, unless the environment variable
/// CLIPBOARD_TESTS_REQUIRED=1 is set, in which case it runs and fails.
/// </summary>
public sealed class WindowsFactAttribute : FactAttribute
{
    public WindowsFactAttribute()
    {
        if (!OperatingSystem.IsWindows())
        {
            Skip = "Requires Windows.";
        }
        else if (ClipboardAvailability.Error is { } error &&
                 Environment.GetEnvironmentVariable("CLIPBOARD_TESTS_REQUIRED") != "1")
        {
            Skip = $"Clipboard is not accessible in this environment (Win32 error {error}). Set CLIPBOARD_TESTS_REQUIRED=1 to fail instead.";
        }
    }
}

/// <summary>Checks once whether this process can open the clipboard.</summary>
internal static class ClipboardAvailability
{
    private static readonly Lazy<int?> Probe = new(() =>
    {
        if (!OperatingSystem.IsWindows())
        {
            return null;
        }

        var error = 0;
        for (var i = 0; i < 10; i++)
        {
            if (NativeMethods.OpenClipboard(0))
            {
                NativeMethods.CloseClipboard();
                return null;
            }

            error = Marshal.GetLastPInvokeError();
            Thread.Sleep(30);
        }

        return error;
    });

    /// <summary>Gets the Win32 error when the clipboard cannot be opened; <c>null</c> when it is accessible.</summary>
    public static int? Error => Probe.Value;
}

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class ClipboardCollection : ICollectionFixture<ClipboardBackupFixture>
{
    public const string Name = "Clipboard";
}

/// <summary>Backs up readable memory formats before the tests and restores them afterwards (design D-18).</summary>
public sealed class ClipboardBackupFixture : IDisposable
{
    private readonly List<(uint Id, byte[] Data)> _backup = [];

    public ClipboardBackupFixture()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        try
        {
            var snapshot = new Win32ClipboardReader().Capture(CaptureOptions.Default);
            foreach (var f in snapshot.Formats)
            {
                if (f.Win32FormatId is { } id && f.Storage == StorageKind.Bytes && f.Status == EntryStatus.Ok && f.Kind != FormatKind.Win32Private)
                {
                    _backup.Add((id, f.Data));
                }
            }
        }
        catch (ClipboardAccessException)
        {
            // Nothing to restore.
        }
    }

    public void Dispose()
    {
        if (OperatingSystem.IsWindows() && _backup.Count > 0)
        {
            ClipboardWriter.Set(0, [.. _backup]);
        }
    }
}

/// <summary>Writes test data to the clipboard with the Win32 API.</summary>
[SupportedOSPlatform("windows")]
internal static partial class ClipboardWriter
{
    private const uint GmemMoveable = 0x0002;

    public static uint Register(string name) => NativeMethods.RegisterClipboardFormat(name);

    public static void Set(params (uint Id, byte[] Data)[] items) => Set(0, items);

    public static void Set(nint owner, params (uint Id, byte[] Data)[] items)
    {
        Open(owner);
        try
        {
            if (!NativeMethods.EmptyClipboard())
            {
                throw new InvalidOperationException($"EmptyClipboard failed: {Marshal.GetLastPInvokeError()}");
            }

            foreach (var (id, data) in items)
            {
                var h = NativeMethods.GlobalAlloc(GmemMoveable, (nuint)Math.Max(1, data.Length));
                var p = NativeMethods.GlobalLock(h);
                Marshal.Copy(data, 0, p, data.Length);
                NativeMethods.GlobalUnlock(h);
                if (NativeMethods.SetClipboardData(id, h) == 0)
                {
                    NativeMethods.GlobalFree(h);
                    throw new InvalidOperationException($"SetClipboardData({id}) failed: {Marshal.GetLastPInvokeError()}");
                }
            }
        }
        finally
        {
            NativeMethods.CloseClipboard();
        }
    }

    public static void Open(nint owner = 0)
    {
        for (var i = 0; i < 50; i++)
        {
            if (NativeMethods.OpenClipboard(owner))
            {
                return;
            }

            Thread.Sleep(20);
        }

        throw new InvalidOperationException("Could not open the clipboard for the test.");
    }

    /// <summary>Creates a message-only window to act as clipboard owner.</summary>
    public static nint CreateMessageWindow() =>
        CreateWindowEx(0, "STATIC", "ClipboardInspectorTestOwner", 0, 0, 0, 0, 0, -3 /* HWND_MESSAGE */, 0, 0, 0);

    [LibraryImport("user32.dll", EntryPoint = "CreateWindowExW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    private static partial nint CreateWindowEx(uint exStyle, string className, string windowName, uint style, int x, int y, int width, int height, nint parent, nint menu, nint instance, nint param);

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool DestroyWindow(nint hwnd);
}
