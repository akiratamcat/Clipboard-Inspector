using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace ClipboardInspector.Platform.MacOS;

/// <summary>Objective-C runtime declarations used to call AppKit (NSPasteboard) without bindings.</summary>
/// <remarks>
/// Every message is sent through <c>objc_msgSend</c>, declared once per signature. None of the signatures
/// take floating-point or struct arguments, so the plain C calling convention matches on x64 and arm64.
/// </remarks>
[SupportedOSPlatform("macos")]
internal static partial class NativeMethods
{
    private const string LibObjC = "/usr/lib/libobjc.A.dylib";
    private const string AppKitPath = "/System/Library/Frameworks/AppKit.framework/AppKit";

    private static readonly Lazy<bool> AppKitLoaded = new(() => NativeLibrary.TryLoad(AppKitPath, out _));

    /// <summary>Loads AppKit so that its classes (NSPasteboard) are registered with the runtime.</summary>
    /// <returns><c>true</c> when AppKit is available.</returns>
    /// <remarks>The GUI loads AppKit through Avalonia, but the command line mode and tests do not.</remarks>
    public static bool EnsureAppKit() => AppKitLoaded.Value;

    [LibraryImport(LibObjC, EntryPoint = "objc_getClass", StringMarshalling = StringMarshalling.Utf8)]
    public static partial nint GetClass(string name);

    [LibraryImport(LibObjC, EntryPoint = "sel_registerName", StringMarshalling = StringMarshalling.Utf8)]
    public static partial nint Selector(string name);

    [LibraryImport(LibObjC, EntryPoint = "objc_autoreleasePoolPush")]
    public static partial nint AutoreleasePoolPush();

    [LibraryImport(LibObjC, EntryPoint = "objc_autoreleasePoolPop")]
    public static partial void AutoreleasePoolPop(nint pool);

    /// <summary><c>id [receiver selector]</c>.</summary>
    [LibraryImport(LibObjC, EntryPoint = "objc_msgSend")]
    public static partial nint Send(nint receiver, nint selector);

    /// <summary><c>id [receiver selector:arg]</c>.</summary>
    [LibraryImport(LibObjC, EntryPoint = "objc_msgSend")]
    public static partial nint Send(nint receiver, nint selector, nint arg);

    /// <summary><c>id [receiver selector:arg1 second:arg2]</c>.</summary>
    [LibraryImport(LibObjC, EntryPoint = "objc_msgSend")]
    public static partial nint Send(nint receiver, nint selector, nint arg1, nint arg2);

    /// <summary><c>id [receiver selector:(NSUInteger)arg]</c>.</summary>
    [LibraryImport(LibObjC, EntryPoint = "objc_msgSend")]
    public static partial nint SendIndex(nint receiver, nint selector, nuint arg);

    /// <summary><c>id [receiver selector:pointer second:(NSUInteger)count]</c>.</summary>
    [LibraryImport(LibObjC, EntryPoint = "objc_msgSend")]
    public static partial nint SendPointerCount(nint receiver, nint selector, nint pointer, nuint count);

    /// <summary><c>NSUInteger [receiver selector]</c>.</summary>
    [LibraryImport(LibObjC, EntryPoint = "objc_msgSend")]
    public static partial nuint SendNUInt(nint receiver, nint selector);

    /// <summary><c>NSInteger [receiver selector]</c>.</summary>
    [LibraryImport(LibObjC, EntryPoint = "objc_msgSend")]
    public static partial nint SendNInt(nint receiver, nint selector);

    /// <summary><c>BOOL [receiver selector:arg1 second:arg2]</c>.</summary>
    [LibraryImport(LibObjC, EntryPoint = "objc_msgSend")]
    public static partial byte SendBool(nint receiver, nint selector, nint arg1, nint arg2);

    /// <summary><c>BOOL [receiver selector:arg]</c>.</summary>
    [LibraryImport(LibObjC, EntryPoint = "objc_msgSend")]
    public static partial byte SendBool(nint receiver, nint selector, nint arg);
}

/// <summary>Cached classes and selectors.</summary>
[SupportedOSPlatform("macos")]
internal static class ObjC
{
    public static readonly nint SelAlloc = NativeMethods.Selector("alloc");
    public static readonly nint SelInit = NativeMethods.Selector("init");
    public static readonly nint SelRelease = NativeMethods.Selector("release");
    public static readonly nint SelCount = NativeMethods.Selector("count");
    public static readonly nint SelObjectAtIndex = NativeMethods.Selector("objectAtIndex:");
    public static readonly nint SelArrayWithObjectsCount = NativeMethods.Selector("arrayWithObjects:count:");
    public static readonly nint SelUtf8String = NativeMethods.Selector("UTF8String");
    public static readonly nint SelStringWithUtf8String = NativeMethods.Selector("stringWithUTF8String:");
    public static readonly nint SelLength = NativeMethods.Selector("length");
    public static readonly nint SelBytes = NativeMethods.Selector("bytes");
    public static readonly nint SelDataWithBytesLength = NativeMethods.Selector("dataWithBytes:length:");
    public static readonly nint SelGeneralPasteboard = NativeMethods.Selector("generalPasteboard");
    public static readonly nint SelChangeCount = NativeMethods.Selector("changeCount");
    public static readonly nint SelPasteboardItems = NativeMethods.Selector("pasteboardItems");
    public static readonly nint SelTypes = NativeMethods.Selector("types");
    public static readonly nint SelDataForType = NativeMethods.Selector("dataForType:");
    public static readonly nint SelClearContents = NativeMethods.Selector("clearContents");
    public static readonly nint SelSetDataForType = NativeMethods.Selector("setData:forType:");
    public static readonly nint SelWriteObjects = NativeMethods.Selector("writeObjects:");

    public static nint NSString => NativeMethods.GetClass("NSString");

    public static nint NSData => NativeMethods.GetClass("NSData");

    public static nint NSArray => NativeMethods.GetClass("NSArray");

    /// <summary>Returns the NSPasteboard class, or 0 when AppKit cannot be loaded.</summary>
    public static nint NSPasteboard => NativeMethods.EnsureAppKit() ? NativeMethods.GetClass("NSPasteboard") : 0;

    /// <summary>Returns the NSPasteboardItem class, or 0 when AppKit cannot be loaded.</summary>
    public static nint NSPasteboardItem => NativeMethods.EnsureAppKit() ? NativeMethods.GetClass("NSPasteboardItem") : 0;

    /// <summary>Converts an NSString to a managed string.</summary>
    public static string? ToManagedString(nint nsString) =>
        nsString == 0 ? null : Marshal.PtrToStringUTF8(NativeMethods.Send(nsString, SelUtf8String));

    /// <summary>Creates an autoreleased NSString.</summary>
    public static nint ToNSString(string value)
    {
        var utf8 = Marshal.StringToCoTaskMemUTF8(value);
        try
        {
            return NativeMethods.Send(NSString, SelStringWithUtf8String, utf8);
        }
        finally
        {
            Marshal.FreeCoTaskMem(utf8);
        }
    }

    /// <summary>Creates an autoreleased NSData holding a copy of <paramref name="data"/>.</summary>
    public static unsafe nint ToNSData(byte[] data)
    {
        fixed (byte* p = data)
        {
            return NativeMethods.SendPointerCount(NSData, SelDataWithBytesLength, (nint)p, (nuint)data.Length);
        }
    }

    /// <summary>Returns the elements of an NSArray.</summary>
    public static List<nint> ToList(nint nsArray)
    {
        var result = new List<nint>();
        if (nsArray == 0)
        {
            return result;
        }

        var count = NativeMethods.SendNUInt(nsArray, SelCount);
        for (nuint i = 0; i < count; i++)
        {
            result.Add(NativeMethods.SendIndex(nsArray, SelObjectAtIndex, i));
        }

        return result;
    }
}

/// <summary>Drains Objective-C objects autoreleased on this thread when disposed.</summary>
[SupportedOSPlatform("macos")]
internal readonly struct AutoreleasePool : IDisposable
{
    private readonly nint _pool;

    private AutoreleasePool(nint pool) => _pool = pool;

    public static AutoreleasePool Create() => new(NativeMethods.AutoreleasePoolPush());

    public void Dispose() => NativeMethods.AutoreleasePoolPop(_pool);
}
