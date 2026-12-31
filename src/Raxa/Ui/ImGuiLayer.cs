// SPDX-License-Identifier: GPL-2.0-or-later
using System.Runtime.InteropServices;
using ImGuiNET;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Windowing.Desktop;
using OpenTK.Windowing.GraphicsLibraryFramework;
using Raxa.Render;

namespace Raxa.Ui;

/// <summary>Connects Dear ImGui with the window and with OpenGL.</summary>
sealed unsafe class ImGuiLayer
{
    readonly NativeWindow _w; Shader _sh = null!; int _vao, _vbo, _ebo, _font; int _vs = 4000, _es = 8000; readonly bool[] _down = new bool[5]; readonly GLFWCallbacks.CharCallback _char; readonly GLFWCallbacks.KeyCallback _key; readonly GLFWCallbacks.ScrollCallback _scroll; readonly GLFWCallbacks.MouseButtonCallback _mouse; readonly nint[] _cursors = new nint[9];
    /// <summary>Test runs move the mouse themselves.</summary>
    public bool Fake;

    public ImGuiLayer(NativeWindow w)
    {
        _w = w; ImGui.CreateContext(); var io = ImGui.GetIO(); io.NativePtr->IniFilename = null; io.BackendFlags |= ImGuiBackendFlags.RendererHasVtxOffset | ImGuiBackendFlags.HasMouseCursors; io.ConfigFlags |= ImGuiConfigFlags.NavEnableKeyboard; io.ConfigWindowsMoveFromTitleBarOnly = true;
        _sh = new Shader("layout(location=0) in vec2 p; layout(location=1) in vec2 u; layout(location=2) in vec4 c; uniform mat4 m; out vec2 U; out vec4 C; void main(){ U=u; C=c; gl_Position=m*vec4(p,0,1); }", "in vec2 U; in vec4 C; uniform sampler2D t; out vec4 o; void main(){ o=C*texture(t,U); }");
        _vao = GL.GenVertexArray(); _vbo = GL.GenBuffer(); _ebo = GL.GenBuffer(); GL.BindVertexArray(_vao); GL.BindBuffer(BufferTarget.ArrayBuffer, _vbo); GL.BufferData(BufferTarget.ArrayBuffer, _vs * 20, 0, BufferUsageHint.DynamicDraw); GL.BindBuffer(BufferTarget.ElementArrayBuffer, _ebo); GL.BufferData(BufferTarget.ElementArrayBuffer, _es * 2, 0, BufferUsageHint.DynamicDraw);
        GL.EnableVertexAttribArray(0); GL.VertexAttribPointer(0, 2, VertexAttribPointerType.Float, false, 20, 0); GL.EnableVertexAttribArray(1); GL.VertexAttribPointer(1, 2, VertexAttribPointerType.Float, false, 20, 8); GL.EnableVertexAttribArray(2); GL.VertexAttribPointer(2, 4, VertexAttribPointerType.UnsignedByte, true, 20, 16);
        _char = (_, c) => { if (!Fake) ImGui.GetIO().AddInputCharacter(c); }; _scroll = (_, x, y) => { if (!Fake) ImGui.GetIO().AddMouseWheelEvent((float)x, (float)y); }; _mouse = (_, b, a, _) => { if (!Fake && (int)b < 5) ImGui.GetIO().AddMouseButtonEvent((int)b, a == InputAction.Press); };
        _key = (win, k, _, a, _) => { if (a == InputAction.Repeat || Fake) return; Mods(win); var m = Map(k); if (m != ImGuiKey.None) ImGui.GetIO().AddKeyEvent(m, a == InputAction.Press); };
        GLFW.SetCharCallback(w.WindowPtr, _char); GLFW.SetScrollCallback(w.WindowPtr, _scroll); GLFW.SetMouseButtonCallback(w.WindowPtr, _mouse); GLFW.SetKeyCallback(w.WindowPtr, _key);
        var plat = ImGui.GetPlatformIO(); _get = _ => { try { var s = GLFW.GetClipboardString(_w.WindowPtr) ?? ""; if (_clip != 0) Marshal.FreeCoTaskMem(_clip); return _clip = Marshal.StringToCoTaskMemUTF8(s); } catch (Exception) { return 0; } }; _set = (_, s) => { try { GLFW.SetClipboardString(_w.WindowPtr, Marshal.PtrToStringUTF8(s) ?? ""); } catch (Exception) { } };
        plat.Platform_GetClipboardTextFn = Marshal.GetFunctionPointerForDelegate(_get); plat.Platform_SetClipboardTextFn = Marshal.GetFunctionPointerForDelegate(_set);
        foreach (var (c, s) in new[] { (ImGuiMouseCursor.Arrow, CursorShape.Arrow), (ImGuiMouseCursor.TextInput, CursorShape.IBeam), (ImGuiMouseCursor.ResizeEW, CursorShape.ResizeEW), (ImGuiMouseCursor.ResizeNS, CursorShape.ResizeNS), (ImGuiMouseCursor.Hand, CursorShape.PointingHand) }) _cursors[(int)c] = (nint)GLFW.CreateStandardCursor(s);
    }
    delegate nint GetClip(nint ctx); delegate void SetClip(nint ctx, nint s); readonly GetClip _get; readonly SetClip _set; nint _clip;

    void Mods(Window* w) { bool D(Keys a, Keys b) => GLFW.GetKey(w, a) == InputAction.Press || GLFW.GetKey(w, b) == InputAction.Press; var io = ImGui.GetIO(); io.AddKeyEvent(ImGuiKey.ModCtrl, D(Keys.LeftControl, Keys.RightControl)); io.AddKeyEvent(ImGuiKey.ModShift, D(Keys.LeftShift, Keys.RightShift)); io.AddKeyEvent(ImGuiKey.ModAlt, D(Keys.LeftAlt, Keys.RightAlt)); io.AddKeyEvent(ImGuiKey.ModSuper, D(Keys.LeftSuper, Keys.RightSuper)); }

    static ImGuiKey Map(Keys k) => k switch
    {
        >= Keys.A and <= Keys.Z => ImGuiKey.A + (k - Keys.A), >= Keys.D0 and <= Keys.D9 => ImGuiKey._0 + (k - Keys.D0), >= Keys.F1 and <= Keys.F12 => ImGuiKey.F1 + (k - Keys.F1), >= Keys.KeyPad0 and <= Keys.KeyPad9 => ImGuiKey.Keypad0 + (k - Keys.KeyPad0),
        Keys.Tab => ImGuiKey.Tab, Keys.Left => ImGuiKey.LeftArrow, Keys.Right => ImGuiKey.RightArrow, Keys.Up => ImGuiKey.UpArrow, Keys.Down => ImGuiKey.DownArrow, Keys.PageUp => ImGuiKey.PageUp, Keys.PageDown => ImGuiKey.PageDown, Keys.Home => ImGuiKey.Home, Keys.End => ImGuiKey.End, Keys.Insert => ImGuiKey.Insert, Keys.Delete => ImGuiKey.Delete, Keys.Backspace => ImGuiKey.Backspace,
        Keys.Space => ImGuiKey.Space, Keys.Enter => ImGuiKey.Enter, Keys.Escape => ImGuiKey.Escape, Keys.Apostrophe => ImGuiKey.Apostrophe, Keys.Comma => ImGuiKey.Comma, Keys.Minus => ImGuiKey.Minus, Keys.Period => ImGuiKey.Period, Keys.Slash => ImGuiKey.Slash, Keys.Semicolon => ImGuiKey.Semicolon, Keys.Equal => ImGuiKey.Equal, Keys.LeftBracket => ImGuiKey.LeftBracket, Keys.Backslash => ImGuiKey.Backslash, Keys.RightBracket => ImGuiKey.RightBracket, Keys.GraveAccent => ImGuiKey.GraveAccent,
        Keys.KeyPadDecimal => ImGuiKey.KeypadDecimal, Keys.KeyPadDivide => ImGuiKey.KeypadDivide, Keys.KeyPadMultiply => ImGuiKey.KeypadMultiply, Keys.KeyPadSubtract => ImGuiKey.KeypadSubtract, Keys.KeyPadAdd => ImGuiKey.KeypadAdd, Keys.KeyPadEnter => ImGuiKey.KeypadEnter,
        Keys.LeftShift => ImGuiKey.LeftShift, Keys.LeftControl => ImGuiKey.LeftCtrl, Keys.LeftAlt => ImGuiKey.LeftAlt, Keys.LeftSuper => ImGuiKey.LeftSuper, Keys.RightShift => ImGuiKey.RightShift, Keys.RightControl => ImGuiKey.RightCtrl, Keys.RightAlt => ImGuiKey.RightAlt, Keys.RightSuper => ImGuiKey.RightSuper, _ => ImGuiKey.None,
    };

    public void MakeFont()
    {
        var io = ImGui.GetIO(); io.Fonts.GetTexDataAsRGBA32(out nint px, out int w, out int h, out _); if (_font != 0) GL.DeleteTexture(_font); _font = GL.GenTexture(); GL.BindTexture(TextureTarget.Texture2D, _font); GL.TexImage2D(TextureTarget.Texture2D, 0, PixelInternalFormat.Rgba8, w, h, 0, PixelFormat.Rgba, PixelType.UnsignedByte, px); GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Linear); GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear); io.Fonts.SetTexID(_font); io.Fonts.ClearTexData();
    }

    public void Begin(float dt)
    {
        var io = ImGui.GetIO(); var s = _w.ClientSize; var f = _w.FramebufferSize; io.DisplaySize = new(s.X, s.Y); io.DisplayFramebufferScale = s.X > 0 ? new((float)f.X / s.X, (float)f.Y / Math.Max(1, s.Y)) : new(1); io.DeltaTime = Math.Clamp(dt, 1e-4f, .2f);
        if (!Fake) { GLFW.GetCursorPos(_w.WindowPtr, out double x, out double y); io.AddMousePosEvent(GLFW.GetWindowAttrib(_w.WindowPtr, WindowAttributeGetBool.Focused) || GLFW.GetWindowAttrib(_w.WindowPtr, WindowAttributeGetBool.Hovered) ? (float)x : -float.MaxValue, (float)y); Mods(_w.WindowPtr); if ((io.ConfigFlags & ImGuiConfigFlags.NoMouseCursorChange) == 0) { var c = (int)ImGui.GetMouseCursor(); var p = c >= 0 && c < _cursors.Length && _cursors[c] != 0 ? _cursors[c] : _cursors[0]; GLFW.SetCursor(_w.WindowPtr, (Cursor*)p); } }
        ImGui.NewFrame();
    }

    public void End()
    {
        ImGui.Render(); var d = ImGui.GetDrawData(); var f = _w.FramebufferSize; if (f.X <= 0 || f.Y <= 0) return; GL.Viewport(0, 0, f.X, f.Y); GL.Enable(EnableCap.Blend); GL.BlendEquation(BlendEquationMode.FuncAdd); GL.BlendFuncSeparate(BlendingFactorSrc.SrcAlpha, BlendingFactorDest.OneMinusSrcAlpha, BlendingFactorSrc.One, BlendingFactorDest.OneMinusSrcAlpha); GL.Disable(EnableCap.CullFace); GL.Disable(EnableCap.DepthTest); GL.Enable(EnableCap.ScissorTest); GL.PolygonMode(TriangleFace.FrontAndBack, PolygonMode.Fill);
        float L = d.DisplayPos.X, T = d.DisplayPos.Y, R = L + d.DisplaySize.X, B = T + d.DisplaySize.Y; _sh.Use(); _sh.Set("m", new System.Numerics.Matrix4x4(2 / (R - L), 0, 0, 0, 0, 2 / (T - B), 0, 0, 0, 0, -1, 0, (R + L) / (L - R), (T + B) / (B - T), 0, 1)); _sh.Set("t", 0); GL.ActiveTexture(TextureUnit.Texture0); GL.BindVertexArray(_vao); GL.BindBuffer(BufferTarget.ArrayBuffer, _vbo); GL.BindBuffer(BufferTarget.ElementArrayBuffer, _ebo); var sc = d.FramebufferScale;
        for (int n = 0; n < d.CmdListsCount; n++)
        {
            var l = d.CmdLists[n]; if (l.VtxBuffer.Size > _vs) { _vs = l.VtxBuffer.Size * 3 / 2; GL.BufferData(BufferTarget.ArrayBuffer, _vs * 20, 0, BufferUsageHint.DynamicDraw); } if (l.IdxBuffer.Size > _es) { _es = l.IdxBuffer.Size * 3 / 2; GL.BufferData(BufferTarget.ElementArrayBuffer, _es * 2, 0, BufferUsageHint.DynamicDraw); } GL.BufferSubData(BufferTarget.ArrayBuffer, 0, l.VtxBuffer.Size * 20, l.VtxBuffer.Data); GL.BufferSubData(BufferTarget.ElementArrayBuffer, 0, l.IdxBuffer.Size * 2, l.IdxBuffer.Data);
            for (int i = 0; i < l.CmdBuffer.Size; i++) { var c = l.CmdBuffer[i]; if (c.UserCallback != 0) continue; var q = c.ClipRect; float x = (q.X - L) * sc.X, y = (q.Y - T) * sc.Y, w = (q.Z - q.X) * sc.X, h = (q.W - q.Y) * sc.Y; if (w <= 0 || h <= 0) continue; GL.Scissor((int)x, (int)(f.Y - y - h), (int)MathF.Ceiling(w), (int)MathF.Ceiling(h)); GL.BindTexture(TextureTarget.Texture2D, (int)c.TextureId); GL.DrawElementsBaseVertex(PrimitiveType.Triangles, (int)c.ElemCount, DrawElementsType.UnsignedShort, (nint)(c.IdxOffset * 2), (int)c.VtxOffset); }
        }
        GL.Disable(EnableCap.ScissorTest); GL.BindVertexArray(0);
    }
}
