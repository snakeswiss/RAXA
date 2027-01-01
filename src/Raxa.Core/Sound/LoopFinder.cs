// SPDX-License-Identifier: GPL-2.0-or-later
namespace Raxa.Core.Sound;

/// <summary>
/// Finds the part of a piece that can play on and on. Music repeats itself: two places with the same sound before and after them are looked for,
/// and the jump from the later to the earlier one is not heard. Times are samples.
/// </summary>
public static class LoopFinder
{
    /// <summary>Start: first sample that is played. From, To: the loop. Seam: 0 = not heard, 1 = heard at once.</summary>
    public readonly record struct Loop(int Start, int From, int To, double Seam, bool Whole);

    const int Hop = 1024, Window = 2048, Bands = 36;

    /// <summary>longest: samples that fit, from the first one that is played to the end of the loop.</summary>
    public static Loop Find(SoundFile s, int longest, CancellationToken stop = default)
    {
        int rate = s.Rate; var x = Mono(s); var (a, b) = Sounding(x, rate); int n = b - a; var f = Features(x, out var loud); int frames = f.Length; double med = Median(loud);
        double beat = Beat(x, rate);
        // a piece that is loud at both ends and lasts a whole number of bars was made as a loop
        if (n <= longest && a < rate / 20 && x.Length - b < rate / 20 && Level(x, a, rate / 20) > 0.25 * med && Level(x, b - rate / 20, rate / 20) > 0.25 * med && beat > 0) { double bars = x.Length / (beat * rate) / 4; if (Math.Abs(bars - Math.Round(bars)) < 0.04 && bars > 0.9) return new(0, 0, x.Length, 0.1, true); }

        int min = Math.Max(4, (int)((n < 20L * rate ? 0.3 * n : 10.0 * rate) / Hop)), max = Math.Min(longest, n) / Hop, half = (int)(1.6 * rate / Hop), fa = a / Hop + 1, fb = Math.Min(frames, b / Hop) - 1; if (max <= min) min = Math.Max(2, max / 2); max = Math.Max(max, min + 1);
        // for every length of the loop the best place to start
        var cost = new float[max + 1]; var at = new int[max + 1]; Array.Fill(cost, float.MaxValue); double low = 0.35 * med;
        Parallel.For(min, max + 1, new ParallelOptions { CancellationToken = stop }, lag =>
        {
            int last = fb - lag - half / 2; if (last <= fa) return; var d = new float[frames - lag]; for (int i = fa; i < fb - lag; i++) d[i] = Distance(f[i], f[i + lag]); var run = new double[d.Length + 1]; for (int i = 0; i < d.Length; i++) run[i + 1] = run[i] + d[i];
            for (int i = fa; i < last; i++) { int p = Math.Max(fa, i - half), q = Math.Min(fb - lag, i + half); if (q - p < half) continue; float c = (float)((run[q] - run[p]) / (q - p)); if (loud[i] < low || loud[Math.Min(frames - 1, i + lag)] < low) c += 0.15f; c += 0.02f * (half - (i - p)) / half; if (i - fa + lag > max) c += 0.01f; if (c < cost[lag]) { cost[lag] = c; at[lag] = i; } }
        });
        // off the beat costs a little
        if (beat > 0) for (int l = min; l <= max; l++) if (cost[l] < float.MaxValue) { double k = l * Hop / (beat * rate) / 4, off = Math.Abs(k - Math.Round(k)); cost[l] += (float)(0.06 * Math.Min(1, off * 4)); }
        float best = cost.Skip(min).Min(); if (best == float.MaxValue) return Whole(x, a, b, longest, rate);
        // the longest of the good ones: more music before it repeats
        float good = Math.Max(best * 1.3f, best + 0.015f); int pick = -1; double top = double.MinValue; for (int l = min; l <= max; l++) if (cost[l] <= good) { double v = Math.Log(l) - 0.8 * (cost[l] - best) / (good - best + 1e-6f); if (v > top) { top = v; pick = l; } }
        int from = at[pick] * Hop, to = Fit(x, from, from + pick * Hop, rate); if (to - from > longest) to = from + longest; int start = to - a <= longest ? a : from;
        return new(start, from, to, Math.Min(1, cost[pick] * 1.6), false);
    }

    /// <summary>Seconds of one beat, 0 when there is none.</summary>
    public static double Beat(float[] x, int rate)
    {
        int step = rate / 200, n = x.Length / step; var e = new float[n]; float old = 0; for (int i = 0; i < n; i++) { float s = 0; for (int k = 1; k < step; k++) s += Math.Abs(x[i * step + k] - x[i * step + k - 1]); e[i] = Math.Max(0, MathF.Log(s + 0.05f) - MathF.Log(old + 0.05f)); old = s; } float mean = e.Average(); for (int i = 0; i < n; i++) e[i] -= mean;
        int far = Math.Min(n / 2, 200 * 13); var r = new double[far]; Parallel.For(0, far, l => { double s = 0; for (int i = 0; i + l < n; i++) s += e[i] * e[i + l]; r[l] = s / (n - l); }); if (far < 400 || r[0] <= 0) return 0; double At(double l) { int i = (int)l; return i + 1 < far ? r[i] + (r[i + 1] - r[i]) * (l - i) : 0; }
        double Sum(double t, int m) { double s = 0; for (int k = 1; k <= m; k++) s += At(k * t); return s / m; } double best = 0, beat = 0; for (double t = 60; t <= 160; t += 0.25) { double v = Sum(t, 8) * Math.Exp(-0.5 * Math.Pow(Math.Log2(t / 100) / 0.9, 2)); if (v > best) { best = v; beat = t; } } if (best < 0.02 * r[0]) return 0;
        foreach (int m in new[] { 8, 16, 32 }) { if (m * beat * 1.01 > far) break; double top = double.MinValue, was = beat; for (double t = was - 2.0 / m; t <= was + 2.0 / m; t += 0.1 / m) if (At(m * t) + At(m / 2 * t) is var v && v > top) { top = v; beat = t; } } return beat / 200;
    }

    static Loop Whole(float[] x, int a, int b, int longest, int rate) { int to = Math.Min(b, a + longest); return new(a, a, to, Jump(x, to, a, rate), false); }

    /// <summary>Piece without the silence before and after it.</summary>
    static (int, int) Sounding(float[] x, int rate) { int step = rate / 200; float top = 0; foreach (var v in x) top = Math.Max(top, Math.Abs(v)); int a = 0, b = x.Length; while (a + step < b && Top(x, a, step) < 0.004f * top) a += step; while (b - step > a && Top(x, b - step, step) < 0.004f * top) b -= step; return (a, b); }
    static float Top(float[] x, int at, int n) { float m = 0; for (int i = at; i < at + n; i++) m = Math.Max(m, Math.Abs(x[i])); return m; }
    static double Level(float[] x, int at, int n) { double s = 0; for (int i = Math.Max(0, at); i < Math.Min(x.Length, at + n); i++) s += x[i] * x[i]; return Math.Sqrt(s / n); }
    static double Median(float[] v) { var c = v.Where(x => x > 1e-4).ToArray(); if (c.Length == 0) return 1e-4; Array.Sort(c); return c[c.Length / 2]; }
    static float[] Mono(SoundFile s) { if (s.Channels == 1) return s.Pcm[0]; var o = new float[s.Length]; for (int i = 0; i < o.Length; i++) o[i] = 0.5f * (s.Pcm[0][i] + s.Pcm[1][i]); return o; }

    /// <summary>Spectrum in bands on a log scale for every step of time, and how loud it is there.</summary>
    static float[][] Features(float[] x, out float[] loud)
    {
        int n = Math.Max(1, (x.Length - Window) / Hop + 1); var o = new float[n][]; var l = new float[n]; var w = new float[Window]; for (int i = 0; i < Window; i++) w[i] = 0.5f - 0.5f * MathF.Cos(2 * MathF.PI * i / Window);
        var edge = new int[Bands + 1]; for (int i = 0; i <= Bands; i++) edge[i] = Math.Max(i + 1, (int)Math.Round(3 * Math.Pow(800 / 3.0, (double)i / Bands))); for (int i = 1; i <= Bands; i++) edge[i] = Math.Max(edge[i], edge[i - 1] + 1);
        Parallel.For(0, n, t => { var re = new float[Window]; var im = new float[Window]; for (int i = 0; i < Window; i++) re[i] = (t * Hop + i < x.Length ? x[t * Hop + i] : 0) * w[i]; Fourier(re, im); var v = new float[Bands]; double all = 0; for (int b = 0; b < Bands; b++) { float e = 0; for (int k = edge[b]; k < edge[b + 1]; k++) e += re[k] * re[k] + im[k] * im[k]; all += e; v[b] = MathF.Log(e / (edge[b + 1] - edge[b]) + 1e-5f); } o[t] = v; l[t] = (float)Math.Sqrt(all * 2 / Window / Window * 2.67); });
        // each band beside its own middle and spread, so that quiet bands count as much as loud ones
        for (int b = 0; b < Bands; b++) { double m = 0, q = 0; for (int t = 0; t < n; t++) { m += o[t][b]; q += o[t][b] * o[t][b]; } m /= n; double sd = Math.Sqrt(Math.Max(1e-6, q / n - m * m)) * 8; for (int t = 0; t < n; t++) o[t][b] = (float)((o[t][b] - m) / sd); } loud = l; return o;
    }
    static float Distance(float[] a, float[] b) { var d = System.Numerics.Vector<float>.Zero; int w = System.Numerics.Vector<float>.Count, i = 0; float s = 0; for (; i <= Bands - w; i += w) { var v = new System.Numerics.Vector<float>(a, i) - new System.Numerics.Vector<float>(b, i); d += v * v; } s = System.Numerics.Vector.Sum(d); for (; i < Bands; i++) s += (a[i] - b[i]) * (a[i] - b[i]); return s / 1.1f; }

    /// <summary>Moves the end so that the beat goes on without a stumble.</summary>
    static int Fit(float[] x, int from, int to, int rate)
    {
        // rise of the loudness in short steps, then the wave itself when it is the same
        int step = Math.Max(1, rate / 1000), reach = 60, len = 3 * 1000; float[] Rise(int at) { var o = new float[len]; float old = 0; for (int i = 0; i < len; i++) { int p = at + (i - len / 2) * step; float e = 0; if (p >= 0 && p + 4 * step < x.Length) for (int k = 0; k < 4 * step; k++) { float d = x[p + k] - (p + k > 0 ? x[p + k - 1] : 0); e += Math.Abs(x[p + k]) + 2 * Math.Abs(d); } o[i] = Math.Max(0, e - old); old = e; } return o; }
        var a = Rise(from); var b = Rise(to); double best = -1; int shift = 0; for (int s = -reach; s <= reach; s++) { double c = 0, p = 1e-9, q = 1e-9; for (int i = reach; i < len - reach; i++) { c += a[i] * b[i + s]; p += a[i] * a[i]; q += b[i + s] * b[i + s]; } c /= Math.Sqrt(p * q); c -= 0.0005 * Math.Abs(s); if (c > best) { best = c; shift = s; } } int mid = to + shift * step;
        int half = rate / 2, r = 3 * step; best = 0; int fine = 0; for (int s = -r; s <= r; s++) { double c = 0, p = 1e-9, q = 1e-9; for (int i = -half; i < half; i += 2) { int u = from + i, v = mid + s + i; if (u < 0 || v >= x.Length) continue; c += x[u] * x[v]; p += x[u] * x[u]; q += x[v] * x[v]; } c /= Math.Sqrt(p * q); if (c > best) { best = c; fine = s; } } return Math.Min(x.Length, best > 0.35 ? mid + fine : mid);
    }

    /// <summary>How hard the spectrum jumps from one place to another, beside the jumps that the music makes itself: 0.9 = harder than nine of ten.</summary>
    public static double Jump(float[] x, int end, int start, int rate)
    {
        const int N = 1024; var w = new float[N]; for (int i = 0; i < N; i++) w[i] = 0.5f - 0.5f * MathF.Cos(2 * MathF.PI * i / N); float[] Spec(Func<int, float> at) { var re = new float[N]; var im = new float[N]; for (int i = 0; i < N; i++) re[i] = at(i) * w[i]; Fourier(re, im); var o = new float[N / 2]; for (int k = 0; k < N / 2; k++) o[k] = MathF.Sqrt(re[k] * re[k] + im[k] * im[k]); return o; }
        float Get(int i) => i >= 0 && i < x.Length ? x[i] : 0; double Flux(float[] a, float[] b) { double s = 0, t = 1e-3; for (int k = 1; k < a.Length; k++) { s += Math.Max(0, b[k] - a[k]); t += a[k] + b[k]; } return s / t; }
        float Loop(int i) => i < 0 ? Get(end + i) : Get(start + i); var seam = Enumerable.Range(-4, 8).Max(k => { int p = k * N / 4; return Flux(Spec(i => Loop(p - N / 2 + i)), Spec(i => Loop(p + i))); });
        int lo = Math.Min(start, end), hi = Math.Max(start, end), count = 120; var all = new double[count]; Parallel.For(0, count, j => { int p = lo + (int)((long)(hi - lo - 4 * N) * j / count) + N; all[j] = Enumerable.Range(0, 8).Max(k => { int q = p + k * N / 4; return Flux(Spec(i => Get(q - N / 2 + i)), Spec(i => Get(q + i))); }); }); return all.Count(v => v < seam) / (double)count;
    }

    static void Fourier(float[] re, float[] im)
    {
        int n = re.Length; for (int i = 1, j = 0; i < n; i++) { int bit = n >> 1; for (; (j & bit) != 0; bit >>= 1) j ^= bit; j ^= bit; if (i < j) (re[i], re[j]) = (re[j], re[i]); }
        for (int len = 2; len <= n; len <<= 1) { double a = -2 * Math.PI / len; var c = new float[len / 2]; var s = new float[len / 2]; for (int k = 0; k < len / 2; k++) { c[k] = (float)Math.Cos(a * k); s[k] = (float)Math.Sin(a * k); } for (int i = 0; i < n; i += len) for (int k = 0; k < len / 2; k++) { int p = i + k, q = p + len / 2; float r = re[q] * c[k] - im[q] * s[k], t = re[q] * s[k] + im[q] * c[k]; re[q] = re[p] - r; im[q] = im[p] - t; re[p] += r; im[p] += t; } }
    }
}
