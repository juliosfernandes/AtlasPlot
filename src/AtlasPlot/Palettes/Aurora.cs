/* Sourced from Nord:
 * https://github.com/arcticicestudio/nord
 * https://www.nordtheme.com/docs/colors-and-palettes
 */

namespace AtlasPlot.Palettes
{
    /// <summary>Aurora palette (5 colors, the same as ScottPlot 5).</summary>
    public class Aurora : HexPalette
    {
        /// <summary>Creates the Aurora palette.</summary>
        public Aurora() : base("Aurora", "From the Nord collection of palettes: https://github.com/arcticicestudio/nord", Hex) { }

        private static readonly string[] Hex =
        {
            "#BF616A", "#D08770", "#EBCB8B", "#A3BE8C", "#B48EAD",
        };
    }
}
