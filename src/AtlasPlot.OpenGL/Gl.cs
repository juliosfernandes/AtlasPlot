using System;
using System.Runtime.InteropServices;
using System.Text;
using AtlasPlot.Plot3D;
using AtlasPlot.Plot3D.Rendering;

// Minimal OpenGL bindings for the functions this backend uses: no OpenTK, no other dependency.
// Function pointers come from whatever created the context (GLControl, GLWpfControl, Avalonia, GLFW, EGL, OSMesa)
// through GL.Load(getProcAddress). Enum names and members mirror OpenTK's so the backend code reads the same;
// the values are the ones from the OpenGL registry.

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
    /// OpenGL entry points used by the backend, loaded from the current context with <see cref="Load"/>.
    /// Loaded once per process (function pointers are shared by contexts of the same driver).
    /// </summary>
    public static class GL
    {
        private const CallingConvention Api = CallingConvention.Winapi;   // stdcall on Windows x86, cdecl elsewhere

        /// <summary>True once <see cref="Load"/> has loaded the functions.</summary>
        public static bool IsLoaded { get; private set; }

        /// <summary>
        /// Loads every function from <paramref name="getProcAddress"/> (e.g. wglGetProcAddress with an opengl32
        /// fallback, glXGetProcAddress, eglGetProcAddress, OSMesaGetProcAddress). A context must be current.
        /// </summary>
        public static void Load(Func<string, IntPtr> getProcAddress)
        {
            if (getProcAddress == null) throw new ArgumentNullException(nameof(getProcAddress));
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
            getQueryObjectui64v = Load<GetQueryObjectUi64D>(get, "glGetQueryObjectui64v");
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
            IsLoaded = true;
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
        [UnmanagedFunctionPointer(Api)] private delegate void TexParameterD(uint target, uint pname, int param);
        [UnmanagedFunctionPointer(Api)] private delegate void Uniform1fD(int location, float v0);
        [UnmanagedFunctionPointer(Api)] private delegate void Uniform1iD(int location, int v0);
        [UnmanagedFunctionPointer(Api)] private delegate void Uniform2fD(int location, float v0, float v1);
        [UnmanagedFunctionPointer(Api)] private delegate void Uniform3fD(int location, float v0, float v1, float v2);
        [UnmanagedFunctionPointer(Api)] private delegate void Uniform4fD(int location, float v0, float v1, float v2, float v3);
        [UnmanagedFunctionPointer(Api)] private delegate void UniformMatrix4D(int location, int count, byte transpose, float[] value);
        [UnmanagedFunctionPointer(Api)] private delegate void Float4AtD(uint index, float x, float y, float z, float w);
        [UnmanagedFunctionPointer(Api)] private delegate void VertexAttribPointerD(uint index, int size, uint type, byte normalized, int stride, IntPtr pointer);

        private static ActiveTextureD activeTexture;
        private static UIntUIntD attachShader, bindBuffer, bindTexture, blendFunc, detachShader, hint;
        private static UInt4D blendFuncSeparate, framebufferRenderbuffer;
        private static GenD genFramebuffers, genRenderbuffers;
        private static UIntUIntD bindFramebuffer, bindRenderbuffer;
        private static DeleteD deleteFramebuffers, deleteRenderbuffers;
        private static RenderbufferStorageMultisampleD renderbufferStorageMultisample;
        private static BlitFramebufferD blitFramebuffer;
        private static FramebufferTexture2DD framebufferTexture2D;
        private static Int4D scissor;
        private static CheckFramebufferStatusD checkFramebufferStatus;
        private static GetIntegervD getIntegerv;
        private static UIntD bindVertexArray, clear, compileShader, deleteProgram, deleteShader, depthFunc, disable,
            disableVertexAttribArray, enable, enableVertexAttribArray, generateMipmap, linkProgram, useProgram;
        private static BufferDataD bufferData;
        private static Float4D clearColor;
        private static CreateProgramD createProgram;
        private static CreateShaderD createShader;
        private static DeleteD deleteBuffers, deleteTextures, deleteVertexArrays;
        private static DepthMaskD depthMask;
        private static DrawArraysD drawArrays;
        private static DrawElementsD drawElements;
        private static VoidD finish;
        private static GenD genQueries;
        private static UIntUIntD beginQuery;
        private static UIntD endQuery;
        private static GetQueryObjectUi64D getQueryObjectui64v;
        private static GenD genBuffers, genTextures, genVertexArrays;
        private static GetErrorD getError;
        private static InfoLogD getProgramInfoLog, getShaderInfoLog;
        private static GetIvD getProgramiv, getShaderiv;
        private static GetStringD getString;
        private static GetUniformLocationD getUniformLocation;
        private static FloatD lineWidth;
        private static PixelStoreD pixelStorei;
        private static Float2D polygonOffset;
        private static ReadPixelsD readPixels;
        private static ShaderSourceD shaderSource;
        private static TexImage2DD texImage2D;
        private static TexParameterD texParameteri;
        private static Uniform1fD uniform1f;
        private static Uniform1iD uniform1i;
        private static Uniform2fD uniform2f;
        private static Uniform3fD uniform3f;
        private static Uniform4fD uniform4f;
        private static UniformMatrix4D uniformMatrix4fv;
        private static VertexAttribPointerD vertexAttribPointer;
        private static Float4AtD vertexAttrib4f;
        private static Int4D viewport;

        #endregion

        #region API used by the backend (OpenTK-like overloads)

        internal static void ActiveTexture(TextureUnit unit) { activeTexture((uint)unit); }
        internal static void AttachShader(int program, int shader) { attachShader((uint)program, (uint)shader); }
        internal static void BindBuffer(BufferTarget target, int buffer) { bindBuffer((uint)target, (uint)buffer); }
        internal static void BindTexture(TextureTarget target, int texture) { bindTexture((uint)target, (uint)texture); }
        internal static void BindVertexArray(int array) { bindVertexArray((uint)array); }
        internal static void BlendFunc(BlendingFactor src, BlendingFactor dst) { blendFunc((uint)src, (uint)dst); }
        internal static void BlendFuncSeparate(BlendingFactor srcRgb, BlendingFactor dstRgb, BlendingFactor srcAlpha, BlendingFactor dstAlpha)
        {
            blendFuncSeparate((uint)srcRgb, (uint)dstRgb, (uint)srcAlpha, (uint)dstAlpha);
        }

        internal static void BufferData(BufferTarget target, IntPtr size, float[] data, BufferUsageHint usage) { BufferData(target, size, (Array)data, usage); }
        internal static void BufferData(BufferTarget target, IntPtr size, uint[] data, BufferUsageHint usage) { BufferData(target, size, (Array)data, usage); }

        private static void BufferData(BufferTarget target, IntPtr size, Array data, BufferUsageHint usage)
        {
            GCHandle pin = GCHandle.Alloc(data, GCHandleType.Pinned);
            try { bufferData((uint)target, size, pin.AddrOfPinnedObject(), (uint)usage); }
            finally { pin.Free(); }
        }

        internal static void Clear(ClearBufferMask mask) { clear((uint)mask); }
        internal static void ClearColor(float r, float g, float b, float a) { clearColor(r, g, b, a); }
        internal static void CompileShader(int shader) { compileShader((uint)shader); }
        internal static int CreateProgram() { return (int)createProgram(); }
        internal static int CreateShader(ShaderType type) { return (int)createShader((uint)type); }
        internal static void DeleteBuffer(int buffer) { uint b = (uint)buffer; deleteBuffers(1, ref b); }
        internal static void DeleteProgram(int program) { deleteProgram((uint)program); }
        internal static void DeleteShader(int shader) { deleteShader((uint)shader); }
        internal static void DeleteTexture(int texture) { uint t = (uint)texture; deleteTextures(1, ref t); }
        internal static void DeleteVertexArray(int array) { uint a = (uint)array; deleteVertexArrays(1, ref a); }
        internal static void DepthFunc(DepthFunction func) { depthFunc((uint)func); }
        internal static void DepthMask(bool flag) { depthMask(flag ? (byte)1 : (byte)0); }
        internal static void DetachShader(int program, int shader) { detachShader((uint)program, (uint)shader); }
        internal static void Disable(EnableCap cap) { disable((uint)cap); }
        internal static void DisableVertexAttribArray(int index) { disableVertexAttribArray((uint)index); }
        internal static void DrawArrays(PrimitiveType mode, int first, int count) { DrawCalls++; drawArrays((uint)mode, first, count); }
        internal static void DrawElements(PrimitiveType mode, int count, DrawElementsType type, IntPtr indices) { DrawCalls++; drawElements((uint)mode, count, (uint)type, indices); }
        internal static void Enable(EnableCap cap) { enable((uint)cap); }
        internal static void EnableVertexAttribArray(int index) { enableVertexAttribArray((uint)index); }
        /// <summary>glFinish: waits until the GPU has done every command (timings, tests).</summary>
        public static void Finish() { finish(); }
        internal static int GenBuffer() { uint b; genBuffers(1, out b); return (int)b; }
        internal static void GenerateMipmap(GenerateMipmapTarget target) { generateMipmap((uint)target); }
        internal static int GenTexture() { uint t; genTextures(1, out t); return (int)t; }
        internal static int GenVertexArray() { uint a; genVertexArrays(1, out a); return (int)a; }
        /// <summary>glGetError: the oldest error flag, 0 when there is none.</summary>
        public static int GetError() { return (int)getError(); }

        /// <summary>glGetIntegerv for one value (e.g. 0x8CA6 GL_DRAW_FRAMEBUFFER_BINDING, 0x8D57 GL_MAX_SAMPLES).</summary>
        public static int GetInteger(uint name) { int v; getIntegerv(name, out v); return v; }

        // framebuffer objects (GL 3.0 / ES 3.0), used by GlFramebuffer
        internal const uint Framebuffer = 0x8D40, ReadFramebuffer = 0x8CA8, DrawFramebuffer = 0x8CA9, Renderbuffer = 0x8D41;
        internal const uint ColorAttachment0 = 0x8CE0, DepthAttachment = 0x8D00, FramebufferComplete = 0x8CD5;
        internal const uint Rgba8 = 0x8058, DepthComponent24 = 0x81A6, Nearest = 0x2600;
        internal static int GenFramebuffer() { uint b; genFramebuffers(1, out b); return (int)b; }
        internal static void BindFramebuffer(uint target, int fb) { bindFramebuffer(target, (uint)fb); }
        internal static void DeleteFramebuffer(int fb) { uint b = (uint)fb; deleteFramebuffers(1, ref b); }
        internal static int GenRenderbuffer() { uint b; genRenderbuffers(1, out b); return (int)b; }
        internal static void BindRenderbuffer(int rb) { bindRenderbuffer(Renderbuffer, (uint)rb); }
        internal static void DeleteRenderbuffer(int rb) { uint b = (uint)rb; deleteRenderbuffers(1, ref b); }
        internal static void RenderbufferStorageMultisample(int samples, uint format, int width, int height) { renderbufferStorageMultisample(Renderbuffer, samples, format, width, height); }
        internal static void FramebufferRenderbuffer(uint attachment, int rb) { framebufferRenderbuffer(Framebuffer, attachment, Renderbuffer, (uint)rb); }
        internal static uint CheckFramebufferStatus() { return checkFramebufferStatus(Framebuffer); }
        internal static void FramebufferTexture2D(uint attachment, int texture) { framebufferTexture2D(Framebuffer, attachment, (uint)TextureTarget.Texture2D, (uint)texture, 0); }
        internal static void Scissor(int x, int y, int width, int height) { scissor(x, y, width, height); }
        internal static void BlitFramebuffer(int width, int height) { blitFramebuffer(0, 0, width, height, 0, 0, width, height, (uint)ClearBufferMask.ColorBufferBit, Nearest); }
        internal static void GetProgram(int program, GetProgramParameterName pname, out int value) { getProgramiv((uint)program, (uint)pname, out value); }
        internal static void GetShader(int shader, ShaderParameter pname, out int value) { getShaderiv((uint)shader, (uint)pname, out value); }
        internal static string GetProgramInfoLog(int program) { return InfoLog(program, getProgramInfoLog); }
        internal static string GetShaderInfoLog(int shader) { return InfoLog(shader, getShaderInfoLog); }

        private static string InfoLog(int handle, InfoLogD f)
        {
            var buffer = new byte[8192];
            int length;
            f((uint)handle, buffer.Length, out length, buffer);
            return Encoding.ASCII.GetString(buffer, 0, Math.Max(0, Math.Min(length, buffer.Length)));
        }

        /// <summary>Driver strings (version, renderer...).</summary>
        public static string GetString(uint name) { return Marshal.PtrToStringAnsi(getString(name)); }

        internal static int GetUniformLocation(int program, string name) { return getUniformLocation((uint)program, name); }
        internal static void Hint(HintTarget target, HintMode mode) { hint((uint)target, (uint)mode); }
        internal static void LineWidth(float width) { lineWidth(width); }
        internal static void LinkProgram(int program) { linkProgram((uint)program); }
        internal static void PixelStore(PixelStoreParameter pname, int value) { pixelStorei((uint)pname, value); }
        internal static void PolygonOffset(float factor, float units) { polygonOffset(factor, units); }

        /// <summary>Reads RGBA bytes of the framebuffer (bottom-up rows), e.g. for offscreen tests.</summary>
        public static void ReadPixels(int x, int y, int width, int height, byte[] rgba)
        {
            pixelStorei((uint)PixelStoreParameter.PackAlignment, 1);
            GCHandle pin = GCHandle.Alloc(rgba, GCHandleType.Pinned);
            try { readPixels(x, y, width, height, (uint)PixelFormat.Rgba, (uint)PixelType.UnsignedByte, pin.AddrOfPinnedObject()); }
            finally { pin.Free(); }
        }

        internal static void ShaderSource(int shader, string source)
        {
            IntPtr text = Marshal.StringToHGlobalAnsi(source);
            try { shaderSource((uint)shader, 1, new[] { text }, null); }
            finally { Marshal.FreeHGlobal(text); }
        }

        internal static void TexImage2D(TextureTarget target, int level, PixelInternalFormat internalFormat, int width, int height, int border, PixelFormat format, PixelType type, IntPtr pixels)
        {
            texImage2D((uint)target, level, (int)internalFormat, width, height, border, (uint)format, (uint)type, pixels);
        }

        internal static void TexParameter(TextureTarget target, TextureParameterName pname, int value) { texParameteri((uint)target, (uint)pname, value); }
        // counted for GlFrameProfile (glDrawArrays and glDrawElements calls, glUniform* calls)
        internal static long DrawCalls, UniformCalls;

        // GL_TIME_ELAPSED queries (desktop GL 3.3), for GlFrameProfile; null where the context has none
        internal static bool HasTimerQuery { get { return genQueries != null && beginQuery != null && endQuery != null && getQueryObjectui64v != null; } }
        internal static int GenQuery() { uint q; genQueries(1, out q); return (int)q; }
        internal static void BeginTimeElapsed(int query) { beginQuery(0x88BF, (uint)query); }
        internal static void EndTimeElapsed() { endQuery(0x88BF); }
        internal static ulong QueryResult(int query) { ulong v; getQueryObjectui64v((uint)query, 0x8866, out v); return v; }

        internal static void Uniform1(int location, float v) { UniformCalls++; uniform1f(location, v); }
        internal static void Uniform1(int location, int v) { UniformCalls++; uniform1i(location, v); }
        internal static void Uniform2(int location, float x, float y) { UniformCalls++; uniform2f(location, x, y); }
        internal static void Uniform3(int location, float x, float y, float z) { UniformCalls++; uniform3f(location, x, y, z); }
        internal static void Uniform4(int location, float x, float y, float z, float w) { UniformCalls++; uniform4f(location, x, y, z, w); }
        internal static void UniformMatrix4(int location, int count, bool transpose, float[] value) { UniformCalls++; uniformMatrix4fv(location, count, transpose ? (byte)1 : (byte)0, value); }
        internal static void UseProgram(int program) { useProgram((uint)program); }
        internal static void VertexAttrib4(int index, float x, float y, float z, float w) { vertexAttrib4f((uint)index, x, y, z, w); }
        internal static void VertexAttribPointer(int index, int size, VertexAttribPointerType type, bool normalized, int stride, IntPtr offset) { vertexAttribPointer((uint)index, size, (uint)type, normalized ? (byte)1 : (byte)0, stride, offset); }
        internal static void Viewport(int x, int y, int width, int height) { viewport(x, y, width, height); }

        #endregion
    }
}
