// SPDX-License-Identifier: GPL-2.0-or-later
namespace Raxa.Core.Sound;

/// <summary>A set of Huffman codes: code and length for each symbol, length 0 = the set has no such symbol.</summary>
sealed class Codes
{
    public readonly ushort[] Code = new ushort[256]; public readonly byte[] Len = new byte[256];
    public Codes(ReadOnlySpan<sbyte> counts, ReadOnlySpan<sbyte> symbols)
    {
        uint at = 0; int k = 0; for (int l = 1; l <= 12; l++) for (int i = 0; i < (byte)counts[l - 1]; i++) { int s = (byte)symbols[k++]; Code[s] = (ushort)(at >> 32 - l); Len[s] = (byte)l; at += 1u << 32 - l; } Count = k;
    }
    public int Count { get; }
}

/// <summary>Tables of the ATRAC3plus format, as published in FFmpeg.</summary>
static class AtracTables
{
    public readonly record struct Spec(int Group, int Coefs, int Bits, bool Signed);

    public static readonly int[] Pos = [0, 16, 32, 48, 64, 80, 96, 112, 128, 160, 192, 224, 256, 288, 320, 352, 384, 448, 512, 576, 640, 704, 768, 896, 1024, 1152, 1280, 1408, 1536, 1664, 1792, 1920, 2048];
    public static readonly int[] Band = new int[32], BandUnit = [0, 8, 12, 16, 18, 20, 22, 23, 24, 25, 26, 27, 28, 29, 30, 31, 32], PowerGroup = [0, 1, 1, 2, 2, 2, 3, 3, 3, 3, 3, 4, 4, 4, 4, 4], PowerGroups = new int[16], Top = [0, 1, 2, 3, 5, 7, 15, 31];
    public static readonly float[] Sf = new float[64], Mant = [0, 0.74801636f, 0.44882202f, 0.32058716f, 0.20400238f, 0.1496048f, 0.07239151f, 0.035619736f], Power = [3.96875f, 3.15625f, 2.5f, 2, 1.59375f, 1.25f, 1, 0.78125f, 0.625f, 0.5f, 0.40625f, 0.3125f, 0.25f, 0.1875f, 0.15625f, 0];
    public static readonly Codes[] Spectrum = new Codes[112], Word = new Codes[4], Table = new Codes[4], Scale = new Codes[8], Gain = new Codes[11]; public static readonly Spec[] Specs = new Spec[112];
    public static readonly sbyte[] WordWeights, ScaleWeights, Segment, WordShapes, ScaleShapes; public static readonly float[] Fir1, Fir2, Noise;

    static AtracTables()
    {
        using var s = typeof(AtracTables).Assembly.GetManifestResourceStream("atrac.bin")!; var b = new byte[s.Length]; s.ReadExactly(b); int o = 0;
        sbyte[] Take(int n) { var r = new sbyte[n]; Buffer.BlockCopy(b, o, r, 0, n); o += n; return r; } float[] Floats(int n) { var r = new float[n]; Buffer.BlockCopy(b, o, r, 0, 4 * n); o += 4 * n; return r; }
        var sc = Take(112 * 12); var sx = Take(8366); var st = Take(448); int k = 0;
        for (int i = 0; i < 112; i++) { var c = sc.AsSpan(12 * i, 12); if (c[0] >= 0) { Spectrum[i] = new(c, sx.AsSpan(k)); k += Spectrum[i].Count; } else Spectrum[i] = Spectrum[-c[0]]; Specs[i] = new(st[4 * i], st[4 * i + 1], st[4 * i + 2], st[4 * i + 3] != 0); }
        var wc = Take(48); var cc = Take(48); var wx = Take(52); k = 0; for (int i = 0; i < 4; i++) { Word[i] = new(wc.AsSpan(12 * i, 12), wx.AsSpan(k)); k += Word[i].Count; Table[i] = new(cc.AsSpan(12 * i, 12), wx.AsSpan(k)); k += Table[i].Count; }
        var fc = Take(96); var fx = Take(316); k = 0; for (int i = 0; i < 8; i++) { Scale[i] = new(fc.AsSpan(12 * i, 12), fx.AsSpan(k)); k += Scale[i].Count; }
        WordWeights = Take(192); ScaleWeights = Take(64); Segment = Take(32); WordShapes = Take(1152); ScaleShapes = Take(576);
        var gc = Take(132); var gx = Take(237); k = 0; for (int i = 0; i < 11; i++) { Gain[i] = new(gc.AsSpan(12 * i, 12), gx.AsSpan(k)); k += Gain[i].Count; }
        Fir1 = Floats(192); Fir2 = Floats(192); Noise = Floats(1024);
        for (int i = 0; i < 64; i++) Sf[i] = MathF.Pow(2, (i - 16 + 0.501783948f) / 3); for (int i = 0; i < 32; i++) Band[i] = Array.FindIndex(BandUnit, 1, u => u > i) - 1; for (int i = 0; i < 16; i++) PowerGroups[i] = PowerGroup[i] + 1;
    }
}

/// <summary>Bits, highest first.</summary>
sealed class BitWriter(int bytes)
{
    public readonly byte[] Data = new byte[bytes]; public int Pos; public bool Over;
    public void Put(int v, int n) { for (int i = n - 1; i >= 0; i--) { if (Pos >= 8 * Data.Length) { Over = true; return; } if ((v >> i & 1) != 0) Data[Pos >> 3] |= (byte)(0x80 >> (Pos & 7)); Pos++; } }
    public void Put(Codes c, int s) => Put(c.Code[s], c.Len[s]);
}
