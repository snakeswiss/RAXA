// SPDX-License-Identifier: GPL-2.0-or-later
using System.Numerics;
using Raxa.Core.Formats;

namespace Raxa.Core.Scene;

/// <summary>What a soldier has in his hands. The scripts give a number, the games have one list of items.</summary>
public static class Arms
{
    /// <summary>Item of every weapon number of the scripts, 0 = nothing. The same in both games.</summary>
    static readonly int[] Items = [0, 2, 2, 1, 1, 8, 8, 8, 12, 12, 14, 14, 4, 4, 3, 3, 13, 13, 10, 15, 15, 17, 17, 16, 16, 18];
    static readonly (int item, string name, uint model, int own)[] All =
    [
        (1, "M16A1", 0x01D832, 8), (2, "AK-47", 0x6D9111, 10), (3, "XM177E2", 0xB74B1E, 9), (4, "Scorpion", 0xF6D54A, 6), (5, "M10", 0x920FA6, 7), (6, "M63", 0x77DA91, 13), (7, "MK22", 0x383272, 3), (8, "M1911A1", 0xA96BF6, 4), (9, "SAA", 0x7F3E11, 5),
        (10, "SVD", 0xDB2C8F, 14), (11, "Mosin Nagant", 0x7DE615, 15), (12, "M37", 0x6D846E, 11), (13, "M870", 0x3CABE5, 12), (14, "RPG-7", 0xBC639F, 16), (15, "FAMAS", 0x614074, 33), (16, "M4A1", 0x41568F, 34), (17, "AKS74-U", 0x612AF0, 35), (18, "P90", 0x3163C5, 37),
    ];

    public static int Count => Items.Length;
    public static int Item(int number) => number > 0 && number < Items.Length ? Items[number] : 0;
    /// <summary>Several numbers give the same weapon: the later ones add an ability, so the number stays in the name.</summary>
    public static string Name(int number) => Item(number) is > 0 and var i ? $"{All.First(a => a.item == i).name}  ({number})" : number == 0 ? Tr.T("no weapon") : number.ToString();
    /// <summary>Name for lists: weapons that appear twice carry their number.</summary>
    public static string Title(int number) => Plain(number) + (number == Arsenal.WithShield ? " + " + Tr.T("shield") : "") + (Items.Count(i => i == Item(number)) > 1 && number > 0 ? $"  ({number})" : "");
    public static string Plain(int number) => All.FirstOrDefault(a => a.item == Item(number)).name ?? Tr.T("no weapon");
    public static uint Model(int item) => All.FirstOrDefault(a => a.item == item).model;
    /// <summary>The player's number of a weapon: the loader of a stage counts that way.</summary>
    public static int Own(int item) => All.FirstOrDefault(a => a.item == item).own;
    public static IEnumerable<uint> Models => All.Select(a => a.model);
    /// <summary>Joint of the right hand, and how the games put a weapon into it: barrel along the arm, sights to the thumb.</summary>
    public const uint Hand = 0x25D67D;
    public static Matrix4x4 Grip(int item) { var at = item is 7 or 8 or 9 ? new Vector3(-125.9f, -14.7f, 42.8f) : new Vector3(-132.2f, -8.6f, 36.2f); return new(0, -1, 0, 0, 0, 0, 1, 0, -1, 0, 0, 0, at.X, at.Y, at.Z, 1); }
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
