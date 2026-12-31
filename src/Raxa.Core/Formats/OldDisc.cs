// SPDX-License-Identifier: GPL-2.0-or-later
using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;

namespace Raxa.Core.Formats;

/// <summary>Disc image of an older game of the series (BIN, IMG or ISO) or its stage file alone (STAGE.DIR, STAGE.DAT, stage01.dat) with its stages.</summary>
public abstract class OldDisc : IDisposable
{
    readonly FileStream _f; readonly int _sector, _skip;
    /// <summary>Files of the disc: path, first sector, size.</summary>
    protected readonly List<(string path, int at, long size)> Entries = [];
    public abstract IReadOnlyList<string> Stages { get; }
    public abstract List<Member> Files(string stage);

    protected OldDisc(string path)
    {
        _f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        try { foreach (var (size, skip) in new[] { (2352, 24), (2048, 0), (2336, 8), (2352, 16) }) { _sector = size; _skip = skip; var v = Read(16, 0, 2048); if (v.Length == 2048 && Encoding.ASCII.GetString(v, 1, 5) == "CD001") { List("", new Bin(v).I32(158), new Bin(v).I32(166), 0); return; } } } catch { _f.Dispose(); throw; }
        _sector = 2048; _skip = 0; Entries.Add((Path.GetFileName(path), 0, _f.Length));
    }

    /// <summary>null when it is not such a disc.</summary>
    public static OldDisc? Open(string path)
    {
        if (Path.GetExtension(path).ToLowerInvariant() is not (".bin" or ".img" or ".iso" or ".dat" or ".dir")) return null;
        foreach (var make in new Func<OldDisc>[] { () => new Ps1Disc(path), () => new Ps2Disc(path), () => new Ps3Stages(path) })
        {
            OldDisc? d = null; try { d = make(); if (d.Stages.Count > 0) return d; } catch (Exception e) when (e is IOException or ArgumentException or IndexOutOfRangeException or OverflowException or FormatException) { } d?.Dispose();
        }
        return null;
    }

    /// <summary>Bytes from a place counted from the start of a sector.</summary>
    protected byte[] Read(long sector, long from, int length)
    {
        var o = new byte[length]; int at = 0; sector += from / 2048; int skip = (int)(from % 2048);
        while (at < length) { _f.Position = sector++ * _sector + _skip + skip; int want = Math.Min(2048 - skip, length - at), k = _f.ReadAtLeast(o.AsSpan(at, want), want, false); at += k; skip = 0; if (k < want) return o[..at]; } return o;
    }

    void List(string dir, int at, int size, int depth)
    {
        if (depth > 3 || size is <= 0 or > 1 << 20) return; var d = Read(at, 0, size); var b = new Bin(d);
        for (int o = 0; o + 33 < d.Length;)
        {
            int n = d[o]; if (n == 0) { o = (o / 2048 + 1) * 2048; continue; } int l = d[o + 32]; var name = dir + Encoding.ASCII.GetString(d, o + 33, l).Split(';')[0]; int a = b.I32(o + 2), z = b.I32(o + 10); o += n; if (l < 2) continue; if ((d[o - n + 25] & 2) != 0) List(name + "/", a, z, depth + 1); else Entries.Add((name, a, (uint)z));
        }
    }

    /// <summary>Every whole word is mixed with the next word of a series. The same call takes it off again.</summary>
    protected static void Veil(Span<byte> d, uint key, uint step) { for (int i = 0; i + 4 <= d.Length; i += 4) { var w = d[i..]; BinaryPrimitives.WriteUInt32LittleEndian(w, BinaryPrimitives.ReadUInt32LittleEndian(w) ^ key); key = key * 0x02E90EDD + step; } }

    /// <summary>A packed part: its first two bytes give the key and stand where the zlib head was.</summary>
    protected static byte[] Unpack(byte[] d, int size)
    {
        uint k = (uint)(d[0] | d[1] << 8) ^ 0x9385; Veil(d, k | (k ^ 0x6576) << 16, k * 0x116); if (d[0] != 0x85 || d[1] != 0x93) throw new FormatException("bad part");
        var o = new byte[size]; using var z = new DeflateStream(new MemoryStream(d, 2, d.Length - 2), CompressionMode.Decompress); int n = z.ReadAtLeast(o, size, false); return o[..n];
    }

    public void Dispose() { _f.Dispose(); GC.SuppressFinalize(this); }
}

/// <summary>Metal Gear Solid: the stages in STAGE.DIR.</summary>
public sealed class Ps1Disc : OldDisc
{
    readonly int _dir; readonly List<(string name, int at)> _stages = [];
    public override IReadOnlyList<string> Stages => _stages.ConvertAll(s => s.name);

    public Ps1Disc(string path) : base(path)
    {
        var (p, at, _) = Entries.Find(e => Path.GetFileName(e.path).Equals("STAGE.DIR", StringComparison.OrdinalIgnoreCase)); if (p == null) return; _dir = at; int n = new Bin(Read(_dir, 0, 4)).I32(0); if (n is < 12 or > 1 << 16) return;
        var d = new Bin(Read(_dir, 0, n + 4)); for (int i = 4; i + 12 <= n + 4; i += 12) if (Encoding.ASCII.GetString(d.D, i, 8).TrimEnd('\0', ' ') is { Length: > 0 } s) _stages.Add((s, d.I32(i + 8)));
    }

    /// <summary>The files of a stage. The disc only keeps the 16 bit word of their names: h1a2b.kmd.</summary>
    public override List<Member> Files(string stage)
    {
        var (_, at) = _stages.Find(s => s.name == stage); if (at == 0) throw new FormatException("no such stage"); var h = Read(_dir + at, 0, 2048); int sectors = new Bin(h).U16(2); var d = Read(_dir + at, 0, Math.Max(1, sectors) * 2048); var b = new Bin(d); var o = new List<Member>();
        int e = 4, p = 2048; while (e + 8 <= d.Length && (d[e + 2] | d[e + 3]) != 0)
        {
            char mode = (char)d[e + 2]; int size = b.I32(e + 4); if (mode != 'c') { if (p + size > d.Length || size < 0) throw new FormatException("cut short"); Put(b.U16(e), d[e + 3], d[p..(p + size)]); p += (size + 2047) / 2048 * 2048; e += 8; continue; }
            int start = p; for (; e + 8 <= d.Length && d[e + 2] == 'c'; e += 8) { int a = b.I32(e + 4); if (d[e + 3] == 0xFF) { p = start + (a + 2047) / 2048 * 2048; e += 8; break; } int z = b.I32(e + 12); if (z < a || start + z > d.Length) throw new FormatException("cut short"); Put(b.U16(e), d[e + 3], d[(start + a)..(start + z)]); }
        }
        return o;
        void Put(int word, byte kind, byte[] data)
        {
            if (kind == 'd') { var q = new Bin(data); for (int i = 0; i + 8 <= data.Length;) { int n = q.I32(i + 4); if (n <= 0 || i + 8 + n > data.Length) break; Put(q.U16(i), data[i + 2], data[(i + 8)..(i + 8 + n)]); i += 8 + n; } return; }
            var x = kind switch { (byte)'k' => ".kmd", (byte)'p' => ".pcx", (byte)'h' => ".hzm", (byte)'l' => ".lit", _ => "" }; if (x != "") o.Add(new Member($"h{word:x4}{x}", data));
        }
    }
}

/// <summary>Metal Gear Solid 2: the stages in every STAGE.DAT of the disc. Its first demo keeps them plain, the later discs veil the lists and pack the files.</summary>
public sealed class Ps2Disc : OldDisc
{
    readonly List<(string name, string stage, int dat, int at, uint? key)> _stages = [];
    public override IReadOnlyList<string> Stages => _stages.ConvertAll(s => s.name);

    public Ps2Disc(string path) : base(path)
    {
        var all = Entries.FindAll(e => Path.GetFileName(e.path).Equals("STAGE.DAT", StringComparison.OrdinalIgnoreCase));
        foreach (var (p, dat, size) in all)
        {
            var h = Read(dat, 0, 16); if (h.Length < 16) continue; var b = new Bin(h); uint? key = null; int n;
            if (b.I32(0) == 1 && b.I32(8) == 16) n = (b.I32(12) - 16) / 12; else { key = b.U32(0); var c = h[4..]; Veil(c, key.Value, key.Value ^ 0xF0F0); n = new Bin(c).U16(4); }
            if (n is < 1 or > 4096) continue; var t = Read(dat, 0, 16 + 12 * n); if (key is { } k) { var c = t[4..]; Veil(c, k, k ^ 0xF0F0); c.CopyTo(t, 4); } b = new Bin(t);
            for (int i = 0; i < n; i++) { var s = Encoding.ASCII.GetString(t, 16 + 12 * i, 8).TrimEnd('\0'); long at = b.U32(24 + 12 * i); if (s == "" || s.Any(c => c is < ' ' or > '~') || at * 2048 >= size) { _stages.RemoveAll(x => x.dat == dat); break; } _stages.Add((s, s, dat, (int)at, key)); }
        }
        // two archives may hold the same name: the folder tells them apart
        for (int i = 0; i < _stages.Count; i++) { var x = _stages[i]; if (all.Count > 1 && _stages.Exists(y => y.dat != x.dat && y.stage == x.stage)) _stages[i] = x with { name = x.stage + "  " + Path.GetDirectoryName(all.Find(a => a.at == x.dat).path) }; }
    }

    static string Ending(uint kind) => kind switch { 0x03 or 0x13 => ".tri", 0x0A => ".kms", 0x0D => ".mdl", 0x04 => ".evm", 0x07 => ".hzx", _ => $".x{kind:x2}" };

    /// <summary>The files of a stage, named by the word that stands for their name: 1a2b3c.kms.</summary>
    public override List<Member> Files(string stage)
    {
        var (_, name, dat, at, key) = _stages.Find(s => s.name == stage); if (name == null) throw new FormatException("no such stage"); long start = at * 2048L; uint h = Hash.Str24(name); var l = new List<Member>();
        byte[] Head(int n) { var d = Read(dat, start, n); if (key is { } k) Veil(d, (h << 7) + h + 0xA78925D9 + k, (h << 7) + h + 0x7A88FB59); return d; }
        int count = new Bin(Head(4)).I32(0); if (count is < 1 or > 100000) throw new FormatException("bad list"); var t = new Bin(Head(4 + 8 * count)); long data = start + (4 + 8L * count + 2047) / 2048 * 2048, high = 0;
        for (int i = 0; i < count;)
        {
            uint tag = t.U32(4 + 8 * i); int size = t.I32(8 + 8 * i); i++; if (tag >> 24 != 0x7F || tag == 0x7F000000) { if (tag == 0) break; continue; }
            int place = -1, packed = 0; if (i < count && t.U32(4 + 8 * i) >> 24 == 0x7E) { packed = (int)(t.U32(4 + 8 * i) & 0xFFFFFF); place = t.I32(8 + 8 * i); i++; } int first = i; while (i < count && t.U32(4 + 8 * i) != 0x7F000000) i++;
            long from = place >= 0 ? place : (high + 2047) / 2048 * 2048; high = Math.Max(high, from + (place >= 0 ? packed : size)); if (!Enumerable.Range(first, i - first).Any(k => Ending(t.U32(4 + 8 * k) >> 24)[1] != 'x')) continue;
            var d = Read(dat, data + from, place >= 0 ? (packed + 3) / 4 * 4 : size); if (place >= 0) d = Unpack(d, size); if (d.Length < size) throw new FormatException("cut short");
            for (int k = first; k < i; k++) { uint w = t.U32(4 + 8 * k); int a = t.I32(8 + 8 * k), z = k + 1 < i ? t.I32(8 + 8 * (k + 1)) : size; if (a < 0 || z < a || z > d.Length) throw new FormatException("bad place"); if (Ending(w >> 24) is var e && e[1] != 'x') l.Add(new Member($"{w & 0xFFFFFF:x6}{e}", d[a..z])); }
        }
        return l;
    }
}

/// <summary>Metal Gear Solid 4: one of its stage00.dat to stage05.dat. The same veil as before, numbers with the high byte first.</summary>
public sealed class Ps3Stages : OldDisc
{
    readonly uint _key; readonly List<(string name, int at)> _stages = [];
    public override IReadOnlyList<string> Stages => _stages.ConvertAll(s => s.name);

    public Ps3Stages(string path) : base(path)
    {
        if (Entries.Count != 1 || Entries[0].at != 0) return; var h = Read(0, 0, 16); if (h.Length < 16) return; _key = new Bin(h, true).U32(0); var c = h[4..]; Veil(c, _key, _key ^ 0xF0F0); int n = new Bin(c, true).U16(4); if (n is < 1 or > 1024) return;
        var t = Read(0, 4, 12 + 20 * n); Veil(t, _key, _key ^ 0xF0F0); var b = new Bin(t, true);
        for (int i = 0; i < n; i++) { var s = Encoding.ASCII.GetString(t, 12 + 20 * i, 8).TrimEnd('\0'); long at = b.U32(28 + 20 * i); if (s == "" || s.Any(x => x is < ' ' or > '~') || at * 2048 >= Entries[0].size) { _stages.Clear(); return; } _stages.Add((s, (int)at)); }
    }

    /// <summary>Models, picture lists and picture data of a stage.</summary>
    public override List<Member> Files(string stage)
    {
        var (name, at) = _stages.Find(s => s.name == stage); if (name == null) throw new FormatException("no such stage"); long start = at * 2048L; uint h = Hash.Str24(name); var l = new List<Member>();
        byte[] Head(int n) { var d = Read(0, start, n); Veil(d, (h << 7) + h + 0xA78925D9 + _key, (h << 7) + h + 0x7A88FB59); return d; }
        int count = new Bin(Head(4), true).I32(0); if (count is < 1 or > 100000) throw new FormatException("bad list"); var t = new Bin(Head(8 + 16 * count), true); long data = start + (8 + 16L * count + 2047) / 2048 * 2048, high = 0;
        uint Tag(int i) => t.U32(8 + 16 * i); int Size(int i) => t.I32(12 + 16 * i); int At(int i) => t.I32(20 + 16 * i); static string Ending(uint tag) => (tag >> 24) switch { 0x03 => ".txn", 0x0D => ".mdn", 0x21 => ".dld", _ => "" };
        for (int i = 0; i < count;)
        {
            if (Tag(i) == 0) break; if (Tag(i) >> 24 != 0x7F || Tag(i) == 0x7F000000) { i++; continue; } int size = At(i++), place = -1, packed = 0; if (i < count && Tag(i) >> 24 == 0x7E) { packed = Size(i); place = At(i); i++; }
            var own = new List<(uint tag, int at)>(); for (; i < count && Tag(i) != 0x7F000000; i++) if (Tag(i) >> 24 != 0x7D) own.Add((Tag(i), At(i)));
            long from = place >= 0 ? place : (high + 2047) / 2048 * 2048; high = Math.Max(high, from + (place >= 0 ? packed : size)); if (!own.Exists(x => Ending(x.tag) != "")) continue;
            var d = Read(0, data + from, place >= 0 ? (packed + 3) / 4 * 4 : size); if (place >= 0) d = Unpack(d, size); if (d.Length < size) throw new FormatException("cut short");
            for (int k = 0; k < own.Count; k++) { var (w, a) = own[k]; int z = k + 1 < own.Count ? own[k + 1].at : size; if (a < 0 || z < a || z > d.Length) throw new FormatException("bad place"); if (Ending(w) is { Length: > 0 } e) l.Add(new Member($"{w & 0xFFFFFF:x6}{e}", d[a..z])); }
        }
        return l;
    }
}
