/* A color palette based on Anton Tsitsulin's 6-color palette
 * http://tsitsul.in/blog/coloropt
 * https://github.com/xgfs/coloropt
 */

namespace AtlasPlot.Palettes
{
    /// <summary>Xgfs Normal 6 palette (7 colors, the same as ScottPlot 5).</summary>
    public class Normal : HexPalette
    {
        /// <summary>Creates the Xgfs Normal 6 palette.</summary>
        public Normal() : base("Xgfs Normal 6", "A color palette adapted from Tsitsulin's 6-color normal xgfs palette: http://tsitsul.in/blog/coloropt", Hex) { }

        private static readonly string[] Hex =
        {
            "#4053d3", "#ddb310", "#b51d14", "#00beff", "#fb49b0", "#00b25d",
            "#cacaca",
        };
    }
}
