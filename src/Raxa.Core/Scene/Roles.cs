// SPDX-License-Identifier: GPL-2.0-or-later
using System.Numerics;
using Raxa.Core.Formats;

namespace Raxa.Core.Scene;

/// <summary>What a soldier has in his hands. The scripts give a number, the games have one list of items.</summary>
public static class Arms
{
    /// <summary>Item of every weapon number of the scripts, 0 = nothing. The same in both games.</summary>
    static readonly int[] Items = [0, 2, 2, 1, 1, 8, 8, 8, 12, 12, 14, 14, 4, 4, 3, 3, 13, 13, 10, 15, 15, 17, 17, 16, 16, 18];
    static readonly (int item, string name, string model)[] All =
    [
        (1, "MK22", "mk22"), (2, "M1911A1", "m1911a1"), (3, "SAA", "saa_model"), (4, "Scorpion", "scorpion_vz61_model"), (6, "M16A1", ""), (7, "XM177E2", "xm177"), (8, "AK-47", "akm_model"), (9, "M37", "ithaca_model"), (10, "M870", ""), (11, "M63", "m63_model"),
        (12, "SVD", "svd_doragunov_model"), (13, "Mosin Nagant", "mosin_nagant_model"), (14, "RPG-7", "rpg7_model"), (15, "M10", ""), (16, "Laser rifle", ""), (17, "Machete", ""), (18, "M16A1 + M203", "m16a_m203_model"),
    ];
    /// <summary>Models whose file name is not known, by the hash that the disc has.</summary>
    static readonly Dictionary<int, uint> Hashes = new() { [6] = 0x01D832, [10] = 0x3CABE5, [15] = 0x920FA6, [16] = 0x591D57 };

    public static int Count => Items.Length;
    public static int Item(int number) => number > 0 && number < Items.Length ? Items[number] : 0;
    /// <summary>Several numbers give the same weapon: the later ones add an ability, so the number stays in the name.</summary>
    public static string Name(int number) => Item(number) is > 0 and var i ? $"{All.First(a => a.item == i).name}  ({number})" : number == 0 ? Tr.T("no weapon") : number.ToString();
    /// <summary>Name for lists: weapons that appear twice carry their number.</summary>
    public static string Title(int number) => Plain(number) + (number == Arsenal.WithShield ? " + " + Tr.T("shield") : "") + (Items.Count(i => i == Item(number)) > 1 && number > 0 ? $"  ({number})" : "");
    public static string Plain(int number) => All.FirstOrDefault(a => a.item == Item(number)).name ?? Tr.T("no weapon");
    public static uint Model(int item) => Hashes.TryGetValue(item, out var h) ? h : All.FirstOrDefault(a => a.item == item).model is { Length: > 0 } n ? Hash.Str24(n) : 0;
    public static IEnumerable<uint> Models => All.Select(a => Model(a.item)).Where(h => h != 0);
    /// <summary>Joint of the right hand, and how the games put a weapon into it: barrel along the arm, sights to the thumb.</summary>
    public const uint Hand = 0x25D67D;
    public static Matrix4x4 Grip(int item) { var at = item is 1 or 2 or 3 ? new Vector3(-125.9f, -14.7f, 42.8f) : new Vector3(-132.2f, -8.6f, 36.2f); return new(0, -1, 0, 0, 0, 0, 1, 0, -1, 0, 0, 0, at.X, at.Y, at.Z, 1); }
}

/// <summary>Soldiers of the games: the unit number of a script stands for a model.</summary>
public static class Troops
{
    // text: "Soviet soldier"
    // text: "Soviet soldier, woman"
    // text: "FOX soldier"
    // text: "High-rank officer"
    // text: "Maintenance crew"
    // text: "Scientist"
    // text: "Scientist, woman"
    // text: "High official"
    // text: "Gurlukovich soldier"
    // text: "High-tech soldier"
    // text: "Tengu soldier"
    // text: "SEAL"
    // text: "Genome soldier"
    // text: "Russian soldier, woman"
    // text: "Russian soldier 2, woman"
    static readonly (string model, string name)[] All =
    [
        ("ene", "Soviet soldier"), ("ene_f", "Soviet soldier, woman"), ("fox", "FOX soldier"), ("ind", "High-rank officer"), ("mnt", "Maintenance crew"), ("wor", "Scientist"), ("wor_f", "Scientist, woman"), ("vip", "High official"), ("gbs_p", "Gurlukovich soldier"),
        ("htc_p", "High-tech soldier"), ("tng_p", "Tengu soldier"), ("sel_p", "SEAL"), ("gnm", "Genome soldier"), ("rsn_f", "Russian soldier, woman"), ("rsn_t_f", "Russian soldier 2, woman"),
    ];
    static readonly string[] First = ["ene", "ene_f", "fox", "mnt", "wor", "wor_f", "ind", "vip", "", "ene", "ene_f", "fox", "fox"];
    static readonly string[] Plus = ["ene", "ene_f", "fox", "mnt", "wor", "wor_f", "ind", "vip", "", "", "gbs_p", "htc_p", "tng_p", "sel_p", "gnm", "rsn_f", "rsn_t_f", "", "ene", "ene_f", "fox", "fox", "ind", "gbs_p", "", "tng_p", "sel_p", "gnm", "rsn_f", "rsn_t_f"];

    /// <summary>Model of a unit, "" when it is not known. game: 1 = Portable Ops, 2 = Portable Ops Plus.</summary>
    public static string Model(int game, int unit) { var l = game == 1 ? First : Plus; return unit >= 0 && unit < l.Length ? l[unit] : ""; }
    static readonly string[] Types = ["ene", "fox", "ene_f", "ind", "wor", "wor_f", "mnt", "vip", "gbs_p", "htc_p", "tng_p", "sel_p", "gnm", "rsn_f", "rsn_t_f"];
    /// <summary>Model of a type.</summary>
    public static string Body(int type) => type >= 0 && type < Types.Length ? Types[type] : "";
    /// <summary>The same from the hash of the model, or -1.</summary>
    public static int TypeOf(uint model) => Array.FindIndex(Types, t => Raxa.Core.Hash.Str24(t + "_def") == model);
    /// <summary>Body number that the scripts give together with a unit.</summary>
    public static int Type(int game, int unit) => Math.Max(0, Array.IndexOf(Types, Model(game, unit)));
    static readonly int[] Bodies = [20, 24, 27, 30, 33, 36, 39, 50, 53];
    /// <summary>The scripts number all bodies in one row; those of one unit stand together.</summary>
    public static int Look(int body) { int f = Bodies.LastOrDefault(b => b <= body); return f > 0 && body - f < 4 ? body - f : 0; }
    public static string Name(int game, int unit) => All.FirstOrDefault(a => a.model == Model(game, unit)).name is { } n ? Tr.T(n) : Tr.T("Unit {0}", unit);
}
