// SPDX-License-Identifier: GPL-2.0-or-later
using System.Globalization;
using System.Text;

namespace Raxa.Core.Formats;

/// <summary>One token of a compiled script. Kind = tag: 0x30 expression, 0x50 option, 0x60 command, 0x70 call, 0x80 block, else a value.</summary>
public sealed class Tok
{
    public int Kind, Off = -1;
    public byte[] Raw = [];
    public List<Tok> Args = [];      // command: its values; others: their contents
    public List<Tok> Opts = [];      // command only

    public uint Hash => Raw.Length >= 4 ? (uint)(Raw[1] | Raw[2] << 8 | Raw[3] << 16) : 0;
    public uint Cmd => Kind == 0x60 ? (uint)(Raw[0] | Raw[1] << 8 | Raw[2] << 16) : 0;
    public int Call => Kind == 0x70 ? Raw[0] | Raw[1] << 8 : -1;
    /// <summary>Class of a "command" statement (082bc9{hCLASS ...).</summary>
    public uint Class => Kind == 0x60 && Cmd == Gcx.Command && Args.Count > 0 && Args[0].Kind == 6 ? Args[0].Hash : 0;

    public bool Is(uint cmd, uint kind) => Kind == 0x60 && Cmd == cmd && Args.Count > 0 && Args[0].Kind == 6 && Args[0].Hash == kind;

    public int? Num
    {
        get
        {
            if (Raw.Length == 0) return null;
            if (Kind >= 0xC0) return (Raw[0] & 0x3F) - 1;
            return Kind switch { 1 => (short)(Raw[1] | Raw[2] << 8), 2 or 3 or 4 => Raw[1], 9 or 0xA or 0xD => BitConverter.ToInt32(Raw, 1), _ => null };
        }
    }

    public static Tok Int(int v)
    {
        byte[] r = v is >= -1 and <= 62 ? [(byte)(0xC1 + v)] : v is >= 63 and <= 255 ? [2, (byte)v] : v is >= -32768 and <= 32767 ? [1, (byte)v, (byte)(v >> 8)] : [9, (byte)v, (byte)(v >> 8), (byte)(v >> 16), (byte)(v >> 24)];
        return new() { Kind = r[0], Raw = r };
    }
    public static Tok Str(uint h) => new() { Kind = 6, Raw = [6, (byte)h, (byte)(h >> 8), (byte)(h >> 16)] };
    public static Tok End => new() { Kind = 0, Raw = [0] };
    public static Tok Option(char c, params IEnumerable<Tok> v) => new() { Kind = 0x50, Raw = [(byte)c], Args = [.. v] };
    public static Tok Option(char c, params int[] v) => Option(c, v.Select(Int));
    public Tok? Opt(char c) => Opts.FirstOrDefault(o => o.Kind == 0x50 && o.Raw[0] == c);
    public void SetOpt(char c, params int[] v) { int i = Opts.FindIndex(o => o.Kind == 0x50 && o.Raw[0] == c); var t = Option(c, v); if (i >= 0) Opts[i] = t; else Opts.Insert(Math.Max(0, Opts.Count - 1), t); }
    public Tok Clone() => new() { Kind = Kind, Off = Off, Raw = [.. Raw], Args = Args.ConvertAll(a => a.Clone()), Opts = Opts.ConvertAll(a => a.Clone()) };
}

/// <summary>Compiled stage script (scenerio.gcx): read, edit, write back. An unchanged script comes out byte for byte the same.</summary>
public sealed class Gcx
{
    public const uint Command = 0x082BC9;
    readonly byte[] _d; readonly int _script, _hbase, _strData, _strTab, _res; readonly List<uint> _procs = [];
    readonly byte[] _tail; readonly int _mainAt;
    public readonly int ScriptLen;
    /// <summary>The end of the script is of a kind this reader does not know: it is never written.</summary>
    public readonly bool ReadOnly;
    public readonly List<Tok> Body, Main;
    public int Procs => _procs.Count;
    public readonly int[] StringOffs;

    public Gcx(byte[] d)
    {
        _d = d; var r = new Bin(d); int o = 4;
        while (r.U32(o) != uint.MaxValue) { _procs.Add(r.U32(o)); o += 4; if (_procs.Count > 20000) throw new FormatException("not a GCX script"); }
        _hbase = o + 4; _script = _hbase + r.I32(_hbase); _strTab = _hbase + r.I32(_hbase + 4); _strData = _hbase + r.I32(_hbase + 8); _res = _hbase + r.I32(_hbase + 12); ScriptLen = r.I32(_script);
        StringOffs = Enumerable.Range(0, Math.Max(0, (_strData - _strTab) / 4)).Select(k => r.I32(_strTab + 4 * k)).ToArray();
        Body = Seq(_script + 4, _script + 4 + ScriptLen); o = _script + 4 + ScriptLen; Main = []; _mainAt = o; try { o += 4; Main.Add(One(d, ref o)); if (Main[0].Kind != 0x80) throw new FormatException("no first block"); } catch (Exception e) when (e is FormatException or IndexOutOfRangeException or ArgumentException) { Main = []; ReadOnly = true; } _tail = d[Math.Min(o, d.Length)..];
    }

    public int ProcStart(int k) => _script + 4 + (int)(_procs[k] & 0xFFFFFF);
    /// <summary>Number (from 1) of the procedure that starts at this token, 0 when none does.</summary>
    public int ProcOf(Tok t) { for (int k = 0; k < _procs.Count; k++) if (ProcStart(k) == t.Off) return k + 1; return 0; }

    /// <summary>String k as a list of name hashes (the spawn name lists), empty when it is none.</summary>
    public uint[] Names(int k)
    {
        int o = StringOffs[k]; if (o < 0) return [];
        int a = _strData + o, b = _res; foreach (var x in StringOffs) if (x >= 0 && _strData + x > a) b = Math.Min(b, _strData + x);
        int n = (b - a) / 4; if (n < 1 || (b - a) % 4 != 0) return []; var v = new uint[n];
        for (int i = 0; i < n; i++) { v[i] = BitConverter.ToUInt32(_d, a + 4 * i); if (v[i] > 0xFFFFFF) return []; }
        return v;
    }

    static readonly Dictionary<int, int> Fixed = new() { [1] = 2, [2] = 1, [3] = 1, [4] = 1, [5] = 0, [6] = 3, [8] = 2, [9] = 4, [0xA] = 4, [0xD] = 4, [0xE] = 2 };

    List<Tok> Seq(int o, int end) => Seq(_d, o, end);
    static List<Tok> Seq(byte[] d, int o, int end)
    {
        var l = new List<Tok>();
        while (o < end) { l.Add(One(d, ref o)); }
        if (o != end) throw new FormatException($"script overruns at 0x{o:X}");
        return l;
    }

    static Tok One(byte[] d, ref int o)
    {
        int b = d[o], hi = b & 0xF0; var t = new Tok { Kind = b, Off = o };
        byte[] Take(int n, ref int p) { var x = d[p..(p + n)]; p += n; return x; }
        if (b >= 0x90) { t.Raw = Take(1, ref o); return t; }
        if (hi == 0) { t.Raw = Take(b == 7 ? 2 + d[o + 1] : 1 + Fixed.GetValueOrDefault(b), ref o); return t; }
        if (hi is 0x10 or 0x20) { t.Raw = Take(4, ref o); return t; }
        if (hi == 0x40) { t.Raw = Take((b & 15) == 15 ? 2 : 1, ref o); return t; }
        int c = b & 15, n = c, h = 1;
        if (c == 13) { n = d[o + 1]; h = 2; } else if (c == 14) { n = d[o + 1] | d[o + 2] << 8; h = 3; } else if (c == 15) { n = d[o + 1] | d[o + 2] << 8 | d[o + 3] << 16; h = 4; }
        int s = o + h, e = s + n; t.Kind = hi;
        switch (hi)
        {
            case 0x30: t.Raw = d[s..e]; break;
            case 0x50: t.Raw = [d[s]]; t.Args = Seq(d, s + 1, e); break;
            case 0x60:
                int a = s + 3, az = d[a], ah = 1; if ((az & 0x80) != 0) { az = (az & 0x7F) << 8 | d[a + 1]; ah = 2; }
                t.Raw = d[s..(s + 3)]; t.Args = Seq(d, a + ah, a + ah + az); t.Opts = Seq(d, a + ah + az, e); break;
            case 0x70: t.Raw = d[s..(s + 2)]; t.Args = Seq(d, s + 2, e); break;
            case 0x80: t.Args = Seq(d, s, e); break;
            default: throw new FormatException($"script tag {b:X2} at 0x{o:X}");
        }
        o = e; return t;
    }

    static void Size(Buf w, int tag, int n)
    {
        if (n <= 12) w.U8(tag | n); else if (n <= 0xFF) w.U8(tag | 13).U8(n); else if (n <= 0xFFFF) w.U8(tag | 14).U16(n); else w.U8(tag | 15).U16(n & 0xFFFF).U8(n >> 16);
    }

    static byte[] Enc(IEnumerable<Tok> l) { var w = new Buf(); foreach (var t in l) Enc(w, t); return w.ToArray(); }
    static void Enc(Buf w, Tok t)
    {
        if (t.Kind is not (0x30 or 0x50 or 0x60 or 0x70 or 0x80)) { w.Add(t.Raw); return; }
        var p = new Buf(); p.Add(t.Raw); var a = Enc(t.Args);
        if (t.Kind == 0x60) { if (a.Length < 0x80) p.U8(a.Length); else p.U8(0x80 | a.Length >> 8).U8(a.Length); p.Add(a).Add(Enc(t.Opts)); } else p.Add(a);
        Size(w, t.Kind, p.Length); w.Add(p.Span);
    }

    readonly List<Tok> _added = [];
    /// <summary>New procedure at the end of the table; returns its number.</summary>
    public int AddProc(Tok block) { _added.Add(block); return _procs.Count + _added.Count; }
    /// <summary>Takes the last procedure away when nothing but it stands at the end of the script.</summary>
    public bool DropLastProc(Func<Tok, bool> isIt) { if (_procs.Count == 0 || Body.Count == 0 || !isIt(Body[^1]) || Body[^1].Off != ProcStart(_procs.Count - 1)) return false; Body.RemoveAt(Body.Count - 1); _procs.RemoveAt(_procs.Count - 1); return true; }

    public byte[] Write()
    {
        if (ReadOnly) return [.. _d];
        var parts = Body.Select(t => Enc([t])).ToList(); var start = new Dictionary<int, int>(); int pos = 0;
        for (int i = 0; i < Body.Count; i++) { if (Body[i].Off >= 0) start[Body[i].Off - _script - 4] = pos; pos += parts[i].Length; }
        var w = new Buf(); w.Add(_d.AsSpan(0, 4));
        for (int k = 0; k < _procs.Count; k++)
        {
            int old = (int)(_procs[k] & 0xFFFFFF);
            if (start.TryGetValue(old, out var n)) w.U32(_procs[k] & 0xFF000000 | (uint)n);
            else if (pos != ScriptLen) throw new InvalidOperationException($"procedure {k + 1} does not start at a statement"); else w.U32(_procs[k]);
        }
        foreach (var a in _added) { w.I32(pos); var b = Enc([a]); parts.Add(b); pos += b.Length; }
        w.U32(uint.MaxValue).Add(_d.AsSpan(_hbase, _script - _hbase));
        w.I32(pos); foreach (var p in parts) w.Add(p);
        // a length stands before the last part; the game does not look at it, so files with a wrong one are about
        var m = Enc(Main); bool same = _d.AsSpan(_mainAt + 4).StartsWith(m) && _d.Length == _mainAt + 4 + m.Length + _tail.Length; return w.I32(same ? BitConverter.ToInt32(_d, _mainAt) : m.Length + _tail.Length).Add(m).Add(_tail).ToArray();
    }

    /// <summary>Every list of statements, blocks inside options too.</summary>
    public IEnumerable<List<Tok>> Blocks()
    {
        IEnumerable<List<Tok>> Walk(List<Tok> l)
        {
            yield return l;
            foreach (var t in l) foreach (var x in t.Kind == 0x60 ? t.Args.Any(a => a.Kind is 0x70 or 0x80) ? Walk(t.Args).Concat(Walk(t.Opts)) : Walk(t.Opts) : t.Kind is 0x50 or 0x70 or 0x80 ? Walk(t.Args) : []) yield return x;
        }
        foreach (var t in Body) foreach (var x in Walk(t.Kind == 0x80 ? t.Args : [t])) yield return x;
        foreach (var x in Walk(Main)) yield return x;
    }
    public IEnumerable<Tok> Commands(uint cls) => Blocks().SelectMany(b => b).Where(t => t.Class == cls);

    // ------------------------------------------------ text form
    static string Show(Tok t) => t.Kind switch
    {
        0x60 => $"{t.Cmd:x6}{{{string.Join(' ', t.Args.Select(Show))}{(t.Opts.Count > 0 ? " | " + string.Join(' ', t.Opts.Select(Show)) : "")}}}",
        0x50 => $"-{(char)t.Raw[0]}[{string.Join(' ', t.Args.Select(Show))}]",
        0x70 => $"call{t.Call}({string.Join(' ', t.Args.Select(Show))})",
        0x80 => $"<{string.Join(' ', t.Args.Select(Show))}>",
        0x30 => "expr:" + Convert.ToHexStringLower(t.Raw),
        6 => $"h{t.Hash:x6}",
        1 or 2 or 9 => t.Num!.Value.ToString(CultureInfo.InvariantCulture) + (Tok.Int(t.Num!.Value).Kind == t.Kind ? "" : t.Kind == 1 ? "s" : t.Kind == 2 ? "b" : "l"),
        0 => ".",
        >= 0xC0 => t.Num!.Value.ToString(CultureInfo.InvariantCulture),
        _ => "x" + Convert.ToHexStringLower(t.Raw),
    };

    /// <summary>One line a statement; procedures are marked. The same text comes back through <see cref="Apply"/>.</summary>
    public string ToText()
    {
        var s = new StringBuilder();
        void Lines(List<Tok> l, string head) { s.Append(head).Append('\n'); foreach (var t in l) { if (t.Kind == 0x80) { s.Append("  {\n"); foreach (var u in t.Args) s.Append("    ").Append(Show(u)).Append('\n'); s.Append("  }\n"); } else s.Append("  ").Append(Show(t)).Append('\n'); } }
        for (int i = 0; i < Body.Count; i++) { int p = ProcOf(Body[i]); Lines([Body[i]], p > 0 ? $"proc {p}" : "part"); }
        Lines(Main, "main"); return s.ToString();
    }

    /// <summary>Puts an edited text back. The order and number of the procedures must stay.</summary>
    public void Apply(string text)
    {
        var secs = new List<List<Tok>>(); List<Tok>? cur = null, blk = null; int ln = 0;
        foreach (var raw in text.Split('\n'))
        {
            ln++; var l = raw.Trim(); if (l.Length == 0 || l.StartsWith("//")) continue;
            if (l == "part" || l == "main" || l.StartsWith("proc ")) { cur = []; secs.Add(cur); blk = null; continue; }
            if (cur == null) throw new FormatException($"line {ln}: outside a procedure");
            if (l == "{") { var b = new Tok { Kind = 0x80 }; cur.Add(b); blk = b.Args; continue; }
            if (l == "}") { blk = null; continue; }
            int p = 0; try { while (p < l.Length) { (blk ?? cur).Add(Parse(l, ref p)); Skip(l, ref p); } } catch (Exception e) when (e is FormatException or IndexOutOfRangeException or OverflowException or ArgumentException) { throw new FormatException($"line {ln}: {e.Message}"); }
        }
        if (ReadOnly) throw new FormatException("this script can only be read");
        if (secs.Count != Body.Count + 1) throw new FormatException($"{secs.Count - 1} procedures, {Body.Count} expected");
        for (int i = 0; i < Body.Count; i++) { if (secs[i].Count != 1) throw new FormatException("a procedure must be one block"); secs[i][0].Off = Body[i].Off; Body[i] = secs[i][0]; }
        Main.Clear(); Main.AddRange(secs[^1]);
    }

    /// <summary>Statements from text, one a line.</summary>
    public static List<Tok> ParseLines(string text)
    {
        var o = new List<Tok>(); int ln = 0; foreach (var raw in text.Split('\n')) { ln++; var l = raw.Trim(); if (l.Length == 0 || l.StartsWith("//")) continue; int p = 0; try { while (p < l.Length) { o.Add(Parse(l, ref p)); Skip(l, ref p); } } catch (Exception e) when (e is FormatException or IndexOutOfRangeException or OverflowException or ArgumentException) { throw new MapError("line {0} of the commands cannot be read", ln); } } return o;
    }
    public static byte[] Encode(Tok t) => Enc([t]);
    public static byte[] EncodeAll(IEnumerable<Tok> l) => Enc(l);
    public static List<Tok> Decode(byte[] d) { var l = new List<Tok>(); int o = 0; while (o < d.Length) l.Add(One(d, ref o)); foreach (var t in l) t.Off = -1; return l; }

    static void Skip(string s, ref int p) { while (p < s.Length && s[p] == ' ') p++; }
    static List<Tok> Until(string s, ref int p, params char[] end) { var l = new List<Tok>(); while (true) { Skip(s, ref p); if (p >= s.Length) throw new FormatException("a bracket is not closed"); if (end.Contains(s[p])) return l; l.Add(Parse(s, ref p)); } }

    static Tok Parse(string s, ref int p)
    {
        Skip(s, ref p); char c = s[p];
        if (c == '<') { p++; var t = new Tok { Kind = 0x80, Args = Until(s, ref p, '>') }; p++; return t; }
        if (c == '-' && p + 2 < s.Length && s[p + 2] == '[') { var t = new Tok { Kind = 0x50, Raw = [(byte)s[p + 1]] }; p += 3; t.Args = Until(s, ref p, ']'); p++; return t; }
        int q = p; while (q < s.Length && !" {}()[]<>|".Contains(s[q])) q++;
        var w = s[p..q]; p = q;
        if (p < s.Length && s[p] == '{')
        {
            uint h = uint.Parse(w, NumberStyles.HexNumber); p++; var t = new Tok { Kind = 0x60, Raw = [(byte)h, (byte)(h >> 8), (byte)(h >> 16)] };
            t.Args = Until(s, ref p, '|', '}'); if (s[p] == '|') { p++; t.Opts = Until(s, ref p, '}'); } p++; return t;
        }
        if (p < s.Length && s[p] == '(' && w.StartsWith("call")) { int n = int.Parse(w[4..]); p++; var t = new Tok { Kind = 0x70, Raw = [(byte)n, (byte)(n >> 8)], Args = Until(s, ref p, ')') }; p++; return t; }
        if (w == ".") return Tok.End;
        if (w.StartsWith("expr:")) return new() { Kind = 0x30, Raw = Convert.FromHexString(w[5..]) };
        if (w[0] == 'h') return Tok.Str(uint.Parse(w[1..], NumberStyles.HexNumber));
        if (w[0] == 'x') { var r = Convert.FromHexString(w[1..]); return new() { Kind = r[0], Raw = r }; }
        char f = w[^1]; if (f is 's' or 'b' or 'l')
        { int v = int.Parse(w[..^1], CultureInfo.InvariantCulture); byte[] r = f == 's' ? [1, (byte)v, (byte)(v >> 8)] : f == 'b' ? [2, (byte)v] : [9, (byte)v, (byte)(v >> 8), (byte)(v >> 16), (byte)(v >> 24)]; return new() { Kind = r[0], Raw = r }; }
        return Tok.Int(int.Parse(w, CultureInfo.InvariantCulture));
    }
}
