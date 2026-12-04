using System;
using System.Collections.Generic;
using OpenTK;
using OpenTK.Graphics.OpenGL4;

namespace Plot3D.Rendering.OpenGL
{
    /// <summary>Compiled and linked GLSL program with cached uniform locations.</summary>
    public sealed class ShaderProgram : IDisposable
    {
        private readonly Dictionary<string, int> uniformLocations = new Dictionary<string, int>();

        public ShaderProgram(string name, string vertexSource, string fragmentSource)
        {
            Name = name;
            int vs = Compile(ShaderType.VertexShader, vertexSource);
            int fs = Compile(ShaderType.FragmentShader, fragmentSource);

            Handle = GL.CreateProgram();
            GL.AttachShader(Handle, vs);
            GL.AttachShader(Handle, fs);
            GL.LinkProgram(Handle);

            int status;
            GL.GetProgram(Handle, GetProgramParameterName.LinkStatus, out status);
            string log = GL.GetProgramInfoLog(Handle);

            GL.DetachShader(Handle, vs);
            GL.DetachShader(Handle, fs);
            GL.DeleteShader(vs);
            GL.DeleteShader(fs);

            if (status == 0)
                throw new InvalidOperationException("Failed to link shader '" + name + "':\n" + log);
        }

        public string Name { get; private set; }
        public int Handle { get; private set; }

        private int Compile(ShaderType type, string source)
        {
            int shader = GL.CreateShader(type);
            GL.ShaderSource(shader, source);
            GL.CompileShader(shader);
            int status;
            GL.GetShader(shader, ShaderParameter.CompileStatus, out status);
            if (status == 0)
            {
                string log = GL.GetShaderInfoLog(shader);
                GL.DeleteShader(shader);
                throw new InvalidOperationException("Failed to compile " + type + " of '" + Name + "':\n" + log);
            }
            return shader;
        }

        public void Use() { GL.UseProgram(Handle); }

        private int Location(string uniform)
        {
            int loc;
            if (!uniformLocations.TryGetValue(uniform, out loc))
            {
                loc = GL.GetUniformLocation(Handle, uniform);
                uniformLocations[uniform] = loc; // -1 if optimized out; GL ignores it
            }
            return loc;
        }

        /// <summary>
        /// Sets a matrix uniform. OpenTK matrices are row-major with row vectors (v * M); uploading
        /// without transpose makes GLSL see M^T, so shaders use <c>uMvp * vec4(pos, 1)</c>.
        /// </summary>
        public void Set(string uniform, Matrix4 value) { GL.UniformMatrix4(Location(uniform), false, ref value); }
        public void Set(string uniform, Vector4 value) { GL.Uniform4(Location(uniform), value.X, value.Y, value.Z, value.W); }
        public void Set(string uniform, Vector3 value) { GL.Uniform3(Location(uniform), value.X, value.Y, value.Z); }
        public void Set(string uniform, Vector2 value) { GL.Uniform2(Location(uniform), value.X, value.Y); }
        public void Set(string uniform, float value) { GL.Uniform1(Location(uniform), value); }
        public void Set(string uniform, int value) { GL.Uniform1(Location(uniform), value); }
        public void Set(string uniform, Color value) { Set(uniform, value.ToVector4()); }

        public void Dispose()
        {
            if (Handle != 0)
            {
                GL.DeleteProgram(Handle);
                Handle = 0;
            }
        }
    }
}
