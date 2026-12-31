// SPDX-License-Identifier: GPL-2.0-or-later
using System.Globalization;
using System.Text;

namespace Raxa.Core.Formats;

/// <summary>Readable form of a compiled stage script and the way back. docs/SCRIPT.md describes the language.</summary>
public static class Gcl
{
    public const uint If = 0x000D86, Switch = 0xA65DB5, Return = 0x8BE398;

    /// <summary>Statement words. The game keeps the hash only; each word gives the hash back.</summary>
    static readonly Dictionary<uint, string> Words = "command if switch return chara call load print mesg trap foreach".Split(' ').ToDictionary(Hash.Str24);
    static readonly Dictionary<string, uint> Hashes = Words.ToDictionary(x => x.Value, x => x.Key);

    static readonly string[] Ops = ["", "neg", "!", "~", "+", "-", "*", "/", "%", "<<", ">>", "==", "!=", "<", "<=", ">", ">=", "|", "&", "^", "||", "&&", "=", ","];
    static readonly string[] Types = ["t0", "short", "byte", "char", "bit", "t5", "name", "text", "proc", "int", "sym", "tb", "tc", "ref", "te", "tf"];
    static readonly string[] Regions = ["game", "stage", "r2", "r3", "r4", "r5", "r6", "r7", "save", "r9", "ra", "rb", "rc", "rd", "re", "rf"];
    static readonly Encoding Jp;
    static Gcl() { Encoding.RegisterProvider(CodePagesEncodingProvider.Instance); Jp = Encoding.GetEncoding(51932, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback); }

    // ------------------------------------------------ tokens to text
    /// <summary>The whole script. Notes gives a remark for a statement, or null.</summary>
    public static string Write(Gcx g, Func<Tok, string?>? notes = null)
    {
        var w = new Writer(notes);
        for (int i = 0; i < g.Body.Count; i++) { int p = g.ProcOf(g.Body[i]); w.Section(p > 0 ? "proc " + p : "part", [g.Body[i]]); }
        w.Section("main", g.Main); return w.ToString();
    }
    public static string Write(IEnumerable<Tok> statements, Func<Tok, string?>? notes = null) { var w = new Writer(notes); foreach (var t in statements) w.Statement(t); return w.ToString(); }
    public static string WriteValue(Tok t) { var w = new Writer(null); w.Value(t); return w.ToString(); }

    sealed class Writer(Func<Tok, string?>? notes)
    {
        readonly StringBuilder _s = new(); int _in;
        public override string ToString() => _s.ToString();
        void Tab() => _s.Append(' ', 4 * _in);

        public void Section(string head, List<Tok> l) { _s.Append(head); Values(l); _s.Append("\n\n"); }

        void Block(Tok t)
        {
            bool end = t.Args.Count > 0 && t.Args[^1].Kind == 0; _s.Append(end ? "{\n" : "{!\n"); _in++;
            for (int i = 0; i < t.Args.Count - (end ? 1 : 0); i++) Statement(t.Args[i]);
            _in--; Tab(); _s.Append('}');
        }

        public void Statement(Tok t)
        {
            Tab(); int at = _s.Length; Body(t); var n = notes?.Invoke(t);
            if (n != null) { int nl = _s.ToString(at, _s.Length - at).IndexOf('\n'); _s.Insert(nl < 0 ? _s.Length : at + nl, "    // " + n); }
            _s.Append('\n');
        }

        void Body(Tok t)
        {
            if (t.Kind == 0x30) { var e = Tree(t.Raw); if (e != null && Sets(e)) Set(e); else Value(t); return; }
            if (t.Kind == 0x60 && Ends(t.Opts))
            {
                var o = t.Opts; int n = o.Count - 1;
                if (t.Cmd == If && t.Args is [{ Kind: not 0x80 }, { Kind: 0x80 }] && Branches(o, n))
                {
                    _s.Append("if "); Value(t.Args[0]); _s.Append(' '); Block(t.Args[1]);
                    for (int i = 0; i < n; i++) if (o[i].Raw[0] == 'i') { _s.Append(" elseif "); Value(o[i].Args[0]); _s.Append(' '); Block(o[i].Args[1]); } else { _s.Append(" else "); Block(o[i].Args[0]); }
                    return;
                }
                if (t.Cmd == Switch && t.Args.Count == 1 && n > 0 && o.Take(n).All(x => x.Kind == 0x50 && (x.Raw[0] == 'c' && x.Args is [_, { Kind: 0x80 }] || x.Raw[0] == 'd' && x.Args is [{ Kind: 0x80 }])))
                {
                    _s.Append("switch"); Values(t.Args); _s.Append(" {\n"); _in++;
                    for (int i = 0; i < n; i++) { Tab(); if (o[i].Raw[0] == 'c') { _s.Append("case"); Values(o[i].Args); } else { _s.Append("default "); Block(o[i].Args[0]); } _s.Append('\n'); }
                    _in--; Tab(); _s.Append('}'); return;
                }
                _s.Append(Words.GetValueOrDefault(t.Cmd) ?? $"cmd_{t.Cmd:x6}"); Values(t.Args);
                for (int i = 0; i < n; i++) if (o[i].Kind == 0x50) { _s.Append(" -").Append((char)o[i].Raw[0]); Values(o[i].Args); } else { _s.Append(" :"); Values([o[i]]); }
                return;
            }
            if (t.Kind == 0x70 && Ends(t.Args)) { _s.Append("proc_").Append(t.Call); Values(t.Args.GetRange(0, t.Args.Count - 1)); return; }
            _s.Append("raw "); _s.Append(Convert.ToHexStringLower(Gcx.Encode(t)));
        }
        static bool Sets(Expr e) => e.Op == 22 || e.Op == 23 && Sets(e.Left!) && e.Right!.Op == 22;
        void Set(Expr e) { if (e.Op == 23) { Set(e.Left!); _s.Append(", "); e = e.Right!; } Node(e.Left!); _s.Append(" = "); Node(e.Right!); }
        static bool Ends(List<Tok> l) => l.Count > 0 && l[^1].Kind == 0 && !l.Take(l.Count - 1).Any(x => x.Kind == 0) && l.TrueForAll(x => x.Kind != 0x50 || Letter(x.Raw[0]));
        static bool Letter(byte b) => b is >= (byte)'a' and <= (byte)'z' or >= (byte)'A' and <= (byte)'Z';
        static bool Branches(List<Tok> o, int n)
        {
            for (int i = 0; i < n; i++) if (o[i].Kind != 0x50 || !(o[i].Raw[0] == 'i' && o[i].Args is [{ Kind: not 0x80 }, { Kind: 0x80 }] || o[i].Raw[0] == 'e' && i == n - 1 && o[i].Args is [{ Kind: 0x80 }])) return false;
            return true;
        }

        void Values(List<Tok> l) { for (int i = 0; i < l.Count; i++) { _s.Append(' '); Value(l, ref i); } }
        void Value(List<Tok> l, ref int i)
        {
            var t = l[i]; if (t.Kind is >= 0x20 and < 0x30 && i + 2 < l.Count && l[i + 1].Kind != 0 && l[i + 2].Kind != 0) { _s.Append(Var(t.Raw)).Append('['); i++; Value(l, ref i); _s.Append(", "); i++; Value(l, ref i); _s.Append(']'); }
            else Value(t);
        }
        public void Value(Tok t)
        {
            if (t.Kind == 0x80) { Block(t); return; }
            if (t.Kind == 0x30) { var e = Tree(t.Raw); if (e == null) _s.Append("expr:").Append(Convert.ToHexStringLower(t.Raw)); else { _s.Append('('); Node(e, true); _s.Append(')'); } return; }
            _s.Append(Simple(t));
        }

        sealed record Expr(int Op, Expr? Left, Expr? Right, List<Tok>? Leaf);
        void Node(Expr e, bool top = false)
        {
            if (e.Leaf != null) { int i = 0; Value(e.Leaf, ref i); return; }
            if (!top) _s.Append('('); if (e.Right == null) { _s.Append(Ops[e.Op]).Append(e.Op == 1 ? " " : ""); Node(e.Left!); } else { Node(e.Left!); _s.Append(' ').Append(Ops[e.Op]).Append(' '); Node(e.Right); } if (!top) _s.Append(')');
        }
        static Expr? Tree(byte[] raw)
        {
            List<Tok> l; try { l = Gcx.Decode(raw); } catch (Exception e) when (e is FormatException or IndexOutOfRangeException or ArgumentException) { return null; }
            if (l.Count < 2 || l[^1].Kind != 0xA0 || !Gcx.EncodeAll(l).AsSpan().SequenceEqual(raw)) return null; var st = new Stack<Expr>();
            for (int i = 0; i < l.Count - 1; i++)
            {
                var t = l[i]; if (t.Kind is > 0xA0 and < 0xC0)
                {
                    int op = t.Kind - 0xA0; if (op >= Ops.Length || st.Count < 2) return null; var b = st.Pop(); var a = st.Pop(); if (op > 3) st.Push(new(op, a, b, null)); else if (a.Leaf is [{ Kind: 0xC1 }]) st.Push(new(op, b, null, null)); else return null;
                }
                else if (t.Kind is 0xA0 or 0 or 0x30 or 0x50 or 0x60 or 0x70) return null;
                else if (t.Kind is >= 0x20 and < 0x30) { if (i + 2 >= l.Count - 1) return null; st.Push(new(0, null, null, l.GetRange(i, 3))); i += 2; }
                else st.Push(new(0, null, null, [t]));
            }
            return st.Count == 1 ? st.Pop() : null;
        }
    }

    static string Var(byte[] r) { int v = r[1] << 16 | r[2] << 8 | r[3]; int bit = v >> 16 & 15; return $"${Regions[v >> 20]}_{v & 0xFFFF:x3}_{Types[r[0] & 15]}{(bit > 0 ? bit.ToString(CultureInfo.InvariantCulture) : "")}"; }

    static string Simple(Tok t)
    {
        string Hex() => "x" + Convert.ToHexStringLower(t.Raw);
        switch (t.Kind)
        {
            case 6: return Names.Of(t.Hash) is { } n ? $"'{n}'" : $"h{t.Hash:x6}";
            case 0xD: return $"h{t.Hash:x6}:{t.Raw[4]}";
            case 8: return "@" + (t.Raw[1] | t.Raw[2] << 8);
            case 0xE: return "text:" + (t.Raw[1] | t.Raw[2] << 8);
            case 7: return Quoted(t.Raw) ?? Hex();
            case 1 or 2 or 9: { int v = t.Num!.Value; return v.ToString(CultureInfo.InvariantCulture) + (Tok.Int(v).Kind == t.Kind ? "" : t.Kind == 1 ? "s" : t.Kind == 2 ? "b" : "l"); }
            case >= 0xC0: return t.Num!.Value.ToString(CultureInfo.InvariantCulture);
            case >= 0x10 and < 0x20: return Var(t.Raw);
            case 0x4F: return "$$" + t.Raw[1];
            case >= 0x40 and < 0x4F: return "$" + (t.Kind & 15);
            case >= 0x90 and < 0xA0: return "%" + (t.Kind & 15);
            default: return Hex();
        }
    }
    static string? Quoted(byte[] r)
    {
        if (r.Length < 3 || r[^1] != 0 || r[1] != r.Length - 2 || r.AsSpan(2, r.Length - 3).Contains((byte)0)) return null;
        try
        {
            var s = Jp.GetString(r, 2, r.Length - 3); if (!Jp.GetBytes(s).AsSpan().SequenceEqual(r.AsSpan(2, r.Length - 3)) || s.Any(c => c < ' ' && c is not ('\n' or '\t'))) return null;
            return "\"" + s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n").Replace("\t", "\\t") + "\"";
        }
        catch (ArgumentException) { return null; }
    }

    // ------------------------------------------------ text to tokens
    /// <summary>Puts an edited text back into the script. The procedures keep their number; new ones may follow the last.</summary>
    public static void Apply(Gcx g, string text)
    {
        if (g.ReadOnly) throw new MapError("this script can only be read"); var r = new Reader(text); var secs = r.Sections();
        if (secs.Count == 0 || secs[^1].Head != "main") throw new MapError("the part 'main' is missing");
        if (secs.Count != g.Body.Count + 1) throw new MapError("{0} procedures, {1} expected", secs.Count - 1, g.Body.Count);
        for (int i = 0; i < g.Body.Count; i++) { if (secs[i].Body is not [{ Kind: 0x80 }]) throw new MapError("line {0}: a procedure is one block in { }", secs[i].Line); secs[i].Body[0].Off = g.Body[i].Off; }
        for (int i = 0; i < g.Body.Count; i++) g.Body[i] = secs[i].Body[0];
        g.Main.Clear(); g.Main.AddRange(secs[^1].Body);
    }
    /// <summary>Statements without a section around them.</summary>
    public static List<Tok> Parse(string text) => new Reader(text).Statements();

    sealed class Reader(string s)
    {
        int _p, _line = 1;
        MapError Bad(string what, params object[] a) => new("line {0}: {1}", _line, Tr.T(what, a));

        void Skip(bool lines)
        {
            while (_p < s.Length)
            {
                char c = s[_p];
                if (c == '/' && _p + 1 < s.Length && s[_p + 1] == '/') { while (_p < s.Length && s[_p] != '\n') _p++; continue; }
                if (c == '\n') { if (!lines) return; _line++; _p++; continue; }
                if (c == ';' && lines || c is ' ' or '\t' or '\r') { _p++; continue; }
                return;
            }
        }
        char Peek => _p < s.Length ? s[_p] : '\0';
        bool AtEnd { get { Skip(false); return Peek is '\0' or '\n' or ';' or '}'; } }
        static bool InWord(char c) => char.IsAsciiLetterOrDigit(c) || c is '_' or ':';
        string Word() { int q = _p; while (_p < s.Length && InWord(s[_p])) _p++; if (q == _p) throw Bad("'{0}' is not expected here", Peek == '\0' ? "..." : Peek.ToString()); return s[q.._p]; }
        void Want(char c) { Skip(c is '{' or '}'); if (Peek != c) throw Bad("'{0}' is missing", c); _p++; }

        public List<(string Head, List<Tok> Body, int Line)> Sections()
        {
            var o = new List<(string, List<Tok>, int)>();
            while (true)
            {
                Skip(true); if (Peek == '\0') return o; int at = _line; var w = Word(); if (w is not ("proc" or "part" or "main")) throw Bad("'proc', 'part' or 'main' is expected here"); Skip(false); if (w == "proc") { Word(); Skip(false); }
                var l = new List<Tok>(); while (!AtEnd) Value(l); o.Add((w, l, at));
            }
        }
        public List<Tok> Statements() { var o = new List<Tok>(); while (true) { Skip(true); if (Peek == '\0') return o; if (Peek == '}') throw Bad("'{0}' is not expected here", "}"); o.Add(Statement()); } }

        Tok Block()
        {
            Want('{'); bool end = Peek != '!'; if (!end) _p++; var t = new Tok { Kind = 0x80 };
            while (true) { Skip(true); if (Peek == '\0') throw Bad("'{0}' is missing", "}"); if (Peek == '}') { _p++; if (end) t.Args.Add(Tok.End); return t; } t.Args.Add(Statement()); }
        }
        Tok Command(uint h) => new() { Kind = 0x60, Raw = [(byte)h, (byte)(h >> 8), (byte)(h >> 16)] };

        Tok Statement()
        {
            char c = Peek; if (c is '$' or '%' or '(')
            {
                var l = new List<Tok>(); if (c == '(') { int p0 = _p, l0 = _line; Value(l); Skip(false); if (Peek != '=') { if (!AtEnd) throw Bad("the line is not finished"); return l[0]; } _p = p0; _line = l0; l.Clear(); }
                var w = new List<Tok>();
                for (int n = 0; ; n++)
                {
                    Operand(w); Skip(false); if (Peek != '=' || s[_p + 1] == '=') throw Bad("'{0}' is missing", "="); _p++; Skip(false); Operand(w); w.Add(Op(22)); if (n > 0) w.Add(Op(23));
                    Skip(false); if (Peek != ',') break; _p++; Skip(false);
                }
                if (!AtEnd) throw Bad("the line is not finished"); w.Add(Op(0)); return new() { Kind = 0x30, Raw = Gcx.EncodeAll(w) };
            }
            var name = Word();
            if (name == "raw") { Skip(false); try { return Gcx.Decode(Convert.FromHexString(Word()))[0]; } catch (Exception e) when (e is IndexOutOfRangeException or ArgumentException or FormatException) { throw Bad("'{0}' cannot be read", "raw"); } }
            if (name.StartsWith("proc_") && int.TryParse(name.AsSpan(5), NumberStyles.None, CultureInfo.InvariantCulture, out int no)) { var t = new Tok { Kind = 0x70, Raw = [(byte)no, (byte)(no >> 8)] }; while (!AtEnd) Value(t.Args); t.Args.Add(Tok.End); return t; }
            if (name == "if")
            {
                var t = Command(If); Skip(false); Value(t.Args); t.Args.Add(Block()); Skip(false); if (Peek == '-') return Rest(t);
                while (true)
                {
                    int p0 = _p, l0 = _line; Skip(true); int q = _p; while (_p < s.Length && char.IsAsciiLetter(s[_p])) _p++; var w = s[q.._p];
                    if (w == "elseif") { var o = new Tok { Kind = 0x50, Raw = [(byte)'i'] }; Skip(false); Value(o.Args); o.Args.Add(Block()); t.Opts.Add(o); } else if (w == "else") { t.Opts.Add(Tok.Option('e', [Block()])); break; } else { _p = p0; _line = l0; break; }
                }
                t.Opts.Add(Tok.End); return t;
            }
            if (name == "switch")
            {
                var t = Command(Switch); int save = _p, sl = _line; while (!AtEnd && Peek != '{') Value(t.Args);
                if (!AtEnd && Peek == '{')
                {
                    Want('{');
                    while (true)
                    {
                        Skip(true); if (Peek == '}') { _p++; break; } var w = Word();
                        if (w == "case") { var o = new Tok { Kind = 0x50, Raw = [(byte)'c'] }; Skip(false); while (Peek != '{') { Value(o.Args); Skip(false); } o.Args.Add(Block()); t.Opts.Add(o); } else if (w == "default") t.Opts.Add(Tok.Option('d', [Block()])); else throw Bad("'case' or 'default' is expected here");
                    }
                    if (!AtEnd) throw Bad("the line is not finished"); t.Opts.Add(Tok.End); return t;
                }
                _p = save; _line = sl; return Rest(Command(Switch));
            }
            if (Hashes.TryGetValue(name, out var h)) return Rest(Command(h));
            if (name.StartsWith("cmd_") && uint.TryParse(name.AsSpan(4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out h) && h < 1 << 24) return Rest(Command(h));
            throw Bad("'{0}' is not a command", name);
        }

        Tok Rest(Tok t)
        {
            var to = t.Opts.Count > 0 ? t.Opts[^1].Args : t.Args;
            while (!AtEnd)
            {
                if (Peek == '-' && _p + 1 < s.Length && char.IsAsciiLetter(s[_p + 1])) { var o = new Tok { Kind = 0x50, Raw = [(byte)s[_p + 1]] }; _p += 2; t.Opts.Add(o); to = o.Args; continue; }
                if (Peek == ':') { _p++; Skip(false); Value(t.Opts); continue; }
                Value(to);
            }
            t.Opts.Add(Tok.End); return t;
        }

        void Value(List<Tok> o)
        {
            Skip(false); char c = Peek;
            if (c == '{') { o.Add(Block()); return; }
            if (c == '(') { _p++; var l = new List<Tok>(); Expr(l); Skip(false); Want(')'); l.Add(Op(0)); o.Add(new() { Kind = 0x30, Raw = Gcx.EncodeAll(l) }); return; }
            if (c == '"') { o.Add(Text()); return; }
            if (c == '\'') { int q = ++_p; while (_p < s.Length && s[_p] is not ('\'' or '\n')) _p++; if (Peek != '\'') throw Bad("'{0}' is missing", "'"); var n = s[q.._p++]; o.Add(Tok.Str(Hash.Str24(n))); return; }
            if (c == '@') { _p++; int v = Number(Word()); o.Add(new() { Kind = 8, Raw = [8, (byte)v, (byte)(v >> 8)] }); return; }
            if (c == '%') { _p++; int v = Number(Word()); o.Add(Op(v & 15, 0x90)); return; }
            if (c == '$') { _p++; if (Peek == '$') { _p++; o.Add(new() { Kind = 0x4F, Raw = [0x4F, (byte)Number(Word())] }); } else Variable(o); return; }
            bool minus = c == '-'; if (minus) _p++; var w = Word();
            if (minus || char.IsAsciiDigit(w[0])) { char f = w[^1]; bool x = f is 's' or 'b' or 'l'; int v = Number(x ? w[..^1] : w); if (minus) v = -v; o.Add(!x ? Tok.Int(v) : f == 's' ? new() { Kind = 1, Raw = [1, (byte)v, (byte)(v >> 8)] } : f == 'b' ? new() { Kind = 2, Raw = [2, (byte)v] } : new() { Kind = 9, Raw = [9, (byte)v, (byte)(v >> 8), (byte)(v >> 16), (byte)(v >> 24)] }); return; }
            try
            {
                if (w.StartsWith("text:")) { int v = Number(w[5..]); o.Add(new() { Kind = 0xE, Raw = [0xE, (byte)v, (byte)(v >> 8)] }); return; }
                if (w.StartsWith("expr:")) { o.Add(new() { Kind = 0x30, Raw = Convert.FromHexString(w[5..]) }); return; }
                if (w[0] == 'x') { var r = Convert.FromHexString(w[1..]); o.Add(new() { Kind = r[0], Raw = r }); return; }
                if (w[0] == 'h') { var a = w[1..].Split(':'); uint v = uint.Parse(a[0], NumberStyles.HexNumber, CultureInfo.InvariantCulture); if (v < 1 << 24) { o.Add(a.Length == 1 ? Tok.Str(v) : new() { Kind = 0xD, Raw = [0xD, (byte)v, (byte)(v >> 8), (byte)(v >> 16), (byte)Number(a[1])] }); return; } }
            }
            catch (Exception e) when (e is FormatException or OverflowException or IndexOutOfRangeException) { }
            throw Bad("'{0}' cannot be read", w);
        }
        int Number(string w) => int.TryParse(w, NumberStyles.None, CultureInfo.InvariantCulture, out int v) || long.TryParse(w, out long u) && u == 2147483648 && (v = int.MinValue) < 0 ? v : throw Bad("'{0}' is not a number", w);

        void Variable(List<Tok> o)
        {
            var w = Word(); if (char.IsAsciiDigit(w[0])) { int v = Number(w); if (v > 14) throw Bad("'{0}' is not a variable", "$" + w); o.Add(Op(v, 0x40)); return; }
            var p = w.Split('_'); int reg = p.Length == 3 ? Array.IndexOf(Regions, p[0]) : -1; if (reg < 0 || !int.TryParse(p[1], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int off) || off > 0xFFFF) throw Bad("'{0}' is not a variable", "$" + w);
            int type = Array.IndexOf(Types, p[2]), bit = 0; if (type < 0) { int n = p[2].Length; while (n > 0 && char.IsAsciiDigit(p[2][n - 1])) n--; type = Array.IndexOf(Types, p[2][..n]); if (type < 0 || !int.TryParse(p[2].AsSpan(n), out bit) || bit > 15) throw Bad("'{0}' is not a variable", "$" + w); }
            bool arr = Peek == '['; byte k = (byte)((arr ? 0x20 : 0x10) | type); o.Add(new() { Kind = k, Raw = [k, (byte)(reg << 4 | bit), (byte)(off >> 8), (byte)off] });
            if (arr) { _p++; Value(o); Skip(false); Want(','); Value(o); Skip(false); Want(']'); }
        }

        Tok Text()
        {
            var b = new StringBuilder(); _p++;
            while (Peek is not ('"' or '\n' or '\0')) { char c = s[_p++]; if (c == '\\' && _p < s.Length) { c = s[_p++]; b.Append(c == 'n' ? '\n' : c == 't' ? '\t' : c); } else b.Append(c); }
            if (Peek != '"') throw Bad("'{0}' is missing", "\""); _p++; byte[] r; try { r = Jp.GetBytes(b.ToString()); } catch (ArgumentException) { throw Bad("this text has a letter the script cannot hold"); }
            if (r.Length > 254) throw Bad("the text is too long"); return new() { Kind = 7, Raw = [7, (byte)(r.Length + 1), .. r, 0] };
        }

        static Tok Op(int k, int hi = 0xA0) => new() { Kind = hi + k, Raw = [(byte)(hi + k)] };
        /// <summary>One value, one unary operation (the compiler puts a 0 in front) or one operation between two operands; more need brackets.</summary>
        void Expr(List<Tok> o)
        {
            Skip(false); int un = Unary(); if (un > 0) { o.Add(Tok.Int(0)); Operand(o); o.Add(Op(un)); return; }
            Operand(o); Skip(false); if (Peek == ')') return; int op = Binary(); if (op == 0) throw Bad("'{0}' is not expected here", Peek); Operand(o); o.Add(Op(op));
        }
        int Unary()
        {
            if (Peek == '!' && _p + 1 < s.Length && s[_p + 1] != '=') { _p++; return 2; } if (Peek == '~') { _p++; return 3; }
            if (string.CompareOrdinal(s, _p, "neg ", 0, 4) == 0) { _p += 4; return 1; } return 0;
        }
        int Binary()
        {
            foreach (int len in (int[])[2, 1]) if (_p + len <= s.Length) { int k = Array.IndexOf(Ops, s.Substring(_p, len), 4); if (k > 0) { _p += len; return k; } }
            return 0;
        }
        void Operand(List<Tok> o)
        {
            Skip(false); if (Peek != '(') { Value(o); return; }
            _p++; Expr(o); Skip(false); Want(')');
        }
    }
}
