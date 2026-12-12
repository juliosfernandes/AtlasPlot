/* Sourced from NordConEmu:
 * https://github.com/arcticicestudio/nord-conemu
 * Seems to be an extended version of Aurora
 * suggested background: #2e3440
 */

namespace AtlasPlot.Palettes
{
    /// <summary>Nord palette (7 colors, the same as ScottPlot 5).</summary>
    public class Nord : HexPalette
    {
        /// <summary>Creates the Nord palette.</summary>
        public Nord() : base("Nord", "From the Nord ConEmu color scheme: https://github.com/arcticicestudio/nord-conemu", Hex) { }

        private static readonly string[] Hex =
        {
            "#bf616a", "#a3be8c", "#ebcb8b", "#81a1c1", "#b48ead", "#88c0d0",
            "#e5e9f0",
        };
    }
}
