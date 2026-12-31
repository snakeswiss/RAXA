// SPDX-License-Identifier: GPL-2.0-or-later
using System.Text;

namespace Raxa.Core.Formats;

/// <summary>Disc image of the first Metal Gear Solid (BIN, IMG or ISO): the stages in its STAGE.DIR.</summary>
public sealed class Ps1Disc : IDisposable
{
    readonly FileStream _f; readonly int _sector, _skip; readonly long _dir; readonly List<(string name, int at)> _stages = [];
    public IReadOnlyList<string> Stages => _stages.ConvertAll(s => s.name);

    Ps1Disc(string path)
    {
        _f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        foreach (var (size, skip) in new[] { (2352, 24), (2048, 0), (2336, 8), (2352, 16) }) { _sector = size; _skip = skip; var v = Read(16, 2048); if (v.Length == 2048 && Encoding.ASCII.GetString(v, 1, 5) == "CD001") { _dir = Find(new Bin(v).I32(158), new Bin(v).I32(166), 0); break; } }
        if (_dir == 0) return; int n = new Bin(Read(_dir, 4)).I32(0); if (n is < 12 or > 1 << 16) { _dir = 0; return; }
        var d = new Bin(Read(_dir, n + 4)); for (int i = 4; i + 12 <= n + 4; i += 12) if (Encoding.ASCII.GetString(d.D, i, 8).TrimEnd('\0', ' ') is { Length: > 0 } s) _stages.Add((s, d.I32(i + 8)));
    }

    /// <summary>null when it is not such a disc.</summary>
    public static Ps1Disc? Open(string path)
    {
        if (Path.GetExtension(path).ToLowerInvariant() is not (".bin" or ".img" or ".iso")) return null; Ps1Disc? d = null;
        try { d = new Ps1Disc(path); if (d._stages.Count > 0) return d; } catch (Exception e) when (e is IOException or ArgumentException or IndexOutOfRangeException or OverflowException) { } d?.Dispose(); return null;
    }

    byte[] Read(long sector, int length)
    {
        var o = new byte[length]; int at = 0; for (long s = sector; at < length; s++) { _f.Position = s * _sector + _skip; int k = _f.ReadAtLeast(o.AsSpan(at, Math.Min(2048, length - at)), Math.Min(2048, length - at), false); if (k == 0) return o[..at]; at += k; } return o;
    }

    long Find(int at, int size, int depth)
    {
        if (depth > 3 || size is <= 0 or > 1 << 20) return 0; var d = Read(at, size); var b = new Bin(d); var dirs = new List<(int, int)>();
        for (int o = 0; o + 33 < d.Length;)
        {
            int n = d[o]; if (n == 0) { o = (o / 2048 + 1) * 2048; continue; } int l = d[o + 32]; var name = Encoding.ASCII.GetString(d, o + 33, l); if (name.StartsWith("STAGE.DIR", StringComparison.OrdinalIgnoreCase)) return b.I32(o + 2); if ((d[o + 25] & 2) != 0 && l > 1) dirs.Add((b.I32(o + 2), b.I32(o + 10))); o += n;
        }
        foreach (var (a, s) in dirs) if (Find(a, s, depth + 1) is > 0 and var r) return r; return 0;
    }

    /// <summary>The files of a stage. The disc only keeps the 16 bit word of their names: h1a2b.kmd.</summary>
    public List<Member> Files(string stage)
    {
        var (_, at) = _stages.Find(s => s.name == stage); if (at == 0) throw new FormatException("no such stage"); var h = Read(_dir + at, 2048); int sectors = new Bin(h).U16(2); var d = Read(_dir + at, Math.Max(1, sectors) * 2048); var b = new Bin(d); var o = new List<Member>();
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

    public void Dispose() => _f.Dispose();
}
