// SPDX-License-Identifier: GPL-2.0-or-later
using System.IO.Compression;
using System.Text;
using Raxa.Core.Scene;

namespace Raxa.Core.Formats;

/// <summary>The user's own PSP disc: an ISO or CSO file, or a folder with PSP_GAME in it. Read in place, never changed.</summary>
public sealed class Disc : IDisposable
{
    /// <summary>The six discs of Portable Ops (1) and Portable Ops Plus (2).</summary>
    public static readonly (string id, int game, string region)[] Known = [("ULUS10202", 1, "us"), ("ULES00645", 1, "eu"), ("ULJM05193", 1, "jp"), ("ULUS10290", 2, "us"), ("ULES01003", 2, "eu"), ("ULJM05261", 2, "jp")];
    public const string StageDir = "psp_game/usrdir/stage/";

    public string Path { get; } public string Id { get; } = ""; public int Game { get; } public string Region { get; } = "us";
    readonly FileStream? _f; readonly uint[]? _index; readonly int _align; readonly long _size; readonly string? _dir;
    /// <summary>Lower-case path: place of its directory record, first sector, length.</summary>
    readonly Dictionary<string, (long record, uint sector, uint length)> _files = [];
    byte[] _block = []; int _blockNo = -1;

    public Disc(string path)
    {
        Path = path; bool good = false;
        try
        {
        if (Directory.Exists(path)) { _dir = Directory.Exists(System.IO.Path.Combine(path, "PSP_GAME")) ? path : throw new MapError("there is no PSP_GAME folder in {0}", System.IO.Path.GetFileName(path)); }
        else
        {
            _f = File.OpenRead(path); var h = new byte[24]; if (_f.Read(h) < 24) throw new MapError("this is not a PSP disc image"); var r = new Bin(h);
            if (Encoding.ASCII.GetString(h, 0, 4) == "CISO")
            {
                _size = (long)r.U64(8); if (r.I32(16) != 2048 || _size <= 0 || _size > 8L << 30) throw new MapError("this CSO file is of a kind that RAXA does not know"); _align = h[21]; int n = (int)((_size + 2047) / 2048); var b = new byte[4 * (n + 1)]; _f.Position = Math.Max(24, r.I32(4)); _f.ReadExactly(b); _index = new uint[n + 1]; Buffer.BlockCopy(b, 0, _index, 0, b.Length);
            }
            else _size = _f.Length;
            var pvd = _size > 17 * 2048 ? Bytes(16 * 2048, 2048) : []; if (pvd.Length == 0 || Encoding.ASCII.GetString(pvd, 1, 5) != "CD001") throw new MapError("this is not a PSP disc image"); var p = new Bin(pvd); Walk((uint)p.I32(158), (uint)p.I32(166), "", 0);
        }
        var sfo = Read("psp_game/param.sfo") ?? throw new MapError("this is not a PSP disc image"); Id = Sfo(sfo, "DISC_ID"); var k = Array.Find(Known, k => k.id == Id); if (k.id == null) throw new MapError("this disc ({0}) is neither Portable Ops nor Portable Ops Plus", Id.Length > 0 ? Id : "?"); (Game, Region) = (k.game, k.region); good = true;
        }
        finally { if (!good) _f?.Dispose(); }
    }

    static string Sfo(byte[] d, string key)
    {
        if (d.Length < 20 || d[1] != 'P' || d[2] != 'S' || d[3] != 'F') return ""; var r = new Bin(d); int keys = r.I32(8), data = r.I32(12), n = r.I32(16);
        for (int i = 0; i < n && 36 + 16 * i <= d.Length; i++) { int e = 20 + 16 * i, k = keys + r.U16(e), len = r.I32(e + 4), at = data + r.I32(e + 12); if (k < d.Length && r.CString(k) == key && at >= 0 && len >= 0 && at + len <= d.Length) return Encoding.UTF8.GetString(d, at, len).TrimEnd('\0'); } return "";
    }

    byte[] Bytes(long at, int n)
    {
        var o = new byte[n]; if (at < 0 || at + n > _size) throw new MapError("the disc image is cut short"); if (_index == null) { _f!.Position = at; _f.ReadExactly(o); return o; }
        for (int done = 0; done < n;) { int b = (int)((at + done) / 2048), off = (int)((at + done) % 2048), k = Math.Min(n - done, 2048 - off); Buffer.BlockCopy(Block(b), off, o, done, k); done += k; } return o;
    }
    byte[] Block(int b)
    {
        if (b == _blockNo) return _block; long a = (long)(_index![b] & 0x7FFFFFFF) << _align, e = (long)(_index[b + 1] & 0x7FFFFFFF) << _align; var raw = new byte[Math.Clamp(e - a, 0, 4096)]; _f!.Position = a; int got = _f.ReadAtLeast(raw, raw.Length, false); var o = new byte[2048];
        if ((_index[b] & 0x80000000) != 0) Buffer.BlockCopy(raw, 0, o, 0, Math.Min(got, 2048)); else using (var z = new DeflateStream(new MemoryStream(raw, 0, got), CompressionMode.Decompress)) z.ReadAtLeast(o, 2048, false); _blockNo = b; return _block = o;
    }

    void Walk(uint sector, uint length, string dir, int depth)
    {
        if (depth > 12 || length == 0 || length > 4 << 20) return; var d = Bytes(sector * 2048L, (int)length); var r = new Bin(d); int at = 0;
        while (at < d.Length)
        {
            int n = d[at]; if (n == 0) { at = (at / 2048 + 1) * 2048; continue; } if (at + n > d.Length || n < 34) break; int name = d[at + 32]; if (33 + name > n) break; var s = Encoding.ASCII.GetString(d, at + 33, name); uint sec = (uint)r.I32(at + 2), len = (uint)r.I32(at + 10); bool sub = (d[at + 25] & 2) != 0; long rec = sector * 2048L + at; at += n; if (name == 1 && s[0] < 2) continue; int semi = s.IndexOf(';'); if (semi >= 0) s = s[..semi]; s = (dir + s).ToLowerInvariant(); if (sub) Walk(sec, len, s + "/", depth + 1); else _files[s] = (rec, sec, len);
        }
    }

    /// <summary>A file of the disc, null when it has none of this name.</summary>
    public byte[]? Read(string path)
    {
        path = path.ToLowerInvariant(); if (_dir != null) { var p = Local(path); return p == null ? null : File.ReadAllBytes(p); } return _files.TryGetValue(path, out var e) ? Bytes(e.sector * 2048L, checked((int)e.length)) : null;
    }
    string? Local(string path) { var at = _dir!; foreach (var part in path.Split('/')) { var hit = Directory.Exists(at) ? Directory.EnumerateFileSystemEntries(at).FirstOrDefault(x => System.IO.Path.GetFileName(x).Equals(part, StringComparison.OrdinalIgnoreCase)) : null; if (hit == null) return null; at = hit; } return at; }

    /// <summary>Names of the stages that hold a map with a script.</summary>
    public List<string> Stages()
    {
        if (_dir != null) { var s = Local(StageDir.TrimEnd('/')); return s == null ? [] : Directory.EnumerateDirectories(s).Where(d => File.Exists(System.IO.Path.Combine(d, "_zar")) || File.Exists(System.IO.Path.Combine(d, "_ZAR"))).Select(d => new DirectoryInfo(d).Name.ToLowerInvariant()).Order().ToList(); }
        return _files.Keys.Where(k => k.StartsWith(StageDir) && k.EndsWith("/_zar")).Select(k => k[StageDir.Length..^5]).Where(k => !k.Contains('/')).Order().ToList();
    }
    public Stage? Open(string stage)
    {
        var b = Read(StageDir + stage + "/_zar"); if (b == null) return null; var s = Stage.From(stage, Zar.Read(b, out _).Select(m => (m.Name, m.Data))); if (s.Plain) s.SetRegion(Region); return s;
    }

    /// <summary>One stage from several discs of the same game: a script, module and font for each region.</summary>
    public static Stage? Open(IEnumerable<Disc> discs, string stage) { Stage? o = null; foreach (var d in discs) { if (d.Open(stage) is not { } s) continue; if (o == null) o = s; else if (!o.Has3.Contains(d.Region)) o.AddRegion(s, d.Region); } return o; }

    /// <summary>A copy of the disc as an ISO in which files can be replaced.</summary>
    public void CopyTo(string iso, Action<double>? progress = null, CancellationToken stop = default)
    {
        if (_dir != null) throw new MapError("a disc image is needed here, not a folder"); var tmp = iso + ".part"; using (var o = File.Create(tmp)) for (long at = 0; at < _size;) { stop.ThrowIfCancellationRequested(); int n = (int)Math.Min(1 << 20, _size - at); o.Write(Bytes(at, n)); at += n; progress?.Invoke((double)at / _size); } File.Move(tmp, iso, true);
    }

    /// <summary>Replaces a file inside an ISO. A longer file goes to the end of the image, where later ones reuse its place.</summary>
    public static void Replace(string iso, string path, byte[] data)
    {
        (long record, uint sector, uint length) e; long end; using (var d = new Disc(iso)) { if (d._index != null || d._dir != null) throw new MapError("a disc image is needed here, not a folder"); if (!d._files.TryGetValue(path.ToLowerInvariant(), out e)) throw new MapError("the disc has no file {0}", path); end = d._files.Values.Max(f => f.sector + (f.length + 2047L) / 2048); }
        using var f = new FileStream(iso, FileMode.Open, FileAccess.ReadWrite); long need = (data.Length + 2047L) / 2048, has = (e.length + 2047L) / 2048; long sector = e.sector; if (need > has && e.sector + has < end) sector = Math.Max(end, (f.Length + 2047) / 2048); f.Position = sector * 2048; f.Write(data); long pad = (need * 2048) - data.Length; if (pad > 0) f.Write(new byte[pad]); if (f.Length % 2048 != 0) f.SetLength((f.Length + 2047) / 2048 * 2048);
        void Both(long at, uint v) { Span<byte> b = stackalloc byte[8]; System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(b, v); System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(b[4..], v); f.Position = at; f.Write(b); } Both(e.record + 2, (uint)sector); Both(e.record + 10, (uint)data.Length); Both(16 * 2048 + 80, (uint)(f.Length / 2048));
    }
    public void Dispose() => _f?.Dispose();
}
