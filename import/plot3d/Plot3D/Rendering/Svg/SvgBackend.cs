using System;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Xml.Linq;
using OpenTK;
using Plot3D.Rendering.Software;

namespace Plot3D.Rendering.Svg
{
    /// <summary>
    /// Vector export backend with no external dependencies. Geometry is projected and depth-sorted on the
    /// CPU (painter's algorithm, triangle by triangle, so transparency blends correctly), then written with
    /// LINQ to XML as SVG polygons, lines, markers and text. Usage: <c>plot.SaveSvg("plot.svg", 1200, 800)</c>.
    /// </summary>
    public sealed class SvgBackend : SoftwareBackendBase
    {
        private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";

        public override string Name { get { return "SVG"; } }

        public string FontFamily { get; set; } = "Segoe UI, Helvetica, Arial, sans-serif";

        /// <summary>
        /// Strokes opaque triangles with their own fill so anti-aliasing does not leave hairline seams between
        /// neighbors (translucent triangles are not stroked, to avoid double blending).
        /// </summary>
        public bool HideSeams { get; set; } = true;

        /// <summary>Width (pixels) of the seam-hiding stroke drawn around opaque smooth triangles.</summary>
        public float SeamStrokeWidth { get; set; } = 1.2f;

        /// <summary>
        /// Largest color error (0..1 per channel) accepted when a smooth triangle is drawn with a single linear gradient.
        /// Triangles whose colors vary in more than one direction (e.g. red/green/blue corners) are subdivided until
        /// the error is below this value.
        /// </summary>
        public float MaxGradientError { get; set; } = 4f / 255f;

        /// <summary>Maximum subdivision depth for smooth triangles (each level splits a triangle into four).</summary>
        public int MaxSubdivisionDepth { get; set; } = 4;

        /// <summary>Triangles smaller than this (diameter, screen pixels) are never subdivided: errors there are invisible.</summary>
        public float MinSubdivisionSizePx { get; set; } = 16f;

        public XDocument GetSvgDocument()
        {
            int w = CanvasSize.Width, h = CanvasSize.Height;
            var root = new XElement(Svg + "svg",
                new XAttribute("width", w),
                new XAttribute("height", h),
                new XAttribute("viewBox", "0 0 " + w + " " + h));

            if (Background.A > 0)
            {
                Vector4 bg = Background.ToVector4();
                root.Add(Fill(new XElement(Svg + "rect", new XAttribute("width", "100%"), new XAttribute("height", "100%")), bg));
            }

            int gradientId = 0;
            foreach (Primitive2D p in GetSortedPrimitives())
            {
                if (p.Kind == Primitive2DKind.Triangle && p.Smooth)
                {
                    EmitSmoothTriangle(root, new[] { p.P0, p.P1, p.P2 }, new[] { p.C0, p.C1, p.C2 }, p.Color.W >= 0.999f, ref gradientId, 0);
                    continue;
                }

                XElement e = ToElement(p);
                if (e != null) root.Add(e);
            }

            return new XDocument(root);
        }

        public string GetSvgXml()
        {
            return GetSvgDocument().ToString();
        }

        public void Save(string path)
        {
            System.IO.File.WriteAllText(path, GetSvgXml(), new UTF8Encoding(false));
        }

        private XElement ToElement(Primitive2D p)
        {
            switch (p.Kind)
            {
                case Primitive2DKind.Triangle:
                    var polygon = Fill(new XElement(Svg + "polygon", new XAttribute("points", Points(p.P0, p.P1, p.P2))), p.Color);
                    if (HideSeams && p.Color.W >= 0.999f)
                        polygon.Add(new XAttribute("stroke", Hex(p.Color)), new XAttribute("stroke-width", "0.5"), new XAttribute("stroke-linejoin", "round"));
                    else if (HideSeams)
                        polygon.Add(CrispEdges());
                    return polygon;

                case Primitive2DKind.Line:
                    return Stroke(new XElement(Svg + "line",
                        new XAttribute("x1", F(p.P0.X)), new XAttribute("y1", F(p.P0.Y)),
                        new XAttribute("x2", F(p.P1.X)), new XAttribute("y2", F(p.P1.Y)),
                        new XAttribute("stroke-linecap", "round")), p.Color, p.Size);

                case Primitive2DKind.Point:
                    return Marker(p);

                case Primitive2DKind.Text when p.InFrame:
                    {
                        // glyphs at a reference size, mapped by the frame's affine matrix
                        const float reference = 64f;
                        TextFrame f = p.Frame;
                        string matrix = string.Format(CultureInfo.InvariantCulture, "matrix({0} {1} {2} {3} {4} {5})",
                            (f.EmRight.X / reference).ToString("0.#####", CultureInfo.InvariantCulture),
                            (f.EmRight.Y / reference).ToString("0.#####", CultureInfo.InvariantCulture),
                            (f.EmDown.X / reference).ToString("0.#####", CultureInfo.InvariantCulture),
                            (f.EmDown.Y / reference).ToString("0.#####", CultureInfo.InvariantCulture),
                            F(f.Origin.X), F(f.Origin.Y));
                        return Fill(new XElement(Svg + "text",
                            new XAttribute("transform", matrix),
                            new XAttribute("font-family", FontFamily),
                            new XAttribute("font-size", F(reference)),
                            new XAttribute("text-anchor", Anchor(p.Alignment)),
                            new XAttribute("dominant-baseline", Baseline(p.Alignment)),
                            p.Text), p.Color);
                    }

                case Primitive2DKind.Text:
                    return Fill(new XElement(Svg + "text",
                        new XAttribute("x", F(p.P0.X)), new XAttribute("y", F(p.P0.Y)),
                        new XAttribute("font-family", FontFamily),
                        new XAttribute("font-size", F(p.FontSize)),
                        new XAttribute("text-anchor", Anchor(p.Alignment)),
                        new XAttribute("dominant-baseline", Baseline(p.Alignment)),
                        p.Text), p.Color);
            }
            return null;
        }

        /// <summary>
        /// SVG has no three-color (Gouraud) fill. A triangle is drawn with one linear gradient along the direction in
        /// which its color changes most; that is exact when every channel varies along the same direction. Otherwise
        /// (e.g. red/green/blue corners) it is split into four with interpolated colors, recursively, until the error of
        /// the one-direction approximation is below <see cref="MaxGradientError"/>.
        /// </summary>
        private void EmitSmoothTriangle(XElement root, Pixel[] pts, Vector4[] cols, bool opaque, ref int gradientId, int depth)
        {
            float dx, dy, error;
            bool hasDirection = GradientDirection(pts, cols, out dx, out dy, out error);

            float diameter = Math.Max(pts[0].DistanceTo(pts[1]), Math.Max(pts[1].DistanceTo(pts[2]), pts[2].DistanceTo(pts[0])));
            if (hasDirection && error > MaxGradientError && depth < MaxSubdivisionDepth && diameter > MinSubdivisionSizePx)
            {
                Pixel m01 = Mid(pts[0], pts[1]), m12 = Mid(pts[1], pts[2]), m20 = Mid(pts[2], pts[0]);
                Vector4 c01 = (cols[0] + cols[1]) / 2f, c12 = (cols[1] + cols[2]) / 2f, c20 = (cols[2] + cols[0]) / 2f;
                EmitSmoothTriangle(root, new[] { pts[0], m01, m20 }, new[] { cols[0], c01, c20 }, opaque, ref gradientId, depth + 1);
                EmitSmoothTriangle(root, new[] { m01, pts[1], m12 }, new[] { c01, cols[1], c12 }, opaque, ref gradientId, depth + 1);
                EmitSmoothTriangle(root, new[] { m20, m12, pts[2] }, new[] { c20, c12, cols[2] }, opaque, ref gradientId, depth + 1);
                EmitSmoothTriangle(root, new[] { m01, m12, m20 }, new[] { c01, c12, c20 }, opaque, ref gradientId, depth + 1);
                return;
            }

            string fill;
            float[] t = new float[3];
            float tMin = 0, tMax = 0;
            if (hasDirection)
            {
                for (int i = 0; i < 3; i++) t[i] = pts[i].X * dx + pts[i].Y * dy;
                tMin = t.Min(); tMax = t.Max();
            }

            if (hasDirection && tMax - tMin > 1e-3f)
            {
                string id = "g" + gradientId++;
                var gradient = new XElement(Svg + "linearGradient",
                    new XAttribute("id", id),
                    new XAttribute("gradientUnits", "userSpaceOnUse"),
                    new XAttribute("x1", F(dx * tMin)), new XAttribute("y1", F(dy * tMin)),
                    new XAttribute("x2", F(dx * tMax)), new XAttribute("y2", F(dy * tMax)));
                foreach (int i in new[] { 0, 1, 2 }.OrderBy(i => t[i]))
                {
                    var stop = new XElement(Svg + "stop",
                        new XAttribute("offset", ((t[i] - tMin) / (tMax - tMin)).ToString("0.###", CultureInfo.InvariantCulture)),
                        new XAttribute("stop-color", Hex(cols[i])));
                    if (cols[i].W < 0.999f) stop.Add(new XAttribute("stop-opacity", Alpha(cols[i].W)));
                    gradient.Add(stop);
                }
                root.Add(gradient);
                fill = "url(#" + id + ")";
            }
            else
            {
                fill = null; // flat
            }

            Vector4 average = (cols[0] + cols[1] + cols[2]) / 3f;
            var polygon = new XElement(Svg + "polygon", new XAttribute("points", Points(pts)));
            if (fill != null) polygon.Add(new XAttribute("fill", fill));
            else Fill(polygon, average);
            if (HideSeams && opaque)
                polygon.Add(new XAttribute("stroke", fill ?? Hex(average)), new XAttribute("stroke-width", F(SeamStrokeWidth)), new XAttribute("stroke-linejoin", "round"));
            else if (HideSeams)
                polygon.Add(CrispEdges());
            root.Add(polygon);
        }

        /// <summary>
        /// Translucent triangles can't hide seams with a stroke (the overlap would double the opacity). Without
        /// antialiasing, triangles sharing an edge cover each pixel exactly once, so no lighter seams appear.
        /// </summary>
        private static XAttribute CrispEdges() { return new XAttribute("shape-rendering", "crispEdges"); }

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

            float diameter = Math.Max(pts[0].DistanceTo(pts[1]), Math.Max(pts[1].DistanceTo(pts[2]), pts[2].DistanceTo(pts[0])));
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

        /// <summary>Markers are sized in screen pixels (p.Size is the diameter), never in data units.</summary>
        private XElement Marker(Primitive2D p)
        {
            float cx = p.P0.X, cy = p.P0.Y, size = p.Size;
            bool open = MarkerStyle.IsOpen(p.Shape);

            if (MarkerGeometry.IsCircle(p.Shape))
            {
                float r = open ? (size - p.StrokeWidth) / 2 : size / 2;
                var circle = new XElement(Svg + "circle", new XAttribute("cx", F(cx)), new XAttribute("cy", F(cy)), new XAttribute("r", F(Math.Max(r, 0.1f))));
                return open ? NoFill(Stroke(circle, p.Color, p.StrokeWidth)) : Fill(circle, p.Color);
            }

            if (MarkerGeometry.IsSegments(p.Shape))
            {
                Pixel[] s = MarkerGeometry.Segments(p.Shape, cx, cy, size);
                string d = string.Format(CultureInfo.InvariantCulture, "M{0},{1}L{2},{3}M{4},{5}L{6},{7}",
                    F(s[0].X), F(s[0].Y), F(s[1].X), F(s[1].Y), F(s[2].X), F(s[2].Y), F(s[3].X), F(s[3].Y));
                return NoFill(Stroke(new XElement(Svg + "path", new XAttribute("d", d)), p.Color, p.StrokeWidth));
            }

            // inset open shapes by half the stroke so the outer edge matches the marker size
            Pixel[] poly = MarkerGeometry.Polygon(p.Shape, cx, cy, open ? size - p.StrokeWidth : size);
            if (poly.Length == 0) return null;
            var shape = new XElement(Svg + "polygon", new XAttribute("points", Points(poly)));
            return open ? NoFill(Stroke(shape, p.Color, p.StrokeWidth)) : Fill(shape, p.Color);
        }

        private static XElement Fill(XElement e, Vector4 color)
        {
            e.Add(new XAttribute("fill", Hex(color)));
            if (color.W < 0.999f) e.Add(new XAttribute("fill-opacity", Alpha(color.W)));
            return e;
        }

        private static XElement NoFill(XElement e)
        {
            e.Add(new XAttribute("fill", "none"));
            return e;
        }

        private static XElement Stroke(XElement e, Vector4 color, float width)
        {
            e.Add(new XAttribute("stroke", Hex(color)), new XAttribute("stroke-width", F(width)));
            if (color.W < 0.999f) e.Add(new XAttribute("stroke-opacity", Alpha(color.W)));
            return e;
        }

        private static string Points(params Pixel[] points)
        {
            return string.Join(" ", points.Select(p => F(p.X) + "," + F(p.Y)));
        }

        private static string F(float v) { return v.ToString("0.##", CultureInfo.InvariantCulture); }

        private static string Alpha(float a) { return MathUtil.Clamp(a, 0f, 1f).ToString("0.###", CultureInfo.InvariantCulture); }

        private static string Hex(Vector4 c)
        {
            return string.Format("#{0:X2}{1:X2}{2:X2}", ToByte(c.X), ToByte(c.Y), ToByte(c.Z));
        }

        private static int ToByte(float v) { return (int)Math.Round(MathUtil.Clamp(v, 0f, 1f) * 255); }

        private static string Anchor(Alignment a)
        {
            switch (a)
            {
                case Alignment.UpperLeft: case Alignment.MiddleLeft: case Alignment.LowerLeft: return "start";
                case Alignment.UpperRight: case Alignment.MiddleRight: case Alignment.LowerRight: return "end";
                default: return "middle";
            }
        }

        private static string Baseline(Alignment a)
        {
            switch (a)
            {
                case Alignment.UpperLeft: case Alignment.UpperCenter: case Alignment.UpperRight: return "hanging";
                case Alignment.LowerLeft: case Alignment.LowerCenter: case Alignment.LowerRight: return "text-after-edge";
                default: return "central";
            }
        }
    }
}
