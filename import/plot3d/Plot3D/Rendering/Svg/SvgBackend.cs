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
                    XElement gradient = TriangleGradient(p, "g" + gradientId);
                    if (gradient != null)
                    {
                        root.Add(gradient);
                        root.Add(SmoothTriangle(p, "g" + gradientId));
                        gradientId++;
                        continue;
                    }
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
                    return polygon;

                case Primitive2DKind.Line:
                    return Stroke(new XElement(Svg + "line",
                        new XAttribute("x1", F(p.P0.X)), new XAttribute("y1", F(p.P0.Y)),
                        new XAttribute("x2", F(p.P1.X)), new XAttribute("y2", F(p.P1.Y)),
                        new XAttribute("stroke-linecap", "round")), p.Color, p.Size);

                case Primitive2DKind.Point:
                    return Marker(p);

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
        /// SVG has no three-color (Gouraud) fill, so each smooth triangle gets a linear gradient along the direction in
        /// which its color changes most (the gradient of the luminance, or of the most varying channel). The stops sit
        /// at the projections of the three vertices, so the result is exact whenever the color varies along a single
        /// direction inside the triangle, and a close approximation otherwise.
        /// </summary>
        private static XElement TriangleGradient(Primitive2D p, string id)
        {
            Pixel[] pts = { p.P0, p.P1, p.P2 };
            Vector4[] cols = { p.C0, p.C1, p.C2 };

            float gx, gy;
            if (!FieldGradient(pts, cols, c => 0.299f * c.X + 0.587f * c.Y + 0.114f * c.Z, out gx, out gy) || gx * gx + gy * gy < 1e-10f)
            {
                // luminance flat but hue changes: follow the channel with the strongest gradient
                float best = 0;
                Func<Vector4, float>[] channels = { c => c.X, c => c.Y, c => c.Z, c => c.W };
                foreach (var channel in channels)
                {
                    float cx, cy;
                    if (FieldGradient(pts, cols, channel, out cx, out cy) && cx * cx + cy * cy > best)
                    {
                        best = cx * cx + cy * cy; gx = cx; gy = cy;
                    }
                }
                if (best < 1e-10f) return null;
            }

            float len = (float)Math.Sqrt(gx * gx + gy * gy);
            float dx = gx / len, dy = gy / len;
            var t = new float[3];
            for (int i = 0; i < 3; i++) t[i] = pts[i].X * dx + pts[i].Y * dy;
            float tMin = t.Min(), tMax = t.Max();
            if (tMax - tMin < 1e-3f) return null;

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
            return gradient;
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

        private XElement SmoothTriangle(Primitive2D p, string gradientId)
        {
            string url = "url(#" + gradientId + ")";
            var polygon = new XElement(Svg + "polygon", new XAttribute("points", Points(p.P0, p.P1, p.P2)), new XAttribute("fill", url));
            if (HideSeams && p.Color.W >= 0.999f)
                polygon.Add(new XAttribute("stroke", url), new XAttribute("stroke-width", "0.5"), new XAttribute("stroke-linejoin", "round"));
            return polygon;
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
