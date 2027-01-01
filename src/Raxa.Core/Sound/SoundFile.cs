// SPDX-License-Identifier: GPL-2.0-or-later
using System.Text;

namespace Raxa.Core.Sound;

/// <summary>A piece of music as numbers: one array for each side, -1 to 1.</summary>
public sealed record SoundFile(float[][] Pcm, int Rate)
{
    public static readonly string[] Kinds = [".wav", ".mp3"];
    public int Channels => Pcm.Length; public int Length => Pcm[0].Length; public double Seconds => (double)Length / Rate;

    public static SoundFile Read(string path) => Read(File.ReadAllBytes(path));
    public static SoundFile Read(byte[] b)
    {
        try { var s = b.Length > 12 && Encoding.ASCII.GetString(b, 0, 4) == "RIFF" ? Wav(b) : Mp3(b); if (s.Length < s.Rate) throw new MapError("this piece of music is shorter than one second"); return s.Two(); }
        catch (Exception e) when (e is IndexOutOfRangeException or ArgumentException or InvalidDataException or NullReferenceException or FormatException or OverflowException) { throw new MapError("this file is damaged or of a kind that RAXA does not know"); }
    }

    /// <summary>At most two sides; more are mixed, centre and back sides go to both.</summary>
    SoundFile Two()
    {
        if (Channels <= 2) return this; var l = new float[Length]; var r = new float[Length]; for (int i = 0; i < Length; i++) { float mid = Channels > 2 ? 0.707f * Pcm[2][i] : 0, a = Pcm[0][i] + mid, b = Pcm[1][i] + mid; for (int c = 4; c < Channels; c++) if ((c & 1) == 0) a += 0.707f * Pcm[c][i]; else b += 0.707f * Pcm[c][i]; l[i] = a * 0.5f; r[i] = b * 0.5f; } return new([l, r], Rate);
    }

    static SoundFile Wav(byte[] b)
    {
        int o = 12, kind = 1, ch = 2, rate = 44100, bits = 16; while (o + 8 <= b.Length)
        {
            var id = Encoding.ASCII.GetString(b, o, 4); long n = BitConverter.ToUInt32(b, o + 4); int at = o + 8;
            if (id == "fmt ") { kind = BitConverter.ToUInt16(b, at); ch = BitConverter.ToUInt16(b, at + 2); rate = BitConverter.ToInt32(b, at + 4); bits = BitConverter.ToUInt16(b, at + 14); if (kind == 0xFFFE && n >= 40) kind = BitConverter.ToUInt16(b, at + 24); }
            else if (id == "data")
            {
                if (kind is not (1 or 3) || ch is < 1 or > 16 || rate is < 4000 or > 400000 || bits is not (8 or 16 or 24 or 32 or 64)) throw new MapError("this WAV file is packed; RAXA reads WAV files with plain samples and MP3"); int by = bits / 8, len = (int)(Math.Min(n, b.Length - at) / (by * ch)); var p = new float[ch][]; for (int c = 0; c < ch; c++) p[c] = new float[len];
                for (int i = 0; i < len; i++) for (int c = 0; c < ch; c++) { int k = at + (i * ch + c) * by; p[c][i] = kind == 3 ? bits == 64 ? (float)BitConverter.ToDouble(b, k) : BitConverter.ToSingle(b, k) : bits switch { 8 => (b[k] - 128) / 128f, 16 => BitConverter.ToInt16(b, k) / 32768f, 24 => (b[k] << 8 | b[k + 1] << 16 | b[k + 2] << 24) / 2147483648f, _ => BitConverter.ToInt32(b, k) / 2147483648f }; } return new(p, rate);
            }
            o = (int)Math.Min(b.Length, at + n + (n & 1));
        }
        throw new InvalidDataException();
    }

    static SoundFile Mp3(byte[] b)
    {
        using var m = new NLayer.MpegFile(new MemoryStream(b)); int ch = m.Channels, rate = m.SampleRate; if (ch is < 1 or > 2 || rate < 8000) throw new InvalidDataException(); var l = new List<float[]>(); var t = new float[1 << 16]; int n; while ((n = m.ReadSamples(t, 0, t.Length)) > 0) l.Add(t[..n]); int all = l.Sum(x => x.Length) / ch; if (all == 0) throw new InvalidDataException();
        var p = new float[ch][]; for (int c = 0; c < ch; c++) p[c] = new float[all]; int i = 0; foreach (var x in l) foreach (var v in x) { if (i / ch < all) p[i % ch][i / ch] = v; i++; } return new(p, rate);
    }

    /// <summary>Other speed: step input samples for each output sample. Long windowed sinc, nothing above the new half rate is left.</summary>
    public static float[] Resample(float[] x, double step, int length)
    {
        if (step == 1) { var c = new float[length]; Array.Copy(x, c, Math.Min(length, x.Length)); return c; }
        const int Zero = 24, Fine = 512; double cut = Math.Min(1, 1 / step) * 0.97; int half = (int)Math.Ceiling(Zero / cut); var k = new float[Zero * Fine + 2]; for (int i = 0; i < k.Length; i++) { double t = (double)i / Fine, w = t >= Zero ? 0 : Bessel(9 * Math.Sqrt(1 - t / Zero * (t / Zero))) / Bessel(9); k[i] = (float)((t == 0 ? 1 : Math.Sin(Math.PI * t) / (Math.PI * t)) * w * cut); }
        var o = new float[length]; Parallel.For(0, (length + 4095) / 4096, part => { for (int i = part * 4096; i < Math.Min(length, part * 4096 + 4096); i++) { double at = i * step; int a = (int)Math.Floor(at); float s = 0; for (int j = Math.Max(0, a - half + 1); j <= Math.Min(x.Length - 1, a + half); j++) { double t = Math.Abs(j - at) * cut * Fine; int q = (int)t; if (q >= Zero * Fine) continue; float f = (float)(t - q); s += x[j] * (k[q] + (k[q + 1] - k[q]) * f); } o[i] = s; } }); return o;
    }
    static double Bessel(double x) { double s = 1, t = 1; for (int i = 1; i < 40; i++) { t *= x / (2 * i) * (x / (2 * i)); s += t; } return s; }

    /// <summary>16 bit WAV file.</summary>
    public static byte[] ToWav(float[][] x, int rate)
    {
        int c = x.Length, n = x[0].Length; var m = new MemoryStream(44 + 2 * c * n); var w = new BinaryWriter(m); w.Write("RIFF"u8); w.Write(36 + n * 2 * c); w.Write("WAVEfmt "u8); w.Write(16); w.Write((short)1); w.Write((short)c); w.Write(rate); w.Write(rate * 2 * c); w.Write((short)(2 * c)); w.Write((short)16); w.Write("data"u8); w.Write(n * 2 * c);
        for (int i = 0; i < n; i++) for (int k = 0; k < c; k++) w.Write((short)Math.Clamp(MathF.Round(x[k][i] * 32768), -32768, 32767)); return m.ToArray();
    }

    /// <summary>Loudness after ITU-R BS.1770 in LUFS, for 44100 or 48000 Hz and whatever is near.</summary>
    public static double Loudness(float[][] x, int rate)
    {
        // shelf and high pass of the standard for any rate
        double[] Shelf() { double f = 1681.974450955533, g = 3.999843853973347, q = 0.7071752369554196, k = Math.Tan(Math.PI * f / rate), vh = Math.Pow(10, g / 20), vb = Math.Pow(vh, 0.4996667741545416), a = 1 + k / q + k * k; return [(vh + vb * k / q + k * k) / a, 2 * (k * k - vh) / a, (vh - vb * k / q + k * k) / a, 2 * (k * k - 1) / a, (1 - k / q + k * k) / a]; }
        double[] High() { double f = 38.13547087602444, q = 0.5003270373238773, k = Math.Tan(Math.PI * f / rate), a = 1 + k / q + k * k; return [1, -2, 1, 2 * (k * k - 1) / a, (1 - k / q + k * k) / a]; }
        int hop = rate / 10, blocks = x[0].Length / hop - 3; if (blocks < 1) return -70; var e = new double[x[0].Length / hop]; foreach (var s in x) { double[] a = Shelf(), b = High(); double x1 = 0, x2 = 0, y1 = 0, y2 = 0, z1 = 0, z2 = 0; for (int i = 0; i < e.Length * hop; i++) { double v = s[i], y = a[0] * v + a[1] * x1 + a[2] * x2 - a[3] * y1 - a[4] * y2, z = b[0] * y + b[1] * y1 + b[2] * y2 - b[3] * z1 - b[4] * z2; x2 = x1; x1 = v; y2 = y1; y1 = y; z2 = z1; z1 = z; e[i / hop] += z * z / hop; } }
        if (x.Length == 1) for (int i = 0; i < e.Length; i++) e[i] *= 2; var l = new double[blocks]; for (int i = 0; i < blocks; i++) l[i] = (e[i] + e[i + 1] + e[i + 2] + e[i + 3]) / 4; double Lufs(double p) => -0.691 + 10 * Math.Log10(p + 1e-12); var on = l.Where(p => Lufs(p) > -70).ToArray(); if (on.Length == 0) return -70; double gate = Lufs(on.Average()) - 10; on = [.. on.Where(p => Lufs(p) > gate)]; return Lufs(on.Average());
    }
}
