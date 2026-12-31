// SPDX-License-Identifier: GPL-2.0-or-later
using System.Numerics;
using Raxa.Core.Formats;

namespace Raxa.Core.Scene;

/// <summary>A character model in a motion: places and normals of all its corners.</summary>
public sealed class Puppet
{
    public readonly Mdp Model; readonly Mtar? _m; readonly int[] _joint; readonly Quaternion[] _turn; readonly Vector3[] _at; public readonly Vector3[] P, N;

    public Puppet(Mdp model, Mtar? motions)
    {
        Model = model; _m = motions; int n = model.Bones.Count; _joint = new int[n]; _turn = new Quaternion[n]; _at = new Vector3[n]; P = [.. model.Faces.P]; N = [.. model.Faces.N];
        for (int i = 0; i < n; i++) _joint[i] = motions == null ? -1 : Array.IndexOf(motions.Joints, model.Bones[i].Name);
    }

    /// <summary>Unit of the hips' way in the motion files.</summary>
    public const float Unit = 128;

    static Vector3 Drift(Mtar.Motion m, float t) { if (m.Root.Length < 2) return default; var d = Mtar.At(m.Root, m.Frames) - Mtar.At(m.Root, 0); return new Vector3(d.X, 0, d.Z) * (t / m.Frames); }

    /// <summary>The way that the motion goes in one round is taken out, so it stays on its place.</summary>
    /// <param name="over">A second motion for spine, arms and head: how a weapon is held.</param>
    public void Pose(Mtar.Motion? m, float frame, Quaternion? head = null, Mtar.Motion? over = null)
    {
        var b = Model.Bones; if (b.Count == 0 || Model.Skin.Count == 0) return; float t = m == null ? 0 : frame % m.Frames, to = over == null ? 0 : frame % over.Frames;
        for (int i = 0; i < b.Count; i++)
        {
            var q = over != null && _joint[i] is >= 1 and <= 12 && _joint[i] < over.Turns.Length ? Mtar.At(over.Turns[_joint[i]], to) : m != null && _joint[i] >= 0 && _joint[i] < m.Turns.Length ? Mtar.At(m.Turns[_joint[i]], t) : i == 1 && head is { } h ? h : Quaternion.Identity; int p = b[i].Parent;
            if (p < 0 || p >= i) { _turn[i] = q; _at[i] = m is { Root.Length: > 0 } ? (Mtar.At(m.Root, t) - Drift(m, t)) * Unit : b[i].At; } else { _turn[i] = _turn[p] * q; _at[i] = _at[p] + Vector3.Transform(b[i].At - b[p].At, _turn[p]); }
        }
        var S = Model.Skin; var F = Model.Faces;
        for (int i = 0; i < P.Length && i < S.Count; i++)
        {
            var (j, w) = S[i]; Vector3 p = default, n = default; for (int k = 0; k < 4; k++) { float v = w[k]; if (v <= 0) continue; int c = (int)(j >> 8 * k & 255); if (c >= b.Count) continue; p += v * (_at[c] + Vector3.Transform(F.P[i] - b[c].At, _turn[c])); n += v * Vector3.Transform(F.N[i], _turn[c]); }
            P[i] = p; N[i] = n.LengthSquared() > 0 ? Vector3.Normalize(n) : n;
        }
    }
    /// <summary>Place and turn of a joint in the current pose.</summary>
    public (Vector3 at, Quaternion turn)? Joint(uint name) { int i = Model.Bones.FindIndex(x => x.Name == name); return i < 0 ? null : (_at[i], _turn[i]); }
}
