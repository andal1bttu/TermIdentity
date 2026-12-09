using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using SkiaSharp;
using SkiaSharp.Skottie;
using TermIdentity.Core;

namespace TermIdentity.App;

public sealed record Frame(Bitmap Bitmap, int DurationMs);

/// <summary>Loads any supported asset into frames fitted inside a px×px box. Static images = 1 frame.</summary>
public static class Images
{
    // Weak: stickers that show the same asset share frames, and closed stickers free them.
    static readonly Dictionary<string, WeakReference<List<Frame>>> Cache = new();
    // Library thumbnails: first frame only. Cleared when the main window closes.
    static readonly Dictionary<string, Bitmap> Thumbs = new();
    const int MaxFrames = 240;

    public static List<Frame> Load(string path, int px)
    {
        var key = $"{path}|{px}|{File.GetLastWriteTimeUtc(path).Ticks}";
        if (Cache.TryGetValue(key, out var weak) && weak.TryGetTarget(out var hit)) return hit;
        var frames = RenderSk(path, px).Select(f => new Frame(ToAvalonia(f.bmp), f.ms)).ToList();
        Cache[key] = new WeakReference<List<Frame>>(frames);
        return frames;
    }

    public static Bitmap Thumb(string path, int px)
    {
        var key = $"{path}|{px}|{File.GetLastWriteTimeUtc(path).Ticks}";
        if (!Thumbs.TryGetValue(key, out var bmp)) Thumbs[key] = bmp = ToAvalonia(RenderSk(path, px, firstOnly: true)[0].bmp);
        return bmp;
    }

    public static void ClearThumbs()
    {
        Thumbs.Clear();
        foreach (var k in Cache.Where(kv => !kv.Value.TryGetTarget(out _)).Select(kv => kv.Key).ToList()) Cache.Remove(k);
    }

    /// <summary>Writes a multi-size .ico for the asset into the cache and returns its path.</summary>
    public static string IcoFor(string path)
    {
        var ico = Path.Combine(Paths.Cache, $"{Hash(path + File.GetLastWriteTimeUtc(path).Ticks)}.ico");
        if (File.Exists(ico)) return ico;
        using var src = RenderSk(path, 256, firstOnly: true)[0].bmp;
        int[] sizes = [16, 20, 24, 32, 40, 48, 64, 256];
        var pngs = sizes.Select(s => SquarePng(src, s)).ToList();
        using var fs = File.Create(ico);
        using var w = new BinaryWriter(fs);
        w.Write((short)0); w.Write((short)1); w.Write((short)sizes.Length);
        int offset = 6 + 16 * sizes.Length;
        for (int i = 0; i < sizes.Length; i++)
        {
            w.Write((byte)(sizes[i] >= 256 ? 0 : sizes[i])); w.Write((byte)(sizes[i] >= 256 ? 0 : sizes[i]));
            w.Write((byte)0); w.Write((byte)0); w.Write((short)1); w.Write((short)32);
            w.Write(pngs[i].Length); w.Write(offset);
            offset += pngs[i].Length;
        }
        foreach (var p in pngs) w.Write(p);
        return ico;
    }

    public static Bitmap IconBitmap(string path, int px)
    {
        using var src = RenderSk(path, px, firstOnly: true)[0].bmp;
        return ToAvalonia(Square(src, px));
    }

    // ---------- Skia rendering ----------

    static List<(SKBitmap bmp, int ms)> RenderSk(string path, int px, bool firstOnly = false)
    {
        var ext = Path.GetExtension(path).ToLowerInvariant();
        try
        {
            return ext switch
            {
                ".svg" => [(Svg(path, px), 0)],
                ".json" => Lottie(File.ReadAllText(path), px, firstOnly),
                ".lottie" => Lottie(DotLottieJson(path), px, firstOnly),
                _ => Raster(path, px, firstOnly),
            };
        }
        catch (Exception ex)
        {
            Log.Write($"Image load failed {path}: {ex.Message}");
            return [(Placeholder(px), 0)];
        }
    }

    static SKBitmap Svg(string path, int px)
    {
        using var svg = new Svg.Skia.SKSvg();
        var pic = svg.Load(path) ?? throw new InvalidDataException("bad svg");
        var b = pic.CullRect;
        var s = px / Math.Max(b.Width, b.Height);
        var bmp = new SKBitmap(Math.Max(1, (int)Math.Round(b.Width * s)), Math.Max(1, (int)Math.Round(b.Height * s)));
        using var c = new SKCanvas(bmp);
        c.Clear(SKColors.Transparent);
        c.Scale(s);
        c.Translate(-b.Left, -b.Top);
        c.DrawPicture(pic);
        return bmp;
    }

    static List<(SKBitmap, int)> Raster(string path, int px, bool firstOnly)
    {
        using var codec = SKCodec.Create(path) ?? throw new InvalidDataException("unsupported image");
        var info = new SKImageInfo(codec.Info.Width, codec.Info.Height, SKColorType.Rgba8888, SKAlphaType.Premul);
        int n = firstOnly ? 1 : Math.Min(codec.FrameCount, MaxFrames);
        if (n <= 1)
        {
            using var one = SKBitmap.Decode(codec);
            return [(Fit(one, px), 0)];
        }
        var frames = new List<(SKBitmap, int)>();
        var full = new List<SKBitmap>();
        var fi = codec.FrameInfo;
        for (int i = 0; i < n; i++)
        {
            var bmp = new SKBitmap(info);
            var req = fi[i].RequiredFrame;
            if (req >= 0 && req < full.Count) full[req].CopyTo(bmp);
            codec.GetPixels(info, bmp.GetPixels(), new SKCodecOptions(i, req));
            full.Add(bmp);
            frames.Add((Fit(bmp, px), Math.Max(20, fi[i].Duration)));
        }
        foreach (var b in full) b.Dispose();
        return frames;
    }

    static List<(SKBitmap, int)> Lottie(string json, int px, bool firstOnly)
    {
        if (!Animation.TryParse(json, out var anim) || anim == null) throw new InvalidDataException("bad lottie");
        using (anim)
        {
            var size = anim.Size;
            var s = px / Math.Max(size.Width, size.Height);
            int w = Math.Max(1, (int)(size.Width * s)), h = Math.Max(1, (int)(size.Height * s));
            double seconds = anim.Duration.TotalSeconds;
            const double fps = 30;
            int n = firstOnly ? 1 : Math.Clamp((int)(seconds * fps), 1, MaxFrames);
            var frames = new List<(SKBitmap, int)>();
            for (int i = 0; i < n; i++)
            {
                anim.SeekFrameTime(i / fps);
                var bmp = new SKBitmap(w, h);
                using var c = new SKCanvas(bmp);
                c.Clear(SKColors.Transparent);
                anim.Render(c, new SKRect(0, 0, w, h));
                frames.Add((bmp, (int)(1000 / fps)));
            }
            return frames;
        }
    }

    /// <summary>.lottie = zip with manifest.json + animations/*.json. Takes the first animation.</summary>
    static string DotLottieJson(string path)
    {
        using var zip = ZipFile.OpenRead(path);
        var e = zip.Entries.FirstOrDefault(x => x.FullName.StartsWith("animations/") && x.Name.EndsWith(".json"))
                ?? throw new InvalidDataException("no animation in .lottie");
        using var r = new StreamReader(e.Open());
        return r.ReadToEnd();
    }

    static SKBitmap Fit(SKBitmap src, int px)
    {
        var s = (float)px / Math.Max(src.Width, src.Height);
        var info = new SKImageInfo(Math.Max(1, (int)(src.Width * s)), Math.Max(1, (int)(src.Height * s)), SKColorType.Rgba8888, SKAlphaType.Premul);
        return src.Resize(info, SKFilterQuality.High) ?? src.Copy();
    }

    static SKBitmap Square(SKBitmap src, int px)
    {
        var bmp = new SKBitmap(px, px);
        using var c = new SKCanvas(bmp);
        c.Clear(SKColors.Transparent);
        var s = (float)px / Math.Max(src.Width, src.Height);
        float w = src.Width * s, h = src.Height * s;
        using var paint = new SKPaint { FilterQuality = SKFilterQuality.High, IsAntialias = true };
        c.DrawBitmap(src, new SKRect((px - w) / 2, (px - h) / 2, (px + w) / 2, (px + h) / 2), paint);
        return bmp;
    }

    static byte[] SquarePng(SKBitmap src, int px)
    {
        using var sq = Square(src, px);
        using var img = SKImage.FromBitmap(sq);
        return img.Encode(SKEncodedImageFormat.Png, 100).ToArray();
    }

    static SKBitmap Placeholder(int px)
    {
        var bmp = new SKBitmap(px, px);
        using var c = new SKCanvas(bmp);
        c.Clear(SKColors.Transparent);
        using var p = new SKPaint { Color = SKColors.Gray, IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = px / 12f };
        c.DrawRoundRect(px * .1f, px * .1f, px * .8f, px * .8f, px * .15f, px * .15f, p);
        c.DrawLine(px * .3f, px * .3f, px * .7f, px * .7f, p);
        return bmp;
    }

    /// <summary>Copies the pixels straight across (no PNG round trip) and frees the Skia bitmap.</summary>
    static Bitmap ToAvalonia(SKBitmap bmp)
    {
        using (bmp)
        {
            var src = bmp.ColorType is SKColorType.Rgba8888 or SKColorType.Bgra8888 && bmp.AlphaType == SKAlphaType.Premul
                ? bmp : bmp.Copy(SKColorType.Bgra8888);
            try
            {
                var fmt = src.ColorType == SKColorType.Rgba8888 ? PixelFormat.Rgba8888 : PixelFormat.Bgra8888;
                return new Bitmap(fmt, AlphaFormat.Premul, src.GetPixels(), new PixelSize(src.Width, src.Height), new Vector(96, 96), src.RowBytes);
            }
            finally { if (src != bmp) src.Dispose(); }
        }
    }

    static string Hash(string s) => Convert.ToHexString(System.Security.Cryptography.SHA1.HashData(System.Text.Encoding.UTF8.GetBytes(s)))[..16];
}
