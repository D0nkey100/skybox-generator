using System.Runtime.InteropServices;
using SkiaSharp;

namespace SkyboxGenerator;

internal static class ImageIO
{
    /// <summary>Writes RGBA bytes (top row first) as an opaque sRGB PNG.</summary>
    public static void WritePng(string path, byte[] rgba, int width, int height)
    {
        var info = new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Opaque, SKColorSpace.CreateSrgb());
        using var bmp = new SKBitmap(info);
        Marshal.Copy(rgba, 0, bmp.GetPixels(), width * height * 4);
        SavePng(bmp, path);
    }

    public static void SavePng(SKBitmap bmp, string path)
    {
        using var img = SKImage.FromBitmap(bmp);
        using var data = img.Encode(SKEncodedImageFormat.Png, 100);
        using var fs = File.Create(path);
        data.SaveTo(fs);
    }

    /// <summary>Reads a PNG back as RGBA bytes, top row first.</summary>
    public static (byte[] Rgba, int Width, int Height, bool Opaque) ReadPng(string path)
    {
        using var src = SKBitmap.Decode(path) ?? throw new InvalidDataException("Cannot read " + path);
        var info = new SKImageInfo(src.Width, src.Height, SKColorType.Rgba8888, SKAlphaType.Unpremul);
        using var bmp = new SKBitmap(info);
        if (!src.CopyTo(bmp, SKColorType.Rgba8888)) throw new InvalidDataException("Cannot convert " + path);
        var bytes = new byte[src.Width * src.Height * 4];
        Marshal.Copy(bmp.GetPixels(), bytes, 0, bytes.Length);
        bool opaque = true;
        for (int i = 3; i < bytes.Length; i += 4) if (bytes[i] != 255) { opaque = false; break; }
        return (bytes, src.Width, src.Height, opaque);
    }
}

internal static class Exporter
{
    /// <summary>
    /// Writes "parent/sky name/" with panorama_0..5.png, sky.json and the test/ set. Returns the folder.
    /// </summary>
    public static async Task<string> Export(SkyPreset preset, SkyControl sky, string parentFolder)
    {
        var p = preset.Clone();
        int n = p.ExportSize == 2048 ? 2048 : 1024;
        string dir = Path.Combine(parentFolder, PresetIO.SafeFolderName(p.Name));

        // Six calls to the same render function the preview uses: 90 degrees, square.
        var faces = await sky.RunGl(r =>
            Faces.Table.Select(f => r.RenderToPixels(p, f.Forward, f.Right, f.Up, 90, n, n)).ToArray());

        await Task.Run(() =>
        {
            Directory.CreateDirectory(dir);
            for (int i = 0; i < Faces.Table.Length; i++)
                ImageIO.WritePng(Path.Combine(dir, Faces.Table[i].File + ".png"), faces[i], n, n);
            File.WriteAllText(Path.Combine(dir, "sky.json"), PresetIO.ToJson(p));
            WriteTestSet(Path.Combine(dir, "test"), n);
        });
        return dir;
    }

    static readonly SKColor[] TestColours =
    {
        new(0xC0, 0x39, 0x2B), new(0x27, 0x6F, 0xBF), new(0x2E, 0x8B, 0x57),
        new(0xB8, 0x86, 0x0B), new(0x7D, 0x3C, 0x98), new(0x4D, 0x5A, 0x66),
    };

    /// <summary>Flat-colour faces with big labels and an arrow at the top, to confirm the face table in game.</summary>
    public static void WriteTestSet(string dir, int n)
    {
        Directory.CreateDirectory(dir);
        for (int i = 0; i < Faces.Table.Length; i++)
        {
            var face = Faces.Table[i];
            using var bmp = new SKBitmap(new SKImageInfo(n, n, SKColorType.Rgba8888, SKAlphaType.Opaque, SKColorSpace.CreateSrgb()));
            using var c = new SKCanvas(bmp);
            c.Clear(TestColours[i]);

            using var white = new SKPaint { Color = SKColors.White, IsAntialias = true, Style = SKPaintStyle.Fill };
            using var frame = new SKPaint { Color = SKColors.White, IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = n * 0.008f };
            c.DrawRect(n * 0.02f, n * 0.02f, n * 0.96f, n * 0.96f, frame);

            // Arrow pointing at the top edge of the image.
            using var arrow = new SKPath();
            arrow.MoveTo(n * 0.50f, n * 0.05f);
            arrow.LineTo(n * 0.60f, n * 0.19f);
            arrow.LineTo(n * 0.53f, n * 0.19f);
            arrow.LineTo(n * 0.53f, n * 0.31f);
            arrow.LineTo(n * 0.47f, n * 0.31f);
            arrow.LineTo(n * 0.47f, n * 0.19f);
            arrow.LineTo(n * 0.40f, n * 0.19f);
            arrow.Close();
            c.DrawPath(arrow, white);

            using var text = new SKPaint
            {
                Color = SKColors.White, IsAntialias = true, TextAlign = SKTextAlign.Center,
                Typeface = SKTypeface.FromFamilyName(null, SKFontStyle.Bold),
            };
            text.TextSize = n * 0.055f;
            c.DrawText("TOP", n * 0.5f, n * 0.38f, text);
            text.TextSize = n * 0.19f;
            c.DrawText(face.Label, n * 0.5f, n * 0.62f, text);
            text.TextSize = n * 0.065f;
            c.DrawText("(" + face.Note + ")", n * 0.5f, n * 0.72f, text);
            text.TextSize = n * 0.045f;
            c.DrawText(face.File + ".png", n * 0.5f, n * 0.90f, text);
            text.TextAlign = SKTextAlign.Left;
            c.DrawText("left", n * 0.05f, n * 0.52f, text);
            text.TextAlign = SKTextAlign.Right;
            c.DrawText("right", n * 0.95f, n * 0.52f, text);

            c.Flush();
            ImageIO.SavePng(bmp, Path.Combine(dir, face.File + ".png"));
        }
    }
}
