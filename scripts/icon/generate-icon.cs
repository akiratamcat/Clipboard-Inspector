#:package SkiaSharp

// Generates the application icon (a clipboard with a format list, inspected by a magnifying glass).
//   dotnet run scripts/icon/generate-icon.cs
// Writes:
//   src/ClipboardInspector.App/Assets/app.ico      Windows executable / window icon (16-256 px, PNG entries)
//   src/ClipboardInspector.App/Assets/app-512.png  Large image for README and future macOS/Linux packaging
using SkiaSharp;

var root = FindRepositoryRoot();
var assets = Path.Combine(root, "src", "ClipboardInspector.App", "Assets");
Directory.CreateDirectory(assets);

int[] icoSizes = [16, 20, 24, 32, 40, 48, 64, 96, 128, 256];
var images = icoSizes.Select(size => (size, png: Render(size))).ToList();
WriteIco(Path.Combine(assets, "app.ico"), images);
File.WriteAllBytes(Path.Combine(assets, "app-512.png"), Render(512));
Console.WriteLine($"Wrote app.ico ({string.Join(", ", icoSizes)} px) and app-512.png to {assets}");

static byte[] Render(int size)
{
    using var surface = SKSurface.Create(new SKImageInfo(size, size, SKColorType.Rgba8888, SKAlphaType.Premul));
    var c = surface.Canvas;
    c.Clear(SKColors.Transparent);
    c.Scale(size / 256f);
    var small = size <= 24;

    // Background: rounded square with a blue gradient.
    using (var bg = new SKPaint { IsAntialias = true })
    {
        bg.Shader = SKShader.CreateLinearGradient(
            new SKPoint(0, 8), new SKPoint(0, 248),
            [SKColor.Parse("#3B82F6"), SKColor.Parse("#1D4ED8")], SKShaderTileMode.Clamp);
        c.DrawRoundRect(new SKRect(8, 8, 248, 248), 52, 52, bg);
    }

    // Clipboard board with a soft shadow.
    var board = new SKRect(44, 46, 172, 220);
    using (var shadow = new SKPaint { IsAntialias = true, Color = new SKColor(0, 0, 0, 60) })
    {
        if (!small)
        {
            shadow.MaskFilter = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, 6);
        }

        c.DrawRoundRect(Offset(board, 0, 6), 16, 16, shadow);
    }

    using (var paper = new SKPaint { IsAntialias = true, Color = SKColor.Parse("#F8FAFC") })
    {
        c.DrawRoundRect(board, 16, 16, paper);
    }

    // Clip at the top.
    using (var clip = new SKPaint { IsAntialias = true, Color = SKColor.Parse("#334155") })
    {
        c.DrawRoundRect(new SKRect(78, 30, 138, 64), 12, 12, clip);
    }

    using (var hole = new SKPaint { IsAntialias = true, Color = SKColor.Parse("#F8FAFC") })
    {
        if (!small)
        {
            c.DrawCircle(108, 42, 6, hole);
        }
    }

    // Format list: a colored type tag and a gray bar per row.
    SKColor[] tags = [SKColor.Parse("#F97316"), SKColor.Parse("#22C55E"), SKColor.Parse("#A855F7"), SKColor.Parse("#0EA5E9")];
    float[] widths = [70, 52, 62, 40];
    var rows = small ? 2 : 4;
    var rowTop = small ? 92f : 84f;
    var rowStep = small ? 44f : 30f;
    var rowHeight = small ? 22f : 14f;
    for (var i = 0; i < rows; i++)
    {
        var y = rowTop + (i * rowStep);
        using var tag = new SKPaint { IsAntialias = true, Color = tags[i] };
        using var bar = new SKPaint { IsAntialias = true, Color = SKColor.Parse("#CBD5E1") };
        c.DrawRoundRect(new SKRect(62, y, 62 + rowHeight, y + rowHeight), 4, 4, tag);
        c.DrawRoundRect(new SKRect(70 + rowHeight, y, 70 + rowHeight + widths[i], y + rowHeight), rowHeight / 2, rowHeight / 2, bar);
    }

    // Magnifying glass over the lower right.
    var center = new SKPoint(170, 166);
    const float lensRadius = 46;

    using (var handle = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeCap = SKStrokeCap.Round })
    {
        handle.Color = SKColor.Parse("#0F172A");
        handle.StrokeWidth = 30;
        c.DrawLine(center.X + 34, center.Y + 34, 228, 228, handle);
        handle.Color = SKColor.Parse("#F59E0B");
        handle.StrokeWidth = 20;
        c.DrawLine(center.X + 36, center.Y + 36, 226, 226, handle);
    }

    // Lens content: an enlarged row of the list.
    c.Save();
    using (var lensPath = new SKPath())
    {
        lensPath.AddCircle(center.X, center.Y, lensRadius);
        c.ClipPath(lensPath, antialias: true);
        using var glass = new SKPaint { IsAntialias = true, Color = SKColor.Parse("#E0F2FE") };
        c.DrawCircle(center, lensRadius, glass);
        using var tag = new SKPaint { IsAntialias = true, Color = tags[2] };
        using var bar = new SKPaint { IsAntialias = true, Color = SKColor.Parse("#64748B") };
        c.DrawRoundRect(new SKRect(center.X - 34, center.Y - 13, center.X - 8, center.Y + 13), 6, 6, tag);
        c.DrawRoundRect(new SKRect(center.X - 1, center.Y - 13, center.X + 60, center.Y + 13), 13, 13, bar);
        using var shine = new SKPaint { IsAntialias = true, Color = new SKColor(255, 255, 255, 110) };
        if (!small)
        {
            c.DrawOval(new SKRect(center.X - 34, center.Y - 38, center.X + 6, center.Y - 22), shine);
        }
    }

    c.Restore();

    // Lens ring: dark ring with a white outline so it stands out on both blue and white.
    using (var ring = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke })
    {
        ring.Color = SKColors.White;
        ring.StrokeWidth = small ? 26 : 22;
        c.DrawCircle(center, lensRadius + 2, ring);
        ring.Color = SKColor.Parse("#0F172A");
        ring.StrokeWidth = small ? 18 : 13;
        c.DrawCircle(center, lensRadius + 2, ring);
    }

    using var image = surface.Snapshot();
    using var data = image.Encode(SKEncodedImageFormat.Png, 100);
    return data.ToArray();
}

static SKRect Offset(SKRect r, float dx, float dy) => new(r.Left + dx, r.Top + dy, r.Right + dx, r.Bottom + dy);

// ICO with PNG-compressed entries (supported by Windows Vista and later).
static void WriteIco(string path, IReadOnlyList<(int Size, byte[] Png)> images)
{
    using var stream = File.Create(path);
    using var w = new BinaryWriter(stream);
    w.Write((ushort)0); // reserved
    w.Write((ushort)1); // type: icon
    w.Write((ushort)images.Count);
    var offset = 6 + (16 * images.Count);
    foreach (var (size, png) in images)
    {
        w.Write((byte)(size >= 256 ? 0 : size)); // width (0 = 256)
        w.Write((byte)(size >= 256 ? 0 : size)); // height
        w.Write((byte)0); // palette colors
        w.Write((byte)0); // reserved
        w.Write((ushort)1); // color planes
        w.Write((ushort)32); // bits per pixel
        w.Write(png.Length);
        w.Write(offset);
        offset += png.Length;
    }

    foreach (var (_, png) in images)
    {
        w.Write(png);
    }
}

static string FindRepositoryRoot()
{
    var dir = new DirectoryInfo(Environment.CurrentDirectory);
    while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "ClipboardInspector.slnx")))
    {
        dir = dir.Parent;
    }

    return dir?.FullName ?? throw new InvalidOperationException("Run this script inside the repository.");
}
