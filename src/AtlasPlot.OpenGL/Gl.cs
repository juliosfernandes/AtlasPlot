using System;
using System.Runtime.InteropServices;
using System.Text;
using AtlasPlot.Plot3D;
using AtlasPlot.Plot3D.Rendering;

// Minimal OpenGL bindings for the functions this backend uses: no OpenTK, no other dependency.
// Function pointers come from whatever created the context (GLControl, GLWpfControl, Avalonia, GLFW, EGL, OSMesa)
// through GL.Load(getProcAddress); a context without C function pointers (WebGL2 in a browser) gives an
// IGlFunctions instead, through GL.Use(functions). Enum names and members mirror OpenTK's so the backend code reads
// the same; the values are the ones from the OpenGL registry.

namespace AtlasPlot.OpenGL
{
    internal enum EnableCap : uint
    {
        LineSmooth = 0x0B20, CullFace = 0x0B44, DepthTest = 0x0B71, Blend = 0x0BE2, ScissorTest = 0x0C11,
        PolygonOffsetFill = 0x8037, Multisample = 0x809D, ProgramPointSize = 0x8642,
    }

    internal enum BlendingFactor : uint { One = 1, SrcAlpha = 0x0302, OneMinusSrcAlpha = 0x0303 }
    internal enum BufferTarget : uint { ArrayBuffer = 0x8892, ElementArrayBuffer = 0x8893 }
    internal enum BufferUsageHint : uint { StreamDraw = 0x88E0, StaticDraw = 0x88E4, DynamicDraw = 0x88E8 }

    [Flags]
    internal enum ClearBufferMask : uint { DepthBufferBit = 0x0100, ColorBufferBit = 0x4000 }

    internal enum DepthFunction : uint { Lequal = 0x0203 }
    internal enum DrawElementsType : uint { UnsignedInt = 0x1405 }
    internal enum GenerateMipmapTarget : uint { Texture2D = 0x0DE1 }
    internal enum HintTarget : uint { LineSmoothHint = 0x0C52 }
    internal enum HintMode : uint { Nicest = 0x1102 }
    internal enum PixelFormat : uint { Red = 0x1903, Rgba = 0x1908, Bgra = 0x80E1 }
    internal enum PixelInternalFormat : int { Rgba = 0x1908, R8 = 0x8229 }
    internal enum PixelType : uint { UnsignedByte = 0x1401 }
    internal enum PixelStoreParameter : uint { UnpackAlignment = 0x0CF5, PackAlignment = 0x0D05 }
    internal enum PrimitiveType : uint { Points = 0, Lines = 1, LineStrip = 3, Triangles = 4 }
    internal enum ShaderParameter : uint { CompileStatus = 0x8B81 }
    internal enum GetProgramParameterName : uint { LinkStatus = 0x8B82 }
    internal enum ShaderType : uint { FragmentShader = 0x8B30, VertexShader = 0x8B31 }
    internal enum TextureTarget : uint { Texture2D = 0x0DE1 }
    internal enum TextureUnit : uint { Texture0 = 0x84C0 }
    internal enum TextureParameterName : uint { TextureMagFilter = 0x2800, TextureMinFilter = 0x2801, TextureWrapS = 0x2802, TextureWrapT = 0x2803, TextureMaxLevel = 0x813D }
    internal enum TextureMagFilter : int { Nearest = 0x2600, Linear = 0x2601 }
    internal enum TextureMinFilter : int { Nearest = 0x2600, Linear = 0x2601, LinearMipmapLinear = 0x2703 }
    internal enum TextureWrapMode : int { ClampToEdge = 0x812F }
    internal enum VertexAttribPointerType : uint { Float = 0x1406 }
    internal enum StringName : uint { Vendor = 0x1F00, Renderer = 0x1F01, Version = 0x1F02, ShadingLanguageVersion = 0x8B8C }

    /// <summary>
    /// OpenGL entry points used by the backend: C functions of the current context (<see cref="Load"/>), or any other
    /// implementation of <see cref="IGlFunctions"/> (<see cref="Use"/>, e.g. WebGL2 in a browser).
    /// </summary>
    public static class GL
    {
        private static IGlFunctions api;
        private static NativeGlFunctions native;

        /// <summary>True once <see cref="Load"/> or <see cref="Use"/> has given the functions.</summary>
        public static bool IsLoaded { get { return api != null; } }

        /// <summary>
        /// Loads every function from <paramref name="getProcAddress"/> (e.g. wglGetProcAddress with an opengl32
        /// fallback, glXGetProcAddress, eglGetProcAddress, OSMesaGetProcAddress). A context must be current.
        /// Loaded once per process (function pointers are shared by contexts of the same driver).
        /// </summary>
        public static void Load(Func<string, IntPtr> getProcAddress)
        {
            if (getProcAddress == null) throw new ArgumentNullException(nameof(getProcAddress));
            native = new NativeGlFunctions(getProcAddress);
            api = native;
        }

        /// <summary>
        /// Makes <paramref name="functions"/> the OpenGL of the calls that follow: a context reached without C function
        /// pointers (WebGL2 through JavaScript). Call it before drawing when several such contexts take turns.
        /// </summary>
        public static void Use(IGlFunctions functions)
        {
            if (functions == null) throw new ArgumentNullException(nameof(functions));
            native = null;
            api = functions;
        }

        #region API used by the backend (OpenTK-like overloads)

        internal static void ActiveTexture(TextureUnit unit) { api.ActiveTexture((uint)unit); }
        internal static void AttachShader(int program, int shader) { api.AttachShader((uint)program, (uint)shader); }
        internal static void BindBuffer(BufferTarget target, int buffer) { api.BindBuffer((uint)target, (uint)buffer); }
        internal static void BindTexture(TextureTarget target, int texture) { api.BindTexture((uint)target, (uint)texture); }
        internal static void BindVertexArray(int array) { api.BindVertexArray((uint)array); }
        internal static void BlendFunc(BlendingFactor src, BlendingFactor dst) { api.BlendFunc((uint)src, (uint)dst); }
        internal static void BlendFuncSeparate(BlendingFactor srcRgb, BlendingFactor dstRgb, BlendingFactor srcAlpha, BlendingFactor dstAlpha)
        {
            api.BlendFuncSeparate((uint)srcRgb, (uint)dstRgb, (uint)srcAlpha, (uint)dstAlpha);
        }

        internal static void BufferData(BufferTarget target, IntPtr size, float[] data, BufferUsageHint usage) { BufferData(target, size, (Array)data, usage); }
        internal static void BufferData(BufferTarget target, IntPtr size, uint[] data, BufferUsageHint usage) { BufferData(target, size, (Array)data, usage); }

        private static void BufferData(BufferTarget target, IntPtr size, Array data, BufferUsageHint usage)
        {
            GCHandle pin = GCHandle.Alloc(data, GCHandleType.Pinned);
            try { api.BufferData((uint)target, size, pin.AddrOfPinnedObject(), (uint)usage); }
            finally { pin.Free(); }
        }

        internal static void Clear(ClearBufferMask mask) { api.Clear((uint)mask); }
        internal static void ClearColor(float r, float g, float b, float a) { api.ClearColor(r, g, b, a); }
        internal static void CompileShader(int shader) { api.CompileShader((uint)shader); }
        internal static int CreateProgram() { return (int)api.CreateProgram(); }
        internal static int CreateShader(ShaderType type) { return (int)api.CreateShader((uint)type); }
        internal static void DeleteBuffer(int buffer) { api.DeleteBuffer((uint)buffer); }
        internal static void DeleteProgram(int program) { api.DeleteProgram((uint)program); }
        internal static void DeleteShader(int shader) { api.DeleteShader((uint)shader); }
        internal static void DeleteTexture(int texture) { api.DeleteTexture((uint)texture); }
        internal static void DeleteVertexArray(int array) { api.DeleteVertexArray((uint)array); }
        internal static void DepthFunc(DepthFunction func) { api.DepthFunc((uint)func); }
        internal static void DepthMask(bool flag) { api.DepthMask(flag); }
        internal static void DetachShader(int program, int shader) { api.DetachShader((uint)program, (uint)shader); }
        internal static void Disable(EnableCap cap) { api.Disable((uint)cap); }
        internal static void DisableVertexAttribArray(int index) { api.DisableVertexAttribArray((uint)index); }
        internal static void DrawArrays(PrimitiveType mode, int first, int count) { DrawCalls++; api.DrawArrays((uint)mode, first, count); }
        internal static void DrawElements(PrimitiveType mode, int count, DrawElementsType type, IntPtr indices) { DrawCalls++; api.DrawElements((uint)mode, count, (uint)type, indices); }
        internal static void Enable(EnableCap cap) { api.Enable((uint)cap); }
        internal static void EnableVertexAttribArray(int index) { api.EnableVertexAttribArray((uint)index); }

        /// <summary>glFinish: waits until the GPU has done every command (timings, tests).</summary>
        public static void Finish() { api.Finish(); }

        internal static int GenBuffer() { return (int)api.GenBuffer(); }
        internal static void GenerateMipmap(GenerateMipmapTarget target) { api.GenerateMipmap((uint)target); }
        internal static int GenTexture() { return (int)api.GenTexture(); }
        internal static int GenVertexArray() { return (int)api.GenVertexArray(); }

        /// <summary>glGetError: the oldest error flag, 0 when there is none.</summary>
        public static int GetError() { return (int)api.GetError(); }

        /// <summary>glGetIntegerv for one value (e.g. 0x8CA6 GL_DRAW_FRAMEBUFFER_BINDING, 0x8D57 GL_MAX_SAMPLES).</summary>
        public static int GetInteger(uint name) { return api.GetInteger(name); }

        // framebuffer objects (GL 3.0 / ES 3.0), used by GlFramebuffer
        internal const uint Framebuffer = 0x8D40, ReadFramebuffer = 0x8CA8, DrawFramebuffer = 0x8CA9, Renderbuffer = 0x8D41;
        internal const uint ColorAttachment0 = 0x8CE0, DepthAttachment = 0x8D00, FramebufferComplete = 0x8CD5;
        internal const uint Rgba8 = 0x8058, DepthComponent24 = 0x81A6, Nearest = 0x2600;
        internal static int GenFramebuffer() { return (int)api.GenFramebuffer(); }
        internal static void BindFramebuffer(uint target, int fb) { api.BindFramebuffer(target, (uint)fb); }
        internal static void DeleteFramebuffer(int fb) { api.DeleteFramebuffer((uint)fb); }
        internal static int GenRenderbuffer() { return (int)api.GenRenderbuffer(); }
        internal static void BindRenderbuffer(int rb) { api.BindRenderbuffer(Renderbuffer, (uint)rb); }
        internal static void DeleteRenderbuffer(int rb) { api.DeleteRenderbuffer((uint)rb); }
        internal static void RenderbufferStorageMultisample(int samples, uint format, int width, int height) { api.RenderbufferStorageMultisample(Renderbuffer, samples, format, width, height); }
        internal static void FramebufferRenderbuffer(uint attachment, int rb) { api.FramebufferRenderbuffer(Framebuffer, attachment, Renderbuffer, (uint)rb); }
        internal static uint CheckFramebufferStatus() { return api.CheckFramebufferStatus(Framebuffer); }
        internal static void FramebufferTexture2D(uint attachment, int texture) { api.FramebufferTexture2D(Framebuffer, attachment, (uint)TextureTarget.Texture2D, (uint)texture, 0); }
        internal static void Scissor(int x, int y, int width, int height) { api.Scissor(x, y, width, height); }
        internal static void BlitFramebuffer(int width, int height) { api.BlitFramebuffer(0, 0, width, height, 0, 0, width, height, (uint)ClearBufferMask.ColorBufferBit, Nearest); }

        internal static void GetProgram(int program, GetProgramParameterName pname, out int value) { value = api.GetProgram((uint)program, (uint)pname); }
        internal static void GetShader(int shader, ShaderParameter pname, out int value) { value = api.GetShader((uint)shader, (uint)pname); }
        internal static string GetProgramInfoLog(int program) { return api.GetProgramInfoLog((uint)program); }
        internal static string GetShaderInfoLog(int shader) { return api.GetShaderInfoLog((uint)shader); }

        /// <summary>Driver strings (version, renderer...).</summary>
        public static string GetString(uint name) { return api.GetString(name); }

        internal static int GetUniformLocation(int program, string name) { return api.GetUniformLocation((uint)program, name); }
        internal static void Hint(HintTarget target, HintMode mode) { api.Hint((uint)target, (uint)mode); }
        internal static void LineWidth(float width) { api.LineWidth(width); }
        internal static void LinkProgram(int program) { api.LinkProgram((uint)program); }
        internal static void PixelStore(PixelStoreParameter pname, int value) { api.PixelStore((uint)pname, value); }
        internal static void PolygonOffset(float factor, float units) { api.PolygonOffset(factor, units); }

        /// <summary>Reads RGBA bytes of the framebuffer (bottom-up rows), e.g. for offscreen tests.</summary>
        public static void ReadPixels(int x, int y, int width, int height, byte[] rgba)
        {
            ReadPixels(x, y, width, height, rgba, false);
        }

        /// <summary>Reads the framebuffer's pixels (bottom-up rows) as RGBA bytes, or BGRA with <paramref name="bgra"/>.</summary>
        public static void ReadPixels(int x, int y, int width, int height, byte[] pixels, bool bgra)
        {
            const uint GL_BGRA = 0x80E1;
            api.PixelStore((uint)PixelStoreParameter.PackAlignment, 1);
            GCHandle pin = GCHandle.Alloc(pixels, GCHandleType.Pinned);
            try { api.ReadPixels(x, y, width, height, bgra ? GL_BGRA : (uint)PixelFormat.Rgba, (uint)PixelType.UnsignedByte, pin.AddrOfPinnedObject()); }
            finally { pin.Free(); }
        }

        internal static void ShaderSource(int shader, string source) { api.ShaderSource((uint)shader, source); }

        internal static void TexImage2D(TextureTarget target, int level, PixelInternalFormat internalFormat, int width, int height, int border, PixelFormat format, PixelType type, IntPtr pixels)
        {
            api.TexImage2D((uint)target, level, (int)internalFormat, width, height, border, (uint)format, (uint)type, pixels);
        }

        internal static void TexSubImage2D(TextureTarget target, int level, int x, int y, int width, int height, PixelFormat format, PixelType type, IntPtr pixels)
        {
            api.TexSubImage2D((uint)target, level, x, y, width, height, (uint)format, (uint)type, pixels);
        }

        internal static void TexParameter(TextureTarget target, TextureParameterName pname, int value) { api.TexParameter((uint)target, (uint)pname, value); }

        // counted for GlFrameProfile (glDrawArrays and glDrawElements calls, glUniform* calls)
        internal static long DrawCalls, UniformCalls;

        // GL_TIME_ELAPSED queries (desktop GL 3.3, C functions only), for GlFrameProfile
        internal static bool HasTimerQuery { get { return native != null && native.HasTimerQuery; } }
        internal static int GenQuery() { return native.GenQuery(); }
        internal static void BeginTimeElapsed(int query) { native.BeginTimeElapsed(query); }
        internal static void EndTimeElapsed() { native.EndTimeElapsed(); }
        internal static ulong QueryResult(int query) { return native.QueryResult(query); }

        internal static void Uniform1(int location, float v) { UniformCalls++; api.Uniform1(location, v); }
        internal static void Uniform1(int location, int v) { UniformCalls++; api.Uniform1(location, v); }
        internal static void Uniform2(int location, float x, float y) { UniformCalls++; api.Uniform2(location, x, y); }
        internal static void Uniform3(int location, float x, float y, float z) { UniformCalls++; api.Uniform3(location, x, y, z); }
        internal static void Uniform4(int location, float x, float y, float z, float w) { UniformCalls++; api.Uniform4(location, x, y, z, w); }
        internal static void UniformMatrix4(int location, int count, bool transpose, float[] value) { UniformCalls++; api.UniformMatrix4(location, count, transpose, value); }
        internal static void UseProgram(int program) { api.UseProgram((uint)program); }
        internal static void VertexAttrib4(int index, float x, float y, float z, float w) { api.VertexAttrib4((uint)index, x, y, z, w); }
        internal static void VertexAttribPointer(int index, int size, VertexAttribPointerType type, bool normalized, int stride, IntPtr offset)
        {
            api.VertexAttribPointer((uint)index, size, (uint)type, normalized, stride, offset);
        }
        internal static void Viewport(int x, int y, int width, int height) { api.Viewport(x, y, width, height); }

        #endregion
    }

    /// <summary>The C functions of a desktop or ES context, from its getProcAddress.</summary>
    internal sealed class NativeGlFunctions : IGlFunctions
    {
        private const CallingConvention Api = CallingConvention.Winapi;   // stdcall on Windows x86, cdecl elsewhere

        public NativeGlFunctions(Func<string, IntPtr> getProcAddress)
        {
            Func<string, IntPtr> get = name =>
            {
                IntPtr p = getProcAddress(name);
                long v = p.ToInt64();
                if (v == 0 || v == 1 || v == 2 || v == 3 || v == -1)
                    throw new EntryPointNotFoundException("OpenGL function not available in the current context: " + name);
                return p;
            };

            activeTexture = Load<ActiveTextureD>(get, "glActiveTexture");
            attachShader = Load<UIntUIntD>(get, "glAttachShader");
            bindBuffer = Load<UIntUIntD>(get, "glBindBuffer");
            bindTexture = Load<UIntUIntD>(get, "glBindTexture");
            bindVertexArray = Load<UIntD>(get, "glBindVertexArray");
            blendFunc = Load<UIntUIntD>(get, "glBlendFunc");
            blendFuncSeparate = Load<UInt4D>(get, "glBlendFuncSeparate");
            genFramebuffers = Load<GenD>(get, "glGenFramebuffers");
            bindFramebuffer = Load<UIntUIntD>(get, "glBindFramebuffer");
            deleteFramebuffers = Load<DeleteD>(get, "glDeleteFramebuffers");
            genRenderbuffers = Load<GenD>(get, "glGenRenderbuffers");
            bindRenderbuffer = Load<UIntUIntD>(get, "glBindRenderbuffer");
            deleteRenderbuffers = Load<DeleteD>(get, "glDeleteRenderbuffers");
            renderbufferStorageMultisample = Load<RenderbufferStorageMultisampleD>(get, "glRenderbufferStorageMultisample");
            framebufferRenderbuffer = Load<UInt4D>(get, "glFramebufferRenderbuffer");
            framebufferTexture2D = Load<FramebufferTexture2DD>(get, "glFramebufferTexture2D");
            scissor = Load<Int4D>(get, "glScissor");
            blitFramebuffer = Load<BlitFramebufferD>(get, "glBlitFramebuffer");
            checkFramebufferStatus = Load<CheckFramebufferStatusD>(get, "glCheckFramebufferStatus");
            getIntegerv = Load<GetIntegervD>(get, "glGetIntegerv");
            bufferData = Load<BufferDataD>(get, "glBufferData");
            clear = Load<UIntD>(get, "glClear");
            clearColor = Load<Float4D>(get, "glClearColor");
            compileShader = Load<UIntD>(get, "glCompileShader");
            createProgram = Load<CreateProgramD>(get, "glCreateProgram");
            createShader = Load<CreateShaderD>(get, "glCreateShader");
            deleteBuffers = Load<DeleteD>(get, "glDeleteBuffers");
            deleteProgram = Load<UIntD>(get, "glDeleteProgram");
            deleteShader = Load<UIntD>(get, "glDeleteShader");
            deleteTextures = Load<DeleteD>(get, "glDeleteTextures");
            deleteVertexArrays = Load<DeleteD>(get, "glDeleteVertexArrays");
            depthFunc = Load<UIntD>(get, "glDepthFunc");
            depthMask = Load<DepthMaskD>(get, "glDepthMask");
            detachShader = Load<UIntUIntD>(get, "glDetachShader");
            disable = Load<UIntD>(get, "glDisable");
            disableVertexAttribArray = Load<UIntD>(get, "glDisableVertexAttribArray");
            drawArrays = Load<DrawArraysD>(get, "glDrawArrays");
            drawElements = Load<DrawElementsD>(get, "glDrawElements");
            enable = Load<UIntD>(get, "glEnable");
            enableVertexAttribArray = Load<UIntD>(get, "glEnableVertexAttribArray");
            finish = Load<VoidD>(get, "glFinish");
            genQueries = Load<GenD>(get, "glGenQueries");
            beginQuery = Load<UIntUIntD>(get, "glBeginQuery");
            endQuery = Load<UIntD>(get, "glEndQuery");
            getQueryObjectui64v = Load<GetQueryObjectUi64D>(getProcAddress, "glGetQueryObjectui64v");   // OpenGL ES may have none (ANGLE)
            genBuffers = Load<GenD>(get, "glGenBuffers");
            generateMipmap = Load<UIntD>(get, "glGenerateMipmap");
            genTextures = Load<GenD>(get, "glGenTextures");
            genVertexArrays = Load<GenD>(get, "glGenVertexArrays");
            getError = Load<GetErrorD>(get, "glGetError");
            getProgramInfoLog = Load<InfoLogD>(get, "glGetProgramInfoLog");
            getProgramiv = Load<GetIvD>(get, "glGetProgramiv");
            getShaderInfoLog = Load<InfoLogD>(get, "glGetShaderInfoLog");
            getShaderiv = Load<GetIvD>(get, "glGetShaderiv");
            getString = Load<GetStringD>(get, "glGetString");
            getUniformLocation = Load<GetUniformLocationD>(get, "glGetUniformLocation");
            hint = Load<UIntUIntD>(get, "glHint");
            lineWidth = Load<FloatD>(get, "glLineWidth");
            linkProgram = Load<UIntD>(get, "glLinkProgram");
            pixelStorei = Load<PixelStoreD>(get, "glPixelStorei");
            polygonOffset = Load<Float2D>(get, "glPolygonOffset");
            readPixels = Load<ReadPixelsD>(get, "glReadPixels");
            shaderSource = Load<ShaderSourceD>(get, "glShaderSource");
            texImage2D = Load<TexImage2DD>(get, "glTexImage2D");
            texSubImage2D = Load<TexSubImage2DD>(get, "glTexSubImage2D");
            texParameteri = Load<TexParameterD>(get, "glTexParameteri");
            uniform1f = Load<Uniform1fD>(get, "glUniform1f");
            uniform1i = Load<Uniform1iD>(get, "glUniform1i");
            uniform2f = Load<Uniform2fD>(get, "glUniform2f");
            uniform3f = Load<Uniform3fD>(get, "glUniform3f");
            uniform4f = Load<Uniform4fD>(get, "glUniform4f");
            uniformMatrix4fv = Load<UniformMatrix4D>(get, "glUniformMatrix4fv");
            useProgram = Load<UIntD>(get, "glUseProgram");
            vertexAttribPointer = Load<VertexAttribPointerD>(get, "glVertexAttribPointer");
            vertexAttrib4f = Load<Float4AtD>(get, "glVertexAttrib4f");
            viewport = Load<Int4D>(get, "glViewport");
        }

        private static T Load<T>(Func<string, IntPtr> get, string name) where T : class
        {
            // functions a context does not offer (desktop-only ones on ES) stay null; they are never called there
            IntPtr address = get(name);
            if (address == IntPtr.Zero) return null;
            return (T)(object)Marshal.GetDelegateForFunctionPointer(address, typeof(T));
        }

        #region delegates

        [UnmanagedFunctionPointer(Api)] private delegate void VoidD();
        [UnmanagedFunctionPointer(Api)] private delegate void UIntD(uint a);
        [UnmanagedFunctionPointer(Api)] private delegate void UIntUIntD(uint a, uint b);
        [UnmanagedFunctionPointer(Api)] private delegate void UInt4D(uint a, uint b, uint c, uint d);
        [UnmanagedFunctionPointer(Api)] private delegate void RenderbufferStorageMultisampleD(uint target, int samples, uint internalFormat, int width, int height);
        [UnmanagedFunctionPointer(Api)] private delegate void BlitFramebufferD(int srcX0, int srcY0, int srcX1, int srcY1, int dstX0, int dstY0, int dstX1, int dstY1, uint mask, uint filter);
        [UnmanagedFunctionPointer(Api)] private delegate uint CheckFramebufferStatusD(uint target);
        [UnmanagedFunctionPointer(Api)] private delegate void GetIntegervD(uint pname, out int value);
        [UnmanagedFunctionPointer(Api)] private delegate void ActiveTextureD(uint texture);
        [UnmanagedFunctionPointer(Api)] private delegate void FloatD(float a);
        [UnmanagedFunctionPointer(Api)] private delegate void Float2D(float a, float b);
        [UnmanagedFunctionPointer(Api)] private delegate void Float4D(float a, float b, float c, float d);
        [UnmanagedFunctionPointer(Api)] private delegate void Int4D(int a, int b, int c, int d);
        [UnmanagedFunctionPointer(Api)] private delegate void FramebufferTexture2DD(uint target, uint attachment, uint textureTarget, uint texture, int level);
        [UnmanagedFunctionPointer(Api)] private delegate void BufferDataD(uint target, IntPtr size, IntPtr data, uint usage);
        [UnmanagedFunctionPointer(Api)] private delegate uint CreateProgramD();
        [UnmanagedFunctionPointer(Api)] private delegate uint CreateShaderD(uint type);
        [UnmanagedFunctionPointer(Api)] private delegate void DeleteD(int n, ref uint handle);
        [UnmanagedFunctionPointer(Api)] private delegate void GenD(int n, out uint handle);
        [UnmanagedFunctionPointer(Api)] private delegate void GetQueryObjectUi64D(uint id, uint pname, out ulong value);
        [UnmanagedFunctionPointer(Api)] private delegate void DepthMaskD(byte flag);
        [UnmanagedFunctionPointer(Api)] private delegate void DrawArraysD(uint mode, int first, int count);
        [UnmanagedFunctionPointer(Api)] private delegate void DrawElementsD(uint mode, int count, uint type, IntPtr indices);
        [UnmanagedFunctionPointer(Api)] private delegate uint GetErrorD();
        [UnmanagedFunctionPointer(Api)] private delegate void InfoLogD(uint handle, int bufSize, out int length, byte[] log);
        [UnmanagedFunctionPointer(Api)] private delegate void GetIvD(uint handle, uint pname, out int value);
        [UnmanagedFunctionPointer(Api)] private delegate IntPtr GetStringD(uint name);
        [UnmanagedFunctionPointer(Api)] private delegate int GetUniformLocationD(uint program, [MarshalAs(UnmanagedType.LPStr)] string name);
        [UnmanagedFunctionPointer(Api)] private delegate void PixelStoreD(uint pname, int param);
        [UnmanagedFunctionPointer(Api)] private delegate void ReadPixelsD(int x, int y, int width, int height, uint format, uint type, IntPtr pixels);
        [UnmanagedFunctionPointer(Api)] private delegate void ShaderSourceD(uint shader, int count, IntPtr[] strings, int[] lengths);
        [UnmanagedFunctionPointer(Api)] private delegate void TexImage2DD(uint target, int level, int internalFormat, int width, int height, int border, uint format, uint type, IntPtr pixels);
        [UnmanagedFunctionPointer(Api)] private delegate void TexSubImage2DD(uint target, int level, int x, int y, int width, int height, uint format, uint type, IntPtr pixels);
        [UnmanagedFunctionPointer(Api)] private delegate void TexParameterD(uint target, uint pname, int param);
        [UnmanagedFunctionPointer(Api)] private delegate void Uniform1fD(int location, float v0);
        [UnmanagedFunctionPointer(Api)] private delegate void Uniform1iD(int location, int v0);
        [UnmanagedFunctionPointer(Api)] private delegate void Uniform2fD(int location, float v0, float v1);
        [UnmanagedFunctionPointer(Api)] private delegate void Uniform3fD(int location, float v0, float v1, float v2);
        [UnmanagedFunctionPointer(Api)] private delegate void Uniform4fD(int location, float v0, float v1, float v2, float v3);
        [UnmanagedFunctionPointer(Api)] private delegate void UniformMatrix4D(int location, int count, byte transpose, float[] value);
        [UnmanagedFunctionPointer(Api)] private delegate void Float4AtD(uint index, float x, float y, float z, float w);
        [UnmanagedFunctionPointer(Api)] private delegate void VertexAttribPointerD(uint index, int size, uint type, byte normalized, int stride, IntPtr pointer);

        private ActiveTextureD activeTexture;
        private UIntUIntD attachShader, bindBuffer, bindTexture, blendFunc, detachShader, hint;
        private UInt4D blendFuncSeparate, framebufferRenderbuffer;
        private GenD genFramebuffers, genRenderbuffers;
        private UIntUIntD bindFramebuffer, bindRenderbuffer;
        private DeleteD deleteFramebuffers, deleteRenderbuffers;
        private RenderbufferStorageMultisampleD renderbufferStorageMultisample;
        private BlitFramebufferD blitFramebuffer;
        private FramebufferTexture2DD framebufferTexture2D;
        private Int4D scissor;
        private CheckFramebufferStatusD checkFramebufferStatus;
        private GetIntegervD getIntegerv;
        private UIntD bindVertexArray, clear, compileShader, deleteProgram, deleteShader, depthFunc, disable,
            disableVertexAttribArray, enable, enableVertexAttribArray, generateMipmap, linkProgram, useProgram;
        private BufferDataD bufferData;
        private Float4D clearColor;
        private CreateProgramD createProgram;
        private CreateShaderD createShader;
        private DeleteD deleteBuffers, deleteTextures, deleteVertexArrays;
        private DepthMaskD depthMask;
        private DrawArraysD drawArrays;
        private DrawElementsD drawElements;
        private VoidD finish;
        private GenD genQueries;
        private UIntUIntD beginQuery;
        private UIntD endQuery;
        private GetQueryObjectUi64D getQueryObjectui64v;
        private GenD genBuffers, genTextures, genVertexArrays;
        private GetErrorD getError;
        private InfoLogD getProgramInfoLog, getShaderInfoLog;
        private GetIvD getProgramiv, getShaderiv;
        private GetStringD getString;
        private GetUniformLocationD getUniformLocation;
        private FloatD lineWidth;
        private PixelStoreD pixelStorei;
        private Float2D polygonOffset;
        private ReadPixelsD readPixels;
        private ShaderSourceD shaderSource;
        private TexImage2DD texImage2D;
        private TexSubImage2DD texSubImage2D;
        private TexParameterD texParameteri;
        private Uniform1fD uniform1f;
        private Uniform1iD uniform1i;
        private Uniform2fD uniform2f;
        private Uniform3fD uniform3f;
        private Uniform4fD uniform4f;
        private UniformMatrix4D uniformMatrix4fv;
        private VertexAttribPointerD vertexAttribPointer;
        private Float4AtD vertexAttrib4f;
        private Int4D viewport;

        #endregion

        public void ActiveTexture(uint texture) { activeTexture(texture); }
        public void AttachShader(uint program, uint shader) { attachShader(program, shader); }
        public void BindBuffer(uint target, uint buffer) { bindBuffer(target, buffer); }
        public void BindTexture(uint target, uint texture) { bindTexture(target, texture); }
        public void BindVertexArray(uint array) { bindVertexArray(array); }
        public void BlendFunc(uint src, uint dst) { blendFunc(src, dst); }
        public void BlendFuncSeparate(uint srcRgb, uint dstRgb, uint srcAlpha, uint dstAlpha) { blendFuncSeparate(srcRgb, dstRgb, srcAlpha, dstAlpha); }
        public void BufferData(uint target, IntPtr size, IntPtr data, uint usage) { bufferData(target, size, data, usage); }
        public void Clear(uint mask) { clear(mask); }
        public void ClearColor(float r, float g, float b, float a) { clearColor(r, g, b, a); }
        public void CompileShader(uint shader) { compileShader(shader); }
        public uint CreateProgram() { return createProgram(); }
        public uint CreateShader(uint type) { return createShader(type); }
        public void DeleteBuffer(uint buffer) { deleteBuffers(1, ref buffer); }
        public void DeleteProgram(uint program) { deleteProgram(program); }
        public void DeleteShader(uint shader) { deleteShader(shader); }
        public void DeleteTexture(uint texture) { deleteTextures(1, ref texture); }
        public void DeleteVertexArray(uint array) { deleteVertexArrays(1, ref array); }
        public void DepthFunc(uint func) { depthFunc(func); }
        public void DepthMask(bool flag) { depthMask(flag ? (byte)1 : (byte)0); }
        public void DetachShader(uint program, uint shader) { detachShader(program, shader); }
        public void Disable(uint cap) { disable(cap); }
        public void DisableVertexAttribArray(uint index) { disableVertexAttribArray(index); }
        public void DrawArrays(uint mode, int first, int count) { drawArrays(mode, first, count); }
        public void DrawElements(uint mode, int count, uint type, IntPtr offset) { drawElements(mode, count, type, offset); }
        public void Enable(uint cap) { enable(cap); }
        public void EnableVertexAttribArray(uint index) { enableVertexAttribArray(index); }
        public void Finish() { finish(); }
        public uint GenBuffer() { uint b; genBuffers(1, out b); return b; }
        public void GenerateMipmap(uint target) { generateMipmap(target); }
        public uint GenTexture() { uint t; genTextures(1, out t); return t; }
        public uint GenVertexArray() { uint a; genVertexArrays(1, out a); return a; }
        public uint GetError() { return getError(); }
        public int GetInteger(uint name) { int v; getIntegerv(name, out v); return v; }
        public uint GenFramebuffer() { uint b; genFramebuffers(1, out b); return b; }
        public void BindFramebuffer(uint target, uint framebuffer) { bindFramebuffer(target, framebuffer); }
        public void DeleteFramebuffer(uint framebuffer) { deleteFramebuffers(1, ref framebuffer); }
        public uint GenRenderbuffer() { uint b; genRenderbuffers(1, out b); return b; }
        public void BindRenderbuffer(uint target, uint renderbuffer) { bindRenderbuffer(target, renderbuffer); }
        public void DeleteRenderbuffer(uint renderbuffer) { deleteRenderbuffers(1, ref renderbuffer); }
        public void RenderbufferStorageMultisample(uint target, int samples, uint format, int width, int height) { renderbufferStorageMultisample(target, samples, format, width, height); }
        public void FramebufferRenderbuffer(uint target, uint attachment, uint renderbufferTarget, uint renderbuffer) { framebufferRenderbuffer(target, attachment, renderbufferTarget, renderbuffer); }
        public uint CheckFramebufferStatus(uint target) { return checkFramebufferStatus(target); }
        public void FramebufferTexture2D(uint target, uint attachment, uint textureTarget, uint texture, int level) { framebufferTexture2D(target, attachment, textureTarget, texture, level); }
        public void Scissor(int x, int y, int width, int height) { scissor(x, y, width, height); }
        public void BlitFramebuffer(int srcX0, int srcY0, int srcX1, int srcY1, int dstX0, int dstY0, int dstX1, int dstY1, uint mask, uint filter)
        {
            blitFramebuffer(srcX0, srcY0, srcX1, srcY1, dstX0, dstY0, dstX1, dstY1, mask, filter);
        }
        public int GetProgram(uint program, uint pname) { int v; getProgramiv(program, pname, out v); return v; }
        public int GetShader(uint shader, uint pname) { int v; getShaderiv(shader, pname, out v); return v; }
        public string GetProgramInfoLog(uint program) { return InfoLog(program, getProgramInfoLog); }
        public string GetShaderInfoLog(uint shader) { return InfoLog(shader, getShaderInfoLog); }

        private static string InfoLog(uint handle, InfoLogD f)
        {
            var buffer = new byte[8192];
            int length;
            f(handle, buffer.Length, out length, buffer);
            return Encoding.ASCII.GetString(buffer, 0, Math.Max(0, Math.Min(length, buffer.Length)));
        }

        public string GetString(uint name) { return Marshal.PtrToStringAnsi(getString(name)); }
        public int GetUniformLocation(uint program, string name) { return getUniformLocation(program, name); }
        public void Hint(uint target, uint mode) { hint(target, mode); }
        public void LineWidth(float width) { lineWidth(width); }
        public void LinkProgram(uint program) { linkProgram(program); }
        public void PixelStore(uint pname, int value) { pixelStorei(pname, value); }
        public void PolygonOffset(float factor, float units) { polygonOffset(factor, units); }
        public void ReadPixels(int x, int y, int width, int height, uint format, uint type, IntPtr pixels) { readPixels(x, y, width, height, format, type, pixels); }

        public void ShaderSource(uint shader, string source)
        {
            IntPtr text = Marshal.StringToHGlobalAnsi(source);
            try { shaderSource(shader, 1, new[] { text }, null); }
            finally { Marshal.FreeHGlobal(text); }
        }

        public void TexImage2D(uint target, int level, int internalFormat, int width, int height, int border, uint format, uint type, IntPtr pixels)
        {
            texImage2D(target, level, internalFormat, width, height, border, format, type, pixels);
        }

        public void TexSubImage2D(uint target, int level, int x, int y, int width, int height, uint format, uint type, IntPtr pixels)
        {
            texSubImage2D(target, level, x, y, width, height, format, type, pixels);
        }

        public void TexParameter(uint target, uint pname, int value) { texParameteri(target, pname, value); }
        public void Uniform1(int location, float v) { uniform1f(location, v); }
        public void Uniform1(int location, int v) { uniform1i(location, v); }
        public void Uniform2(int location, float x, float y) { uniform2f(location, x, y); }
        public void Uniform3(int location, float x, float y, float z) { uniform3f(location, x, y, z); }
        public void Uniform4(int location, float x, float y, float z, float w) { uniform4f(location, x, y, z, w); }
        public void UniformMatrix4(int location, int count, bool transpose, float[] value) { uniformMatrix4fv(location, count, transpose ? (byte)1 : (byte)0, value); }
        public void UseProgram(uint program) { useProgram(program); }
        public void VertexAttrib4(uint index, float x, float y, float z, float w) { vertexAttrib4f(index, x, y, z, w); }
        public void VertexAttribPointer(uint index, int size, uint type, bool normalized, int stride, IntPtr offset) { vertexAttribPointer(index, size, type, normalized ? (byte)1 : (byte)0, stride, offset); }
        public void Viewport(int x, int y, int width, int height) { viewport(x, y, width, height); }

        // GL_TIME_ELAPSED queries (desktop GL 3.3); null where the context has none
        public bool HasTimerQuery { get { return genQueries != null && beginQuery != null && endQuery != null && getQueryObjectui64v != null; } }
        public int GenQuery() { uint q; genQueries(1, out q); return (int)q; }
        public void BeginTimeElapsed(int query) { beginQuery(0x88BF, (uint)query); }
        public void EndTimeElapsed() { endQuery(0x88BF); }
        public ulong QueryResult(int query) { ulong v; getQueryObjectui64v((uint)query, 0x8866, out v); return v; }
    }
}
