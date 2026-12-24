using System;

namespace AtlasPlot.OpenGL
{
    /// <summary>
    /// The OpenGL (ES 3.0) functions the renderer calls, with the arguments of the C API. The C functions of a context
    /// are loaded with <see cref="GL.Load"/>; a context reached otherwise (WebGL2 through JavaScript in a browser)
    /// implements this interface and is given to <see cref="GL.Use"/>. Names drop the gl prefix; functions that
    /// create one object return it (glGenBuffers with n = 1...). Pointers (<see cref="BufferData"/>,
    /// <see cref="TexImage2D"/>, <see cref="ReadPixels"/>) are valid only during the call.
    /// </summary>
    public interface IGlFunctions
    {
#pragma warning disable CS1591   // each member is the OpenGL function of the same name
        void ActiveTexture(uint texture);
        void AttachShader(uint program, uint shader);
        void BindBuffer(uint target, uint buffer);
        void BindTexture(uint target, uint texture);
        void BindVertexArray(uint array);
        void BlendFunc(uint src, uint dst);
        void BlendFuncSeparate(uint srcRgb, uint dstRgb, uint srcAlpha, uint dstAlpha);
        void BufferData(uint target, IntPtr size, IntPtr data, uint usage);
        void Clear(uint mask);
        void ClearColor(float r, float g, float b, float a);
        void CompileShader(uint shader);
        uint CreateProgram();
        uint CreateShader(uint type);
        void DeleteBuffer(uint buffer);
        void DeleteProgram(uint program);
        void DeleteShader(uint shader);
        void DeleteTexture(uint texture);
        void DeleteVertexArray(uint array);
        void DepthFunc(uint func);
        void DepthMask(bool flag);
        void DetachShader(uint program, uint shader);
        void Disable(uint cap);
        void DisableVertexAttribArray(uint index);
        void DrawArrays(uint mode, int first, int count);
        void DrawElements(uint mode, int count, uint type, IntPtr offset);
        void Enable(uint cap);
        void EnableVertexAttribArray(uint index);
        void Finish();
        uint GenBuffer();
        void GenerateMipmap(uint target);
        uint GenTexture();
        uint GenVertexArray();
        uint GetError();
        int GetInteger(uint name);
        uint GenFramebuffer();
        void BindFramebuffer(uint target, uint framebuffer);
        void DeleteFramebuffer(uint framebuffer);
        uint GenRenderbuffer();
        void BindRenderbuffer(uint target, uint renderbuffer);
        void DeleteRenderbuffer(uint renderbuffer);
        void RenderbufferStorageMultisample(uint target, int samples, uint format, int width, int height);
        void FramebufferRenderbuffer(uint target, uint attachment, uint renderbufferTarget, uint renderbuffer);
        uint CheckFramebufferStatus(uint target);
        void FramebufferTexture2D(uint target, uint attachment, uint textureTarget, uint texture, int level);
        void Scissor(int x, int y, int width, int height);
        void BlitFramebuffer(int srcX0, int srcY0, int srcX1, int srcY1, int dstX0, int dstY0, int dstX1, int dstY1, uint mask, uint filter);
        int GetProgram(uint program, uint pname);
        int GetShader(uint shader, uint pname);
        string GetProgramInfoLog(uint program);
        string GetShaderInfoLog(uint shader);
        string GetString(uint name);
        int GetUniformLocation(uint program, string name);
        void Hint(uint target, uint mode);
        void LineWidth(float width);
        void LinkProgram(uint program);
        void PixelStore(uint pname, int value);
        void PolygonOffset(float factor, float units);
        void ReadPixels(int x, int y, int width, int height, uint format, uint type, IntPtr pixels);
        void ShaderSource(uint shader, string source);
        void TexImage2D(uint target, int level, int internalFormat, int width, int height, int border, uint format, uint type, IntPtr pixels);
        void TexSubImage2D(uint target, int level, int x, int y, int width, int height, uint format, uint type, IntPtr pixels);
        void TexParameter(uint target, uint pname, int value);
        void Uniform1(int location, float v);
        void Uniform1(int location, int v);
        void Uniform2(int location, float x, float y);
        void Uniform3(int location, float x, float y, float z);
        void Uniform4(int location, float x, float y, float z, float w);
        void UniformMatrix4(int location, int count, bool transpose, float[] value);
        void UseProgram(uint program);
        void VertexAttrib4(uint index, float x, float y, float z, float w);
        void VertexAttribPointer(uint index, int size, uint type, bool normalized, int stride, IntPtr offset);
        void Viewport(int x, int y, int width, int height);
#pragma warning restore CS1591
    }
}
