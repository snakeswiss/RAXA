// SPDX-License-Identifier: GPL-2.0-or-later
using System.Numerics;
using Raxa.Core.Formats;

namespace Raxa.Core.Scene;

public enum Fall { Snow, Rain, Dust }

/// <summary>Falling snow, rain or dust: folded ribbons over the map with a picture that moves down.</summary>
public sealed record Weather
{
    public Fall Kind { get; init; } = Fall.Snow; public bool Night { get; init; } = true;
    /// <summary>1 = as thick as in MGS3.</summary>
    public double Amount { get; init; } = 1; public double Speed { get; init; } = 1; public double Wind { get; init; } = 1; public int Opacity { get; init; } = 150;
    /// <summary>Height of the ribbons, and the height from which a surface counts as open sky.</summary>
    public double Height { get; init; } = 14000; public double Roof { get; init; } = 11000;
}

/// <summary>White breath at the mouth of the player's own soldier.</summary>
public sealed record Breath { public int Opacity { get; init; } = 140; public int Period { get; init; } = 80; }

/// <summary>Dust in the air in front of the camera, an effect of the game itself. Indoor zones switch it off.</summary>
public sealed record Haze
{
    public byte R { get; init; } = 100; public byte G { get; init; } = 120; public byte B { get; init; } = 40;
    /// <summary>How thick it is, 0 to 255.</summary>
    public int Amount { get; init; } = 96;
    /// <summary>Which way and how fast it drifts.</summary>
    public int Speed { get; init; } = -20;
}

/// <summary>A model whose picture moves (water, clouds, conveyor ...).</summary>
public sealed record Drift { public double U { get; init; } public double V { get; init; } }

/// <summary>Effects that need nothing but the files of a stage: models, pictures and commands of the script.</summary>
public static class Effects
{
    const uint Chara = 0x6592A7, Scroll = 0x79CD8F, CloudHandle = 0x558132, LevelSet = 0x6E568B, Send = 0x3822C7, If = 0x000D86, Trap = 0x3BD490, Actor = 0x7A8EC1;
    static readonly string[] FallNames = ["snow_a", "snow_b"], Puffs = ["breath0", "breath1", "breath2", "breath3", "breath4"];
    static uint H(string s) => Hash.Str24(s);
    static Tok Cmd(uint c, IEnumerable<Tok> args, params IEnumerable<Tok> opts) => new() { Kind = 0x60, Raw = BitConverter.GetBytes(c)[..3], Args = [.. args], Opts = [.. opts, Tok.End] };
    static Tok Block(IEnumerable<Tok> l) => new() { Kind = 0x80, Args = [.. l, Tok.End] };
    static Tok N(double v) => Tok.Int((int)Math.Round(v));

    /// <summary>The module of the stage can move pictures.</summary>
    public static bool CanScroll(Stage s) => s.Module is { } m && Bases.Has(Memory.GameOf(s), m, "scroll") || s.Files.Any(f => (f.Key.EndsWith(".prx") || f.Key.EndsWith(".rel")) && Holds(f.Value, Scroll));
    static bool Holds(byte[] b, uint h) { var p = new[] { (byte)h, (byte)(h >> 8), (byte)(h >> 16), (byte)0 }; return b.AsSpan().IndexOf(p) >= 0; }

    /// <summary>Puts commands behind the one that sets the level model up.</summary>
    public static void AfterLevel(Gcx g, List<Tok> l)
    {
        foreach (var b in g.Blocks()) for (int i = 0; i < b.Count; i++) if (b[i].Kind == 0x60 && b[i].Args.Count > 0 && b[i].Args[0].Kind == 6 && b[i].Args[0].Hash == LevelSet) { b.InsertRange(i + 1, l); return; }
        throw new MapError("this script has no level command to put new ones behind");
    }

    static readonly System.Text.RegularExpressions.Regex Keeps = new(@"^proc (\d+) \{\s+\$stage_\w+_int = \$1\s+\}", System.Text.RegularExpressions.RegexOptions.Multiline);

    /// <summary>Things that take part in a versus match: into the routine that the game calls after the players are set up. Made earlier they take the number of a player, and whoever joins stops.</summary>
    public static void AfterPlayers(Gcx g, List<Tok> l)
    {
        var all = Gcl.Write(g); foreach (System.Text.RegularExpressions.Match k in Keeps.Matches(all))
        {
            var m = System.Text.RegularExpressions.Regex.Match(all, $@"(?m)^\s+proc_{k.Groups[1].Value} @(\d+)\s*$"); if (!m.Success || g.Body.Find(b => g.ProcOf(b).ToString() == m.Groups[1].Value) is not { } to) continue;
            int at = to.Args.Count; while (at > 0 && to.Args[at - 1].Kind == 0) at--; to.Args.InsertRange(at, l); return;
        }
        AfterLevel(g, l);
    }

    /// <summary>Lines in the text form of the scripts, put into every region.</summary>
    public static void AddText(Gcx g, string text) { var l = Lines(text); var late = l.FindAll(t => t.Kind == 0x60 && t.Cmd == GclRun.Chara); if (l.Count > late.Count) AfterLevel(g, l.FindAll(t => !late.Contains(t))); if (late.Count > 0) AfterPlayers(g, late); }
    /// <summary>Own commands in the language of the script window, or in the short form with braces.</summary>
    public static List<Tok> Lines(string text) => System.Text.RegularExpressions.Regex.IsMatch(text, @"(?m)^\s*[0-9a-f]{6}\{") ? Gcx.ParseLines(text) : [.. Gcl.Parse(text).Where(t => t.Kind != 0)];

    // ---------------------------------------------------------------- moving pictures
    public static Tok ScrollCmd(uint model, Vector3 pos, double u, double v) => Cmd(Chara, [Tok.Str(Scroll), Tok.Str(CloudHandle)], Tok.Option('m', Tok.Str(model)), Tok.Option('r', 0), Tok.Option('p', (int)MathF.Round(pos.X), (int)MathF.Round(pos.Y), (int)MathF.Round(pos.Z)), Tok.Option('s', (int)Math.Round(u), (int)Math.Round(v)));

    static void DropScroll(Gcx g, HashSet<uint> models) { foreach (var b in g.Blocks().ToList()) b.RemoveAll(t => t.Kind == 0x60 && t.Cmd == Chara && t.Args.Count > 0 && t.Args[0].Kind == 6 && t.Args[0].Hash == Scroll && t.Opt('m')?.Args.FirstOrDefault()?.Hash is { } h && models.Contains(h)); }

    // ---------------------------------------------------------------- dust in the air
    const uint HazeClass = 0xADC07D, HazeName = 0x7BF7C6;
    static IEnumerable<Tok> Hazes(Gcx g) => g.Blocks().SelectMany(b => b).Where(t => t.Is(Chara, HazeClass));

    /// <summary>The dust that the script starts; in a script with several cases the one of the case that runs.</summary>
    public static Haze? ReadHaze(Gcx g, IReadOnlyDictionary<long, int>? cases = null)
    {
        var a = new GclRun(g, cases == null ? [] : cases.ToDictionary(c => c.Key, c => c.Value)).All.FirstOrDefault(a => a.Cmd == Chara && a.Class == HazeClass); if (a?.Opt('c') is not { Count: > 3 } c || !c.Take(4).All(v => v.Known)) return null;
        return new Haze { R = (byte)c[0].N, G = (byte)c[1].N, B = (byte)c[2].N, Amount = c[3].N, Speed = a.Opt('s') is { Count: > 0 } s && s[0].Known ? s[0].N : -20 };
    }

    public static void SetHaze(Gcx g, Haze? h)
    {
        var blocks = g.Blocks().ToList(); bool Told(Tok t) => t.Kind == 0x60 && t.Cmd == GclRun.Mesg && t.Args.Count > 0 && t.Args[0].Kind == 6 && t.Args[0].Hash == HazeName; if (h == null) { foreach (var b in blocks) b.RemoveAll(t => t.Is(Chara, HazeClass) || Told(t)); return; }
        var had = Hazes(g).ToList(); foreach (var t in had) { t.SetOpt('c', h.R, h.G, h.B, h.Amount); t.SetOpt('s', h.Speed); }
        bool heard = blocks.Any(b => b.Any(Told)); string text = ""; if (had.Count == 0) text = $"chara h{HazeClass:x6} h{HazeName:x6} -c {h.R} {h.G} {h.B} {h.Amount} -s {h.Speed} -f 0\n";
        // in and out of an indoor zone
        if (!heard) text += $"trap h2826f3 h28dce6 -m h0014c9 -e {{\n if ($3 == h670d6b) {{\n mesg h{HazeName:x6} h000004\n }} elseif ($3 == h61d56b) {{\n mesg h{HazeName:x6} h000005\n }}\n}}\n"; if (text.Length > 0) AfterLevel(g, Gcl.Parse(text));
    }

    // ---------------------------------------------------------------- snow, rain
    public static bool HasWeather(Stage s) => s.Has("snow_a.mdp");

    public static void SetWeather(Stage st, MapDoc d, Weather? w, List<(string name, Gcx g)> scripts)
    {
        foreach (var n in FallNames) foreach (var e in new[] { ".mdp", ".mdpb", ".txp" }) st.Drop(n + e); foreach (var (_, g) in scripts) DropScroll(g, [.. FallNames.Select(H)]); if (w == null) return;
        if (!CanScroll(st)) throw new MapError("the program module of this stage cannot move pictures: use a stage of the n06kai kind as the base for snow, rain and moving water");
        var sky = Solid.Of(d.LevelSoup()); var b = d.Bounds(); foreach (var o in d.All<ColObj>()) if (o.Faces.Count > 0 && o.From >= 0) { b = o.Bounds(); break; } var foot = new Finder(d).Reach; if (foot.Count > 100) { b = Box.Empty; foreach (var p in foot) b.Add(V3.From(p)); b.Lo -= new V3(6000, 0, 6000); b.Hi += new V3(6000, 0, 6000); }
        var (rgb, tile, fall, wind) = w.Kind switch { Fall.Rain => (w.Night ? new Vector3(120, 130, 140) : new(190, 200, 210), 2600.0, 9000.0, 900.0), Fall.Dust => (w.Night ? new Vector3(110, 96, 74) : new(200, 176, 136), 5200.0, 260.0, 1900.0), _ => (w.Night ? new Vector3(150, 158, 160) : new(235, 240, 245), 3000.0, 1866.0, 726.0) };
        for (int k = 0; k < 2; k++)
        {
            double ti = k == 0 ? tile : tile * 1.3, share = k == 0 ? 1 : .78, ws = k == 0 ? 1 : .3; var s = Ribbons(sky, b, new Random(101 + k), ti, 4000 / Math.Clamp(w.Amount, .25, 3), k * .5, w, rgb / 128, H(FallNames[0])); if (s.Count == 0) continue;
            var r = MdpWriter.Write(s, H(FallNames[0]), new MdpWriter.Options { Cell = 12000, Reach = 16000, Few = 40 }); st.Put(FallNames[k] + ".mdp", r.Mdp); st.Put(FallNames[k] + ".mdpb", r.Mdpb);
            double du = -Math.Round(wind * w.Wind * ws * Math.Cos(50 * Math.PI / 180) / 30 / ti * 4096), dv = -Math.Round(fall * w.Speed * share / 30 / ti * 4096); foreach (var (_, g) in scripts) AfterLevel(g, [ScrollCmd(H(FallNames[k]), default, du, dv)]);
        }
        st.Put(FallNames[0] + ".txp", Txp.Write([new Txp.Item(H(FallNames[0]), Flakes(w.Kind), 4)]));
    }

    static Soup Ribbons(Solid sky, Box b, Random rnd, double tile, double gap, double off, Weather w, Vector3 color, uint tex)
    {
        var s = new Soup(); var col = new List<(float y, int tri)>(); const double step = 4800; double low = b.Lo.Y; double Top(double x, double z) { sky.Column((float)x, (float)z, col); foreach (var (y, _) in col) if (y < 40000) return y; return low; } double R(double a, double c) => a + rnd.NextDouble() * (c - a);
        int n = Math.Max(1, (int)Math.Round((b.Hi.Z - b.Lo.Z) / gap));
        for (int r = 0; r < n; r++)
        {
            double zr = b.Lo.Z + (r + .25 + .5 * off) * (b.Hi.Z - b.Lo.Z) / n, x = b.Lo.X + R(0, step), side = 1, u = R(0, .95); var c = new List<(double x, double z)>(); while (x < b.Hi.X) { c.Add((x, zr + side * .5 * step * Math.Tan(R(38, 62) * Math.PI / 180) + R(-900, 900))); side = -side; x += step * R(.85, 1.15); }
            for (int i = 0; i + 1 < c.Count; i++)
            {
                var (p, q) = (c[i], c[i + 1]); double L = Math.Sqrt((q.x - p.x) * (q.x - p.x) + (q.z - p.z) * (q.z - p.z)); int m = Math.Max(2, (int)(L / 100)); var run = new List<(int a, int b, double h)>();
                for (int k = 0; k < m; k++) { double t = (k + .5) / m, h = Top(p.x + (q.x - p.x) * t, p.z + (q.z - p.z) * t); if (run.Count > 0 && Math.Abs(h - run[^1].h) <= 1500) run[^1] = (run[^1].a, k + 1, Math.Max(h, run[^1].h)); else run.Add((k, k + 1, h)); }
                for (int k = 0; run.Count > 1 && k < run.Count;) { if ((run[k].b - run[k].a) * L / m >= 900) { k++; continue; } int j = k == run.Count - 1 || k > 0 && run[k - 1].h >= run[k + 1].h ? k - 1 : k + 1; int lo = Math.Min(k, j), hi = Math.Max(k, j); run[lo] = (run[lo].a, run[hi].b, Math.Max(run[lo].h, run[hi].h)); run.RemoveAt(hi); k = 0; }
                for (int k = 0; k < run.Count; k++)
                {
                    if (run[k].h > w.Roof + low) continue; double t0 = (double)run[k].a / m, t1 = (double)run[k].b / m; if (k + 1 < run.Count && run[k + 1].h > run[k].h) t1 -= 250 / L; if (k > 0 && run[k - 1].h > run[k].h) t0 += 250 / L; if (t1 <= t0) continue;
                    double y0 = run[k].h - 150, y1 = Math.Max(y0 + 7000, low + w.Height), v0 = R(0, .95), dv = (y1 - y0) / tile, u0 = u % 1 + L * t0 / tile, u1 = u % 1 + L * t1 / tile; Vector3 P(double t, double y) => new((float)(p.x + (q.x - p.x) * t), (float)y, (float)(p.z + (q.z - p.z) * t)); var A = P(t0, y1); var B = P(t0, y0); var C = P(t1, y0); var D = P(t1, y1);
                    void T((Vector3 p, double u, double v, float a) i0, (Vector3 p, double u, double v, float a) i1, (Vector3 p, double u, double v, float a) i2) { int t = s.Add(tex, Draw.Unlit | Draw.Cutout | Draw.BothSides, r); int z = 0; foreach (var e in new[] { i0, i1, i2 }) s.Corner(t, z++, e.p, Vector3.UnitY, new((float)e.u, (float)e.v), e.a, color); }
                    T((A, u0, v0, 0), (B, u0, v0 + dv, w.Opacity), (C, u1, v0 + dv, w.Opacity)); T((A, u0, v0, 0), (C, u1, v0 + dv, w.Opacity), (D, u1, v0, 0));
                }
                u += L / tile;
            }
        }
        return s;
    }

    static Picture Flakes(Fall k)
    {
        const int n = 128; var a = new double[n * n]; var rnd = new Random(7); int count = k == Fall.Rain ? 60 : k == Fall.Dust ? 26 : 80; var pts = new List<(double x, double y)>(); double least = n / (1.6 * Math.Sqrt(count)); static double W(double d) => (d % n + n + n / 2.0) % n - n / 2.0;
        for (int tries = 0; pts.Count < count && tries < 20000; tries++) { var p = (x: rnd.NextDouble() * n, y: rnd.NextDouble() * n); if (pts.TrueForAll(q => Math.Sqrt(W(p.x - q.x) * W(p.x - q.x) + W(p.y - q.y) * W(p.y - q.y)) > least)) pts.Add(p); }
        foreach (var (px, py) in pts) { double r = .75 + rnd.NextDouble() * .7, st = .75 + rnd.NextDouble() * .25, rx = k == Fall.Rain ? .7 : k == Fall.Dust ? r * 6 : r, ry = k == Fall.Rain ? 9 + rnd.NextDouble() * 6 : k == Fall.Dust ? r * 4 : r; if (k == Fall.Dust) st *= .4; for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) { double dx = W(x - px) / rx, dy = W(y - py) / ry; a[y * n + x] = Math.Max(a[y * n + x], Math.Exp(-(dx * dx + dy * dy)) * st); } }
        var b = new byte[4 * n * n]; for (int i = 0; i < n * n; i++) { b[4 * i] = b[4 * i + 1] = b[4 * i + 2] = 255; b[4 * i + 3] = (byte)(Math.Round(Math.Clamp(a[i], 0, 1) * 15) * 17); } return new(n, n, b);
    }

    // ---------------------------------------------------------------- breath
    const uint Var = 0x19100700; static readonly byte[] VarT = Big(Var), VarH = Big(Var + 4), VarF = Big(Var + 8); static byte[] Big(uint v) => [(byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8), (byte)v];
    static readonly double[] Strength = [.15, .32, .52, .75, 1];
    static readonly (int tick, int? show)[] Levels = [(2, 1), (4, 3), (7, 4), (14, 3), (21, 2), (28, 1), (36, 0), (44, null)];
    static readonly Dictionary<string, byte> Op = new() { ["+"] = 0xA4, ["*"] = 0xA6, ["/"] = 0xA7, ["%"] = 0xA8, ["=="] = 0xAB, ["<"] = 0xAD, ["&&"] = 0xB5, ["="] = 0xB6 };

    /// <summary>Expression in the order of a pocket calculator: numbers, $4 = value 4 of the call, T H F = variables, signs, blocks.</summary>
    static Tok X(params object[] parts)
    {
        var b = new Buf(); foreach (var p in parts) b.Add(p switch { Tok t => Gcx.Encode(t), int i => Tok.Int(i).Raw, "T" => VarT, "H" => VarH, "F" => VarF, string s when s[0] == '$' => [(byte)(0x40 | int.Parse(s[1..]))], string s => [Op[s]], _ => throw new ArgumentException("expression") });
        return new Tok { Kind = 0x30, Raw = b.U8(0xA0).ToArray() };
    }
    static Tok State(int bit) => Block([Cmd(Gcx.Command, [Tok.Str(0xA0B247), Tok.Int(bit)])]);
    static Tok Msg(string name, int code, params object[] a) => Cmd(Send, [Tok.Str(H(name)), Tok.Str((uint)code), .. a.Select(x => x as Tok ?? Tok.Int((int)x))]);
    static Tok When(Tok cond, params IEnumerable<Tok> l) => Cmd(If, [cond, Block(l)]);

    static Tok BreathStep(int period)
    {
        const int calls = 2; period *= calls; List<Tok> put = [], go = [], slow = [];
        foreach (var n in Puffs)
        {
            put.AddRange([Msg(n, 3, 25, 25, 25, 1), Msg(n, 8, 0, X("$6"), 0, 1), Msg(n, 2, X("$1", "$4", "F", "*", 100, "/", "+"), X("$2", "H", "+"), X("$3", "$5", "F", "*", 100, "/", "+"), 1)]);
            go.AddRange([Msg(n, 9, X("$4"), 5, X("$5"), 10), Msg(n, 3, 95, 95, 95, 10)]); slow.AddRange([Msg(n, 9, X("$4", 2, "*"), 120, X("$5", 2, "*"), 34), Msg(n, 3, 175, 175, 175, 34)]);
        }
        var pose = new List<Tok> { X("H", 765, "="), X("F", 215, "=") }; foreach (var (bit, h, f) in new[] { (2, 285, 330), (3, 45, 670) }) pose.Add(When(X(State(bit)), X("H", h, "="), X("F", f, "=")));
        var start = Cmd(If, [X(State(0), State(0xBA), 0, "==", "&&"), Block([.. pose, .. put])], Tok.Option('e', Block([X("T", period - 8 * calls, "=")]))); var o = new List<Tok> { When(X("T", 0, "=="), start), When(X("T", 13 * calls, "=="), slow) }; int? was = null;
        foreach (var (tick, now) in Levels) { var m = new List<Tok>(); if (tick == Levels[0].tick) m.AddRange(go); if (was is { } w) m.Add(Msg(Puffs[w], 0)); if (now is { } k) m.Add(Msg(Puffs[k], 1)); o.Add(When(X("T", tick * calls, "=="), m)); was = now; }
        return Block([X("T", "T", 1, "+", period, "%", "="), When(X("T", Levels[^1].tick * calls + 1, "<"), o)]);
    }

    static List<Tok> BreathSetup(int proc)
    {
        var o = new List<Tok> { X("T", 0, "=") }; foreach (var n in Puffs) { o.Add(Cmd(Chara, [Tok.Str(Actor), Tok.Str(H(n))], Tok.Option('m', Tok.Str(H(n))), Tok.Option('p', 0, -30000, 0), Tok.Option('r', 0, 0, 0), Tok.Option('s', 25, 25, 25))); o.Add(Msg(n, 0)); }
        for (int k = 0; k < 8; k++)
        {
            double a = k * Math.PI / 4; var call = new Tok { Kind = 0x70, Raw = [(byte)proc, (byte)(proc >> 8)], Args = [X("$4"), X("$5"), X("$6"), X("$8"), X("$9"), X("$10"), Tok.End] };
            o.Add(Cmd(Trap, [Tok.Str(H("breath")), Tok.Str(0x28DCE6)], Tok.Option('m', Tok.Str(0x54A56B)), Tok.Option('d', k * 8192 - (k > 3 ? 65536 : 0), 4096), Tok.Option('A', (int)Math.Round(100 * Math.Sin(a)), (int)Math.Round(100 * Math.Cos(a)), 45 * k), Tok.Option('e', Block([call]))));
        }
        return o;
    }

    public static readonly uint BreathZone = Hash.Str24("breath");
    public static bool HasBreath(Stage s) => s.Has("breath0.mdp");
    static bool IsBreath(Tok t) => t.Kind == 0x30 && t.Raw.AsSpan().StartsWith(VarT);

    public static void SetBreath(Stage st, Breath? b, List<(string name, Gcx g)> scripts)
    {
        foreach (var n in Puffs) foreach (var e in new[] { ".mdp", ".mdpb" }) st.Drop(n + e); st.Drop("breath_t.txp"); var own = Puffs.Select(H).Append(BreathZone).ToHashSet();
        foreach (var (_, g) in scripts) { g.DropLastProc(t => t.Kind == 0x80 && t.Args.Count > 0 && IsBreath(t.Args[0])); foreach (var l in g.Blocks().ToList()) l.RemoveAll(t => IsBreath(t) || t.Kind == 0x60 && t.Args.Any(a => a.Kind == 6 && own.Contains(a.Hash))); if (b != null) AfterLevel(g, BreathSetup(g.AddProc(BreathStep(b.Period)))); }
        if (b == null) return; uint tex = H("breath_t"); for (int i = 0; i < 5; i++) { var (m, mb) = Puff(H(Puffs[i]), Math.Max(1, (int)Math.Round(b.Opacity * Strength[i])), tex); st.Put(Puffs[i] + ".mdp", m); st.Put(Puffs[i] + ".mdpb", mb); } st.Put("breath_t.txp", Txp.Write([new Txp.Item(tex, PuffPicture(), 4)]));
    }

    /// <summary>One upright bent sheet that faces the way the soldier looks.</summary>
    static (byte[], byte[]) Puff(uint name, int alpha, uint tex)
    {
        const double half = 175, open = 75; const int cols = 5; double scale = half * 1.1 / 32000, r = half / Math.Sin(open * Math.PI / 180); var p = new List<V3>(); var uv = new List<(int, int)>(); var box = Box.Empty;
        for (int i = 0; i < cols; i++) { double a = open * (2.0 * i / (cols - 1) - 1) * Math.PI / 180; for (int j = 0; j < 2; j++) { var q = new V3(r * Math.Sin(a), half * (1 - 2 * j), r * Math.Cos(a) - .6 * r); p.Add(q); box.Add(q); uv.Add((4096 * i / (cols - 1), 4096 * j)); } }
        var lo = box.Lo - V3.One; var hi = box.Hi + V3.One; int n = p.Count, vb = 0xF0, ib = vb + 20 * n; var w = new Buf(ib + 2 * n);
        w.Set32(0, 0x2050444D); w.Set32(8, 1); w.Set32(12, 1); w.Set32(16, name); w.Set32(24, 0x50); w.Set32(28, 0x60); w.SetF(32, scale); w.SetVec(0x30, hi); w.SetF(0x3C, 1); w.SetVec(0x40, lo); w.SetF(0x4C, 1); w.Set32(0x50, 0x7A07AA); w.Set32(0x58, uint.MaxValue);
        w.Set32(0x60, 0x7A07AA); w.Set32(0x64, 0x54); w.Set32(0x68, 1); w.Set32(0x6C, 0xB0); w.Set32(0x70, vb); w.Set32(0x74, 0xC0); w.Set32(0x78, n); w.SetVec(0x80, hi); w.SetVec(0x90, lo); w.SetF(0xAC, 1); w.Set16(0xB2, n); w.Set32(0xB4, ib); w.Set32(0xB8, 0xD0); w.Set32(0xD0, tex); w.Set32(0xD4, 0x101); w.Set32(0xD8, uint.MaxValue); w.Set32(0xDC, uint.MaxValue); w.Set32(0xE0, 0xFF000000);
        for (int i = 0; i < n; i++) { int o = vb + 20 * i; w.Set16(o, uv[i].Item1); w.Set16(o + 2, uv[i].Item2); w.Set32(o + 4, 0x808080u | (uint)alpha << 24); w.Set16(o + 10, 16384); w.Set16(o + 14, (int)Math.Round(p[i].X / scale)); w.Set16(o + 16, (int)Math.Round(p[i].Y / scale)); w.Set16(o + 18, (int)Math.Round(p[i].Z / scale)); w.Set16(ib + 2 * i, i); }
        var g = new Buf(64); g.Set32(0, 0xABCDEF); g.Set32(4, 0x10); g.Set32(8, 1); g.Set32(12, 0x10); g.Set32(16, 1); g.Set32(20, 24); g.Set32(24, 0x00020001); g.Set32(28, 32); g.SetVec(32, lo); g.SetF(44, 1); g.SetVec(48, hi); g.SetF(60, 1); return (w.ToArray(), g.ToArray());
    }

    static Picture PuffPicture()
    {
        const int n = 64; var rnd = new Random(9); var a = new double[n * n];
        foreach (var (k, wt) in new[] { (3, 1.0), (6, .6), (12, .3) }) { var g = new double[k + 2, k + 2]; for (int i = 0; i < k + 2; i++) for (int j = 0; j < k + 2; j++) g[i, j] = rnd.NextDouble(); for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) { double u = (x + .5) / n * k, v = (y + .5) / n * k; int i = (int)u, j = (int)v; double s = u - i, t = v - j; s = s * s * (3 - 2 * s); t = t * t * (3 - 2 * t); a[y * n + x] += wt * ((g[j, i] * (1 - s) + g[j, i + 1] * s) * (1 - t) + (g[j + 1, i] * (1 - s) + g[j + 1, i + 1] * s) * t); } }
        double lo = a.Min(), hi = a.Max(), top = 0; for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) { double q = (a[y * n + x] - lo) / (hi - lo), X = (x + .5) / n * 2 - 1, Y = (y + .5) / n * 2 - 1, r = Math.Sqrt(X * X + Y * Y), d = r + .18 * (q - .5); q = Math.Clamp(1.15 * q + .25 - .55 * d, 0, 1) * Math.Pow(Math.Clamp((1 - r) / .7, 0, 1), 1.3); a[y * n + x] = q; top = Math.Max(top, q); }
        var b = new byte[4 * n * n]; for (int i = 0; i < n * n; i++) { double q = a[i] / top; if (q < .1) q = 0; b[4 * i] = 176; b[4 * i + 1] = 182; b[4 * i + 2] = 188; b[4 * i + 3] = (byte)(Math.Round(q * 15) * 17); } return new(n, n, b);
    }

    /// <summary>Boxes over the grid cells that a player's body gets into.</summary>
    public static List<ColZone> BreathZones(IEnumerable<Vector3> reach, Geom.Grid g)
    {
        var c = new HashSet<(int y, int z, int x)>(); foreach (var p in reach) foreach (float h in new[] { 800f, 300f }) { int I(double v, int k) => (int)Math.Floor((v - g.Base[k]) / g.Step[k]); int x = I(p.X, 0), y = I(p.Y + h, 1), z = I(p.Z, 2); if (x >= 0 && y >= 0 && z >= 0 && x < g.N[0] && y < g.N[1] && z < g.N[2]) c.Add((y, z, x)); }
        var o = new List<ColZone>();
        while (c.Count > 0)
        {
            var (y, z, x) = c.Min(); int x1 = x; while (c.Contains((y, z, x1 + 1))) x1++; int z1 = z; while (Enumerable.Range(x, x1 - x + 1).All(q => c.Contains((y, z1 + 1, q)))) z1++; for (int i = x; i <= x1; i++) for (int k = z; k <= z1; k++) c.Remove((y, k, i));
            var lo = g.Base + new V3((double)g.Step[0] * x + 2, (double)g.Step[1] * y + 2, (double)g.Step[2] * z + 2); var hi = g.Base + new V3((double)g.Step[0] * (x1 + 1) - 2, (double)g.Step[1] * (y + 1) - 2, (double)g.Step[2] * (z1 + 1) - 2); o.Add(new ColZone { Id = BreathZone, Center = (lo + hi) / 2, Half = (hi - lo) / 2 });
        }
        return o;
    }
}
