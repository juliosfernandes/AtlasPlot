using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Xml.Linq;
using SkiaSharp;

namespace AtlasPlot.Skia
{
    /// <summary>
    /// Replaces the &lt;text&gt; elements of an SVG written by Skia with &lt;path&gt; elements holding the outlines of
    /// their glyphs, so the file looks the same on every machine, with or without the fonts. Skia writes the position
    /// of every glyph (x and y lists), so each glyph outline is placed exactly where the text was drawn.
    /// </summary>
    internal static class SvgTextOutlines
    {
        private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";

        // attributes that only make sense on text; every other one (fill, opacity, transform, clip-path...) is kept
        private static readonly HashSet<string> TextOnly = new HashSet<string>
        {
            "x", "y", "dx", "dy", "rotate", "font-family", "font-size", "font-weight", "font-style", "font-stretch",
            "font-variant", "letter-spacing", "word-spacing", "text-anchor", "text-decoration", "dominant-baseline",
            "alignment-baseline", "textLength", "lengthAdjust",
        };

        public static string Convert(string svg)
        {
            XDocument document = XDocument.Parse(svg, LoadOptions.PreserveWhitespace);
            var cache = new Dictionary<string, SKTypeface>();
            foreach (XElement text in document.Descendants().Where(e => e.Name.LocalName == "text").ToList())
            {
                XElement path = ToPath(text, cache);
                if (path == null) text.Remove();
                else text.ReplaceWith(path);
            }
            var builder = new StringBuilder();
            using (var writer = new Utf8StringWriter(builder))
                document.Save(writer, SaveOptions.DisableFormatting);
            return builder.ToString();
        }

        private static XElement ToPath(XElement text, Dictionary<string, SKTypeface> cache)
        {
            // Skia indents the text on its own lines: the whitespace around it is formatting (one x per glyph inside)
            string content = string.Concat(text.DescendantNodes().OfType<XText>().Select(t => t.Value)).Trim('\n', '\r', '\t', ' ');
            if (content.Length == 0) return null;

            float size = Number(Inherited(text, "font-size"), 12);
            SKTypeface typeface = Typeface(Inherited(text, "font-family"), Inherited(text, "font-weight"),
                                           Inherited(text, "font-style"), cache);
            using (var font = new SKFont(typeface, size))
            {
                ushort[] glyphs = typeface.GetGlyphs(content);
                if (glyphs.Length == 0) return null;
                float[] xs = Numbers(text.Attribute("x")), ys = Numbers(text.Attribute("y"));
                float x0 = xs.Length > 0 ? xs[0] : 0, y0 = ys.Length > 0 ? ys[0] : 0;

                // glyph positions: one per glyph as Skia writes them, else the first one plus the advances
                float[] widths;
                using (var paint = new SKPaint { Typeface = typeface, TextSize = size })
                    widths = paint.GetGlyphWidths(content);
                if (widths.Length != glyphs.Length) widths = new float[glyphs.Length];
                var outline = new SKPath();
                float advance = 0;
                for (int i = 0; i < glyphs.Length; i++)
                {
                    float x = xs.Length == glyphs.Length ? xs[i] : x0 + advance;
                    float y = ys.Length == glyphs.Length ? ys[i] : y0;
                    advance += widths[i];
                    using (SKPath glyph = font.GetGlyphPath(glyphs[i]))
                    {
                        if (glyph == null || glyph.IsEmpty) continue;
                        glyph.Transform(SKMatrix.CreateTranslation(x, y));
                        outline.AddPath(glyph);
                    }
                }

                var path = new XElement(Svg + "path");
                foreach (XAttribute a in text.Attributes())
                    if (!TextOnly.Contains(a.Name.LocalName) || a.Name.Namespace != XNamespace.None)
                        if (a.Name.LocalName != "space") path.SetAttributeValue(a.Name, a.Value);
                path.SetAttributeValue("d", outline.ToSvgPathData());
                outline.Dispose();
                return path;
            }
        }

        // the value of an attribute on the element or the nearest group around it (Skia puts font settings on the text)
        private static string Inherited(XElement element, string name)
        {
            for (XElement e = element; e != null; e = e.Parent)
            {
                XAttribute a = e.Attribute(name);
                if (a != null) return a.Value;
                string style = (string)e.Attribute("style");
                if (style == null) continue;
                foreach (string part in style.Split(';'))
                {
                    int colon = part.IndexOf(':');
                    if (colon > 0 && part.Substring(0, colon).Trim() == name) return part.Substring(colon + 1).Trim();
                }
            }
            return null;
        }

        private static SKTypeface Typeface(string family, string weight, string style, Dictionary<string, SKTypeface> cache)
        {
            string name = (family ?? "").Split(',')[0].Trim().Trim('\'', '"');
            int w = 400;
            if (weight == "bold" || weight == "bolder") w = 700;
            else if (weight == "lighter") w = 300;
            else if (weight != null) w = (int)Number(weight, 400);
            SKFontStyleSlant slant = style == "italic" ? SKFontStyleSlant.Italic
                                   : style == "oblique" ? SKFontStyleSlant.Oblique : SKFontStyleSlant.Upright;
            string key = name + "|" + w + "|" + slant;
            SKTypeface typeface;
            if (cache.TryGetValue(key, out typeface)) return typeface;

            SKTypeface embedded = Plot3D.SkiaBackend3D.EmbeddedTypeface;
            if (embedded != null && string.Equals(embedded.FamilyName, name, StringComparison.OrdinalIgnoreCase) && w < 600 && slant == SKFontStyleSlant.Upright)
                typeface = embedded;
            else
            {
                typeface = name.Length > 0 ? SKTypeface.FromFamilyName(name, w, (int)SKFontStyleWidth.Normal, slant) : null;
                if (typeface == null || typeface.GlyphCount == 0) typeface = embedded ?? SKTypeface.Default;
            }
            cache[key] = typeface;
            return typeface;
        }

        private static float[] Numbers(XAttribute attribute)
        {
            if (attribute == null) return new float[0];
            return attribute.Value.Split(new[] { ' ', ',', '\t', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(s => Number(s, 0)).ToArray();
        }

        private static float Number(string text, float fallback)
        {
            if (string.IsNullOrEmpty(text)) return fallback;
            text = text.Trim();
            if (text.EndsWith("px")) text = text.Substring(0, text.Length - 2);
            float value;
            return float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) ? value : fallback;
        }

        private sealed class Utf8StringWriter : System.IO.StringWriter
        {
            public Utf8StringWriter(StringBuilder builder) : base(builder, CultureInfo.InvariantCulture) { }
            public override Encoding Encoding { get { return Encoding.UTF8; } }
        }
    }
}
