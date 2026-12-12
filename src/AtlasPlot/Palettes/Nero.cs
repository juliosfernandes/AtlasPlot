/* no info on where this palette originated */

namespace AtlasPlot.Palettes
{
    /// <summary>Nero palette (5 colors, the same as ScottPlot 5).</summary>
    public class Nero : HexPalette
    {
        /// <summary>Creates the Nero palette.</summary>
        public Nero() : base("Nero", "", Hex) { }

        private static readonly string[] Hex =
        {
            "#013A20", "#478C5C", "#94C973", "#BACC81", "#CDD193",
        };
    }
}
