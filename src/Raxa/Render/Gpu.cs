// SPDX-License-Identifier: GPL-2.0-or-later
using OpenTK.Graphics.OpenGL4;
using Raxa.Core.Scene;

namespace Raxa.Render;

sealed class Shader : IDisposable
{
    public readonly int Id; readonly Dictionary<string, int> _loc = [];
    public Shader(string vs, string fs)
    {
        int Make(ShaderType t, string s) { int o = GL.CreateShader(t); GL.ShaderSource(o, "#version 330 core\n" + s); GL.CompileShader(o); GL.GetShader(o, ShaderParameter.CompileStatus, out int ok); if (ok == 0) throw new InvalidOperationException(GL.GetShaderInfoLog(o)); return o; }
        int v = Make(ShaderType.VertexShader, vs), f = Make(ShaderType.FragmentShader, fs); Id = GL.CreateProgram(); GL.AttachShader(Id, v); GL.AttachShader(Id, f); GL.LinkProgram(Id); GL.GetProgram(Id, GetProgramParameterName.LinkStatus, out int l); if (l == 0) throw new InvalidOperationException(GL.GetProgramInfoLog(Id)); GL.DeleteShader(v); GL.DeleteShader(f);
    }
    public int this[string n] { get { if (!_loc.TryGetValue(n, out int l)) _loc[n] = l = GL.GetUniformLocation(Id, n); return l; } }
    public void Use() => GL.UseProgram(Id);
    public void Set(string n, float v) => GL.Uniform1(this[n], v);
    public void Set(string n, int v) => GL.Uniform1(this[n], v);
    public void Set(string n, System.Numerics.Vector3 v) => GL.Uniform3(this[n], v.X, v.Y, v.Z);
    public void Set(string n, System.Numerics.Vector4 v) => GL.Uniform4(this[n], v.X, v.Y, v.Z, v.W);
    public unsafe void Set(string n, System.Numerics.Matrix4x4 m) => GL.UniformMatrix4(this[n], 1, false, (float*)&m);
    public void Dispose() => GL.DeleteProgram(Id);
}

static class Tex
{
    public static int Make(Picture p, bool smooth = true, bool repeat = true)
    {
        int t = GL.GenTexture(); GL.BindTexture(TextureTarget.Texture2D, t); GL.PixelStore(PixelStoreParameter.UnpackAlignment, 4); GL.TexImage2D(TextureTarget.Texture2D, 0, PixelInternalFormat.Rgba8, p.W, p.H, 0, PixelFormat.Rgba, PixelType.UnsignedByte, p.Rgba);
        if (smooth) { GL.GenerateMipmap(GenerateMipmapTarget.Texture2D); GL.TexParameter(TextureTarget.Texture2D, (TextureParameterName)0x84FE, 8f); }
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)(smooth ? TextureMinFilter.LinearMipmapLinear : TextureMinFilter.Linear)); GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);
        int w = (int)(repeat ? TextureWrapMode.Repeat : TextureWrapMode.ClampToEdge); GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, w); GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, w); return t;
    }
}

/// <summary>Picture that the 3D view is drawn into.</summary>
sealed class Target : IDisposable
{
    /// <summary>What was drawn into it last, for pictures that are kept.</summary>
    public object? Of; public int W, H, Tex; int _fbo, _ms, _color, _depth; readonly int _samples; public Target(int samples) => _samples = samples;
    public void Size(int w, int h)
    {
        w = Math.Clamp(w, 16, 8192); h = Math.Clamp(h, 16, 8192); if (w == W && h == H) return; Free(); W = w; H = h; Tex = GL.GenTexture(); GL.BindTexture(TextureTarget.Texture2D, Tex); GL.TexImage2D(TextureTarget.Texture2D, 0, PixelInternalFormat.Rgba8, w, h, 0, PixelFormat.Rgba, PixelType.UnsignedByte, 0); GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Linear); GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);
        _fbo = GL.GenFramebuffer(); GL.BindFramebuffer(FramebufferTarget.Framebuffer, _fbo); GL.FramebufferTexture2D(FramebufferTarget.Framebuffer, FramebufferAttachment.ColorAttachment0, TextureTarget.Texture2D, Tex, 0);
        for (int s = _samples; ; s /= 2)
        {
            _ms = GL.GenFramebuffer(); GL.BindFramebuffer(FramebufferTarget.Framebuffer, _ms); _color = GL.GenRenderbuffer(); GL.BindRenderbuffer(RenderbufferTarget.Renderbuffer, _color); GL.RenderbufferStorageMultisample(RenderbufferTarget.Renderbuffer, s, RenderbufferStorage.Rgba8, w, h); GL.FramebufferRenderbuffer(FramebufferTarget.Framebuffer, FramebufferAttachment.ColorAttachment0, RenderbufferTarget.Renderbuffer, _color);
            _depth = GL.GenRenderbuffer(); GL.BindRenderbuffer(RenderbufferTarget.Renderbuffer, _depth); GL.RenderbufferStorageMultisample(RenderbufferTarget.Renderbuffer, s, RenderbufferStorage.DepthComponent24, w, h); GL.FramebufferRenderbuffer(FramebufferTarget.Framebuffer, FramebufferAttachment.DepthAttachment, RenderbufferTarget.Renderbuffer, _depth);
            if (GL.CheckFramebufferStatus(FramebufferTarget.Framebuffer) == FramebufferErrorCode.FramebufferComplete || s == 0) break; GL.DeleteFramebuffer(_ms); GL.DeleteRenderbuffer(_color); GL.DeleteRenderbuffer(_depth);
        }
    }
    public void Begin() { GL.BindFramebuffer(FramebufferTarget.Framebuffer, _ms); GL.Viewport(0, 0, W, H); }
    public void End() { GL.BindFramebuffer(FramebufferTarget.ReadFramebuffer, _ms); GL.BindFramebuffer(FramebufferTarget.DrawFramebuffer, _fbo); GL.BlitFramebuffer(0, 0, W, H, 0, 0, W, H, ClearBufferMask.ColorBufferBit, BlitFramebufferFilter.Nearest); GL.BindFramebuffer(FramebufferTarget.Framebuffer, 0); }
    public Picture Read() { var b = new byte[4 * W * H]; GL.BindFramebuffer(FramebufferTarget.ReadFramebuffer, _fbo); GL.PixelStore(PixelStoreParameter.PackAlignment, 1); GL.ReadBuffer(ReadBufferMode.ColorAttachment0); GL.ReadPixels(0, 0, W, H, PixelFormat.Rgba, PixelType.UnsignedByte, b); GL.BindFramebuffer(FramebufferTarget.ReadFramebuffer, 0); var o = new byte[b.Length]; for (int y = 0; y < H; y++) Array.Copy(b, 4 * W * y, o, 4 * W * (H - 1 - y), 4 * W); for (int i = 3; i < o.Length; i += 4) o[i] = 255; return new(W, H, o); }
    void Free() { if (Tex == 0) return; GL.DeleteTexture(Tex); GL.DeleteFramebuffer(_fbo); GL.DeleteFramebuffer(_ms); GL.DeleteRenderbuffer(_color); GL.DeleteRenderbuffer(_depth); Tex = 0; }
    public void Dispose() => Free();
}
