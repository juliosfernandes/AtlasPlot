/* Sourced from Nord:
 * https://github.com/arcticicestudio/nord
 * https://www.nordtheme.com/docs/colors-and-palettes
 */

namespace AtlasPlot.Palettes
{
    /// <summary>Frost palette (4 colors, the same as ScottPlot 5).</summary>
    public class Frost : HexPalette
    {
        /// <summary>Creates the Frost palette.</summary>
        public Frost() : base("Frost", "From the Nord collection of palettes: https://github.com/arcticicestudio/nord", Hex) { }

        private static readonly string[] Hex =
        {
            "#8FBCBB", "#88C0D0", "#81A1C1", "#5E81AC",
        };
    }
}
