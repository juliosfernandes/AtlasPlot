using System;
using System.Collections.Generic;
using System.Linq;
using AtlasPlot.Plot3D.Rendering;
using Color = ScottPlot.Color;
using Pixel = ScottPlot.Pixel;
using PixelSize = ScottPlot.PixelSize;
using Alignment = ScottPlot.Alignment;
using LineStyle = ScottPlot.LineStyle;
using LegendItem = ScottPlot.LegendItem;
using LabelStyle = ScottPlot.LabelStyle;

namespace AtlasPlot.Plot3D
{
    /// <summary>Screen-space legend built from the plottables' <see cref="IPlottable3D.LegendItems"/> (like ScottPlot's Legend).</summary>
    public class Legend
    {
        private readonly Plot plot;

        internal Legend(Plot plot) { this.plot = plot; }

        /// <summary>True to show the legend (default false).</summary>
        public bool IsVisible { get; set; }
        /// <summary>Which corner of the plot it goes in.</summary>
        public Alignment Alignment { get; set; } = Alignment.UpperRight;
        /// <summary>
        /// The text's style (ScottPlot's, as for axis labels): <c>ForeColor</c> and <c>FontSize</c> are used, other
        /// properties are ignored by the legend. <see cref="FontColor"/> and <see cref="FontSize"/> are shortcuts.
        /// </summary>
        public LabelStyle LabelStyle { get; } = new LabelStyle { ForeColor = new Color(30, 30, 30), FontSize = 12f };

        /// <summary>Text size, in pixels (<see cref="LabelStyle"/>).</summary>
        public float FontSize { get { return LabelStyle.FontSize; } set { LabelStyle.FontSize = value; } }
        /// <summary>Text color (<see cref="LabelStyle"/>).</summary>
        public Color FontColor { get { return LabelStyle.ForeColor; } set { LabelStyle.ForeColor = value; } }
        /// <summary>Background color.</summary>
        public Color FillColor { get; set; } = new Color(255, 255, 255, 230);
        /// <summary>Style of the border.</summary>
        public LineStyle OutlineStyle { get; private set; } = new LineStyle { Color = new Color(0, 0, 0, 120), Width = 1f };
        /// <summary>Space between the legend and the plot edge, in pixels.</summary>
        public float Margin { get; set; } = 10f;
        /// <summary>Space between the border and the entries, in pixels.</summary>
        public float Padding { get; set; } = 8f;
        /// <summary>Size of each entry's color sample, in pixels.</summary>
        public float SwatchSize { get; set; } = 12f;

        /// <summary>The entries of the visible plottables that have legend text.</summary>
        public IEnumerable<LegendItem> GetItems()
        {
            return plot.PlottableList.Where(p => p.IsVisible).SelectMany(p => p.LegendItems).Where(i => i.HasLabel());
        }

        /// <summary>Draws the legend.</summary>
        public void Render(RenderPack rp)
        {
            if (!IsVisible) return;
            var items = GetItems().ToList();
            if (items.Count == 0) return;

            float rowHeight = 0, textWidth = 0;
            foreach (var item in items)
            {
                PixelSize s = rp.Graphics.MeasureText(item.LabelText, FontSize);
                textWidth = Math.Max(textWidth, s.Width);
                rowHeight = Math.Max(rowHeight, Math.Max(s.Height, SwatchSize));
            }
            rowHeight += 4;

            float width = Padding * 3 + SwatchSize + textWidth;
            float height = Padding * 2 + rowHeight * items.Count;

            float left, top;
            switch (Alignment)
            {
                case Alignment.UpperLeft: case Alignment.MiddleLeft: case Alignment.LowerLeft: left = Margin; break;
                case Alignment.UpperCenter: case Alignment.MiddleCenter: case Alignment.LowerCenter: left = (rp.Size.Width - width) / 2; break;
                default: left = rp.Size.Width - width - Margin; break;
            }
            switch (Alignment)
            {
                case Alignment.UpperLeft: case Alignment.UpperCenter: case Alignment.UpperRight: top = Margin; break;
                case Alignment.MiddleLeft: case Alignment.MiddleCenter: case Alignment.MiddleRight: top = (rp.Size.Height - height) / 2; break;
                default: top = rp.Size.Height - height - Margin; break;
            }

            var prim = rp.Primitives;
            var mvp = PrimitiveRenderer.PixelProjection(rp.Size);

            prim.Rect(left, top, left + width, top + height);
            prim.DrawTriangles(rp, mvp, FillColor, DepthMode.Disabled);

            prim.Line(left, top, 0, left + width, top, 0);
            prim.Line(left + width, top, 0, left + width, top + height, 0);
            prim.Line(left + width, top + height, 0, left, top + height, 0);
            prim.Line(left, top + height, 0, left, top, 0);
            prim.DrawLines(rp, mvp, OutlineStyle, DepthMode.Disabled);

            for (int i = 0; i < items.Count; i++)
            {
                var item = items[i];
                float rowCenter = top + Padding + rowHeight * (i + 0.5f);
                float sx = left + Padding;

                prim.Rect(sx, rowCenter - SwatchSize / 2, sx + SwatchSize, rowCenter + SwatchSize / 2);
                prim.DrawTriangles(rp, mvp, SwatchColor(item), DepthMode.Disabled);

                rp.DrawText(item.LabelText, new Pixel(sx + SwatchSize + Padding, rowCenter),
                    FontSize, FontColor, Alignment.MiddleLeft);
            }
        }

        private static Color SwatchColor(LegendItem item)
        {
            if (item.FillColor.A > 0) return item.FillColor;
            if (item.MarkerColor.A > 0) return item.MarkerColor;
            return item.LineColor;
        }
    }
}
