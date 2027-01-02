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
        /// <summary>One ZIP with everything that somebody needs to judge the map and to put it into service.</summary>
        public bool Package = true;
        /// <summary>Folder 1 to 25 of the player's course in the plugin of SaveMGO, 0 = none.</summary>
        public int Course;
        public string CourseTitle = "";
        public string Name = "", Author = "", About = "";
        /// <summary>Views of the map for the package: name and PNG.</summary>
        public Dictionary<string, byte[]> Pictures = [];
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
        bool more = o.Others.Count > 0; var main = StageIo.Apply(d, o.Save, notes); if (o.Course > 0) { if (main.Has3.Count == 0) throw new MapError("the course needs a stage with the files of its region"); made.AddRange(Course.Write(d, main, dir, o.Course, o.CourseTitle.Length > 0 ? o.CourseTitle : d.Title, d.Mission?.Kit ?? "")); } One(main, more ? Path.Combine(dir, d.Base?.Module ?? name) : dir);
        foreach (var (label, st) in o.Others) { notes.Add(label + ":"); One(StageIo.Apply(d, new StageIo.SaveOptions(), notes, st), Path.Combine(dir, label)); }
        if (o.Package && d.Base != null) made.Add(Package(d, dir, name, o)); return made;
    }

    /// <summary>Stage files of all regions, the project, the result of the check, a sheet with the facts and pictures.</summary>
    static string Package(MapDoc d, string dir, string name, Options o)
    {
        Directory.CreateDirectory(dir); var at = Path.Combine(dir, name + "_package.zip"); var st = StageIo.Apply(d, o.Save, []); var r = Checks.Run(d); bool plus = Memory.GameOf(d.Base) == 2;
        using (var z = System.IO.Compression.ZipFile.Open(at + ".tmp", System.IO.Compression.ZipArchiveMode.Create))
        {
            void Put(string n, byte[] b) { using var s = z.CreateEntry(name + "/" + n, System.IO.Compression.CompressionLevel.Optimal).Open(); s.Write(b); } var files = st.ForRegion(null, false); if (st.Has3.Count == 0) files = st.ForRegion(st.GuessRegion(), false);
            foreach (var (n, b) in files.OrderBy(x => x.Key, StringComparer.Ordinal)) Put("stage/" + n, b); foreach (var (n, b) in o.Pictures) Put("pictures/" + n + ".png", b);
            var tmp = Path.Combine(Path.GetTempPath(), "raxa_" + Guid.NewGuid().ToString("N") + ".raxa"); try { var clean = d.Freeze(); if (clean.Mission != null) clean.Mission = clean.Mission with { Kit = "" }; ProjectFile.Save(clean, tmp); Put(name + ".raxa", File.ReadAllBytes(tmp)); } finally { File.Delete(tmp); }
            var l = new List<string> { "RAXA map package", "", $"Name       {d.Title}", $"Author     {(o.Author.Length > 0 ? o.Author : "-")}", $"Game       {(plus ? "Portable Ops Plus" : "Portable Ops")}", $"Kind       {(d.Mission != null ? "single player mission" : "versus map")}", $"Base       {st.Name}", $"Regions    {(st.Has3.Count > 0 ? string.Join(" ", st.Has3).ToUpperInvariant() : st.GuessRegion().ToUpperInvariant())}", $"Made       {DateTime.Now:yyyy-MM-dd} with RAXA {typeof(Exporter).Assembly.GetName().Version?.ToString(3)}", "" };
            if (o.About.Trim().Length > 0) { l.Add(o.About.Trim()); l.Add(""); } l.Add($"Check      {r.Errors} errors, {r.Warnings} warnings"); l.AddRange(r.Findings.Where(f => f.Grade != Grade.Good).Select(f => $"  {f.Grade}: {f.Text}")); l.AddRange(r.Budgets.Select(b => $"  {b.Name}: {b.Used} of {b.Limit}")); l.Add(""); l.Add("Files      CRC-32    bytes"); l.AddRange(files.OrderBy(x => x.Key, StringComparer.Ordinal).Select(x => $"  {Hash.Crc32(x.Value):X8}  {x.Value.Length,8}  {x.Key}"));
            Put("about.txt", System.Text.Encoding.UTF8.GetBytes(string.Join("\r\n", l) + "\r\n"));
        }
        File.Move(at + ".tmp", at, true); return at;
    }

    /// <summary>In the order of data.cnf: the game reads the archive in one go, in another order it waits forever.</summary>
    public static List<KeyValuePair<string, byte[]>> Order(IReadOnlyDictionary<string, byte[]> f)
    {
        var cnf = f.TryGetValue("data.cnf", out var c) ? System.Text.Encoding.Latin1.GetString(c).Split('\n').Select(l => l.Trim().TrimStart('@', '?', '.')).ToList() : []; return f.OrderBy(x => x.Key == "data.cnf" ? -1 : cnf.IndexOf(x.Key) is var i && i < 0 ? 999 : i).ThenBy(x => x.Key, StringComparer.Ordinal).ToList();
    }

    static void Write(string dir, Dictionary<string, byte[]> f, List<string> made) { Directory.CreateDirectory(dir); foreach (var (n, b) in f) { var p = Path.Combine(dir, n); File.WriteAllBytes(p + ".tmp", b); File.Move(p + ".tmp", p, true); made.Add(p); } }
}
