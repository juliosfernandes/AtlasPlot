using System;
using System.Collections.Generic;
using System.Linq;
using AtlasPlot.Plot3D.Rendering;
using AtlasPlot.Plot3D.TickGenerators;
using Color = ScottPlot.Color;
using Pixel = ScottPlot.Pixel;
using PixelRect = ScottPlot.PixelRect;
using Alignment = ScottPlot.Alignment;
using CoordinateRange = ScottPlot.CoordinateRange;
using Tick = ScottPlot.Tick;
using LineStyle = ScottPlot.LineStyle;
using LabelStyle = ScottPlot.LabelStyle;
using LegendItem = ScottPlot.LegendItem;
using AtlasPlot.Plot3D.Extensibility;

namespace AtlasPlot.Plot3D.Plottables
{
    /// <summary>
    /// MATLAB-style colorbar for a plottable with a color axis (<see cref="IHasColorAxis"/>): a vertical gradient
    /// beside the plot area, as tall as it, with ticks and labels on the right and a title above. It reserves room at
    /// the right edge (<see cref="IReservesPlotArea"/>) so the axis box shrinks to make space, as in MATLAB.
    /// The gradient uses per-vertex colors, so it is smooth in OpenGL, SVG and Skia alike.
    /// </summary>
    public class Colorbar : IPlottable3D, IRenderLast, IReservesPlotArea
    {
        private readonly MeshData gradient = new MeshData();

        /// <summary>A colorbar for <paramref name="source"/>'s colormap and color range.</summary>
        public Colorbar(IHasColorAxis source)
        {
            Source = source;
        }

        /// <summary>The plottable whose colors the bar shows.</summary>
        public IHasColorAxis Source { get; set; }

        /// <inheritdoc/>
        public bool IsVisible { get; set; } = true;
        /// <inheritdoc/>
        public IAxes3D Axes { get; set; } = new PlotAxes3D();
        /// <inheritdoc/>
        public IEnumerable<LegendItem> LegendItems { get { return Enumerable.Empty<LegendItem>(); } }
        /// <inheritdoc/>
        public AxisLimits3D GetAxisLimits() { return AxisLimits3D.NoLimits; }

        /// <summary>Title above the bar (e.g. units).</summary>
        public LabelStyle Label { get; } = new LabelStyle { Text = string.Empty, FontSize = 14f, ForeColor = new Color(30, 30, 30) };

        /// <summary>Style of the tick labels.</summary>
        public LabelStyle TickLabelStyle { get; } = new LabelStyle { FontSize = 12f, ForeColor = new Color(30, 30, 30) };

        /// <summary>Style of the bar's border.</summary>
        public LineStyle BorderStyle { get; } = new LineStyle { Color = new Color(38, 38, 38), Width = 1f };

        /// <summary>Gap in pixels between the plot area and the bar.</summary>
        public float Gap { get; set; } = 24f;

        /// <summary>Width of the bar, in pixels.</summary>
        public float BarWidth { get; set; } = 20f;

        /// <summary>Length in pixels of the tick marks drawn inside the bar from its right edge.</summary>
        public float TickLength { get; set; } = 5f;

        /// <summary>Space between the bar and the tick labels, in pixels.</summary>
        public float TickLabelPadding { get; set; } = 6f;

        /// <summary>Room reserved for the tick labels (pixels).</summary>
        public float LabelWidth { get; set; } = 48f;

        /// <summary>Where the ticks go and what they say.</summary>
        public ITickGenerator TickGenerator { get; set; } = new NumericAutomatic { MinorTickDivisions = 0 };

        /// <summary>Approximate pixels between ticks, used to choose how many ticks to show.</summary>
        public float PixelsPerTick { get; set; } = 45f;

        /// <summary>Number of color bands in the gradient mesh (each band is interpolated smoothly).</summary>
        public int Resolution { get; set; } = 64;

        /// <inheritdoc/>
        public Padding RequiredPadding
        {
            get { return new Padding(0, Gap + BarWidth + TickLabelPadding + LabelWidth, 0, 0); }
        }

        /// <inheritdoc/>
        public void Render(RenderPack rp) { }

        /// <inheritdoc/>
        public void RenderLast(RenderPack rp)
        {
            if (Source == null || Source.Colormap == null) return;
            CoordinateRange range = Source.GetColorRange();
            if (!range.IsReal()) return;

            PixelRect area = rp.PlotArea;
            float x0 = area.Right + Gap, x1 = x0 + BarWidth;
            // keep room for the title above the bar even when the plot area reaches the top (frameless plots)
            float titleSpace = Label.IsVisible && !string.IsNullOrEmpty(Label.Text) ? Label.FontSize * 1.4f + 8 : 0;
            float top = Math.Max(area.Top, titleSpace), bottom = area.Bottom, height = bottom - top;
            if (height < 10) return;
            var pixelSpace = PrimitiveRenderer.PixelProjection(rp.Size);

            // gradient: bands from bottom (min) to top (max), colors interpolated per vertex
            int n = Math.Max(2, Resolution);
            var positions = new float[(n + 1) * 2 * 3];
            var colors = new float[(n + 1) * 2 * 4];
            var indices = new uint[n * 6];
            for (int i = 0; i <= n; i++)
            {
                float f = (float)i / n;
                float y = bottom - f * height;
                var c = Source.Colormap.ColorAt(f).ToVector4();
                for (int side = 0; side < 2; side++)
                {
                    int v = i * 2 + side;
                    positions[v * 3] = side == 0 ? x0 : x1; positions[v * 3 + 1] = y; positions[v * 3 + 2] = 0;
                    colors[v * 4] = c.X; colors[v * 4 + 1] = c.Y; colors[v * 4 + 2] = c.Z; colors[v * 4 + 3] = c.W;
                }
                if (i < n)
                {
                    uint a = (uint)(i * 2), b = a + 1, d = a + 2, e = a + 3;
                    int k = i * 6;
                    indices[k] = a; indices[k + 1] = b; indices[k + 2] = e;
                    indices[k + 3] = a; indices[k + 4] = e; indices[k + 5] = d;
                }
            }
            gradient.Set(positions, colors, null, indices);
            rp.Graphics.Draw(gradient, PrimitiveKind.Triangles, pixelSpace, new DrawStyle { Depth = DepthMode.Disabled });

            // ticks inside the bar from the right edge, labels to the right
            TickGenerator.TargetTickCount = Math.Max(2, (int)(height / PixelsPerTick));
            TickGenerator.Regenerate(range);
            foreach (Tick tick in TickGenerator.Ticks)
            {
                if (!tick.IsMajor) continue;
                float y = bottom - (float)range.Normalize(tick.Position) * height;
                rp.Primitives.Line(x1 - TickLength, y, 0, x1, y, 0);
                if (TickLabelStyle.IsVisible)
                    rp.DrawText(tick.Label, new Pixel(x1 + TickLabelPadding, y), TickLabelStyle.FontSize, TickLabelStyle.ForeColor, Alignment.MiddleLeft);
            }

            // border
            rp.Primitives.Line(x0, top, 0, x1, top, 0);
            rp.Primitives.Line(x1, top, 0, x1, bottom, 0);
            rp.Primitives.Line(x1, bottom, 0, x0, bottom, 0);
            rp.Primitives.Line(x0, bottom, 0, x0, top, 0);
            rp.Primitives.DrawLines(rp, pixelSpace, BorderStyle, DepthMode.Disabled);

            if (Label.IsVisible && !string.IsNullOrEmpty(Label.Text))
                rp.DrawText(Label.Text, new Pixel((x0 + x1) / 2, top - 6), Label.FontSize, Label.ForeColor, Alignment.LowerCenter);
        }
    }
}
