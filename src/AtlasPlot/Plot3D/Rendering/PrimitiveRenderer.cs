using System.Collections.Generic;
using System.Numerics;
using Color = ScottPlot.Color;
using PixelSize = ScottPlot.PixelSize;
using LineStyle = ScottPlot.LineStyle;

namespace AtlasPlot.Plot3D.Rendering
{
    /// <summary>
    /// Immediate-mode helper for small per-frame geometry (axis lines, legend boxes). Build vertices with
    /// <see cref="Line"/>/<see cref="Quad"/>/<see cref="Rect"/>, then <see cref="DrawLines"/> or
    /// <see cref="DrawTriangles"/>, which send them to the frame's <see cref="IRenderBackend"/>.
    /// </summary>
    internal sealed class PrimitiveRenderer
    {
        private readonly List<float> buffer = new List<float>();
        private readonly MeshData scratch = new MeshData();

        /// <summary>Removes every vertex.</summary>
        public void Clear() { buffer.Clear(); }

        /// <summary>Number of vertices.</summary>
        public int VertexCount { get { return buffer.Count / 3; } }

        /// <summary>Adds a vertex.</summary>
        public void Vertex(double x, double y, double z)
        {
            buffer.Add((float)x); buffer.Add((float)y); buffer.Add((float)z);
        }

        /// <summary>Adds a segment.</summary>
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
        public static Matrix4x4 PixelProjection(PixelSize size)
        {
            return MathUtil.OrthographicOffCenter(0, size.Width, size.Height, 0, -1, 1);
        }

        /// <summary>Returns the vertices built so far and clears the buffer.</summary>
        public float[] TakeVertices()
        {
            float[] v = buffer.ToArray();
            buffer.Clear();
            return v;
        }

        /// <summary>Draws the vertices as segments (pairs) with <paramref name="style"/>.</summary>
        public void DrawLines(RenderPack rp, Matrix4x4 toClip, LineStyle style, DepthMode depth = DepthMode.Normal)
        {
            if (style == null || !style.CanBeRendered) { Clear(); return; }
            Draw(rp, PrimitiveKind.Lines, toClip, new DrawStyle { Color = style.Color, LineWidth = style.Width, Depth = depth });
        }

        /// <summary>Draws the vertices as triangles of <paramref name="color"/>; <paramref name="pushBack"/> draws them slightly behind lines at the same depth.</summary>
        public void DrawTriangles(RenderPack rp, Matrix4x4 toClip, Color color, DepthMode depth = DepthMode.Normal, bool pushBack = false)
        {
            Draw(rp, PrimitiveKind.Triangles, toClip, new DrawStyle { Color = color, Depth = depth, PushBack = pushBack });
        }

        private void Draw(RenderPack rp, PrimitiveKind kind, Matrix4x4 toClip, DrawStyle style)
        {
            if (buffer.Count == 0) return;
            scratch.Set(TakeVertices());
            rp.Graphics.Draw(scratch, kind, toClip, style);
        }
    }
}
