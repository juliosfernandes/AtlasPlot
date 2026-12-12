/* This a qualitative 8-color palette generated using https://colorbrewer2.org
 * © Cynthia Brewer, Mark Harrower and The Pennsylvania State University
 * This palette is the lighter-color version of the 'Dark' palette.
 */

namespace AtlasPlot.Palettes
{
    /// <summary>Dark Pastel palette (8 colors, the same as ScottPlot 5).</summary>
    public class DarkPastel : HexPalette
    {
        /// <summary>Creates the Dark Pastel palette.</summary>
        public DarkPastel() : base("Dark Pastel", "A qualitative 8-color palette generated using colorbrewer2.org", Hex) { }

        private static readonly string[] Hex =
        {
            "#66c2a5", "#fc8d62", "#8da0cb", "#e78ac3", "#a6d854", "#ffd92f",
            "#e5c494", "#b3b3b3",
        };
    }
}
