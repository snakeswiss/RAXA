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

    public static bool Looks(string dir) => Directory.Exists(dir) && Directory.EnumerateFiles(dir).Any(f => System.IO.Path.GetFileName(f) is var n && (n is "cache.dar" or "cache.qar" or "_zar" || n.StartsWith("scenerio.gcx") || n.EndsWith(".geom") || n.EndsWith(".mdp")));

    public static readonly string[] Regions = ["us", "eu", "jp"];
    static readonly string[] RegionFiles = ["scenerio.gcx", "minifont.fcx"];
    /// <summary>This file belongs to one region: script, letters and program module.</summary>
    static bool Regional(string n) => RegionFiles.Contains(n) || n.EndsWith(".rlc") || n.EndsWith(".rel") || n.EndsWith(".prx");
    static string? RegionOf(string n) { foreach (var r in Regions) if (n.EndsWith("_" + r)) return r; return null; }
    /// <summary>Regions with a script of their own.</summary>
    public List<string> Has3 => Regions.Where(r => Files.ContainsKey("scenerio.gcx_" + r)).ToList();
    /// <summary>A stage straight from a disc: its files do not say which region they are.</summary>
    public bool Plain => Files.ContainsKey("scenerio.gcx");
    /// <summary>Program module of the stage, such as n01kai.</summary>
    public string? Module { get { foreach (var f in Files.Keys) { int i = f.IndexOf(".rlc", StringComparison.Ordinal); if (i > 0) return f[..i]; } return GeomName?[..^5]; } }

    /// <summary>Guess from the folder names above, else from the words in the script: the European one holds five languages.</summary>
    public string GuessRegion()
    {
        foreach (var p in Folder.Split('/', '\\').Reverse()) { var u = p.ToUpperInvariant(); if (u is "US" or "USA" || u.StartsWith("ULUS")) return "us"; if (u is "EU" or "EUR" || u.StartsWith("ULES")) return "eu"; if (u is "JP" or "JAP" or "JPN" || u.StartsWith("ULJ")) return "jp"; }
        if (!Files.TryGetValue("scenerio.gcx", out var g)) return "us"; int Count(string w) { var b = System.Text.Encoding.ASCII.GetBytes(w); int n = 0, i = 0, k; while ((k = g.AsSpan(i).IndexOf(b)) >= 0) { n++; i += k + b.Length; } return n; }
        return Count(" der ") > 3 ? "eu" : Count(" the ") > 10 ? "us" : "jp";
    }

    /// <summary>Gives the region files of a plain stage their ending.</summary>
    public void SetRegion(string r) { foreach (var n in Files.Keys.Where(Regional).ToList()) { Files[n + "_" + r] = Files[n]; Files.Remove(n); _changed.Add(n + "_" + r); } }

    /// <summary>Takes script, letters and module of another region from a stage of the same kind.</summary>
    public void AddRegion(Stage o, string r)
    {
        if (o.Module != Module) throw new MapError("the other stage uses the module {0}, this one {1}", o.Module ?? "?", Module ?? "?"); if (Plain) SetRegion(GuessRegion() == r ? Regions.First(x => x != r) : GuessRegion()); int n = 0;
        foreach (var f in o.Files) { var nm = f.Key; if (Regional(nm)) nm += "_" + r; else if (RegionOf(nm) != r) continue; Files[nm] = f.Value; _changed.Add(nm); n++; } if (n == 0) throw new MapError("there is no file of this region in the folder"); TakeLocal(o.All(), r);
    }

    /// <summary>Motion files that one region has in another order: the European Portable Ops Plus counts its motions differently. They stand in that region's cache.dar.</summary>
    public readonly SortedDictionary<string, SortedDictionary<string, byte[]>> Local = [];
    public void PutLocal(string r, string name, byte[] data) { if (!Local.TryGetValue(r, out var l)) Local[r] = l = new(StringComparer.Ordinal); l[name] = data; _changed.Add("cache.dar"); }
    void TakeLocal(IEnumerable<(string name, byte[] data)> from, string r)
    {
        if (Dar == null) return; var o = from.Where(f => f.name.EndsWith(".mtar") || f.name.EndsWith(".mtsq")).GroupBy(f => f.name).ToDictionary(g => g.Key, g => g.First().data);
        foreach (var (n, b) in o) if (n.EndsWith(".mtar") && Dar.Find(m => m.Name == n) is { } mine && Mtar.Is(b) && Mtar.Is(mine.Data) && new Mtar(b).Count != new Mtar(mine.Data).Count) { PutLocal(r, n, b); var q = n[..^5] + ".mtsq"; if (o.TryGetValue(q, out var e)) PutLocal(r, q, e); }
    }

    static readonly HashSet<string> Kinds = [".cnf", ".dar", ".qar", ".fcx", ".gcx", ".geom", ".nav", ".zon", ".rlc"];
    /// <summary>A stage on the disc has only these files; the game waits forever on any other, such as a backup copy left in the folder.</summary>
    bool Belongs(string n) => Dar == null || Kinds.Contains(System.IO.Path.GetExtension(RegionOf(n) != null ? n[..^3] : n));

    /// <summary>Files for one region, or all; plain = names without an ending, as on the disc.</summary>
    public Dictionary<string, byte[]> ForRegion(string? region, bool plain)
    {
        Pack(); var o = new Dictionary<string, byte[]>();
        foreach (var (n, d) in Files) { var r = RegionOf(n); if (n == "_zar" || !Belongs(n)) continue; if (r != null && region != null && r != region) continue; bool own = r != null && n.StartsWith("cache."); if (!own && region != null && n.StartsWith("cache.") && Files.ContainsKey(n + "_" + region)) continue; o[r != null && (plain || own && region != null) ? n[..^3] : n] = d; } return o;
    }

    public static Stage Open(string path)
    {
        if (File.Exists(path)) { var b = File.ReadAllBytes(path); if (!Zar.Is(b)) throw new MapError("this file is damaged or of a kind that RAXA does not know"); var d = System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(path))!; var z = new Stage { Folder = d, Name = new DirectoryInfo(d).Name }; foreach (var m in Zar.Read(b, out _)) z.Files[m.Name] = m.Data; z.Unpack(); return z; }
        var s = new Stage { Folder = path, Name = new DirectoryInfo(path).Name };
        foreach (var f in Directory.EnumerateFiles(path)) { var i = new FileInfo(f); if (i.Length < 200 << 20 && i.Name != "files.txt") s.Files[i.Name] = File.ReadAllBytes(f); }
        if (s.Files.Count(f => f.Key != "_zar") < 3 && s.Files.TryGetValue("_zar", out var za) && Zar.Is(za)) { s.Files.Remove("_zar"); foreach (var m in Zar.Read(za, out _)) s.Files.TryAdd(m.Name, m.Data); }
        // folders of an unpacked stage
        List<Member>? Sub(string n, bool tex) { var p = System.IO.Path.Combine(path, n); if (!Directory.Exists(p)) return null; return Directory.EnumerateFiles(p).Order(StringComparer.Ordinal).Select(f => new Member(System.IO.Path.GetFileName(f), File.ReadAllBytes(f), tex ? 0x14000000 | Hash.Str24(System.IO.Path.GetFileNameWithoutExtension(f)) : 0)).ToList(); }
        if (!s.Files.ContainsKey("cache.dar") && Sub("cache_dar", false) is { } da) { s.Dar = da; s._changed.Add("cache.dar"); } if (!s.Files.ContainsKey("cache.qar") && Sub("cache_qar", true) is { } qa) { s.Qar = qa; s._changed.Add("cache.qar"); }
        s.Unpack(); return s;
    }

    public static Stage From(string name, IEnumerable<(string name, byte[] data)> files) { var s = new Stage { Name = name }; foreach (var (n, d) in files) s.Files[n] = d; s.Unpack(); return s; }

    void Unpack()
    {
        if (Files.TryGetValue("cache.dar", out var d)) { try { Dar = Formats.Dar.Read(d, out _tail); } catch (Exception e) when (e is FormatException or ArgumentException or IndexOutOfRangeException or OverflowException) { Encrypted("cache.dar", e); } }
        bool had = _changed.Contains("cache.dar"); foreach (var r in Regions) if (Files.TryGetValue("cache.dar_" + r, out var x)) { try { TakeLocal(Formats.Dar.Read(x, out _).Select(m => (m.Name, m.Data)), r); } catch (Exception e) when (e is FormatException or ArgumentException or IndexOutOfRangeException or OverflowException) { Encrypted("cache.dar_" + r, e); } }
        if (!had) _changed.Remove("cache.dar"); if (Files.TryGetValue("cache.qar", out var q)) { try { Qar = Formats.Qar.Read(q); } catch (Exception e) when (e is FormatException or ArgumentException or IndexOutOfRangeException or OverflowException) { Encrypted("cache.qar", e); } }
    }
    static void Encrypted(string n, Exception e) => throw new MapError("{0} cannot be opened. A file straight from the game disc can be packed or encrypted: extract it first.", n);

    /// <summary>Every file of the stage with its contents, archives opened.</summary>
    public IEnumerable<(string name, byte[] data)> All()
    {
        foreach (var f in Files) if (!f.Key.StartsWith("cache.dar") && f.Key != "cache.qar") yield return (f.Key, f.Value);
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

    public void Drop(string name)
    {
        if (Files.Remove(name)) { _changed.Add(name); return; } if (Dar?.RemoveAll(m => m.Name == name) > 0) _changed.Add("cache.dar"); if (Qar?.RemoveAll(m => m.Name == name) > 0) _changed.Add("cache.qar");
    }

    byte[]? _of; List<(uint Model, V3 At)> _models = []; uint _light; string? _level;
    /// <summary>Models of the level and its light file, as the script loads them.</summary>
    void Look()
    {
        var n = Scripts.FirstOrDefault(); if (n == null) { _models = []; _light = 0; _of = null; return; } if (ReferenceEquals(_of, Files[n])) return; _of = Files[n]; _models = []; _light = 0; _level = null;
        try
        {
            foreach (var a in new GclRun(new Gcx(_of)).All)
            {
                if (a.Class != 0x6E568B) continue; if (_light == 0) _light = a.Opt('l')?.FirstOrDefault(v => v.Kind == Val.Kinds.Name).Name ?? 0;
                foreach (var (k, v) in a.Opts) if (k is 'X' or 'm' or 'E' && v.Count > 0 && v[0].Kind == Val.Kinds.Name) _models.Add((v[0].Name, v.Count > 3 ? new(v[1].N, v[2].N, v[3].N) : default));
            }
        }
        catch (Exception e) when (e is FormatException or ArgumentException or IndexOutOfRangeException or OverflowException) { }
    }
    /// <summary>Models that are loaded beside the level: a fallen beam, a second part of the ground.</summary>
    public List<(string File, V3 At)> LevelParts { get { Look(); var level = LevelName; return [.. _models.Select(m => (All().FirstOrDefault(f => f.name.EndsWith(".mdp") && Hash.Str24(f.name[..^4]) == m.Model).name, m.At)).Where(x => x.name != null && x.name != level).DistinctBy(x => x.name)]; } }

    /// <summary>The first model of the script's map line that covers at least half of the widest one.</summary>
    public string? LevelName
    {
        get
        {
            Look(); if (_level != null && Has(_level)) return _level; if (_models.Count == 0) return GuessLevel;
            var l = _models.Select(m => All().FirstOrDefault(f => f.name.EndsWith(".mdp") && Hash.Str24(f.name[..^4]) == m.Model)).Where(f => f.name != null && Mdp.Is(f.data)).Select(f => { var b = new Mdp(f.data).Faces.Bounds().Size; return (f.name, area: b.X * b.Z); }).ToList();
            return l.Count == 0 ? GuessLevel : _level = l.First(f => 2 * f.area >= l.Max(x => x.area)).name;
        }
    }
    string? GuessLevel => All().Where(f => f.name.EndsWith(".mdp") && f.data.Length > 0x50).OrderByDescending(f => (f.name.Contains("ground") ? 1 << 28 : 0) + f.data.Length).Select(f => f.name).FirstOrDefault();
    public string? GeomName => Files.Keys.Where(k => k.EndsWith(".geom")).OrderByDescending(k => Files[k].Length).FirstOrDefault();
    /// <summary>The light file that the script gives the level, else the larger one; the other belongs to the sky.</summary>
    public string? LightName { get { Look(); return All().Where(f => f.name.EndsWith(".lt2") && Hash.Str24(f.name[..^4]) == _light).Select(f => f.name).FirstOrDefault() ?? GuessLight; } }
    string? GuessLight => All().Where(f => f.name.EndsWith(".lt2")).OrderByDescending(f => f.name.Contains("sky") ? 0 : f.data.Length).Select(f => f.name).FirstOrDefault();
    public List<string> Scripts => Files.Keys.Where(k => k.Contains(".gcx")).OrderBy(k => k.EndsWith("_us") ? 0 : k.EndsWith("_eu") ? 1 : 2).ToList();
    /// <summary>The picture file that a model names.</summary>
    public string? TexturesOf(uint nameHash) => All().Where(f => f.name.EndsWith(".txp") && Hash.Str24(f.name[..^4]) == nameHash).Select(f => f.name).FirstOrDefault();

    /// <summary>Names of the written files. Files that did not change keep their bytes.</summary>
    public List<string> Save(string dir)
    {
        Pack();
        Directory.CreateDirectory(dir); var o = new List<string>();
        foreach (var (n, d) in Files)
        {
            var p = System.IO.Path.Combine(dir, n); if (File.Exists(p) && new FileInfo(p).Length == d.Length && File.ReadAllBytes(p).AsSpan().SequenceEqual(d)) continue;
            var tmp = p + ".raxa_tmp"; File.WriteAllBytes(tmp, d); File.Move(tmp, p, true); o.Add(n);
        }
        Folder = dir; return o;
    }

    public void Pack() { if (_changed.Contains("cache.dar") && Dar != null) { Files["cache.dar"] = Formats.Dar.Write(Dar, _tail); foreach (var (r, l) in Local) Files["cache.dar_" + r] = Formats.Dar.Write(Dar.ConvertAll(m => l.TryGetValue(m.Name, out var b) ? new Member(m.Name, b, m.Word) : m), _tail); } if (_changed.Contains("cache.qar") && Qar != null) Files["cache.qar"] = Formats.Qar.Write(Qar); }

    /// <summary>A model of another stage with its pictures. It takes the place of a model of the same name, also in the files of one region.</summary>
    public void Take(Stage from, string model)
    {
        if (from.Get(model + ".mdp") is not { } b || model + ".mdp" == LevelName) return; void Set(string name, byte[]? data) { foreach (var l in Local.Values) l.Remove(name); if (data != null) Put(name, data); else Drop(name); }
        string? home = PicturesOf(LevelName), old = PicturesOf(model + ".mdp"), pics = from.PicturesOf(model + ".mdp"); if (old != null && old != home && !All().Any(f => f.name.EndsWith(".mdp") && f.name != model + ".mdp" && PicturesOf(f.name) == old)) Set(old, null);
        Set(model + ".mdp", b); Set(model + ".mdpb", from.Get(model + ".mdpb")); Set(model + ".eft", from.Get(model + ".eft")); if (pics != null && pics != from.PicturesOf(from.LevelName) && pics != home) Set(pics, from.Get(pics));
    }
    string? PicturesOf(string? model) => model != null && Get(model) is { } b && Mdp.Is(b) ? TexturesOf(new Mdp(b).NameHash) : null;

    public Stage Copy()
    {
        var s = new Stage { Name = Name, Folder = Folder, _tail = _tail, Dar = Dar?.ConvertAll(m => new Member(m.Name, m.Data, m.Word)), Qar = Qar?.ConvertAll(m => new Member(m.Name, m.Data, m.Word)) }; foreach (var f in Files) s.Files[f.Key] = f.Value; foreach (var c in _changed) s._changed.Add(c); foreach (var (r, l) in Local) s.Local[r] = new(l, StringComparer.Ordinal); return s;
    }
}
