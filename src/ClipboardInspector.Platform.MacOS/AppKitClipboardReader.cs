using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using ClipboardInspector.Core.Model;

namespace ClipboardInspector.Platform.MacOS;

/// <summary>Reads the macOS general pasteboard with AppKit (NSPasteboard), including raw data of every type.</summary>
/// <remarks>
/// Each type of each pasteboard item becomes one format entry, in item order and then in the order the item
/// lists its types. The type identifier (UTI, e.g. <c>public.utf8-plain-text</c>) is the format name.
/// macOS does not tell which application wrote the pasteboard, so <see cref="ClipboardSnapshot.Owner"/> is always null.
/// </remarks>
[SupportedOSPlatform("macos")]
public sealed class AppKitClipboardReader : IClipboardReader
{
    /// <inheritdoc/>
    public string PlatformName => "macOS";

    /// <inheritdoc/>
    public bool SupportsChangeDetection => true;

    /// <inheritdoc/>
    /// <remarks>NSPasteboard.changeCount. Returns <c>null</c> when AppKit is not available.</remarks>
    public long? GetSequenceNumber()
    {
        using var pool = AutoreleasePool.Create();
        var pasteboard = GetGeneralPasteboard();
        return pasteboard == 0 ? null : NativeMethods.SendNInt(pasteboard, ObjC.SelChangeCount);
    }

    /// <inheritdoc/>
    public Task<ClipboardSnapshot> CaptureAsync(CaptureOptions options, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);

        // NSPasteboard can be read from any thread; reading off the UI thread keeps the GUI responsive
        // while another application provides lazily rendered data (NFR-02).
        return Task.Run(() => Capture(options, cancellationToken), cancellationToken);
    }

    /// <summary>Reads the pasteboard synchronously.</summary>
    /// <remarks>
    /// NSPasteboard has no lock. When the change count differs before and after reading, another application
    /// changed the pasteboard in between and the read is repeated (up to <see cref="CaptureOptions.AccessRetryCount"/> times),
    /// so that a snapshot never mixes old and new contents unless the pasteboard keeps changing.
    /// </remarks>
    /// <exception cref="ClipboardAccessException">AppKit or the general pasteboard is not available.</exception>
    public ClipboardSnapshot Capture(CaptureOptions options, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        var attempts = Math.Max(1, options.AccessRetryCount);
        for (var attempt = 1; ; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            using var pool = AutoreleasePool.Create();
            var pasteboard = GetGeneralPasteboard();
            if (pasteboard == 0)
            {
                throw new ClipboardAccessException("The macOS pasteboard is not available (AppKit could not be loaded).");
            }

            var capturedAt = DateTimeOffset.Now;
            var before = NativeMethods.SendNInt(pasteboard, ObjC.SelChangeCount);
            var formats = ReadAllFormats(pasteboard, options, cancellationToken);
            var after = NativeMethods.SendNInt(pasteboard, ObjC.SelChangeCount);
            if (before == after || attempt >= attempts)
            {
                return new ClipboardSnapshot(capturedAt, PlatformName, after, null, formats);
            }

            Thread.Sleep(options.AccessRetryInterval);
        }
    }

    private static nint GetGeneralPasteboard()
    {
        var cls = ObjC.NSPasteboard;
        return cls == 0 ? 0 : NativeMethods.Send(cls, ObjC.SelGeneralPasteboard);
    }

    private static List<ClipboardFormatEntry> ReadAllFormats(nint pasteboard, CaptureOptions options, CancellationToken cancellationToken)
    {
        var result = new List<ClipboardFormatEntry>();
        var items = ObjC.ToList(NativeMethods.Send(pasteboard, ObjC.SelPasteboardItems));
        for (var itemIndex = 0; itemIndex < items.Count; itemIndex++)
        {
            var item = items[itemIndex];
            var note = PasteboardTypes.ItemNote(itemIndex, items.Count);
            foreach (var typeObject in ObjC.ToList(NativeMethods.Send(item, ObjC.SelTypes)))
            {
                cancellationToken.ThrowIfCancellationRequested();
                var type = ObjC.ToManagedString(typeObject) ?? string.Empty;
                result.Add(ReadType(result.Count, item, typeObject, type, note, options));
            }
        }

        return result;
    }

    private static ClipboardFormatEntry ReadType(int index, nint item, nint typeObject, string type, string? note, CaptureOptions options)
    {
        var kind = PasteboardTypes.Classify(type);
        ClipboardFormatEntry Make(StorageKind storage, long size, byte[] data, EntryStatus status, string? message) =>
            new(index, null, type, kind, storage, size, data, status, Join(message, note));

        try
        {
            // dataForType: may ask the writing application to render promised data, and returns nil
            // when it cannot (for example, the application has quit).
            var nsData = NativeMethods.Send(item, ObjC.SelDataForType, typeObject);
            if (nsData == 0)
            {
                return Make(StorageKind.None, -1, [], EntryStatus.Error, "The pasteboard returned no data for this type.");
            }

            var size = (long)NativeMethods.SendNUInt(nsData, ObjC.SelLength);
            var toRead = (int)Math.Min(size, Math.Min(options.MaxBytesPerFormat, Array.MaxLength));
            var data = new byte[toRead];
            if (toRead > 0)
            {
                Marshal.Copy(NativeMethods.Send(nsData, ObjC.SelBytes), data, 0, toRead);
            }

            return toRead < size
                ? Make(StorageKind.Bytes, size, data, EntryStatus.Truncated, $"Only the first {toRead:N0} of {size:N0} bytes were read.")
                : Make(StorageKind.Bytes, size, data, EntryStatus.Ok, null);
        }
#pragma warning disable CA1031 // One broken type must not abort the whole capture.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            return Make(StorageKind.None, -1, [], EntryStatus.Error, $"{ex.GetType().Name}: {ex.Message}");
        }
    }

    private static string? Join(string? first, string? second) =>
        first is null ? second : second is null ? first : $"{first} {second}";
}
