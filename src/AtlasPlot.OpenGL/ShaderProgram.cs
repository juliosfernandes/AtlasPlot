using System;
using System.Collections.Generic;
using System.Numerics;
using AtlasPlot.Plot3D;
using AtlasPlot.Plot3D.Rendering;
using Color = ScottPlot.Color;

namespace AtlasPlot.OpenGL
{
    /// <summary>Compiled and linked GLSL program with cached uniform locations.</summary>
    internal sealed class ShaderProgram : IDisposable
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
        /// <summary>
        /// Uploads a row-vector matrix in row-major order with transpose = false: GLSL reads it column-major, i.e.
        /// transposed, so <c>uMvp * v</c> in the shader equals <c>v * M</c> on the CPU.
        /// </summary>
        public void Set(string uniform, Matrix4x4 m)
        {
            matrixBuffer[0] = m.M11; matrixBuffer[1] = m.M12; matrixBuffer[2] = m.M13; matrixBuffer[3] = m.M14;
            matrixBuffer[4] = m.M21; matrixBuffer[5] = m.M22; matrixBuffer[6] = m.M23; matrixBuffer[7] = m.M24;
            matrixBuffer[8] = m.M31; matrixBuffer[9] = m.M32; matrixBuffer[10] = m.M33; matrixBuffer[11] = m.M34;
            matrixBuffer[12] = m.M41; matrixBuffer[13] = m.M42; matrixBuffer[14] = m.M43; matrixBuffer[15] = m.M44;
            GL.UniformMatrix4(Location(uniform), 1, false, matrixBuffer);
        }

        private readonly float[] matrixBuffer = new float[16];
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
