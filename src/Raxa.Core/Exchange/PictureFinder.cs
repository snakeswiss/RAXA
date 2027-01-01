// SPDX-License-Identifier: GPL-2.0-or-later
using System.IO.Compression;

namespace Raxa.Core.Exchange;

/// <summary>Finds the pictures of a model by name. A model file often carries paths of the computer it was made on.</summary>
public sealed class PictureFinder
{
    public sealed record Hit(string Name, string Where, string? Zip, Func<byte[]> Read);

    static readonly HashSet<string> Names = new(StringComparer.OrdinalIgnoreCase) { "texture", "textures", "tex", "maps", "image", "images", "img", "pictures", "material", "materials", "source" };
    const int MaxFiles = 20000, MaxZips = 40;
    readonly string _dir; readonly List<string> _more; readonly List<Hit> _all = []; readonly HashSet<string> _seen = new(StringComparer.OrdinalIgnoreCase);
    Dictionary<string, List<Hit>>? _names, _stems;

    /// <param name="more">Folders, ZIP files or pictures that the user named. They come first.</param>
    public PictureFinder(string model, IEnumerable<string>? more = null) { _dir = Path.GetDirectoryName(Path.GetFullPath(model))!; _more = [.. more ?? []]; }

    public Hit? Find(string wanted)
    {
        var w = Clean(wanted); if (w.Length == 0) return null; var file = Last(w);
        if (_more.Count == 0) foreach (var p in new[] { Path.Combine(_dir, w), w, Path.Combine(_dir, file) }) if (PictureFile.Is(p) && File.Exists(p)) return OnDisc(p);
        Scan(); return Best(_names!, file, w) ?? Best(_stems!, Stem(file), w);
    }

    /// <summary>For a material without a picture: one that has the name of the material.</summary>
    public Hit? Named(string material) { if (material.Length < 3) return null; Scan(); var s = Stem(material); return s.Length < 3 ? null : Best(_stems!, s, s); }

    static Hit? Best(Dictionary<string, List<Hit>> d, string key, string path) => d.TryGetValue(key, out var l) ? l.MaxBy(h => Common(h.Where, path)) : null;

    /// <summary>How many folders from the end two paths share.</summary>
    static int Common(string a, string b) { var x = a.Split('/'); var y = b.Split('/'); int n = 0; while (n < x.Length && n < y.Length && x[^(n + 1)].Equals(y[^(n + 1)], StringComparison.OrdinalIgnoreCase)) n++; return n; }

    public static string Clean(string p)
    {
        p = p.Trim().Trim('"').Replace('\\', '/'); if (p.StartsWith("file://", StringComparison.OrdinalIgnoreCase)) p = p[7..].TrimStart('/'); if (p.Contains('%')) try { p = Uri.UnescapeDataString(p); } catch (UriFormatException) { }
        while (p.StartsWith("./")) p = p[2..]; return p;
    }
    public static string Last(string p) { p = Clean(p); return p[(p.LastIndexOf('/') + 1)..]; }

    /// <summary>Name without endings: "Wall_A.tga.png.001" and "wall a" are the same.</summary>
    public static string Stem(string n)
    {
        n = n.ToLowerInvariant(); if (n.Length > 4 && n[^4] == '.' && n[^3..].All(char.IsAsciiDigit)) n = n[..^4]; while (Path.GetExtension(n) is { Length: > 1 } e && PictureFile.Endings.Contains(e)) n = n[..^e.Length];
        return n.Replace('_', ' ').Replace('-', ' ').Trim();
    }

    // ---------------------------------------------------------------- the list
    void Scan()
    {
        if (_names != null) return;
        foreach (var m in _more) if (Directory.Exists(m)) Folder(m, 6, true); else if (PictureFile.Is(m)) Disc(m); else if (File.Exists(m)) Zip(m);
        if (Directory.Exists(_dir)) Folder(_dir, 4, true);
        if (Directory.GetParent(_dir) is { Exists: true } up) Try(() => { foreach (var d in up.EnumerateDirectories()) if (Names.Contains(d.Name)) Folder(d.FullName, 3, true); });
        _names = new(StringComparer.OrdinalIgnoreCase); _stems = []; foreach (var h in _all) { Put(_names, h.Name, h); Put(_stems, Stem(h.Name), h); }
        static void Put(Dictionary<string, List<Hit>> d, string k, Hit h) { if (!d.TryGetValue(k, out var l)) d[k] = l = []; l.Add(h); }
    }
    static void Try(Action a) { try { a(); } catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException or NotSupportedException) { } }
    static Hit OnDisc(string p) => new(Path.GetFileName(p), Path.GetFullPath(p).Replace('\\', '/'), null, () => File.ReadAllBytes(p));
    void Disc(string p) { if (_all.Count < MaxFiles && _seen.Add(Path.GetFullPath(p))) _all.Add(OnDisc(p)); }

    void Folder(string dir, int depth, bool zips)
    {
        Try(() => { foreach (var f in Directory.EnumerateFiles(dir)) { if (_all.Count >= MaxFiles) return; if (PictureFile.Is(f)) Disc(f); else if (zips && f.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)) Zip(f); } });
        if (depth > 0) Try(() => { foreach (var d in Directory.EnumerateDirectories(dir)) if (_all.Count < MaxFiles && !Path.GetFileName(d).StartsWith('.')) Folder(d, depth - 1, false); });
    }

    int _zips;
    void Zip(string p)
    {
        if (_zips >= MaxZips || !_seen.Add(Path.GetFullPath(p))) return; _zips++;
        Try(() =>
        {
            using var z = ZipFile.OpenRead(p);
            foreach (var e in z.Entries)
            {
                if (_all.Count >= MaxFiles) return; var n = e.FullName.Replace('\\', '/'); if (e.Length is 0 or > 200 << 20 || !PictureFile.Is(n) || n.StartsWith("__MACOSX/")) continue; var full = e.FullName;
                _all.Add(new(Last(n), n, Path.GetFileName(p), () => { using var q = ZipFile.OpenRead(p); using var s = q.GetEntry(full)!.Open(); using var m = new MemoryStream(); s.CopyTo(m); return m.ToArray(); }));
            }
        });
    }
}
