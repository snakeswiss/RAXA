// SPDX-License-Identifier: GPL-2.0-or-later
using System.Numerics;

namespace Raxa.Core.Sound;

/// <summary>Filter bank and transform of ATRAC3plus: 16 bands of 128 samples for each frame of 2048.</summary>
static class AtracSignal
{
    public const int Frame = 2048, Bands = 16, Len = 128, Taps = 384, FilterDelay = Taps - 16;
    /// <summary>Response of the decoder's filter bank to one sample in each band.</summary>
    static readonly float[][] Synthesis = Responses();
    static readonly float[][] Inverse = MakeInverse(), Forward = MakeForward();
    public static readonly float[] Sine = [.. Enumerable.Range(0, Len).Select(i => MathF.Sin((i + 0.5f) * MathF.PI / 256))], Steep = [.. Enumerable.Range(0, Len).Select(i => i < 32 ? 0 : i >= 96 ? 1 : MathF.Sin((i - 32 + 0.5f) * MathF.PI / 128))];

    static float[][] Responses()
    {
        var r = new float[Bands][]; for (int k = 0; k < Bands; k++)
        {
            var t = new float[Taps]; var p = new Pqf(); var x = new float[Bands]; var y = new float[16]; for (int s = 0; s < Taps / 16; s++) { Array.Clear(x); if (s == 0) x[k] = 1; p.Step(x, y); y.CopyTo(t, 16 * s); } r[k] = t;
        }
        return r;
    }

    static float[][] MakeInverse()
    {
        var m = new float[256][]; for (int n = 0; n < 256; n++) m[n] = new float[Len]; double ph = Math.PI / 512;
        for (int i = 0; i < 64; i++) for (int j = 0; j < Len; j++) { m[64 + i][j] = (float)-Math.Cos((2 * j + 1) * ph * (255 - 2 * i)); m[128 + i][j] = (float)Math.Cos((2 * j + 1) * ph * (385 + 2 * i)); }
        for (int i = 0; i < 64; i++) for (int j = 0; j < Len; j++) { m[i][j] = -m[127 - i][j]; m[255 - i][j] = m[128 + i][j]; } return m;
    }
    static float[][] MakeForward() { var m = new float[Len][]; for (int k = 0; k < Len; k++) { m[k] = new float[256]; for (int n = 0; n < 256; n++) m[k][n] = Inverse[n][k] / 64; } return m; }

    public static float Dot(ReadOnlySpan<float> a, ReadOnlySpan<float> b)
    {
        int w = Vector<float>.Count, i = 0; var s = Vector<float>.Zero; for (; i <= a.Length - w; i += w) s += new Vector<float>(a[i..]) * new Vector<float>(b[i..]); float r = Vector.Sum(s); for (; i < a.Length; i++) r += a[i] * b[i]; return r;
    }

    /// <summary>Band signals in the scale of the format: blocks of 16 input samples become one sample in each band.</summary>
    public static float[][] Split(float[] x, int blocks, int bands)
    {
        var o = new float[bands][]; var pad = new float[FilterDelay + Math.Max(x.Length, 16 * blocks) + 16]; x.CopyTo(pad, FilterDelay);
        Parallel.For(0, bands, k => { var r = new float[blocks]; var g = Synthesis[k]; for (int m = 0; m < blocks; m++) r[m] = Dot(g, pad.AsSpan(16 * m, Taps)) * Scale; o[k] = r; }); return o;
    }
    /// <summary>Makes analysis and synthesis together give back what went in.</summary>
    static readonly float Scale = Calibrate();
    static float Calibrate() { double e = 0; for (int n = 0; n < Taps; n++) for (int k = 0; k < Bands; k++) e += (double)Synthesis[k][n] * Synthesis[k][n]; return (float)(16 / e); }

    /// <summary>256 windowed samples to 128 lines.</summary>
    public static void Transform(ReadOnlySpan<float> x, Span<float> lines, int band) { for (int k = 0; k < Len; k++) lines[(band & 1) != 0 ? Len - 1 - k : k] = Dot(Forward[k], x); }
    public static void Back(ReadOnlySpan<float> lines, Span<float> x, int band)
    {
        Span<float> t = stackalloc float[Len]; for (int k = 0; k < Len; k++) t[k] = lines[(band & 1) != 0 ? Len - 1 - k : k]; for (int n = 0; n < 256; n++) x[n] = Dot(Inverse[n], t);
    }

    /// <summary>The decoder's filter bank.</summary>
    public sealed class Pqf
    {
        static readonly float[][] C = MakeC(); readonly float[,] _a = new float[24, 8], _b = new float[24, 8]; int _pos;
        static float[][] MakeC() { var m = new float[16][]; double ph = Math.PI / 64; for (int i = 0; i < 16; i++) m[i] = new float[16]; for (int i = 0; i < 8; i++) for (int j = 0; j < 16; j++) { m[i][j] = (float)(Math.Cos((2 * j + 1) * ph * (31 - 2 * i)) / 1024); m[i + 8][j] = (float)(-Math.Cos((2 * j + 1) * ph * (49 + 2 * i)) / 1024); } return m; }
        public void Step(ReadOnlySpan<float> x, Span<float> y)
        {
            for (int i = 0; i < 8; i++) { _a[_pos, i] = Dot(C[i + 8], x); _b[_pos, i] = Dot(C[7 - i], x); } y[..16].Clear(); int p = _pos, n = (p + 1) % 24; var f1 = AtracTables.Fir1; var f2 = AtracTables.Fir2;
            for (int t = 0; t < 12; t++) { for (int i = 0; i < 8; i++) { y[i] += _a[p, i] * f1[16 * t + i] + _b[n, i] * f2[16 * t + i]; y[i + 8] += _a[p, 7 - i] * f1[16 * t + i + 8] + _b[n, 7 - i] * f2[16 * t + i + 8]; } p = (n + 1) % 24; n = (p + 1) % 24; } _pos = (_pos + 23) % 24;
        }
    }
}
