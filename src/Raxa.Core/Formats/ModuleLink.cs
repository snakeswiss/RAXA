// SPDX-License-Identifier: GPL-2.0-or-later
using System.IO.Compression;
using System.Security.Cryptography;

namespace Raxa.Core.Formats;

/// <summary>The .rlc of a stage links its program module to the game. The stock module of n02 (n02kai in Plus) never tells other players that a breakable thing broke; a few more links in this file close the gap, the module itself stays as it is on the disc.</summary>
public static class ModuleLink
{
    sealed record Change(string From, string To, List<(int at, int count, byte[] own)> Parts);
    static readonly Lazy<List<Change>> Known = new(() =>
    {
        using var z = new DeflateStream(typeof(ModuleLink).Assembly.GetManifestResourceStream("links.bin")!, CompressionMode.Decompress); using var r = new BinaryReader(z); var l = new List<Change>();
        for (int n = r.ReadInt32(); n > 0; n--)
        {
            var from = Convert.ToHexString(r.ReadBytes(20)); var to = Convert.ToHexString(r.ReadBytes(20)); var parts = new List<(int, int, byte[])>();
            for (int k = r.ReadInt32(); k > 0; k--) { int at = r.ReadInt32(), count = r.ReadInt32(); parts.Add((at, count, at < 0 ? r.ReadBytes(8 * count) : [])); } l.Add(new(from, to, parts));
        }
        return l;
    });
    static string Sum(byte[] b) => Convert.ToHexString(SHA1.HashData(b));

    /// <summary>Breakable things can work online with this file, or do so already.</summary>
    public static bool CanBreak(byte[] rlc) { var s = Sum(rlc); return Known.Value.Exists(c => c.From == s || c.To == s); }

    /// <summary>The file with the links for breakable things; null when it belongs to another module.</summary>
    public static byte[]? Breakable(byte[] rlc)
    {
        var s = Sum(rlc); if (Known.Value.Exists(c => c.To == s)) return rlc; if (Known.Value.Find(c => c.From == s) is not { } x) return null;
        var o = new MemoryStream(); foreach (var (at, count, own) in x.Parts) if (at < 0) o.Write(own); else o.Write(rlc, 8 * at, 8 * count); var b = o.ToArray(); return Sum(b) == x.To ? b : null;
    }
}
