// SPDX-License-Identifier: GPL-2.0-or-later
using System.Text.RegularExpressions;
using Raxa.Core.Formats;

namespace Raxa.Core.Scene;

/// <summary>A soldier who is the boss of the stage: name over his bars, life and stamina, and the body he wears. The bars are drawn by the plugin of SaveMGO.</summary>
public sealed record Star { public string Name { get; init; } = ""; public int Life { get; init; } = 30000; public int Stamina { get; init; } = 30000; /// <summary>Body of one of the disc's own people, empty = as the soldier.</summary>
    public string Body { get; init; } = ""; }

public static class Stars
{
    /// <summary>Stands for the people of slot.dat where a stage is asked for.</summary>
    public const string People = "people";
    /// <summary>People of the disc who can play a boss: body near and far, and the item in the hand.</summary>
    public static readonly IReadOnlyList<(string Key, string Name, uint Near, uint Far, int Arm)> All = [("ocelot", "Ocelot", 0x283DFF, 0x28807B, 9)];
    /// <summary>The weapon number whose place the revolver takes: the scripts of the soldiers have none for it.</summary>
    public const int Pistol = 15;
    public static IEnumerable<uint> Models => All.SelectMany(s => new[] { s.Near, s.Far });

    internal static Stage Bodies(DiscModels m)
    {
        var l = new List<(string, byte[])>(); foreach (var s in All) foreach (var (n, h) in new[] { ("_def", s.Near), ("_lod", s.Far) }) if (m.Models.TryGetValue(h, out var b) && m.Pictures.TryGetValue(BitConverter.ToUInt32(b, 0x10) & 0xFFFFFF, out var t)) { l.Add((s.Key + n + ".mdp", b)); l.Add((s.Key + n + ".txp", t)); }
        return Stage.From(People, l);
    }

    /// <summary>Name word of the soldiers among whom the plugin looks for its bosses.</summary>
    const uint Word = 0xF7F777;
    /// <summary>Makes a soldier the boss, or a soldier again with null.</summary>
    public static void Make(MapDoc d, GuardObj o, Star? star)
    {
        o.Star = star; if (star == null) return; if (o.Word != Word) { var had = d.All<GuardObj>().Where(g => g.Id != o.Id && g.Word == Word).Select(g => g.No).ToHashSet(); int n = 1; while (had.Contains(n)) n++; (o.Word, o.No) = (Word, n); }
        if (All.FirstOrDefault(s => s.Key == star.Body) is { Arm: > 0 }) { o.Weapon = Pistol; if (!Arsenal.Allowed(2, o.Unit).Contains(Pistol)) { o.Unit = 2; o.Type = Troops.Type(2, 2); } }
    }

    /// <summary>The soldier's unit wears the body. Everybody of this unit looks like him.</summary>
    public static bool Wear(Stage st, string unit, string key, List<string> notes)
    {
        if (Arsenal.Source?.Invoke(2, "", People) is not { } from || !from.Has(key + "_def.mdp") || !from.Has(key + "_lod.mdp")) { notes.Add(Tr.T("The body of {0} comes from your game disc: add it.", key)); return false; }
        foreach (var (at, name) in new[] { ("_def", "_def_bc"), ("_lod", "_lod") }) { var b = from.Get(key + at + ".mdp")!.ToArray(); BitConverter.GetBytes(Hash.Str24(unit + name)).CopyTo(b, 0x10); st.Put(unit + at + ".mdp", b); st.Drop(unit + at + ".mdpb"); st.Put(unit + name + ".txp", from.Get(key + at + ".txp")!); }
        notes.Add(Tr.T("{0} wears the body of {1}", unit, key)); return true;
    }

    /// <summary>Another item in the hands of a unit with this weapon number.</summary>
    public static int Hand(Gcx g, int unit, int weapon, int item)
    {
        int n = 0; var s = Gcl.Write(g); var t = Regex.Replace(s, $@"(?<a>\n( *)case {unit} \{{\s*switch \(\$3\) \{{.*?\n *case {weapon} \{{\s*%1 = )(?<n>\d+)", x => { n++; return x.Groups["a"].Value + (int.Parse(x.Groups["n"].Value) & ~0xFF | item); }, RegexOptions.Singleline); if (n > 0 && s != t) Gcl.Apply(g, t); return n;
    }

    /// <summary>Bodies, weapons and motions of all bosses of the map.</summary>
    internal static void Dress(MapDoc d, Stage st, IEnumerable<Gcx> scripts, List<string> notes)
    {
        foreach (var o in d.All<GuardObj>().Where(o => o.Star is { Body.Length: > 0 })) if (All.FirstOrDefault(s => s.Key == o.Star!.Body) is { Key: not null } who && Wear(st, Troops.Model(2, o.Unit), who.Key, notes)) { if (o.Weapon == Pistol && who.Arm > 0) foreach (var g in scripts) { Hand(g, o.Unit, Pistol, who.Arm); Arsenal.Load(g, null, [Arms.Own(who.Arm)]); } }
    }
    /// <summary>Voices and motions of a boss that the user made before, in the folder of that stage.</summary>
    internal static void Kit(Stage st, string folder, List<string> notes)
    {
        if (folder.Length == 0 || !Stage.Looks(folder)) return; var from = Stage.Open(folder); foreach (var n in new[] { "enemy.mtar", "enemy.mtsq" })
        {
            if (from.Get(n) is not { } b) continue; st.Put(n, b); foreach (var r in st.Has3) { if (from.Local.TryGetValue(r, out var l) && l.TryGetValue(n, out var own)) st.PutLocal(r, n, own); else if (st.Local.TryGetValue(r, out var had) && had.ContainsKey(n)) st.PutLocal(r, n, b); }
        }
        notes.Add(Tr.T("Motions of the soldiers from {0}", Path.GetFileName(folder.TrimEnd('/', '\\'))));
    }
}

/// <summary>A stage of the player's course in the plugin of SaveMGO: 25 folders, the files of the stage, title.txt and boss.txt.</summary>
public static class Course
{
    public const int Most = 25; public const string Folder = "single player stage";
    /// <summary>The game's own letters only, and as many as its line has room for.</summary>
    public static string Title(string s) => new string([.. s.ToUpperInvariant().Where(c => c is >= ' ' and < (char)127)]).Trim() is var t && t.Length > 30 ? t[..30].TrimEnd() : t;
    /// <summary>boss.txt: number of the soldier in the script, name, life, stamina.</summary>
    public static List<string> Lines(MapDoc d) => d.All<GuardObj>().Where(o => o.Star is { Name.Length: > 0 }).Select(o => $"{o.No} {Title(o.Star!.Name).Replace(' ', '_')} {o.Star.Life} {o.Star.Stamina}").ToList();

    public static List<string> Write(MapDoc d, Stage st, string dir, int number, string title, string kit)
    {
        var at = Path.Combine(dir, Folder, $"stage{Math.Clamp(number, 1, Most):00}"); Directory.CreateDirectory(at); var made = new List<string>();
        // the folder holds one stage: what another one left there would be read too
        foreach (var f in Directory.GetFiles(at)) if (Path.GetExtension(f) is var e && (e.StartsWith(".rlc") || e.StartsWith(".gcx") || e.StartsWith(".dar") || e.StartsWith(".qar") || e is ".geom" or ".nav" or ".zon" or ".cnf" or ".voice" || Path.GetFileName(f) is "title.txt" or "boss.txt")) File.Delete(f);
        void Put(string n, byte[] b) { var p = Path.Combine(at, n); File.WriteAllBytes(p, b); made.Add(p); }
        foreach (var (n, b) in st.ForRegion(null, false)) Put(n, b); Put("title.txt", System.Text.Encoding.ASCII.GetBytes(Title(title))); var l = Lines(d); if (l.Count == 0) return made;
        Put("boss.txt", System.Text.Encoding.ASCII.GetBytes(string.Join("\n", l) + "\n")); if (kit.Length > 0 && Directory.Exists(kit)) foreach (var v in Directory.GetFiles(kit, "boss_*.voice")) Put(Path.GetFileName(v), File.ReadAllBytes(v)); return made;
    }
}
