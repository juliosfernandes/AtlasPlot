using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using AtlasPlot.OpenGL;
using Microsoft.JSInterop;

namespace AtlasPlot.Blazor
{
    /// <summary>
    /// OpenGL ES 3.0 for <see cref="GL"/>, on a WebGL2 context of the page. Calls are not made one by one through
    /// JavaScript interop (thousands a frame would cost more than drawing): they are written as numbers into a command
    /// buffer that wwwroot/atlasplot-gl.js runs in one call per frame (<see cref="Flush"/>). Objects (buffers,
    /// textures, programs...) get their numbers here, so creating one needs no answer from JavaScript; only what must
    /// be read back (compile status, logs, framebuffer status) runs at once. Data behind a pointer (vertex buffers,
    /// pixels) is read by JavaScript straight from the WebAssembly memory, while the pointer is valid.
    /// </summary>
    internal sealed class WebGlFunctions : IGlFunctions, IDisposable
    {
        private readonly IJSInProcessObjectReference context;
        private int[] commands = new int[4096];
        private int count;
        private uint nextId = 1;
        private readonly Dictionary<long, int> uniformLocations = new Dictionary<long, int>();
        private readonly Dictionary<string, int> uniformNames = new Dictionary<string, int>();

        public WebGlFunctions(IJSInProcessObjectReference context) { this.context = context; }

        /// <summary>Runs the commands written since the last flush.</summary>
        public void Flush()
        {
            if (count == 0) return;
            GCHandle pin = GCHandle.Alloc(commands, GCHandleType.Pinned);
            try { context.InvokeVoid("run", pin.AddrOfPinnedObject().ToInt32(), count); }
            finally { pin.Free(); }
            count = 0;
        }

        public void Dispose()
        {
            try { context.InvokeVoid("dispose"); context.Dispose(); }
            catch (JSException) { }
        }

        #region command buffer

        // the operations of atlasplot-gl.js, in the same order
        private enum Op
        {
            ActiveTexture = 1, AttachShader, BindBuffer, BindTexture, BindVertexArray, BlendFunc, BlendFuncSeparate,
            BufferData, Clear, ClearColor, CompileShader, CreateProgram, CreateShader, DeleteBuffer, DeleteProgram,
            DeleteShader, DeleteTexture, DeleteVertexArray, DepthFunc, DepthMask, DetachShader, Disable,
            DisableVertexAttribArray, DrawArrays, DrawElements, Enable, EnableVertexAttribArray, GenBuffer, GenerateMipmap,
            GenTexture, GenVertexArray, GenFramebuffer, BindFramebuffer, DeleteFramebuffer, GenRenderbuffer,
            BindRenderbuffer, DeleteRenderbuffer, RenderbufferStorageMultisample, FramebufferRenderbuffer,
            FramebufferTexture2D, Scissor, BlitFramebuffer, LineWidth, LinkProgram, PixelStore, PolygonOffset, ReadPixels,
            TexImage2D, TexParameter, Uniform1f, Uniform1i, Uniform2f, Uniform3f, Uniform4f, UniformMatrix4, UseProgram,
            VertexAttribPointer, Viewport, VertexAttrib4f, TexSubImage2D,
        }

        private void Ensure(int words)
        {
            if (count + words <= commands.Length) return;
            Array.Resize(ref commands, Math.Max(commands.Length * 2, count + words));
        }

        private void Put(Op op) { Ensure(1); commands[count++] = (int)op; }
        private void Put(Op op, int a) { Ensure(2); commands[count++] = (int)op; commands[count++] = a; }
        private void Put(Op op, int a, int b) { Ensure(3); commands[count++] = (int)op; commands[count++] = a; commands[count++] = b; }
        private void Put(Op op, int a, int b, int c) { Ensure(4); commands[count++] = (int)op; commands[count++] = a; commands[count++] = b; commands[count++] = c; }
        private void Put(Op op, int a, int b, int c, int d)
        {
            Ensure(5);
            commands[count++] = (int)op; commands[count++] = a; commands[count++] = b; commands[count++] = c; commands[count++] = d;
        }
        private void Word(int value) { Ensure(1); commands[count++] = value; }
        private void Word(float value) { Ensure(1); commands[count++] = BitConverter.SingleToInt32Bits(value); }
        private uint NewId() { return nextId++; }

        #endregion

        public void ActiveTexture(uint texture) { Put(Op.ActiveTexture, (int)texture); }
        public void AttachShader(uint program, uint shader) { Put(Op.AttachShader, (int)program, (int)shader); }
        public void BindBuffer(uint target, uint buffer) { Put(Op.BindBuffer, (int)target, (int)buffer); }
        public void BindTexture(uint target, uint texture) { Put(Op.BindTexture, (int)target, (int)texture); }
        public void BindVertexArray(uint array) { Put(Op.BindVertexArray, (int)array); }
        public void BlendFunc(uint src, uint dst) { Put(Op.BlendFunc, (int)src, (int)dst); }
        public void BlendFuncSeparate(uint srcRgb, uint dstRgb, uint srcAlpha, uint dstAlpha) { Put(Op.BlendFuncSeparate, (int)srcRgb, (int)dstRgb, (int)srcAlpha, (int)dstAlpha); }

        // the data is read from WebAssembly memory now, while the caller keeps it pinned
        public void BufferData(uint target, IntPtr size, IntPtr data, uint usage)
        {
            Put(Op.BufferData, (int)target, size.ToInt32(), data.ToInt32(), (int)usage);
            Flush();
        }

        public void Clear(uint mask) { Put(Op.Clear, (int)mask); }
        public void ClearColor(float r, float g, float b, float a) { Put(Op.ClearColor); Word(r); Word(g); Word(b); Word(a); }
        public void CompileShader(uint shader) { Put(Op.CompileShader, (int)shader); }
        public uint CreateProgram() { uint id = NewId(); Put(Op.CreateProgram, (int)id); return id; }
        public uint CreateShader(uint type) { uint id = NewId(); Put(Op.CreateShader, (int)id, (int)type); return id; }
        public void DeleteBuffer(uint buffer) { Put(Op.DeleteBuffer, (int)buffer); }
        public void DeleteProgram(uint program) { Put(Op.DeleteProgram, (int)program); }
        public void DeleteShader(uint shader) { Put(Op.DeleteShader, (int)shader); }
        public void DeleteTexture(uint texture) { Put(Op.DeleteTexture, (int)texture); }
        public void DeleteVertexArray(uint array) { Put(Op.DeleteVertexArray, (int)array); }
        public void DepthFunc(uint func) { Put(Op.DepthFunc, (int)func); }
        public void DepthMask(bool flag) { Put(Op.DepthMask, flag ? 1 : 0); }
        public void DetachShader(uint program, uint shader) { Put(Op.DetachShader, (int)program, (int)shader); }
        public void Disable(uint cap) { Put(Op.Disable, (int)cap); }
        public void DisableVertexAttribArray(uint index) { Put(Op.DisableVertexAttribArray, (int)index); }
        public void DrawArrays(uint mode, int first, int count) { Put(Op.DrawArrays, (int)mode, first, count); }
        public void DrawElements(uint mode, int count, uint type, IntPtr offset) { Put(Op.DrawElements, (int)mode, count, (int)type, offset.ToInt32()); }
        public void Enable(uint cap) { Put(Op.Enable, (int)cap); }
        public void EnableVertexAttribArray(uint index) { Put(Op.EnableVertexAttribArray, (int)index); }
        public void Finish() { Flush(); }
        public uint GenBuffer() { uint id = NewId(); Put(Op.GenBuffer, (int)id); return id; }
        public void GenerateMipmap(uint target) { Put(Op.GenerateMipmap, (int)target); }
        public uint GenTexture() { uint id = NewId(); Put(Op.GenTexture, (int)id); return id; }
        public uint GenVertexArray() { uint id = NewId(); Put(Op.GenVertexArray, (int)id); return id; }
        public uint GetError() { Flush(); return (uint)context.Invoke<int>("getError"); }
        public int GetInteger(uint name) { Flush(); return context.Invoke<int>("getInteger", (int)name); }
        public uint GenFramebuffer() { uint id = NewId(); Put(Op.GenFramebuffer, (int)id); return id; }
        public void BindFramebuffer(uint target, uint framebuffer) { Put(Op.BindFramebuffer, (int)target, (int)framebuffer); }
        public void DeleteFramebuffer(uint framebuffer) { Put(Op.DeleteFramebuffer, (int)framebuffer); }
        public uint GenRenderbuffer() { uint id = NewId(); Put(Op.GenRenderbuffer, (int)id); return id; }
        public void BindRenderbuffer(uint target, uint renderbuffer) { Put(Op.BindRenderbuffer, (int)target, (int)renderbuffer); }
        public void DeleteRenderbuffer(uint renderbuffer) { Put(Op.DeleteRenderbuffer, (int)renderbuffer); }
        public void RenderbufferStorageMultisample(uint target, int samples, uint format, int width, int height)
        {
            Put(Op.RenderbufferStorageMultisample, (int)target, samples, (int)format, width);
            Word(height);
        }
        public void FramebufferRenderbuffer(uint target, uint attachment, uint renderbufferTarget, uint renderbuffer)
        {
            Put(Op.FramebufferRenderbuffer, (int)target, (int)attachment, (int)renderbufferTarget, (int)renderbuffer);
        }
        public uint CheckFramebufferStatus(uint target) { Flush(); return (uint)context.Invoke<int>("checkFramebufferStatus", (int)target); }
        public void FramebufferTexture2D(uint target, uint attachment, uint textureTarget, uint texture, int level)
        {
            Put(Op.FramebufferTexture2D, (int)target, (int)attachment, (int)textureTarget, (int)texture);
            Word(level);
        }
        public void Scissor(int x, int y, int width, int height) { Put(Op.Scissor, x, y, width, height); }
        public void BlitFramebuffer(int srcX0, int srcY0, int srcX1, int srcY1, int dstX0, int dstY0, int dstX1, int dstY1, uint mask, uint filter)
        {
            Put(Op.BlitFramebuffer, srcX0, srcY0, srcX1, srcY1);
            Word(dstX0); Word(dstY0); Word(dstX1); Word(dstY1); Word((int)mask); Word((int)filter);
        }
        public int GetProgram(uint program, uint pname) { Flush(); return context.Invoke<int>("getProgram", (int)program, (int)pname); }
        public int GetShader(uint shader, uint pname) { Flush(); return context.Invoke<int>("getShader", (int)shader, (int)pname); }
        public string GetProgramInfoLog(uint program) { Flush(); return context.Invoke<string>("getProgramInfoLog", (int)program); }
        public string GetShaderInfoLog(uint shader) { Flush(); return context.Invoke<string>("getShaderInfoLog", (int)shader); }
        public string GetString(uint name) { Flush(); return context.Invoke<string>("getString", (int)name); }

        // a number per (program, name), resolved by JavaScript when the commands run (-1 there if the name is unused)
        public int GetUniformLocation(uint program, string name)
        {
            int nameId;
            if (!uniformNames.TryGetValue(name, out nameId))
            {
                nameId = uniformNames.Count + 1;
                uniformNames[name] = nameId;
                Flush();
                context.InvokeVoid("defineName", nameId, name);
            }
            long key = ((long)program << 32) | (uint)nameId;
            int location;
            if (!uniformLocations.TryGetValue(key, out location))
            {
                location = (int)NewId();
                uniformLocations[key] = location;
                Flush();
                context.InvokeVoid("uniformLocation", location, (int)program, nameId);
            }
            return location;
        }

        public void Hint(uint target, uint mode) { }   // no hints in WebGL2 that the renderer uses
        public void LineWidth(float width) { Put(Op.LineWidth); Word(width); }
        public void LinkProgram(uint program) { Put(Op.LinkProgram, (int)program); }
        public void PixelStore(uint pname, int value) { Put(Op.PixelStore, (int)pname, value); }
        public void PolygonOffset(float factor, float units) { Put(Op.PolygonOffset); Word(factor); Word(units); }

        public void ReadPixels(int x, int y, int width, int height, uint format, uint type, IntPtr pixels)
        {
            Put(Op.ReadPixels, x, y, width, height);
            Word((int)format); Word((int)type); Word(pixels.ToInt32());
            Flush();
        }

        public void ShaderSource(uint shader, string source) { Flush(); context.InvokeVoid("shaderSource", (int)shader, source); }

        public void TexImage2D(uint target, int level, int internalFormat, int width, int height, int border, uint format, uint type, IntPtr pixels)
        {
            Put(Op.TexImage2D, (int)target, level, internalFormat, width);
            Word(height); Word(border); Word((int)format); Word((int)type); Word(pixels.ToInt32());
            if (pixels != IntPtr.Zero) Flush();   // the pixels are read now, while the caller keeps them pinned
        }

        public void TexSubImage2D(uint target, int level, int x, int y, int width, int height, uint format, uint type, IntPtr pixels)
        {
            Put(Op.TexSubImage2D, (int)target, level, x, y);
            Word(width); Word(height); Word((int)format); Word((int)type); Word(pixels.ToInt32());
            Flush();   // the pixels are read now, while the caller keeps them pinned
        }

        public void TexParameter(uint target, uint pname, int value) { Put(Op.TexParameter, (int)target, (int)pname, value); }
        public void Uniform1(int location, float v) { Put(Op.Uniform1f, location); Word(v); }
        public void Uniform1(int location, int v) { Put(Op.Uniform1i, location, v); }
        public void Uniform2(int location, float x, float y) { Put(Op.Uniform2f, location); Word(x); Word(y); }
        public void Uniform3(int location, float x, float y, float z) { Put(Op.Uniform3f, location); Word(x); Word(y); Word(z); }
        public void Uniform4(int location, float x, float y, float z, float w) { Put(Op.Uniform4f, location); Word(x); Word(y); Word(z); Word(w); }

        public void UniformMatrix4(int location, int count, bool transpose, float[] value)
        {
            Put(Op.UniformMatrix4, location, count, transpose ? 1 : 0);
            for (int i = 0; i < 16 * count; i++) Word(value[i]);
        }

        public void UseProgram(uint program) { Put(Op.UseProgram, (int)program); }
        public void VertexAttrib4(uint index, float x, float y, float z, float w) { Put(Op.VertexAttrib4f, (int)index); Word(x); Word(y); Word(z); Word(w); }

        public void VertexAttribPointer(uint index, int size, uint type, bool normalized, int stride, IntPtr offset)
        {
            Put(Op.VertexAttribPointer, (int)index, size, (int)type, normalized ? 1 : 0);
            Word(stride); Word(offset.ToInt32());
        }

        public void Viewport(int x, int y, int width, int height) { Put(Op.Viewport, x, y, width, height); }
    }
}
