// SPDX-License-Identifier: GPL-2.0-or-later
using Raxa.Core.Formats;

namespace Raxa.Core.Scene;

/// <summary>The files of a stage: a folder with cache.dar / cache.qar (custom maps) or with the loose files of a stock stage.</summary>
public sealed class Stage
{
    public string Name = "stage", Folder = "";
    public readonly SortedDictionary<string, byte[]> Files = new(StringComparer.Ordinal);
    public List<Member>? Dar, Qar;
    byte[] _tail = [];
    readonly HashSet<string> _changed = [];

    public static bool Looks(string dir) => Directory.Exists(dir) && Directory.EnumerateFiles(dir).Any(f => System.IO.Path.GetFileName(f) is var n && (n is "cache.dar" or "cache.qar" || n.StartsWith("scenerio.gcx") || n.EndsWith(".geom") || n.EndsWith(".mdp")));

    public static Stage Open(string dir)
    {
        var s = new Stage { Folder = dir, Name = new DirectoryInfo(dir).Name };
        foreach (var f in Directory.EnumerateFiles(dir)) { var i = new FileInfo(f); if (i.Length < 200 << 20) s.Files[i.Name] = File.ReadAllBytes(f); }
        s.Unpack(); return s;
    }

    public static Stage From(string name, IEnumerable<(string name, byte[] data)> files) { var s = new Stage { Name = name }; foreach (var (n, d) in files) s.Files[n] = d; s.Unpack(); return s; }

    void Unpack()
    {
        if (Files.TryGetValue("cache.dar", out var d)) { try { Dar = Formats.Dar.Read(d, out _tail); } catch (Exception e) when (e is FormatException or ArgumentException or IndexOutOfRangeException or OverflowException) { Encrypted("cache.dar", e); } }
        if (Files.TryGetValue("cache.qar", out var q)) { try { Qar = Formats.Qar.Read(q); } catch (Exception e) when (e is FormatException or ArgumentException or IndexOutOfRangeException or OverflowException) { Encrypted("cache.qar", e); } }
    }
    static void Encrypted(string n, Exception e) => throw new FormatException($"{n}: {e.Message}. A file straight from the game disc can be packed or encrypted: extract it first.");

    /// <summary>Every file of the stage with its contents, archives opened.</summary>
    public IEnumerable<(string name, byte[] data)> All()
    {
        foreach (var f in Files) if (f.Key is not ("cache.dar" or "cache.qar")) yield return (f.Key, f.Value);
        if (Dar != null) foreach (var m in Dar) yield return (m.Name, m.Data); if (Qar != null) foreach (var m in Qar) yield return (m.Name, m.Data);
    }

    public byte[]? Get(string name)
    {
        if (Files.TryGetValue(name, out var d)) return d; return Dar?.Find(m => m.Name == name)?.Data ?? Qar?.Find(m => m.Name == name)?.Data;
    }

    public bool Has(string name) => Get(name) != null;

    public void Put(string name, byte[] data)
    {
        if (!Files.ContainsKey(name) || name.StartsWith("cache."))
        {
            bool tex = name.EndsWith(".txp"); var l = tex ? Qar ?? Dar : Dar ?? Qar;
            if (l != null && !name.EndsWith(".geom") && !name.Contains(".gcx"))
            {
                var m = (Dar?.Find(x => x.Name == name)) ?? Qar?.Find(x => x.Name == name);
                if (m != null) { if (m.Data.AsSpan().SequenceEqual(data)) return; m.Data = data; }
                else l.Add(new(name, data, l == Qar ? 0x14000000 | Hash.Str24(System.IO.Path.GetFileNameWithoutExtension(name)) : 0));
                _changed.Add(Dar != null && Dar.Exists(x => x.Name == name) ? "cache.dar" : "cache.qar"); return;
            }
        }
        if (Files.TryGetValue(name, out var o) && o.AsSpan().SequenceEqual(data)) return; Files[name] = data; _changed.Add(name);
    }

    public string? LevelName => All().Where(f => f.name.EndsWith(".mdp") && f.data.Length > 0x50).OrderByDescending(f => (f.name.Contains("ground") ? 1 << 28 : 0) + f.data.Length).Select(f => f.name).FirstOrDefault();
    public string? GeomName => Files.Keys.Where(k => k.EndsWith(".geom")).OrderByDescending(k => Files[k].Length).FirstOrDefault();
    /// <summary>The larger light file belongs to the level, the other to the sky.</summary>
    public string? LightName => All().Where(f => f.name.EndsWith(".lt2")).OrderByDescending(f => f.name.Contains("sky") ? 0 : f.data.Length).Select(f => f.name).FirstOrDefault();
    public List<string> Scripts => Files.Keys.Where(k => k.Contains(".gcx")).OrderBy(k => k.EndsWith("_us") ? 0 : k.EndsWith("_eu") ? 1 : 2).ToList();
    /// <summary>The picture file that a model names.</summary>
    public string? TexturesOf(uint nameHash) => All().Where(f => f.name.EndsWith(".txp") && Hash.Str24(f.name[..^4]) == nameHash).Select(f => f.name).FirstOrDefault();

    /// <summary>Names of the written files. Files that did not change keep their bytes.</summary>
    public List<string> Save(string dir)
    {
        if (_changed.Contains("cache.dar")) Files["cache.dar"] = Formats.Dar.Write(Dar!, _tail); if (_changed.Contains("cache.qar")) Files["cache.qar"] = Formats.Qar.Write(Qar!);
        Directory.CreateDirectory(dir); var o = new List<string>();
        foreach (var (n, d) in Files)
        {
            var p = System.IO.Path.Combine(dir, n); if (File.Exists(p) && new FileInfo(p).Length == d.Length && File.ReadAllBytes(p).AsSpan().SequenceEqual(d)) continue;
            var tmp = p + ".raxa_tmp"; File.WriteAllBytes(tmp, d); File.Move(tmp, p, true); o.Add(n);
        }
        Folder = dir; return o;
    }

    public Stage Copy()
    {
        var s = new Stage { Name = Name, Folder = Folder, _tail = _tail, Dar = Dar?.ConvertAll(m => new Member(m.Name, m.Data, m.Word)), Qar = Qar?.ConvertAll(m => new Member(m.Name, m.Data, m.Word)) }; foreach (var f in Files) s.Files[f.Key] = f.Value; foreach (var c in _changed) s._changed.Add(c); return s;
    }
}
