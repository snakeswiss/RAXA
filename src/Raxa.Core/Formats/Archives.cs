// SPDX-License-Identifier: GPL-2.0-or-later
using System.Text;

namespace Raxa.Core.Formats;

/// <summary>One file inside an archive.</summary>
public sealed class Member(string name, byte[] data, uint word = 0)
{
    public string Name = name;
    public byte[] Data = data;
    /// <summary>QAR only: hash with the type in the top byte.</summary>
    public uint Word = word;
}

/// <summary>cache.dar: u32 count; per member name NUL, pad 4, u32 size, pad 16, data, one zero byte.</summary>
public static class Dar
{
    public static List<Member> Read(byte[] b, out byte[] tail, bool big = false)
    {
        var r = new Bin(b, big);
        int n = r.I32(0), o = 4;
        if (n < 0 || n > 100000) throw new FormatException("not a DAR archive");
        var list = new List<Member>(n);
        for (int i = 0; i < n; i++)
        {
            int e = Array.IndexOf(b, (byte)0, o);
            if (e < 0 || e - o > 200) throw new FormatException("bad DAR member name");
            var name = Encoding.Latin1.GetString(b, o, e - o);
            o = (e + 1 + 3) & ~3;
            int size = r.I32(o);
            o = (o + 4 + 15) & ~15;
            list.Add(new(name, r.Bytes(o, size)));
            o += size + 1;
        }
        tail = o < b.Length ? b[o..] : [];
        return list;
    }

    public static byte[] Write(IReadOnlyList<Member> m, byte[] tail)
    {
        var w = new Buf();
        w.I32(m.Count);
        foreach (var x in m) w.Add(Encoding.Latin1.GetBytes(x.Name)).U8(0).Pad(4).I32(x.Data.Length).Pad(16).Add(x.Data).U8(0);
        return w.Add(tail).ToArray();
    }
}

/// <summary>_zar of a stage folder on the disc: size, then a packed DAR with every file of the stage.</summary>
public static class Zar
{
    public static bool Is(byte[] b) => b.Length > 8 && b[4] == 0x78 && BitConverter.ToInt32(b) is > 0 and < 1 << 28;
    public static List<Member> Read(byte[] b, out byte[] tail)
    {
        using var z = new System.IO.Compression.ZLibStream(new MemoryStream(b, 4, b.Length - 4), System.IO.Compression.CompressionMode.Decompress); var m = new MemoryStream(BitConverter.ToInt32(b)); z.CopyTo(m); return Dar.Read(m.ToArray(), out tail);
    }
    public static byte[] Write(IReadOnlyList<Member> l, byte[] tail)
    {
        var raw = Dar.Write(l, tail); var m = new MemoryStream(); m.Write(BitConverter.GetBytes(raw.Length)); using (var z = new System.IO.Compression.ZLibStream(m, System.IO.Compression.CompressionLevel.SmallestSize, true)) z.Write(raw); return m.ToArray();
    }
}

/// <summary>DAR of MGS1 on PC: name NUL, pad 4, size, data, then one or more zero bytes.</summary>
public static class PcDar
{
    public static List<Member> Read(byte[] b)
    {
        var r = new Bin(b); int n = r.I32(0), o = 4; if (n is < 1 or > 20000) throw new FormatException("not a DAR archive"); var l = new List<Member>(n);
        for (int i = 0; i < n; i++)
        {
            while (o < b.Length && b[o] == 0) o++; int e = Array.IndexOf(b, (byte)0, Math.Min(o, b.Length - 1)); if (e < 0 || e - o is < 1 or > 64) throw new FormatException("bad DAR member name");
            var name = Encoding.Latin1.GetString(b, o, e - o); o = (e + 1 + 3) & ~3; int size = r.I32(o); l.Add(new(name, r.Bytes(o + 4, size))); o += 4 + size;
        }
        return l;
    }
}

/// <summary>cache.qar: blocks on 0x80, directory (hash, size, names) at the end, its offset in the last word.</summary>
public static class Qar
{
    public static List<Member> Read(byte[] b, bool big = false)
    {
        var r = new Bin(b, big);
        int p = r.I32(b.Length - 4); if (p < 0 || p > b.Length - 8) throw new FormatException("not a QAR archive");
        int n = big ? r.U16(p) : r.I32(p), o = p + 4 + 8 * n, pos = 0;
        if (n < 0 || n > 100000) throw new FormatException("not a QAR archive");
        var list = new List<Member>(n);
        for (int i = 0; i < n; i++)
        {
            int e = Array.IndexOf(b, (byte)0, o);
            if (e < 0) throw new FormatException("bad QAR name");
            int size = r.I32(p + 4 + 8 * i + 4);
            list.Add(new(Encoding.Latin1.GetString(b, o, e - o), r.Bytes(pos, size), r.U32(p + 4 + 8 * i)));
            pos += big ? size : (size + 0x7F) & ~0x7F;
            o = e + 1;
        }
        return list;
    }

    public static byte[] Write(IReadOnlyList<Member> m)
    {
        var w = new Buf();
        foreach (var x in m) w.Add(x.Data).Pad(0x80);
        int p = w.Length;
        w.I32(m.Count);
        foreach (var x in m) w.U32(x.Word).I32(x.Data.Length);
        foreach (var x in m) w.Add(Encoding.Latin1.GetBytes(x.Name)).U8(0);
        return w.Pad(4).I32(p).ToArray();
    }
}
