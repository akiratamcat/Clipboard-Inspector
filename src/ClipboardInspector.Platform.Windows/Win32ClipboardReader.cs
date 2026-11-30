using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using ClipboardInspector.Core.Formats;
using ClipboardInspector.Core.Model;

namespace ClipboardInspector.Platform.Windows;

/// <summary>Reads the Windows clipboard with the Win32 API, including raw data of every format.</summary>
[SupportedOSPlatform("windows")]
public sealed class Win32ClipboardReader : IClipboardReader
{
    /// <inheritdoc/>
    public string PlatformName => "Windows";

    /// <inheritdoc/>
    public bool SupportsChangeDetection => true;

    /// <inheritdoc/>
    public long? GetSequenceNumber() => NativeMethods.GetClipboardSequenceNumber();

    /// <inheritdoc/>
    public Task<ClipboardSnapshot> CaptureAsync(CaptureOptions options, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);

        // Reading runs on the thread pool so the UI thread is not blocked by delayed rendering (NFR-02).
        return Task.Run(() => Capture(options, cancellationToken), cancellationToken);
    }

    /// <summary>Reads the clipboard synchronously.</summary>
    public ClipboardSnapshot Capture(CaptureOptions options, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        Open(options, cancellationToken);
        var capturedAt = DateTimeOffset.Now;
        List<ClipboardFormatEntry> formats;
        ClipboardOwnerInfo? owner;
        try
        {
            formats = ReadAllFormats(options, cancellationToken);
            owner = GetOwner();
        }
        finally
        {
            NativeMethods.CloseClipboard();
        }

        // Read after closing: GetClipboardData may trigger delayed rendering that changes the
        // sequence number, so this value already includes our own effects (design D-01).
        long sequence = NativeMethods.GetClipboardSequenceNumber();
        return new ClipboardSnapshot(capturedAt, PlatformName, sequence, owner, formats);
    }

    /// <summary>Returns the name of a Windows clipboard format.</summary>
    public static string GetFormatName(uint id)
    {
        if (Win32ClipboardFormats.GetStandardName(id) is { } standard)
        {
            return standard;
        }

        if (id >= Win32ClipboardFormats.RegisteredFirst && GetRegisteredName(id) is { } registered)
        {
            return registered;
        }

        return Win32ClipboardFormats.GetFallbackName(id);
    }

    private static unsafe string? GetRegisteredName(uint id)
    {
        const int capacity = 256;
        char* buffer = stackalloc char[capacity];
        var length = NativeMethods.GetClipboardFormatName(id, buffer, capacity);
        return length > 0 ? new string(buffer, 0, length) : null;
    }

    private static void Open(CaptureOptions options, CancellationToken cancellationToken)
    {
        var attempts = Math.Max(1, options.AccessRetryCount);
        var lastError = 0;
        for (var i = 0; i < attempts; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (NativeMethods.OpenClipboard(0))
            {
                return;
            }

            lastError = Marshal.GetLastPInvokeError();
            if (i + 1 < attempts)
            {
                Thread.Sleep(options.AccessRetryInterval);
            }
        }

        throw new ClipboardAccessException(
            $"Could not open the clipboard after {attempts} attempts (Win32 error {lastError}). Another application may be using it.",
            lastError);
    }

    private static List<ClipboardFormatEntry> ReadAllFormats(CaptureOptions options, CancellationToken cancellationToken)
    {
        var result = new List<ClipboardFormatEntry>();
        uint id = 0;
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Marshal.SetLastPInvokeError(0);
            id = NativeMethods.EnumClipboardFormats(id);
            if (id == 0)
            {
                break;
            }

            result.Add(ReadFormat(result.Count, id, options));
        }

        return result;
    }

    private static ClipboardFormatEntry ReadFormat(int index, uint id, CaptureOptions options)
    {
        var name = GetFormatName(id);
        var kind = Win32ClipboardFormats.Classify(id);
        var storage = Win32ClipboardFormats.GetStorage(id);
        ClipboardFormatEntry Make(long size, byte[] data, EntryStatus status, string? message = null) =>
            new(index, id, name, kind, storage, size, data, status, message);

        if (Win32ClipboardFormats.GetUnreadableReason(id) is { } reason)
        {
            return Make(-1, [], EntryStatus.Unreadable, reason);
        }

        Marshal.SetLastPInvokeError(0);
        var handle = NativeMethods.GetClipboardData(id);
        if (handle == 0)
        {
            var error = Marshal.GetLastPInvokeError();
            return Make(-1, [], EntryStatus.Error, $"GetClipboardData failed (Win32 error {error}).");
        }

        try
        {
            return storage switch
            {
                StorageKind.GdiBitmap => ReadBitmap(handle, Make),
                StorageKind.GdiEnhancedMetafile => ReadEnhMetaFile(handle, options, Make),
                StorageKind.GdiPalette => ReadPalette(handle, Make),
                _ => ReadGlobal(handle, options, Make),
            };
        }
#pragma warning disable CA1031 // One broken format must not abort the whole capture.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            return Make(-1, [], EntryStatus.Error, $"{ex.GetType().Name}: {ex.Message}");
        }
    }

    private delegate ClipboardFormatEntry EntryFactory(long size, byte[] data, EntryStatus status, string? message = null);

    private static ClipboardFormatEntry ReadGlobal(nint handle, CaptureOptions options, EntryFactory make)
    {
        var size = (long)NativeMethods.GlobalSize(handle);
        if (size == 0)
        {
            var error = Marshal.GetLastPInvokeError();
            return error == 0
                ? make(0, [], EntryStatus.Ok)
                : make(-1, [], EntryStatus.Error, $"GlobalSize failed (Win32 error {error}). The handle may not be an HGLOBAL.");
        }

        var pointer = NativeMethods.GlobalLock(handle);
        if (pointer == 0)
        {
            return make(size, [], EntryStatus.Error, $"GlobalLock failed (Win32 error {Marshal.GetLastPInvokeError()}).");
        }

        try
        {
            var toRead = (int)Math.Min(size, Math.Min(options.MaxBytesPerFormat, Array.MaxLength));
            var data = new byte[toRead];
            Marshal.Copy(pointer, data, 0, toRead);
            return toRead < size
                ? make(size, data, EntryStatus.Truncated, $"Only the first {toRead:N0} of {size:N0} bytes were read.")
                : make(size, data, EntryStatus.Ok);
        }
        finally
        {
            NativeMethods.GlobalUnlock(handle);
        }
    }

    private static unsafe ClipboardFormatEntry ReadBitmap(nint handle, EntryFactory make)
    {
        // BITMAP is 24 bytes on 32-bit and 32 bytes on 64-bit processes.
        var buffer = new byte[32];
        int written;
        fixed (byte* p = buffer)
        {
            written = NativeMethods.GetObject(handle, IntPtr.Size == 8 ? 32 : 24, p);
        }

        if (written <= 0)
        {
            return make(-1, [], EntryStatus.Error, $"GetObject failed (Win32 error {Marshal.GetLastPInvokeError()}).");
        }

        return make(written, buffer.AsSpan(0, written).ToArray(), EntryStatus.Ok, "BITMAP structure returned by GetObject.");
    }

    private static unsafe ClipboardFormatEntry ReadEnhMetaFile(nint handle, CaptureOptions options, EntryFactory make)
    {
        var size = NativeMethods.GetEnhMetaFileBits(handle, 0, null);
        if (size == 0)
        {
            return make(-1, [], EntryStatus.Error, $"GetEnhMetaFileBits failed (Win32 error {Marshal.GetLastPInvokeError()}).");
        }

        if (size > options.MaxBytesPerFormat)
        {
            // GetEnhMetaFileBits cannot return a partial metafile; report the size only.
            return make(size, [], EntryStatus.Error, $"Metafile ({size:N0} bytes) exceeds the read limit.");
        }

        var data = new byte[size];
        fixed (byte* p = data)
        {
            NativeMethods.GetEnhMetaFileBits(handle, size, p);
        }

        return make(size, data, EntryStatus.Ok);
    }

    private static unsafe ClipboardFormatEntry ReadPalette(nint handle, EntryFactory make)
    {
        var count = NativeMethods.GetPaletteEntries(handle, 0, 0, null);
        if (count == 0)
        {
            return make(0, [], EntryStatus.Ok, "Empty palette.");
        }

        var data = new byte[count * 4];
        fixed (byte* p = data)
        {
            count = NativeMethods.GetPaletteEntries(handle, 0, count, p);
        }

        return make(data.Length, data.AsSpan(0, (int)count * 4).ToArray(), EntryStatus.Ok, "PALETTEENTRY array returned by GetPaletteEntries.");
    }

    private static unsafe ClipboardOwnerInfo? GetOwner()
    {
        var hwnd = NativeMethods.GetClipboardOwner();
        if (hwnd == 0)
        {
            return null;
        }

        string? windowClass = null;
        const int capacity = 256;
        char* buffer = stackalloc char[capacity];
        var length = NativeMethods.GetClassName(hwnd, buffer, capacity);
        if (length > 0)
        {
            windowClass = new string(buffer, 0, length);
        }

        int? pid = null;
        string? processName = null;
        if (NativeMethods.GetWindowThreadProcessId(hwnd, out var rawPid) != 0 && rawPid != 0)
        {
            pid = (int)rawPid;
            try
            {
                using var process = Process.GetProcessById(pid.Value);
                processName = process.ProcessName;
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception)
            {
                // The process may have exited or be inaccessible.
            }
        }

        return new ClipboardOwnerInfo(pid, processName, windowClass);
    }
}
