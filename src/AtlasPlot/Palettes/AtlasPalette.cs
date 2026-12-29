using System;
using System.Collections.Generic;
using Color = ScottPlot.Color;
using IPalette = ScottPlot.IPalette;
using LinePattern = ScottPlot.LinePattern;

namespace AtlasPlot
{
    /// <summary>
    /// The default colors of new series, in 2D and in 3D: a gray almost black, petrol and raspberry, then seven more. The first three set
    /// the look of a figure, as most have one to three series, and stay apart for color-blind readers. On a dark background
    /// each slot has a lighter version of itself, the first becoming a gray almost white; <see cref="Figure.Theme"/> switches between the two.
    /// </summary>
    public sealed class AtlasPalette : IPalette
    {
        private static readonly string[] light =
        {
            "#2B3138", // almost black, apart from black outlines and axes
            "#007A8F", // petrol
            "#A02858", // raspberry
            "#488E16", // green
            "#E8502A", // vermilion
            "#4E6DF3", // blue
            "#845702", // ochre
            "#6D23B6", // violet
            "#D049BB", // magenta
            "#8B939F", // gray
        };

        private static readonly string[] dark =
        {
            "#D9DEE3", // almost white, apart from white text and axes
            "#25BCD3", // cyan
            "#CC2C3A", // red
            "#5CA711", // green
            "#FF7448", // coral
            "#2471F5", // blue
            "#E0B923", // ochre
            "#A13EC1", // violet
            "#FF88E7", // magenta
            "#68747D", // gray
        };

        private static readonly LinePattern[] patterns =
        {
            LinePattern.Solid, LinePattern.Dashed, LinePattern.Dotted, LinePattern.DenselyDashed,
        };

        /// <summary>The colors for a light background, or for a dark one when <paramref name="isDark"/>.</summary>
        public AtlasPalette(bool isDark = false)
        {
            IsDark = isDark;
            Colors = Array.ConvertAll(isDark ? dark : light, hex => Color.FromHex(hex));
        }

        /// <summary>True for the colors of dark backgrounds.</summary>
        public bool IsDark { get; private set; }

        /// <inheritdoc/>
        public Color[] Colors { get; private set; }

        /// <inheritdoc/>
        public string Name { get { return IsDark ? "Atlas dark" : "Atlas"; } }

        /// <inheritdoc/>
        public string Description { get { return "The default palette of AtlasPlot, for " + (IsDark ? "dark" : "light") + " backgrounds"; } }

        /// <inheritdoc/>
        public Color GetColor(int index) { return Colors[index % Colors.Length]; }

        /// <summary>
        /// A line pattern for series <paramref name="index"/>: solid for the first ten, then dashed, dotted and densely
        /// dashed as the colors come around again, so forty lines have a style of their own.
        /// </summary>
        public LinePattern GetLinePattern(int index) { return patterns[index / Colors.Length % patterns.Length]; }

        /// <summary>What a new plot starts with: this palette, or ScottPlot's <c>Palette.Default</c> where the program changed it.</summary>
        internal static IPalette ForNewPlot()
        {
            IPalette standard = ScottPlot.Palette.Default;
            return standard is ScottPlot.Palettes.Category10 ? new AtlasPalette() : standard;
        }

        /// <summary>The palette <paramref name="current"/> becomes on <paramref name="surface"/>: the light or dark version of this one; another palette stays.</summary>
        internal static IPalette For(IPalette current, Color surface)
        {
            var atlas = current as AtlasPalette;
            bool isDark = 0.299 * surface.R + 0.587 * surface.G + 0.114 * surface.B < 128;
            return atlas == null || atlas.IsDark == isDark ? current : new AtlasPalette(isDark);
        }
    }

    /// <summary>Moves plottables from the colors of one palette to those of another, slot by slot; other colors stay.</summary>
    internal sealed class PaletteSwap
    {
        private readonly Color[] from, to;

        public PaletteSwap(IPalette from, IPalette to)
        {
            this.from = from.Colors;
            this.to = to.Colors;
        }

        /// <summary>The color in the new palette, with the opacity it had.</summary>
        public Color Map(Color c)
        {
            for (int i = 0; i < from.Length; i++)
                if (c.R == from[i].R && c.G == from[i].G && c.B == from[i].B) return to[i].WithAlpha(c.A);
            return c;
        }

        public void Apply(IEnumerable<ScottPlot.IPlottable> plottables)
        {
            foreach (ScottPlot.IPlottable p in plottables)
            {
                Styles(p);
                var own = p as Plottables.Scatter2D;
                if (own != null) { Line(own.LineStyle); Marker(own.MarkerStyle); }
                var contour = p as Plottables.Contour2D;
                if (contour != null) { Line(contour.MajorLineStyle); Line(contour.MinorLineStyle); }
                var bars = p as ScottPlot.Plottables.BarPlot;
                if (bars != null) foreach (ScottPlot.Bar bar in bars.Bars) Styles(bar);
                var pie = p as ScottPlot.Plottables.PieBase;
                if (pie != null) foreach (ScottPlot.PieSlice slice in pie.Slices) Fill(slice.Fill);
                var radar = p as ScottPlot.Plottables.Radar;
                if (radar != null) foreach (ScottPlot.RadarSeries series in radar.Series) Styles(series);
                var line = p as ScottPlot.Plottables.AxisLine;   // its label is a box in the line's color
                if (line != null) line.LabelStyle.BackgroundColor = Map(line.LabelStyle.BackgroundColor);
                var cross = p as ScottPlot.Plottables.Crosshair;
                if (cross != null) Apply(new ScottPlot.IPlottable[] { cross.HorizontalLine, cross.VerticalLine });
            }
        }

        public void Apply(IEnumerable<Plot3D.IPlottable3D> plottables)
        {
            foreach (Plot3D.IPlottable3D p in plottables)
            {
                var line = p as Plot3D.IHasLine;
                if (line != null) line.LineColor = Map(line.LineColor);
                var marker = p as Plot3D.IHasMarker;
                if (marker != null) marker.MarkerColor = Map(marker.MarkerColor);
                var surface = p as Plot3D.Plottables.SurfaceBase3D;
                if (surface != null && surface.SolidColor.HasValue) surface.SolidColor = Map(surface.SolidColor.Value);
            }
        }

        private void Styles(object item)
        {
            var line = item as ScottPlot.IHasLine;
            if (line != null) Line(line.LineStyle);
            var fill = item as ScottPlot.IHasFill;
            if (fill != null) Fill(fill.FillStyle);
            var marker = item as ScottPlot.IHasMarker;
            if (marker != null) Marker(marker.MarkerStyle);
            var arrow = item as ScottPlot.IHasArrow;
            if (arrow != null && arrow.ArrowStyle != null) { Line(arrow.ArrowStyle.LineStyle); Fill(arrow.ArrowStyle.FillStyle); }
        }

        private void Marker(ScottPlot.MarkerStyle style)
        {
            if (style == null) return;
            Line(style.LineStyle);
            Line(style.OutlineStyle);
            Fill(style.FillStyle);
        }

        private void Line(ScottPlot.LineStyle style) { if (style != null) style.Color = Map(style.Color); }

        private void Fill(ScottPlot.FillStyle style) { if (style != null) style.Color = Map(style.Color); }
    }
}
