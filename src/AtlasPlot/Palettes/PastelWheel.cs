/* A 12-color palette based on lighter tints of the classic color wheel 
 */

namespace AtlasPlot.Palettes
{
    /// <summary>Pastel wheel palette (12 colors, the same as ScottPlot 5).</summary>
    public class PastelWheel : HexPalette
    {
        /// <summary>Creates the Pastel wheel palette.</summary>
        public PastelWheel() : base("Pastel wheel", "A 12-color palette by Arthurits created by lightening the color wheel", Hex) { }

        private static readonly string[] Hex =
        {
            "#f8c5c7", "#fadec3", "#fbf6c4", "#e1ecc8", "#d7e8cb", "#daebd7",
            "#d9eef3", "#cadbed", "#c7d2e6", "#d4d1e5", "#e8d3e6", "#f8c7de",
        };
    }
}
