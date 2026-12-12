/* no info on where this palette originated */

namespace AtlasPlot.Plot3D.Palettes
{
    /// <summary>Nero palette (5 colors, the same as ScottPlot 5).</summary>
    public class Nero : HexPalette
    {
        public Nero() : base("Nero", "", Hex) { }

        private static readonly string[] Hex =
        {
            "#013A20", "#478C5C", "#94C973", "#BACC81", "#CDD193",
        };
    }
}
