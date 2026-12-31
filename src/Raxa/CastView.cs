// SPDX-License-Identifier: GPL-2.0-or-later
using System.Numerics;
using ImGuiNET;
using Raxa.Core;
using Raxa.Core.Formats;
using Raxa.Core.Scene;
using Raxa.Render;
using Raxa.Ui;

namespace Raxa;

/// <summary>Soldiers, dogs, cameras, claymores, bosses and the player as they look in the game, on their rounds.</summary>
sealed partial class App
{
    Cast? _cast; Stage? _castBase; bool _castDisc; readonly Dictionary<int, DiscModels?> _discModels = []; readonly Dictionary<int, Figure.Actor> _actors = []; double _round;
    /// <summary>Where each of them is shown now.</summary>
    readonly Dictionary<int, (V3 at, double way)> _shown = [];

    DiscModels? DiscOf(int game)
    {
        if (_discModels.TryGetValue(game, out var m)) return m; var d = Discs(game).FirstOrDefault(); if (d == null) return null; _discModels[game] = null; var p = d.Path;
        Run(L("Reading models from your disc"), t => { using var x = new Disc(p); return DiscModels.Read(x, t); }, r => _discModels[game] = r); return null;
    }

    Cast? TheCast()
    {
        if (Doc is not { Mission: not null } d) return null; var disc = DiscOf(GameOf(d.Base)); if (_cast == null || !ReferenceEquals(_castBase, d.Base) || _castDisc != (disc != null)) { _cast = new Cast(d.Base, disc); _castBase = d.Base; _castDisc = disc != null; _actors.Clear(); } return _cast;
    }

    /// <summary>The model that an item is shown with, null = marks only.</summary>
    Figure? FigureOf(Item i) => TheCast() is { } c ? i switch { GuardObj g => c.Of(g), ThingObj t => c.Of(t), _ => null } : null;

    /// <summary>Stands everybody on his place for this frame.</summary>
    void PlayCast(float dt)
    {
        Scene.Actors.Clear(); _shown.Clear(); if (Doc is not { Mission: not null } d || TheCast() is not { } cast || !View.Places && Step != Step.Spawns && !Walking) return; if (View.Play) _round += dt;
        var routes = d.All<RouteObj>().GroupBy(r => r.R.Name).ToDictionary(g => g.Key, g => g.First()); float sec = (float)Now;
        foreach (var i in d.Items)
        {
            if (i.Hidden) continue; bool on = Sel.Has(i.Id) || i is GuardObj q && routes.TryGetValue(q.Route, out var qr) && Sel.Has(qr.Id); var f = i switch { GuardObj g => cast.Of(g), ThingObj t => cast.Of(t), _ => null }; if (f == null) continue;
            V3 at = i.Position; double way = i.Yaw ?? 0, tilt = 0, sweep = 0; int motion = f.Idle; float frame = (sec + i.Id * .37f) * (float)Figure.Rate; ColRoute? r = i switch { GuardObj g => routes.GetValueOrDefault(g.Route)?.R, ThingObj { Kind: ThingKind.Dog } t => routes.GetValueOrDefault(t.Seat)?.R, _ => null };
            // the chosen one stands at his start, or at the chosen stop, so that he can be placed
            if (on && r != null && routes.GetValueOrDefault(i is GuardObj g1 ? g1.Route : ((ThingObj)i).Seat) is { } ro && ro.At >= 0 && ro.At < r.Stops.Count && Sel.Has(ro.Id)) { var s = r.Stops[ro.At]; at = s.Pos; way = Item.Wrap(Math.Atan2(s.Look.X - s.Pos.X, s.Look.Z - s.Pos.Z) * 180 / Math.PI); }
            else if (r is { Stops.Count: > 1 } && View.Play && !on) { var s = Patrol.At(r, _round + (i is GuardObj { Start: > 0 } g ? g.Start * 3 : 0)); at = s.At; way = s.Way; if (s.Walks && (s.Steep ? f.Slow : f.Walk) is >= 0 and var w) { motion = w; frame = (float)(s.Gone / Math.Max(1, f.Speed(w)) * Figure.Rate); } }
            if (i is ThingObj { Kind: ThingKind.Camera or ThingKind.GunCamera } c) { if (routes.GetValueOrDefault(c.Seat) is { R.Stops.Count: > 0 } cr) { var v = cr.R.Stops[0].Look - cr.R.Stops[0].Pos; tilt = Math.Atan2(-v.Y, Math.Sqrt(v.X * v.X + v.Z * v.Z)) * 180 / Math.PI; } if (View.Play && c.Left + c.Right > 0) sweep = (c.Right + c.Left) / 2 * Math.Sin(_round * .9 + i.Id) + (c.Left - c.Right) / 2; }
            _shown[i.Id] = (at, way + sweep); var m = Matrix4x4.CreateRotationY((float)(way * Math.PI / 180)) * Matrix4x4.CreateTranslation(at.F);
            if (Cam.Screen(at.F + Vector3.UnitY * 900) is not { } sp || sp.X < -400 || sp.Y < -400 || sp.X > _vs.X + 400 || sp.Y > _vs.Y + 400) { if (Vector3.Distance(Cam.Eye, at.F) > 4000) continue; }
            if (!_actors.TryGetValue(i.Id, out var a) || !ReferenceEquals(a.Figure, f)) _actors[i.Id] = a = f.Make(); bool moved = i is ThingObj { Kind: ThingKind.Camera or ThingKind.GunCamera } ? a.Head(sweep, tilt) : a.Pose(motion, f.Motion(motion) is { } mo ? frame % mo.Frames : 0); Scene.Actors.Add((a, m, Sel.Has(i.Id), moved));
        }
    }
}
