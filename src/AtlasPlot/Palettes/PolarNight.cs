/* Sourced from Nord:
 * https://github.com/arcticicestudio/nord
 * https://www.nordtheme.com/docs/colors-and-palettes
 */

namespace AtlasPlot.Palettes
{
    /// <summary>Polar Night palette (4 colors, the same as ScottPlot 5).</summary>
    public class PolarNight : HexPalette
    {
        /// <summary>Creates the Polar Night palette.</summary>
        public PolarNight() : base("Polar Night", "From the Nord collection of palettes: https://github.com/arcticicestudio/nord", Hex) { }

        private static readonly string[] Hex =
        {
            "#2E3440", "#3B4252", "#434C5E", "#4C566A",
        };
    }
}
