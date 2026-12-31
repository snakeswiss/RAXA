// SPDX-License-Identifier: GPL-2.0-or-later
using System.Buffers.Binary;
using System.Text;

namespace Raxa.Tests;

/// <summary>Makes a very small ISO 9660 image.</summary>
static class Iso
{
    sealed class Node { public string Name = ""; public byte[]? Data; public List<Node> Subs = []; public int Sector, Length; }

    public static byte[] Make(Dictionary<string, byte[]> files)
    {
        var root = new Node(); foreach (var (path, data) in files) { var at = root; var parts = path.Split('/'); for (int i = 0; i < parts.Length; i++) { var n = at.Subs.Find(s => s.Name == parts[i]); if (n == null) at.Subs.Add(n = new Node { Name = parts[i] }); if (i == parts.Length - 1) n.Data = data; at = n; } }
        int next = 20; void Place(Node n) { if (n.Data == null) { n.Sector = next++; n.Length = 2048; foreach (var s in n.Subs) Place(s); } else { n.Sector = next; n.Length = n.Data.Length; next += Math.Max(1, (n.Length + 2047) / 2048); } } Place(root); var o = new byte[next * 2048];
        byte[] Rec(string name, Node n) { int l = 33 + name.Length; if (l % 2 == 1) l++; var r = new byte[l]; r[0] = (byte)l; BinaryPrimitives.WriteInt32LittleEndian(r.AsSpan(2), n.Sector); BinaryPrimitives.WriteInt32BigEndian(r.AsSpan(6), n.Sector); BinaryPrimitives.WriteInt32LittleEndian(r.AsSpan(10), n.Length); BinaryPrimitives.WriteInt32BigEndian(r.AsSpan(14), n.Length); r[25] = (byte)(n.Data == null ? 2 : 0); r[32] = (byte)name.Length; Encoding.Latin1.GetBytes(name).CopyTo(r, 33); return r; }
        void Write(Node n, Node up) { if (n.Data != null) { n.Data.CopyTo(o, n.Sector * 2048); return; } int at = n.Sector * 2048; foreach (var r in new[] { Rec("\0", n), Rec("\u0001", up) }.Concat(n.Subs.Select(s => Rec(s.Data == null ? s.Name : s.Name + ";1", s)))) { r.CopyTo(o, at); at += r.Length; } foreach (var s in n.Subs) Write(s, n); } Write(root, root);
        o[16 * 2048] = 1; Encoding.ASCII.GetBytes("CD001").CopyTo(o, 16 * 2048 + 1); Rec("\0", root).CopyTo(o, 16 * 2048 + 156); return o;
    }

    public static byte[] Sfo(string id)
    {
        var b = new byte[20 + 16 + 8 + 16]; Encoding.ASCII.GetBytes("\0PSF").CopyTo(b, 0); void I(int at, int v) => BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(at), v); I(4, 0x101); I(8, 36); I(12, 44); I(16, 1); I(24, id.Length + 1); I(28, 16); I(32, 0); Encoding.ASCII.GetBytes("DISC_ID").CopyTo(b, 36); Encoding.ASCII.GetBytes(id).CopyTo(b, 44); return b;
    }
}
