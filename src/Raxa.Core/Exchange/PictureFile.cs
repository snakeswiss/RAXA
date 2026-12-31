// SPDX-License-Identifier: GPL-2.0-or-later
using Raxa.Core.Formats;
using Raxa.Core.Scene;
using StbImageSharp;
using StbImageWriteSharp;

namespace Raxa.Core.Exchange;

/// <summary>Ordinary picture files.</summary>
public static class PictureFile
{
    public static readonly string[] Endings = [".png", ".jpg", ".jpeg", ".tga", ".bmp", ".gif", ".psd", ".dds", ".pcx"];
    public static bool Is(string path) => Endings.Contains(Path.GetExtension(path).ToLowerInvariant());
    public static Picture Read(string path) => Read(File.ReadAllBytes(path), Path.GetFileNameWithoutExtension(path));

    public static Picture Read(byte[] b, string name = "")
    {
        Picture p; if (Dxt.IsDds(b)) p = Dxt.Dds(b); else if (b.Length > 3 && b[0] == 10 && b[1] <= 5 && b[2] == 1) p = Kmd.Pcx(b);
        else { try { var i = ImageResult.FromMemory(b, StbImageSharp.ColorComponents.RedGreenBlueAlpha); p = new(i.Width, i.Height, i.Data); } catch (Exception e) when (e is not OutOfMemoryException) { throw new FormatException("this picture cannot be read: " + e.Message); } }
        p.Name = name; return p;
    }

    public static byte[] Png(Picture p) { using var m = new MemoryStream(); new ImageWriter().WritePng(p.Rgba, p.W, p.H, StbImageWriteSharp.ColorComponents.RedGreenBlueAlpha, m); return m.ToArray(); }
}
