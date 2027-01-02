// SPDX-License-Identifier: GPL-2.0-or-later
using System.Numerics;
using Raxa.Core.Formats;

namespace Raxa.Core.Scene;

/// <summary>The map parts of a stage script: scenery, look, ladders, railings and ledges.</summary>
public sealed class StageScript(byte[] data)
{
    public const uint Scenery = 0x1E8D55, Moving = 0x79CD8F, Chara = 0x6592A7, FogCmd = 0xDDE914, BackCmd = 0x91818C, SoldierCmd = 0x71E7D6, FarCmd = 0xB6E4D4, LadderCmd = 0xD00676, MarkCmd = 0x6833D7, MapCmd = 0xBFC6FF, LevelCmd = 0x6E568B;
    public const int MaxLadders = 16, MaxMarks = 3;
    public readonly Gcx G = new(data);

    static int[]? Nums(Tok? o, int n) { if (o == null) return null; var l = o.Args.Where(a => a.Num != null).Select(a => a.Num!.Value).ToArray(); return l.Length >= n ? l : null; }
    static Vector3? Vec(Tok? o) => Nums(o, 3) is { } v ? new(v[0], v[1], v[2]) : null;

    public sealed record Placed(uint Model, bool Sky, Vector3 Pos, Vector3 Rot, Vector3 Scale, Vector3 Rotor, bool Shared) { /// <summary>False when the mission takes another branch of the script.</summary>
        public bool Runs { get; init; } = true; public uint Lamp { get; init; } }
    public sealed record MovingPicture(uint Model, Vector3 Pos, double U, double V);

    /// <summary>Every name in the script: files, pictures, places, words.</summary>
    public HashSet<uint> AllNames()
    {
        var s = new HashSet<uint>(); foreach (var b in G.Blocks()) foreach (var t in b) Walk(t); return s;
        void Walk(Tok t) { for (int i = 0; i + 4 <= t.Raw.Length; i++) if (t.Raw[i] == 6) s.Add((uint)(t.Raw[i + 1] | t.Raw[i + 2] << 8 | t.Raw[i + 3] << 16)); foreach (var a in t.Args) Walk(a); foreach (var a in t.Opts) Walk(a); }
    }

    public List<Placed> Props()
    {
        var l = new List<Placed>(); var ran = new Dictionary<Tok, uint>(); foreach (var r in new GclRun(G).All) if (r.Class == Scenery) ran.TryAdd(r.Statement, (r.Opt('m') ?? r.Opt('X') ?? r.Opt('E'))?.FirstOrDefault(v => v.Kind == Val.Kinds.Name).Name ?? 0);
        foreach (var t in G.Commands(Scenery)) { var m = t.Opt('m') ?? t.Opt('X') ?? t.Opt('E'); uint h = m?.Args.FirstOrDefault(a => a.Kind == 6)?.Hash ?? ran.GetValueOrDefault(t); if (h == 0 && m?.Args.FirstOrDefault() is { Raw.Length: 4 } v) h = Assigned(t, v.Raw); l.Add(new(h, t.Opt('X') != null, Vec(t.Opt('p')) ?? default, Vec(t.Opt('r')) ?? default, (Vec(t.Opt('s')) ?? new(100)) / 100, Vec(t.Opt('R')) ?? default, Nums(t.Opt('f'), 1) is { } f && (f[0] & 65536) != 0) { Lamp = t.Opt('l')?.Args.FirstOrDefault(a => a.Kind == 6)?.Hash ?? 0, Runs = ran.ContainsKey(t) }); }
        return l;
    }

    /// <summary>Name that the lines before t write into a variable, for branches that do not run.</summary>
    uint Assigned(Tok t, byte[] variable)
    {
        foreach (var b in G.Blocks()) { int i = b.IndexOf(t); if (i < 0) continue; while (--i >= 0) { int at = b[i].Raw.AsSpan().IndexOf(variable); if (at >= 0 && b[i].Raw.AsSpan(at + 4) is { Length: >= 4 } r && r[0] == 6) return (uint)(r[1] | r[2] << 8 | r[3] << 16); } return 0; }
        return 0;
    }

    static bool IsMoving(Tok t) => t.Kind == 0x60 && t.Cmd == Chara && t.Args.Count > 0 && t.Args[0].Kind == 6 && t.Args[0].Hash == Moving;
    public List<MovingPicture> MovingPictures() => G.Blocks().SelectMany(b => b).Where(IsMoving).Select(t => { var s = Nums(t.Opt('s'), 2) ?? [0, 0]; return new MovingPicture(t.Opt('m')?.Args.FirstOrDefault(a => a.Kind == 6)?.Hash ?? 0, Vec(t.Opt('p')) ?? default, s[0], s[1]); }).ToList();
    public void SetMovingPictures(IReadOnlyList<MovingPicture> want, Func<uint, bool> keep)
    {
        if (MovingPictures().Where(m => !keep(m.Model)).SequenceEqual(want)) return; List<Tok>? home = null; int at = 0;
        foreach (var b in G.Blocks().ToList()) for (int i = 0; i < b.Count; i++) if (IsMoving(b[i]) && !keep(b[i].Opt('m')?.Args.FirstOrDefault(a => a.Kind == 6)?.Hash ?? 0)) { if (home == null) { home = b; at = i; } b.RemoveAt(i--); }
        if (home == null) foreach (var b in G.Blocks()) { int i = b.FindIndex(t => t.Class == Scenery); if (i >= 0) { home = b; at = i; break; } } if (home == null) (home, at) = BesideLevel(); home.InsertRange(at, want.Select(w => Effects.ScrollCmd(w.Model, w.Pos, w.U, w.V)));
    }

    /// <summary>Some stages of the boss rush have no scenery at all: the line that sets up the level model is the place then.</summary>
    (List<Tok>, int) BesideLevel() { foreach (var b in G.Blocks()) { int i = b.FindIndex(t => t.Class == LevelCmd); if (i >= 0) return (b, i + 1); } throw new MapError("this script has no scenery command to put a new one beside"); }

    /// <summary>want: record number (-1 = new) with its place; records that are missing are taken out, except those named in unknown (their model is not in the stage).</summary>
    public void SetProps(List<(int record, Placed p)> want, uint levelLight, IReadOnlySet<int>? unknown = null)
    {
        var all = G.Commands(Scenery).ToList(); var keep = new HashSet<Tok>(); if (unknown != null) foreach (int r in unknown) if (r < all.Count) keep.Add(all[r]);
        static int[] I(Vector3 v) => [(int)MathF.Round(v.X), (int)MathF.Round(v.Y), (int)MathF.Round(v.Z)];
        foreach (var (r, p) in want.Where(w => w.record >= 0 && w.record < all.Count))
        {
            var t = all[r]; keep.Add(t); var now = new Placed(0, false, Vec(t.Opt('p')) ?? default, Vec(t.Opt('r')) ?? default, (Vec(t.Opt('s')) ?? new(100)) / 100, Vec(t.Opt('R')) ?? default, Nums(t.Opt('f'), 1) is { } f && (f[0] & 65536) != 0);
            if (now.Rotor != p.Rotor) t.SetOpt('R', I(p.Rotor)); if (now.Shared != p.Shared) t.SetOpt('f', (Nums(t.Opt('f'), 1)?[0] ?? 0) & ~65536 | (p.Shared ? 65536 : 0));
            if (now.Pos != p.Pos) t.SetOpt('p', I(p.Pos)); if (MathF.Abs(Quaternion.Dot(MeshObj.FromEuler(now.Rot), MeshObj.FromEuler(p.Rot))) < .999995f) t.SetOpt('r', I(p.Rot)); if (now.Scale != p.Scale) t.SetOpt('s', I(p.Scale * 100));
        }
        List<Tok>? home = null; int at = 0;
        foreach (var b in G.Blocks()) for (int i = 0; i < b.Count; i++) if (b[i].Class == Scenery) { if (home == null || b == home) { home = b; at = i + 1; } if (!keep.Contains(b[i])) { b.RemoveAt(i--); if (b == home) at = i + 1; } }
        var fresh = want.Where(w => w.record < 0).Select(w => w.p).ToList(); if (fresh.Count == 0) return; if (home == null) (home, at) = BesideLevel();
        home.InsertRange(at, fresh.Select(p => new Tok
        {
            Kind = 0x60, Raw = BitConverter.GetBytes(Gcx.Command)[..3], Args = [Tok.Str(Scenery)],
            Opts = [Tok.Option(p.Sky ? 'X' : 'm', Tok.Str(p.Model)), Tok.Option('r', I(p.Rot)), Tok.Option('p', I(p.Pos)), Tok.Option('s', I(p.Scale * 100)), Tok.Option('l', Tok.Str(p.Lamp != 0 ? p.Lamp : levelLight)), Tok.Option('R', I(p.Rotor)), .. p.Shared ? new[] { Tok.Option('f', 65536) } : [], Tok.End],
        }));
    }

    public Look ReadLook()
    {
        var k = new Look();
        foreach (var t in G.Commands(FogCmd)) if (t.Opt('n') != null) { k = k with { FogNear = Nums(t.Opt('n'), 1)?[0] ?? k.FogNear, FogFar = Nums(t.Opt('f'), 1)?[0] ?? k.FogFar, Fog = Vec(t.Opt('r')) ?? k.Fog }; if (Nums(t.Opt('l'), 2) is { } l) k = k with { FogLeast = l[0], FogMost = l[1] }; break; }
        foreach (var t in G.Commands(BackCmd)) if (Vec(t.Opt('r')) is { } v) { k = k with { Back = v }; break; }
        foreach (var t in G.Commands(SoldierCmd)) if (Vec(t.Opt('d')) is { } v) { k = k with { SoldierDir = v, SoldierSun = Vec(t.Opt('c')) ?? k.SoldierSun, SoldierAmbient = Vec(t.Opt('a')) ?? k.SoldierAmbient }; break; }
        foreach (var t in G.Commands(FarCmd)) if (Nums(t.Opt('f'), 1) is { } v) { k = k with { Far = v[0] }; break; }
        return k;
    }

    public void WriteLook(Look o, Look n)
    {
        static int R(double v) => (int)Math.Round(v); void Each(uint c, char key, bool ch, params int[] v) { if (ch) foreach (var t in G.Commands(c).ToList()) if (t.Opt(key) != null) t.SetOpt(key, v); }
        Each(FogCmd, 'n', o.FogNear != n.FogNear, R(n.FogNear)); Each(FogCmd, 'f', o.FogFar != n.FogFar, R(n.FogFar)); Each(FogCmd, 'r', o.Fog != n.Fog, R(n.Fog.X), R(n.Fog.Y), R(n.Fog.Z)); Each(FogCmd, 'l', o.FogLeast != n.FogLeast || o.FogMost != n.FogMost, n.FogLeast, n.FogMost);
        Each(BackCmd, 'r', o.Back != n.Back, R(n.Back.X), R(n.Back.Y), R(n.Back.Z)); Each(FarCmd, 'f', o.Far != n.Far, R(n.Far));
        Each(SoldierCmd, 'd', o.SoldierDir != n.SoldierDir, R(n.SoldierDir.X), R(n.SoldierDir.Y), R(n.SoldierDir.Z)); Each(SoldierCmd, 'c', o.SoldierSun != n.SoldierSun, R(n.SoldierSun.X), R(n.SoldierSun.Y), R(n.SoldierSun.Z)); Each(SoldierCmd, 'a', o.SoldierAmbient != n.SoldierAmbient, R(n.SoldierAmbient.X), R(n.SoldierAmbient.Y), R(n.SoldierAmbient.Z));
    }

    // ---------------------------------------------------------------- railings and ledges: call(kind, way out in degrees, zone, line, steps)
    static bool IsCatch(Tok t) => t.Kind == 0x70 && t.Args.Count >= 5 && t.Args[0].Num is 0 or 1 or 2 or 3 or 4 && t.Kind == 0x70 && t.Args[1].Num is >= -360 and <= 360 && t.Args[2].Kind == 6 && t.Args[3].Kind == 6 && t.Args[4].Num is >= 0 and < 16;
    public sealed record Hold(int Kind, int Yaw, uint Zone, uint Line, int Steps);
    IEnumerable<(List<Tok> block, int at)> CatchCalls() { foreach (var b in G.Blocks()) for (int i = 0; i < b.Count; i++) if (IsCatch(b[i])) yield return (b, i); }
    public List<Hold> Catches() => CatchCalls().Select(c => c.block[c.at]).Select(t => new Hold(t.Args[0].Num!.Value, t.Args[1].Num!.Value, t.Args[2].Hash, t.Args[3].Hash, t.Args[4].Num!.Value)).ToList();
    public bool CanCatch => CatchCalls().Any() || CatchRoutine() > 0;
    /// <summary>The routine for railings is in every script of this kind, also where the stock stage has none.</summary>
    int CatchRoutine() { foreach (var b in G.Body) if (G.ProcOf(b) is > 0 and var p && b.Args.Any(t => t.Cmd == Gcl.Switch) && b.Args.Count(t => t.Kind != 0) <= 3 && Gcl.Write(b.Args.Where(t => t.Kind != 0)) is var t2 && t2.Contains(" -s 77 78 ") && t2.Contains(" -s 1 59 ")) return p; return 0; }

    public void SetCatches(IReadOnlyList<Hold> want, uint light = 0)
    {
        var calls = CatchCalls().ToList(); if (calls.Count == 0 && want.Count > 0 && light != 0 && CatchRoutine() is > 0 and var routine && G.Body.Find(b => b.Args.Any(t => t.Kind == 0x70 && t.Args.Any(a => a.Kind == 6 && a.Hash == light))) is { } setup)
        {
            int end = setup.Args.Count; while (end > 0 && setup.Args[end - 1].Kind == 0) end--; setup.Args.InsertRange(end, want.Select(w => new Tok { Kind = 0x70, Raw = [(byte)routine, (byte)(routine >> 8)], Args = [Tok.Int(w.Kind), Tok.Int(w.Yaw), Tok.Str(w.Zone), Tok.Str(w.Line), Tok.Int(w.Steps), Tok.End] })); return;
        }
        if (calls.Count == 0) { if (want.Count > 0) throw new MapError("this script has no railing routine: use a stage of the n01kai kind as the base"); return; }
        var proto = calls[^1].block[calls[^1].at]; var home = calls[^1].block; int at = calls[^1].at + 1; var left = want.DistinctBy(w => (w.Zone, w.Line)).ToDictionary(w => (w.Zone, w.Line)); var done = new HashSet<(uint, uint)>();
        Tok Make(Hold w) { var t = new Tok { Kind = 0x70, Raw = [.. proto.Raw] }; t.Args = [Tok.Int(w.Kind), Tok.Int(w.Yaw), Tok.Str(w.Zone), Tok.Str(w.Line), Tok.Int(w.Steps), .. proto.Args.Skip(5).Select(a => a.Clone())]; return t; }
        var dead = new List<Tok>();
        foreach (var (b, i) in calls)
        {
            var t = b[i]; var key = (t.Args[2].Hash, t.Args[3].Hash); if (!left.TryGetValue(key, out var w)) { dead.Add(t); continue; }
            done.Add(key); if (t.Args[0].Num != w.Kind || t.Args[1].Num != w.Yaw || t.Args[4].Num != w.Steps) { t.Args[0] = Tok.Int(w.Kind); t.Args[1] = Tok.Int(w.Yaw); t.Args[4] = Tok.Int(w.Steps); }
        }
        home.InsertRange(at, want.Where(w => !done.Contains((w.Zone, w.Line))).Select(Make)); foreach (var b in G.Blocks().ToList()) b.RemoveAll(dead.Contains);
    }

    // ---------------------------------------------------------------- ladders
    int LadderProc() { foreach (var b in G.Body) if (b.Kind == 0x80 && b.Args.Any(t => t.Class == LadderCmd)) return G.ProcOf(b); return 0; }
    public sealed record Rung(uint Key, uint Foot, uint Top, V3 Base, int Height, int Yaw);
    public List<Rung> Ladders()
    {
        int p = LadderProc(); var l = new List<Rung>(); if (p == 0) return l;
        foreach (var b in G.Blocks()) foreach (var t in b) if (t.Kind == 0x70 && t.Call == p && t.Args.Count >= 8 && t.Args[3].Num is { } x && t.Args[4].Num is { } y && t.Args[5].Num is { } z) l.Add(new(BitConverter.ToUInt32([.. t.Args[0].Raw.Skip(1), 0, 0, 0, 0], 0), t.Args[1].Hash, t.Args[2].Hash, new(x, y, z), t.Args[6].Num ?? 3000, (t.Args[7].Num ?? 0) & 0xFFFF));
        return l;
    }
    public bool CanLadder => LadderProc() != 0;
    /// <summary>Ladder on the mini map: foot and height.</summary>
    public sealed record MarkAt(V3 Foot, int Height);
    public List<MarkAt> Marks() => G.Commands(MarkCmd).Select(t => Nums(t.Opt('p'), 3)).Where(v => v != null).Select(v => new MarkAt(new(v![0], v[1], v[2]), v.Length > 3 ? v[3] - v[1] : 3000)).ToList();

    (List<Tok>, int) After(int proc)
    {
        foreach (var b in G.Blocks()) for (int i = 0; i < b.Count; i++) if (b[i].Kind == 0x70 && b[i].Call == proc && b[i].Args.Count <= 1) return (b, i + 1);
        throw new MapError("this script has no ladder routine");
    }

    public void SetLadders(IReadOnlyList<Rung> want, IReadOnlyList<MarkAt>? marks)
    {
        int p = LadderProc(); if (!Ladders().SequenceEqual(want))
        {
            if (p == 0) throw new MapError("this script has no ladder routine"); if (want.Count > MaxLadders) throw new MapError("the game takes {0} ladders", MaxLadders);
            List<Tok>? home = null; int at = 0;
            foreach (var b in G.Blocks().ToList()) for (int i = 0; i < b.Count; i++) if (b[i].Kind == 0x70 && b[i].Call == p && b[i].Args.Count >= 8) { if (home == null) { home = b; at = i; } b.RemoveAt(i--); }
            if (home == null) (home, at) = After(p - 1);
            static Tok Yaw(int v) { if (v > 32767 && v != 32768) v -= 65536; return v == 32768 ? Tok.Int(v) : new Tok { Kind = 1, Raw = [1, (byte)v, (byte)(v >> 8)] }; }
            home.InsertRange(at, want.Select(w => new Tok
            {
                Kind = 0x70, Raw = [(byte)p, (byte)(p >> 8)],
                Args = [new Tok { Kind = 0xD, Raw = [0xD, (byte)w.Key, (byte)(w.Key >> 8), (byte)(w.Key >> 16), (byte)(w.Key >> 24)] }, Tok.Str(w.Foot), Tok.Str(w.Top), Tok.Int((int)Math.Round(w.Base.X)), Tok.Int((int)Math.Round(w.Base.Y)), Tok.Int((int)Math.Round(w.Base.Z)), Tok.Int(w.Height), Yaw(w.Yaw), Tok.End],
            }));
        }
        if (marks == null || Marks().SequenceEqual(marks)) return; if (marks.Count > MaxMarks) throw new MapError("the mini map takes {0} ladder marks", MaxMarks);
        List<Tok>? mh = null; int ma = 0; foreach (var b in G.Blocks().ToList()) for (int i = 0; i < b.Count; i++) if (b[i].Class == MarkCmd) { if (mh == null) { mh = b; ma = i; } b.RemoveAt(i--); }
        if (mh == null) { int mp = 0; foreach (var b in G.Body) if (b.Kind == 0x80 && b.Args.Any(t => t.Class == MapCmd)) mp = G.ProcOf(b); if (mp == 0) return; (mh, ma) = After(mp); }
        mh.InsertRange(ma, marks.Select(m => new Tok { Kind = 0x60, Raw = BitConverter.GetBytes(Gcx.Command)[..3], Args = [Tok.Str(MarkCmd)], Opts = [Tok.Option('p', (int)Math.Round(m.Foot.X), (int)Math.Round(m.Foot.Y), (int)Math.Round(m.Foot.Z), (int)Math.Round(m.Foot.Y) + m.Height), Tok.End] }));
    }

    /// <summary>Zones that a script command watches (kill volumes, dust off ...).</summary>
    public bool Names(uint zone) => G.Blocks().Any(b => b.Any(t => Has(t, zone)));
    /// <summary>The script names this file, model or place somewhere.</summary>
    static bool Has(Tok t, uint h) => t.Kind == 6 && t.Hash == h || t.Raw.Length > 4 && t.Raw.AsSpan().IndexOf([(byte)6, (byte)h, (byte)(h >> 8), (byte)(h >> 16)]) >= 0 || t.Args.Any(a => Has(a, h)) || t.Opts.Any(a => Has(a, h));
}
