// SPDX-License-Identifier: GPL-2.0-or-later
using System.Buffers.Binary;
using System.Numerics;
using System.Text.Json;

namespace Raxa.Core.Exchange;

/// <summary>What Assimp leaves out of the colour pictures of a glTF file: WebP pictures, which uv set, repeat and turn.</summary>
static class GltfPictures
{
    /// <param name="Fit">For uv with V upwards.</param>
    public sealed record Entry(Matrix3x2 Fit, int Set, string Name, byte[]? Data, string? File);

    /// <summary>By number of the material.</summary>
    public static Dictionary<int, Entry> Read(string path)
    {
        var r = new Dictionary<int, Entry>(); var all = File.ReadAllBytes(path); ReadOnlyMemory<byte> json = all, bin = default; var dir = Path.GetDirectoryName(Path.GetFullPath(path))!;
        if (all.Length > 20 && BinaryPrimitives.ReadUInt32LittleEndian(all) == 0x46546C67)
        {
            int n = BinaryPrimitives.ReadInt32LittleEndian(all.AsSpan(12)); if (n < 0 || n > all.Length - 20) return r; json = all.AsMemory(20, n); int b = 20 + n;
            if (b + 8 <= all.Length) { int m = BinaryPrimitives.ReadInt32LittleEndian(all.AsSpan(b)); if (m >= 0 && m <= all.Length - b - 8) bin = all.AsMemory(b + 8, m); }
        }
        try
        {
            using var doc = JsonDocument.Parse(json); var root = doc.RootElement; if (!root.TryGetProperty("materials", out var mats)) return r; int k = -1;
            foreach (var m in mats.EnumerateArray())
            {
                k++; if (!(m.TryGetProperty("pbrMetallicRoughness", out var q) && q.TryGetProperty("baseColorTexture", out var t)) && !m.TryGetProperty("emissiveTexture", out t)) continue;
                int set = Int(t, "texCoord") ?? 0; var fit = Matrix3x2.Identity;
                if (t.TryGetProperty("extensions", out var x) && x.TryGetProperty("KHR_texture_transform", out var f))
                {
                    var o = Pair(f, "offset", 0); var s = Pair(f, "scale", 1); float a = f.TryGetProperty("rotation", out var w) ? w.GetSingle() : 0; set = Int(f, "texCoord") ?? set; float c = MathF.Cos(a), d = MathF.Sin(a);
                    var down = new Matrix3x2(s.X * c, -s.X * d, s.Y * d, s.Y * c, o.X, o.Y); var flip = new Matrix3x2(1, 0, 0, -1, 0, 1); fit = flip * down * flip;
                }
                string name = ""; byte[]? data = null; string? file = null;
                if (Int(t, "index") is { } ti && At(root, "textures", ti) is { } tex && Source(tex) is { } si && At(root, "images", si) is { } im)
                {
                    if (im.TryGetProperty("name", out var nm)) name = nm.GetString() ?? "";
                    if (im.TryGetProperty("uri", out var u) && u.GetString() is { } uri) { if (uri.StartsWith("data:")) { int c = uri.IndexOf(','); if (c > 0) data = Convert.FromBase64String(uri[(c + 1)..]); } else file = uri; }
                    else if (Int(im, "bufferView") is { } bv && At(root, "bufferViews", bv) is { } v) data = Slice(root, v, bin, dir);
                }
                r[k] = new(fit, set, name, data, file);
            }
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or FormatException or ArgumentException or OverflowException or IOException or KeyNotFoundException) { }
        return r;
    }

    static int? Int(JsonElement e, string n) => e.TryGetProperty(n, out var v) && v.TryGetInt32(out int i) ? i : null;
    static JsonElement? At(JsonElement root, string list, int i) => root.TryGetProperty(list, out var l) && i >= 0 && i < l.GetArrayLength() ? l[i] : null;
    static Vector2 Pair(JsonElement e, string n, float z) => e.TryGetProperty(n, out var v) && v.GetArrayLength() == 2 ? new(v[0].GetSingle(), v[1].GetSingle()) : new(z);
    static int? Source(JsonElement tex) => tex.TryGetProperty("extensions", out var x) && x.TryGetProperty("EXT_texture_webp", out var w) ? Int(w, "source") : Int(tex, "source");

    static byte[]? Slice(JsonElement root, JsonElement v, ReadOnlyMemory<byte> bin, string dir)
    {
        int at = Int(v, "byteOffset") ?? 0, n = Int(v, "byteLength") ?? 0; var b = bin;
        if (At(root, "buffers", Int(v, "buffer") ?? 0) is { } q && q.TryGetProperty("uri", out var u) && u.GetString() is { } uri) b = uri.StartsWith("data:") ? Convert.FromBase64String(uri[(uri.IndexOf(',') + 1)..]) : File.ReadAllBytes(Path.Combine(dir, Uri.UnescapeDataString(uri)));
        return at < 0 || n <= 0 || at > b.Length - n ? null : b.Slice(at, n).ToArray();
    }
}
