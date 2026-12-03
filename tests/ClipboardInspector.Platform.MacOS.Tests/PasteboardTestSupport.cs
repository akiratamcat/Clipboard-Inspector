using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace ClipboardInspector.Platform.MacOS.Tests;

/// <summary>
/// A fact that runs only on macOS with pasteboard access. When the pasteboard cannot be used
/// (e.g. AppKit cannot be loaded), the test is skipped, unless the environment variable
/// CLIPBOARD_TESTS_REQUIRED=1 is set, in which case it runs and fails.
/// </summary>
public sealed class MacFactAttribute : FactAttribute
{
    public MacFactAttribute()
    {
        if (!OperatingSystem.IsMacOS())
        {
            Skip = "Requires macOS.";
        }
        else if (PasteboardAvailability.Error is { } error &&
                 Environment.GetEnvironmentVariable("CLIPBOARD_TESTS_REQUIRED") != "1")
        {
            Skip = $"Pasteboard is not accessible in this environment ({error}). Set CLIPBOARD_TESTS_REQUIRED=1 to fail instead.";
        }
    }
}

/// <summary>Checks once whether this process can use the general pasteboard.</summary>
internal static class PasteboardAvailability
{
    private static readonly Lazy<string?> Probe = new(() =>
    {
        if (!OperatingSystem.IsMacOS())
        {
            return null;
        }

        return PasteboardWriter.General() == 0 ? "AppKit or NSPasteboard is not available" : null;
    });

    /// <summary>Gets the reason when the pasteboard cannot be used; <c>null</c> when it is accessible.</summary>
    public static string? Error => Probe.Value;
}

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class PasteboardCollection : ICollectionFixture<PasteboardBackupFixture>
{
    public const string Name = "Pasteboard";
}

/// <summary>
/// Backs up every item and type on the pasteboard before the tests and restores them afterwards.
/// Unlike Windows, all pasteboard data is plain bytes, so everything that could be read is restored.
/// </summary>
public sealed class PasteboardBackupFixture : IDisposable
{
    private readonly List<List<(string Type, byte[] Data)>>? _backup;

    public PasteboardBackupFixture()
    {
        if (OperatingSystem.IsMacOS() && PasteboardAvailability.Error is null)
        {
            _backup = PasteboardWriter.ReadItems();
        }
    }

    public void Dispose()
    {
        if (OperatingSystem.IsMacOS() && _backup is not null)
        {
            PasteboardWriter.SetItems([.. _backup.Select(item => item.ToArray())]);
        }
    }
}

/// <summary>Writes test data to the general pasteboard with AppKit.</summary>
[SupportedOSPlatform("macos")]
internal static class PasteboardWriter
{
    public const string Utf8Text = "public.utf8-plain-text";

    public static nint General()
    {
        var cls = ObjC.NSPasteboard;
        return cls == 0 ? 0 : NativeMethods.Send(cls, ObjC.SelGeneralPasteboard);
    }

    /// <summary>Puts one item with the given types on the pasteboard. No arguments empties it.</summary>
    public static void Set(params (string Type, byte[] Data)[] types) =>
        SetItems(types.Length == 0 ? [] : [types]);

    /// <summary>Replaces the pasteboard contents with the given items.</summary>
    public static void SetItems(params (string Type, byte[] Data)[][] items)
    {
        using var pool = AutoreleasePool.Create();
        var pasteboard = General();
        NativeMethods.SendNInt(pasteboard, ObjC.SelClearContents);
        if (items.Length == 0)
        {
            return;
        }

        var objects = new nint[items.Length];
        try
        {
            for (var i = 0; i < items.Length; i++)
            {
                objects[i] = NativeMethods.Send(NativeMethods.Send(ObjC.NSPasteboardItem, ObjC.SelAlloc), ObjC.SelInit);
                foreach (var (type, data) in items[i])
                {
                    if (NativeMethods.SendBool(objects[i], ObjC.SelSetDataForType, ObjC.ToNSData(data), ObjC.ToNSString(type)) == 0)
                    {
                        throw new InvalidOperationException($"setData:forType: failed for {type}.");
                    }
                }
            }

            var array = CreateArray(objects);
            if (NativeMethods.SendBool(pasteboard, ObjC.SelWriteObjects, array) == 0)
            {
                throw new InvalidOperationException("writeObjects: failed.");
            }
        }
        finally
        {
            foreach (var o in objects.Where(o => o != 0))
            {
                NativeMethods.Send(o, ObjC.SelRelease);
            }
        }
    }

    /// <summary>Reads every item and type currently on the pasteboard.</summary>
    public static List<List<(string Type, byte[] Data)>> ReadItems()
    {
        using var pool = AutoreleasePool.Create();
        var result = new List<List<(string, byte[])>>();
        foreach (var item in ObjC.ToList(NativeMethods.Send(General(), ObjC.SelPasteboardItems)))
        {
            var types = new List<(string, byte[])>();
            foreach (var type in ObjC.ToList(NativeMethods.Send(item, ObjC.SelTypes)))
            {
                var data = NativeMethods.Send(item, ObjC.SelDataForType, type);
                if (data == 0)
                {
                    continue;
                }

                var bytes = new byte[(int)NativeMethods.SendNUInt(data, ObjC.SelLength)];
                if (bytes.Length > 0)
                {
                    Marshal.Copy(NativeMethods.Send(data, ObjC.SelBytes), bytes, 0, bytes.Length);
                }

                types.Add((ObjC.ToManagedString(type)!, bytes));
            }

            if (types.Count > 0)
            {
                result.Add(types);
            }
        }

        return result;
    }

    private static unsafe nint CreateArray(nint[] objects)
    {
        fixed (nint* p = objects)
        {
            return NativeMethods.SendPointerCount(ObjC.NSArray, ObjC.SelArrayWithObjectsCount, (nint)p, (nuint)objects.Length);
        }
    }
}
