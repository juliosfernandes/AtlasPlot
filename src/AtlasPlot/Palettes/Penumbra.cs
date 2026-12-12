/* Sourced from Neal McKee's Penumbra color theme:
 * https://github.com/nealmckee/penumbra/blob/main/penumbra.tsv
 * https://github.com/nealmckee/penumbra#accent-colour-palettes-2
 */

namespace AtlasPlot.Palettes
{
    /// <summary>Penumbra palette (6 colors, the same as ScottPlot 5).</summary>
    public class Penumbra : HexPalette
    {
        /// <summary>Creates the Penumbra palette.</summary>
        public Penumbra() : base("Penumbra", "A perceptually uniform color palette by Neal McKee: https://github.com/nealmckee/penumbra", Hex) { }

        private static readonly string[] Hex =
        {
            "#CB7459", "#A38F2D", "#46A473", "#00A0BE", "#7E87D6", "#BD72A8",
        };
    }
}
