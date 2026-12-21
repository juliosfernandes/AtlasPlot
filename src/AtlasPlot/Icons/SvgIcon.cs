using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Xml.Linq;
using SkiaSharp;
using Color = ScottPlot.Color;

namespace AtlasPlot.Icons
{
    /// <summary>
    /// An SVG drawing as an icon. The shapes of icon sets are read: path, rect, circle, ellipse, line, polyline, polygon
    /// and groups, with their transforms, fill and stroke (colors, <c>currentColor</c>, <c>none</c>, opacities, width,
    /// caps and joins, the fill rule, <c>display</c> and <c>visibility</c>), in attributes, in a <c>style</c> attribute,
    /// or in <c>&lt;style&gt;</c> sheets (as design tools export them: rules for tags, <c>.classes</c>, <c>#ids</c>,
    /// compound and descendant or child selectors, comma lists, <c>@media</c> blocks), which win over the attributes by
    /// their specificity and lose to the <c>style</c> attribute, as in a browser. Text, gradients, filters and
    /// <c>use</c> are not drawn.
    /// </summary>
    public sealed class SvgIcon : IconSource
    {
        private sealed class Part
        {
            public SKPath Path;
            public SKColor? Fill, Stroke;
            public bool FillCurrent, StrokeCurrent;
            public float StrokeWidth;
            public SKStrokeCap Cap;
            public SKStrokeJoin Join;
        }

        private sealed class Style
        {
            public string Fill = "black", Stroke = "none", FillRule = "nonzero", Cap = "butt", Join = "miter";
            public float StrokeWidth = 1, Opacity = 1, FillOpacity = 1, StrokeOpacity = 1;
            public Style Copy() { return (Style)MemberwiseClone(); }
        }

        private readonly List<Part> parts = new List<Part>();
        private SKRect viewBox;
        private readonly List<CssRule> rules = new List<CssRule>();

        /// <summary>An icon from SVG text (a whole &lt;svg&gt; document).</summary>
        public SvgIcon(string svg)
        {
            Svg = svg ?? throw new ArgumentNullException(nameof(svg));
            XElement root = XDocument.Parse(svg).Root;
            if (root == null || root.Name.LocalName != "svg") throw new FormatException("an <svg> element was expected");
            viewBox = ReadViewBox(root);
            foreach (XElement sheet in root.DescendantsAndSelf().Where(x => x.Name.LocalName == "style"))
                CssRule.Parse(sheet.Value, rules);
            Walk(root, new Style(), SKMatrix.Identity);
        }

        /// <summary>The SVG text.</summary>
        public string Svg { get; private set; }

        /// <summary>The drawing's own rectangle (its viewBox, or its width and height).</summary>
        public SKRect ViewBox { get { return viewBox; } }

        /// <inheritdoc/>
        public override float AspectRatio { get { return viewBox.Height > 0 ? viewBox.Width / viewBox.Height : 1; } }

        /// <inheritdoc/>
        protected override void DrawFitted(SKCanvas canvas, SKRect rect, Color color)
        {
            if (viewBox.Width <= 0 || viewBox.Height <= 0) return;
            canvas.Save();
            canvas.Translate(rect.Left, rect.Top);
            canvas.Scale(rect.Width / viewBox.Width, rect.Height / viewBox.Height);
            canvas.Translate(-viewBox.Left, -viewBox.Top);
            SKColor tint = Sk(color);
            foreach (Part p in parts)
            {
                if (p.Fill.HasValue)
                    using (var fill = new SKPaint { Style = SKPaintStyle.Fill, IsAntialias = true, Color = Pick(p.Fill.Value, p.FillCurrent, tint) })
                        canvas.DrawPath(p.Path, fill);
                if (p.Stroke.HasValue && p.StrokeWidth > 0)
                    using (var stroke = new SKPaint
                    {
                        Style = SKPaintStyle.Stroke, IsAntialias = true, StrokeWidth = p.StrokeWidth, StrokeCap = p.Cap, StrokeJoin = p.Join,
                        Color = Pick(p.Stroke.Value, p.StrokeCurrent, tint),
                    })
                        canvas.DrawPath(p.Path, stroke);
            }
            canvas.Restore();
        }

        // currentColor (or every color of a monochrome icon) takes the color, with the part's own opacity
        private SKColor Pick(SKColor own, bool current, SKColor tint)
        {
            if (!current && !Monochrome) return own;
            return tint.WithAlpha((byte)(tint.Alpha * own.Alpha / 255));
        }

        private static SKRect ReadViewBox(XElement svg)
        {
            string vb = (string)svg.Attribute("viewBox");
            if (vb != null)
            {
                float[] v = Numbers(vb);
                if (v.Length == 4) return SKRect.Create(v[0], v[1], v[2], v[3]);
            }
            float w = Length((string)svg.Attribute("width"), 24), h = Length((string)svg.Attribute("height"), 24);
            return SKRect.Create(0, 0, w, h);
        }

        private void Walk(XElement e, Style inherited, SKMatrix matrix)
        {
            string name = e.Name.LocalName;
            if (name == "defs" || name == "title" || name == "desc" || name == "metadata" || name == "clipPath" || name == "mask"
                || name == "linearGradient" || name == "radialGradient" || name == "style" || name == "text" || name == "symbol") return;
            bool hidden;
            Style s = Read(e, inherited.Copy(), out hidden);
            if (hidden) return;
            string transform = (string)e.Attribute("transform");
            if (transform != null) matrix = SKMatrix.Concat(matrix, Transform(transform));
            SKPath path = Shape(e, name);
            if (path != null)
            {
                path.FillType = s.FillRule == "evenodd" ? SKPathFillType.EvenOdd : SKPathFillType.Winding;
                path.Transform(matrix);
                float scale = (float)Math.Sqrt(Math.Abs(matrix.ScaleX * matrix.ScaleY - matrix.SkewX * matrix.SkewY));
                bool fillCurrent, strokeCurrent;
                SKColor? fill = Paint(s.Fill, s.Opacity * s.FillOpacity, out fillCurrent);
                if (name == "line") { fill = null; fillCurrent = false; }   // a line has no inside
                SKColor? stroke = Paint(s.Stroke, s.Opacity * s.StrokeOpacity, out strokeCurrent);
                parts.Add(new Part
                {
                    Path = path, Fill = fill, FillCurrent = fillCurrent, Stroke = stroke, StrokeCurrent = strokeCurrent,
                    StrokeWidth = s.StrokeWidth * (scale > 0 ? scale : 1), Cap = Cap(s.Cap), Join = Join(s.Join),
                });
            }
            foreach (XElement child in e.Elements()) Walk(child, s, matrix);
        }

        private static SKPath Shape(XElement e, string name)
        {
            Func<string, float> a = n => Length((string)e.Attribute(n), 0);
            var path = new SKPath();
            switch (name)
            {
                case "path":
                    string d = (string)e.Attribute("d");
                    if (string.IsNullOrWhiteSpace(d)) return null;
                    SKPath parsed = SKPath.ParseSvgPathData(d);
                    return parsed;
                case "rect":
                    float rx = a("rx"), ry = a("ry");
                    if (rx == 0) rx = ry;
                    if (ry == 0) ry = rx;
                    SKRect r = SKRect.Create(a("x"), a("y"), a("width"), a("height"));
                    if (rx > 0) path.AddRoundRect(r, rx, ry); else path.AddRect(r);
                    return path;
                case "circle":
                    path.AddCircle(a("cx"), a("cy"), a("r"));
                    return path;
                case "ellipse":
                    path.AddOval(SKRect.Create(a("cx") - a("rx"), a("cy") - a("ry"), 2 * a("rx"), 2 * a("ry")));
                    return path;
                case "line":
                    path.MoveTo(a("x1"), a("y1"));
                    path.LineTo(a("x2"), a("y2"));
                    return path;
                case "polyline":
                case "polygon":
                    float[] v = Numbers((string)e.Attribute("points") ?? "");
                    if (v.Length < 4) return null;
                    path.MoveTo(v[0], v[1]);
                    for (int i = 2; i + 1 < v.Length; i += 2) path.LineTo(v[i], v[i + 1]);
                    if (name == "polygon") path.Close();
                    return path;
                default:
                    return null;
            }
        }

        // the element's style: its attributes, then the sheet's rules that match it (by specificity, then order), then
        // its style attribute
        private Style Read(XElement e, Style s, out bool hidden)
        {
            var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string key in new[] { "fill", "stroke", "stroke-width", "opacity", "fill-opacity", "stroke-opacity", "fill-rule", "stroke-linecap", "stroke-linejoin", "display", "visibility" })
            {
                string v = (string)e.Attribute(key);
                if (v != null) values[key] = v.Trim();
            }
            if (rules.Count > 0)
                foreach (KeyValuePair<CssRule, int> match in rules
                    .Select(rule => new KeyValuePair<CssRule, int>(rule, rule.Specificity(e))).Where(m => m.Value >= 0)
                    .OrderBy(m => m.Value).ThenBy(m => m.Key.Order))
                    foreach (KeyValuePair<string, string> d in match.Key.Declarations) values[d.Key] = d.Value;
            string style = (string)e.Attribute("style");
            if (style != null) CssRule.ReadDeclarations(style, values);
            string x;
            hidden = (values.TryGetValue("display", out x) && x == "none") || (values.TryGetValue("visibility", out x) && (x == "hidden" || x == "collapse"));
            if (values.TryGetValue("fill", out x)) s.Fill = x;
            if (values.TryGetValue("stroke", out x)) s.Stroke = x;
            if (values.TryGetValue("stroke-width", out x)) s.StrokeWidth = Length(x, s.StrokeWidth);
            if (values.TryGetValue("opacity", out x)) s.Opacity *= Length(x, 1);
            if (values.TryGetValue("fill-opacity", out x)) s.FillOpacity = Length(x, 1);
            if (values.TryGetValue("stroke-opacity", out x)) s.StrokeOpacity = Length(x, 1);
            if (values.TryGetValue("fill-rule", out x)) s.FillRule = x;
            if (values.TryGetValue("stroke-linecap", out x)) s.Cap = x;
            if (values.TryGetValue("stroke-linejoin", out x)) s.Join = x;
            return s;
        }

        private static SKStrokeCap Cap(string s) { return s == "round" ? SKStrokeCap.Round : s == "square" ? SKStrokeCap.Square : SKStrokeCap.Butt; }

        private static SKStrokeJoin Join(string s) { return s == "round" ? SKStrokeJoin.Round : s == "bevel" ? SKStrokeJoin.Bevel : SKStrokeJoin.Miter; }

        private static readonly Dictionary<string, SKColor> Named = new Dictionary<string, SKColor>(StringComparer.OrdinalIgnoreCase)
        {
            { "black", SKColors.Black }, { "white", SKColors.White }, { "red", SKColors.Red }, { "green", new SKColor(0, 128, 0) },
            { "blue", SKColors.Blue }, { "yellow", SKColors.Yellow }, { "orange", SKColors.Orange }, { "gray", SKColors.Gray },
            { "grey", SKColors.Gray }, { "silver", SKColors.Silver }, { "purple", SKColors.Purple }, { "navy", SKColors.Navy },
            { "teal", SKColors.Teal }, { "maroon", SKColors.Maroon }, { "olive", SKColors.Olive }, { "lime", SKColors.Lime },
            { "aqua", SKColors.Aqua }, { "fuchsia", SKColors.Fuchsia }, { "darkgray", SKColors.DarkGray }, { "lightgray", SKColors.LightGray },
            { "transparent", SKColors.Transparent },
        };

        private static SKColor? Paint(string value, float opacity, out bool current)
        {
            current = false;
            if (string.IsNullOrEmpty(value) || value == "none") return null;
            SKColor c;
            if (value.Equals("currentColor", StringComparison.OrdinalIgnoreCase)) { current = true; c = SKColors.Black; }
            else if (value.StartsWith("rgb", StringComparison.OrdinalIgnoreCase))
            {
                float[] v = Numbers(value.Substring(value.IndexOf('(') + 1).TrimEnd(')'));
                if (v.Length < 3) return null;
                c = new SKColor((byte)v[0], (byte)v[1], (byte)v[2], v.Length > 3 ? (byte)(v[3] * 255) : (byte)255);
            }
            else if (!Named.TryGetValue(value, out c) && !SKColor.TryParse(value, out c)) return null;   // gradients (url(...)) are not drawn
            return c.WithAlpha((byte)Math.Max(0, Math.Min(255, c.Alpha * opacity)));
        }

        private static float Length(string s, float fallback)
        {
            if (string.IsNullOrWhiteSpace(s)) return fallback;
            s = s.Trim();
            bool percent = s.EndsWith("%");
            string number = new string(s.TakeWhile(ch => char.IsDigit(ch) || ch == '.' || ch == '-' || ch == '+' || ch == 'e' || ch == 'E').ToArray());
            float v;
            if (!float.TryParse(number, NumberStyles.Float, CultureInfo.InvariantCulture, out v)) return fallback;
            return percent ? v / 100 : v;
        }

        private static float[] Numbers(string s)
        {
            var result = new List<float>();
            var token = new System.Text.StringBuilder();
            Action flush = () =>
            {
                float v;
                if (token.Length > 0 && float.TryParse(token.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out v)) result.Add(v);
                token.Clear();
            };
            for (int i = 0; i < s.Length; i++)
            {
                char ch = s[i];
                bool exponentSign = (ch == '-' || ch == '+') && token.Length > 0 && (token[token.Length - 1] == 'e' || token[token.Length - 1] == 'E');
                if (char.IsDigit(ch) || ch == '.' || ch == 'e' || ch == 'E' || exponentSign) { if (ch == '.' && token.ToString().Contains('.') && !token.ToString().Contains('e')) flush(); token.Append(ch); }
                else if (ch == '-' || ch == '+') { flush(); token.Append(ch); }
                else flush();
            }
            flush();
            return result.ToArray();
        }

        // translate, scale, rotate (about a point), skewX, skewY, matrix; several, applied left to right
        private static SKMatrix Transform(string s)
        {
            SKMatrix m = SKMatrix.Identity;
            int i = 0;
            while (i < s.Length)
            {
                int open = s.IndexOf('(', i);
                if (open < 0) break;
                int close = s.IndexOf(')', open);
                if (close < 0) break;
                string kind = s.Substring(i, open - i).Trim().TrimStart(',').Trim();
                float[] v = Numbers(s.Substring(open + 1, close - open - 1));
                SKMatrix t = SKMatrix.Identity;
                switch (kind)
                {
                    case "translate": t = SKMatrix.CreateTranslation(v.Length > 0 ? v[0] : 0, v.Length > 1 ? v[1] : 0); break;
                    case "scale": t = SKMatrix.CreateScale(v.Length > 0 ? v[0] : 1, v.Length > 1 ? v[1] : (v.Length > 0 ? v[0] : 1)); break;
                    case "rotate":
                        t = v.Length >= 3 ? SKMatrix.CreateRotationDegrees(v[0], v[1], v[2]) : SKMatrix.CreateRotationDegrees(v.Length > 0 ? v[0] : 0);
                        break;
                    case "skewX": t = SKMatrix.CreateSkew((float)Math.Tan((v.Length > 0 ? v[0] : 0) * Math.PI / 180), 0); break;
                    case "skewY": t = SKMatrix.CreateSkew(0, (float)Math.Tan((v.Length > 0 ? v[0] : 0) * Math.PI / 180)); break;
                    case "matrix":
                        if (v.Length == 6) t = new SKMatrix { ScaleX = v[0], SkewY = v[1], SkewX = v[2], ScaleY = v[3], TransX = v[4], TransY = v[5], Persp2 = 1 };
                        break;
                }
                m = SKMatrix.Concat(m, t);
                i = close + 1;
            }
            return m;
        }
    }
}
