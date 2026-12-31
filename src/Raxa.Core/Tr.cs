// SPDX-License-Identifier: GPL-2.0-or-later
using System.Globalization;

namespace Raxa.Core;

/// <summary>Texts for the user. The English text is the key; the program sets Map to its language.</summary>
public static class Tr
{
    public static Func<string, string> Map = s => s;
    public static string T(string s, params object[] a) => a.Length == 0 ? Map(s) : string.Format(CultureInfo.InvariantCulture, Map(s), a);
    /// <summary>What went wrong, for the user; details of the file formats stay out.</summary>
    public static string Why(Exception e) => e is MapError or IOException or UnauthorizedAccessException ? e.Message : T("this file is damaged or of a kind that RAXA does not know");
}

/// <summary>A problem the user can understand; the text is already in his language.</summary>
public class MapError(string text, params object[] a) : FormatException(Tr.T(text, a));
