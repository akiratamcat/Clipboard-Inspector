using System.Globalization;
using Avalonia.Data.Converters;
using Avalonia.Media.Imaging;

namespace ClipboardInspector.App.Converters;

/// <summary>Converts encoded image bytes to a <see cref="Bitmap"/>; returns <c>null</c> when decoding fails.</summary>
public sealed class BytesToBitmapConverter : IValueConverter
{
    /// <summary>Gets the shared instance.</summary>
    public static BytesToBitmapConverter Instance { get; } = new();

    /// <inheritdoc/>
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not byte[] { Length: > 0 } bytes)
        {
            return null;
        }

        try
        {
            using var stream = new MemoryStream(bytes, writable: false);
            return new Bitmap(stream);
        }
#pragma warning disable CA1031 // Undecodable images simply have no preview.
        catch (Exception)
#pragma warning restore CA1031
        {
            return null;
        }
    }

    /// <inheritdoc/>
    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
