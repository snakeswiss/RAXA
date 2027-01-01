// SPDX-License-Identifier: GPL-2.0-or-later
using Raxa.Core.Formats;
using Raxa.Core.Scene;
using SkiaSharp;
using StbImageSharp;
using StbImageWriteSharp;

namespace Raxa.Core.Exchange;

/// <summary>Ordinary picture files.</summary>
public static class PictureFile
{
    public static readonly string[] Endings = [".png", ".jpg", ".jpeg", ".tga", ".bmp", ".gif", ".psd", ".dds", ".pcx", ".webp"];
    public static bool Is(string path) => Endings.Contains(Path.GetExtension(path).ToLowerInvariant());
    public static Picture Read(string path) => Read(File.ReadAllBytes(path), Path.GetFileNameWithoutExtension(path));

    public static Picture Read(byte[] b, string name = "")
    {
        Picture p; if (Dxt.IsDds(b)) p = Dxt.Dds(b); else if (b.Length > 3 && b[0] == 10 && b[1] <= 5 && b[2] == 1) p = Kmd.Pcx(b);
        else { try { p = WebP(b) ? FromWebP(b) : Common(b); } catch (Exception e) when (e is not OutOfMemoryException) { throw new MapError("this picture cannot be read"); } }
        p.Name = name; return p;
    }

    static Picture Common(byte[] b) { var i = ImageResult.FromMemory(b, StbImageSharp.ColorComponents.RedGreenBlueAlpha); return new(i.Width, i.Height, i.Data); }
    static bool WebP(byte[] b) => b.Length > 12 && b.AsSpan(0, 4).SequenceEqual("RIFF"u8) && b.AsSpan(8, 4).SequenceEqual("WEBP"u8);
    static Picture FromWebP(byte[] b)
    {
        using var c = SKCodec.Create(new SKMemoryStream(b)) ?? throw new FormatException(); var i = new SKImageInfo(c.Info.Width, c.Info.Height, SKColorType.Rgba8888, SKAlphaType.Unpremul); using var m = new SKBitmap(i); if (c.GetPixels(i, m.GetPixels()) != SKCodecResult.Success) throw new FormatException(); return new(i.Width, i.Height, m.GetPixelSpan().ToArray());
    }

    public static byte[] Png(Picture p) { using var m = new MemoryStream(); new ImageWriter().WritePng(p.Rgba, p.W, p.H, StbImageWriteSharp.ColorComponents.RedGreenBlueAlpha, m); return m.ToArray(); }
}
