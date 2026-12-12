/* Sourced from Nord:
 * https://github.com/arcticicestudio/nord
 * https://www.nordtheme.com/docs/colors-and-palettes
 */

namespace AtlasPlot.Palettes
{
    /// <summary>Snow Storm palette (3 colors, the same as ScottPlot 5).</summary>
    public class SnowStorm : HexPalette
    {
        /// <summary>Creates the Snow Storm palette.</summary>
        public SnowStorm() : base("Snow Storm", "From the Nord collection of palettes: https://github.com/arcticicestudio/nord", Hex) { }

        private static readonly string[] Hex =
        {
            "#D8DEE9", "#E5E9F0", "#ECEFF4",
        };
    }
}
