using System;
using System.Collections.Generic;
using System.Linq;
using AtlasPlot.Plot3D.Rendering;

namespace AtlasPlot.Plot3D
{
    /// <summary>Screen-space legend built from the plottables' <see cref="IPlottable3D.LegendItems"/> (like ScottPlot's Legend).</summary>
    public class Legend
    {
        private readonly Plot plot;

        internal Legend(Plot plot) { this.plot = plot; }

        public bool IsVisible { get; set; }
        public Alignment Alignment { get; set; } = Alignment.UpperRight;
        public float FontSize { get; set; } = 12f;
        public Color FontColor { get; set; } = new Color(30, 30, 30);
        public Color BackgroundColor { get; set; } = new Color(255, 255, 255, 230);
        public LineStyle OutlineStyle { get; private set; } = new LineStyle { Color = new Color(0, 0, 0, 120) };
        public float Margin { get; set; } = 10f;
        public float Padding { get; set; } = 8f;
        public float SwatchSize { get; set; } = 12f;

        public IEnumerable<LegendItem> GetItems()
        {
            return plot.PlottableList.Where(p => p.IsVisible).SelectMany(p => p.LegendItems).Where(i => i.IsVisible);
        }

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
            prim.DrawTriangles(rp, mvp, BackgroundColor, DepthMode.Disabled);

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
