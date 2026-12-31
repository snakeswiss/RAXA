// SPDX-License-Identifier: GPL-2.0-or-later
using Raxa.Core.Formats;

namespace Raxa.Core.Scene;

/// <summary>Finished stage folders for every region and game.</summary>
public static class Exporter
{
    public sealed class Options
    {
        /// <summary>Regions to write; the ones that the stage has no script for are left out.</summary>
        public HashSet<string> Regions = ["us", "eu", "jp"];
        /// <summary>One folder with all regions, for a server that hands the files out, with their checksums.</summary>
        public bool Together = true;
        /// <summary>A folder for each region.</summary>
        public bool Apart = true;
        /// <summary>Names without _us, _eu, _jp, and a packed _zar beside them, as on the disc.</summary>
        public bool Disc;
        public string Name = "";
        /// <summary>Stages of other games or modules that take the map over too: label and stage.</summary>
        public List<(string label, Stage stage)> Others = [];
        public StageIo.SaveOptions Save = new();
    }

    /// <summary>Letters, digits and _ only: the game and the servers take nothing else.</summary>
    public static string Clean(string n) { var s = new string([.. n.Select(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-' ? c : '_')]).Trim('_'); return s.Length == 0 ? "map" : s; }

    public static List<string> Run(MapDoc d, string dir, Options o, List<string> notes)
    {
        var made = new List<string>(); string name = o.Name.Length > 0 ? o.Name : d.Title; name = Clean(name); if (d.Base == null) notes.Add(Tr.T("This map has no base stage: script, sounds, letters and program module are missing. These files alone do not run in the game."));
        void One(Stage st, string root)
        {
            var has = st.Has3; var regions = has.Count > 0 ? has.Where(o.Regions.Contains).ToList() : [st.GuessRegion()];
            if (o.Together && has.Count > 0)
            {
                var f = st.ForRegion(null, false).Where(x => !Stage.Regions.Any(r => x.Key.EndsWith("_" + r)) || regions.Any(r => x.Key.EndsWith("_" + r))).ToDictionary(); var at = Path.Combine(root, "files", "stage", name); Write(at, f, made); var l = f.OrderBy(x => x.Key, StringComparer.Ordinal).Select(x => $"files/stage/{name}/{x.Key}:{Hash.Crc32(x.Value):X8}"); File.WriteAllText(Path.Combine(root, "files_" + name + ".txt"), string.Join('\n', l) + "\n"); made.Add(Path.Combine(root, "files_" + name + ".txt"));
            }
            if (o.Apart || has.Count == 0) foreach (var r in regions) Write(Path.Combine(root, r.ToUpperInvariant(), name), st.ForRegion(r, false), made);
            if (o.Disc) foreach (var r in regions) { var f = st.ForRegion(r, true); var at = Path.Combine(root, "DISC", r.ToUpperInvariant(), name); Write(at, f, made); File.WriteAllBytes(Path.Combine(at, "_zar"), Zar.Write(Order(f).ConvertAll(x => new Member(x.Key, x.Value)), [])); made.Add(Path.Combine(at, "_zar")); }
        }
        bool more = o.Others.Count > 0; One(StageIo.Apply(d, o.Save, notes), more ? Path.Combine(dir, d.Base?.Module ?? name) : dir);
        foreach (var (label, st) in o.Others) { notes.Add(label + ":"); One(StageIo.Apply(d, new StageIo.SaveOptions(), notes, st), Path.Combine(dir, label)); } return made;
    }

    /// <summary>In the order of data.cnf: the game reads the archive in one go, in another order it waits forever.</summary>
    public static List<KeyValuePair<string, byte[]>> Order(IReadOnlyDictionary<string, byte[]> f)
    {
        var cnf = f.TryGetValue("data.cnf", out var c) ? System.Text.Encoding.Latin1.GetString(c).Split('\n').Select(l => l.Trim().TrimStart('@', '?', '.')).ToList() : []; return f.OrderBy(x => x.Key == "data.cnf" ? -1 : cnf.IndexOf(x.Key) is var i && i < 0 ? 999 : i).ThenBy(x => x.Key, StringComparer.Ordinal).ToList();
    }

    static void Write(string dir, Dictionary<string, byte[]> f, List<string> made) { Directory.CreateDirectory(dir); foreach (var (n, b) in f) { var p = Path.Combine(dir, n); File.WriteAllBytes(p + ".tmp", b); File.Move(p + ".tmp", p, true); made.Add(p); } }
}
