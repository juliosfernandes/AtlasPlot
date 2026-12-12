/* Sourced from Material Design
 * https://material.io/design/color/the-color-system.html
 */

namespace AtlasPlot.Plot3D.Palettes
{
    /// <summary>Amber palette (5 colors, the same as ScottPlot 5).</summary>
    public class Amber : HexPalette
    {
        public Amber() : base("Amber", "", Hex) { }

        private static readonly string[] Hex =
        {
            "#FF6F00", "#FF8F00", "#FFA000", "#FFB300", "#FFC107",
        };
    }
}
