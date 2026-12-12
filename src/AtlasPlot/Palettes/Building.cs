/* Sourced from RefactoringUI - Building Your Color Palette:
 * https://www.refactoringui.com/previews/building-your-color-palette
 */

namespace AtlasPlot.Palettes
{
    /// <summary>Building palette (5 colors, the same as ScottPlot 5).</summary>
    public class Building : HexPalette
    {
        /// <summary>Creates the Building palette.</summary>
        public Building() : base("Building", "", Hex) { }

        private static readonly string[] Hex =
        {
            "#FF6F00", "#FF8F00", "#FFA000", "#FFB300", "#FFC107",
        };
    }
}
