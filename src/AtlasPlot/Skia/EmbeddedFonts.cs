using SkiaSharp;

namespace AtlasPlot.Skia
{
    /// <summary>
    /// Text where the system has no fonts (WebAssembly in a browser, minimal containers): 3D axes and the player bar
    /// always draw with the embedded Liberation Sans; <see cref="UseForScottPlot"/> makes the 2D axes use it too.
    /// </summary>
    public static class EmbeddedFonts
    {
        private static bool installed;

        /// <summary>The family name of the embedded font.</summary>
        public const string Family = "Liberation Sans";

        /// <summary>
        /// Makes ScottPlot (the 2D axes) draw every text with the embedded Liberation Sans. Call it once, before the
        /// first 2D axes is created: ScottPlot reads its default font when a plot is made.
        /// </summary>
        public static void UseForScottPlot()
        {
            if (installed) return;
            installed = true;
            ScottPlot.Fonts.FontResolvers.Insert(0, new Resolver());
            ScottPlot.Fonts.Default = Family;
            ScottPlot.Fonts.Sans = Family;
        }

        // resolves every name to the embedded font, the only one there is
        private sealed class Resolver : ScottPlot.IFontResolver
        {
            public SKTypeface CreateTypeface(string fontName, bool bold, bool italic)
            {
                return Plot3D.SkiaBackend3D.EmbeddedTypeface;
            }

            public SKTypeface CreateTypeface(string fontName, ScottPlot.FontWeight weight, ScottPlot.FontSlant slant, ScottPlot.FontSpacing spacing)
            {
                return Plot3D.SkiaBackend3D.EmbeddedTypeface;
            }
        }
    }
}
