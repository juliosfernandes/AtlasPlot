/* This palette can be found in several places:
 * https://www.canva.com/colors/color-palettes/summer-splash/
 * https://color.adobe.com/My-Color-Theme-color-theme-17257636/
 * "The Indian Ocean" on https://evening-ridge-43372.herokuapp.com/
 */

namespace AtlasPlot.Palettes
{
    /// <summary>Summer Splash palette (4 colors, the same as ScottPlot 5).</summary>
    public class SummerSplash : HexPalette
    {
        /// <summary>Creates the Summer Splash palette.</summary>
        public SummerSplash() : base("Summer Splash", "", Hex) { }

        private static readonly string[] Hex =
        {
            "#05445E", "#189AB4", "#75E6DA", "#D4F1F4",
        };
    }
}
