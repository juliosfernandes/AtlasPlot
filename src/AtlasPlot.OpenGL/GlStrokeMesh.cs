using System;
using System.Collections.Generic;
using AtlasPlot.Plot3D;
using AtlasPlot.Plot3D.Rendering;

namespace AtlasPlot.OpenGL
{
    /// <summary>
    /// Lines and markers as screen-space quads (no glLineWidth, no point sprites, no geometry shader, so the same
    /// approach works on OpenGL core, GLES and WebGL2). Each segment becomes 4 vertices that carry both end points;
    /// the vertex shader moves them sideways by half the width in pixels. Each point becomes 4 vertices around its
    /// center. The buffers stay in data units: pan, rotation and zoom only change uniforms.
    /// <para>Attributes: 0 = own position, 1 = color, 3 = other end of the segment, 4 = corner (x: end 0/1 or
    /// -1/+1 for points, y: side -1/+1).</para>
    /// </summary>
    internal sealed class GlStrokeMesh : IDisposable
    {
        private const int Stride = 12; // own(3) color(4) other(3) corner(2)
        private int vao, vbo, ebo;

        public int UploadedVersion { get; private set; } = -1;
        public int IndexCount { get; private set; }
        public bool HasColors { get; private set; }
        public long LastUsedFrame { get; set; }

        public void Upload(MeshData mesh, PrimitiveKind kind)
        {
            var data = new List<float>();
            var indices = new List<uint>();
            HasColors = mesh.HasColors;
            int count = mesh.ElementCount;
            if (kind == PrimitiveKind.Points)
            {
                for (int e = 0; e < count; e++)
                {
                    int v = mesh.GetIndex(e);
                    uint first = (uint)(data.Count / Stride);
                    Corner(data, mesh, v, v, -1, -1);
                    Corner(data, mesh, v, v, 1, -1);
                    Corner(data, mesh, v, v, -1, 1);
                    Corner(data, mesh, v, v, 1, 1);
                    Quad(indices, first);
                }
            }
            else
            {
                bool strip = kind == PrimitiveKind.LineStrip;
                for (int e = strip ? 1 : 0; strip ? e < count : e + 1 < count; e += strip ? 1 : 2)
                {
                    int a = mesh.GetIndex(strip ? e - 1 : e), b = mesh.GetIndex(strip ? e : e + 1);
                    uint first = (uint)(data.Count / Stride);
                    Corner(data, mesh, a, b, 0, -1);
                    Corner(data, mesh, a, b, 0, 1);
                    Corner(data, mesh, b, a, 1, -1);
                    Corner(data, mesh, b, a, 1, 1);
                    Quad(indices, first);
                }
            }

            if (vao == 0) { vao = GL.GenVertexArray(); vbo = GL.GenBuffer(); ebo = GL.GenBuffer(); }
            GL.BindVertexArray(vao);
            GL.BindBuffer(BufferTarget.ArrayBuffer, vbo);
            float[] values = data.ToArray();
            GL.BufferData(BufferTarget.ArrayBuffer, new IntPtr(values.Length * sizeof(float)), values, BufferUsageHint.StaticDraw);
            Attribute(0, 3, 0);
            Attribute(1, 4, 3);
            Attribute(3, 3, 7);
            Attribute(4, 2, 10);
            GL.BindBuffer(BufferTarget.ElementArrayBuffer, ebo);
            uint[] idx = indices.ToArray();
            GL.BufferData(BufferTarget.ElementArrayBuffer, new IntPtr(idx.Length * sizeof(uint)), idx, BufferUsageHint.StaticDraw);
            GL.BindVertexArray(0);
            GL.BindBuffer(BufferTarget.ArrayBuffer, 0);
            IndexCount = idx.Length;
            UploadedVersion = mesh.Version;
        }

        private static void Corner(List<float> data, MeshData mesh, int own, int other, float cx, float cy)
        {
            float[] p = mesh.Positions;
            data.Add(p[own * 3]); data.Add(p[own * 3 + 1]); data.Add(p[own * 3 + 2]);
            if (mesh.HasColors)
            {
                float[] c = mesh.Colors;
                data.Add(c[own * 4]); data.Add(c[own * 4 + 1]); data.Add(c[own * 4 + 2]); data.Add(c[own * 4 + 3]);
            }
            else { data.Add(1); data.Add(1); data.Add(1); data.Add(1); }
            data.Add(p[other * 3]); data.Add(p[other * 3 + 1]); data.Add(p[other * 3 + 2]);
            data.Add(cx); data.Add(cy);
        }

        private static void Quad(List<uint> indices, uint first)
        {
            indices.Add(first); indices.Add(first + 1); indices.Add(first + 2);
            indices.Add(first + 1); indices.Add(first + 3); indices.Add(first + 2);
        }

        private static void Attribute(int location, int size, int offset)
        {
            GL.EnableVertexAttribArray(location);
            GL.VertexAttribPointer(location, size, VertexAttribPointerType.Float, false, Stride * sizeof(float), new IntPtr(offset * sizeof(float)));
        }

        public void Draw()
        {
            if (vao == 0 || IndexCount == 0) return;
            GL.BindVertexArray(vao);
            GL.DrawElements(PrimitiveType.Triangles, IndexCount, DrawElementsType.UnsignedInt, IntPtr.Zero);
            GL.BindVertexArray(0);
        }

        public void Dispose()
        {
            if (ebo != 0) { GL.DeleteBuffer(ebo); ebo = 0; }
            if (vbo != 0) { GL.DeleteBuffer(vbo); vbo = 0; }
            if (vao != 0) { GL.DeleteVertexArray(vao); vao = 0; }
            UploadedVersion = -1;
        }
    }
}
