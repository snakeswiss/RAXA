// SPDX-License-Identifier: GPL-2.0-or-later
using System.Text;

namespace Raxa.Core.Sound;

/// <summary>Music file of the game: a short head, an ATRAC3plus WAV and the number of the piece once more at the end.</summary>
public static class Bgp
{
    const int Head = 0x54;
    public static bool Is(byte[] b) => b.Length > Head + 200 && b[0] == 'S' && b[1] == 'P' && b[^4] == 'E' && b[^3] == 'P' && Encoding.ASCII.GetString(b, Head, 4) == "RIFF";
    /// <summary>Length of the piece in seconds, as its head tells.</summary>
    public static double Seconds(byte[] b) => BitConverter.ToInt32(b, 0x48) / 1000.0;

    /// <summary>The same music under the number of another piece of the game.</summary>
    public static byte[] As(byte[] stock, byte[] made) { var o = (byte[])made.Clone(); stock.AsSpan(0, 4).CopyTo(o); stock.AsSpan(0x20, 16).CopyTo(o.AsSpan(0x20)); o[^2] = stock[2]; o[^1] = stock[3]; return o; }

    /// <summary>Puts other sound into a music file of the game. Number and date stay, so the game finds the piece as before. Start and end of the loop count from the first sample after the delay.</summary>
    public static byte[] Make(byte[] stock, byte[] frames, int channels, int frameBytes, int samples, int delay, int loopStart, int loopEnd)
    {
        var m = new MemoryStream(); var w = new BinaryWriter(m); w.Write("RIFF"u8); w.Write(0); w.Write("WAVEfmt "u8); w.Write(0x34); w.Write((ushort)0xFFFE); w.Write((short)channels); w.Write(44100); w.Write(44100 * frameBytes / AtracEncoder.Frame); w.Write((short)frameBytes); w.Write((short)0); w.Write((short)0x22); w.Write((short)AtracEncoder.Frame); w.Write(channels == 2 ? 3 : 4);
        w.Write([0xBF, 0xAA, 0x23, 0xE9, 0x58, 0xCB, 0x71, 0x44, 0xA1, 0x19, 0xFF, 0xFA, 0x01, 0xE4, 0xCE, 0x62]); w.Write((short)1); int config = 1 << 13 | channels << 10 | frameBytes / 8 - 1; w.Write((byte)(config >> 8)); w.Write((byte)config); w.Write(0L); w.Write("fact"u8); w.Write(8); w.Write(samples); w.Write(delay);
        w.Write("smpl"u8); w.Write(60); w.Write(0L); w.Write(1000000000 / 44100 + 1); w.Write(60); w.Write(0L); w.Write(0); w.Write(1); w.Write(24); w.Write(0L); w.Write(loopStart + delay); w.Write(loopEnd + delay - 1); w.Write(0L); w.Write("data"u8); w.Write(frames.Length); w.Write(frames); var riff = m.ToArray(); BitConverter.GetBytes(riff.Length - 8).CopyTo(riff, 4);
        var o = new byte[(Head + riff.Length + 4 + 0x7FF) & ~0x7FF]; stock.AsSpan(0, Head).CopyTo(o); riff.CopyTo(o, Head); BitConverter.GetBytes(o.Length).CopyTo(o, 4); o[0x30] = 100; BitConverter.GetBytes((int)(samples * 1000L / 44100)).CopyTo(o, 0x48); BitConverter.GetBytes(riff.Length).CopyTo(o, 0x50); o[^4] = (byte)'E'; o[^3] = (byte)'P'; o[^2] = stock[2]; o[^1] = stock[3]; return o;
    }
}
