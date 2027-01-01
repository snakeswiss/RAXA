// SPDX-License-Identifier: GPL-2.0-or-later
namespace Raxa.Core.Sound;

/// <summary>Makes a music file of the game from any piece: finds the loop, evens the loudness, hides the seam and packs it small.</summary>
public static class MusicMaker
{
    /// <summary>Name, bytes for each frame, sides.</summary>
    public static readonly (string Name, int Bytes, int Channels)[] Qualities = [("64 kbit/s", 376, 2), ("48 kbit/s", 280, 2), ("32 kbit/s", 192, 1)];
    public const int Rate = 44100; /// <summary>Middle of the music of the game.</summary>
    public const double Loudness = -14.5;
    const int Tail = 2, Head = 0x54 + 200;

    public sealed class Made { public required byte[] File; public required float[][] Heard; /// <summary>In samples of Heard.</summary>
        public int From, To; public double Seam, Gain, Seconds; }

    /// <summary>Seconds of music that fit into so many bytes.</summary>
    public static double Fits(int bytes, int quality) => Math.Max(0, ((bytes - Head) / Qualities[quality].Bytes - Tail - 2) * (double)AtracEncoder.Frame / Rate);

    /// <summary>stock: a music file of the game whose number the new one takes over. Places count in samples of the piece.</summary>
    public static Made Make(SoundFile s, LoopFinder.Loop l, int quality, byte[] stock)
    {
        var (_, bytes, ch) = Qualities[quality]; var pcm = s.Pcm; if (ch == 1 && pcm.Length == 2) pcm = [[.. pcm[0].Zip(pcm[1], (a, b) => 0.5f * (a + b))]]; if (ch == 2 && pcm.Length == 1) pcm = [pcm[0], pcm[0]];
        // the loop becomes a whole number of frames: at most one part in a thousand faster or slower
        int frames = Math.Max(1, (int)Math.Round((double)(l.To - l.From) * Rate / s.Rate / AtracEncoder.Frame)), loop = frames * AtracEncoder.Frame; double step = (double)(l.To - l.From) / loop; int from = (int)Math.Round((l.From - l.Start) / step);
        // both ends of the loop on the border of a frame; what is missing goes into the delay
        int pad = ((AtracEncoder.Frame - AtracSignal.FilterDelay - from) % AtracEncoder.Frame + AtracEncoder.Frame) % AtracEncoder.Frame; if (pad < 130) pad += AtracEncoder.Frame; int delay = AtracEncoder.Frame + pad, to = from + loop, tail = Tail * AtracEncoder.Frame, total = pad + to + tail + AtracEncoder.Frame;
        int blend = l.Whole ? 0 : Math.Min((int)(0.6 * Rate), Math.Min(loop / 4, (int)(l.From / step)));
        var y = new float[ch][]; for (int c = 0; c < ch; c++)
        {
            int skip = l.Start - (int)Math.Round(pad * step); var cut = new float[Math.Max(0, (int)((total + 64) * step) + 64)]; for (int i = 0; i < cut.Length; i++) { int p = skip + i; cut[i] = p >= 0 && p < pcm[c].Length ? pcm[c][p] : 0; } var v = SoundFile.Resample(cut, step, total); int a = pad + from, e = pad + to; var old = blend > 0 ? Before(pcm[c], l.From, blend, step) : [];
            if (l.Whole) for (int i = 0; i < a; i++) v[i] = v[i + loop];
            if (l.Start > 0 || l.Whole) { int fade = Math.Min(Math.Max(64, pad), 400); for (int i = 0; i < fade; i++) v[Math.Max(0, pad - fade) + i] *= (float)i / fade; for (int i = 0; i < pad - fade; i++) v[i] = 0; }
            // the end of the loop turns into what comes before its start
            if (blend > 0) { double m = 0, p = 1e-9, q = 1e-9; for (int i = 0; i < blend; i++) { float u = v[e - blend + i], w = old[i]; m += u * w; p += u * u; q += w * w; } double same = Math.Clamp(m / Math.Sqrt(p * q), 0, 1); for (int i = 0; i < blend; i++) { double t = (i + 0.5) / blend, g0 = Math.Cos(t * Math.PI / 2), g1 = Math.Sin(t * Math.PI / 2), k = 1 / Math.Sqrt(1 + 2 * same * g0 * g1); v[e - blend + i] = (float)(k * (g0 * v[e - blend + i] + g1 * old[i])); } }
            for (int i = e; i < total; i++) v[i] = v[i - loop]; y[c] = v;
        }
        double loud = SoundFile.Loudness([.. y.Select(v => v[(pad + from)..(pad + to)])], Rate), top = 0; foreach (var v in y) foreach (var a in v) top = Math.Max(top, Math.Abs(a)); double gain = loud <= -69 || top == 0 ? 0 : Math.Min(Loudness - loud, 20 * Math.Log10(0.89 / top)); float g = (float)Math.Pow(10, gain / 20); foreach (var v in y) for (int i = 0; i < v.Length; i++) v[i] *= g;
        int count = (pad + to + AtracEncoder.Delay) / AtracEncoder.Frame + Tail; var (data, heard) = new AtracEncoder(ch, bytes).Encode(y, count); int first = pad + AtracEncoder.Delay, samples = to + tail; var h = heard.Select(v => v[first..Math.Min(v.Length, first + samples)]).ToArray();
        return new() { File = Bgp.Make(stock, data, ch, bytes, samples, delay, from, to), Heard = h, From = from, To = to, Gain = gain, Seconds = (double)to / Rate, Seam = l.Seam };
    }

    /// <summary>The music right before a place.</summary>
    static float[] Before(float[] x, int at, int n, double step) { int a = at - (int)Math.Round(n * step), more = 64, from = Math.Max(0, a - more); var v = SoundFile.Resample(x[from..Math.Min(x.Length, at + more)], step, n + (int)((a - from) / step) + 1); return v[^n..]; }

    /// <summary>What the game plays: the piece up to the end of the loop, then the loop again, as often as wanted.</summary>
    public static float[][] Played(Made m, int times) => [.. m.Heard.Select(v => { int loop = m.To - m.From; var o = new float[m.To + times * loop]; Array.Copy(v, o, m.To); for (int t = 0; t < times; t++) Array.Copy(v, m.From, o, m.To + t * loop, loop); return o; })];
}
