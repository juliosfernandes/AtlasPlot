/* A 9-color palette by Arthurits created by lightening the colors in the visible spectrum
 */

namespace AtlasPlot.Palettes
{
    /// <summary>Light spectrum palette (9 colors, the same as ScottPlot 5).</summary>
    public class LightSpectrum : HexPalette
    {
        /// <summary>Creates the Light spectrum palette.</summary>
        public LightSpectrum() : base("Light spectrum", "A 9-color palette by Arthurits created by lightening the colors in the visible spectrum", Hex) { }

        private static readonly string[] Hex =
        {
            "#fce5e6", "#fff8e7", "#fffce8", "#eff5e4", "#e7f2e6", "#ddf0f5",
            "#e6f2fc", "#e6eaf7", "#eee0f0",
        };
    }
}
