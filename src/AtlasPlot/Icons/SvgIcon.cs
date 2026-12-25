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
    /// <item>the shapes (path, rect, circle, ellipse, line, polyline, polygon), groups, links, <c>switch</c> (its first
    /// child), nested svg elements, and <c>use</c> of a shape, a group or a <c>symbol</c>, with their transforms;</item>
    /// <item>fill and stroke: colors (hex with 3, 4, 6 or 8 digits, <c>rgb()</c>, <c>rgba()</c>, <c>hsl()</c>, the CSS
    /// names, <c>currentColor</c>, <c>none</c>), linear and radial gradients and patterns (<c>url(#id)</c>, with a
    /// fallback color, their units, transforms, spread, and what they take from the ones they refer to), opacities,
    /// width, caps, joins, miter limit, dashes, the fill rule, and markers (arrow heads) at the vertices;</item>
    /// <item>text and tspan: font family, size, weight and style, <c>text-anchor</c>, x, y, dx and dy;</item>
    /// <item>the opacity of a group (drawn as one layer), <c>clip-path</c>, masks (luminance and alpha), filters
    /// (feGaussianBlur, feOffset, feDropShadow, feFlood, feMerge, feComposite, feBlend, feColorMatrix), embedded
    /// images (<c>data:</c> URLs), <c>display</c> and <c>visibility</c>;</item>
    /// <item>the style: attributes, the <c>style</c> attribute, and <c>&lt;style&gt;</c> sheets as design tools
    /// export them (rules for tags, <c>.classes</c>, <c>#ids</c>, compound, descendant and child selectors, comma lists,
    /// <c>@media</c> blocks), which win over the attributes by their specificity and lose to the <c>style</c> attribute
    /// unless <c>!important</c>, as in a browser; <c>color</c>, which <c>currentColor</c> then is (but not as an attribute of
    /// the outer svg element: the control gives that one).</item>
    /// </list>
    /// <see cref="WithColor"/> and <see cref="WithStyle"/> make a copy in other colors, and
    /// <see cref="IconSource.WithOverlay"/> puts a badge on it. Text along a path, other filter primitives and scripts are not drawn.
    /// </summary>
    public sealed class SvgIcon : IconSource
    {
        // its fields are made before the constructor of IconSource runs: the native Skia of .NET Framework first
        static SvgIcon() { Skia.NativeSkia.EnsureLoaded(); }

        private const string XLink = "http://www.w3.org/1999/xlink";

        /// <summary>What fills or strokes a shape: a color (or the icon's color), a gradient or a pattern.</summary>
        private sealed class Ink
        {
            public SKColor Color;
            public bool Current;
            public SKShader Shader;
            public float Alpha = 1;   // of a pattern (a gradient has it in its stops)
        }

        // what is drawn, in drawing (viewBox) coordinates
        private abstract class Node
        {
            public SKPath Clip;
        }

        private sealed class Group : Node
        {
            public readonly List<Node> Children = new List<Node>();
            public float Opacity = 1;
            public SKImageFilter Filter;
            public List<Node> Mask;
            public bool MaskAlpha;
        }

        private sealed class Shape : Node
        {
            public SKPath Path;
            public Ink Fill, Stroke;
            public float StrokeWidth, MiterLimit = 4, DashOffset;
            public float[] Dash;
            public SKStrokeCap Cap;
            public SKStrokeJoin Join;
        }

        private sealed class Picture : Node
        {
            public SKImage Image;
            public SKRect Rect;
            public SKMatrix Matrix;
            public float Opacity = 1;
        }

        private sealed class TextRun
        {
            public string Text;
            public float X, Y;
            public SKTypeface Typeface;
            public float Size;
            public Ink Fill, Stroke;
            public float StrokeWidth;
        }

        private sealed class Text : Node
        {
            public SKMatrix Matrix;
            public readonly List<TextRun> Runs = new List<TextRun>();
        }

        private sealed class Style
        {
            public string Fill = "black", Stroke = "none", FillRule = "nonzero", Cap = "butt", Join = "miter", Dash = "none";
            public string FontFamily = "sans-serif", FontWeight = "normal", FontStyle = "normal", TextAnchor = "start";
            public string MarkerStart, MarkerMid, MarkerEnd;
            public string Color;          // what currentColor is; null: the color the icon is drawn with
            public bool Visible = true;
            public float StrokeWidth = 1, FillOpacity = 1, StrokeOpacity = 1, MiterLimit = 4, DashOffset, FontSize = 16;
            // not inherited: they apply to the element they are on
            public string ClipPath, Filter, Mask;
            public float Opacity = 1;

            public Style Inherit()
            {
                var s = (Style)MemberwiseClone();
                s.ClipPath = s.Filter = s.Mask = null;
                s.Opacity = 1;
                return s;
            }
        }

        private readonly List<Node> nodes = new List<Node>();
        private SKRect viewBox;
        private SKSize naturalSize;
        private readonly List<CssRule> rules = new List<CssRule>();
        private readonly Dictionary<string, XElement> ids = new Dictionary<string, XElement>(StringComparer.Ordinal);

        private bool measuring;       // while reading a group only for its box (BoxOf)
        private float? grays;         // while reading the drawing of a disabled control: the gray of black (see IconSource)
        private SvgIcon disabled;     // that drawing, read when first drawn
        private float disabledBlack;

        /// <summary>An icon from SVG text (a whole &lt;svg&gt; document).</summary>
        public SvgIcon(string svg) : this(svg, null) { }

        private SvgIcon(string svg, float? grays)
        {
            Svg = svg ?? throw new ArgumentNullException(nameof(svg));
            this.grays = grays;
            XElement root = XDocument.Parse(svg, LoadOptions.PreserveWhitespace).Root;
            if (root == null || root.Name.LocalName != "svg") throw new FormatException("an <svg> element was expected");
            viewBox = ReadViewBox(root);
            naturalSize = new SKSize(Size((string)root.Attribute("width"), viewBox.Width), Size((string)root.Attribute("height"), viewBox.Height));
            foreach (XElement sheet in root.DescendantsAndSelf().Where(x => x.Name.LocalName == "style"))
                CssRule.Parse(sheet.Value, rules);
            foreach (XElement e in root.DescendantsAndSelf())
            {
                string id = (string)e.Attribute("id");
                if (!string.IsNullOrEmpty(id) && !ids.ContainsKey(id)) ids[id] = e;
            }
            Walk(root, new Style(), SKMatrix.Identity, nodes, 0, true);
        }

        /// <summary>The SVG text.</summary>
        public string Svg { get; private set; }

        /// <summary>
        /// A copy of the icon with a color replaced: every fill, stroke and gradient stop written as
        /// <paramref name="from"/>, however it is spelled ("red", "#f00", "rgb(255, 0, 0)"), is <paramref name="to"/>. The
        /// alphas are not compared: a half transparent part stays so. Black is also the parts with no fill of their own.
        /// <c>currentColor</c>, masks and shadows stay as they are. This icon does not change; <see cref="Svg"/> of the copy
        /// has the new colors.
        /// </summary>
        public SvgIcon WithColor(Color from, Color to)
        {
            XDocument document = XDocument.Parse(Svg, LoadOptions.PreserveWhitespace);
            foreach (XElement e in document.Root.DescendantsAndSelf().ToList())
            {
                string name = e.Name.LocalName;
                if (name == "style") e.Value = Recolor(e.Value, from, to);
                if (e.AncestorsAndSelf().Any(a => a.Name.LocalName == "mask")) continue;   // its colors say how much is kept
                foreach (string property in Recolored)
                {
                    XAttribute a = e.Attribute(property);
                    if (a != null) a.Value = Recolor(a.Value, from, to, a.Value);
                }
                XAttribute style = e.Attribute("style");
                if (style != null) style.Value = Recolor(style.Value, from, to);
            }
            if (from.R == 0 && from.G == 0 && from.B == 0)
            {
                // the initial values that are black, written where they start
                string color = Hex(to, 255);
                foreach (XElement e in document.Root.DescendantsAndSelf())
                {
                    string name = e.Name.LocalName;
                    if (name == "mask" && e.Attribute("fill") == null) e.SetAttributeValue("fill", "#000000");
                    if (e.AncestorsAndSelf().Any(a => a.Name.LocalName == "mask")) continue;
                    if ((e == document.Root || name == "marker" || name == "pattern") && e.Attribute("fill") == null) e.SetAttributeValue("fill", color);
                    if (name == "stop" && e.Attribute("stop-color") == null) e.SetAttributeValue("stop-color", color);
                }
            }
            return Copy(document);
        }

        /// <summary>
        /// A copy of the icon with a style sheet added after its own: <c>.cls-1 { fill: #e33 } #badge { display: none }</c>.
        /// Its rules win over the attributes, and over the icon's own rules as specific as them; a declaration with
        /// <c>!important</c> also wins over a <c>style</c> attribute, as in a browser. <c>svg { color: #e33 }</c> sets what
        /// <c>currentColor</c> is. This icon does not change; <see cref="Svg"/> of the copy has the sheet.
        /// </summary>
        public SvgIcon WithStyle(string css)
        {
            if (css == null) throw new ArgumentNullException(nameof(css));
            XDocument document = XDocument.Parse(Svg, LoadOptions.PreserveWhitespace);
            document.Root.Add(new XElement(document.Root.Name.Namespace + "style", css));
            return Copy(document);
        }

        private SvgIcon Copy(XDocument document)
        {
            return new SvgIcon(document.ToString(SaveOptions.DisableFormatting)) { Monochrome = Monochrome, Stretch = Stretch };
        }

        private static readonly string[] Recolored = { "fill", "stroke", "stop-color", "color" };

        private static readonly System.Text.RegularExpressions.Regex ColorDeclaration =
            new System.Text.RegularExpressions.Regex(@"(?<=(?:^|[;{\s/])(?:fill|stroke|stop-color|color)\s*:\s*)[^;}!]+", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        // the declarations of a style sheet or attribute
        private static string Recolor(string css, Color from, Color to)
        {
            return ColorDeclaration.Replace(css, m => Recolor(m.Value, from, to, m.Value));
        }

        // a value, or "other" when it is not the color looked for
        private static string Recolor(string value, Color from, Color to, string other)
        {
            SKColor? c = ParseColor(value);
            return c.HasValue && c.Value.Red == from.R && c.Value.Green == from.G && c.Value.Blue == from.B ? Hex(to, c.Value.Alpha) : other;
        }

        private static string Hex(Color c, byte alpha)
        {
            int a = c.A * alpha / 255;
            string rgb = "#" + c.R.ToString("x2") + c.G.ToString("x2") + c.B.ToString("x2");
            return a == 255 ? rgb : rgb + a.ToString("x2");
        }

        /// <summary>The drawing's own rectangle (its viewBox, or its width and height).</summary>
        public SKRect ViewBox { get { return viewBox; } }

        /// <inheritdoc/>
        public override float AspectRatio { get { return viewBox.Height > 0 ? viewBox.Width / viewBox.Height : 1; } }

        /// <summary>The drawing's width and height (its viewBox's size when it has no width and height).</summary>
        public override SKSize NaturalSize { get { return naturalSize; } }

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
            foreach (Node n in nodes) Draw(canvas, n, tint);
            if (Monochrome) canvas.Restore();
            canvas.Restore();
        }

        /// <inheritdoc/>
        protected override void DrawDisabled(SKCanvas canvas, SKRect rect, Color color)
        {
            // the same drawing with every color but currentColor turned gray: still vector shapes
            float black = DisabledBlack(color);
            if (disabled == null || disabledBlack != black)
            {
                disabled = new SvgIcon(Svg, black);
                disabledBlack = black;
            }
            disabled.DrawFitted(canvas, rect, color);
        }

        // a color of the drawing, as it is painted
        private SKColor Own(SKColor c) { return grays.HasValue ? Disabled(c, grays.Value) : c; }

        private static void Draw(SKCanvas canvas, Node node, SKColor tint)
        {
            if (node.Clip != null)
            {
                canvas.Save();
                canvas.ClipPath(node.Clip, SKClipOperation.Intersect, true);
            }
            var group = node as Group;
            var shape = node as Shape;
            var picture = node as Picture;
            var text = node as Text;
            if (group != null)
            {
                bool layer = group.Opacity < 1 || group.Filter != null || group.Mask != null;
                if (layer)
                    using (var paint = new SKPaint { Color = SKColors.Black.WithAlpha(Byte(255 * group.Opacity)), ImageFilter = group.Filter })
                        canvas.SaveLayer(paint);
                foreach (Node child in group.Children) Draw(canvas, child, tint);
                if (group.Mask != null)
                {
                    // the mask's luminance (or alpha) keeps that much of what was drawn
                    using (var paint = new SKPaint { BlendMode = SKBlendMode.DstIn, ColorFilter = group.MaskAlpha ? null : SKColorFilter.CreateLumaColor() })
                        canvas.SaveLayer(paint);
                    foreach (Node m in group.Mask) Draw(canvas, m, tint);
                    canvas.Restore();
                }
                if (layer) canvas.Restore();
            }
            else if (shape != null)
            {
                if (shape.Fill != null)
                    using (SKPaint fill = Paint(shape.Fill, tint))
                    {
                        fill.Style = SKPaintStyle.Fill;
                        canvas.DrawPath(shape.Path, fill);
                    }
                if (shape.Stroke != null && shape.StrokeWidth > 0)
                    using (SKPaint stroke = Paint(shape.Stroke, tint))
                    {
                        stroke.Style = SKPaintStyle.Stroke;
                        stroke.StrokeWidth = shape.StrokeWidth;
                        stroke.StrokeCap = shape.Cap;
                        stroke.StrokeJoin = shape.Join;
                        stroke.StrokeMiter = shape.MiterLimit;
                        if (shape.Dash != null) stroke.PathEffect = SKPathEffect.CreateDash(shape.Dash, shape.DashOffset);
                        canvas.DrawPath(shape.Path, stroke);
                    }
            }
            else if (picture != null)
            {
                canvas.Save();
                canvas.Concat(ref picture.Matrix);
                using (var paint = new SKPaint { IsAntialias = true, FilterQuality = SKFilterQuality.High, Color = SKColors.Black.WithAlpha(Byte(255 * picture.Opacity)) })
                    canvas.DrawImage(picture.Image, picture.Rect, paint);
                canvas.Restore();
            }
            else if (text != null)
            {
                canvas.Save();
                canvas.Concat(ref text.Matrix);
                foreach (TextRun run in text.Runs)
                {
                    if (run.Fill != null)
                        using (SKPaint paint = Paint(run.Fill, tint))
                        {
                            paint.Typeface = run.Typeface;
                            paint.TextSize = run.Size;
                            canvas.DrawText(run.Text, run.X, run.Y, paint);
                        }
                    if (run.Stroke != null && run.StrokeWidth > 0)
                        using (SKPaint paint = Paint(run.Stroke, tint))
                        {
                            paint.Typeface = run.Typeface;
                            paint.TextSize = run.Size;
                            paint.Style = SKPaintStyle.Stroke;
                            paint.StrokeWidth = run.StrokeWidth;
                            canvas.DrawText(run.Text, run.X, run.Y, paint);
                        }
                }
                canvas.Restore();
            }
            if (node.Clip != null) canvas.Restore();
        }

        // currentColor takes the color, with the part's own opacity
        private static SKPaint Paint(Ink ink, SKColor tint)
        {
            var paint = new SKPaint { IsAntialias = true };
            if (ink.Shader != null) { paint.Shader = ink.Shader; paint.Color = SKColors.Black.WithAlpha(Byte(255 * ink.Alpha)); }
            else paint.Color = ink.Current ? tint.WithAlpha((byte)(tint.Alpha * ink.Color.Alpha / 255)) : ink.Color;
            return paint;
        }

        private static byte Byte(float v) { return (byte)Math.Max(0, Math.Min(255, Math.Round(v))); }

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
            "symbol", "filter", "marker", "script", "foreignObject",
        };

        // the element, and what is inside it, as nodes added to "into"
        private void Walk(XElement e, Style inherited, SKMatrix matrix, List<Node> into, int depth, bool root = false, bool measured = false)
        {
            string name = e.Name.LocalName;
            if (NotDrawn.Contains(name) || depth > 24) return;
            bool hidden;
            Style s = Read(e, inherited.Inherit(), out hidden);
            if (hidden) return;
            if (measuring) s.ClipPath = s.Filter = s.Mask = null;   // they do not change the box
            string transform = (string)e.Attribute("transform");
            if (transform != null && !measured) matrix = SKMatrix.Concat(matrix, Transform(transform));

            SKPath path = ShapeOf(e, name);
            SKRect box = path != null ? path.TightBounds : SKRect.Empty;   // the curves', not their control points'
            if (path == null && (InBox(s.ClipPath, "clipPathUnits") || InBox(s.Mask, "maskContentUnits"))) box = BoxOf(e, inherited, depth, root);
            SKPath clip = s.ClipPath != null ? ClipPathOf(s.ClipPath, matrix, box) : null;
            SKImageFilter filter = s.Filter != null ? FilterOf(s.Filter, matrix) : null;
            XElement mask = s.Mask != null ? Referenced(s.Mask) : null;
            if (mask != null && mask.Name.LocalName != "mask") mask = null;
            bool container = path == null && name != "image" && name != "text";

            // a group of its own for what applies to the element as a whole: its opacity (as one layer), filter, mask
            List<Node> target = into;
            float opacity = s.Opacity;
            if (filter != null || mask != null || (container && opacity < 1))
            {
                var group = new Group { Opacity = opacity, Filter = filter, Clip = clip };
                if (mask != null) group.Mask = MaskOf(mask, matrix, box, out group.MaskAlpha);
                into.Add(group);
                target = group.Children;
                clip = null;
                opacity = 1;
            }
            else if (container && clip != null)
            {
                var group = new Group { Clip = clip };
                into.Add(group);
                target = group.Children;
                clip = null;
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
                XElement used = Referenced(Href(e));
                if (used == null || used.AncestorsAndSelf().Contains(e)) return;
                SKMatrix at = SKMatrix.Concat(matrix, SKMatrix.CreateTranslation(Length((string)e.Attribute("x"), 0), Length((string)e.Attribute("y"), 0)));
                if (used.Name.LocalName == "symbol")
                {
                    // a symbol: its children, its viewBox fitted into the use's width and height
                    SKRect inner = ReadViewBox(used);
                    float w = Size((string)e.Attribute("width"), inner.Width), h = Size((string)e.Attribute("height"), inner.Height);
                    SKMatrix fit = SKMatrix.Concat(at, Fit(inner, SKRect.Create(0, 0, w, h)));
                    bool symbolHidden;
                    Style symbolStyle = Read(used, s.Inherit(), out symbolHidden);
                    if (!symbolHidden)
                        foreach (XElement child in used.Elements()) Walk(child, symbolStyle, fit, target, depth + 1);
                }
                else Walk(used, s, at, target, depth + 1);
                return;
            }
            else if (name == "image")
            {
                if (s.Visible || measuring) AddImage(e, opacity, matrix, clip, target);
                return;
            }
            else if (name == "text")
            {
                AddText(e, s, opacity, matrix, clip, target);
                return;
            }
            else if (name == "switch")
            {
                // the first child it can show (no feature is tested)
                XElement first = e.Elements().FirstOrDefault(c => !NotDrawn.Contains(c.Name.LocalName));
                if (first != null) Walk(first, s, matrix, target, depth + 1);
                return;
            }

            if (path != null)
            {
                if (!s.Visible && !measuring) return;
                path.FillType = s.FillRule == "evenodd" ? SKPathFillType.EvenOdd : SKPathFillType.Winding;
                var local = new SKPath(path);
                path.Transform(matrix);
                float scale = Scale(matrix);
                Ink fill = name == "line" ? null : InkOf(Paint(s.Fill, s), opacity * s.FillOpacity, box, matrix, depth);   // a line has no inside
                Ink stroke = InkOf(Paint(s.Stroke, s), opacity * s.StrokeOpacity, box, matrix, depth);
                target.Add(new Shape
                {
                    Path = path, Fill = fill, Stroke = stroke, StrokeWidth = s.StrokeWidth * scale, Cap = Cap(s.Cap), Join = Join(s.Join),
                    MiterLimit = s.MiterLimit, Dash = Dashes(s.Dash, scale), DashOffset = s.DashOffset * scale, Clip = clip,
                });
                if (measuring) return;
                if (name == "path" || name == "line" || name == "polyline" || name == "polygon")
                    AddMarkers(local, s, matrix, target, depth, name == "polygon");
                return;
            }
            foreach (XElement child in e.Elements()) Walk(child, s, matrix, target, depth);
        }

        // whether a clip path or mask has its content in fractions of the box of the element that uses it
        private bool InBox(string reference, string units)
        {
            XElement e = reference != null ? Referenced(reference) : null;
            return e != null && (string)e.Attribute(units) == "objectBoundingBox";
        }

        // the box of a group, text, image or use, in its own coordinates: around the shapes in it, without their strokes
        private SKRect BoxOf(XElement e, Style inherited, int depth, bool root)
        {
            var content = new List<Node>();
            measuring = true;
            try { Walk(e, inherited, SKMatrix.Identity, content, depth, root, true); }
            finally { measuring = false; }
            SKRect box = SKRect.Empty;
            bool any = false;
            Action<SKRect> add = r =>
            {
                if (any) box = new SKRect(Math.Min(box.Left, r.Left), Math.Min(box.Top, r.Top), Math.Max(box.Right, r.Right), Math.Max(box.Bottom, r.Bottom));
                else box = r;
                any = true;
            };
            Action<List<Node>> visit = null;
            visit = nodes =>
            {
                foreach (Node node in nodes)
                {
                    var shape = node as Shape;
                    var picture = node as Picture;
                    var text = node as Text;
                    var group = node as Group;
                    if (shape != null) add(shape.Path.TightBounds);
                    else if (picture != null) add(picture.Matrix.MapRect(picture.Rect));
                    else if (group != null) visit(group.Children);
                    else if (text != null)
                        foreach (TextRun run in text.Runs)
                            add(text.Matrix.MapRect(SKRect.Create(run.X, run.Y - run.Size, Measure(run), run.Size * 1.2f)));
                }
            };
            visit(content);
            return box;
        }

        private static float Scale(SKMatrix m)
        {
            float scale = (float)Math.Sqrt(Math.Abs(m.ScaleX * m.ScaleY - m.SkewX * m.SkewY));
            return scale > 0 ? scale : 1;
        }

        // the viewBox of a nested drawing, symbol or marker into a rectangle, keeping its proportions, centered (xMidYMid meet)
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
            if (r.StartsWith("url(", StringComparison.OrdinalIgnoreCase))
            {
                int close = r.IndexOf(')');
                r = r.Substring(4, (close < 0 ? r.Length : close) - 4).Trim().Trim('\'', '"');
            }
            if (!r.StartsWith("#")) return null;
            XElement found;
            return ids.TryGetValue(r.Substring(1), out found) ? found : null;
        }

        // an attribute of a gradient or pattern, or of the ones it refers to (href), as they inherit it
        private string Inherited(XElement e, string name)
        {
            for (int i = 0; e != null && i < 8; i++, e = Referenced(Href(e)))
            {
                string v = (string)e.Attribute(name);
                if (v != null) return v;
            }
            return null;
        }

        private void AddImage(XElement e, float opacity, SKMatrix matrix, SKPath clip, List<Node> into)
        {
            string href = Href(e);
            if (href == null || !href.StartsWith("data:", StringComparison.OrdinalIgnoreCase)) return;
            int comma = href.IndexOf(',');
            if (comma < 0 || href.Substring(0, comma).IndexOf("base64", StringComparison.OrdinalIgnoreCase) < 0) return;
            SKImage image;
            try { image = SKImage.FromEncodedData(Convert.FromBase64String(href.Substring(comma + 1).Trim())); }
            catch (FormatException) { return; }
            if (image == null) return;
            if (grays.HasValue) image = Disabled(image, grays.Value);
            float w = Size((string)e.Attribute("width"), image.Width), h = Size((string)e.Attribute("height"), image.Height);
            SKRect area = SKRect.Create(Length((string)e.Attribute("x"), 0), Length((string)e.Attribute("y"), 0), w, h);
            // its proportions kept, centered, as preserveAspectRatio's default
            SKMatrix fit = Fit(SKRect.Create(0, 0, image.Width, image.Height), area);
            SKRect placed = fit.MapRect(SKRect.Create(0, 0, image.Width, image.Height));
            into.Add(new Picture { Image = image, Rect = placed, Matrix = matrix, Opacity = opacity, Clip = clip });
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
                SKPath p = ShapeOf(shape, shape.Name.LocalName);
                if (p == null) continue;
                bool hidden;
                Style s = Read(shape, new Style(), out hidden);
                if (hidden || !s.Visible) continue;
                string rule;
                p.FillType = Values(shape).TryGetValue("clip-rule", out rule) && rule == "evenodd" ? SKPathFillType.EvenOdd : SKPathFillType.Winding;
                if (child != shape)
                    p.Transform(SKMatrix.CreateTranslation(Length((string)child.Attribute("x"), 0), Length((string)child.Attribute("y"), 0)));
                string t = (string)shape.Attribute("transform");
                if (t != null) p.Transform(Transform(t));
                if (child != shape && (string)child.Attribute("transform") != null) p.Transform(Transform((string)child.Attribute("transform")));
                SKPath union = clip.IsEmpty ? null : clip.Op(p, SKPathOp.Union);
                clip = union ?? (clip.IsEmpty ? p : clip);
            }
            SKMatrix m = matrix;
            if ((string)element.Attribute("clipPathUnits") == "objectBoundingBox" && box.Width > 0 && box.Height > 0)
                m = SKMatrix.Concat(m, BoxMatrix(box));
            string own = (string)element.Attribute("transform");
            if (own != null) m = SKMatrix.Concat(m, Transform(own));
            clip.Transform(m);
            return clip;
        }

        private static SKMatrix BoxMatrix(SKRect box)
        {
            return SKMatrix.Concat(SKMatrix.CreateTranslation(box.Left, box.Top), SKMatrix.CreateScale(box.Width, box.Height));
        }

        // a mask's content, drawn where the element is (its units: objectBoundingBox or userSpaceOnUse)
        private List<Node> MaskOf(XElement mask, SKMatrix matrix, SKRect box, out bool alpha)
        {
            var content = new List<Node>();
            string type;
            alpha = Values(mask).TryGetValue("mask-type", out type) && type == "alpha";
            SKMatrix m = matrix;
            if ((string)mask.Attribute("maskContentUnits") == "objectBoundingBox" && box.Width > 0 && box.Height > 0)
                m = SKMatrix.Concat(m, BoxMatrix(box));
            bool hidden;
            Style s = Read(mask, new Style(), out hidden);
            // the colors of a mask say how much is kept: they stay
            float? outside = grays;
            grays = null;
            foreach (XElement child in mask.Elements()) Walk(child, s, m, content, 1);
            grays = outside;
            return content;
        }

        // ---- markers: arrow heads and dots at the vertices of a path ----

        private struct Vertex
        {
            public SKPoint Point;
            public float In, Out;   // directions, in degrees, of the segments that end and start there
            public bool HasIn, HasOut;
        }

        private void AddMarkers(SKPath local, Style s, SKMatrix matrix, List<Node> into, int depth, bool closed)
        {
            if (s.MarkerStart == null && s.MarkerMid == null && s.MarkerEnd == null) return;
            List<Vertex> vertices = Vertices(local);
            if (vertices.Count == 0) return;
            for (int i = 0; i < vertices.Count; i++)
            {
                string reference = i == 0 ? s.MarkerStart : i == vertices.Count - 1 ? s.MarkerEnd : s.MarkerMid;
                XElement marker = Referenced(reference);
                if (marker == null || marker.Name.LocalName != "marker") continue;
                Vertex v = vertices[i];
                float angle;
                string orient = ((string)marker.Attribute("orient") ?? "0").Trim();
                if (orient == "auto" || orient == "auto-start-reverse")
                {
                    if (v.HasIn && v.HasOut) angle = Bisect(v.In, v.Out);
                    else angle = v.HasOut ? v.Out : v.In;
                    if (orient == "auto-start-reverse" && i == 0) angle += 180;
                }
                else angle = Length(orient.Replace("deg", ""), 0);
                SKRect inner = ReadViewBox(marker);
                bool hasViewBox = marker.Attribute("viewBox") != null;
                float mw = Size((string)marker.Attribute("markerWidth"), 3), mh = Size((string)marker.Attribute("markerHeight"), 3);
                SKMatrix fit = hasViewBox ? Fit(inner, SKRect.Create(0, 0, mw, mh)) : SKMatrix.Identity;
                SKPoint reference0 = fit.MapPoint(Length((string)marker.Attribute("refX"), 0), Length((string)marker.Attribute("refY"), 0));
                float unit = (string)marker.Attribute("markerUnits") == "userSpaceOnUse" ? 1 : s.StrokeWidth;
                SKMatrix m = matrix;
                m = SKMatrix.Concat(m, SKMatrix.CreateTranslation(v.Point.X, v.Point.Y));
                m = SKMatrix.Concat(m, SKMatrix.CreateRotationDegrees(angle));
                m = SKMatrix.Concat(m, SKMatrix.CreateScale(unit, unit));
                m = SKMatrix.Concat(m, SKMatrix.CreateTranslation(-reference0.X, -reference0.Y));
                m = SKMatrix.Concat(m, fit);
                bool hidden;
                Style markerStyle = Read(marker, new Style(), out hidden);
                if (hidden) continue;
                var group = new Group();
                foreach (XElement child in marker.Elements()) Walk(child, markerStyle, m, group.Children, depth + 1);
                into.Add(group);
            }
        }

        private static float Bisect(float a, float b)
        {
            float d = b - a;
            while (d > 180) d -= 360;
            while (d < -180) d += 360;
            return a + d / 2;
        }

        private static float Direction(SKPoint from, SKPoint to)
        {
            return (float)(Math.Atan2(to.Y - from.Y, to.X - from.X) * 180 / Math.PI);
        }

        // the vertices of a path (where its segments start and end), with the directions there
        private static List<Vertex> Vertices(SKPath path)
        {
            var list = new List<Vertex>();
            using (SKPath.RawIterator it = path.CreateRawIterator())
            {
                var pts = new SKPoint[4];
                SKPathVerb verb;
                SKPoint start = SKPoint.Empty;
                while ((verb = it.Next(pts)) != SKPathVerb.Done)
                {
                    switch (verb)
                    {
                        case SKPathVerb.Move:
                            start = pts[0];
                            list.Add(new Vertex { Point = pts[0] });
                            break;
                        case SKPathVerb.Line:
                        case SKPathVerb.Quad:
                        case SKPathVerb.Conic:
                        case SKPathVerb.Cubic:
                        {
                            int n = verb == SKPathVerb.Line ? 1 : verb == SKPathVerb.Cubic ? 3 : 2;
                            SKPoint from = pts[0], first = pts[1], last = pts[n - 1 >= 1 ? n - 1 : 0], end = pts[n];
                            if (first == from) first = n > 1 ? pts[2] : end;
                            if (last == end) last = n > 1 ? pts[n - 2 >= 0 ? n - 2 : 0] : from;
                            if (list.Count > 0)
                            {
                                Vertex prev = list[list.Count - 1];
                                prev.Out = Direction(from, first);
                                prev.HasOut = true;
                                list[list.Count - 1] = prev;
                            }
                            list.Add(new Vertex { Point = end, In = Direction(last, end), HasIn = true });
                            break;
                        }
                        case SKPathVerb.Close:
                            if (list.Count > 0 && list[list.Count - 1].Point != start)
                            {
                                Vertex prev = list[list.Count - 1];
                                prev.Out = Direction(prev.Point, start);
                                prev.HasOut = true;
                                list[list.Count - 1] = prev;
                                list.Add(new Vertex { Point = start, In = Direction(prev.Point, start), HasIn = true });
                            }
                            break;
                    }
                }
            }
            return list;
        }

        // ---- paints ----

        private static bool IsCurrentColor(string value) { return value != null && value.Trim().Equals("currentColor", StringComparison.OrdinalIgnoreCase); }

        // a fill or stroke of a style, its currentColor replaced by the color property where the drawing sets it
        private static string Paint(string value, Style s) { return s.Color != null && IsCurrentColor(value) ? s.Color : value; }

        // a color, currentColor, a gradient or a pattern (url(#id), with a color after it for when the reference fails), or none
        private Ink InkOf(string value, float opacity, SKRect box, SKMatrix matrix, int depth)
        {
            if (measuring || string.IsNullOrWhiteSpace(value)) return null;
            value = value.Trim();
            if (value == "none") return null;
            if (value.StartsWith("url(", StringComparison.OrdinalIgnoreCase))
            {
                int close = value.IndexOf(')');
                string fallback = close >= 0 ? value.Substring(close + 1).Trim() : "";
                XElement target = Referenced(close >= 0 ? value.Substring(0, close + 1) : value);
                Ink ink = null;
                if (target != null && (target.Name.LocalName == "linearGradient" || target.Name.LocalName == "radialGradient"))
                    ink = Gradient(target, opacity, box, matrix);
                else if (target != null && target.Name.LocalName == "pattern" && depth < 8)
                    ink = Pattern(target, opacity, box, matrix, depth);
                if (ink != null) return ink;
                return fallback.Length > 0 ? InkOf(fallback, opacity, box, matrix, depth) : null;
            }
            if (IsCurrentColor(value))
                return new Ink { Current = true, Color = SKColors.Black.WithAlpha(Byte(255 * opacity)) };
            SKColor? c = ParseColor(value);
            if (!c.HasValue) return null;
            return new Ink { Color = Own(c.Value).WithAlpha(Byte(c.Value.Alpha * opacity)) };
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
                Dictionary<string, string> values = Values(stop);
                string x;
                float offset = Length((string)stop.Attribute("offset") ?? (values.TryGetValue("offset", out x) ? x : "0"), 0);
                offset = Math.Max(0, Math.Min(1, offset));
                if (offsets.Count > 0) offset = Math.Max(offset, offsets[offsets.Count - 1]);
                SKColor c = (values.TryGetValue("stop-color", out x) ? ParseColor(x) : null) ?? SKColors.Black;
                float a = values.TryGetValue("stop-opacity", out x) ? Length(x, 1) : 1;
                colors.Add(Own(c).WithAlpha(Byte(c.Alpha * a * opacity)));
                offsets.Add(offset);
            }
            if (colors.Count == 1) return new Ink { Color = colors[0] };

            bool userSpace = Inherited(g, "gradientUnits") == "userSpaceOnUse";
            if (!userSpace && (box.Width <= 0 || box.Height <= 0)) return null;   // no box to spread over
            Func<string, float, float, float> at = (name, fallback, extent) =>
            {
                string v = Inherited(g, name);
                if (v == null) return fallback;
                float n = Length(v, fallback);
                return v.Trim().EndsWith("%") && userSpace ? n * extent : n;
            };
            float vw = viewBox.Width, vh = viewBox.Height, diagonal = (float)Math.Sqrt((vw * vw + vh * vh) / 2);
            SKMatrix local = matrix;
            if (!userSpace) local = SKMatrix.Concat(local, BoxMatrix(box));
            string gt = Inherited(g, "gradientTransform");
            if (gt != null) local = SKMatrix.Concat(local, Transform(gt));
            SKShaderTileMode mode;
            switch (Inherited(g, "spreadMethod"))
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
                var center = new SKPoint(at("cx", userSpace ? vw / 2 : 0.5f, vw), at("cy", userSpace ? vh / 2 : 0.5f, vh));
                float r = at("r", userSpace ? diagonal / 2 : 0.5f, diagonal);
                var focus = new SKPoint(at("fx", center.X, vw), at("fy", center.Y, vh));
                if (r <= 0) return new Ink { Color = colors[colors.Count - 1] };
                shader = focus == center
                    ? SKShader.CreateRadialGradient(center, r, colors.ToArray(), offsets.ToArray(), mode, local)
                    : SKShader.CreateTwoPointConicalGradient(focus, 0, center, r, colors.ToArray(), offsets.ToArray(), mode, local);
            }
            return new Ink { Shader = shader };
        }

        // a pattern: its content drawn once in a tile, repeated
        private Ink Pattern(XElement p, float opacity, SKRect box, SKMatrix matrix, int depth)
        {
            bool userSpace = Inherited(p, "patternUnits") == "userSpaceOnUse";
            bool contentInBox = Inherited(p, "patternContentUnits") == "objectBoundingBox";
            Func<string, float> number = name => Length(Inherited(p, name), 0);
            SKRect tile = SKRect.Create(number("x"), number("y"), number("width"), number("height"));
            if (!userSpace)
            {
                if (box.Width <= 0 || box.Height <= 0) return null;
                tile = SKRect.Create(box.Left + tile.Left * box.Width, box.Top + tile.Top * box.Height, tile.Width * box.Width, tile.Height * box.Height);
            }
            if (tile.Width <= 0 || tile.Height <= 0) return null;
            // the content: of the pattern or of the first it refers to that has some
            XElement holder = p;
            for (int i = 0; holder != null && i < 8 && !holder.Elements().Any(); i++) holder = Referenced(Href(holder));
            if (holder == null) return null;
            SKMatrix content = SKMatrix.Identity;
            string vb = Inherited(p, "viewBox");
            if (vb != null)
            {
                float[] v = Numbers(vb);
                if (v.Length == 4 && v[2] > 0 && v[3] > 0) content = Fit(SKRect.Create(v[0], v[1], v[2], v[3]), SKRect.Create(0, 0, tile.Width, tile.Height));
            }
            else if (contentInBox && box.Width > 0 && box.Height > 0) content = SKMatrix.CreateScale(box.Width, box.Height);
            var drawn = new List<Node>();
            bool hidden;
            Style s = Read(holder, new Style(), out hidden);
            foreach (XElement child in holder.Elements()) Walk(child, s, content, drawn, depth + 4);
            SKPicture picture;
            using (var recorder = new SKPictureRecorder())
            {
                SKCanvas canvas = recorder.BeginRecording(SKRect.Create(0, 0, tile.Width, tile.Height));
                foreach (Node n in drawn) Draw(canvas, n, SKColors.Black);
                picture = recorder.EndRecording();
            }
            SKMatrix local = matrix;
            string pt = Inherited(p, "patternTransform");
            if (pt != null) local = SKMatrix.Concat(local, Transform(pt));
            local = SKMatrix.Concat(local, SKMatrix.CreateTranslation(tile.Left, tile.Top));
            SKShader shader = SKShader.CreatePicture(picture, SKShaderTileMode.Repeat, SKShaderTileMode.Repeat, local, SKRect.Create(0, 0, tile.Width, tile.Height));
            return new Ink { Shader = shader, Alpha = opacity };
        }

        private static float[] Dashes(string value, float scale)
        {
            if (string.IsNullOrWhiteSpace(value) || value.Trim() == "none") return null;
            float[] v = Numbers(value).Select(x => Math.Abs(x) * scale).ToArray();
            if (v.Length == 0 || v.All(x => x == 0)) return null;
            return v.Length % 2 == 0 ? v : v.Concat(v).ToArray();
        }

        // ---- filters ----

        private static readonly float[] AlphaOnly = { 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1, 0 };

        // the filter's primitives as Skia image filters, their lengths and offsets in drawing coordinates
        private SKImageFilter FilterOf(string reference, SKMatrix matrix)
        {
            XElement filter = Referenced(reference);
            if (filter == null || filter.Name.LocalName != "filter") return null;
            float scale = Scale(matrix);
            var results = new Dictionary<string, SKImageFilter>(StringComparer.Ordinal);
            SKImageFilter last = null;   // null: the element as drawn
            bool any = false;
            Func<string, SKImageFilter> input = name =>
            {
                if (string.IsNullOrEmpty(name)) return last;
                if (name == "SourceGraphic") return null;
                if (name == "SourceAlpha") return SKImageFilter.CreateColorFilter(SKColorFilter.CreateColorMatrix(AlphaOnly), null);
                SKImageFilter found;
                return results.TryGetValue(name, out found) ? found : last;
            };
            foreach (XElement primitive in filter.Elements())
            {
                Dictionary<string, string> values = Values(primitive);
                SKImageFilter in1 = input((string)primitive.Attribute("in")), in2 = input((string)primitive.Attribute("in2"));
                SKImageFilter result = in1;
                string x;
                switch (primitive.Name.LocalName)
                {
                    case "feGaussianBlur":
                    {
                        float[] sd = Numbers((string)primitive.Attribute("stdDeviation") ?? "0");
                        float sx = sd.Length > 0 ? sd[0] * scale : 0, sy = sd.Length > 1 ? sd[1] * scale : sx;
                        result = SKImageFilter.CreateBlur(sx, sy, in1);
                        break;
                    }
                    case "feOffset":
                    {
                        SKPoint d = matrix.MapVector(Length((string)primitive.Attribute("dx"), 0), Length((string)primitive.Attribute("dy"), 0));
                        result = SKImageFilter.CreateOffset(d.X, d.Y, in1);
                        break;
                    }
                    case "feDropShadow":
                    {
                        SKPoint d = matrix.MapVector(Length((string)primitive.Attribute("dx") ?? "2", 2), Length((string)primitive.Attribute("dy") ?? "2", 2));
                        float[] sd = Numbers((string)primitive.Attribute("stdDeviation") ?? "2");
                        float sx = sd.Length > 0 ? sd[0] * scale : 0, sy = sd.Length > 1 ? sd[1] * scale : sx;
                        result = SKImageFilter.CreateDropShadow(d.X, d.Y, sx, sy, Flood(values), in1);
                        break;
                    }
                    case "feFlood":
                        using (var paint = new SKPaint { Color = Flood(values) })
                            result = SKImageFilter.CreatePaint(paint);
                        break;
                    case "feMerge":
                        result = SKImageFilter.CreateMerge(primitive.Elements().Where(n => n.Name.LocalName == "feMergeNode")
                            .Select(n => input((string)n.Attribute("in"))).ToArray());
                        break;
                    case "feComposite":
                    {
                        string op = (string)primitive.Attribute("operator") ?? "over";
                        if (op == "arithmetic")
                        {
                            Func<string, float> k = n => Length((string)primitive.Attribute(n), 0);
                            result = SKImageFilter.CreateArithmetic(k("k1"), k("k2"), k("k3"), k("k4"), true, in2, in1);
                        }
                        else result = SKImageFilter.CreateBlendMode(op == "in" ? SKBlendMode.SrcIn : op == "out" ? SKBlendMode.SrcOut
                            : op == "atop" ? SKBlendMode.SrcATop : op == "xor" ? SKBlendMode.Xor : SKBlendMode.SrcOver, in2, in1);
                        break;
                    }
                    case "feBlend":
                    {
                        SKBlendMode mode;
                        switch ((string)primitive.Attribute("mode") ?? "normal")
                        {
                            case "multiply": mode = SKBlendMode.Multiply; break;
                            case "screen": mode = SKBlendMode.Screen; break;
                            case "darken": mode = SKBlendMode.Darken; break;
                            case "lighten": mode = SKBlendMode.Lighten; break;
                            case "overlay": mode = SKBlendMode.Overlay; break;
                            case "color-dodge": mode = SKBlendMode.ColorDodge; break;
                            case "color-burn": mode = SKBlendMode.ColorBurn; break;
                            case "hard-light": mode = SKBlendMode.HardLight; break;
                            case "soft-light": mode = SKBlendMode.SoftLight; break;
                            case "difference": mode = SKBlendMode.Difference; break;
                            case "exclusion": mode = SKBlendMode.Exclusion; break;
                            default: mode = SKBlendMode.SrcOver; break;
                        }
                        result = SKImageFilter.CreateBlendMode(mode, in2, in1);
                        break;
                    }
                    case "feColorMatrix":
                    {
                        float[] m = ColorMatrix((string)primitive.Attribute("type") ?? "matrix", (string)primitive.Attribute("values"));
                        if (m != null) result = SKImageFilter.CreateColorFilter(SKColorFilter.CreateColorMatrix(m), in1);
                        break;
                    }
                    default:
                        continue;   // not drawn: what came in goes on
                }
                any = true;
                last = result;
                if ((x = (string)primitive.Attribute("result")) != null) results[x] = result;
            }
            return any ? last : null;
        }

        private static SKColor Flood(Dictionary<string, string> values)
        {
            string x;
            SKColor c = (values.TryGetValue("flood-color", out x) ? ParseColor(x) : null) ?? SKColors.Black;
            float a = values.TryGetValue("flood-opacity", out x) ? Math.Max(0, Math.Min(1, Length(x, 1))) : 1;
            return c.WithAlpha(Byte(c.Alpha * a));
        }

        // feColorMatrix's matrix, saturate, hueRotate and luminanceToAlpha, as a 4 × 5 matrix (offsets in 0..1)
        private static float[] ColorMatrix(string type, string values)
        {
            float[] v = Numbers(values ?? "");
            switch (type)
            {
                case "matrix":
                    return v.Length == 20 ? v : null;
                case "saturate":
                {
                    float s = v.Length > 0 ? v[0] : 1;
                    return new[]
                    {
                        0.213f + 0.787f * s, 0.715f - 0.715f * s, 0.072f - 0.072f * s, 0, 0,
                        0.213f - 0.213f * s, 0.715f + 0.285f * s, 0.072f - 0.072f * s, 0, 0,
                        0.213f - 0.213f * s, 0.715f - 0.715f * s, 0.072f + 0.928f * s, 0, 0,
                        0, 0, 0, 1, 0,
                    };
                }
                case "hueRotate":
                {
                    double a = (v.Length > 0 ? v[0] : 0) * Math.PI / 180;
                    float c = (float)Math.Cos(a), s = (float)Math.Sin(a);
                    return new[]
                    {
                        0.213f + c * 0.787f - s * 0.213f, 0.715f - c * 0.715f - s * 0.715f, 0.072f - c * 0.072f + s * 0.928f, 0, 0,
                        0.213f - c * 0.213f + s * 0.143f, 0.715f + c * 0.285f + s * 0.140f, 0.072f - c * 0.072f - s * 0.283f, 0, 0,
                        0.213f - c * 0.213f - s * 0.787f, 0.715f - c * 0.715f + s * 0.715f, 0.072f + c * 0.928f + s * 0.072f, 0, 0,
                        0, 0, 0, 1, 0,
                    };
                }
                case "luminanceToAlpha":
                    return new float[] { 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0.2125f, 0.7154f, 0.0721f, 0, 0 };
                default:
                    return null;
            }
        }

        // ---- text ----

        private sealed class Chunk
        {
            public readonly List<TextRun> Runs = new List<TextRun>();
            public string Anchor;
        }

        private void AddText(XElement e, Style s, float opacity, SKMatrix matrix, SKPath clip, List<Node> into)
        {
            var text = new Text { Matrix = matrix, Clip = clip };
            var chunks = new List<Chunk>();
            float x = 0, y = 0;
            bool first = true;
            Runs(e, s, opacity, ref x, ref y, chunks, ref first);
            // text-anchor: each chunk (a run of text placed at a new x) moves by its width, or half of it
            foreach (Chunk chunk in chunks)
            {
                if (chunk.Runs.Count == 0) continue;
                float left = chunk.Runs.Min(r => r.X), right = chunk.Runs.Max(r => r.X + Measure(r));
                float shift = chunk.Anchor == "middle" ? -(right - left) / 2 : chunk.Anchor == "end" ? -(right - left) : 0;
                foreach (TextRun run in chunk.Runs)
                {
                    run.X += shift;
                    text.Runs.Add(run);
                }
            }
            // the runs trimmed: no space before the first or after the last
            if (text.Runs.Count > 0)
            {
                text.Runs[0].Text = text.Runs[0].Text.TrimStart();
                text.Runs[text.Runs.Count - 1].Text = text.Runs[text.Runs.Count - 1].Text.TrimEnd();
                into.Add(text);
            }
        }

        private static float Measure(TextRun run)
        {
            using (var paint = new SKPaint { Typeface = run.Typeface, TextSize = run.Size })
                return paint.MeasureText(run.Text);
        }

        // the text of an element and of its tspans, each with its style, placed one after the other
        private void Runs(XElement e, Style s, float opacity, ref float x, ref float y, List<Chunk> chunks, ref bool first)
        {
            float[] xs = Numbers((string)e.Attribute("x") ?? ""), ys = Numbers((string)e.Attribute("y") ?? "");
            float[] dxs = Numbers((string)e.Attribute("dx") ?? ""), dys = Numbers((string)e.Attribute("dy") ?? "");
            bool moved = xs.Length > 0 || first;
            if (xs.Length > 0) x = xs[0];
            if (ys.Length > 0) y = ys[0];
            if (dxs.Length > 0) x += dxs[0];
            if (dys.Length > 0) y += dys[0];
            if (moved || chunks.Count == 0) chunks.Add(new Chunk { Anchor = s.TextAnchor });
            first = false;
            SKTypeface face = Typeface(s);
            foreach (XNode node in e.Nodes())
            {
                var t = node as XText;
                var child = node as XElement;
                if (t != null)
                {
                    string content = System.Text.RegularExpressions.Regex.Replace(t.Value.Replace('\n', ' ').Replace('\r', ' ').Replace('\t', ' '), " {2,}", " ");
                    if (content.Length == 0) continue;
                    var run = new TextRun { Text = content, X = x, Y = y, Typeface = face, Size = s.FontSize, StrokeWidth = s.StrokeWidth };
                    float width = Measure(run);
                    SKRect box = SKRect.Create(x, y - s.FontSize, width, s.FontSize * 1.2f);
                    if (s.Visible)   // hidden text keeps its room
                    {
                        run.Fill = InkOf(Paint(s.Fill, s), opacity * s.FillOpacity, box, SKMatrix.Identity, 0);
                        run.Stroke = InkOf(Paint(s.Stroke, s), opacity * s.StrokeOpacity, box, SKMatrix.Identity, 0);
                    }
                    chunks[chunks.Count - 1].Runs.Add(run);
                    x += width;
                }
                else if (child != null && child.Name.LocalName == "tspan")
                {
                    bool hidden;
                    Style inner = Read(child, s.Inherit(), out hidden);
                    if (!hidden) Runs(child, inner, opacity * inner.Opacity, ref x, ref y, chunks, ref first);
                }
            }
        }

        private static SKTypeface Typeface(Style s)
        {
            string family = s.FontFamily.Split(',').Select(f => f.Trim().Trim('\'', '"')).FirstOrDefault(f => f.Length > 0) ?? "sans-serif";
            switch (family.ToLowerInvariant())
            {
                case "sans-serif": case "system-ui": family = ScottPlot.Fonts.Sans; break;
                case "serif": family = ScottPlot.Fonts.Serif; break;
                case "monospace": family = ScottPlot.Fonts.Monospace; break;
            }
            int weight;
            bool bold = s.FontWeight == "bold" || s.FontWeight == "bolder" || (int.TryParse(s.FontWeight, out weight) && weight >= 600);
            bool italic = s.FontStyle == "italic" || s.FontStyle == "oblique";
            return ScottPlot.Fonts.GetTypeface(family, bold, italic);
        }

        private static SKPath ShapeOf(XElement e, string name)
        {
            Func<string, float> a = n => Length((string)e.Attribute(n), 0);
            var path = new SKPath();
            switch (name)
            {
                case "path":
                    string d = (string)e.Attribute("d");
                    if (string.IsNullOrWhiteSpace(d)) return null;
                    return SKPath.ParseSvgPathData(d);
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
            "stroke-miterlimit", "stroke-dasharray", "stroke-dashoffset", "clip-path", "clip-rule", "display", "visibility",
            "stop-color", "stop-opacity", "flood-color", "flood-opacity", "filter", "mask", "mask-type", "marker", "marker-start",
            "marker-mid", "marker-end", "font-family", "font-size", "font-weight", "font-style", "text-anchor", "color",
        };

        // the element's style values: its attributes, then the sheet's rules that match it (by specificity, then order),
        // then its style attribute
        private Dictionary<string, string> Values(XElement e)
        {
            var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string key in Properties)
            {
                // icon sets write a color attribute on their <svg> that stands for the page's: the control gives it here
                if (key == "color" && e.Parent == null) continue;
                string v = (string)e.Attribute(key);
                if (v != null) values[key] = v.Trim();
            }
            List<KeyValuePair<CssRule, int>> matches = rules
                .Select(rule => new KeyValuePair<CssRule, int>(rule, rule.Specificity(e))).Where(m => m.Value >= 0)
                .OrderBy(m => m.Value).ThenBy(m => m.Key.Order).ToList();
            foreach (KeyValuePair<CssRule, int> match in matches)
                foreach (KeyValuePair<string, string> d in match.Key.Declarations) values[d.Key] = d.Value;
            string style = (string)e.Attribute("style");
            var important = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (style != null) CssRule.ReadDeclarations(style, values, important);
            // the !important ones win over all the others, those of the style attribute over the sheet's
            foreach (KeyValuePair<CssRule, int> match in matches)
                foreach (KeyValuePair<string, string> d in match.Key.Important)
                    values[d.Key] = d.Value;
            foreach (KeyValuePair<string, string> d in important) values[d.Key] = d.Value;
            foreach (string key in values.Where(p => p.Value == "inherit").Select(p => p.Key).ToList()) values.Remove(key);
            return values;
        }

        private Style Read(XElement e, Style s, out bool hidden)
        {
            Dictionary<string, string> values = Values(e);
            string x;
            hidden = values.TryGetValue("display", out x) && x == "none";
            // inherited, unlike display: a child can be visible again
            if (values.TryGetValue("visibility", out x)) s.Visible = x != "hidden" && x != "collapse";
            if (values.TryGetValue("color", out x) && !IsCurrentColor(x)) s.Color = x;
            if (values.TryGetValue("fill", out x)) s.Fill = x;
            if (values.TryGetValue("stroke", out x)) s.Stroke = x;
            if (values.TryGetValue("stroke-width", out x)) s.StrokeWidth = Length(x, s.StrokeWidth);
            if (values.TryGetValue("opacity", out x)) s.Opacity = Math.Max(0, Math.Min(1, Length(x, 1)));
            if (values.TryGetValue("fill-opacity", out x)) s.FillOpacity = Math.Max(0, Math.Min(1, Length(x, 1)));
            if (values.TryGetValue("stroke-opacity", out x)) s.StrokeOpacity = Math.Max(0, Math.Min(1, Length(x, 1)));
            if (values.TryGetValue("fill-rule", out x)) s.FillRule = x;
            if (values.TryGetValue("stroke-linecap", out x)) s.Cap = x;
            if (values.TryGetValue("stroke-linejoin", out x)) s.Join = x;
            if (values.TryGetValue("stroke-miterlimit", out x)) s.MiterLimit = Math.Max(1, Length(x, 4));
            if (values.TryGetValue("stroke-dasharray", out x)) s.Dash = x;
            if (values.TryGetValue("stroke-dashoffset", out x)) s.DashOffset = Length(x, 0);
            if (values.TryGetValue("clip-path", out x) && x != "none") s.ClipPath = x;
            if (values.TryGetValue("filter", out x) && x != "none") s.Filter = x;
            if (values.TryGetValue("mask", out x) && x != "none") s.Mask = x;
            if (values.TryGetValue("marker", out x)) s.MarkerStart = s.MarkerMid = s.MarkerEnd = x == "none" ? null : x;
            if (values.TryGetValue("marker-start", out x)) s.MarkerStart = x == "none" ? null : x;
            if (values.TryGetValue("marker-mid", out x)) s.MarkerMid = x == "none" ? null : x;
            if (values.TryGetValue("marker-end", out x)) s.MarkerEnd = x == "none" ? null : x;
            if (values.TryGetValue("font-family", out x)) s.FontFamily = x;
            if (values.TryGetValue("font-size", out x)) s.FontSize = x.Trim().EndsWith("%") ? s.FontSize * Length(x, 1) : Length(x, s.FontSize);
            if (values.TryGetValue("font-weight", out x)) s.FontWeight = x;
            if (values.TryGetValue("font-style", out x)) s.FontStyle = x;
            if (values.TryGetValue("text-anchor", out x)) s.TextAnchor = x;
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
