// SPDX-License-Identifier: GPL-2.0-or-later
namespace Raxa.Core.Sound;

/// <summary>How loud an error may be before it is heard beside the music.</summary>
static class Hearing
{
    const double Hz = 22050.0 / 2048; static double Bark(double f) => 13 * Math.Atan(0.00076 * f) + 3.5 * Math.Atan(f / 7500 * (f / 7500));
    static readonly int[] Edge = Edges(); static readonly float[][] Spread = Spreads(); static readonly float[] Quiet = [.. Enumerable.Range(0, 2048).Select(k => { double f = Math.Max(30, (k + 0.5) * Hz) / 1000; return (float)(Math.Pow(10, (Math.Min(110, 3.64 * Math.Pow(f, -0.8) - 6.5 * Math.Exp(-0.6 * (f - 3.3) * (f - 3.3)) + 0.001 * f * f * f * f) - 96) / 10) * 5.4e8); })];

    static int[] Edges() { var l = new List<int> { 0 }; while (l[^1] < 2048) { int a = l[^1], b = a + 3; while (b < 2048 && Bark((b + 0.5) * Hz) - Bark((a + 0.5) * Hz) < 0.4) b++; l.Add(Math.Min(b, 2048)); } return [.. l]; }
    static float[][] Spreads()
    {
        int n = Edge.Length - 1; var z = Enumerable.Range(0, n).Select(i => Bark((Edge[i] + Edge[i + 1]) / 2.0 * Hz)).ToArray(); var m = new float[n][];
        for (int i = 0; i < n; i++) { m[i] = new float[n]; double sum = 0; for (int j = 0; j < n; j++) { double d = z[i] - z[j]; double v = Math.Pow(10, (d >= 0 ? -11 * d : 27 * d) / 10); m[i][j] = (float)v; sum += v; } for (int j = 0; j < n; j++) m[i][j] /= (float)sum; } return m;
    }

    /// <summary>Energy for each line that stays hidden, for every unit of the spectrum.</summary>
    public static float[] Threshold(float[] x, int units)
    {
        int n = Edge.Length - 1; var p = new float[2048]; for (int k = 0; k < 2048; k++) { float d = (k < 2047 ? x[k + 1] : 0) - (k > 0 ? x[k - 1] : 0); p[k] = x[k] * x[k] + 0.5f * d * d + 1e-3f; }
        Span<float> e = stackalloc float[n], tone = stackalloc float[n], t = stackalloc float[n];
        for (int i = 0; i < n; i++) { int a = Edge[i], b = Edge[i + 1], a1 = Math.Max(0, a - 4), b1 = Math.Min(2048, b + 4); float s = 0, l = 0, w = 0; for (int k = a; k < b; k++) s += p[k]; for (int k = a1; k < b1; k++) { l += MathF.Log10(p[k]); w += p[k]; } e[i] = s / (b - a); tone[i] = Math.Clamp(10 * (MathF.Log10(w / (b1 - a1)) - l / (b1 - a1)) / 14 - 0.15f, 0, 1); }
        for (int i = 0; i < n; i++) { var m = Spread[i]; float s = 0, c = 0; for (int j = 0; j < n; j++) { s += m[j] * e[j]; c += m[j] * e[j] * tone[j]; } float a = s > 0 ? c / s : 0; t[i] = s * MathF.Pow(10, -(a * 18 + (1 - a) * 6) / 10); }
        var line = new float[2048]; for (int i = 0; i < n; i++) for (int k = Edge[i]; k < Edge[i + 1]; k++) line[k] = 1 / Math.Max(t[i], Quiet[k]);
        var o = new float[units]; for (int u = 0; u < units; u++) { float s = 0; for (int k = AtracTables.Pos[u]; k < AtracTables.Pos[u + 1]; k++) s += line[k]; o[u] = (AtracTables.Pos[u + 1] - AtracTables.Pos[u]) / s; } return o;
    }
}
