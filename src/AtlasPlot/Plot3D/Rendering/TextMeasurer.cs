using System;
using System.Collections.Generic;
using PixelSize = ScottPlot.PixelSize;

namespace AtlasPlot.Plot3D.Rendering
{
    /// <summary>Measures the box of a single-line text in pixels (width × line height).</summary>
    internal interface ITextMeasurer
    {
        /// <summary>The size of <paramref name="text"/> at <paramref name="fontSizePx"/>, in pixels.</summary>
        PixelSize Measure(string text, float fontSizePx);
    }

    /// <summary>
    /// Text measurement used by backends that do not rasterize text themselves (SVG) and by layout code.
    /// The default, <see cref="BuiltInTextMeasurer"/>, needs no font installed and no System.Drawing, so it gives
    /// the same layout on every platform. Backends that rasterize text (Skia, OpenGL) measure with their own fonts.
    /// </summary>
    internal static class TextMeasurer
    {
        private static ITextMeasurer current = new BuiltInTextMeasurer();

        /// <summary>The measurer used for 3D text; a backend sets it to its own (null: the built-in one).</summary>
        public static ITextMeasurer Current
        {
            get { return current; }
            set { current = value ?? new BuiltInTextMeasurer(); }
        }

        /// <summary>Box of the text; text with line breaks is measured as a block (see <see cref="TextLayout"/>).</summary>
        public static PixelSize Measure(string text, float fontSizePx)
        {
            return TextLayout.Measure(text, fontSizePx, current.Measure);
        }
    }

    /// <summary>
    /// Measures with embedded advance widths of Liberation Sans (metric-compatible with Arial; see
    /// tools/gen_text_metrics.py). Matches what SVG viewers draw with the SVG backend's default font stack.
    /// </summary>
    internal sealed class BuiltInTextMeasurer : ITextMeasurer
    {
        private static readonly Dictionary<int, short> extra = BuildLookup();

        /// <inheritdoc/>
        public PixelSize Measure(string text, float fontSizePx)
        {
            if (string.IsNullOrEmpty(text)) return new PixelSize(0, 0);
            long units = 0;
            for (int i = 0; i < text.Length; i++)
            {
                int cp = text[i];
                if (char.IsHighSurrogate(text[i]) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]))
                {
                    cp = char.ConvertToUtf32(text[i], text[i + 1]);
                    i++;
                }
                units += Width(cp);
            }
            float scale = fontSizePx / BuiltInTextMetrics.UnitsPerEm;
            float width = units * scale;
            float height = (BuiltInTextMetrics.Ascender + BuiltInTextMetrics.Descender) * scale;
            return new PixelSize((int)Math.Ceiling(width) + 2, (int)Math.Ceiling(height) + 2);
        }

        /// <summary>Advance width of a code point in font units (<see cref="BuiltInTextMetrics.UnitsPerEm"/> per em).</summary>
        internal static int AdvanceUnits(int cp) { return Width(cp); }

        /// <summary>Distance from the top of a measured box to the baseline, in pixels.</summary>
        internal static float BaselineOffset(float fontSizePx)
        {
            return 1 + BuiltInTextMetrics.Ascender * fontSizePx / BuiltInTextMetrics.UnitsPerEm;
        }

        private static int Width(int cp)
        {
            short w;
            if (extra.TryGetValue(cp, out w) && w >= 0) return w;
            return BuiltInTextMetrics.FallbackWidth;
        }

        private static Dictionary<int, short> BuildLookup()
        {
            var lookup = new Dictionary<int, short>();
            foreach (var range in BuiltInTextMetrics.Ranges)
                for (int k = 0; k < range.Widths.Length; k++)
                    lookup[range.First + k] = range.Widths[k];
            return lookup;
        }
    }
}
