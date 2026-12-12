/* A 9-color palette by Arthurits created by a mixture of light greens, blues, and purples
 */

namespace AtlasPlot.Palettes
{
    /// <summary>Light ocean palette (9 colors, the same as ScottPlot 5).</summary>
    public class LightOcean : HexPalette
    {
        /// <summary>Creates the Light ocean palette.</summary>
        public LightOcean() : base("Light ocean", "A 9-color palette by Arthurits created by a mixture of light greens, blues, and purples", Hex) { }

        private static readonly string[] Hex =
        {
            "#dfedd9", "#dbecdc", "#dbede4", "#daeeec", "#daeef3", "#dae6f2",
            "#dadef1", "#dedaee", "#e5daed",
        };
    }
}
