// SPDX-License-Identifier: GPL-2.0-or-later
using System.Numerics;

namespace Raxa.Core;

/// <summary>Double precision vector. World units: 1000 = 1 m, Y up.</summary>
public readonly record struct V3(double X, double Y, double Z)
{
    public static readonly V3 Zero = new(0, 0, 0), One = new(1, 1, 1), Up = new(0, 1, 0);
    public double this[int i] => i == 0 ? X : i == 1 ? Y : Z;
    public static V3 operator +(V3 a, V3 b) => new(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
    public static V3 operator -(V3 a, V3 b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
    public static V3 operator -(V3 a) => new(-a.X, -a.Y, -a.Z);
    public static V3 operator *(V3 a, double s) => new(a.X * s, a.Y * s, a.Z * s);
    public static V3 operator *(double s, V3 a) => a * s;
    public static V3 operator /(V3 a, double s) => new(a.X / s, a.Y / s, a.Z / s);
    public V3 Mul(V3 b) => new(X * b.X, Y * b.Y, Z * b.Z);
    public double Dot(V3 b) => X * b.X + Y * b.Y + Z * b.Z;
    public V3 Cross(V3 b) => new(Y * b.Z - Z * b.Y, Z * b.X - X * b.Z, X * b.Y - Y * b.X);
    public double Length => Math.Sqrt(Dot(this));
    public V3 Unit { get { var l = Length; return l < 1e-12 ? Zero : this / l; } }
    public V3 Min(V3 b) => new(Math.Min(X, b.X), Math.Min(Y, b.Y), Math.Min(Z, b.Z));
    public V3 Max(V3 b) => new(Math.Max(X, b.X), Math.Max(Y, b.Y), Math.Max(Z, b.Z));
    public V3 Abs => new(Math.Abs(X), Math.Abs(Y), Math.Abs(Z));
    public V3 Round => new(Math.Round(X), Math.Round(Y), Math.Round(Z));
    public double MaxPart => Math.Max(X, Math.Max(Y, Z));
    public V3 With(int i, double v) => i == 0 ? new(v, Y, Z) : i == 1 ? new(X, v, Z) : new(X, Y, v);
    public Vector3 F => new((float)X, (float)Y, (float)Z);
    public static V3 From(Vector3 v) => new(v.X, v.Y, v.Z);
    public V3 Transform(Matrix4x4 m) => From(Vector3.Transform(F, m));

    public override string ToString() => $"{X:0.##} {Y:0.##} {Z:0.##}";

    /// <summary>Area normal of a polygon (length = area).</summary>
    public static V3 Newell(IReadOnlyList<V3> v)
    {
        double x = 0, y = 0, z = 0;
        for (int i = 0; i < v.Count; i++)
        {
            var a = v[i]; var b = v[(i + 1) % v.Count];
            x += (a.Y - b.Y) * (a.Z + b.Z); y += (a.Z - b.Z) * (a.X + b.X); z += (a.X - b.X) * (a.Y + b.Y);
        }
        return new(x / 2, y / 2, z / 2);
    }
}

/// <summary>Axis aligned box.</summary>
public struct Box
{
    public V3 Lo, Hi;
    public static Box Empty => new() { Lo = new(1e30, 1e30, 1e30), Hi = new(-1e30, -1e30, -1e30) };
    public Box(V3 lo, V3 hi) { Lo = lo; Hi = hi; }
    public void Add(V3 p) { Lo = Lo.Min(p); Hi = Hi.Max(p); }
    public void Add(Box b) { if (b.IsEmpty) return; Lo = Lo.Min(b.Lo); Hi = Hi.Max(b.Hi); }
    public readonly bool IsEmpty => Lo.X > Hi.X;
    public readonly V3 Center => (Lo + Hi) / 2;
    public readonly V3 Size => IsEmpty ? V3.Zero : Hi - Lo;
    public readonly bool Meets(Box b) => Lo.X <= b.Hi.X && Hi.X >= b.Lo.X && Lo.Y <= b.Hi.Y && Hi.Y >= b.Lo.Y && Lo.Z <= b.Hi.Z && Hi.Z >= b.Lo.Z;
}
