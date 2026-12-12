/* Sourced from Color Hex:
 * https://www.color-hex.com/
 * https://www.color-hex.com/color-palette/616
 */

namespace AtlasPlot.Palettes
{
    /// <summary>Redness palette (5 colors, the same as ScottPlot 5).</summary>
    public class Redness : HexPalette
    {
        /// <summary>Creates the Redness palette.</summary>
        public Redness() : base("Redness", "", Hex) { }

        private static readonly string[] Hex =
        {
            "#FF0000", "#FF4F00", "#FFA900", "#900303", "#FF8181",
        };
    }
}
