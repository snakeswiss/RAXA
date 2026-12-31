// SPDX-License-Identifier: GPL-2.0-or-later
using System.Numerics;
using ImGuiNET;
using Raxa.Core;
using Raxa.Core.Formats;
using Raxa.Core.Scene;
using Raxa.Render;
using Raxa.Ui;

namespace Raxa;

/// <summary>A walk over the map with the rules of its collision: walls, floors, crawl zones, railings, ledges, ladders.</summary>
sealed partial class App
{
    public bool Walking; readonly ViewSet WalkView = new() { Grid = false, Guides = false, Labels = false }; Solid _wHold = null!; Vector3 _me, _vel; float _look, _pitch, _eyeY = 1550; bool _ground, _low, _third = true; float _steps, _swing; LadderObj? _onLadder; CatchObj? _hang; string _wText = ""; Camera _saved = new(); double _wStart; float _fell;

    public void StartWalk()
    {
        var f = Doc!.All<ColObj>().Where(c => c.From >= 0).SelectMany(c => c.Faces).ToList(); if (f.Count == 0) { Say(L("The map has no collision yet: there is nothing to walk on."), Grade.Warning); return; } _wHold = Solid.Of(f, Surface.Holds);
        var sp = Chosen.OfType<PlaceObj>().FirstOrDefault() ?? Doc.All<PlaceObj>().FirstOrDefault(p => PlaceNames.Find(p.P.Name, out int l, out _) && l == 0 && FloorAt(p.P.Pos.F + Vector3.UnitY * 500, 4000) != null); _saved.Focus = Cam.Focus; _saved.Dist = Cam.Dist; _saved.Yaw = Cam.Yaw; _saved.Pitch = Cam.Pitch; _saved.Flat = Cam.Flat; _saved.Fov = Cam.Fov; Cam.Flat = false;
        _me = sp?.P.Pos.F ?? Cam.Focus; if (sp == null || FloorAt(_me + Vector3.UnitY * 500, 4000) == null) { var hit = Hit(_vs / 2, true); _me = (hit?.p ?? Doc.Bounds().Center).F; } _me.Y += 50; _look = (float)(sp?.Yaw ?? 0); _pitch = 0; _vel = default; _onLadder = null; _hang = null; _low = false; _fell = 0; Walking = true; _wStart = Now; UseTool(Tool.Select); WalkView.Shade = Shade.Game;
    }
    void EndWalk() { Walking = false; Scene.Body.Clear(); Cam.Focus = _saved.Focus; Cam.Dist = _saved.Dist; Cam.Yaw = _saved.Yaw; Cam.Pitch = _saved.Pitch; Cam.Flat = _saved.Flat; Cam.Fov = 55; }

    readonly List<(float y, int tri)> _wc = [];
    float? FloorAt(Vector3 p, float down) { float? b = null; foreach (var (x, z) in new[] { (0f, 0f), (180f, 0f), (-180f, 0f), (0f, 180f), (0f, -180f) }) { _wHold.Column(p.X + x + .3f, p.Z + z + .3f, _wc); foreach (var (y, t) in _wc) if (y <= p.Y && y >= p.Y - down && _wHold.N[t].Y > .45f) { if (b == null || y > b) b = y; break; } } return b; }

    /// <summary>Pushes the body (a ball at two heights) out of walls.</summary>
    Vector3 Push(Vector3 p, Vector3 d)
    {
        for (int i = 0; i < 3 && d.LengthSquared() > .01f; i++) { float L = d.Length(); var dir = d / L; bool hit = false; foreach (float h in _low ? new[] { 300f } : [500f, 1100, 1600]) { if (_wHold.Cast(p + Vector3.UnitY * h, dir, L + 320, out float t, out int tri, 1)) { var n = _wHold.N[tri] with { Y = 0 }; if (n.LengthSquared() < .01f) continue; n = Vector3.Normalize(n); float k = Vector3.Dot(d, n); if (k < 0) { d -= n * k; if (t < 320) d += n * MathF.Min(40, 320 - t); hit = true; break; } } } if (!hit) break; } return d;
    }

    void WalkTick(float dt)
    {
        var io = ImGui.GetIO(); bool K(ImGuiKey k) => ImGui.IsKeyDown(k); if (ImGui.IsKeyPressed(ImGuiKey.Escape, false)) { EndWalk(); return; } if (ImGui.IsKeyPressed(ImGuiKey.V, false)) _third = !_third; if (ImGui.IsMouseDown(ImGuiMouseButton.Left) || ImGui.IsMouseDown(ImGuiMouseButton.Right)) { _look -= io.MouseDelta.X * .22f; _pitch = Math.Clamp(_pitch + io.MouseDelta.Y * .22f, -80, 80); } if (K(ImGuiKey.LeftArrow)) _look += 90 * dt; if (K(ImGuiKey.RightArrow)) _look -= 90 * dt;
        var f = Item.Way(_look).F; var r = new Vector3(-f.Z, 0, f.X); var v = Vector3.Zero; if (K(ImGuiKey.W) || K(ImGuiKey.UpArrow)) v += f; if (K(ImGuiKey.S) || K(ImGuiKey.DownArrow)) v -= f; if (K(ImGuiKey.D)) v += r; if (K(ImGuiKey.A)) v -= r; if (v.LengthSquared() > 0) v = Vector3.Normalize(v); if (_onLadder != null) _face = (float)_onLadder.Yaw!.Value; else if (_hang != null) _face = (float)Item.Wrap(_hang.Yaw!.Value + 180); else if (v.LengthSquared() > 0) _face += MathF.IEEERemainder((float)(Math.Atan2(v.X, v.Z) * 180 / Math.PI) - _face, 360) * MathF.Min(1, dt * 12); bool use = ImGui.IsKeyPressed(ImGuiKey.Space, false); _wText = "";
        if (ImGui.IsKeyPressed(ImGuiKey.C, false)) _low = !_low || _wHold.Blocked(_me + Vector3.UnitY * 100, _me + Vector3.UnitY * 1500);
        if (_onLadder is { } l) { _me += Vector3.UnitY * (v.LengthSquared() > 0 ? MathF.Sign(Vector3.Dot(v, f)) * 2000 * dt : 0); _wText = L("On the ladder: forward climbs, back goes down, SPACE lets go."); if (_me.Y >= l.Base.Y + l.Height) { _me = (l.Base + Item.Way(l.Yaw!.Value) * 600 + new V3(0, l.Height + 100, 0)).F; _onLadder = null; } else if (_me.Y < l.Base.Y - 50 || use) { _onLadder = null; _vel = default; } }
        else if (_hang is { } h) { var a = h.A.F; var b = h.B.F; var d = Vector3.Normalize(b - a); float s = Math.Clamp(Vector3.Dot(_me - a, d) + Vector3.Dot(v, d) * 900 * dt, 0, (float)h.Length); _me = a + d * s + h.Out.F * 350 - Vector3.UnitY * 1900; _look = (float)Item.Wrap(h.Yaw!.Value + 180); _wText = L("Hanging: left and right move along, SPACE climbs up, C lets go."); if (use) { _me = a + d * s - h.Out.F * 500 + Vector3.UnitY * 80; _hang = null; _vel = default; } else if (ImGui.IsKeyPressed(ImGuiKey.C, false)) { _hang = null; _low = false; _vel = default; } }
        else
        {
            float speed = _low ? 1300 : K(ImGuiKey.LeftShift) ? 7000 : 4200; var step = Push(_me, v * speed * dt); var next = _me + step; var fl = FloorAt(next + Vector3.UnitY * 450, 600); if (_ground && fl is { } y && _vel.Y <= 0) { next.Y += Math.Clamp(y - next.Y, -900 * dt * 6, 900 * dt * 8); _vel.Y = 0; _fell = 0; if (MathF.Abs(next.Y - y) < 1) next.Y = y; }
            else { _vel.Y -= 18000 * dt; float dy = _vel.Y * dt; var under = FloorAt(next + Vector3.UnitY * 450, 450 - dy + 10); if (under is { } u && next.Y + dy <= u) { next.Y = u; _vel.Y = 0; _ground = true; _fell = 0; } else { next.Y += dy; _fell -= dy; _ground = false; } }
            foreach (var c in Doc!.All<CatchObj>()) { var o = c.Out.F; var a = c.A.F; var d = Vector3.Normalize(c.B.F - a); float s = Vector3.Dot(next - a, d), off = Vector3.Dot(next - a, o); if (s < -100 || s > c.Length + 100) continue; if (c.Kind == CatchKind.Ledge && !_ground && off is > -200 and < 700 && next.Y < a.Y + 100 && next.Y > a.Y - 900 && !K(ImGuiKey.LeftShift)) { _hang = c; break; } if (c.Kind == CatchKind.Railing && _ground && MathF.Abs(next.Y - a.Y) < 400 && off is > -1300 and < 0) { _wText = L("Railing: SPACE climbs over and hangs (TRIANGLE in the game)."); if (use) { _hang = c; break; } } }
            _ground = _vel.Y == 0 && FloorAt(next + Vector3.UnitY * 450, 480) != null; _me = next; if (_hang == null) foreach (var c in Doc.All<LadderObj>()) { var fy = Item.Way(c.Yaw!.Value).F; if (Vector3.Distance(_me, c.Base.F - fy * 400) < 900 && MathF.Abs(_me.Y - (float)c.Base.Y) < 700) { _wText = L("Ladder: SPACE climbs."); if (use) { _onLadder = c; _me = c.Base.F - fy * 350; _look = (float)c.Yaw.Value; } } else if (Vector3.Distance(_me, (c.Base + new V3(0, c.Height, 0)).F + fy * 500) < 900) { _wText = L("Ladder: SPACE goes down."); if (use) { _onLadder = c; _me = c.Base.F - fy * 350 + Vector3.UnitY * (c.Height - 300); _look = (float)c.Yaw.Value; } } }
            // climbing 1 m
            if (use && _hang == null && _onLadder == null && _ground) { var up = FloorAt(_me + f * 700 + Vector3.UnitY * 1150, 1100); if (up is { } q && q > _me.Y + 300 && !_wHold.Blocked(_me + Vector3.UnitY * 1300, _me + f * 700 + Vector3.UnitY * 1300)) { _me = _me + f * 700; _me.Y = q + 5; } }
        }
        var gone = (_me - _was) with { Y = _onLadder != null ? _me.Y - _was.Y : 0 }; float far = gone.Length(); if (far < 1000) { _steps += far / 1000; _swing += (Math.Clamp(far / Math.Max(dt, 1e-3f) / 4200, 0, 1.3f) - _swing) * MathF.Min(1, dt * 10); } _was = _me;
        foreach (var z in Doc!.All<ZoneObj>()) { var q = Item.Spin(V3.From(_me) + new V3(0, 200, 0) - z.Z.Center, -(z.Yaw ?? 0)).Abs; if (q.X > z.Z.Half.X || q.Y > z.Z.Half.Y || q.Z > z.Z.Half.Z) continue; var k = ZoneKind.Key(z.Z.Id); if (k == "zone.crawl") { _wText = L("Crawl zone: the game looks through the eyes of the soldier here."); if (!_low) _wText += " " + L("Press C to lie down."); } else if (k?.StartsWith("zone.kill") == true) _wText = L("Kill zone: a player dies here."); else if (k == "zone.indoor") _wText = _wText.Length > 0 ? _wText : L("Indoor zone: no dust in front of the camera."); }
        if (_fell > 60000 || _me.Y < Doc.Bounds().Lo.Y - 20000) { Say(L("You fell off the map."), Grade.Warning); EndWalk(); return; }
        bool eyes = !_third || _low && _wText.StartsWith(L("Crawl zone: the game looks through the eyes of the soldier here.")); _eyeY += ((_low ? 350 : _hang != null ? 2250 : 1550) - _eyeY) * MathF.Min(1, dt * 12); Cam.Yaw = _look + 180; Cam.Pitch = _pitch; Cam.Fov = eyes ? 70 : 58; var eye = _me + Vector3.UnitY * _eyeY; if (_hang != null && eyes) eye += _hang.Out.F * 200; if (eyes) { Cam.Dist = 100; Cam.Focus = eye + Cam.Dir * 100; } else { float dist = 3400; if (_wHold.Cast(eye, -Cam.Dir, dist, out float t, out _, 1)) dist = MathF.Max(300, t - 150); Cam.Dist = dist; Cam.Focus = eye; } Scene.Body.Clear(); if (!eyes) Figure.Draw(Scene.Body, _me, _face, _steps, _swing, _onLadder != null ? Pose.Climb : _hang != null ? Pose.Hang : _low ? Pose.Crawl : _ground ? Pose.Stand : Pose.Fall, Cam.Eye, (p, n) => Scene.OnSoldier(Doc!, p, n));
    }

    Vector3 _was; float _face;

    void WalkHud(Vector2 p, Vector2 s)
    {
        var dl = ImGui.GetWindowDrawList(); float k = Theme.S; var c = p + s / 2; if (!_third) { dl.AddLine(c - new Vector2(8, 0) * k, c + new Vector2(8, 0) * k, 0xB0FFFFFF, 1.5f); dl.AddLine(c - new Vector2(0, 8) * k, c + new Vector2(0, 8) * k, 0xB0FFFFFF, 1.5f); }
        var t = L("W A S D: walk   Shift: run   C: lie down   SPACE: climb   V: through the eyes   Esc: end"); void Line(string x, float y, Vector4 bg, ImFontPtr f) { ImGui.PushFont(f); x = Loc.Show(x); var ts = ImGui.CalcTextSize(x); var q = new Vector2(p.X + (s.X - ts.X) / 2, y); dl.AddRectFilled(q - new Vector2(12, 6) * k, q + ts + new Vector2(12, 6) * k, Theme.U(bg, .86f), 7 * k); dl.AddText(q, 0xFFFFFFFF, x); ImGui.PopFont(); } Line(t, p.Y + s.Y - 34 * k, Theme.Bg, Theme.Small); if (_wText.Length > 0) Line(_wText, p.Y + s.Y - 80 * k, Theme.Accent, Theme.Bold);
        ImGui.SetCursorScreenPos(p + new Vector2(s.X - 130 * k, 12 * k)); if (W.Btn(L("End the walk"), Ico.Close, true)) EndWalk();
    }
}
