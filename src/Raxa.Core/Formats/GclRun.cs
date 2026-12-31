// SPDX-License-Identifier: GPL-2.0-or-later
namespace Raxa.Core.Formats;

/// <summary>A value in a running script. It remembers the number in the source it comes from, so that the source can follow a change.</summary>
public readonly struct Val
{
    public enum Kinds : byte { Unknown, Number, Name, Proc, Text, Place }
    public Kinds Kind { get; init; }
    public int N { get; init; }
    public string? Text { get; init; }
    /// <summary>The literal behind this value; Factor = change of the value for a change of 1 in the literal.</summary>
    public Tok? Src { get; init; }
    public double Factor { get; init; }
    public int Depth { get; init; }

    public bool Known => Kind != Kinds.Unknown;
    public uint Name => (uint)N & 0xFFFFFF;
    public int Number => N >> 24 & 0xFF;
    public static readonly Val Zero = new() { Kind = Kinds.Number };
    public static Val Int(int v) => new() { Kind = Kinds.Number, N = v };
    /// <summary>Moves the literal so that the value changes by d; false when no literal stands behind it.</summary>
    public bool Shift(double d)
    {
        if (Src?.Num is not { } n || Math.Abs(Factor) < 1e-9) return false;
        var t = Tok.Int((int)Math.Round(n + d / Factor)); Src.Kind = t.Kind; Src.Raw = t.Raw; return true;
    }
    public override string ToString() => Kind switch { Kinds.Unknown => "?", Kinds.Number => N.ToString(System.Globalization.CultureInfo.InvariantCulture), Kinds.Name => Names.Show(Name) + (Number > 0 ? ":" + Number : ""), Kinds.Proc => "@" + N, Kinds.Text => "\"" + Text + "\"", _ => $"{Names.Show(Name)}.{"xyzr"[Number & 3]}" };
}

/// <summary>One statement as it ran, with its values.</summary>
public sealed class Ran
{
    public required Tok Statement; public uint Cmd, Class; public List<Val> Args = []; public List<(char Key, List<Val> Values)> Opts = [];
    /// <summary>Calls from the outside in that led here, with their values and the values of the routine they stand in.</summary>
    public required Step[] Path;
    public sealed record Step(Tok Call, List<Val> Args, List<Tok> Home, List<Val> Around);
    /// <summary>Runs only when something happens in the game (a trap, a delay).</summary>
    public bool Event;
    public List<Val>? Opt(char c) { foreach (var o in Opts) if (o.Key == c) return o.Values; return null; }
}

/// <summary>
/// Runs a stage script the way the game does at the start of the stage, without the game: it follows calls, conditions and lists
/// and notes every object that is made. Variables of the saved game stand at 0 unless Given says otherwise.
/// </summary>
public sealed class GclRun
{
    public const uint Command = 0x082BC9, Chara = 0x6592A7, Trap = 0x3BD490, Zone = 0x2BF16E, Mesg = 0x3822C7, CallCmd = 0x3311EC, Print = 0x3AB23B;
    static readonly uint Foreach = Hash.Str24("foreach"), While = Hash.Str24("while"), Delay = Hash.Str24("delay"), Rand = Hash.Str24("rand");
    const uint PlacePos = 0x741BE8, PlaceTurn = 0x76A731, Dice = 0x2AAE52; int _dice;

    readonly Gcx _g; readonly Dictionary<int, Tok> _procs = []; Dictionary<long, Val> _mem = []; readonly HashSet<int> _done = []; readonly List<int> _later = []; readonly List<Ran.Step> _path = [];
    readonly Dictionary<long, Val> _given; int _steps, _event; Val _last; public int Steps => _steps; bool _return;
    public readonly List<Ran> All = [];
    /// <summary>Saved variables that decide something, with the values the script compares them with.</summary>
    public readonly SortedDictionary<long, SortedSet<int>> Cases = [];

    public GclRun(Gcx g, IReadOnlyDictionary<long, int>? given = null)
    {
        _g = g; foreach (var b in g.Body) { int p = g.ProcOf(b); if (p > 0) _procs[p] = b; } _given = given?.ToDictionary(x => x.Key, x => Val.Int(x.Value)) ?? [];
        foreach (var t in g.Main) if (t.Kind == 0x80) Block(t, new Frame([]));
        for (int i = 0; i < _later.Count && _steps < 3_000_000; i++) Call(_later[i], []);
    }

    sealed class Frame(List<Val> args) { public readonly List<Val> Args = args; public readonly Val[] Local = Enumerable.Repeat(Val.Zero, 16).ToArray(); }

    /// <summary>Key of a variable: region, offset, bit; arrays add the index.</summary>
    static long Key(byte[] r, int index = -1) => (long)(r[1] << 16 | r[2] << 8 | r[3]) << 20 | (uint)(index + 1);
    public static string KeyName(long k) { int v = (int)(k >> 20); int i = (int)(k & 0xFFFFF) - 1; return $"{((v >> 20) switch { 0 => "game", 1 => "stage", 8 => "save", var r => "r" + r })}_{v & 0xFFFF:x3}" + ((v >> 16 & 15) > 0 ? $"_bit{v >> 16 & 15}" : "") + (i >= 0 ? $"[{i}]" : ""); }
    static bool Lasting(long k) => (int)(k >> 40) != 1;
    /// <summary>A variable of the saved game, not one the stage makes itself.</summary>
    public static bool Saved(long k) => k >= 0 && Lasting(k);
    readonly Dictionary<long, Val> _wrote = [];
    /// <summary>What the script wrote last into this variable.</summary>
    public Val LastWrite(Tok variable) => _wrote.GetValueOrDefault(Key(variable.Raw));
    /// <summary>Named places the script asks for.</summary>
    public readonly HashSet<uint> Places = [];
    /// <summary>Last calls before a soldier was made, newest first.</summary>
    public readonly Dictionary<Ran, List<List<Val>>> Calls = []; readonly List<List<Val>> _recent = [];

    Val Get(long k) => _mem.TryGetValue(k, out var v) ? v : _given.GetValueOrDefault(k, Val.Zero);

    List<Tok> _home = [];
    void Block(Tok b, Frame f) { var home = _home; _home = b.Args; foreach (var t in b.Args) { if (_return || _steps++ > 3_000_000) break; Statement(t, f); _home = b.Args; } _home = home; }

    void Call(int proc, List<Val> args)
    {
        if (!_procs.TryGetValue(proc, out var b) || _path.Count > 60) return; _done.Add(proc); _last = Val.Zero; Block(b, new Frame(args)); _return = false;
    }

    void Statement(Tok t, Frame f)
    {
        switch (t.Kind)
        {
            case 0x30: _last = Expr(t, f); return;
            case 0x70: { var a = Values(t.Args, f); if (a.Count > 4) { _recent.Add(a); if (_recent.Count > 60) _recent.RemoveRange(0, 30); } foreach (var x in a) if (x.Kind == Val.Kinds.Proc) Later(x.N); _path.Add(new(t, a, _home, f.Args)); Call(t.Call, a); _path.RemoveAt(_path.Count - 1); return; }
            case 0x80: Block(t, f); return;
            case 0x60: break;
            default: return;
        }
        switch (t.Cmd)
        {
            case Gcl.If:
                {
                    if (t.Args.Count < 2) return; var c = Value(t.Args[0], f); if (Yes(c)) { Block(t.Args[1], f); return; } bool all = !c.Known; if (all) Block(t.Args[1], f);
                    foreach (var o in t.Opts)
                    {
                        if (o.Kind != 0x50) continue; if (o.Raw[0] == 'e') { if (o.Args.Count > 0) Block(o.Args[^1], f); return; }
                        c = Value(o.Args[0], f); if (Yes(c) || !c.Known) { Block(o.Args[^1], f); if (c.Known && !all) return; all |= !c.Known; }
                    }
                    return;
                }
            case Gcl.Switch:
                {
                    if (t.Args.Count == 0) return; var c = Value(t.Args[0], f); var keys = t.Opts.Where(o => o.Kind == 0x50 && o.Raw[0] == 'c' && o.Args.Count > 1).Select(o => (V: Value(o.Args[0], f), B: o.Args[^1])).ToList();
                    if (Reads(t.Args[0], f) is { } k) foreach (var (v, _) in keys) if (v.Known) Note(k, v.N);
                    if (!c.Known) { foreach (var (_, b) in keys) Block(b, f); return; }
                    foreach (var (v, b) in keys) if (v.Known && v.N == c.N) { Block(b, f); return; }
                    if (t.Opts.FirstOrDefault(o => o.Kind == 0x50 && o.Raw[0] == 'd') is { } d && d.Args.Count > 0) Block(d.Args[^1], f); else if (c.N == 0 && keys.Count > 1 && keys[0].V.N >= 10 && Reads(t.Args[0], f) != null) Block(keys[keys.Count / 2].B, f); return; // the difficulty: 20, 30 or 50, never 0
                }
            case Gcl.Return: _last = Values(t.Args, f) is { Count: > 0 } rv ? rv[0] : Val.Zero; _return = true; return;
            case Print: return;
        }
        var r = new Ran { Statement = t, Cmd = t.Cmd, Path = [.. _path], Event = _event > 0 }; r.Args = Values(t.Args, f); if (t.Cmd is Command or Chara && r.Args.Count > 0 && r.Args[0].Kind == Val.Kinds.Name) r.Class = r.Args[0].Name;
        if (t.Cmd == CallCmd) { if (r.Args.Count > 0 && r.Args[0].Kind == Val.Kinds.Proc) { _path.Add(new(t, r.Args, _home, f.Args)); Call(r.Args[0].N, r.Args.Skip(1).ToList()); _path.RemoveAt(_path.Count - 1); } return; }
        var body = t.Opt('e')?.Args.Find(x => x.Kind == 0x80);
        if (r.Class == Foreach && t.Cmd == Command)
        {
            int a = N(t, 'a', f, 1), n = N(t, 'r', f, 0); var d = t.Opt('d') is { } x ? Values(x.Args, f) : []; if (body == null) return;
            for (int i = 0; i < n && a > 0 && (i + 1) * a <= d.Count; i++) { var g = new Frame(d.GetRange(i * a, a)); f.Local.CopyTo(g.Local, 0); _path.Add(new(t, g.Args, _home, f.Args)); Block(body, g); _path.RemoveAt(_path.Count - 1); g.Local.CopyTo(f.Local, 0); }
            return;
        }
        if (r.Class == While && t.Cmd == Command)
        {
            var c = t.Opt('w') ?? t.Opt('c'); body ??= t.Opts.SelectMany(o => o.Args).FirstOrDefault(x => x.Kind == 0x80); if (body == null) return; var cond = c?.Args.FirstOrDefault() ?? (t.Args.Count > 1 ? t.Args[1] : null);
            for (int i = 0; i < 300 && !_return; i++) { if (cond != null && !Yes(Value(cond, f))) return; Block(body, f); if (cond == null) return; }
            return;
        }
        if (t.Cmd == Command && r.Args.Count > 1)
        {
            if (r.Class == Dice && r.Args[1].N > 0) { _last = Val.Int(_dice++ % r.Args[1].N); return; }
            if (r.Class is PlacePos or PlaceTurn) Places.Add(r.Args[1].Name);
            if (r.Class == PlacePos && (t.Args.Count > 1 && t.Args[1].Kind is >= 0x20 and < 0x30 ? 4 : 2) is var to && t.Args.Count > to && Address(t.Args, to, f) is { } at) { for (int i = 0; i < 3; i++) _mem[at + i] = new() { Kind = Val.Kinds.Place, N = (int)(r.Args[1].Name | (uint)i << 24) }; _last = Val.Zero; All.Add(r); return; }
            if (r.Class == PlaceTurn) { _last = new() { Kind = Val.Kinds.Place, N = (int)(r.Args[1].Name | 3u << 24) }; return; }
        }
        _last = Val.Zero; bool acts = t.Cmd is Trap or Zone || r.Class == Delay;
        foreach (var o in t.Opts)
        {
            if (o.Kind != 0x50) continue; if (o.Args.Count > 0 && o.Args[^1].Kind == 0x80 && (acts || t.Cmd == Chara)) { r.Opts.Add(((char)o.Raw[0], Values(o.Args.GetRange(0, o.Args.Count - 1), f))); continue; }
            var v = Values(o.Args, f); r.Opts.Add(((char)o.Raw[0], v)); foreach (var x in v) if (x.Kind == Val.Kinds.Proc) Later(x.N);
        }
        foreach (var x in r.Args) if (x.Kind == Val.Kinds.Proc) Later(x.N);
        All.Add(r); if (r.Class == 0x6539FC && t.Cmd == Chara) Calls[r] = [.. _recent.AsEnumerable().Reverse().Take(12)];
        if (t.Cmd is Chara || acts)
            foreach (var o in t.Opts) if (o.Kind == 0x50 && o.Args.Count > 0 && o.Args[^1].Kind == 0x80 && _event < 3)
                {
                    var keep = _mem; _mem = new(_mem); _event++; List<Val> a = [default, default, default, default, default, default, default]; if (t.Cmd is Trap or Zone && r.Opt('A') is { } extra) a.AddRange(extra);
                    var g = r.Class == Delay ? f : new Frame(a); if (g != f) f.Local.CopyTo(g.Local, 0); _path.Add(new(t, g.Args, _home, f.Args)); Block(o.Args[^1], g); _path.RemoveAt(_path.Count - 1); _event--; _mem = keep; _return = false;
                }
    }

    void Later(int proc) { if (!_done.Contains(proc) && !_later.Contains(proc)) _later.Add(proc); }
    int N(Tok t, char c, Frame f, int or) => t.Opt(c)?.Args is { Count: > 0 } a && Values(a, f) is [{ Known: true } v, ..] ? v.N : or;
    static bool Yes(Val v) => v.Known && v.N != 0;

    List<Val> Values(List<Tok> l, Frame f)
    {
        var o = new List<Val>(l.Count);
        for (int i = 0; i < l.Count; i++)
        {
            var t = l[i]; if (t.Kind == 0) continue;
            if (t.Kind is >= 0x20 and < 0x30 && i + 2 < l.Count) { o.Add(Get(Address(l, i, f) ?? 0)); i += 2; } else o.Add(Value(t, f));
        }
        return o;
    }
    long? Address(List<Tok> l, int i, Frame f)
    {
        var t = l[i]; if (t.Kind is >= 0x10 and < 0x20) return Key(t.Raw); if (t.Kind is not (>= 0x20 and < 0x30) || i + 2 >= l.Count) return null;
        var n = Value(l[i + 2], f); return n.Known ? Key(t.Raw, n.N) : null;
    }

    Val Value(Tok t, Frame f)
    {
        switch (t.Kind)
        {
            case 0x30: return Expr(t, f);
            case 0x80: { var r = _return; Block(t, f); _return = r; return _last; }
            case 6: return new() { Kind = Val.Kinds.Name, N = (int)t.Hash, Src = t, Depth = _path.Count };
            case 0xD: return new() { Kind = Val.Kinds.Name, N = (int)(t.Hash | (uint)t.Raw[4] << 24), Src = t, Depth = _path.Count };
            case 8: return new() { Kind = Val.Kinds.Proc, N = t.Raw[1] | t.Raw[2] << 8 };
            case 7: return new() { Kind = Val.Kinds.Text, Text = Gcl.WriteValue(t).Trim('"') };
            case 0xE: return new() { Kind = Val.Kinds.Text, Text = "#" + (t.Raw[1] | t.Raw[2] << 8) };
            case >= 0x10 and < 0x20: return Get(Key(t.Raw));
            case 0x40: return _last;
            case > 0x40 and < 0x4F: { int i = (t.Kind & 15) - 1; return i < f.Args.Count ? f.Args[i] : default; }
            case >= 0x90 and < 0xA0: return f.Local[t.Kind & 15];
        }
        return t.Num is { } n ? new() { Kind = Val.Kinds.Number, N = n, Src = t, Factor = 1, Depth = _path.Count } : default;
    }

    long? Reads(Tok t, Frame f)
    {
        var l = t.Kind == 0x30 ? Gcx.Decode(t.Raw) : [t]; if (l.Count == 0 || l[0].Kind is not (>= 0x10 and < 0x30) || l.Count > 4) return null; return Address(l, 0, f) is { } k && Lasting(k) ? k : null;
    }
    void Note(long k, int v) { if (k < 0 || !Lasting(k) || Cases.Count > 200) return; if (!Cases.TryGetValue(k, out var s)) Cases[k] = s = []; s.Add(v); }

    readonly Dictionary<Tok, List<Tok>> _parsed = [];
    /// <summary>The literals of expressions stand in the raw bytes; they are parsed once and written back by <see cref="Store"/>.</summary>
    Val Expr(Tok t, Frame f)
    {
        if (!_parsed.TryGetValue(t, out var l)) { try { l = Gcx.Decode(t.Raw); } catch (Exception e) when (e is FormatException or IndexOutOfRangeException or ArgumentException) { l = []; } _parsed[t] = l; }
        var st = new Stack<(Val V, long? At)>();
        for (int i = 0; i < l.Count; i++)
        {
            var x = l[i]; if (x.Kind == 0xA0) break;
            if (x.Kind is > 0xA0 and < 0xC0)
            {
                if (st.Count < 2) return default; var b = st.Pop(); var a = st.Pop(); int op = x.Kind - 0xA0;
                if (op == 22) { if (a.At is { } k) { if (k < 0) f.Local[-k - 1] = b.V; else { _mem[k] = b.V; if (b.V.Known && Lasting(k)) _wrote[k] = b.V; } } st.Push(b); continue; }
                if (op == 23) { st.Push(b); continue; }
                if (op is >= 11 and <= 16) { if (a.At is { } k && b.V.Known) Note(k, b.V.N); else if (b.At is { } m && a.V.Known) Note(m, a.V.N); }
                st.Push((Work(op, a.V, b.V), null)); continue;
            }
            if (x.Kind is >= 0x20 and < 0x30 && i + 2 < l.Count) { var k = Address(l, i, f); st.Push((k is { } q ? Get(q) : default, k)); i += 2; }
            else st.Push((Value(x, f), x.Kind is >= 0x10 and < 0x20 ? Key(x.Raw) : x.Kind is >= 0x90 and < 0xA0 ? -(x.Kind & 15) - 1 : null));
        }
        return st.Count > 0 ? st.Pop().V : default;
    }
    /// <summary>Writes changed literals back into the expressions they stand in.</summary>
    public void Store() { foreach (var (t, l) in _parsed) if (l.Count > 0) t.Raw = Gcx.EncodeAll(l); }

    static Val Work(int op, Val a, Val b)
    {
        if (op == 21) { if (a.Known && a.N == 0 || b.Known && b.N == 0) return Val.Zero; } else if (op == 20 && (Yes(a) || Yes(b))) return Val.Int(1);
        if (!a.Known || !b.Known || a.Kind is Val.Kinds.Text || b.Kind is Val.Kinds.Text) return default;
        if (a.Kind == Val.Kinds.Place || b.Kind == Val.Kinds.Place) return op is 4 or 5 ? (a.Kind == Val.Kinds.Place ? a : b) : default;
        int x = a.N, y = b.N; int r = op switch
        {
            1 => -y, 2 => y == 0 ? 1 : 0, 3 => ~y, 4 => x + y, 5 => x - y, 6 => x * y, 7 => y == 0 ? 0 : (int)((long)x / y), 8 => y == 0 ? 0 : (int)((long)x % y), 9 => x << y, 10 => x >> y,
            11 => x == y ? 1 : 0, 12 => x != y ? 1 : 0, 13 => x < y ? 1 : 0, 14 => x <= y ? 1 : 0, 15 => x > y ? 1 : 0, 16 => x >= y ? 1 : 0, 17 => x | y, 18 => x & y, 19 => x ^ y, 20 => x != 0 || y != 0 ? 1 : 0, 21 => x != 0 && y != 0 ? 1 : 0, _ => 0,
        };
        var v = new Val { Kind = a.Kind == Val.Kinds.Name && op is 17 or 18 ? Val.Kinds.Name : Val.Kinds.Number, N = r }; if (op is not (1 or 4 or 5 or 6 or 7)) return v;
        bool left = op != 1 && a.Src != null && a.Factor != 0 && (b.Src == null || b.Factor == 0 || a.Depth <= b.Depth); var s = left ? a : b; if (s.Src == null) return v;
        double k = op switch { 1 => -1, 4 => 1, 5 => left ? 1 : -1, 6 => left ? y : x, 7 => left && y != 0 ? 1.0 / y : 0, _ => 0 }; return v with { Src = s.Src, Factor = s.Factor * k, Depth = s.Depth };
    }
}
