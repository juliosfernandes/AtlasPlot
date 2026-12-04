using System;
using System.Collections.Generic;
using OpenTK;
using OpenTK.Graphics.OpenGL4;

namespace Plot3D.Rendering
{
    /// <summary>
    /// Immediate-mode helper for small, per-frame geometry (axis lines, grids, panes, legend boxes).
    /// Build vertices with <see cref="Line"/>/<see cref="Quad"/>, then <see cref="DrawLines"/> or
    /// <see cref="DrawTriangles"/>. Shares one dynamic buffer owned by the <see cref="RenderManager"/>.
    /// </summary>
    public sealed class PrimitiveRenderer : IDisposable
    {
        private readonly GpuMesh mesh = new GpuMesh(3);
        private readonly List<float> buffer = new List<float>();

        public void Clear() { buffer.Clear(); }

        public int VertexCount { get { return buffer.Count / 3; } }

        public void Vertex(double x, double y, double z)
        {
            buffer.Add((float)x); buffer.Add((float)y); buffer.Add((float)z);
        }

        public void Line(double x0, double y0, double z0, double x1, double y1, double z1)
        {
            Vertex(x0, y0, z0); Vertex(x1, y1, z1);
        }

        /// <summary>Two triangles a-b-c, a-c-d.</summary>
        public void Quad(double ax, double ay, double az, double bx, double by, double bz,
                         double cx, double cy, double cz, double dx, double dy, double dz)
        {
            Vertex(ax, ay, az); Vertex(bx, by, bz); Vertex(cx, cy, cz);
            Vertex(ax, ay, az); Vertex(cx, cy, cz); Vertex(dx, dy, dz);
        }

        /// <summary>Axis-aligned rectangle in pixel coordinates (use with <see cref="PixelProjection"/>).</summary>
        public void Rect(float left, float top, float right, float bottom)
        {
            Quad(left, top, 0, right, top, 0, right, bottom, 0, left, bottom, 0);
        }

        /// <summary>Matrix that maps pixel coordinates (origin top-left) to clip space.</summary>
        public static Matrix4 PixelProjection(PixelSize size)
        {
            return Matrix4.CreateOrthographicOffCenter(0, size.Width, size.Height, 0, -1, 1);
        }

        /// <summary>Returns the vertices built so far and clears the buffer (e.g. to store them in a <see cref="CachedMesh"/>).</summary>
        public float[] TakeVertices()
        {
            float[] v = buffer.ToArray();
            buffer.Clear();
            return v;
        }

        public void DrawLines(RenderPack rp, Matrix4 mvp, LineStyle style)
        {
            if (style == null || !style.CanBeRendered) { Clear(); return; }
            GL.LineWidth(style.Width);
            Draw(rp, mvp, style.Color, PrimitiveType.Lines);
            GL.LineWidth(1f);
        }

        public void DrawTriangles(RenderPack rp, Matrix4 mvp, Color color)
        {
            Draw(rp, mvp, color, PrimitiveType.Triangles);
        }

        private void Draw(RenderPack rp, Matrix4 mvp, Color color, PrimitiveType primitive)
        {
            if (buffer.Count == 0) return;
            mesh.SetVertices(buffer.ToArray());
            buffer.Clear();

            var shader = rp.Shaders.UniformColor;
            shader.Use();
            shader.Set("uMvp", mvp);
            shader.Set("uColor", color);
            mesh.Draw(primitive);
        }

        public void Dispose() { mesh.Dispose(); }
    }
}
