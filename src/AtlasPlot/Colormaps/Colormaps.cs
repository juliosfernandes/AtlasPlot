using System;

namespace AtlasPlot.Colormaps
{
    /// <summary>
    /// Colormap from a table of evenly spaced colors (0xRRGGBB), linearly interpolated between neighboring entries.
    /// The tables of the built-in colormaps are the same as ScottPlot 5's (tools/import_scottplot_colors.py).
    /// </summary>
    public abstract class TableColormap : IColormap
    {
        private readonly Color[] colors;

        /// <summary>A colormap named <paramref name="name"/> interpolating the colors in <paramref name="rgb"/> (0xRRGGBB), first to last.</summary>
        protected TableColormap(string name, int[] rgb)
        {
            if (rgb == null || rgb.Length < 2) throw new ArgumentException("At least two colors are required");
            Name = name;
            colors = new Color[rgb.Length];
            for (int i = 0; i < rgb.Length; i++)
                colors[i] = new Color((byte)(rgb[i] >> 16), (byte)(rgb[i] >> 8), (byte)rgb[i]);
        }

        /// <inheritdoc/>
        public string Name { get; private set; }

        /// <inheritdoc/>
        public Color GetColor(double fraction)
        {
            return Custom.Sample(colors, fraction);
        }
    }

    /// <summary>Colormap through any list of colors, smooth (interpolated) or with hard steps.</summary>
    public class Custom : IColormap
    {
        private readonly Color[] colors;
        private readonly bool smooth;

        /// <param name="colors">Evenly spaced colors from the low end to the high end (at least one).</param>
        /// <param name="smooth">Interpolate between colors (true) or use hard steps, one per color (false).</param>
        /// <param name="name">Display name.</param>
        public Custom(Color[] colors, bool smooth = true, string name = "Custom")
        {
            if (colors == null || colors.Length == 0) throw new ArgumentException("At least one color is required");
            this.colors = colors.Length == 1 ? new[] { colors[0], colors[0] } : (Color[])colors.Clone();
            this.smooth = smooth;
            Name = name;
        }

        /// <inheritdoc/>
        public string Name { get; private set; }

        /// <inheritdoc/>
        public Color GetColor(double fraction)
        {
            if (smooth) return Sample(colors, fraction);
            if (double.IsNaN(fraction)) return Colors.Transparent;
            int i = (int)(MathUtil.Clamp(fraction, 0, 1) * colors.Length);
            return colors[Math.Min(i, colors.Length - 1)];
        }

        internal static Color Sample(Color[] colors, double fraction)
        {
            if (double.IsNaN(fraction)) return Colors.Transparent;
            double pos = MathUtil.Clamp(fraction, 0, 1) * (colors.Length - 1);
            int i = Math.Min((int)pos, colors.Length - 2);
            return Color.Lerp(colors[i], colors[i + 1], pos - i);
        }
    }

    /// <summary>Another colormap run backwards (high values get the low-end color).</summary>
    public class Reversed : IColormap
    {
        private readonly IColormap colormap;

        /// <summary>The colors of <paramref name="colormap"/> in reverse order.</summary>
        public Reversed(IColormap colormap)
        {
            if (colormap == null) throw new ArgumentNullException("colormap");
            this.colormap = colormap;
        }

        /// <inheritdoc/>
        public string Name { get { return colormap.Name + " (reversed)"; } }

        /// <inheritdoc/>
        public Color GetColor(double fraction)
        {
            return double.IsNaN(fraction) ? Colors.Transparent : colormap.GetColor(1 - fraction);
        }
    }

    /// <summary>Black to white.</summary>
    public class Grayscale : IColormap
    {
        /// <inheritdoc/>
        public string Name { get { return "Grayscale"; } }

        /// <inheritdoc/>
        public Color GetColor(double fraction)
        {
            if (double.IsNaN(fraction)) return Colors.Transparent;
            byte v = (byte)Math.Round(255 * MathUtil.Clamp(fraction, 0, 1));
            return new Color(v, v, v);
        }
    }

    /// <summary>White to black.</summary>
    public class GrayscaleReversed : IColormap
    {
        /// <inheritdoc/>
        public string Name { get { return "Grayscale Reversed"; } }

        /// <inheritdoc/>
        public Color GetColor(double fraction)
        {
            if (double.IsNaN(fraction)) return Colors.Transparent;
            byte v = (byte)Math.Round(255 * (1 - MathUtil.Clamp(fraction, 0, 1)));
            return new Color(v, v, v);
        }
    }

    /// <summary>A softer rainbow (ScottPlot's default colormap): blue, cyan, green, yellow, orange, red.</summary>
    public class MellowRainbow : TableColormap
    {
        /// <summary>Creates the Mellow Rainbow colormap.</summary>
        public MellowRainbow() : base("Mellow Rainbow", new[] { 0x466BE3, 0x29BBEC, 0x30F199, 0xEDD03A, 0xFB8023, 0xD23104 }) { }
    }
}
