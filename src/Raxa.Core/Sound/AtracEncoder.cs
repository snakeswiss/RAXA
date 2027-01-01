// SPDX-License-Identifier: GPL-2.0-or-later
using static Raxa.Core.Sound.AtracTables;

namespace Raxa.Core.Sound;

/// <summary>
/// Writes ATRAC3plus, the sound format of the PSP, in frames of a fixed size. The bits of a frame go where the ear would hear the error most:
/// every unit of the spectrum is tried with all step sizes and code tables, and one price for a bit decides over the whole frame.
/// </summary>
public sealed class AtracEncoder(int channels, int frameBytes)
{
    public const int Frame = AtracSignal.Frame, Delay = Frame + AtracSignal.FilterDelay;
    const int Len = AtracSignal.Len;
    /// <summary>Units of the spectrum in use; 27 reach 16.5 kHz, as in the music of the game.</summary>
    public int Units { get; init; } = 27;
    int Bands => Band[Units - 1] + 1;

    struct Choice { public byte Word, Scale, TableA, TableB; public int BitsA, BitsB; public float Error, Error2; public sbyte Shift; public short[] Q; }
    sealed class Gains { public int[] Level = [], Place = []; public int Points => Level.Length; public bool Same(Gains o) => Level.AsSpan().SequenceEqual(o.Level) && Place.AsSpan().SequenceEqual(o.Place); }
    static readonly Gains NoGain = new();

    /// <summary>pcm: one array for each channel, 44100 Hz, -1 to 1. Gives the frames and what a decoder makes of them; the sound starts there after Delay samples.</summary>
    public (byte[] Data, float[][] Heard) Encode(float[][] pcm, int frames)
    {
        int nb = Bands, blocks = Len * (frames + 1); var band = new float[channels][][]; for (int c = 0; c < channels; c++) band[c] = AtracSignal.Split(pcm[c], blocks, nb);
        var gain = new Gains[channels][][]; for (int c = 0; c < channels; c++) gain[c] = new Gains[frames][]; FindGains(band, gain, frames);
        var lines = new float[channels][][]; for (int c = 0; c < channels; c++) { lines[c] = new float[frames][]; int ch = c; Parallel.For(0, frames, f => lines[ch][f] = Lines(band[ch], gain[ch], f)); }
        var data = new byte[frames * frameBytes]; var back = new float[frames][][];
        Parallel.For(0, frames, f => { var x = new float[channels][]; var g = new Gains[channels][]; var t = new float[channels][]; for (int c = 0; c < channels; c++) { x[c] = lines[c][f]; g[c] = gain[c][f]; t[c] = Hearing.Threshold(x[c], Units); } var (b, r) = new FrameCoder(this, x, t, g, [.. Enumerable.Range(0, channels).Select(c => f > 0 ? gain[c][f - 1] : Enumerable.Repeat(NoGain, Bands).ToArray())]).Run(); b.CopyTo(data, f * frameBytes); back[f] = r; });
        return (data, Decode(back, gain, frames));
    }

    /// <summary>Loudest sample in each of the 32 steps of a region.</summary>
    static void Shape(float[] s, int at, Span<float> e) { for (int i = 0; i < 32; i++) { float m = 0; for (int j = 0; j < 4; j++) { int p = at + 4 * i + j; if (p >= 0 && p < s.Length) m = Math.Max(m, Math.Abs(s[p])); } e[i] = m; } }

    void FindGains(float[][][] band, Gains[][][] gain, int frames)
    {
        int nb = Bands; for (int c = 0; c < channels; c++) for (int f = 0; f < frames; f++) { gain[c][f] = new Gains[nb]; Array.Fill(gain[c][f], NoGain); }
        // low bands for themselves, all bands above 5.5 kHz together
        Parallel.For(0, frames, f =>
        {
            Span<float> e = stackalloc float[32], p = stackalloc float[32], t = stackalloc float[32]; for (int c = 0; c < channels; c++) for (int b = 0; b < Math.Min(4, nb); b++) { Shape(band[c][b], Len * f, e); Shape(band[c][b], Len * (f - 1), p); gain[c][f][b] = Attack(p, e, b == 0 ? 6 : 3); }
            if (nb <= 4) return; e.Clear(); p.Clear(); for (int c = 0; c < channels; c++) for (int b = 4; b < nb; b++) { Shape(band[c][b], Len * f, t); for (int i = 0; i < 32; i++) e[i] += t[i]; Shape(band[c][b], Len * (f - 1), t); for (int i = 0; i < 32; i++) p[i] += t[i]; }
            var g = Attack(p, e, 2); for (int c = 0; c < channels; c++) for (int b = 4; b < nb; b++) gain[c][f][b] = g;
        });
    }

    /// <summary>Where a region gets loud or quiet at once, both parts are stored about equally loud, so that the noise of the loud one does not spread into the quiet one.</summary>
    static Gains Attack(ReadOnlySpan<float> before, ReadOnlySpan<float> e, float least)
    {
        float old = 1; foreach (var v in before) old = Math.Max(old, v); Span<float> after = stackalloc float[33]; after[32] = 1; for (int i = 31; i >= 0; i--) after[i] = Math.Max(after[i + 1], e[i]);
        float m = old, best = least; int rise = -1, fall = -1; for (int i = 3; i < 32; i++) { m = Math.Max(m, e[i - 3]); float r = after[i] / m; if (r > best && e[i] > 0.3f * after[i]) { best = r; rise = i; } }
        int up = rise < 0 ? 0 : Math.Clamp((int)MathF.Log2(best), 1, 6), down = 0; m = rise < 0 ? old : e[rise]; best = 5; for (int i = rise < 0 ? 1 : rise + 2; i < 31; i++) { m = Math.Max(m, e[i - 1]); float r = m / after[i]; if (r > best * (1 + 0.02f * i)) { best = r; fall = i; } } if (fall >= 0) down = Math.Clamp((int)MathF.Log2(best) - 1, 1, 3);
        if (rise < 0 && fall < 0) return NoGain; if (fall < 0) return new() { Level = [6 + up], Place = [rise - 2] }; if (rise < 0) return new() { Level = [6 - down], Place = [fall] }; return new() { Level = [6 + up - down, 6 - down], Place = [rise - 2, fall] };
    }

    /// <summary>What the decoder multiplies sample i of a region with.</summary>
    static float GainAt(Gains g, int i)
    {
        for (int k = 0; k < g.Points; k++) { int at = 4 * g.Place[k]; if (i < at) return MathF.Pow(2, 6 - g.Level[k]); if (i < at + 4) { int next = k + 1 < g.Points ? g.Level[k + 1] : 6; return MathF.Pow(2, 6 - g.Level[k] + (g.Level[k] - next) * (i - at) / 4f); } } return 1;
    }

    float[] Lines(float[][] band, Gains[][] gain, int f)
    {
        var o = new float[Frame]; Span<float> x = stackalloc float[256]; var w = AtracSignal.Sine;
        for (int b = 0; b < band.Length; b++)
        {
            var g = gain[f][b]; var q = f > 0 ? gain[f - 1][b] : NoGain; float first = GainAt(g, 0); var s = band[b];
            for (int i = 0; i < Len; i++) { int p = Len * (f - 1) + i; x[i] = (p >= 0 ? s[p] : 0) / GainAt(q, i) / first * w[i]; x[Len + i] = s[Len * f + i] / GainAt(g, i) * w[Len - 1 - i]; } AtracSignal.Transform(x, o.AsSpan(Len * b, Len), b);
        }
        return o;
    }

    float[][] Decode(float[][][] back, Gains[][][] gain, int frames)
    {
        var o = new float[channels][]; int nb = Bands; Parallel.For(0, channels, c =>
        {
            var y = new float[frames * Frame]; var p = new AtracSignal.Pqf(); var hold = new float[nb][]; for (int b = 0; b < nb; b++) hold[b] = new float[Len]; var t = new float[nb][]; for (int b = 0; b < nb; b++) t[b] = new float[Len]; var x = new float[256]; var w = AtracSignal.Sine; var s = new float[16];
            for (int f = 0; f < frames; f++)
            {
                for (int b = 0; b < nb; b++) { AtracSignal.Back(back[f][c].AsSpan(Len * b, Len), x, b); var q = f > 0 ? gain[c][f - 1][b] : NoGain; float first = GainAt(gain[c][f][b], 0); for (int i = 0; i < Len; i++) { t[b][i] = (x[i] * w[i] * first + hold[b][i]) * GainAt(q, i); hold[b][i] = x[Len + i] * w[Len - 1 - i]; } }
                for (int i = 0; i < Len; i++) { for (int b = 0; b < nb; b++) s[b] = t[b][i]; p.Step(s, y.AsSpan(f * Frame + 16 * i, 16)); }
            }
            o[c] = y;
        }); return o;
    }

    /// <summary>One frame.</summary>
    sealed class FrameCoder(AtracEncoder e, float[][] x, float[][] thr, Gains[][] gain, Gains[][] last)
    {
        readonly int _ch = x.Length, _nu = e.Units, _nb = e.Bands; readonly bool[] _swap = new bool[16], _turn = new bool[16];
        List<Choice>[][] _own = [], _both = []; Choice[][] _take = []; bool[] _shared = []; int[] _type = []; int[][] _word = [], _scale = [], _table = []; int _used;
        int[][] _power = [];

        public (byte[] Data, float[][] Back) Run()
        {
            _own = new List<Choice>[_ch][]; for (int c = 0; c < _ch; c++) _own[c] = new List<Choice>[_nu]; _both = [new List<Choice>[_nu]]; if (_ch == 2) Sides();
            for (int u = 0; u < _nu; u++) { int a = Pos[u], n = Pos[u + 1] - a; for (int c = 0; c < _ch; c++) _own[c][u] = Try(x[c].AsSpan(a, n), thr[c][u], u); if (_ch == 2) _both[0][u] = TryShared(u); }
            float lo = 1e-7f, hi = 1e5f; byte[]? good = null; float[][]? back = null;
            for (int it = 0; it < 22; it++) { float l = MathF.Sqrt(lo * hi); Decide(l); var w = Write(); if (w.Over) lo = l; else { hi = l; good = w.Data; back = Back(); } if (hi / lo < 1.02f) break; }
            if (good == null) { Decide(float.MaxValue); good = Write().Data; back = Back(); } return (good, back!);
        }

        /// <summary>The louder side of each band leads; an opposite phase is turned.</summary>
        void Sides()
        {
            for (int b = 0; b < _nb; b++)
            {
                double l = 0, r = 0, m = 0; for (int i = Len * b; i < Len * b + Len; i++) { l += x[0][i] * x[0][i]; r += x[1][i] * x[1][i]; m += x[0][i] * x[1][i]; }
                _swap[b] = r > 1.5 * l; _turn[b] = m < 0; if (_swap[b]) { for (int i = Len * b; i < Len * b + Len; i++) (x[0][i], x[1][i]) = (x[1][i], x[0][i]); for (int u = BandUnit[b]; u < Math.Min(_nu, BandUnit[b + 1]); u++) (thr[0][u], thr[1][u]) = (thr[1][u], thr[0][u]); }
                // the decoder turns the right side, which leads in a swapped band
                if (_turn[b]) { int c = _swap[b] ? 0 : 1; for (int i = Len * b; i < Len * b + Len; i++) x[c][i] = -x[c][i]; }
            }
        }

        /// <summary>Part of the lost energy that counts where noise takes its place.</summary>
        static float Lost(int u) => u < 8 ? 1 : u < 16 ? 0.7f : 0.5f;

        List<Choice> Try(ReadOnlySpan<float> v, float t, int u)
        {
            var o = new List<Choice>(); float max = 0, sum = 0; foreach (var a in v) { max = Math.Max(max, Math.Abs(a)); sum += a * a; } o.Add(new Choice { Error = sum / t, Q = [] }); if (max < 1e-3f) return o;
            for (int w = 1; w <= 7; w++)
            {
                float round = w <= 2 ? 0.35f : w <= 4 ? 0.4f : 0.45f, top = Top[w]; int s0 = 0; while (s0 < 63 && max / (Sf[s0] * Mant[w]) + round >= top + 1) s0++; int more = w == 1 ? 5 : w >= 6 ? 3 : 2;
                for (int s = s0; s < Math.Min(64, s0 + more); s++) { var q = new short[v.Length]; float d = Sf[s] * Mant[w], err = 0, lost = 0; for (int i = 0; i < q.Length; i++) { float a = Math.Abs(v[i]); int k = (int)(a / d + round); if (k == 0) lost += a * a; else { float z = a - k * d; err += z * z; q[i] = (short)(v[i] < 0 ? -k : k); } } var c = new Choice { Word = (byte)w, Scale = (byte)s, Error = (err + Lost(u) * lost) / t, Q = q }; Price(ref c, q); o.Add(c); }
            }
            return o;
        }

        /// <summary>One spectrum for both sides, each with its own loudness.</summary>
        List<Choice> TryShared(int u)
        {
            int a = Pos[u], n = Pos[u + 1] - a; double l = 0, r = 0, m = 0; for (int i = a; i < a + n; i++) { l += x[0][i] * x[0][i]; r += x[1][i] * x[1][i]; m += x[0][i] * x[1][i]; } if (l + r < 1e-3) return []; if (m < 0) m = 0;
            double th = 0.5 * Math.Atan2(2 * m, l - r), c = Math.Cos(th), s = Math.Sin(th); var v = new float[n]; double em = 0; for (int i = 0; i < n; i++) { v[i] = (float)(c * x[0][a + i] + s * x[1][a + i]); em += v[i] * v[i]; } if (em < 1e-3) return [];
            float near = u < 8 ? 1 : u < 12 ? 0.8f : u < 16 ? 0.45f : u < 18 ? 0.2f : 0.08f; double g0 = Math.Sqrt(l / em) * (1 - near) + near * c, g1 = Math.Sqrt(r / em) * (1 - near) + near * s; if (g0 < 1e-4) return []; for (int i = 0; i < n; i++) v[i] *= (float)g0; float ratio = (float)(g1 / g0); int shift = ratio < 1e-3f ? -30 : Math.Clamp((int)MathF.Round(3 * MathF.Log2(ratio)), -30, 30); float side = MathF.Pow(2, shift / 3f);
            var list = Try(v, 1, u); list.RemoveAt(0); var o = new List<Choice>();
            foreach (var k in list)
            {
                if (k.Scale + shift is < 0 or > 63) continue; float d = Sf[k.Scale] * Mant[k.Word]; double e0 = 0, e1 = 0; for (int i = 0; i < n; i++) { double y = k.Q[i] * d, z0 = x[0][a + i] - y, z1 = x[1][a + i] - y * side, w = v[i] - y; double lost = k.Q[i] == 0 ? Lost(u) : 1; e0 += lost * (near * z0 * z0 + (1 - near) * w * w); e1 += lost * (near * z1 * z1 + (1 - near) * w * w * side * side); }
                var j = k; j.Shift = (sbyte)shift; j.Error = (float)(e0 / thr[0][u] + e1 / thr[1][u]); o.Add(j);
            }
            return o;
        }

        /// <summary>Cheapest code table of both sets.</summary>
        static void Price(ref Choice c, short[] q)
        {
            for (int type = 0; type < 2; type++)
            {
                int best = int.MaxValue, at = 0; for (int k = 0; k < 8; k++) { int i = (type * 8 + k) * 7 + c.Word - 1; int b = Cost(q, Spectrum[i], Specs[i], best); if (b < best) { best = b; at = k; } }
                if (type == 0) { c.BitsA = best; c.TableA = (byte)at; } else { c.BitsB = best; c.TableB = (byte)at; }
            }
        }
        static int Pack(short[] q, int p, Spec s, out int signs) { int v = 0; signs = 0; int mask = (1 << s.Bits) - 1; for (int i = 0; i < s.Coefs; i++) { int k = q[p + i]; if (!s.Signed && k != 0) { signs++; k = Math.Abs(k); } v |= (k & mask) << i * s.Bits; } return v; }
        static int Cost(short[] q, Codes h, Spec s, int limit)
        {
            int b = 0, step = s.Group * s.Coefs; for (int p = 0; p < q.Length; p += step)
            {
                if (s.Group > 1) { b++; bool any = false; for (int i = 0; i < step; i++) if (q[p + i] != 0) { any = true; break; } if (!any) continue; }
                for (int j = 0; j < s.Group; j++) { int v = Pack(q, p + j * s.Coefs, s, out int g); int l = h.Len[v]; if (l == 0) return int.MaxValue; b += l + g; } if (b >= limit) return int.MaxValue;
            }
            return b;
        }

        const int UnitBits = 7;
        void Decide(float price)
        {
            float best = float.MaxValue; Choice[][]? take = null; bool[]? shared = null; int[] type = [];
            (Choice c, float j) Least(List<Choice> l, int t) { Choice k = default; float m = float.MaxValue; foreach (var c in l) { float j = c.Error + price * (c.Word == 0 ? 0 : (t == 0 ? c.BitsA : c.BitsB) + UnitBits); if (j < m) { m = j; k = c; } } return (k, m); }
            for (int t0 = 0; t0 < 2; t0++) for (int t1 = 0; t1 < (_ch == 2 ? 2 : 1); t1++)
            {
                var tk = new Choice[_ch][]; for (int c = 0; c < _ch; c++) tk[c] = new Choice[_nu]; var sh = new bool[_nu]; float sum = 0;
                for (int u = 0; u < _nu; u++)
                {
                    var (a, j) = Least(_own[0][u], t0); tk[0][u] = a; if (_ch == 2) { var (b, j1) = Least(_own[1][u], t1); tk[1][u] = b; j += j1; if (_both[0][u].Count > 0) { var (s, js) = Least(_both[0][u], t0); js += price * 3; if (js < j) { j = js; tk[0][u] = s; sh[u] = true; tk[1][u] = default; } } } sum += j;
                }
                if (sum < best || take == null) { best = sum; take = tk; shared = sh; type = [t0, t1]; }
            }
            _take = take!; _shared = shared!; _type = type; _word = new int[_ch][]; _scale = new int[_ch][]; _table = new int[_ch][]; for (int c = 0; c < _ch; c++) { _word[c] = new int[32]; _scale[c] = new int[32]; _table[c] = new int[32]; }
            for (int u = 0; u < _nu; u++) for (int c = 0; c < _ch; c++) { var k = _take[c][u]; if (c == 1 && _shared[u]) { _scale[1][u] = _take[0][u].Scale + _take[0][u].Shift; continue; } _word[c][u] = k.Word; _scale[c][u] = k.Word > 0 ? k.Scale : -1; _table[c][u] = k.Word == 0 ? c == 1 && _word[0][u] > 0 ? 1 : 0 : _type[c] == 0 ? k.TableA : k.TableB; }
            _used = _nu; while (_used > 0 && _word[0][_used - 1] == 0 && (_ch == 1 || _word[1][_used - 1] == 0)) _used--;
            // units without lines: the loudness that costs least
            for (int c = 0; c < _ch; c++) for (int u = 0; u < 32; u++) if (_scale[c][u] < 0) { int near = -1; for (int k = u + 1; k < _used && near < 0; k++) if (_scale[c][k] >= 0) near = _scale[c][k]; _scale[c][u] = u > 0 ? _scale[c][u - 1] : near < 0 ? 0 : near; }
            Fill();
        }

        /// <summary>Loudness of the noise that stands in for lines that became zero.</summary>
        void Fill()
        {
            _power = new int[_ch][]; for (int c = 0; c < _ch; c++) { _power[c] = new int[5]; Array.Fill(_power[c], 15); } if (_used <= 2) return; var want = new double[_ch, 5]; var have = new double[_ch, 5];
            for (int c = 0; c < _ch; c++) for (int u = 8; u < _used; u++)
            {
                int b = Band[u], g = PowerGroup[b], a = Pos[u], n = Pos[u + 1] - a; bool sh = c == 1 && _shared[u]; int w = sh ? _word[0][u] : _word[c][u]; if (w == 0) continue; var q = (sh ? _take[0][u] : _take[c][u]).Q; double d = Sf[_scale[c][u]] * Mant[w], lost = 0; for (int i = 0; i < n; i++) if (q[i] == 0) lost += x[c][a + i] * x[c][a + i];
                int from = c ^ (_ch == 2 && _swap[b] ? 1 : 0); double level = d / (1 << w) / Cut(from, b); want[from, g] += lost * 0.4; have[from, g] += n * 0.1 * level * level;
            }
            for (int c = 0; c < _ch; c++) for (int g = 1; g < 5; g++) if (have[c, g] > 0) { double l = Math.Sqrt(want[c, g] / have[c, g]); int k = 15; for (int i = 0; i < 15; i++) if (Power[i] <= l) { k = i; break; } _power[c][g] = k; }
        }
        /// <summary>The decoder lowers the noise in a band with changing gain.</summary>
        int Cut(int c, int b) { int m = 0, first = gain[c][b].Points > 0 ? 6 - gain[c][b].Level[0] : 0; foreach (int l in last[c][b].Level) m = Math.Max(m, first - (l - 6)); foreach (int l in gain[c][b].Level) m = Math.Max(m, 6 - l); return 1 << m; }

        float[][] Back()
        {
            var y = new float[_ch][]; for (int c = 0; c < _ch; c++) y[c] = new float[Frame]; int seed = 0; for (int u = 0; u < _used; u++) for (int c = 0; c < _ch; c++) seed += _scale[c][u]; int nb = _used > 0 ? Band[_used - 1] + 1 : 0;
            for (int c = 0; c < _ch; c++) for (int u = 0; u < _used; u++)
            {
                bool sh = c == 1 && _shared[u]; int w = sh ? _word[0][u] : _word[c][u]; if (w == 0) continue; var q = (sh ? _take[0][u] : _take[c][u]).Q; float d = Sf[_scale[c][u]] * Mant[w]; int a = Pos[u], b = Band[u]; for (int i = 0; i < q.Length; i++) y[c][a + i] = q[i] * d;
                int from = c ^ (_ch == 2 && _swap[b] ? 1 : 0), p = _power[from][PowerGroup[b]]; if (p == 15 || u < 2) continue; float l = d / (1 << w) * Power[p] / Cut(from, b); for (int i = 0; i < q.Length; i++) y[c][a + i] += Noise[(seed + 128 * b & 0x3FC) + i & 0x3FF] * l;
            }
            for (int b = 0; b < nb && _ch == 2; b++) { if (_swap[b]) for (int i = Len * b; i < Len * b + Len; i++) (y[0][i], y[1][i]) = (y[1][i], y[0][i]); if (_turn[b]) for (int i = Len * b; i < Len * b + Len; i++) y[1][i] = -y[1][i]; } return y;
        }

        BitWriter Write()
        {
            var w = new BitWriter(e.FrameBytes); w.Put(0, 1); w.Put(_ch - 1, 2); w.Put(_nu - 1, 5); w.Put(0, 1);
            for (int c = 0; c < _ch; c++) AtracSide.Words(w, _word[c], c == 1 ? _word[0] : null, _nu); if (_used > 0) { for (int c = 0; c < _ch; c++) AtracSide.Scales(w, _scale[c], c == 1 ? _scale[0] : null, _used); w.Put(1, 1); for (int c = 0; c < _ch; c++) { w.Put(_type[c], 1); AtracSide.Tables(w, _table[c], _word[c], c == 1 ? _table[0] : null, c == 1 ? _word[0] : null, _used); } }
            int nb = _used > 0 ? Band[_used - 1] + 1 : 0;
            for (int c = 0; c < _ch; c++) { for (int u = 0; u < _used && !w.Over; u++) if (_word[c][u] > 0) Lines(w, _take[c][u].Q, (_type[c] * 8 + _table[c][u]) * 7 + _word[c][u] - 1); if (_used > 2) for (int g = 0; g < PowerGroups[nb - 1]; g++) w.Put(_power[c][g], 4); }
            if (_ch == 2) { Flags(w, _swap, nb); Flags(w, _turn, nb); } for (int c = 0; c < _ch; c++) w.Put(0, 1); for (int c = 0; c < _ch; c++) Gain(w, c); w.Put(0, 1); w.Put(0, 1); w.Put(3, 2); return w;
        }
        static void Lines(BitWriter w, short[] q, int i)
        {
            var s = Specs[i]; var h = Spectrum[i]; int step = s.Group * s.Coefs; for (int p = 0; p < q.Length; p += step)
            {
                if (s.Group > 1) { bool any = false; for (int k = 0; k < step; k++) any |= q[p + k] != 0; w.Put(any ? 1 : 0, 1); if (!any) continue; }
                for (int j = 0; j < s.Group; j++) { int at = p + j * s.Coefs; w.Put(h, Pack(q, at, s, out _)); if (!s.Signed) for (int k = 0; k < s.Coefs; k++) if (q[at + k] != 0) w.Put(q[at + k] < 0 ? 1 : 0, 1); }
            }
        }
        static void Flags(BitWriter w, bool[] f, int n) { var l = f.AsSpan(0, n); if (!l.Contains(true)) { w.Put(0, 1); return; } w.Put(1, 1); if (!l.Contains(false)) { w.Put(0, 1); return; } w.Put(1, 1); foreach (var b in l) w.Put(b ? 1 : 0, 1); }
        void Gain(BitWriter w, int c)
        {
            var g = gain[c]; int all = _nb; while (all > 0 && g[all - 1].Points == 0) all--; if (all == 0) { w.Put(0, 1); return; } int n = all; while (n > 1 && g[n - 2].Same(g[n - 1])) n--; w.Put(1, 1); w.Put(n - 1, 4); w.Put(n < all ? 1 : 0, 1); if (n < all) w.Put(all - 1, 4);
            int bits = 0; for (int b = 0; b < n; b++) bits += AtracTables.Gain[0].Len[g[b].Points]; if (bits < 3 * n) { w.Put(1, 2); for (int b = 0; b < n; b++) w.Put(AtracTables.Gain[0], g[b].Points); } else { w.Put(0, 2); for (int b = 0; b < n; b++) w.Put(g[b].Points, 3); }
            w.Put(0, 2); for (int b = 0; b < n; b++) foreach (int l in g[b].Level) w.Put(l, 4);
            w.Put(0, 2); for (int b = 0; b < n; b++) { int old = -1; foreach (int at in g[b].Place) { if (old < 15) w.Put(at, 5); else if (old < 30) w.Put(at - old - 1, int.Log2(30 - old) + 1); old = at; } }
        }
    }
    int FrameBytes => frameBytes;
}
