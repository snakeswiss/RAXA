// SPDX-License-Identifier: GPL-2.0-or-later
using Raxa.Core.Formats;

namespace Raxa.Core.Scene;

/// <summary>What soldiers need to use a weapon: its motions in the stage, and the weapon itself in memory.</summary>
public static class Arsenal
{
    static readonly (int from, int to)[] Small = [(280, 304), (309, 309), (422, 425)], Long = [(309, 335), (426, 429)], Rocket = [(309, 335), (365, 378), (380, 385), (418, 421)], Pump = [(340, 360)], Launcher = [(280, 304), (309, 309), (422, 425), (460, 466)], Revolver = [(404, 410)], Shield = [(430, 433), (436, 458)];
    /// <summary>Stages that have the motions, for each game.</summary>
    static readonly string[] First = ["st1802", "st05", "st17"], Plus = ["trneko0104", "trneko1000", "trneko0600", "trneko1700"];
    /// <summary>Weapons that fit in memory at once: those of the player, of the boxes and of the soldiers.</summary>
    public const int Most = 11;
    /// <summary>The weapon number with a shield in the other hand.</summary>
    public const int WithShield = 7;

    /// <summary>Opens a stage of the user's disc of a game (1 or 2) and a region ("" = any), or null when there is none.</summary>
    public static Func<int, string, string, Stage?>? Source { get; set; }

    /// <summary>A stage that has each body.</summary>
    static readonly Dictionary<string, string> FirstBodies = new() { ["ene"] = "st01", ["ene_f"] = "st05", ["fox"] = "st06", ["ind"] = "st01", ["mnt"] = "st10", ["vip"] = "st1502", ["wor"] = "st08", ["wor_f"] = "st09" };
    static readonly Dictionary<string, string> PlusBodies = new() { ["ene"] = "trneko0200", ["ene_f"] = "trneko0301", ["fox"] = "trneko0100", ["gbs_p"] = "trneko0202", ["gnm"] = "trneko0802", ["htc_p"] = "trneko0101", ["ind"] = "trneko0103", ["mnt"] = "trneko0100", ["rsn_f"] = "trneko0102", ["rsn_t_f"] = "trneko0302", ["sel_p"] = "trneko0503", ["tng_p"] = "trneko0104", ["vip"] = "trneko0500", ["wor"] = "trneko0800", ["wor_f"] = "trneko0900" };

    /// <summary>Every stage that bodies or motions are taken from.</summary>
    public static IEnumerable<string> Stages(int game) => (game == 1 ? First : Plus).Concat((game == 1 ? FirstBodies : PlusBodies).Values).Distinct();
    /// <summary>The stage that the body of a unit is taken from.</summary>
    public static string? Home(int game, int unit) => (game == 1 ? FirstBodies : PlusBodies).GetValueOrDefault(Troops.Model(game, unit));
    /// <summary>Only the bodies and motions of a stage: what the program keeps in memory.</summary>
    public static Stage Part(Stage st) => Stage.From(st.Name, st.All().Where(f => f.name.StartsWith("enemy.mt") || f.name.StartsWith("researcher.mt") || f.name.Contains("_def") || f.name.Contains("_lod") || f.name.StartsWith(Mission.BarrelName) || f.name.StartsWith("kerotan.") || Voices.Is(f.name)));
    /// <summary>Units to choose from: one for each body.</summary>
    public static IEnumerable<int> Units(int game) => Enumerable.Range(0, 32).Where(u => Troops.Model(game, u).Length > 0).GroupBy(u => Troops.Model(game, u)).Select(g => g.First()).Where(u => (game == 1 ? FirstBodies : PlusBodies).ContainsKey(Troops.Model(game, u)));

    /// <summary>Weapon numbers a unit can have, by the lists that every script of the games holds.</summary>
    public static int[] Allowed(int game, int unit) => (game, unit) switch
    {
        (_, 0 or 18) or (1, 9) => [1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 16, 17],
        (_, 1 or 15 or 16 or 19 or 28 or 29) or (1, 10) => [5, 6],
        (_, 2 or 20) or (1, 11) => [1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17],
        (_, 6 or 13 or 22) => [1, 2, 3, 4, 5, 6, 8, 9, 10, 11, 12, 13, 16, 17],
        (_, 8) => [2, 4, 6, 9, 11, 13, 15, 17], (2, 9) => [1, 3, 8, 12], (_, 10 or 23) => [21, 22], (_, 11 or 24) => [23], (_, 12 or 25) => [25], (_, 26) => [23, 24], (_, 14 or 27) => [19, 20], (_, 17 or 30) => [5], _ => [0],
    };

    /// <summary>Models of units that the stage does not have.</summary>
    public static List<string> Strange(Stage st, int game, IEnumerable<int> units) => units.Select(u => Troops.Model(game, u)).Where(n => n.Length > 0 && !st.Has(n + "_def.mdp")).Distinct().ToList();

    /// <summary>Brings the bodies from other stages of the disc. Returns the ones that are still missing.</summary>
    public static List<string> Dress(Stage st, int game, IEnumerable<int> units, List<string> notes)
    {
        var open = Strange(st, game, units); if (Source == null) return open;
        foreach (var n in open)
        {
            if (!(game == 1 ? FirstBodies : PlusBodies).TryGetValue(n, out var at) || Source(game, "", at) is not { } from || !from.Has(n + "_def.mdp")) continue; int size = 0;
            foreach (var f in new[] { "_def.mdp", "_def.mdpb", "_def_bc.txp", "_lod.mdp", "_lod.mdpb", "_lod.txp" }) if (from.Get(n + f) is { } b) { if (st.Has(n + f)) continue; st.Put(n + f, b); size += b.Length; }
            notes.Add(Tr.T("Body {0} added, {1} bytes", n, size));
        }
        return Strange(st, game, units);
    }

    /// <summary>Model of the explosive barrel for a stage that has none.</summary>
    public static void Barrels(Stage st, int game)
    {
        if (st.Has(Mission.BarrelName + ".mdp") || Source?.Invoke(game, "", game == 1 ? "st01" : "trneko0100") is not { } from) return; foreach (var e in new[] { ".mdp", ".mdpb", ".txp" }) if (from.Get(Mission.BarrelName + e) is { } b) st.Put(Mission.BarrelName + e, b);
    }

    /// <summary>What a disc gives to other stages.</summary>
    public static Stage? Open(Disc d, string stage) => stage == Stars.People ? Stars.Bodies(DiscModels.OfPeople(d)) : d.Open(stage) is { } s ? Part(s) : null;
    /// <summary>A versus stage of the disc that holds the Kerotan.</summary>
    public static string FrogStage(int game) => game == 1 ? "n01" : "n01kai";
    /// <summary>Model of the Kerotan: the single player stages have none.</summary>
    public static bool Kerotans(Stage st, int game)
    {
        if (st.Has("kerotan.mdp")) return true; if (Source?.Invoke(game, "", FrogStage(game)) is not { } from || !from.Has("kerotan.mdp")) return false; foreach (var e in new[] { ".mdp", ".mdpb", ".txp" }) if (from.Get("kerotan" + e) is { } b) st.Put("kerotan" + e, b); return true;
    }

    /// <summary>Bodies that nobody on the list wears leave the stage: each one takes about 300 KB.</summary>
    public static void Undress(Stage st, int game, IReadOnlyCollection<int> units, Func<uint, bool> named, List<string> notes)
    {
        var worn = units.Select(u => Troops.Model(game, u)).ToHashSet(); if (units.Count == 0 || worn.Contains("")) return;
        foreach (var n in (game == 1 ? FirstBodies : PlusBodies).Keys)
        {
            if (worn.Contains(n) || !st.Has(n + "_def.mdp") || new[] { "_def", "_def_bc", "_lod" }.Any(e => named(Hash.Str24(n + e)))) continue; int size = 0;
            foreach (var f in new[] { "_def.mdp", "_def_bc.txp", "_lod.mdp", "_lod.txp" }) if (st.Get(n + f) is { } b) { size += b.Length; st.Drop(n + f); }
            notes.Add(Tr.T("Body {0} is not used and left out, {1} bytes", n, size));
        }
    }

    /// <summary>What the base stage lacks for these soldiers and the user's discs cannot give: bodies and weapon numbers.</summary>
    public static (List<string> bodies, List<int> weapons) Short(Stage st, int game, IReadOnlyCollection<GuardObj> men)
    {
        var b = Strange(st, game, men.Select(m => m.Unit)).Where(n => Source == null || !(game == 1 ? FirstBodies : PlusBodies).TryGetValue(n, out var at) || Source(game, "", at)?.Has(n + "_def.mdp") != true).ToList();
        var arms = men.Select(m => m.Weapon).Distinct().ToList(); return (b, Missing(st, arms).Count == 0 ? [] : Fill(st.Copy(), game, arms, []));
    }

    static (int from, int to)[] Of(int number) => number == WithShield ? Shield : Arms.Item(number) switch { 3 => Revolver, 4 or 5 => Small, 9 or 10 => Pump, 12 or 13 => Long, 14 => Rocket, 18 => Launcher, _ => [] };
    /// <summary>The European Portable Ops Plus numbers its motions differently and has some fewer.</summary>
    const int European = 409;
    static IEnumerable<int> Slots(int number, int count) => Of(number).SelectMany(r => Enumerable.Range(r.from, r.to - r.from + 1)).Select(i => count != European ? i : i < 412 ? i - 36 : i >= 434 ? i - 58 : -1).Where(i => i >= 0 && i < count);
    static List<int> Lacks(byte[] mtar, IEnumerable<int> numbers) { var m = new Mtar(mtar); return numbers.Distinct().Where(n => Slots(n, m.Count).Any(i => m.NameOf(i) == 0)).Order().ToList(); }
    static string Layout(byte[] mtar) => new Mtar(mtar).Count == European ? "eu" : "";

    /// <summary>Weapon numbers of soldiers whose motions the stage does not have. In the game such a soldier stands with his arms out.</summary>
    public static List<int> Missing(Stage st, IEnumerable<int> numbers)
    {
        var l = numbers.Distinct().ToList(); var o = st.Get("enemy.mtar") is { } b ? Lacks(b, l) : []; foreach (var f in st.Local.Values) if (f.TryGetValue("enemy.mtar", out var m)) o.AddRange(Lacks(m, l)); return o.Distinct().Order().ToList();
    }

    /// <summary>Adds the motions from other stages of the disc. Returns the weapons that still lack them.</summary>
    public static List<int> Fill(Stage st, int game, IReadOnlyCollection<int> numbers, List<string> notes)
    {
        if (numbers.Contains(0)) Calm(st, game, notes); if (st.Get("enemy.mtar") is not { } a) return []; if (More(a, st.Get("enemy.mtsq"), game, numbers, out var x, out var e) is > 0 and var n) { var had = Lacks(a, numbers).Except(Lacks(x, numbers)).Select(Arms.Plain).Distinct(); st.Put("enemy.mtar", x); if (e != null) st.Put("enemy.mtsq", e); notes.Add(Tr.T("Motions for {0} added, {1} bytes", string.Join(", ", had), n)); }
        foreach (var r in st.Local.Keys.ToList()) if (st.Local[r].TryGetValue("enemy.mtar", out var m) && More(m, st.Local[r].GetValueOrDefault("enemy.mtsq"), game, numbers, out x, out e) > 0) { st.PutLocal(r, "enemy.mtar", x); if (e != null) st.PutLocal(r, "enemy.mtsq", e); }
        return Missing(st, numbers);
    }

    /// <summary>People without a weapon move by a file of their own, which not every stage has.</summary>
    static void Calm(Stage st, int game, List<string> notes)
    {
        if (st.Has("researcher.mtar") || Source == null) return; var at = game == 1 ? "st08" : "trneko0100"; if (Source(game, "", at) is not { } from || from.Get("researcher.mtar") is not { } a) return; st.Put("researcher.mtar", a); if (from.Get("researcher.mtsq") is { } e) st.Put("researcher.mtsq", e);
        foreach (var r in st.Local.Keys.ToList()) if (Source(game, r, at) is { } own && own.Get("researcher.mtar") is { } b) { st.PutLocal(r, "researcher.mtar", b); if (own.Get("researcher.mtsq") is { } q) st.PutLocal(r, "researcher.mtsq", q); } notes.Add(Tr.T("Motions for people without a weapon added, {0} bytes", a.Length));
    }

    static int More(byte[] mtar, byte[]? events, int game, IEnumerable<int> numbers, out byte[] a, out byte[]? e)
    {
        a = mtar; e = events; var m = new Mtar(a); var want = Lacks(a, numbers).SelectMany(n => Slots(n, m.Count)).Distinct().Where(i => m.NameOf(i) == 0).ToList(); if (want.Count == 0 || Source == null) return 0;
        foreach (var name in game == 1 ? First : Plus)
        {
            if (want.Count == 0) break; if (Source(game, Layout(mtar), name) is not { } from || from.Get("enemy.mtar") is not { } b) continue; var o = new Mtar(b); if (o.Count != m.Count || !o.Joints.SequenceEqual(m.Joints)) continue;
            var take = want.Where(i => o.NameOf(i) != 0).ToHashSet(); if (take.Count == 0) continue; a = Mtar.Merge(a, b, take); if (e != null && from.Get("enemy.mtsq") is { } q) e = Mtar.MergeEvents(e, q, take); want.RemoveAll(take.Contains);
        }
        return a.Length + (e?.Length ?? 0) - mtar.Length - (events?.Length ?? 0);
    }

    const uint Loader = 0x44C809, LoaderName = 0xB38176;
    /// <summary>Names the bodies to the game: each one has a simple model for far away, and a soldier far off without it stops the game.</summary>
    public static void Enrol(Gcx g, int game, IEnumerable<int> units)
    {
        bool Is(Tok t) => t.Class == BodyCmd && t.Args.Count > 2; if (g.Blocks().FirstOrDefault(b => b.Exists(Is)) is not { } home) return; var have = g.Blocks().SelectMany(b => b).Where(Is).Select(t => t.Args[1].Hash).ToHashSet();
        foreach (var n in units.Select(u => Troops.Model(game, u)).Where(n => n.Length > 0).Distinct()) if (have.Add(Hash.Str24(n + "_def"))) home.InsertRange(home.FindLastIndex(Is) + 1, Gcl.Parse($"command h{BodyCmd:x6} h{Hash.Str24(n + "_def"):x6} h{Hash.Str24(n + "_lod"):x6} h000030 7000 12000").Where(t => t.Kind != 0));
    }
    /// <summary>Hashes of the bodies that the script names.</summary>
    public static IEnumerable<uint> Enrolled(Gcx g) => g.Blocks().SelectMany(b => b).Where(t => t.Class == BodyCmd && t.Args.Count > 2).Select(t => t.Args[1].Hash).ToList();
    const uint BodyCmd = 0xC8C4F3;

    /// <summary>The stage loads the weapons that the player brings and those of the boxes; the ones of the soldiers have to be named.</summary>
    public static void Load(Gcx g, IEnumerable<int>? numbers, IEnumerable<int>? lying = null)
    {
        var items = (numbers ?? []).Select(Arms.Item).Where(i => i > 0).Distinct().Order().Take(Most).Select(Arms.Own).Concat(lying ?? []).Distinct().ToList(); var call = g.Blocks().SelectMany(b => b).FirstOrDefault(t => t.Is(GclRun.Chara, Loader) && t.Opt('W') == null); var own = g.Blocks().SelectMany(b => b).FirstOrDefault(t => t.Is(GclRun.Chara, Loader) && t.Opt('W') != null);
        if (own != null) { var w = own.Opt('W')!; if (numbers == null) items = [.. w.Args.Where(a => a.Num > 0).Select(a => a.Num!.Value).Union(items)]; w.Args.Clear(); w.Args.AddRange(items.ConvertAll(Tok.Int)); return; }
        if (items.Count == 0 || call?.Opt('p')?.Args.Find(a => a.Kind == 8) is not { } next) return;
        var line = new Tok { Kind = 0x80, Args = [.. Gcl.Parse($"chara h{Loader:x6} h{LoaderName:x6} -W {string.Join(' ', items)} -p @{next.Raw[1] | next.Raw[2] << 8}").Where(t => t.Kind != 0), Tok.End] }; int no = g.AddProc(line); next.Raw = [next.Raw[0], (byte)no, (byte)(no >> 8)];
    }
}

/// <summary>Soldiers talk, cry out and report with the voices of their type. A stage has those of its own soldiers only; the others come from the disc.</summary>
public static class Voices
{
    /// <summary>The same order as the types of <see cref="Troops"/>.</summary>
    static readonly string[] OfType = ["e_soviet", "e_fox", "e_women", "e_hofficer", "worker", "wor_women", "mainte", "gofficer", "e_fox_b", "e_hofficer_b", "e_soviet_b", "e_fox_b", "e_fox_b", "e_women_b", "e_women_b"];
    static readonly Dictionary<string, string[]> Files = new()
    {
        ["e_soviet"] = ["47_e_soviet_pow", "25_e_soviet", "38_e_soviet_enemy", "65_e_soviet_codec"], ["e_fox"] = ["46_e_fox_pow", "24_e_fox", "37_e_fox_enemy", "64_e_fox_codec"], ["e_women"] = ["49_e_women_pow", "27_e_women", "40_e_women_enemy", "67_e_women_codec"],
        ["e_hofficer"] = ["48_e_hofficer_pow", "26_e_hofficer", "39_e_hofficer_enemy", "66_e_hofficer_codec"], ["worker"] = ["50_worker_pow", "28_worker", "41_worker_civ"], ["wor_women"] = ["53_wor_women_pow", "31_wor_women", "44_wor_wom_civ"], ["mainte"] = ["51_mainte_pow", "29_mainte", "42_mainte_civ"],
        ["gofficer"] = ["52_gofficer_pow", "30_gofficer", "43_gofficer_civ"], ["e_soviet_b"] = ["92_e_soviet_b_pow", "84_e_soviet_b", "88_e_soviet_b_enemy", "96_e_soviet_b_codec"], ["e_fox_b"] = ["91_e_fox_b_pow", "83_e_fox_b", "87_e_fox_b_enemy", "95_e_fox_b_codec"],
        ["e_women_b"] = ["94_e_women_b_pow", "86_e_women_b", "90_e_women_b_enemy", "98_e_women_b_codec"], ["e_hofficer_b"] = ["93_e_hofficer_b_pow", "85_e_hofficer_b", "89_e_hofficer_b_enemy", "97_e_hofficer_b_codec"],
    };
    const uint Loader = 0x3C3A58; static readonly HashSet<string> All = [.. Files.Values.SelectMany(f => f).Select(Name)];
    static string Name(string f) => "segrp_" + f + ".sep"; static uint Word(string f) => Hash.Str24("segrp_" + f);
    public static bool Is(string file) => All.Contains(file);
    static string? Of(int type) => type >= 0 && type < OfType.Length ? OfType[type] : null;

    static byte[]? Find(int game, string region, int type, string file)
    {
        foreach (int unit in Enumerable.Range(0, 32)) if (Troops.Model(game, unit).Length > 0 && Of(Troops.Type(game, unit)) == Of(type) && Arsenal.Home(game, unit) is { } at && Arsenal.Source?.Invoke(game, region, at)?.Get(file) is { } b) return b;
        return null;
    }
    /// <summary>The voices of this type can be brought from the user's disc.</summary>
    public static bool Can(int game, int type) => Of(type) is { } v && Files[v].All(f => Find(game, "", type, Name(f)) != null);
    /// <summary>The voices of this type are in the stage.</summary>
    public static bool Has(Stage st, int type) => Of(type) is { } v && st.Has(Name(Files[v][0]));

    /// <summary>Loads the voices of these types, and no longer those that nobody in the stage has.</summary>
    public static void Fit(Stage st, IReadOnlyList<Gcx> scripts, int game, IReadOnlyCollection<int> types, bool only, List<string> notes)
    {
        var loads = scripts.SelectMany(g => g.Commands(Loader)).Select(t => t.Opt('S')).Where(o => o != null).ToList(); if (loads.Count == 0 || types.Count == 0) return; var need = types.Select(Of).Where(v => v != null).ToHashSet(); int size = 0;
        foreach (var (v, files) in Files)
        {
            bool had = st.Has(Name(files[0])); if (need.Contains(v) == had) continue;
            if (had)
            {
                if (!only && Enumerable.Range(0, OfType.Length).Any(t => OfType[t] == v && st.Has(Troops.Body(t) + "_def.mdp"))) continue; var gone = files.Select(Word).ToHashSet();
                foreach (var o in loads) o!.Args.RemoveAll(a => a.Kind == 6 && gone.Contains(a.Hash)); foreach (var f in files) { size -= st.Get(Name(f))?.Length ?? 0; st.Drop(Name(f)); } continue;
            }
            int type = Array.IndexOf(OfType, v); if (!Can(game, type)) continue;
            foreach (var f in files) { var b = Find(game, "", type, Name(f))!; st.Put(Name(f), b); size += b.Length; foreach (var r in st.Local.Keys.ToList()) if (Find(game, r, type, Name(f)) is { } own && !own.AsSpan().SequenceEqual(b)) st.PutLocal(r, Name(f), own); }
            foreach (var o in loads) { int at = o!.Args.FindLastIndex(a => a.Kind == 6) + 1; o.Args.InsertRange(at, files.Select(f => Tok.Str(Word(f)))); }
        }
        if (size != 0) notes.Add(Tr.T("Voices of the soldiers: {0} bytes", size));
    }
}
