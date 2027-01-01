// SPDX-License-Identifier: GPL-2.0-or-later
using System.Diagnostics;
using System.Numerics;
using ImGuiNET;
using Raxa.Core;
using Raxa.Core.Scene;
using Raxa.Core.Sound;
using Raxa.Ui;

namespace Raxa;

/// <summary>Own music: choose a piece, see its loop, listen to it, put it on the map.</summary>
sealed partial class App
{
    sealed class MusicState { public required SoundFile Sound; public required string Path; public float[] Peaks = []; public Tune Tune; public int Quality, Limit = 410, Way; public double Start, From, To; public LoopFinder.Loop Loop; public MusicMaker.Made? Made; public (int, int, int, double, double, double) For; public string Name => System.IO.Path.GetFileNameWithoutExtension(Path); }
    MusicState? _music; (Core.Scene.Stage? b, List<(Tune Tune, string File, int Bytes)> l) _tunes = (null, []);
    List<(Tune Tune, string File, int Bytes)> Tunes { get { if (_tunes.b != Doc?.Base) _tunes = (Doc?.Base, Music.Of(Doc?.Base)); return _tunes.l; } }
    static string TuneName(Tune t) => t switch { Tune.Calm => L("Quiet times"), Tune.Alert => L("Alarm"), Tune.Boss => L("Boss fight"), _ => L("Music of the map") };
    static string Clock(double s) => $"{(int)s / 60}:{s % 60:00.0}";

    void MusicPanel()
    {
        var d = Doc!; W.Head(L("Music")); if (d.Base == null) { W.Hint(L("Music needs a base stage. Add one in the export window.")); return; } if (Tunes.Count == 0) { W.Hint(L("This base stage plays no music.")); return; }
        foreach (var (t, _, bytes) in Tunes)
        {
            var p = d.Music.GetValueOrDefault(t); W.Info(TuneName(t), p == null ? L("of the game, {0}", Kb(bytes)) : p.Name, p == null ? null : Theme.Good); if (p != null) W.Hint($"{Clock(p.Seconds)}   {Kb(p.File.Length)}"); var q = t;
            if (W.Btn((p == null ? L("Own piece: MP3 or WAV ...") : L("Another piece ...")) + "##" + t, p == null, p == null ? -1 : (W.Width - 6 * Theme.S) / 2, L("RAXA finds the part that can repeat and packs it for the game"))) PickMusic(q); if (p == null) continue; W.Same(); if (W.Btn(L("Music of the game") + "##" + t, false, -1)) Edit(L("Music"), () => d.Music.Remove(q)); if (p.Source != null && File.Exists(p.Source) && W.Btn(L("Loop and size ...") + "##" + t, false, -1)) OpenMusic(p.Source, q, p);
        }
        W.Hint(L("Or drop the file on the window."));
    }

    void PickMusic(Tune t) => Pick(L("Own piece: MP3 or WAV ..."), Need.File, p => OpenMusic(p, t), "", SoundFile.Kinds);
    public void OpenMusic(string path, Tune? tune = null, MusicPiece? old = null)
    {
        if (Doc == null) { Say(L("Open or make a map first."), Grade.Warning); return; } if (Tunes.Count == 0) { Say(Doc.Base == null ? L("Music needs a base stage. Add one in the export window.") : L("This base stage plays no music."), Grade.Warning); return; }
        Run(L("Reading {0}", System.IO.Path.GetFileName(path)), t =>
        {
            var s = SoundFile.Read(path); var m = new MusicState { Sound = s, Path = path, Tune = tune ?? Tunes[0].Tune, Peaks = PeaksOf(s) }; if (old != null) { m.Quality = old.Quality; m.Limit = old.Limit; m.Way = old.Way; m.Start = old.Start; m.From = old.From; m.To = old.To; } else { m.To = s.Seconds; } Settle(m, t); return m;
        }, m => _music = m, true);
    }
    static float[] PeaksOf(SoundFile s) { var o = new float[600]; for (int i = 0; i < o.Length; i++) { int a = (int)((long)s.Length * i / o.Length), b = (int)((long)s.Length * (i + 1) / o.Length); float m = 0; foreach (var c in s.Pcm) for (int k = a; k < b; k++) m = Math.Max(m, Math.Abs(c[k])); o[i] = m; } return o; }

    /// <summary>The loop for the chosen way.</summary>
    static void Settle(MusicState m, CancellationToken stop = default)
    {
        double r = m.Sound.Rate; int fit = (int)(MusicMaker.Fits(m.Limit * 1024, m.Quality) * r); m.Made = null;
        if (m.Way == 0) { m.Loop = LoopFinder.Find(m.Sound, fit, stop); (m.Start, m.From, m.To) = (m.Loop.Start / r, m.Loop.From / r, m.Loop.To / r); }
        else if (m.Way == 1) { int n = Math.Min(m.Sound.Length, fit); m.Loop = new(0, 0, n, 0, n == m.Sound.Length); (m.Start, m.From, m.To) = (0, 0, n / r); }
        else { double least = 1; m.Start = Math.Clamp(m.Start, 0, Math.Max(0, m.Sound.Seconds - least)); m.From = Math.Clamp(m.From, m.Start, Math.Max(m.Start, m.Sound.Seconds - least)); m.To = Math.Clamp(m.To, m.From + least, Math.Min(m.Sound.Seconds, Math.Max(m.From + least, m.Start + fit / r))); m.Loop = new((int)(m.Start * r), (int)(m.From * r), Math.Min(m.Sound.Length, (int)(m.To * r)), 0, false); }
    }
    static (int, int, int, double, double, double) Key(MusicState m) => (m.Quality, m.Limit, m.Way, m.Start, m.From, m.To);

    /// <summary>Packs the piece when that is still to do, then goes on.</summary>
    void WithMusic(MusicState m, Action<MusicMaker.Made> then)
    {
        if (m.Made is { } had && m.For == Key(m)) { then(had); return; } var stock = Doc!.Base!.Get(Tunes.First(t => t.Tune == m.Tune).File)!; var l = m.Loop; int q = m.Quality; var key = Key(m); Run(L("Packing the music"), _ => MusicMaker.Make(m.Sound, l, q, stock), r => { m.Made = r; m.For = key; then(r); }, true);
    }
    void Listen(float[][] x) => Try(() => { var f = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"raxa_music_{Environment.ProcessId}_{++_heard % 4}.wav"); File.WriteAllBytes(f, SoundFile.ToWav(x, MusicMaker.Rate)); if (Test == null) Process.Start(new ProcessStartInfo(f) { UseShellExecute = true }); });
    int _heard;

    void MusicWindow(Vector2 size)
    {
        var m = _music!; var d = Doc!; bool open = true, new0 = false; if (Dialog(L("Music"), size, 640, 0, ref open))
        {
            W.Label(System.IO.Path.GetFileName(m.Path), null, Theme.Bold); W.Label(Clock(m.Sound.Seconds), Theme.Muted); Wave(m);
            if (Tunes.Count > 1) { int i = Math.Max(0, Tunes.FindIndex(t => t.Tune == m.Tune)); if (W.Combo(L("Plays in"), ref i, Tunes.Select(t => TuneName(t.Tune)).ToList())) m.Tune = Tunes[i].Tune; }
            new0 |= W.Combo(L("Sound"), ref m.Quality, [L("As in the game, stereo"), L("A little less, more minutes"), L("Smallest, one channel")]); double lim = m.Limit; if (W.Num(L("Size at most"), ref lim, 100, 1000, 2, "%.0f K")) { m.Limit = (int)lim; _limitAt = Now; } if (_limitAt > 0 && Now - _limitAt > .4) { _limitAt = 0; new0 = true; } W.Hint(L("The music of the game has 360 to 980 K. What it takes is missing for the map: see the memory below."));
            new0 |= W.Combo(L("Loop"), ref m.Way, [L("Found by RAXA"), L("The whole file"), L("By hand")]); bool hand = false; if (m.Way == 2) { hand |= Time(L("Begins at"), ref m.Start, m); hand |= Time(L("Loop from"), ref m.From, m); hand |= Time(L("Loop to"), ref m.To, m); if (hand) Settle(m); }
            W.Info(L("Plays"), $"{Clock(m.Start)} - {Clock(m.To)}"); W.Info(L("Then again and again"), $"{Clock(m.From)} - {Clock(m.To)}   ({m.To - m.From:0.0} s)"); if (m.Way == 0) W.Label(m.Loop.Whole || m.Loop.Seam < .25 ? L("The jump back is not heard.") : m.Loop.Seam < .5 ? L("The jump back is hardly heard.") : L("The jump back may be heard. Try another size or set the loop by hand."), m.Loop.Whole || m.Loop.Seam < .5 ? Theme.Good : Theme.Warm);
            if (m.Made is { } r && m.For == Key(m)) W.Info(L("In the game"), $"{Kb(r.File.Length)}   {Clock(r.Seconds)}", Theme.Good); W.Gap(4);
            if (W.Btn(L("Listen"), false, 0, L("The piece as the game plays it, with the loop twice"))) WithMusic(m, r => Listen(MusicMaker.Played(r, 1))); W.Same(); if (W.Btn(L("Listen to the jump"), false, 0, L("The last seconds of the loop and its start"))) WithMusic(m, r => { var x = MusicMaker.Played(r, 1); int a = Math.Max(0, r.To - 6 * MusicMaker.Rate), b = Math.Min(x[0].Length, r.To + 6 * MusicMaker.Rate); Listen([.. x.Select(v => v[a..b])]); });
            W.Gap(4); if (W.Btn(L("Put it on the map"), true)) WithMusic(m, r => { Edit(L("Music"), () => d.Music[m.Tune] = new() { Name = m.Name, Source = m.Path, Quality = m.Quality, Limit = m.Limit, Way = m.Way, Start = m.Start, From = m.From, To = m.To, Seconds = r.Seconds, File = r.File }); _music = null; Say(L("The map plays {0} now.", m.Name), Grade.Good); }); W.Same(); if (W.Btn(L("Cancel"))) open = false; EndDialog();
        }
        if (!open) { _music = null; return; } if (new0) Run(L("Looking for the loop"), t => { Settle(m, t); return 0; }, _ => { }, true);
    }
    double _limitAt;
    static bool Time(string label, ref double v, MusicState m) => W.Num(label, ref v, 0, m.Sound.Seconds, .02f, "%.2f s");

    void Wave(MusicState m)
    {
        float k = Theme.S, w = W.Width, h = 70 * k; var p = ImGui.GetCursorScreenPos(); var dl = ImGui.GetWindowDrawList(); dl.AddRectFilled(p, p + new Vector2(w, h), 0xFF22281A); float X(double s) => p.X + (float)(s / m.Sound.Seconds) * w; dl.AddRectFilled(new(X(m.From), p.Y), new(X(m.To), p.Y + h), Theme.U(Theme.Good, .25f)); float mid = p.Y + h / 2;
        for (int i = 0; i < m.Peaks.Length; i++) { float x = p.X + w * i / m.Peaks.Length, a = Math.Max(1, m.Peaks[i] * h * .47f); double s = (double)i / m.Peaks.Length * m.Sound.Seconds; dl.AddLine(new(x, mid - a), new(x, mid + a), s >= m.Start && s < m.To ? 0xFF9AD8A0 : 0xFF5A6450, Math.Max(1, w / m.Peaks.Length)); }
        foreach (var s in new[] { m.From, m.To }) dl.AddLine(new(X(s), p.Y), new(X(s), p.Y + h), 0xFFFFFFFF, 2 * k); ImGui.Dummy(new(w, h));
    }
}
