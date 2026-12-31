// SPDX-License-Identifier: GPL-2.0-or-later
using System.Numerics;

namespace Raxa.Core.Formats;

/// <summary>Motions of the characters (.mtar): turns of every joint against its parent and the way of the hips.</summary>
public sealed class Mtar
{
    public sealed class Motion
    {
        public uint Name, Flags; public int Index, Frames;
        public (int at, Quaternion q)[][] Turns = []; public (int at, Vector3 p)[] Root = [];
    }
    public readonly uint[] Joints, Parents;
    readonly Bin _r; readonly int _table, _data; public readonly int Count;
    public static bool Is(byte[] d) => d.Length > 32 && d[0] == 'M' && d[1] == 't' && d[2] == 'a' && d[3] == 'r';

    public Mtar(byte[] data)
    {
        if (!Is(data)) throw new FormatException("not a motion file"); _r = new Bin(data); int n = _r.U16(4); Count = _r.I32(8); _data = _r.I32(12); Joints = new uint[n]; Parents = new uint[n];
        for (int i = 0; i < n; i++) { Joints[i] = _r.U32(32 + 4 * i); Parents[i] = _r.U32(32 + 4 * (n + i)); } _table = 32 + 8 * n;
    }

    public uint NameOf(int i) => _r.I32(_table + 8 * i + 4) > 0 ? _r.U32(_data + _r.I32(_table + 8 * i)) : 0;
    public int Find(uint name) { for (int i = 0; i < Count; i++) if (NameOf(i) == name) return i; return -1; }

    public Motion? Get(int i)
    {
        if (i < 0 || i >= Count) return null; int size = _r.I32(_table + 8 * i + 4), o = _data + _r.I32(_table + 8 * i); if (size < 64) return null;
        var m = new Motion { Index = i, Name = _r.U32(o), Flags = _r.U32(o + 4), Frames = Math.Max(1, _r.I32(o + 12)) }; int arch = o + _r.I32(o + 16), units = _r.I32(o + 20), nj = _r.I32(o + 24), lo = _r.U8(o + 44), hi = _r.U8(o + 45); var at = new int[nj]; for (int j = 0; j < nj; j++) at[j] = _r.I32(o + 64 + 4 * j);
        ulong high = _r.U32(o + 28) | (ulong)_r.U32(o + 32) << 32; m.Turns = new (int, Quaternion)[nj][]; int end = arch + 2 * units;
        for (int j = 0; j < nj; j++)
        {
            int n = (high >> j & 1) != 0 ? hi : lo; long bit = 8L * (arch + 2 * at[j]); var l = new List<(int, Quaternion)>(); int t = 0;
            while (t < m.Frames && bit + 11 + 3 * n <= 8L * end && l.Count < 4000) { int dt = (int)Bits(bit, 8); long a = Bits(bit + 8, n), b = Bits(bit + 8 + n, n), c = Bits(bit + 8 + 2 * n, n); int f = (int)Bits(bit + 8 + 3 * n, 3); bit += 11 + 3 * n; l.Add((t, Turn(a, b, c, f, n))); if (dt == 0) break; t += dt; }
            m.Turns[j] = l.Count > 0 ? [.. l] : [(0, Quaternion.Identity)];
        }
        // the hips: 3 half numbers and the ticks to the next key
        if ((m.Flags & 0x20) != 0 && nj > 0) { var l = new List<(int, Vector3)>(); int p = arch + 2 * _r.I32(o + 52), t = 0; while (p + 6 <= arch + 2 * at[0] && t <= m.Frames) { l.Add((t, new Vector3(_r.F16(p), _r.F16(p + 2), _r.F16(p + 4)))); if (p + 7 > arch + 2 * at[0]) break; int dt = _r.U8(p + 6); if (dt == 0) break; t += dt; p += 7; } m.Root = [.. l]; }
        return m;
    }
    long Bits(long bit, int n) { int b = (int)(bit >> 3), s = (int)(bit & 7); long v = 0; for (int k = 0; 8 * k < s + n; k++) v |= (long)_r.U8(b + k) << (8 * k); return v >> s & ((1L << n) - 1); }

    /// <summary>An angle and an axis whose parts add up to 1; three signs.</summary>
    static Quaternion Turn(long a, long b, long c, int f, int n)
    {
        float m = (1L << n) - 1, half = a / m * MathF.PI / 2; var v = new Vector3(b / m, c / m, 0); v.Z = 1 - v.X - v.Y; if ((f & 1) != 0) v.X = -v.X; if ((f & 2) != 0) v.Y = -v.Y; if ((f & 4) != 0) v.Z = -v.Z;
        return new Quaternion(Vector3.Normalize(v) * MathF.Sin(half), MathF.Cos(half));
    }

    public static Quaternion At((int at, Quaternion q)[] k, float t)
    {
        int i = 0; while (i + 1 < k.Length && k[i + 1].at <= t) i++; if (i + 1 >= k.Length) return k[^1].q; float s = (t - k[i].at) / (k[i + 1].at - k[i].at); return Quaternion.Slerp(k[i].q, k[i + 1].q, s);
    }
    public static Vector3 At((int at, Vector3 p)[] k, float t)
    {
        if (k.Length == 0) return default; int i = 0; while (i + 1 < k.Length && k[i + 1].at <= t) i++; if (i + 1 >= k.Length) return k[^1].p; float s = (t - k[i].at) / (k[i + 1].at - k[i].at); return Vector3.Lerp(k[i].p, k[i + 1].p, s);
    }
}
