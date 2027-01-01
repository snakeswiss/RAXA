// SPDX-License-Identifier: GPL-2.0-or-later
using Raxa.Core.Formats;
using Raxa.Core.Sound;

namespace Raxa.Core.Scene;

/// <summary>When a piece plays: versus stages have one, single player stages one for quiet times and one for the alarm.</summary>
public enum Tune { Music, Calm, Alert, Boss }

/// <summary>An own piece, packed for the game.</summary>
public sealed record MusicPiece
{
    public string Name { get; init; } = ""; public string? Source { get; init; } public int Quality { get; init; } public int Limit { get; init; } = 410; /// <summary>0 = found by RAXA, 1 = the whole file, 2 = by hand.</summary>
    public int Way { get; init; } /// <summary>Seconds of the source: first sound, start and end of the loop.</summary>
    public double Start { get; init; } public double From { get; init; } public double To { get; init; } public double Seconds { get; init; }
    public byte[] File = [];
}

/// <summary>Music of a stage.</summary>
public static class Music
{
    /// <summary>The short sound at the start of a mission is no music.</summary>
    static bool Jingle(string n) => n.Contains("_se.") || n.StartsWith("bgm098");

    public static List<(Tune Tune, string File, int Bytes)> Of(Stage? st)
    {
        if (st == null) return []; var l = st.All().Where(f => f.name.EndsWith(".bgp") && !Jingle(f.name) && Bgp.Is(f.data)).ToList(); var o = new List<(Tune, string, int)>();
        foreach (var (n, b) in l) { var t = l.Count == 1 ? Tune.Music : n.Contains("_nml") ? Tune.Calm : n.Contains("_act") ? Tune.Alert : n.Contains("_boss") ? Tune.Boss : Tune.Music; if (!o.Exists(x => x.Item1 == t)) o.Add((t, n, b.Length)); } return [.. o.OrderBy(x => x.Item1)];
    }

    /// <summary>The piece for a place of another stage: a versus stage plays what the map has, a mission takes the music of a versus map for the alarm.</summary>
    static MusicPiece? For(Dictionary<Tune, MusicPiece> m, Tune t, int places) { if (m.TryGetValue(t, out var p)) return p; if (places == 1) return m.GetValueOrDefault(Tune.Alert) ?? m.GetValueOrDefault(Tune.Music) ?? m.Values.FirstOrDefault(); return t == Tune.Alert ? m.GetValueOrDefault(Tune.Music) : null; }
    public static Dictionary<Tune, MusicPiece> Fit(Dictionary<Tune, MusicPiece> m, Stage st) { var l = Of(st); return l.Select(x => (x.Tune, p: For(m, x.Tune, l.Count))).Where(x => x.p != null).ToDictionary(x => x.Tune, x => x.p!); }

    public static void Put(MapDoc d, Stage st, List<string> notes)
    {
        if (d.Music.Count == 0) return; var l = Of(st); foreach (var (t, f, _) in l) if (For(d.Music, t, l.Count) is { } p) { st.Put(f, Bgp.As(st.Get(f)!, p.File)); notes.Add(f + ": " + Tr.T("{0}, {1} bytes", p.Name, p.File.Length)); }
    }
}
