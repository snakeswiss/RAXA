// SPDX-License-Identifier: GPL-2.0-or-later
using System.Numerics;
using Raxa.Core.Formats;

namespace Raxa.Core.Scene;

/// <summary>Stage folder to document and back.</summary>
public static class StageIo
{
    const string LevelKey = "Level", ColKey = "Collision";

    public static MapDoc Open(string dir, List<string> notes) => Load(Stage.Open(dir), notes);

    public static MapDoc Load(Stage st, List<string> notes)
    {
        var d = new MapDoc { Base = st, Title = st.Name }; bool Try(string what, Action a) { try { a(); return true; } catch (Exception e) when (e is FormatException or ArgumentException or IndexOutOfRangeException or InvalidDataException or OverflowException) { notes.Add($"{what}: {Tr.Why(e)}"); return false; } }
        foreach (var (n, b) in st.All()) if (n.EndsWith(".txp")) Try(n, () => { foreach (var (c, p) in Txp.Read(b)) d.Textures.TryAdd(c, new TexEntry { Code = c, Pic = p, Name = c.ToString("x6"), File = n, Colors = Colours(p) }); });
        if (st.LevelName is { } lv) Try(lv, () => { var m = new Mdp(st.Get(lv)!); d.Load(new MeshObj { Name = LevelKey, Mesh = m.Faces, Role = Role.Level, Original = true, Collide = ColMode.None, Model = lv[..^4] }); });
        if (st.LightName is { } lt) Try(lt, () => { var s = LightSet.Read(st.Get(lt)!); d.Sun = new LightSet { SunDir = s.SunDir, Sun = s.Sun, Ambient = s.Ambient }; int k = 0; foreach (var l in s.Lights) d.Load(new LightObj { L = l, Name = $"{l.Kind} {++k}" }); });
        StageScript? sc = null; foreach (var n in st.Scripts) if (Try(n, () => { var x = new StageScript(st.Files[n]); if (x.G.ReadOnly) throw new MapError("only a part of this script can be read"); sc = x; })) break;
        if (sc != null)
        {
            Try("look", () => d.Look = sc.ReadLook()); int r = -1; var models = st.All().Where(f => f.name.EndsWith(".mdp")).GroupBy(f => Hash.Str24(f.name[..^4])).ToDictionary(g => g.Key, g => g.First()); var cache = new Dictionary<uint, Soup>();
            foreach (var p in sc.Props())
            {
                r++; if (!models.TryGetValue(p.Model, out var f)) { notes.Add(Tr.T("scenery: model {0} is not in the stage", p.Model.ToString("x6"))); d.Load(new MeshObj { Name = p.Model.ToString("x6"), Role = p.Sky ? Role.Sky : Role.Prop, Record = r, Pos = p.Pos, Rot = MeshObj.FromEuler(p.Rot), Scale = p.Scale }); continue; }
                Try(f.name, () => { if (!cache.TryGetValue(p.Model, out var s)) cache[p.Model] = s = new Mdp(f.data).Faces; d.Load(new MeshObj { Name = f.name[..^4], Mesh = s, Role = p.Sky ? Role.Sky : Role.Prop, Model = f.name[..^4], Record = r, Pos = p.Pos, Rot = MeshObj.FromEuler(p.Rot), Scale = p.Scale }); });
            }
        }
        if (st.GeomName is { } gn) Try(gn, () => LoadGeom(d, new Geom(st.Files[gn]), sc)); d.SavedRev = d.Rev; return d;
    }

    static int Colours(Picture p) { var s = new HashSet<uint>(); for (int i = 0; i < p.Rgba.Length && s.Count <= 16; i += 4) s.Add(BitConverter.ToUInt32(p.Rgba, i)); return s.Count <= 16 ? 16 : 256; }

    public static void LoadGeom(MapDoc d, Geom g, StageScript? sc)
    {
        d.Sounds = [.. g.Sounds]; if (d.Sounds.Count == 0) d.Sounds.Add(Hash.Str24("CONC_A")); var zones = g.Zones.ToList(); var lines = g.Lines.ToList(); var faces = g.Faces.ToList(); int k = 0;
        ColZone? Take(uint id) { int i = zones.FindIndex(z => (z.Id & 0xFFFFFF) == id); if (i < 0) return null; var z = zones[i]; zones.RemoveAt(i); return z; }
        var items = new List<Item>();
        if (sc != null)
        {
            var done = new HashSet<uint>();
            foreach (var h in sc.Catches())
            {
                var l = lines.Find(x => (x.Id & 0xFFFFFF) == h.Line); if (l == null || l.Points.Count < 2 || !done.Add(h.Line) || h.Kind is not (0 or 3) || !zones.Any(z => (z.Id & 0xFFFFFF) == h.Zone)) continue;
                var a = (l.Points[0].a + l.Points[0].b) / 2; var b = (l.Points[^1].a + l.Points[^1].b) / 2; var c = new CatchObj { Kind = (CatchKind)h.Kind, A = a, B = b, Zone = h.Zone, Line = h.Line, Steps = h.Steps, Name = $"{(CatchKind)h.Kind} {++k}" }; if (c.Out.Dot(Item.Way(h.Yaw)) < .9) continue;
                lines.Remove(l); c.OldLine = l; c.OldZone = Take(h.Zone); if (c.Kind == CatchKind.Ledge) { c.Rim = faces.Where(f => (f.Mat & 0xFFFFFF) == Surface.Rim && f.V.All(p => Math.Abs((p - a).Dot(c.Out)) < 30 && p.Y > a.Y - 30 && p.Y < a.Y + 2100 && (p - a).Dot((b - a).Unit) > -30 && (p - a).Dot((b - a).Unit) < c.Length + 30)).ToList(); faces.RemoveAll(c.Rim.Contains); }
                items.Add(c);
            }
            var marks = sc.Marks(); k = 0;
            foreach (var r in sc.Ladders()) items.Add(new LadderObj { Name = $"Ladder {++k}", Base = r.Base, Height = r.Height, Turn16 = r.Yaw, Key = r.Key, FootZone = r.Foot, TopZone = r.Top, OldFoot = Take(r.Foot), OldTop = Take(r.Top), OnMap = marks.Any(m => Math.Abs(m.X - r.Base.X) < 1200 && Math.Abs(m.Z - r.Base.Z) < 1200) });
        }
        if (faces.Count > 0) d.Load(new ColObj { Name = ColKey, Faces = faces }); if (g.ObjectFaces.Count > 0) d.Load(new ColObj { Name = "Moving parts", Faces = g.ObjectFaces, Locked = true, From = -1 }); k = 0;
        foreach (var z in zones) d.Load(new ZoneObj { Z = z, Name = $"Zone {++k}" }); k = 0; foreach (var c in g.Corners) d.Load(new CornerObj { C = c, Name = $"Corner {++k}" });
        foreach (var i in items) { d.Load(i); } d.Lines = lines;
        foreach (var p in g.Places) { bool known = PlaceNames.Find(p.Name, out int l, out int n); d.Load(new PlaceObj { P = p, Name = known ? $"{PlaceNames.Lists[l].list} {n}" : p.Name.ToString("x6"), Hidden = !known }); }
    }

    // ---------------------------------------------------------------- saving
    public sealed class SaveOptions { public MdpWriter.Options Level = new(); public Geom.BuildOptions Collision = new(); }

    static ColZone ZoneAround(uint id, V3 a, V3 b, V3 o)
    {
        var r = new V3(o.Z, 0, -o.X); double al = (b - a).Length / 2 + 300; var z = new ColZone { Id = id, Center = (a + b) / 2, Half = new(al, 2000, 1000) };
        if (Math.Min(Math.Abs(o.X), Math.Abs(o.Z)) < 1e-3) { if (Math.Abs(o.Z) < .5) z.Half = new(1000, 2000, al); } else z.Rot = [r, V3.Up, new(-r.Z, 0, r.X)];
        return z;
    }

    public static (ColZone zone, ColLine line, List<ColFace> rim) Dress(CatchObj c)
    {
        if (c.OldZone != null && c.OldLine != null) return (c.OldZone, c.OldLine, c.Rim);
        var o = c.Out; var a = new V3(c.A.X, c.A.Y, c.A.Z); var b = new V3(c.B.X, c.A.Y, c.B.Z); int n = Math.Max(1, (int)Math.Ceiling((b - a).Length / 7000)); var h = (b - a) / n / 3; var l = new ColLine { Id = c.Line | 0x02000000 };
        for (int i = 0; i <= n; i++) { var p = a + (b - a) * i / n; l.Points.Add((p - h, p + h)); }
        var rim = new List<ColFace>(); if (c.Kind == CatchKind.Ledge) { V3[] v = [a, b, b + new V3(0, 2000, 0), a + new V3(0, 2000, 0)]; if (V3.Newell(v).Dot(o) < 0) Array.Reverse(v); rim.Add(new ColFace { V = v, Mat = 0x12020030 }); }
        return (ZoneAround(c.Zone, a, b, o), l, rim);
    }

    public static (ColZone foot, ColZone top) Dress(LadderObj l)
    {
        var f = Item.Way(l.Yaw!.Value); var h = new V3(500, 1000, 500); return (l.OldFoot ?? new ColZone { Id = l.FootZone, Center = l.Base - f * 500 + new V3(0, 1000, 0), Half = h }, l.OldTop ?? new ColZone { Id = l.TopZone, Center = l.Base + f * 500 + new V3(0, l.Height + 1000, 0), Half = h });
    }

    /// <summary>Collision file from the items of the document.</summary>
    public static byte[] BuildGeom(MapDoc d, Geom.BuildOptions opt)
    {
        var bas = d.Base?.GeomName is { } g ? new Geom(d.Base.Files[g]) : Geom.Blank(d.All<PlaceObj>().Select(p => p.P)); opt.Grid ??= d.Base?.GeomName != null && bas.Cells.N.Aggregate(1, (a, b) => a * b) < 40000 && bas.Faces.Count > 0 ? bas.Cells : null;
        var faces = d.All<ColObj>().Where(c => c.From >= 0).SelectMany(c => c.Faces).ToList(); var zones = d.All<ZoneObj>().Select(z => z.Z).ToList(); var lines = d.Lines.ToList();
        foreach (var c in d.All<CatchObj>()) { var (z, l, rim) = Dress(c); zones.Add(z); lines.Add(l); faces.AddRange(rim); }
        foreach (var l in d.All<LadderObj>()) { var (f, t) = Dress(l); zones.Add(f); zones.Add(t); }
        return bas.Build(faces, zones, d.All<CornerObj>().Select(c => c.C).ToList(), lines, d.Sounds, d.All<PlaceObj>().Select(p => p.P).ToList(), opt);
    }

    static List<StageScript.Hold> Holds(MapDoc d) => d.All<CatchObj>().Select(c => new StageScript.Hold((int)c.Kind, (int)Math.Round(c.Yaw!.Value) % 360, c.Zone, c.Line, c.Kind == CatchKind.Railing ? Math.Max(c.Steps, 1) : c.Steps)).ToList();

    /// <summary>Puts every changed part into the stage (not on disk yet). Returns what was done.</summary>
    public static Stage Apply(MapDoc d, SaveOptions opt, List<string> notes)
    {
        var st = d.Base?.Copy() ?? new Stage { Name = d.Title }; bool fresh = d.Base == null; var dirty = fresh ? (Part)0xFF : d.Dirty; var used = new HashSet<uint>(); foreach (var m in d.All<MeshObj>()) if (m.Role == Role.Level) for (int t = 0; t < m.Mesh.Count; t++) used.Add(m.Mesh.Tex[t]);
        string level = st.LevelName ?? "level_ground01.mdp"; uint nameHash = st.Get(level) is { } old ? new Mdp(old).NameHash : Hash.Str24("level_ground01"); bool model = (dirty & Part.Model) != 0;
        if (model) { var s = d.LevelSoup(); if (s.Count == 0) throw new MapError("the map has no level model yet"); var r = MdpWriter.Write(s, nameHash, opt.Level); st.Put(level, r.Mdp); st.Put(level + "b", r.Mdpb); notes.Add(level + ": " + Tr.T("{0} faces, {1} meshes, {2} strips, {3} bytes", s.Count, r.Meshes, r.Strips, r.Mdp.Length + r.Mdpb.Length)); }
        if (model || (dirty & Part.Textures) != 0)
        {
            string home = st.TexturesOf(nameHash) ?? "level_ground01.txp"; var files = d.Textures.Values.Where(t => t.Changed && t.File != null).Select(t => t.File!).ToHashSet(); var have = d.Textures.Values.Where(t => t.File == home).Select(t => t.Code).ToHashSet();
            if (fresh || used.Any(u => d.Textures.TryGetValue(u, out var e) && !have.Contains(u) && (e.File == null || e.File != home))) files.Add(home);
            foreach (var f in files)
            {
                var l = d.Textures.Values.Where(t => t.File == f || f == home && used.Contains(t.Code) && (t.File == null || t.File != f)).Where(t => f != home || !model || used.Contains(t.Code)).OrderBy(t => t.Code).ToList(); if (l.Count == 0) continue;
                var data = Txp.Write(l.Select(t => { int bpp = t.Colors > 16 ? 8 : 4; bool ok = BitOperations.IsPow2(t.Pic.W) && BitOperations.IsPow2(t.Pic.H) && t.Pic.W >= (bpp == 4 ? 32 : 16) && t.Pic.H >= 8 && Math.Max(t.Pic.W, t.Pic.H) <= 512; var (w, h) = ok ? (t.Pic.W, t.Pic.H) : Txp.Fit(t.Pic.W, t.Pic.H, Math.Clamp(Math.Max(t.Pic.W, t.Pic.H), 32, 256), bpp); var p = t.Pic.Resized(w, h); p.Tiles = t.Pic.Tiles; return new Txp.Item(t.Code, p, bpp); }).ToList());
                st.Put(f, data); notes.Add(f + ": " + Tr.T("{0} pictures, {1} bytes", l.Count, data.Length));
            }
        }
        if ((dirty & Part.Light) != 0) { string n = st.LightName ?? "level_d.lt2"; var b = d.Lights().Write(); st.Put(n, b); notes.Add(n + ": " + Tr.T("{0} lights, {1} bytes", d.All<LightObj>().Count(), b.Length)); }
        if ((dirty & Part.Collision) != 0) { string n = st.GeomName ?? "n01kai.geom"; var b = BuildGeom(d, opt.Collision); st.Put(n, b); notes.Add($"{n}: {opt.Collision.Log[^1]}"); }
        else if ((dirty & Part.Places) != 0 && st.GeomName is { } g) { st.Put(g, new Geom(st.Files[g]).WithPlaces(d.All<PlaceObj>().Select(p => p.P).ToList())); notes.Add(g + ": " + Tr.T("places moved")); }
        if (!fresh && ((dirty & (Part.Script | Part.Look)) != 0 || d.Texts.Count > 0))
        {
            Look? was = null;
            foreach (var n in st.Scripts)
            {
                StageScript s; try { s = new StageScript(st.Files[n]); if (s.G.ReadOnly) throw new MapError("only a part of this script can be read"); } catch (FormatException e) { notes.Add(n + ": " + Tr.Why(e)); continue; }
                if (d.Texts.TryGetValue(n, out var text)) { s.G.Apply(text); s = new StageScript(s.G.Write()); }
                if ((dirty & Part.Script) != 0)
                {
                    s.SetProps(d.All<MeshObj>().Where(m => m.Role is Role.Prop or Role.Sky).Select(m => (m.Record, new StageScript.Placed(m.Model != null ? Hash.Str24(m.Model) : 0, m.Role == Role.Sky, m.Pos, Snap(MeshObj.Euler(m.Rot)), m.Scale))).ToList(), st.LightName is { } ln ? Hash.Str24(ln[..^4]) : 0);
                    if (s.CanCatch || d.All<CatchObj>().Any()) { var want = Holds(d); var now = s.Catches(); var other = now.Where(h => !want.Exists(w => w.Zone == h.Zone && w.Line == h.Line) && d.Lines.Exists(l => (l.Id & 0xFFFFFF) == h.Line)); s.SetCatches([.. want, .. other]); }
                    var lad = d.All<LadderObj>().ToList(); if (s.CanLadder || lad.Count > 0) s.SetLadders(lad.Select(l => new StageScript.Rung(l.Key, l.FootZone, l.TopZone, l.Base, l.Height, l.Turn16)).ToList(), lad.Any(l => l.OldFoot == null) || lad.Count == 0 ? lad.Where(l => l.OnMap).Take(StageScript.MaxMarks).Select(l => l.Base).ToList() : s.Marks());
                }
                if ((dirty & Part.Look) != 0) s.WriteLook(was ?? s.ReadLook(), d.Look);
                var b = s.G.Write(); if (!b.AsSpan().SequenceEqual(st.Files[n])) { st.Put(n, b); notes.Add(n + ": " + Tr.T("{0} bytes", b.Length)); }
            }
        }
        foreach (var m in d.All<MeshObj>().Where(m => m.Role is Role.Prop or Role.Sky && m.Model != null && m.Mesh.Count > 0 && !st.Has(m.Model + ".mdp")).GroupBy(m => m.Model).Select(g => g.First()))
        {
            var r = MdpWriter.Write(m.Mesh, Hash.Str24(m.Model!)); st.Put(m.Model + ".mdp", r.Mdp); st.Put(m.Model + ".mdpb", r.Mdpb); var codes = Enumerable.Range(0, m.Mesh.Count).Select(t => m.Mesh.Tex[t]).Distinct().Where(d.Textures.ContainsKey).ToList();
            if (codes.Count > 0) st.Put(m.Model + ".txp", Txp.Write(codes.Select(c => { var t = d.Textures[c]; int bpp = t.Colors > 16 ? 8 : 4; var (w, h) = Txp.Fit(t.Pic.W, t.Pic.H, 128, bpp); return new Txp.Item(c, t.Pic.Resized(w, h), bpp); }).ToList())); notes.Add(m.Model + ".mdp: " + Tr.T("{0} faces", m.Mesh.Count));
        }
        return st;
    }
    static Vector3 Snap(Vector3 v) { float F(float x) { x = MathF.Round(x); return x < 0 ? x + 360 : x; } return new(F(v.X), F(v.Y), F(v.Z)); }

    /// <summary>Saves into a folder; the document then stands on the new files.</summary>
    public static List<string> Save(MapDoc d, string dir, SaveOptions? opt = null)
    {
        var notes = new List<string>(); var st = Apply(d, opt ?? new(), notes); var files = st.Save(dir); foreach (var f in files) notes.Add(Tr.T("written: {0}", f));
        return notes;
    }

    /// <summary>A new map on the files of a stage: everything that belongs to the old map is taken out, places, sounds and script stay.</summary>
    public static MapDoc NewFrom(Stage st, string title, List<string> notes)
    {
        var d = Load(st, notes); d.Begin("new"); d.Title = title; foreach (var i in d.Items.ToList()) if (i is MeshObj { Role: Role.Level } or ColObj or ZoneObj or CornerObj or CatchObj or LadderObj or LightObj || i is MeshObj { Role: Role.Prop }) d.Remove(i.Id);
        d.Lines = []; d.Dirty |= Part.Model | Part.Collision | Part.Light | Part.Script; d.ClearHistory(); return d;
    }

    /// <summary>A map without a base stage: standard places in a ring, nothing else.</summary>
    public static MapDoc Empty(string title)
    {
        var d = new MapDoc { Title = title };
        for (int l = 0; l < PlaceNames.Lists.Length; l++) for (int k = 1; k <= PlaceNames.Lists[l].count; k++) { var (n, _, c, t) = PlaceNames.Lists[l]; double a = 360.0 * (k - 1) / c + 13 * l, r = PlaceNames.IsSpawn(l) ? 6000 : 4000; d.Load(new PlaceObj { Name = $"{n} {k}", P = new ColPlace { Name = PlaceNames.Code(l, k), Pos = Item.Way(a) * r, Yaw = (int)(Item.Wrap(a + 180) / 360 * 65536) & 0xFFFF } }); }
        d.SavedRev = d.Rev; return d;
    }
}
