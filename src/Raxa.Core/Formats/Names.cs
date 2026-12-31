// SPDX-License-Identifier: GPL-2.0-or-later
namespace Raxa.Core.Formats;

/// <summary>Words behind the name hashes. The list holds only words whose hash stands in the scripts of the game.</summary>
public static class Names
{
    static readonly Dictionary<uint, string> All = Load();
    static Dictionary<uint, string> Load()
    {
        using var r = new StreamReader(typeof(Names).Assembly.GetManifestResourceStream("names.txt")!); var d = new Dictionary<uint, string>();
        while (r.ReadLine() is { } l) if (l.Length > 0) d.TryAdd(Hash.Str24(l), l);
        return d;
    }
    public static string? Of(uint hash) => All.GetValueOrDefault(hash);
    /// <summary>The word when it is known, else its hash.</summary>
    public static string Show(uint hash) => Of(hash) ?? $"{hash:x6}";
}
