namespace ClipboardInspector.Core.Model;

/// <summary>Reads the system clipboard.</summary>
public interface IClipboardReader
{
    /// <summary>Gets a human readable platform name, e.g. "Windows".</summary>
    string PlatformName { get; }

    /// <summary>Gets a value indicating whether <see cref="GetSequenceNumber"/> can be used to detect changes.</summary>
    bool SupportsChangeDetection { get; }

    /// <summary>Returns a cheap value that changes whenever the clipboard changes; <c>null</c> when unsupported.</summary>
    /// <remarks>
    /// The same value as <see cref="ClipboardSnapshot.SequenceNumber"/> (Windows: GetClipboardSequenceNumber;
    /// macOS: NSPasteboard.changeCount).
    /// </remarks>
    long? GetSequenceNumber();

    /// <summary>Reads all formats on the clipboard.</summary>
    /// <exception cref="ClipboardAccessException">The clipboard could not be opened.</exception>
    Task<ClipboardSnapshot> CaptureAsync(CaptureOptions options, CancellationToken cancellationToken = default);
}

/// <summary>Options for <see cref="IClipboardReader.CaptureAsync"/>.</summary>
public sealed record CaptureOptions
{
    /// <summary>Default per-format read limit (256 MiB).</summary>
    public const long DefaultMaxBytesPerFormat = 256L * 1024 * 1024;

    /// <summary>Gets the default options.</summary>
    public static CaptureOptions Default { get; } = new();

    /// <summary>Gets the maximum number of bytes read for a single format.</summary>
    public long MaxBytesPerFormat { get; init; } = DefaultMaxBytesPerFormat;

    /// <summary>
    /// Gets the number of attempts to access the clipboard when it is temporarily unavailable
    /// (Windows: opening it while another process holds it open).
    /// </summary>
    public int AccessRetryCount { get; init; } = 10;

    /// <summary>Gets the delay between attempts to access the clipboard.</summary>
    public TimeSpan AccessRetryInterval { get; init; } = TimeSpan.FromMilliseconds(30);
}

/// <summary>Thrown when the clipboard cannot be accessed (for example, it is locked by another process).</summary>
public sealed class ClipboardAccessException : Exception
{
    /// <summary>Initializes a new instance of the <see cref="ClipboardAccessException"/> class.</summary>
    public ClipboardAccessException(string message, int? nativeErrorCode = null)
        : base(message)
    {
        NativeErrorCode = nativeErrorCode;
    }

    /// <summary>Initializes a new instance of the <see cref="ClipboardAccessException"/> class.</summary>
    public ClipboardAccessException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    /// <summary>Gets the operating system error code, if any.</summary>
    public int? NativeErrorCode { get; }
}
