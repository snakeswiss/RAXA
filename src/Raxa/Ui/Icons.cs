// SPDX-License-Identifier: GPL-2.0-or-later
using System.Numerics;
using ImGuiNET;

namespace Raxa.Ui;

enum Ico { None, New, Open, Save, Import, Export, Undo, Redo, Select, Move, Rotate, Scale, Faces, Eye, EyeOff, Lock, Trash, Copy, Focus, Grid, Wire, Lamp, Fog, Walk, Cube, Wall, Rail, Zone, Corner, Ladder, Spawn, Flag, Picture, Script, Check, Globe, Gear, Help, Plus, Folder, File, Up, Search, Warn, Play, Top, Sky, Snow, Map, Magnet, Close, Info, Stage, Wind, Sound }

/// <summary>Icons drawn as strokes on a field of 20 x 20.</summary>
static class Icons
{
    static readonly Dictionary<Ico, string> D = new()
    {
        [Ico.New] = "M5 2 12 2 16 6 16 18 5 18Z M10.5 9 10.5 15 M7.5 12 13.5 12", [Ico.Open] = "M2 16 2 4 8 4 10 6 17 6 17 8 M2 16 5 8 19 8 16 16Z", [Ico.Save] = "M3 3 14 3 17 6 17 17 3 17Z M6 3 6 8 13 8 13 3 M6 17 6 11 14 11 14 17", [Ico.Import] = "M10 2 10 12 M6 8.5 10 12.5 14 8.5 M3 12 3 17 17 17 17 12", [Ico.Export] = "M10 13 10 3 M6 6.5 10 2.5 14 6.5 M3 12 3 17 17 17 17 12", [Ico.Undo] = "M7 4 3 8 7 12 M3 8 12 8 15.5 9.5 17 12.5 15.5 15.5 12 17 8 17", [Ico.Redo] = "M13 4 17 8 13 12 M17 8 8 8 4.5 9.5 3 12.5 4.5 15.5 8 17 12 17",
        [Ico.Select] = "M5 2.5 5 15.5 8.5 12.5 11 17.5 13 16.5 10.7 11.8 15 11.3Z", [Ico.Move] = "M10 2 10 18 M2 10 18 10 M8 4 10 2 12 4 M8 16 10 18 12 16 M4 8 2 10 4 12 M16 8 18 10 16 12", [Ico.Rotate] = "O10 10 6.5 M14 1.5 17 5 12.6 6", [Ico.Scale] = "M3 9 3 17 11 17 11 9Z M9 3 17 3 17 11 M17 3 11.5 8.5", [Ico.Faces] = "M3 16 10 3 17 16Z M6.5 9.5 13.5 9.5 10 16Z", [Ico.Eye] = "M1.5 10 5 6 10 4.5 15 6 18.5 10 15 14 10 15.5 5 14Z O10 10 2.6", [Ico.EyeOff] = "M1.5 10 5 6 10 4.5 15 6 18.5 10 15 14 10 15.5 5 14Z M3.5 17 16.5 3", [Ico.Lock] = "M4 9 16 9 16 17 4 17Z M6.5 9 6.5 6 8 3.6 10 3 12 3.6 13.5 6 13.5 9", [Ico.Trash] = "M3.5 5 16.5 5 M8 5 8 3 12 3 12 5 M5 5 6 17.5 14 17.5 15 5 M8.4 8 8.7 14.5 M11.6 8 11.3 14.5", [Ico.Copy] = "M7 7 17 7 17 17 7 17Z M13 7 13 3 3 3 3 13 7 13", [Ico.Focus] = "M3 7 3 3 7 3 M13 3 17 3 17 7 M17 13 17 17 13 17 M7 17 3 17 3 13 O10 10 2.5",
        [Ico.Grid] = "M3 3 17 3 17 17 3 17Z M7.7 3 7.7 17 M12.3 3 12.3 17 M3 7.7 17 7.7 M3 12.3 17 12.3", [Ico.Wire] = "M10 2 17 6 17 14 10 18 3 14 3 6Z M3 6 10 10 17 6 M10 10 10 18 M3 14 10 10 17 14", [Ico.Lamp] = "O10 8 5 M7.8 12.8 7.8 16 12.2 16 12.2 12.8 M8.5 18 11.5 18", [Ico.Fog] = "M3 5 14 5 M5 8.3 17 8.3 M2.5 11.6 13 11.6 M6 15 17 15", [Ico.Walk] = "O11 3.6 1.8 M10.5 6.5 9 12 12 14.5 13 18.5 M9 12 7.5 15 5 18 M10.5 7 6.5 9 6 12 M10.8 7.5 13 10.5 15.5 11", [Ico.Cube] = "M10 2 17 6 17 14 10 18 3 14 3 6Z M3 6 10 10 17 6 M10 10 10 18", [Ico.Wall] = "M2.5 4 17.5 4 17.5 16 2.5 16Z M2.5 8 17.5 8 M2.5 12 17.5 12 M7 4 7 8 M13 4 13 8 M10 8 10 12 M7 12 7 16 M13 12 13 16", [Ico.Rail] = "M2 7 18 7 M2 11 18 11 M4 7 4 17 M10 7 10 17 M16 7 16 17", [Ico.Zone] = "M3 3 6 3 M8.5 3 11.5 3 M14 3 17 3 17 6 M17 8.5 17 11.5 M17 14 17 17 14 17 M11.5 17 8.5 17 M6 17 3 17 3 14 M3 11.5 3 8.5 M3 6 3 3", [Ico.Corner] = "M3 17 3 8 12 8 M12 8 12 17 M12 5 17 5 M14.8 2.8 17.2 5 14.8 7.2", [Ico.Ladder] = "M6 2 6 18 M14 2 14 18 M6 5 14 5 M6 9 14 9 M6 13 14 13",
        [Ico.Spawn] = "O10 5 2.7 M10 8 10 14 M6 10.5 14 10.5 M10 14 7 18 M10 14 13 18", [Ico.Flag] = "M5 18 5 2 M5 3 15.5 5.5 5 10", [Ico.Picture] = "M2.5 4 17.5 4 17.5 16 2.5 16Z O7 8 1.6 M3 15 8.5 10.5 11.5 13 14 10.8 17 13.5", [Ico.Script] = "M7 5 2.5 10 7 15 M13 5 17.5 10 13 15 M11.3 3.5 8.7 16.5", [Ico.Check] = "M3 10.5 8 15.5 17 5", [Ico.Globe] = "O10 10 7.5 M2.5 10 17.5 10 M10 2.5 6.8 6 6.8 14 10 17.5 13.2 14 13.2 6Z", [Ico.Gear] = "O10 10 3 M10 1.8 10 4.2 M10 15.8 10 18.2 M1.8 10 4.2 10 M15.8 10 18.2 10 M4.2 4.2 5.9 5.9 M14.1 14.1 15.8 15.8 M4.2 15.8 5.9 14.1 M14.1 5.9 15.8 4.2 O10 10 5.8", [Ico.Help] = "O10 10 7.8 M7.4 7.6 8.3 5.9 10 5.3 11.9 6 12.6 7.7 11.8 9.3 10 10.5 10 12.2 M10 14.2 10 15.2", [Ico.Plus] = "M10 3.5 10 16.5 M3.5 10 16.5 10", [Ico.Folder] = "M2 16 2 4 8 4 10 6.5 18 6.5 18 16Z", [Ico.File] = "M5 2 12 2 16 6 16 18 5 18Z M12 2 12 6 16 6", [Ico.Up] = "M10 16 10 4 M5 9 10 4 15 9", [Ico.Search] = "O8.5 8.5 5.5 M12.6 12.6 17.5 17.5", [Ico.Warn] = "M10 2.5 18.5 17 1.5 17Z M10 7.5 10 12 M10 14 10 15", [Ico.Play] = "M5.5 3 16.5 10 5.5 17Z",
        [Ico.Top] = "M3 7 10 3 17 7 10 11Z M3 7 3 13 10 17 17 13 17 7", [Ico.Sky] = "M2 14 18 14 M4 14 4.8 10 7.2 7.2 10 6.2 12.8 7.2 15.2 10 16 14 M10 1.5 10 3.4 M3.2 4.6 4.6 6 M16.8 4.6 15.4 6 M5 17 15 17", [Ico.Snow] = "M10 2 10 18 M3 6 17 14 M17 6 3 14 M8 3.5 10 5.5 12 3.5 M8 16.5 10 14.5 12 16.5", [Ico.Map] = "M2.5 5 7.5 3 12.5 5 17.5 3 17.5 15 12.5 17 7.5 15 2.5 17Z M7.5 3 7.5 15 M12.5 5 12.5 17", [Ico.Magnet] = "M4 3 4 11 5.8 15.2 10 17 14.2 15.2 16 11 16 3 12 3 12 11 10 13 8 11 8 3Z M4 6.5 8 6.5 M12 6.5 16 6.5", [Ico.Close] = "M4.5 4.5 15.5 15.5 M15.5 4.5 4.5 15.5", [Ico.Info] = "O10 10 7.8 M10 9 10 14.5 M10 5.6 10 6.6", [Ico.Stage] = "M2 17 2 9 7 6 7 17 M7 17 7 10 13 7 13 17 M13 17 13 4 18 6 18 17 M1 17 19 17", [Ico.Wind] = "M2 7 12 7 14 5.5 13 3.6 11 4 M2 10.5 16 10.5 18 12.2 16.8 14.2 14.6 13.6 M2 14 9 14 10.6 15.5 9.5 17.2 7.8 16.8", [Ico.Sound] = "M3 8 6 8 10 4.5 10 15.5 6 12 3 12Z M13 7.5 14 10 13 12.5 M15.4 5.5 17 10 15.4 14.5",
    };
    static readonly Dictionary<Ico, List<(char kind, float[] v, bool close)>> _p = [];

    static List<(char, float[], bool)> Parse(string s)
    {
        var o = new List<(char, float[], bool)>(); char k = ' '; var v = new List<float>(); bool close = false; void End() { if (v.Count > 0) o.Add((k, [.. v], close)); v.Clear(); close = false; }
        foreach (var w in s.Split(' ')) { var t = w; if (t[0] is 'M' or 'O') { End(); k = t[0]; t = t[1..]; } if (t.EndsWith('Z')) { close = true; t = t[..^1]; } v.Add(float.Parse(t, System.Globalization.CultureInfo.InvariantCulture)); } End(); return o;
    }

    public static void Draw(ImDrawListPtr dl, Ico i, Vector2 p, float size, uint col, float w = 1.6f)
    {
        if (i == Ico.None) return; if (!_p.TryGetValue(i, out var l)) _p[i] = l = Parse(D[i]); float k = size / 20; w *= MathF.Max(1, k);
        foreach (var (kind, v, close) in l) { if (kind == 'O') { dl.AddCircle(p + new Vector2(v[0], v[1]) * k, v[2] * k, col, 0, w); continue; } for (int q = 0; q + 1 < v.Length; q += 2) dl.PathLineTo(p + new Vector2(v[q], v[q + 1]) * k); dl.PathStroke(col, close ? ImDrawFlags.Closed : ImDrawFlags.None, w); }
    }
}
