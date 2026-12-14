using System;
using System.Linq;
using System.Numerics;
using Colors = ScottPlot.Colors;
using Pixel = ScottPlot.Pixel;

namespace AtlasPlot.Plot3D.Rendering.Software
{
    /// <summary>
    /// A screen triangle filled with a linear gradient (or a flat color), the unit vector formats such as SVG and PDF
    /// can draw. Produced by <see cref="LinearGradientTessellator"/>.
    /// </summary>
    internal struct GradientPiece
    {
        /// <summary>The triangle's corners, in pixels.</summary>
        public Pixel P0, P1, P2;

        /// <summary>False: fill with <see cref="Average"/>.</summary>
        public bool IsGradient;

        /// <summary>Gradient axis in pixels; <see cref="Offsets"/> are fractions along it.</summary>
        public Pixel Start, End;

        /// <summary>Stops sorted by offset (one per vertex).</summary>
        public float[] Offsets;
        /// <summary>The color at each corner.</summary>
        public Vector4[] Colors;

        /// <summary>The average of the corner colors.</summary>
        public Vector4 Average;
    }

    /// <summary>
    /// Converts a Gouraud triangle (one color per vertex) into linear-gradient triangles. A linear gradient is exact
    /// when all channels change along one screen direction; otherwise the triangle is subdivided until the error of
    /// that approximation is small, the pieces are small, or the depth limit is reached.
    /// </summary>
    internal static class LinearGradientTessellator
    {
        /// <summary>Splits a smooth triangle into pieces each drawable with a linear gradient, within <paramref name="maxError"/>, and passes them to <paramref name="emit"/>.</summary>
        public static void Tessellate(Pixel[] pts, Vector4[] cols, float maxError, int maxDepth, float minSizePx, Action<GradientPiece> emit)
        {
            Tessellate(pts, cols, maxError, maxDepth, minSizePx, emit, 0);
        }

        private static void Tessellate(Pixel[] pts, Vector4[] cols, float maxError, int maxDepth, float minSizePx, Action<GradientPiece> emit, int depth)
        {
            float dx, dy, error;
            bool hasDirection = GradientDirection(pts, cols, out dx, out dy, out error);

            float diameter = Math.Max(pts[0].DistanceFrom(pts[1]), Math.Max(pts[1].DistanceFrom(pts[2]), pts[2].DistanceFrom(pts[0])));
            if (hasDirection && error > maxError && depth < maxDepth && diameter > minSizePx)
            {
                Pixel m01 = Mid(pts[0], pts[1]), m12 = Mid(pts[1], pts[2]), m20 = Mid(pts[2], pts[0]);
                Vector4 c01 = (cols[0] + cols[1]) / 2f, c12 = (cols[1] + cols[2]) / 2f, c20 = (cols[2] + cols[0]) / 2f;
                Tessellate(new[] { pts[0], m01, m20 }, new[] { cols[0], c01, c20 }, maxError, maxDepth, minSizePx, emit, depth + 1);
                Tessellate(new[] { m01, pts[1], m12 }, new[] { c01, cols[1], c12 }, maxError, maxDepth, minSizePx, emit, depth + 1);
                Tessellate(new[] { m20, m12, pts[2] }, new[] { c20, c12, cols[2] }, maxError, maxDepth, minSizePx, emit, depth + 1);
                Tessellate(new[] { m01, m12, m20 }, new[] { c01, c12, c20 }, maxError, maxDepth, minSizePx, emit, depth + 1);
                return;
            }

            var piece = new GradientPiece
            {
                P0 = pts[0], P1 = pts[1], P2 = pts[2],
                Average = (cols[0] + cols[1] + cols[2]) / 3f,
            };

            if (hasDirection)
            {
                var t = new float[3];
                for (int i = 0; i < 3; i++) t[i] = pts[i].X * dx + pts[i].Y * dy;
                float tMin = t.Min(), tMax = t.Max();
                if (tMax - tMin > 1e-3f)
                {
                    int[] order = new[] { 0, 1, 2 }.OrderBy(i => t[i]).ToArray();
                    piece.IsGradient = true;
                    piece.Start = new Pixel(dx * tMin, dy * tMin);
                    piece.End = new Pixel(dx * tMax, dy * tMax);
                    piece.Offsets = order.Select(i => (t[i] - tMin) / (tMax - tMin)).ToArray();
                    piece.Colors = order.Select(i => cols[i]).ToArray();
                }
            }
            emit(piece);
        }

        private static Pixel Mid(Pixel a, Pixel b) { return new Pixel((a.X + b.X) / 2, (a.Y + b.Y) / 2); }

        /// <summary>
        /// Direction of strongest color change (luminance gradient, or the most varying channel) and the largest color
        /// error, over the triangle, of approximating every channel as varying only along that direction.
        /// </summary>
        private static bool GradientDirection(Pixel[] pts, Vector4[] cols, out float dx, out float dy, out float error)
        {
            dx = dy = error = 0;
            Func<Vector4, float>[] channels = { c => c.X, c => c.Y, c => c.Z, c => c.W };
            var gradients = new float[4, 2];
            float bestMagnitude = 0;
            for (int k = 0; k < 4; k++)
            {
                float gx, gy;
                if (!FieldGradient(pts, cols, channels[k], out gx, out gy)) return false;
                gradients[k, 0] = gx; gradients[k, 1] = gy;
                float m = gx * gx + gy * gy;
                if (m > bestMagnitude) { bestMagnitude = m; dx = gx; dy = gy; }
            }

            float lx, ly;
            if (FieldGradient(pts, cols, c => 0.299f * c.X + 0.587f * c.Y + 0.114f * c.Z, out lx, out ly) && lx * lx + ly * ly > 1e-10f)
            {
                dx = lx; dy = ly;
            }
            if (dx * dx + dy * dy < 1e-12f) return false;

            float len = (float)Math.Sqrt(dx * dx + dy * dy);
            dx /= len; dy /= len;

            float diameter = Math.Max(pts[0].DistanceFrom(pts[1]), Math.Max(pts[1].DistanceFrom(pts[2]), pts[2].DistanceFrom(pts[0])));
            for (int k = 0; k < 4; k++)
            {
                float along = gradients[k, 0] * dx + gradients[k, 1] * dy;
                float px = gradients[k, 0] - along * dx, py = gradients[k, 1] - along * dy;
                error = Math.Max(error, (float)Math.Sqrt(px * px + py * py) * diameter);
            }
            return true;
        }

        /// <summary>Gradient (a, b) of the affine function through the three (pixel, value) pairs.</summary>
        private static bool FieldGradient(Pixel[] p, Vector4[] c, Func<Vector4, float> value, out float a, out float b)
        {
            float x1 = p[1].X - p[0].X, y1 = p[1].Y - p[0].Y, x2 = p[2].X - p[0].X, y2 = p[2].Y - p[0].Y;
            float v1 = value(c[1]) - value(c[0]), v2 = value(c[2]) - value(c[0]);
            float det = x1 * y2 - x2 * y1;
            a = b = 0;
            if (Math.Abs(det) < 1e-9f) return false;
            a = (v1 * y2 - v2 * y1) / det;
            b = (x1 * v2 - x2 * v1) / det;
            return true;
        }
    }
}
