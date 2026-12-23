using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Xml.Linq;
using SkiaSharp;
using Color = ScottPlot.Color;

namespace AtlasPlot.Icons
{
    /// <summary>
    /// An SVG drawing as an icon. Read and drawn:
    /// <list type="bullet">
    /// <item>the shapes (path, rect, circle, ellipse, line, polyline, polygon), groups, nested svg elements, and
    /// <c>use</c> of a shape, a group or a <c>symbol</c>, with their transforms;</item>
    /// <item>fill and stroke: colors (hex with 3, 4, 6 or 8 digits, <c>rgb()</c>, <c>rgba()</c>, <c>hsl()</c>, the CSS
    /// names, <c>currentColor</c>, <c>none</c>), linear and radial gradients (<c>url(#id)</c>, with a fallback color,
    /// their units, transform, spread and the stops of the gradients they refer to), opacities, width, caps, joins,
    /// miter limit, dashes and the fill rule;</item>
    /// <item><c>clip-path</c>, embedded images (<c>data:</c> URLs), <c>display</c> and <c>visibility</c>;</item>
    /// <item>the style: attributes, the <c>style</c> attribute, and <c>&lt;style&gt;</c> sheets as design tools
    /// export them (rules for tags, <c>.classes</c>, <c>#ids</c>, compound, descendant and child selectors, comma lists,
    /// <c>@media</c> blocks), which win over the attributes by their specificity and lose to the <c>style</c> attribute,
    /// as in a browser.</item>
    /// </list>
    /// Text, masks, patterns and filters are not drawn; the opacity of a group applies to each of its shapes.
    /// </summary>
    public sealed class SvgIcon : IconSource
    {
        private const string XLink = "http://www.w3.org/1999/xlink";

        /// <summary>What fills or strokes a shape: a color (or the icon's color), or a gradient.</summary>
        private sealed class Ink
        {
            public SKColor Color;
            public bool Current;
            public SKShader Shader;
        }

        private sealed class Part
        {
            public SKPath Path;
            public Ink Fill, Stroke;
            public float StrokeWidth, MiterLimit = 4, DashOffset;
            public float[] Dash;
            public SKStrokeCap Cap;
            public SKStrokeJoin Join;
            public SKPath Clip;
            public SKImage Image;
            public SKRect ImageRect;
            public SKMatrix ImageMatrix;
            public float ImageOpacity = 1;
        }

        private sealed class Style
        {
            public string Fill = "black", Stroke = "none", FillRule = "nonzero", Cap = "butt", Join = "miter", Dash = "none", ClipPath;
            public float StrokeWidth = 1, Opacity = 1, FillOpacity = 1, StrokeOpacity = 1, MiterLimit = 4, DashOffset;
            public Style Copy() { return (Style)MemberwiseClone(); }
        }

        private readonly List<Part> parts = new List<Part>();
        private SKRect viewBox;
        private readonly List<CssRule> rules = new List<CssRule>();
        private readonly Dictionary<string, XElement> ids = new Dictionary<string, XElement>(StringComparer.Ordinal);

        /// <summary>An icon from SVG text (a whole &lt;svg&gt; document).</summary>
        public SvgIcon(string svg)
        {
            Svg = svg ?? throw new ArgumentNullException(nameof(svg));
            XElement root = XDocument.Parse(svg).Root;
            if (root == null || root.Name.LocalName != "svg") throw new FormatException("an <svg> element was expected");
            viewBox = ReadViewBox(root);
            foreach (XElement sheet in root.DescendantsAndSelf().Where(x => x.Name.LocalName == "style"))
                CssRule.Parse(sheet.Value, rules);
            foreach (XElement e in root.DescendantsAndSelf())
            {
                string id = (string)e.Attribute("id");
                if (!string.IsNullOrEmpty(id) && !ids.ContainsKey(id)) ids[id] = e;
            }
            Walk(root, new Style(), SKMatrix.Identity, null, 0, true);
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
            SKColor tint = Sk(color);
            canvas.Save();
            canvas.Translate(rect.Left, rect.Top);
            canvas.Scale(rect.Width / viewBox.Width, rect.Height / viewBox.Height);
            canvas.Translate(-viewBox.Left, -viewBox.Top);
            // a monochrome icon: drawn as it is, then every pixel takes the color, keeping its alpha
            if (Monochrome)
                using (var layer = new SKPaint { ColorFilter = SKColorFilter.CreateBlendMode(tint, SKBlendMode.SrcIn) })
                    canvas.SaveLayer(layer);
            foreach (Part p in parts)
            {
                if (p.Clip != null)
                {
                    canvas.Save();
                    canvas.ClipPath(p.Clip, SKClipOperation.Intersect, true);
                }
                if (p.Image != null)
                {
                    canvas.Save();
                    canvas.Concat(ref p.ImageMatrix);
                    using (var paint = new SKPaint { IsAntialias = true, FilterQuality = SKFilterQuality.High, Color = SKColors.Black.WithAlpha((byte)(255 * p.ImageOpacity)) })
                        canvas.DrawImage(p.Image, p.ImageRect, paint);
                    canvas.Restore();
                }
                if (p.Fill != null)
                    using (SKPaint fill = Paint(p.Fill, tint))
                    {
                        fill.Style = SKPaintStyle.Fill;
                        canvas.DrawPath(p.Path, fill);
                    }
                if (p.Stroke != null && p.StrokeWidth > 0)
                    using (SKPaint stroke = Paint(p.Stroke, tint))
                    {
                        stroke.Style = SKPaintStyle.Stroke;
                        stroke.StrokeWidth = p.StrokeWidth;
                        stroke.StrokeCap = p.Cap;
                        stroke.StrokeJoin = p.Join;
                        stroke.StrokeMiter = p.MiterLimit;
                        if (p.Dash != null) stroke.PathEffect = SKPathEffect.CreateDash(p.Dash, p.DashOffset);
                        canvas.DrawPath(p.Path, stroke);
                    }
                if (p.Clip != null) canvas.Restore();
            }
            if (Monochrome) canvas.Restore();
            canvas.Restore();
        }

        // currentColor takes the color, with the part's own opacity
        private static SKPaint Paint(Ink ink, SKColor tint)
        {
            var paint = new SKPaint { IsAntialias = true };
            if (ink.Shader != null) { paint.Shader = ink.Shader; paint.Color = SKColors.Black; }
            else paint.Color = ink.Current ? tint.WithAlpha((byte)(tint.Alpha * ink.Color.Alpha / 255)) : ink.Color;
            return paint;
        }

        private static SKRect ReadViewBox(XElement svg)
        {
            string vb = (string)svg.Attribute("viewBox");
            if (vb != null)
            {
                float[] v = Numbers(vb);
                if (v.Length == 4 && v[2] > 0 && v[3] > 0) return SKRect.Create(v[0], v[1], v[2], v[3]);
            }
            float w = Size((string)svg.Attribute("width"), 24), h = Size((string)svg.Attribute("height"), 24);
            return SKRect.Create(0, 0, w, h);
        }

        // a width or height in pixels; a percentage (of nothing known) is the fallback
        private static float Size(string s, float fallback)
        {
            if (string.IsNullOrWhiteSpace(s) || s.Trim().EndsWith("%")) return fallback;
            float v = Length(s, fallback);
            return v > 0 ? v : fallback;
        }

        private static readonly HashSet<string> NotDrawn = new HashSet<string>
        {
            "defs", "title", "desc", "metadata", "clipPath", "mask", "linearGradient", "radialGradient", "pattern", "style",
            "text", "symbol", "filter", "marker", "script", "foreignObject",
        };

        private void Walk(XElement e, Style inherited, SKMatrix matrix, SKPath clip, int depth, bool root = false)
        {
            string name = e.Name.LocalName;
            if (NotDrawn.Contains(name) || depth > 16) return;
            bool hidden;
            Style s = inherited.Copy();
            s.ClipPath = null;   // not inherited: it clips this element (and so what is inside it)
            s = Read(e, s, out hidden);
            if (hidden) return;
            string transform = (string)e.Attribute("transform");
            if (transform != null) matrix = SKMatrix.Concat(matrix, Transform(transform));

            SKPath path = Shape(e, name);
            if (s.ClipPath != null)
            {
                SKPath own = ClipPathOf(s.ClipPath, matrix, path != null ? path.Bounds : SKRect.Empty);
                if (own != null) clip = clip == null ? own : (clip.Op(own, SKPathOp.Intersect) ?? own);
            }

            if (name == "svg" && !root)
            {
                // a drawing inside the drawing: its viewBox fitted into its x, y, width and height
                float x = Length((string)e.Attribute("x"), 0), y = Length((string)e.Attribute("y"), 0);
                SKRect inner = ReadViewBox(e);
                float w = Size((string)e.Attribute("width"), inner.Width), h = Size((string)e.Attribute("height"), inner.Height);
                matrix = SKMatrix.Concat(matrix, Fit(inner, SKRect.Create(x, y, w, h)));
            }
            else if (name == "use")
            {
                XElement target = Referenced(Href(e));
                if (target == null || target == e || target.AncestorsAndSelf().Contains(e)) return;
                SKMatrix at = SKMatrix.Concat(matrix, SKMatrix.CreateTranslation(Length((string)e.Attribute("x"), 0), Length((string)e.Attribute("y"), 0)));
                if (target.Name.LocalName == "symbol")
                {
                    // a symbol: its children, its viewBox fitted into the use's width and height
                    SKRect inner = ReadViewBox(target);
                    float w = Size((string)e.Attribute("width"), inner.Width), h = Size((string)e.Attribute("height"), inner.Height);
                    SKMatrix fit = SKMatrix.Concat(at, Fit(inner, SKRect.Create(0, 0, w, h)));
                    bool symbolHidden;
                    Style symbolStyle = Read(target, s.Copy(), out symbolHidden);
                    if (!symbolHidden)
                        foreach (XElement child in target.Elements()) Walk(child, symbolStyle, fit, clip, depth + 1);
                }
                else Walk(target, s, at, clip, depth + 1);
                return;
            }
            else if (name == "image")
            {
                AddImage(e, s, matrix, clip);
                return;
            }

            if (path != null)
            {
                SKRect box = path.Bounds;   // in the element's own coordinates: what objectBoundingBox refers to
                path.FillType = s.FillRule == "evenodd" ? SKPathFillType.EvenOdd : SKPathFillType.Winding;
                path.Transform(matrix);
                float scale = (float)Math.Sqrt(Math.Abs(matrix.ScaleX * matrix.ScaleY - matrix.SkewX * matrix.SkewY));
                if (scale <= 0) scale = 1;
                Ink fill = name == "line" ? null : InkOf(s.Fill, s.Opacity * s.FillOpacity, box, matrix);   // a line has no inside
                Ink stroke = InkOf(s.Stroke, s.Opacity * s.StrokeOpacity, box, matrix);
                parts.Add(new Part
                {
                    Path = path, Fill = fill, Stroke = stroke, StrokeWidth = s.StrokeWidth * scale, Cap = Cap(s.Cap), Join = Join(s.Join),
                    MiterLimit = s.MiterLimit, Dash = Dashes(s.Dash, scale), DashOffset = s.DashOffset * scale, Clip = clip,
                });
            }
            foreach (XElement child in e.Elements()) Walk(child, s, matrix, clip, depth);
        }

        // the viewBox of a nested drawing or symbol into a rectangle, keeping its proportions, centered (xMidYMid meet)
        private static SKMatrix Fit(SKRect from, SKRect to)
        {
            if (from.Width <= 0 || from.Height <= 0) return SKMatrix.CreateTranslation(to.Left, to.Top);
            float k = Math.Min(to.Width / from.Width, to.Height / from.Height);
            float dx = to.Left + (to.Width - from.Width * k) / 2 - from.Left * k, dy = to.Top + (to.Height - from.Height * k) / 2 - from.Top * k;
            return new SKMatrix { ScaleX = k, ScaleY = k, TransX = dx, TransY = dy, Persp2 = 1 };
        }

        private static string Href(XElement e)
        {
            return (string)e.Attribute(XName.Get("href", XLink)) ?? (string)e.Attribute("href");
        }

        // #id, or url(#id)
        private XElement Referenced(string reference)
        {
            if (string.IsNullOrEmpty(reference)) return null;
            string r = reference.Trim();
            if (r.StartsWith("url(", StringComparison.OrdinalIgnoreCase)) r = r.Substring(4).TrimEnd(')').Trim().Trim('\'', '"');
            if (!r.StartsWith("#")) return null;
            XElement found;
            return ids.TryGetValue(r.Substring(1), out found) ? found : null;
        }

        private void AddImage(XElement e, Style s, SKMatrix matrix, SKPath clip)
        {
            string href = Href(e);
            if (href == null || !href.StartsWith("data:", StringComparison.OrdinalIgnoreCase)) return;
            int comma = href.IndexOf(',');
            if (comma < 0 || href.Substring(0, comma).IndexOf("base64", StringComparison.OrdinalIgnoreCase) < 0) return;
            SKImage image;
            try { image = SKImage.FromEncodedData(Convert.FromBase64String(href.Substring(comma + 1).Trim())); }
            catch (FormatException) { return; }
            if (image == null) return;
            float w = Size((string)e.Attribute("width"), image.Width), h = Size((string)e.Attribute("height"), image.Height);
            SKRect into = SKRect.Create(Length((string)e.Attribute("x"), 0), Length((string)e.Attribute("y"), 0), w, h);
            // its proportions kept, centered, as preserveAspectRatio's default
            SKMatrix fit = Fit(SKRect.Create(0, 0, image.Width, image.Height), into);
            SKRect placed = fit.MapRect(SKRect.Create(0, 0, image.Width, image.Height));
            parts.Add(new Part { Image = image, ImageRect = placed, ImageMatrix = matrix, ImageOpacity = s.Opacity, Clip = clip });
        }

        private SKPath ClipPathOf(string reference, SKMatrix matrix, SKRect box)
        {
            XElement element = Referenced(reference);
            if (element == null || element.Name.LocalName != "clipPath") return null;
            var clip = new SKPath();
            foreach (XElement child in element.Elements())
            {
                XElement shape = child.Name.LocalName == "use" ? Referenced(Href(child)) : child;
                if (shape == null) continue;
                SKPath p = Shape(shape, shape.Name.LocalName);
                if (p == null) continue;
                bool hidden;
                Style s = Read(shape, new Style(), out hidden);
                if (hidden) continue;
                p.FillType = s.FillRule == "evenodd" ? SKPathFillType.EvenOdd : SKPathFillType.Winding;
                string t = (string)child.Attribute("transform");
                if (t != null) p.Transform(Transform(t));
                if (child != shape)
                    p.Transform(SKMatrix.CreateTranslation(Length((string)child.Attribute("x"), 0), Length((string)child.Attribute("y"), 0)));
                SKPath union = clip.IsEmpty ? null : clip.Op(p, SKPathOp.Union);
                clip = union ?? (clip.IsEmpty ? p : clip);
            }
            SKMatrix m = matrix;
            string own = (string)element.Attribute("transform");
            if ((string)element.Attribute("clipPathUnits") == "objectBoundingBox" && box.Width > 0 && box.Height > 0)
                m = SKMatrix.Concat(m, SKMatrix.Concat(SKMatrix.CreateTranslation(box.Left, box.Top), SKMatrix.CreateScale(box.Width, box.Height)));
            if (own != null) m = SKMatrix.Concat(m, Transform(own));
            clip.Transform(m);
            return clip;
        }

        // ---- paints ----

        // a color, currentColor, a gradient (url(#id), with a color after it for when the reference fails), or none
        private Ink InkOf(string value, float opacity, SKRect box, SKMatrix matrix)
        {
            if (string.IsNullOrWhiteSpace(value)) return null;
            value = value.Trim();
            if (value == "none") return null;
            if (value.StartsWith("url(", StringComparison.OrdinalIgnoreCase))
            {
                int close = value.IndexOf(')');
                string fallback = close >= 0 ? value.Substring(close + 1).Trim() : "";
                XElement target = Referenced(close >= 0 ? value.Substring(0, close + 1) : value);
                if (target != null && (target.Name.LocalName == "linearGradient" || target.Name.LocalName == "radialGradient"))
                {
                    Ink gradient = Gradient(target, opacity, box, matrix);
                    if (gradient != null) return gradient;
                }
                return fallback.Length > 0 ? InkOf(fallback, opacity, box, matrix) : null;
            }
            if (value.Equals("currentColor", StringComparison.OrdinalIgnoreCase))
                return new Ink { Current = true, Color = SKColors.Black.WithAlpha(Byte(255 * opacity)) };
            SKColor? c = ParseColor(value);
            if (!c.HasValue) return null;
            return new Ink { Color = c.Value.WithAlpha(Byte(c.Value.Alpha * opacity)) };
        }

        private static byte Byte(float v) { return (byte)Math.Max(0, Math.Min(255, Math.Round(v))); }

        // an attribute of a gradient, or of the gradients it refers to (href), as they inherit them
        private string GradientAttribute(XElement g, string name)
        {
            for (int i = 0; g != null && i < 8; i++, g = Referenced(Href(g)))
            {
                string v = (string)g.Attribute(name);
                if (v != null) return v;
            }
            return null;
        }

        private Ink Gradient(XElement g, float opacity, SKRect box, SKMatrix matrix)
        {
            // the stops: its own, or those of the first gradient it refers to that has some
            List<XElement> stopElements = null;
            XElement holder = g;
            for (int i = 0; holder != null && i < 8; i++, holder = Referenced(Href(holder)))
            {
                List<XElement> own = holder.Elements().Where(x => x.Name.LocalName == "stop").ToList();
                if (own.Count > 0) { stopElements = own; break; }
            }
            if (stopElements == null) return null;
            var colors = new List<SKColor>();
            var offsets = new List<float>();
            foreach (XElement stop in stopElements)
            {
                var values = Values(stop);
                string x;
                float offset = Length((string)stop.Attribute("offset") ?? (values.TryGetValue("offset", out x) ? x : "0"), 0);
                offset = Math.Max(0, Math.Min(1, offset));
                if (offsets.Count > 0) offset = Math.Max(offset, offsets[offsets.Count - 1]);
                SKColor c = (values.TryGetValue("stop-color", out x) ? ParseColor(x) : null) ?? SKColors.Black;
                float a = values.TryGetValue("stop-opacity", out x) ? Length(x, 1) : 1;
                colors.Add(c.WithAlpha(Byte(c.Alpha * a * opacity)));
                offsets.Add(offset);
            }
            if (colors.Count == 1) return new Ink { Color = colors[0] };

            bool userSpace = GradientAttribute(g, "gradientUnits") == "userSpaceOnUse";
            if (!userSpace && (box.Width <= 0 || box.Height <= 0)) return null;   // no box to spread over
            Func<string, float, float, float> at = (name, fallback, extent) =>
            {
                string v = GradientAttribute(g, name);
                if (v == null) return fallback;
                float n = Length(v, fallback);
                return v.Trim().EndsWith("%") && userSpace ? n * extent : n;
            };
            float vw = viewBox.Width, vh = viewBox.Height, diagonal = (float)Math.Sqrt((vw * vw + vh * vh) / 2);
            SKMatrix local = matrix;
            if (!userSpace) local = SKMatrix.Concat(local, SKMatrix.Concat(SKMatrix.CreateTranslation(box.Left, box.Top), SKMatrix.CreateScale(box.Width, box.Height)));
            string gt = GradientAttribute(g, "gradientTransform");
            if (gt != null) local = SKMatrix.Concat(local, Transform(gt));
            SKShaderTileMode mode;
            switch (GradientAttribute(g, "spreadMethod"))
            {
                case "reflect": mode = SKShaderTileMode.Mirror; break;
                case "repeat": mode = SKShaderTileMode.Repeat; break;
                default: mode = SKShaderTileMode.Clamp; break;
            }
            SKShader shader;
            if (g.Name.LocalName == "linearGradient")
            {
                var p1 = new SKPoint(at("x1", 0, vw), at("y1", 0, vh));
                var p2 = new SKPoint(at("x2", userSpace ? vw : 1, vw), at("y2", 0, vh));
                shader = SKShader.CreateLinearGradient(p1, p2, colors.ToArray(), offsets.ToArray(), mode, local);
            }
            else
            {
                float half = userSpace ? 0 : 0.5f;
                var center = new SKPoint(at("cx", userSpace ? vw / 2 : half, vw), at("cy", userSpace ? vh / 2 : half, vh));
                float r = at("r", userSpace ? diagonal / 2 : 0.5f, diagonal);
                var focus = new SKPoint(at("fx", center.X, vw), at("fy", center.Y, vh));
                if (r <= 0) return new Ink { Color = colors[colors.Count - 1] };
                shader = focus == center
                    ? SKShader.CreateRadialGradient(center, r, colors.ToArray(), offsets.ToArray(), mode, local)
                    : SKShader.CreateTwoPointConicalGradient(focus, 0, center, r, colors.ToArray(), offsets.ToArray(), mode, local);
            }
            return new Ink { Shader = shader };
        }

        private static float[] Dashes(string value, float scale)
        {
            if (string.IsNullOrWhiteSpace(value) || value.Trim() == "none") return null;
            float[] v = Numbers(value).Select(x => Math.Abs(x) * scale).ToArray();
            if (v.Length == 0 || v.All(x => x == 0)) return null;
            return v.Length % 2 == 0 ? v : v.Concat(v).ToArray();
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
                    if (r.Width <= 0 || r.Height <= 0) return null;
                    if (rx > 0) path.AddRoundRect(r, Math.Min(rx, r.Width / 2), Math.Min(ry, r.Height / 2)); else path.AddRect(r);
                    return path;
                case "circle":
                    if (a("r") <= 0) return null;
                    path.AddCircle(a("cx"), a("cy"), a("r"));
                    return path;
                case "ellipse":
                    if (a("rx") <= 0 || a("ry") <= 0) return null;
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

        private static readonly string[] Properties =
        {
            "fill", "stroke", "stroke-width", "opacity", "fill-opacity", "stroke-opacity", "fill-rule", "stroke-linecap", "stroke-linejoin",
            "stroke-miterlimit", "stroke-dasharray", "stroke-dashoffset", "clip-path", "display", "visibility", "stop-color", "stop-opacity",
        };

        // the element's style values: its attributes, then the sheet's rules that match it (by specificity, then order),
        // then its style attribute
        private Dictionary<string, string> Values(XElement e)
        {
            var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string key in Properties)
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
            foreach (string key in values.Where(p => p.Value == "inherit").Select(p => p.Key).ToList()) values.Remove(key);
            return values;
        }

        private Style Read(XElement e, Style s, out bool hidden)
        {
            Dictionary<string, string> values = Values(e);
            string x;
            hidden = (values.TryGetValue("display", out x) && x == "none") || (values.TryGetValue("visibility", out x) && (x == "hidden" || x == "collapse"));
            if (values.TryGetValue("fill", out x)) s.Fill = x;
            if (values.TryGetValue("stroke", out x)) s.Stroke = x;
            if (values.TryGetValue("stroke-width", out x)) s.StrokeWidth = Length(x, s.StrokeWidth);
            if (values.TryGetValue("opacity", out x)) s.Opacity *= Math.Max(0, Math.Min(1, Length(x, 1)));
            if (values.TryGetValue("fill-opacity", out x)) s.FillOpacity = Math.Max(0, Math.Min(1, Length(x, 1)));
            if (values.TryGetValue("stroke-opacity", out x)) s.StrokeOpacity = Math.Max(0, Math.Min(1, Length(x, 1)));
            if (values.TryGetValue("fill-rule", out x)) s.FillRule = x;
            if (values.TryGetValue("stroke-linecap", out x)) s.Cap = x;
            if (values.TryGetValue("stroke-linejoin", out x)) s.Join = x;
            if (values.TryGetValue("stroke-miterlimit", out x)) s.MiterLimit = Math.Max(1, Length(x, 4));
            if (values.TryGetValue("stroke-dasharray", out x)) s.Dash = x;
            if (values.TryGetValue("stroke-dashoffset", out x)) s.DashOffset = Length(x, 0);
            if (values.TryGetValue("clip-path", out x) && x != "none") s.ClipPath = x;
            return s;
        }

        private static SKStrokeCap Cap(string s) { return s == "round" ? SKStrokeCap.Round : s == "square" ? SKStrokeCap.Square : SKStrokeCap.Butt; }

        private static SKStrokeJoin Join(string s) { return s == "round" ? SKStrokeJoin.Round : s == "bevel" ? SKStrokeJoin.Bevel : SKStrokeJoin.Miter; }

        // ---- colors ----

        private static readonly Dictionary<string, SKColor> Named = BuildNames();

        // CSS's names: SkiaSharp has them (as .NET's colors), with the spellings it lacks
        private static Dictionary<string, SKColor> BuildNames()
        {
            var names = new Dictionary<string, SKColor>(StringComparer.OrdinalIgnoreCase);
            foreach (FieldInfo f in typeof(SKColors).GetFields(BindingFlags.Public | BindingFlags.Static))
                if (f.FieldType == typeof(SKColor)) names[f.Name] = (SKColor)f.GetValue(null);
            foreach (string gray in names.Keys.Where(k => k.IndexOf("gray", StringComparison.OrdinalIgnoreCase) >= 0).ToList())
                names[gray.Replace("gray", "grey").Replace("Gray", "Grey")] = names[gray];
            names["green"] = new SKColor(0, 128, 0);
            names["rebeccapurple"] = new SKColor(0x66, 0x33, 0x99);
            names["transparent"] = SKColors.Transparent;
            return names;
        }

        /// <summary>A CSS color: #rgb, #rgba, #rrggbb, #rrggbbaa, rgb(), rgba(), hsl(), hsla() or a name; null otherwise.</summary>
        internal static SKColor? ParseColor(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return null;
            string v = value.Trim();
            int bang = v.IndexOf('!');
            if (bang > 0) v = v.Substring(0, bang).Trim();   // !important
            if (v.StartsWith("#"))
            {
                string hex = v.Substring(1);
                if (hex.Length == 3 || hex.Length == 4) hex = string.Concat(hex.Select(ch => new string(ch, 2)));
                uint n;
                if ((hex.Length != 6 && hex.Length != 8) || !uint.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out n)) return null;
                if (hex.Length == 6) return new SKColor((byte)(n >> 16), (byte)(n >> 8), (byte)n);
                return new SKColor((byte)(n >> 24), (byte)(n >> 16), (byte)(n >> 8), (byte)n);   // CSS: the alpha last
            }
            int open = v.IndexOf('(');
            if (open > 0 && v.EndsWith(")"))
            {
                string fn = v.Substring(0, open).Trim().ToLowerInvariant();
                string[] args = v.Substring(open + 1, v.Length - open - 2).Split(new[] { ',', ' ', '/' }, StringSplitOptions.RemoveEmptyEntries);
                if (args.Length < 3) return null;
                Func<string, float, float> number = (a, full) => a.EndsWith("%") ? Length(a, 0) * full : Length(a, 0);
                float alpha = args.Length > 3 ? Math.Max(0, Math.Min(1, number(args[3], 1))) : 1;
                if (fn == "rgb" || fn == "rgba")
                    return new SKColor(Byte(number(args[0], 255)), Byte(number(args[1], 255)), Byte(number(args[2], 255)), Byte(alpha * 255));
                if (fn == "hsl" || fn == "hsla")
                {
                    float h = Length(args[0], 0), s = Length(args[1], 0), l = Length(args[2], 0);
                    if (!args[1].EndsWith("%")) s /= 100;
                    if (!args[2].EndsWith("%")) l /= 100;
                    SKColor c = SKColor.FromHsl(((h % 360) + 360) % 360, Math.Max(0, Math.Min(1, s)) * 100, Math.Max(0, Math.Min(1, l)) * 100);
                    return c.WithAlpha(Byte(alpha * 255));
                }
                return null;
            }
            SKColor named;
            return Named.TryGetValue(v, out named) ? named : (SKColor?)null;
        }

        // ---- numbers ----

        // a number with its unit (px, pt, pc, mm, cm, in, em, ex), in pixels; a percentage as a fraction
        private static float Length(string s, float fallback)
        {
            if (string.IsNullOrWhiteSpace(s)) return fallback;
            s = s.Trim();
            int end = 0;
            while (end < s.Length && (char.IsDigit(s[end]) || s[end] == '.' || s[end] == '-' || s[end] == '+'
                   || ((s[end] == 'e' || s[end] == 'E') && end + 1 < s.Length && (char.IsDigit(s[end + 1]) || s[end + 1] == '-' || s[end + 1] == '+')))) end++;
            float v;
            if (!float.TryParse(s.Substring(0, end), NumberStyles.Float, CultureInfo.InvariantCulture, out v)) return fallback;
            switch (s.Substring(end).Trim().ToLowerInvariant())
            {
                case "%": return v / 100;
                case "pt": return v * 96 / 72;
                case "pc": return v * 16;
                case "mm": return v * 96 / 25.4f;
                case "cm": return v * 96 / 2.54f;
                case "in": return v * 96;
                case "em": return v * 16;
                case "ex": return v * 8;
                default: return v;
            }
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
