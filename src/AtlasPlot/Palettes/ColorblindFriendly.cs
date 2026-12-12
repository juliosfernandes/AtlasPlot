/* This color palette was sourced from the examples provided in:
 * Wong 2011, https://www.nature.com/articles/nmeth.1618.pdf
 * This 8-color palette has good overall variability and can be 
 * differentiated by individuals with red-green color blindness.
 */

namespace AtlasPlot.Palettes
{
    /// <summary>Colorblind Friendly palette (8 colors, the same as ScottPlot 5).</summary>
    public class ColorblindFriendly : HexPalette
    {
        /// <summary>Creates the Colorblind Friendly palette.</summary>
        public ColorblindFriendly() : base("Colorblind Friendly", "A set of 8 colorblind-friendly colors from Bang Wong's Nature Methods paper https://www.nature.com/articles/nmeth.1618.pdf", Hex) { }

        private static readonly string[] Hex =
        {
            "#000000", "#E69F00", "#56B4E9", "#009E73", "#F0E442", "#0072B2",
            "#D55E00", "#CC79A7",
        };
    }
}
