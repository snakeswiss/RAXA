// SPDX-License-Identifier: GPL-2.0-or-later
using Raxa.Core.Formats;

namespace Raxa.Core.Scene;

/// <summary>What soldiers need to use a weapon: its motions in the stage, and the weapon itself in memory.</summary>
public static class Arsenal
{
    static readonly (int from, int to)[] Short = [(280, 304), (309, 309), (422, 425)], Long = [(309, 335), (426, 429)], Rocket = [(309, 335), (365, 378), (380, 385), (418, 421)], Pump = [(340, 360)], Launcher = [(280, 304), (309, 309), (422, 425), (460, 466)], Revolver = [(404, 410)], Shield = [(430, 433), (436, 458)];
    /// <summary>Stages that have the motions, for each game.</summary>
    static readonly string[] First = ["st1802", "st05", "st17"], Plus = ["trneko0104", "trneko1000", "trneko0600", "trneko1700"];
    /// <summary>Weapons that fit in memory at once: those of the player, of the boxes and of the soldiers.</summary>
    public const int Most = 11;
    /// <summary>The weapon number with a shield in the other hand.</summary>
    public const int WithShield = 7;

    /// <summary>Opens a stage of the user's disc of a game (1 or 2), or null when there is none.</summary>
    public static Func<int, string, Stage?>? Source { get; set; }

    /// <summary>A stage that has each body.</summary>
    static readonly Dictionary<string, string> FirstBodies = new() { ["ene"] = "st01", ["ene_f"] = "st05", ["fox"] = "st06", ["ind"] = "st01", ["mnt"] = "st10", ["vip"] = "st1502", ["wor"] = "st08", ["wor_f"] = "st09" };
    static readonly Dictionary<string, string> PlusBodies = new() { ["ene"] = "trneko0200", ["ene_f"] = "trneko0301", ["fox"] = "trneko0100", ["gbs_p"] = "trneko0202", ["gnm"] = "trneko0802", ["htc_p"] = "trneko0101", ["ind"] = "trneko0103", ["mnt"] = "trneko0100", ["rsn_f"] = "trneko0102", ["rsn_t_f"] = "trneko0302", ["sel_p"] = "trneko0503", ["tng_p"] = "trneko0104", ["vip"] = "trneko0500", ["wor"] = "trneko0800", ["wor_f"] = "trneko0900" };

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
            if (!(game == 1 ? FirstBodies : PlusBodies).TryGetValue(n, out var at) || Source(game, at) is not { } from || !from.Has(n + "_def.mdp")) continue; int size = 0;
            foreach (var f in new[] { "_def.mdp", "_def.mdpb", "_def_bc.txp", "_lod.mdp", "_lod.mdpb", "_lod.txp" }) if (from.Get(n + f) is { } b) { if (st.Has(n + f)) continue; st.Put(n + f, b); size += b.Length; }
            notes.Add(Tr.T("Body {0} added, {1} bytes", n, size));
        }
        return Strange(st, game, units);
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

    static (int from, int to)[] Of(int number) => number == WithShield ? Shield : Arms.Item(number) switch { 3 => Revolver, 4 or 5 => Short, 9 or 10 => Pump, 12 or 13 => Long, 14 => Rocket, 18 => Launcher, _ => [] };
    static IEnumerable<int> Slots(int number, int count) => Of(number).SelectMany(r => Enumerable.Range(r.from, r.to - r.from + 1)).Where(i => i < count);

    /// <summary>Weapon numbers of soldiers whose motions the stage does not have. In the game such a soldier stands with his arms out.</summary>
    public static List<int> Missing(Stage st, IEnumerable<int> numbers)
    {
        if (st.Get("enemy.mtar") is not { } b) return []; var m = new Mtar(b); return numbers.Distinct().Where(n => Slots(n, m.Count).Any(i => m.NameOf(i) == 0)).Order().ToList();
    }

    /// <summary>Adds the motions from other stages of the disc. Returns the weapons that still lack them.</summary>
    public static List<int> Fill(Stage st, int game, IEnumerable<int> numbers, List<string> notes)
    {
        var open = Missing(st, numbers); if (open.Count == 0 || Source == null) return open;
        byte[] a = st.Get("enemy.mtar")!, e = st.Get("enemy.mtsq") ?? []; int before = a.Length + e.Length; var m = new Mtar(a); var want = open.SelectMany(n => Slots(n, m.Count)).Distinct().Where(i => m.NameOf(i) == 0).Order().ToList();
        foreach (var name in game == 1 ? First : Plus)
        {
            if (want.Count == 0) break; if (Source(game, name) is not { } from || from.Get("enemy.mtar") is not { } b) continue; var o = new Mtar(b); if (o.Count != m.Count || !o.Joints.SequenceEqual(m.Joints)) continue;
            var take = want.Where(i => o.NameOf(i) != 0).ToHashSet(); if (take.Count == 0) continue; a = Mtar.Merge(a, b, take); if (e.Length > 0 && from.Get("enemy.mtsq") is { } q) e = Mtar.MergeEvents(e, q, take); want.RemoveAll(take.Contains);
        }
        if (a.Length + e.Length != before) { st.Put("enemy.mtar", a); if (e.Length > 0) st.Put("enemy.mtsq", e); notes.Add(Tr.T("Motions for {0} added, {1} bytes", string.Join(", ", open.Except(Missing(st, open)).Select(Arms.Plain).Distinct()), a.Length + e.Length - before)); }
        return Missing(st, open);
    }

    const uint Loader = 0x44C809, LoaderName = 0xB38176;
    /// <summary>The stage loads the weapons that the player brings and those of the boxes; the ones of the soldiers have to be named.</summary>
    public static void Load(Gcx g, IEnumerable<int> numbers)
    {
        var items = numbers.Select(Arms.Item).Where(i => i > 0).Distinct().Order().Take(Most).Select(i => i + 2).ToList(); var call = g.Blocks().SelectMany(b => b).FirstOrDefault(t => t.Is(GclRun.Chara, Loader) && t.Opt('W') == null); var own = g.Blocks().SelectMany(b => b).FirstOrDefault(t => t.Is(GclRun.Chara, Loader) && t.Opt('W') != null);
        if (own != null) { var w = own.Opt('W')!; w.Args.Clear(); w.Args.AddRange(items.ConvertAll(Tok.Int)); return; }
        if (items.Count == 0 || call?.Opt('p')?.Args.Find(a => a.Kind == 8) is not { } next) return;
        var line = new Tok { Kind = 0x80, Args = [.. Gcl.Parse($"chara h{Loader:x6} h{LoaderName:x6} -W {string.Join(' ', items)} -p @{next.Raw[1] | next.Raw[2] << 8}").Where(t => t.Kind != 0), Tok.End] }; int no = g.AddProc(line); next.Raw = [next.Raw[0], (byte)no, (byte)(no >> 8)];
    }
}
