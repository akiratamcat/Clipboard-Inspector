using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Media;

namespace ClipboardInspector.App.Views;

/// <summary>
/// Bindable switch for nearest-neighbor image scaling (FR-17 preview zoom).
/// <c>RenderOptions.BitmapInterpolationMode</c> cannot be set from XAML styles in this Avalonia version,
/// so this attached property applies it with <see cref="RenderOptions.SetBitmapInterpolationMode"/>.
/// </summary>
public static class ImageScaling
{
    /// <summary>When true, the visual draws bitmaps with nearest-neighbor interpolation (sharp pixels when enlarged).</summary>
    public static readonly AttachedProperty<bool> NearestNeighborProperty =
        AvaloniaProperty.RegisterAttached<Visual, bool>("NearestNeighbor", typeof(ImageScaling));

    static ImageScaling()
    {
        NearestNeighborProperty.Changed.AddClassHandler<Visual>((visual, e) =>
            RenderOptions.SetBitmapInterpolationMode(
                visual,
                e.GetNewValue<bool>() ? BitmapInterpolationMode.None : BitmapInterpolationMode.HighQuality));
    }

    /// <summary>Gets the value of <see cref="NearestNeighborProperty"/>.</summary>
    public static bool GetNearestNeighbor(Visual visual) => visual.GetValue(NearestNeighborProperty);

    /// <summary>Sets the value of <see cref="NearestNeighborProperty"/>.</summary>
    public static void SetNearestNeighbor(Visual visual, bool value) => visual.SetValue(NearestNeighborProperty, value);
}
