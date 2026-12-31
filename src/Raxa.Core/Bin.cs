// SPDX-License-Identifier: GPL-2.0-or-later
using System.Buffers.Binary;
using System.Text;

namespace Raxa.Core;

/// <summary>Random access reader over a byte array, either byte order.</summary>
public sealed class Bin(byte[] data, bool big = false)
{
    public readonly byte[] D = data;
    public readonly bool Big = big;
    public int Length => D.Length;

    ReadOnlySpan<byte> S(int o, int n)
    {
        if (o < 0 || n < 0 || o > D.Length - n) throw new FormatException($"read past the end at 0x{o:X}");
        return D.AsSpan(o, n);
    }

    public byte U8(int o) => S(o, 1)[0];
    public ushort U16(int o) => Big ? BinaryPrimitives.ReadUInt16BigEndian(S(o, 2)) : BinaryPrimitives.ReadUInt16LittleEndian(S(o, 2));
    public short I16(int o) => (short)U16(o);
    public uint U32(int o) => Big ? BinaryPrimitives.ReadUInt32BigEndian(S(o, 4)) : BinaryPrimitives.ReadUInt32LittleEndian(S(o, 4));
    public int I32(int o) => (int)U32(o);
    public ulong U64(int o) => Big ? BinaryPrimitives.ReadUInt64BigEndian(S(o, 8)) : BinaryPrimitives.ReadUInt64LittleEndian(S(o, 8));
    public float F32(int o) => BitConverter.UInt32BitsToSingle(U32(o));
    public float F16(int o) => (float)BitConverter.UInt16BitsToHalf(U16(o));
    public V3 Vec(int o) => new(F32(o), F32(o + 4), F32(o + 8));
    public byte[] Bytes(int o, int n) => S(o, n).ToArray();

    public string CString(int o, int max = 256)
    {
        int e = o;
        while (e < D.Length && e - o < max && D[e] != 0) e++;
        return Encoding.Latin1.GetString(D, o, e - o);
    }
}

/// <summary>Growing little endian byte buffer with patching.</summary>
public sealed class Buf
{
    byte[] _b;
    public int Length { get; private set; }

    public Buf(int size = 0) { _b = new byte[Math.Max(size, 256)]; Length = size; }

    void Room(int n)
    {
        if (Length + n <= _b.Length) return;
        Array.Resize(ref _b, Math.Max(_b.Length * 2, Length + n));
    }

    public Buf U8(int v) { Room(1); _b[Length++] = (byte)v; return this; }
    public Buf U16(int v) { Room(2); BinaryPrimitives.WriteUInt16LittleEndian(_b.AsSpan(Length), (ushort)v); Length += 2; return this; }
    public Buf U32(uint v) { Room(4); BinaryPrimitives.WriteUInt32LittleEndian(_b.AsSpan(Length), v); Length += 4; return this; }
    public Buf I32(int v) => U32((uint)v);
    public Buf U64(ulong v) => U32((uint)v).U32((uint)(v >> 32));
    public Buf F32(double v) => U32(BitConverter.SingleToUInt32Bits((float)v));
    public Buf Vec(V3 v) => F32(v.X).F32(v.Y).F32(v.Z);
    public Buf Add(ReadOnlySpan<byte> s) { Room(s.Length); s.CopyTo(_b.AsSpan(Length)); Length += s.Length; return this; }
    public Buf Zero(int n) { Room(n); _b.AsSpan(Length, n).Clear(); Length += n; return this; }
    public Buf Pad(int n) => Zero((n - Length % n) % n);

    public void Set16(int o, int v) => BinaryPrimitives.WriteUInt16LittleEndian(_b.AsSpan(o, 2), (ushort)v);
    public void Set32(int o, uint v) => BinaryPrimitives.WriteUInt32LittleEndian(_b.AsSpan(o, 4), v);
    public void Set32(int o, int v) => Set32(o, (uint)v);
    public void Set64(int o, ulong v) => BinaryPrimitives.WriteUInt64LittleEndian(_b.AsSpan(o, 8), v);
    public void SetF(int o, double v) => Set32(o, BitConverter.SingleToUInt32Bits((float)v));
    public void SetVec(int o, V3 v) { SetF(o, v.X); SetF(o + 4, v.Y); SetF(o + 8, v.Z); }
    public void SetBytes(int o, ReadOnlySpan<byte> s) => s.CopyTo(_b.AsSpan(o, s.Length));
    public ReadOnlySpan<byte> Span => _b.AsSpan(0, Length);
    public byte[] ToArray() => Span.ToArray();
}

/// <summary>Name hashes used by the engines.</summary>
public static class Hash
{
    /// <summary>24 bit name hash of MGS2, MGS3, MPO, MGS4 (Konami's strcode24).</summary>
    public static uint Str24(string s)
    {
        uint h = 0;
        foreach (var c in Encoding.Latin1.GetBytes(s)) h = (((h << 5) | (h >> 19)) + c) & 0xFFFFFF;
        return h == 0 ? 1 : h;
    }

    /// <summary>16 bit name hash of MGS1.</summary>
    public static ushort Str16(string s)
    {
        uint h = 0;
        foreach (var c in Encoding.Latin1.GetBytes(s)) h = (((h << 5) | (h >> 11)) + c) & 0xFFFF;
        return (ushort)h;
    }

    public static uint Crc32(ReadOnlySpan<byte> d) => Crc.Compute(d);
}

static class Crc
{
    static readonly uint[] T = Make();
    static uint[] Make()
    {
        var t = new uint[256];
        for (uint i = 0; i < 256; i++) { uint c = i; for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320 ^ (c >> 1) : c >> 1; t[i] = c; }
        return t;
    }
    public static uint Compute(ReadOnlySpan<byte> d) { uint c = ~0u; foreach (var b in d) c = T[(c ^ b) & 255] ^ (c >> 8); return ~c; }
}
