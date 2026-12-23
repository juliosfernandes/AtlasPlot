using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Color = ScottPlot.Color;
using Coordinates = ScottPlot.Coordinates;

namespace AtlasPlot.Shapes
{
    /// <summary>Shapes to and from JSON: geometry, style and text, and what a
    /// shape of the application's own writes (<see cref="Shape2D.WriteData"/>); not the events, the name of the layer or
    /// <see cref="Shape2D.Tag"/>. A kind that is neither the library's nor registered in <see cref="ShapeRegistry"/> is left out when read.</summary>
    public static class ShapeJson
    {
        /// <summary>The shapes as a JSON array.</summary>
        public static string Write(IEnumerable<Shape2D> shapes)
        {
            var sb = new StringBuilder("[");
            bool first = true;
            foreach (Shape2D s in shapes)
            {
                if (!first) sb.Append(',');
                first = false;
                WriteObject(sb, ToDictionary(s));
            }
            return sb.Append(']').ToString();
        }

        /// <summary>The shapes of a JSON array written by <see cref="Write"/>.</summary>
        public static List<Shape2D> Read(string json)
        {
            var reader = new Reader(json ?? "[]");
            var list = reader.Value() as List<object>;
            if (list == null) throw new FormatException("a JSON array of shapes was expected");
            return list.OfType<Dictionary<string, object>>().Select(FromDictionary).Where(s => s != null).ToList();
        }

        /// <summary>A copy of <paramref name="shape"/> (not in any layer).</summary>
        public static Shape2D Clone(Shape2D shape)
        {
            Shape2D copy = shape.CreateNew();
            Fill(copy, ToDictionary(shape));
            return copy;
        }

        /// <summary>A new shape of the kind <paramref name="kind"/> (<see cref="Shape2D.Kind"/>), one registered in <see cref="ShapeRegistry"/> too, or null.</summary>
        public static Shape2D Create(string kind) { return ShapeRegistry.Create(kind); }

        internal static Shape2D CreateBuiltIn(string kind)
        {
            switch (kind)
            {
                case "Rectangle": return new RectangleShape();
                case "Ellipse": return new EllipseShape();
                case "Diamond": return new DiamondShape();
                case "TextBox": return new TextBoxShape();
                case "Line": return new LineShape();
                case "Elbow": return new ElbowLineShape();
                case "Path": return new PathShape();
                case "Triangle": return new TriangleShape();
                case "Parallelogram": return new ParallelogramShape();
                case "Trapezoid": return new TrapezoidShape();
                case "Polygon": return new RegularPolygonShape();
                case "Star": return new StarShape();
                case "Arc": return new ArcShape();
                case "Pie": return new PieShape();
                case "BlockArrow": return new BlockArrowShape();
                case "Callout": return new CalloutShape();
                case "Image": return new ImageShape();
                case "Icon": return new IconShape();
                default: return null;
            }
        }

        private static Dictionary<string, object> ToDictionary(Shape2D s)
        {
            var d = new Dictionary<string, object>
            {
                ["kind"] = s.Kind,
                ["units"] = s.Units.ToString(),
                ["x"] = s.Center.X, ["y"] = s.Center.Y, ["width"] = s.Width, ["height"] = s.Height,
                ["rotation"] = s.Rotation, ["flipH"] = s.FlipH, ["flipV"] = s.FlipV,
                ["adjustments"] = s.Adjustments.Cast<object>().ToList(),
                ["text"] = s.Text, ["textAlignment"] = s.TextAlignment.ToString(), ["textPadding"] = (double)s.TextPadding,
                ["fill"] = s.FillStyle.IsVisible ? (object)s.FillStyle.Color.ToHex() : null,
                ["line"] = s.LineStyle.IsVisible ? (object)s.LineStyle.Color.ToHex() : null,
                ["lineWidth"] = (double)s.LineStyle.Width, ["linePattern"] = s.LineStyle.Pattern.Name,
                ["fontName"] = s.LabelStyle.FontName, ["fontSize"] = (double)s.LabelStyle.FontSize,
                ["fontColor"] = s.LabelStyle.ForeColor.ToHex(), ["bold"] = s.LabelStyle.Bold,
                ["locked"] = s.IsLocked, ["visible"] = s.IsVisible, ["name"] = s.Name,
            };
            var rect = s as RectangleShape;
            if (rect != null) d["rounded"] = rect.IsRounded;
            var box = s as TextBoxShape;
            if (box != null) d["autoHeight"] = box.AutoHeight;
            var arrow = s as BlockArrowShape;
            if (arrow != null) d["headOf"] = arrow.HeadOfHeight ? "height" : "width";
            var triangle = s as TriangleShape;
            if (triangle != null) d["right"] = triangle.IsRight;
            var polygon = s as RegularPolygonShape;
            if (polygon != null) d["sides"] = (double)polygon.Sides;
            var star = s as StarShape;
            if (star != null) d["points"] = (double)star.Points;
            var image = s as ImageShape;
            if (image != null)
            {
                d["lockAspect"] = image.LockAspect;
                if (image.Image != null)
                    using (SkiaSharp.SKData bytes = image.Image.Encode(SkiaSharp.SKEncodedImageFormat.Png, 100))
                        d["image"] = Convert.ToBase64String(bytes.ToArray());
            }
            var icon = s as IconShape;
            if (icon != null && icon.Icon != null)
            {
                d["color"] = icon.Color.ToHex();
                d["monochrome"] = icon.Icon.Monochrome;
                var svg = icon.Icon as Icons.SvgIcon;
                if (svg != null) d["svg"] = svg.Svg;
                else
                    // an image or a drawing is kept as a picture of it
                    using (SkiaSharp.SKImage picture = Rasterize(icon.Icon))
                    using (SkiaSharp.SKData bytes = picture.Encode(SkiaSharp.SKEncodedImageFormat.Png, 100))
                        d["icon"] = Convert.ToBase64String(bytes.ToArray());
            }
            var path = s as PathShape;
            if (path != null)
            {
                d["closed"] = path.IsClosed;
                d["nodes"] = path.Nodes.Select(n => (object)new List<object> { n.X, n.Y, n.InX, n.InY, n.OutX, n.OutY, n.Type.ToString() }).ToList();
            }
            var line = s as LineShape;
            if (line != null)
            {
                d["x1"] = line.Start.X; d["y1"] = line.Start.Y; d["x2"] = line.End.X; d["y2"] = line.End.Y;
                d["startCap"] = line.StartCap.ToString(); d["endCap"] = line.EndCap.ToString();
            }
            ShapeData data = s.OwnData();
            if (data != null) d["data"] = data.ForJson();
            return d;
        }

        private static Shape2D FromDictionary(Dictionary<string, object> d)
        {
            Shape2D s = Create(Str(d, "kind"));
            if (s == null) return null;
            Fill(s, d);
            return s;
        }

        private static void Fill(Shape2D s, Dictionary<string, object> d)
        {
            s.Units = Enum<ShapeUnits>(d, "units", ShapeUnits.Data);
            var rect = s as RectangleShape;
            if (rect != null) rect.IsRounded = Bool(d, "rounded", false);
            var line = s as LineShape;
            if (line != null)
            {
                line.Start = new Coordinates(Num(d, "x1", 0), Num(d, "y1", 0));
                line.End = new Coordinates(Num(d, "x2", 1), Num(d, "y2", 1));
                line.StartCap = Enum<LineCap>(d, "startCap", LineCap.None);
                line.EndCap = Enum<LineCap>(d, "endCap", LineCap.None);
            }
            else
            {
                s.Center = new Coordinates(Num(d, "x", 0), Num(d, "y", 0));
                s.Width = Num(d, "width", 1);
                s.Height = Num(d, "height", 1);
            }
            s.Rotation = Num(d, "rotation", 0);
            s.FlipH = Bool(d, "flipH", false);
            s.FlipV = Bool(d, "flipV", false);
            object adj;
            if (d.TryGetValue("adjustments", out adj) && adj is List<object>)
            {
                var values = (List<object>)adj;
                for (int i = 0; i < s.Adjustments.Length && i < values.Count; i++) if (values[i] is double) s.Adjustments[i] = (double)values[i];
            }
            s.Text = Str(d, "text") ?? "";
            s.TextAlignment = Enum(d, "textAlignment", s.TextAlignment);
            s.TextPadding = (float)Num(d, "textPadding", s.TextPadding);
            string fill = Str(d, "fill"), outline = Str(d, "line");
            if (d.ContainsKey("fill")) { s.FillStyle.IsVisible = fill != null; if (fill != null) s.FillStyle.Color = Color.FromHex(fill); }
            if (d.ContainsKey("line")) { s.LineStyle.IsVisible = outline != null; if (outline != null) s.LineStyle.Color = Color.FromHex(outline); }
            s.LineStyle.Width = (float)Num(d, "lineWidth", s.LineStyle.Width);
            ScottPlot.LinePattern pattern;
            if (TryPattern(Str(d, "linePattern"), out pattern)) s.LineStyle.Pattern = pattern;
            if (Str(d, "fontName") != null) s.LabelStyle.FontName = Str(d, "fontName");
            s.LabelStyle.FontSize = (float)Num(d, "fontSize", s.LabelStyle.FontSize);
            if (Str(d, "fontColor") != null) s.LabelStyle.ForeColor = Color.FromHex(Str(d, "fontColor"));
            s.LabelStyle.Bold = Bool(d, "bold", s.LabelStyle.Bold);
            s.IsLocked = Bool(d, "locked", false);
            s.IsVisible = Bool(d, "visible", true);
            s.Name = Str(d, "name");
            var box = s as TextBoxShape;
            if (box != null) box.AutoHeight = Bool(d, "autoHeight", true);
            var arrow = s as BlockArrowShape;
            if (arrow != null) arrow.HeadOfHeight = Str(d, "headOf") != "width";   // older files do not say
            var triangle = s as TriangleShape;
            if (triangle != null) triangle.IsRight = Bool(d, "right", false);
            var polygon = s as RegularPolygonShape;
            if (polygon != null) polygon.Sides = (int)Num(d, "sides", 6);
            var star = s as StarShape;
            if (star != null) star.Points = (int)Num(d, "points", 5);
            var image = s as ImageShape;
            if (image != null)
            {
                image.LockAspect = Bool(d, "lockAspect", true);
                string data = Str(d, "image");
                if (data != null) image.Image = SkiaSharp.SKImage.FromEncodedData(Convert.FromBase64String(data));
            }
            var icon = s as IconShape;
            if (icon != null)
            {
                string svg = Str(d, "svg"), png = Str(d, "icon"), color = Str(d, "color");
                if (svg != null) icon.Icon = Icons.IconSource.FromSvg(svg);
                else if (png != null) icon.Icon = Icons.IconSource.FromImage(SkiaSharp.SKImage.FromEncodedData(Convert.FromBase64String(png)));
                if (icon.Icon != null) icon.Icon.Monochrome = Bool(d, "monochrome", false);
                if (color != null) icon.Color = ScottPlot.Color.FromHex(color);
            }
            var path = s as PathShape;
            object nodes;
            if (path != null && d.TryGetValue("nodes", out nodes) && nodes is List<object>)
            {
                path.IsClosed = Bool(d, "closed", false);
                path.Nodes.Clear();
                foreach (List<object> n in ((List<object>)nodes).OfType<List<object>>())
                {
                    if (n.Count < 6) continue;
                    Func<int, double> v = k => n[k] is double ? (double)n[k] : 0;
                    PathNodeType type;
                    if (n.Count < 7 || !(n[6] is string) || !System.Enum.TryParse((string)n[6], out type)) type = PathNodeType.Corner;
                    path.Nodes.Add(new PathNode(v(0), v(1), type) { InX = v(2), InY = v(3), OutX = v(4), OutY = v(5) });
                }
            }
            object own;
            s.ReadData(new ShapeData(d.TryGetValue("data", out own) && own is Dictionary<string, object> ? (Dictionary<string, object>)own : new Dictionary<string, object>()));
        }

        private static bool TryPattern(string name, out ScottPlot.LinePattern pattern)
        {
            foreach (ScottPlot.LinePattern p in ScottPlot.LinePattern.GetAllPatterns())
                if (p.Name == name) { pattern = p; return true; }
            pattern = ScottPlot.LinePattern.Solid;
            return false;
        }

        private static string Str(Dictionary<string, object> d, string key)
        {
            object v;
            return d.TryGetValue(key, out v) ? v as string : null;
        }

        private static double Num(Dictionary<string, object> d, string key, double fallback)
        {
            object v;
            return d.TryGetValue(key, out v) && v is double ? (double)v : fallback;
        }

        private static bool Bool(Dictionary<string, object> d, string key, bool fallback)
        {
            object v;
            return d.TryGetValue(key, out v) && v is bool ? (bool)v : fallback;
        }

        private static T Enum<T>(Dictionary<string, object> d, string key, T fallback) where T : struct
        {
            T value;
            string s = Str(d, key);
            return s != null && System.Enum.TryParse(s, out value) ? value : fallback;
        }

        #region a small JSON writer and reader

        private static void WriteObject(StringBuilder sb, Dictionary<string, object> d)
        {
            sb.Append('{');
            bool first = true;
            foreach (KeyValuePair<string, object> kv in d)
            {
                if (!first) sb.Append(',');
                first = false;
                WriteString(sb, kv.Key);
                sb.Append(':');
                WriteValue(sb, kv.Value);
            }
            sb.Append('}');
        }

        private static void WriteValue(StringBuilder sb, object v)
        {
            if (v == null) sb.Append("null");
            else if (v is string) WriteString(sb, (string)v);
            else if (v is bool) sb.Append((bool)v ? "true" : "false");
            else if (v is double)
            {
                double x = (double)v;
                sb.Append(double.IsNaN(x) || double.IsInfinity(x) ? "0" : x.ToString("R", CultureInfo.InvariantCulture));
            }
            else if (v is List<object>)
            {
                sb.Append('[');
                var list = (List<object>)v;
                for (int i = 0; i < list.Count; i++) { if (i > 0) sb.Append(','); WriteValue(sb, list[i]); }
                sb.Append(']');
            }
            else if (v is Dictionary<string, object>) WriteObject(sb, (Dictionary<string, object>)v);
            else WriteString(sb, v.ToString());
        }

        private static void WriteString(StringBuilder sb, string s)
        {
            sb.Append('"');
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < ' ') sb.Append("\\u").Append(((int)c).ToString("x4")); else sb.Append(c);
                        break;
                }
            }
            sb.Append('"');
        }

        private sealed class Reader
        {
            private readonly string s;
            private int i;

            public Reader(string text) { s = text; }

            private void Skip() { while (i < s.Length && char.IsWhiteSpace(s[i])) i++; }

            private FormatException Error() { return new FormatException("invalid JSON at " + i); }

            public object Value()
            {
                Skip();
                if (i >= s.Length) throw Error();
                char c = s[i];
                if (c == '{') return Object();
                if (c == '[') return Array();
                if (c == '"') return String();
                if (s.Length - i >= 4 && string.CompareOrdinal(s, i, "null", 0, 4) == 0) { i += 4; return null; }
                if (s.Length - i >= 4 && string.CompareOrdinal(s, i, "true", 0, 4) == 0) { i += 4; return true; }
                if (s.Length - i >= 5 && string.CompareOrdinal(s, i, "false", 0, 5) == 0) { i += 5; return false; }
                int start = i;
                while (i < s.Length && "+-0123456789.eE".IndexOf(s[i]) >= 0) i++;
                double d;
                if (i == start || !double.TryParse(s.Substring(start, i - start), NumberStyles.Float, CultureInfo.InvariantCulture, out d)) throw Error();
                return d;
            }

            private Dictionary<string, object> Object()
            {
                var d = new Dictionary<string, object>();
                i++;
                Skip();
                if (i < s.Length && s[i] == '}') { i++; return d; }
                while (true)
                {
                    Skip();
                    string key = String();
                    Skip();
                    if (i >= s.Length || s[i] != ':') throw Error();
                    i++;
                    d[key] = Value();
                    Skip();
                    if (i < s.Length && s[i] == ',') { i++; continue; }
                    if (i < s.Length && s[i] == '}') { i++; return d; }
                    throw Error();
                }
            }

            private List<object> Array()
            {
                var list = new List<object>();
                i++;
                Skip();
                if (i < s.Length && s[i] == ']') { i++; return list; }
                while (true)
                {
                    list.Add(Value());
                    Skip();
                    if (i < s.Length && s[i] == ',') { i++; continue; }
                    if (i < s.Length && s[i] == ']') { i++; return list; }
                    throw Error();
                }
            }

            private string String()
            {
                if (i >= s.Length || s[i] != '"') throw Error();
                i++;
                var sb = new StringBuilder();
                while (i < s.Length && s[i] != '"')
                {
                    char c = s[i++];
                    if (c != '\\') { sb.Append(c); continue; }
                    if (i >= s.Length) throw Error();
                    char e = s[i++];
                    switch (e)
                    {
                        case 'n': sb.Append('\n'); break;
                        case 'r': sb.Append('\r'); break;
                        case 't': sb.Append('\t'); break;
                        case 'b': sb.Append('\b'); break;
                        case 'f': sb.Append('\f'); break;
                        case 'u':
                            if (i + 4 > s.Length) throw Error();
                            sb.Append((char)int.Parse(s.Substring(i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                            i += 4;
                            break;
                        default: sb.Append(e); break;
                    }
                }
                if (i >= s.Length) throw Error();
                i++;
                return sb.ToString();
            }
        }

        #endregion

        private static SkiaSharp.SKImage Rasterize(Icons.IconSource icon)
        {
            const int size = 256;
            float aspect = icon.AspectRatio > 0 ? icon.AspectRatio : 1;
            int w = aspect >= 1 ? size : Math.Max(1, (int)(size * aspect)), h = aspect >= 1 ? Math.Max(1, (int)(size / aspect)) : size;
            using (var surface = SkiaSharp.SKSurface.Create(new SkiaSharp.SKImageInfo(w, h)))
            {
                surface.Canvas.Clear(SkiaSharp.SKColors.Transparent);
                bool mono = icon.Monochrome;
                icon.Monochrome = false;
                icon.Draw(surface.Canvas, new SkiaSharp.SKRect(0, 0, w, h), ScottPlot.Colors.Black);
                icon.Monochrome = mono;
                return surface.Snapshot();
            }
        }
    }
}
