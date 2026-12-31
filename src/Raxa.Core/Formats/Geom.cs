// SPDX-License-Identifier: GPL-2.0-or-later
namespace Raxa.Core.Formats;

/// <summary>Collision face: 3 or 4 corners, the free side is where the normal looks.</summary>
public sealed class ColFace
{
    public V3[] V = [];
    /// <summary>Low 24 bits = behaviour, top 4 = slot in the file's table of surface names (15 = silent).</summary>
    public uint Mat;
    public uint Hash = Geom.DefaultHash;
    public V3? Normal;
    /// <summary>Grid cells that hold it in the file it came from; null = found from its place.</summary>
    public HashSet<int>? Cells;
    public V3 N => V3.Newell(V).Unit;
    public ColFace With(uint mat) => new() { V = V, Mat = mat, Hash = Hash, Normal = Normal, Cells = Cells };
}

/// <summary>Box volume with a name: crawl space, kill zone, fence grab, ladder foot ...</summary>
public sealed class ColZone
{
    public uint Id, Mat, Flag;
    public V3 Center, Half = new(500, 500, 500);
    /// <summary>Turn round the vertical axis, 65536 = a turn; 0 = straight.</summary>
    public double Yaw;
    public V3[]? Rot;
    public byte[]? Raw;
    public HashSet<int>? Cells;
    public ColZone Clone() => (ColZone)MemberwiseClone();
}

/// <summary>Wall corner node: what the camera does when a soldier leans past the end of a wall.</summary>
public sealed class ColCorner
{
    public uint Id, Code; public uint? Mat; public uint Flag;
    public V3 Center, Half, Place;
    public int[] Dir = [0, 0, 0];
    public int[]? A, B;       // eye xyz, target xyz as offsets from Place; null = nothing to see
    public int Yaw;
    public byte[]? Raw;
    public HashSet<int>? Cells;
    public ColCorner Clone() => (ColCorner)MemberwiseClone();
}

/// <summary>Line a soldier can hang from: pairs of points of a curve.</summary>
public sealed class ColLine { public uint Id; public List<(V3 a, V3 b)> Points = []; }

/// <summary>Named place: spawn, goal, target, camera.</summary>
public sealed class ColPlace { public uint Name; public V3 Pos; public int? Yaw; }

/// <summary>One stop of a soldier's route: where he stands, the point he looks at, what he does there.</summary>
public sealed record ColStop
{
    public V3 Pos { get; init; } public V3 Look { get; init; }
    /// <summary>Act: what he does at the stop. Move: how he goes there. Time: ticks he stays. Turn: 65536 = full circle.</summary>
    public int Act { get; init; } public int Move { get; init; } public int Time { get; init; } public int Turn { get; init; }
    public uint Flag { get; init; } public uint Group { get; init; } public ulong Tail { get; init; }
}
/// <summary>A named route for soldiers.</summary>
public sealed class ColRoute { public uint Name; public int Kind; public List<ColStop> Stops = []; public ColRoute Clone() => new() { Name = Name, Kind = Kind, Stops = [.. Stops] }; }

public sealed class GeomException(string s, params object[] a) : MapError(s, a);

/// <summary>Collision file (.geom) of MPO, MPO+, MGS3 and MGO1. docs/FORMATS.md describes it.</summary>
public sealed partial class Geom
{
    public const uint Magic = 0x0BF1F882, DefaultHash = 0x858963;
    const uint BOX = 0x042004, LEAF = 0x002012, ZONE = 0x802024, ZONEROT = 0x802023, CORNER = 0x802044, CORNERROT = 0x802043, OBJECT = 0x042005;

    public sealed class Grid { public V3 Base; public int[] Step = [7000, 7000, 7000], N = [1, 1, 1]; }
    sealed class Obj { public uint Id, Mat, W7c; public V3 Half, Center; public float[] M = new float[16]; public int Shape; public HashSet<int> Cells = []; }
    sealed record GridInfo(V3 Base, int[] Step, int[] N, List<uint> Sounds, int Radix, int Desc, int Types, int RSize);

    public readonly byte[] Data;
    readonly Bin _r; readonly List<(int type, int size, int off)> _chunks = [];
    public readonly List<ColFace> Faces = [];
    public readonly List<ColZone> Zones = [];
    public readonly List<ColCorner> Corners = [];
    public readonly List<ColLine> Lines = [];
    public readonly List<ColPlace> Places = [];
    /// <summary>Soldier routes, single player stages only.</summary>
    public readonly List<ColRoute> Paths = [];
    public readonly List<uint> Sounds = [];
    public Grid Cells = new();
    readonly List<Obj> _objects = [];
    /// <summary>Faces of moving things that the grid places (doors, crates).</summary>
    public readonly List<ColFace> ObjectFaces = [];

    public static readonly string[] SoundNames = ("CONC_A CONC_B IRON_A IRON_B IRON_C IRON_D IRON_E SOIL_A SOIL_B SOIL_C SOIL_D WOOD_A WOOD_B WOOD_C WOOD_D ROCK_A GRAS_A " +
        "LEAF_A MOSS_A SNOW_A WATE_A WATE_B PIPE_A PIPE_O RUBB_A CLOT_A RLEF_A RAIL_G GLAS_A PAPE_A PAPE_B AIR_A").Split(' ');
    static readonly Dictionary<uint, string> ByHash = SoundNames.ToDictionary(Hash.Str24);
    public static string SoundName(uint h) => ByHash.GetValueOrDefault(h) ?? h.ToString("x6");

    public static bool Is(byte[] d) => d.Length > 0x70 && BitConverter.ToUInt32(d) == Magic;

    public Geom(byte[] d)
    {
        if (!Is(d)) throw new FormatException("not a PSP or PS2 collision file");
        Data = d; _r = new Bin(d); int n = _r.I32(8);
        if (n is < 1 or > 16) throw new FormatException("bad collision header");
        for (int k = 0; k < n; k++) _chunks.Add((_r.U16(12 + 12 * k), _r.I32(16 + 12 * k), _r.I32(20 + 12 * k)));
        var grids = Grids(Chunk(0).off);
        for (int g = 0; g < grids.Count; g++) ReadGrid(grids[g], grids.Count > 1, g == 0);
        ReadLines(); ReadPlaces(); ReadPaths(); if (Chunk(1).size > 0) ReadObjects();
    }

    (int off, int size) Chunk(int t) { foreach (var (ty, s, o) in _chunks) if (ty == t) return (o, s); return (0, 0); }

    List<GridInfo> Grids(int o)
    {
        var l = new List<GridInfo>();
        while (true)
        {
            int so = _r.I32(o + 12); var snd = new List<uint>();
            while (snd.Count < 15 && so + 4 * snd.Count + 4 <= Data.Length) { uint w = _r.U32(so + 4 * snd.Count); if (w == 0) break; snd.Add(w & 0xFFFFFF); }
            l.Add(new(_r.Vec(o), [_r.U16(o + 16), _r.U16(o + 18), _r.I32(o + 20)], [_r.U16(o + 24), _r.U16(o + 26), _r.I32(o + 28)], snd, _r.I32(o + 40), _r.I32(o + 44), _r.U16(o + 36), _r.U16(o + 38)));
            if ((_r.U32(o + 32) & 1) != 0 || l.Count > 16) return l;
            o += 0x30;
        }
    }

    static int NodeLen(uint fl)
    {
        if ((fl & 7) == 2) return (0x18 + 16 * (int)(fl >> 24) + 15) & ~15;
        int b = (fl & 0xFFFFFF) switch { BOX => 0x40, OBJECT => 0x90, ZONEROT => 0x80, ZONE => 0x40, CORNERROT => 0xB0, CORNER => 0x70, _ => throw new FormatException($"unknown collision node {fl:X8}") };
        return b + ((fl & 7) == 4 ? 0x20 : 0x60) * ((int)(fl >> 24) - 1);
    }

    IEnumerable<(int o, uint fl)> Chain(int o)
    {
        for (int guard = 0; guard < 100000; guard++)
        {
            uint fl = _r.U32(o); int nxt = _r.I32(o + 4), size = _r.I32(o + 12);
            yield return (o, fl);
            if ((fl & 7) != 2 && size > 0) foreach (var c in Chain(o + 16 * size)) yield return c;
            if (nxt == 0) yield break;
            o += 16 * nxt;
        }
    }

    IEnumerable<ColFace> Leaf(int o, uint fl)
    {
        uint fh = _r.U32(o + 16);
        for (int s = 0; s < fl >> 24; s++)
        {
            int a = o + 0x18 + 16 * s; ulong b = _r.U64(a); uint word = _r.U32(a + 8), mat = _r.U32(a + 12);
            int T(int i) => a + 8 * (int)(b >> (10 * i) & 0x3FF);
            var tr = _r.Vec(T(5)); var v = new List<V3>(4);
            for (int i = 0; i < 4; i++) { int q = T(i); v.Add(new V3(_r.I16(q), _r.I16(q + 2), _r.I16(q + 4)) + tr); }
            int nq = T(4); var n = new V3(_r.I16(nq), _r.I16(nq + 2), _r.I16(nq + 4)) / 32000;
            var u = v.Where((p, i) => p != v[(i + 3) % 4]).ToArray();
            yield return new ColFace { V = u.Length == 3 ? u : [.. v], Mat = mat, Hash = fh, Normal = n, Cells = word != 0 ? null : [] };
        }
    }

    void ReadGrid(GridInfo g, bool many, bool first)
    {
        if (first) { Cells = new Grid { Base = g.Base, Step = g.Step, N = g.N }; Sounds.AddRange(g.Sounds); }
        var slot = new uint[16];
        for (int i = 0; i < 16; i++)
        {
            if (i >= g.Sounds.Count) { slot[i] = 15; continue; }
            int k = Sounds.IndexOf(g.Sounds[i]); if (k < 0 && Sounds.Count < 15) { k = Sounds.Count; Sounds.Add(g.Sounds[i]); }
            slot[i] = k < 0 ? 15 : (uint)k;
        }
        var faces = new Dictionary<(long, long, long, long, uint, uint), ColFace>(); var zones = new Dictionary<string, ColZone>(); var corners = new Dictionary<string, ColCorner>(); var objs = new Dictionary<string, Obj>();
        int cells = g.N[0] * g.N[1] * g.N[2];
        for (int k = 0; k < cells; k++)
        {
            int a = g.Radix + g.RSize * k, f = _r.I16(a); if (f < 0 || f == 0x7FFF) continue;
            for (int t = 0; t < g.Types; t++)
            {
                int v = _r.U8(a + 2 + t / 2) >> (4 * (t & 1)) & 15; if (v == 15) continue;
                for (int j = f + v; ; j++)
                {
                    int q = g.Desc + 24 * j;
                    foreach (var (o, fl) in Chain(_r.I32(q + 8)))
                    {
                        uint kind = fl & 0xFFFFFF;
                        if ((fl & 7) == 2)
                            foreach (var x in Leaf(o, fl))
                            {
                                if (many) x.Mat = x.Mat & 0x0FFFFFFF | slot[x.Mat >> 28] << 28;
                                long H(V3 p) => (long)Math.Round(p.X * 16) * 73856093L ^ (long)Math.Round(p.Y * 16) * 19349663L * 31 ^ (long)Math.Round(p.Z * 16) * 83492791L * 131;
                                var key = (H(x.V[0]), H(x.V[1]), H(x.V[2]), x.V.Length > 3 ? H(x.V[3]) : 1, x.Mat, x.Hash);
                                if (faces.TryGetValue(key, out var old)) { old.Cells?.Add(k); continue; }
                                x.Cells = [k]; faces[key] = x; Faces.Add(x);
                            }
                        else if (kind == BOX) continue;
                        else if (kind == OBJECT)
                        {
                            var key = Convert.ToHexString(Data, o + 16, 0x80);
                            if (!objs.TryGetValue(key, out var ob))
                            {
                                objs[key] = ob = new Obj { Id = _r.U32(o + 16), Half = _r.Vec(o + 24), Mat = _r.U32(o + 36), Center = _r.Vec(o + 40), Shape = _r.I32(o + 0x78) - Chunk(1).off, W7c = _r.U32(o + 0x7C) };
                                for (int i = 0; i < 16; i++) ob.M[i] = _r.F32(o + 0x38 + 4 * i);
                                if (first) _objects.Add(ob);
                            }
                            ob.Cells.Add(k);
                        }
                        else
                        {
                            int len = NodeLen(fl) - 16; bool zone = kind is ZONE or ZONEROT; var key = fl + Convert.ToHexString(Data, o + 16, zone ? len : len - 8);
                            if (zone) { if (!zones.TryGetValue(key, out var z)) { zones[key] = z = ZoneFrom(fl, o + 16, len); Zones.Add(z); } z.Cells!.Add(k); }
                            else { if (!corners.TryGetValue(key, out var c)) { corners[key] = c = CornerFrom(fl, o + 16, len); Corners.Add(c); } c.Cells!.Add(k); }
                        }
                    }
                    if ((_r.U8(q) & 1) != 0) break;
                }
            }
        }
        if (many) { Faces.ForEach(f => f.Cells = null); Zones.ForEach(f => f.Cells = null); Corners.ForEach(f => f.Cells = null); }
    }

    ColZone ZoneFrom(uint fl, int b, int len)
    {
        var z = new ColZone { Id = _r.U32(b), Half = _r.Vec(b + 8), Mat = _r.U32(b + 20), Center = _r.Vec(b + 24), Flag = fl, Cells = [] };
        if (fl >> 24 != 1) { z.Raw = _r.Bytes(b, len); return z; }
        if ((fl & 7) == 3)
        {
            var m = Enumerable.Range(0, 16).Select(i => (double)_r.F32(b + 0x28 + 4 * i)).ToArray(); var c = z.Center;
            z.Rot = [new(m[0], m[1], m[2]), new(m[4], m[5], m[6]), new(m[8], m[9], m[10])];
            z.Center = new V3(m[12], m[13], m[14]) + z.Rot[0] * c.X + z.Rot[1] * c.Y + z.Rot[2] * c.Z;
            z.Yaw = Math.Atan2(-z.Rot[0].Z, z.Rot[0].X) / (2 * Math.PI) * 65536;
        }
        return z;
    }

    ColCorner CornerFrom(uint fl, int b, int len)
    {
        var c = new ColCorner { Id = _r.U32(b), Half = _r.Vec(b + 8), Center = _r.Vec(b + 24), Flag = fl, Cells = [] };
        if (fl != (0x01000000 | CORNER)) { c.Raw = _r.Bytes(b, len - 8); c.Code = _r.U32(b + 20); if ((fl & 7) == 3) c.Center = _r.Vec(b + 0x28 + 48); return c; }
        var w = Enumerable.Range(0, 16).Select(i => (int)_r.I16(b + 0x38 + 2 * i)).ToArray(); uint mat = _r.U32(b + 20);
        c.Code = _r.U32(b + 40); if (mat != c.Code) c.Mat = mat; c.Place = _r.Vec(b + 44); c.Dir = w[..3]; c.Yaw = w[15] & 0xFFFF;
        c.A = w[3..6].SequenceEqual(w[6..9]) ? null : w[3..9]; c.B = w[9..12].SequenceEqual(w[12..15]) ? null : w[9..15];
        return c;
    }

    void ReadLines()
    {
        var (o, sz) = Chunk(5); int e = o + sz;
        while (sz > 0 && o + 8 <= e)
        {
            uint id = _r.U32(o); int n = _r.I32(o + 4); if (id >> 24 == 7 || n < 0 || o + 8 + 32L * n > e) break;
            var l = new ColLine { Id = id };
            for (int k = 0; k < n; k++) { int q = o + 8 + 32 * k; var c = _r.Vec(q + 16); l.Points.Add((c + new V3(_r.I16(q), _r.I16(q + 2), _r.I16(q + 4)), c + new V3(_r.I16(q + 6), _r.I16(q + 8), _r.I16(q + 10)))); }
            Lines.Add(l); o += 8 + 32 * n;
        }
    }

    sealed record Node(int Off, int End, int Next, int Child, uint Name, uint Lay);
    List<Node> Tree()
    {
        var (off, size) = Chunk(6); if (size < 16) return [];
        var seen = new SortedDictionary<int, Node>(); var todo = new Stack<int>(); todo.Push(off);
        while (todo.TryPop(out var o))
            while (o != 0 && !seen.ContainsKey(o))
            {
                if (o < off || o >= off + size) throw new FormatException("bad link between the named places");
                var n = new Node(o, 0, _r.I32(o), _r.I32(o + 4), _r.U32(o + 8), _r.U32(o + 12)); seen[o] = n; if (n.Child != 0) todo.Push(n.Child); o = n.Next;
            }
        var l = seen.Values.ToList(); return l.Select((n, i) => n with { End = i + 1 < l.Count ? l[i + 1].Off : off + size }).ToList();
    }

    void ReadPlaces()
    {
        List<Node> t; try { t = Tree(); } catch (FormatException) { return; }
        var have = new HashSet<uint>();
        foreach (var n in t)
        {
            int p = (int)(n.Lay & 0x3FF), q = (int)(n.Lay >> 10 & 0x3FF); if (p == 0 || !have.Add(n.Name)) continue;
            Places.Add(new ColPlace { Name = n.Name, Pos = _r.Vec(n.Off + 8 * p), Yaw = q != 0 ? _r.U16(n.Off + 8 * q + 2) : null });
        }
    }

    void ReadPaths()
    {
        var (off, size) = Chunk(7);
        for (int o = off; o + 16 <= off + size && _r.U32(o) != 0; o += 16)
        {
            int n = _r.I32(o + 8), p = _r.I32(o + 12); if (n < 0 || p < off || p + 48L * n > off + size) { Paths.Clear(); return; }
            var r = new ColRoute { Name = _r.U32(o), Kind = _r.I32(o + 4) };
            for (int k = 0; k < n; k++) { int q = p + 48 * k; r.Stops.Add(new ColStop { Flag = _r.U32(q), Group = _r.U32(q + 4), Pos = _r.Vec(q + 8), Look = _r.Vec(q + 20), Act = _r.I16(q + 32), Move = _r.I16(q + 34), Time = _r.I16(q + 36), Turn = _r.I16(q + 38), Tail = _r.U32(q + 40) | (ulong)_r.U32(q + 44) << 32 }); }
            Paths.Add(r);
        }
    }

    List<ColFace> RunFaces(int q)
    {
        var l = new List<ColFace>();
        while (true) { foreach (var (o, fl) in Chain(_r.I32(q + 8))) if ((fl & 7) == 2) l.AddRange(Leaf(o, fl)); if ((_r.U8(q) & 1) != 0) return l; q += 24; }
    }

    void ReadObjects()
    {
        int c1 = Chunk(1).off;
        foreach (var o in _objects)
            try
            {
                foreach (var f in RunFaces(c1 + o.Shape))
                {
                    V3 T(V3 v) => new(v.X * o.M[0] + v.Y * o.M[4] + v.Z * o.M[8] + o.M[12], v.X * o.M[1] + v.Y * o.M[5] + v.Z * o.M[9] + o.M[13], v.X * o.M[2] + v.Y * o.M[6] + v.Z * o.M[10] + o.M[14]);
                    ObjectFaces.Add(new ColFace { V = f.V.Select(T).ToArray(), Mat = f.Mat, Hash = f.Hash });
                }
            }
            catch (FormatException) { }
    }
}
