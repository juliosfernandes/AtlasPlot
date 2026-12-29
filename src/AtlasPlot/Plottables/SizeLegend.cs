using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Color = ScottPlot.Color;
using LabelStyle = ScottPlot.LabelStyle;
using Pixel = ScottPlot.Pixel;
using PixelRect = ScottPlot.PixelRect;

namespace AtlasPlot.Plottables
{
    /// <summary>
    /// The scale of the sizes of a <see cref="Scatter2D"/>: a few markers with the value each stands for, in a corner of
    /// the data area, with the look of the legend of the axes. Add it with <c>axes.Plot.Add.SizeLegend(scatter)</c>.
    /// </summary>
    public class SizeLegend : ScottPlot.IPlottable
    {
        private const float Gap = 6, Pad = 8;

        /// <summary>The scale of the <see cref="Scatter2D.SizeValues"/> of <paramref name="source"/>.</summary>
        public SizeLegend(Scatter2D source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            Source = source;
        }

        /// <summary>The scatter whose sizes are shown.</summary>
        public Scatter2D Source { get; }

        /// <summary>The corner or side of the data area it is in. Default the upper right corner.</summary>
        public ScottPlot.Alignment Alignment { get; set; } = ScottPlot.Alignment.UpperRight;

        /// <summary>The distance to the edges of the data area, in pixels.</summary>
        public float Margin { get; set; } = 8;

        /// <summary>The line over the markers; null (the default) for the <see cref="Scatter2D.SizeName"/> of the scatter.</summary>
        public string Title { get; set; }

        /// <summary>The values shown; null (the default) for three round ones.</summary>
        public double[] Values { get; set; }

        /// <summary>The text of a value: six digits at most by default.</summary>
        public Func<double, string> LabelFormatter { get; set; } = v => v.ToString("G6", CultureInfo.InvariantCulture);

        /// <summary>The size of the text, in pixels.</summary>
        public float FontSize { get; set; } = 12;

        /// <inheritdoc/>
        public bool IsVisible { get; set; } = true;

        /// <inheritdoc/>
        public ScottPlot.IAxes Axes { get; set; } = new ScottPlot.Axes();

        /// <inheritdoc/>
        public IEnumerable<ScottPlot.LegendItem> LegendItems { get { return ScottPlot.LegendItem.None; } }

        /// <summary>None: it takes no part in the limits of the axes.</summary>
        public ScottPlot.AxisLimits GetAxisLimits() { return ScottPlot.AxisLimits.NoLimits; }

        /// <summary>The values shown, the greatest first: <see cref="Values"/>, or 1, 2 and 5 times powers of ten up to the greatest of the scatter.</summary>
        public double[] GetValues()
        {
            if (Values != null) return Values.OrderByDescending(v => v).ToArray();
            double max = Source.GetSizeValueMax();
            if (!(max > 0) || double.IsInfinity(max)) return new double[0];
            var values = new List<double>();
            int exponent = (int)Math.Floor(Math.Log10(max)) + 1;
            for (; values.Count < 3; exponent--)
                foreach (int digit in new[] { 5, 2, 1 })
                {
                    double v = exponent >= 0 ? digit * Math.Pow(10, exponent) : digit / Math.Pow(10, -exponent);
                    if (v <= max * (1 + 1e-9) && values.Count < 3) values.Add(v);
                }
            return values.ToArray();
        }

        /// <inheritdoc/>
        public void Render(ScottPlot.RenderPack rp)
        {
            if (!Source.IsVisible || Source.SizeValues == null || Source.PointSizes != null) return;
            double[] values = GetValues();
            float[] sizes = values.Select(v => Source.GetMarkerSize(v)).ToArray();
            if (values.Length == 0 || sizes.Max() <= 0) return;

            ScottPlot.Legend legend = rp.Plot.Legend;
            Color ink = legend.FontColor ?? ScottPlot.Colors.Black;
            var text = new LabelStyle { FontSize = FontSize, ForeColor = ink, Alignment = ScottPlot.Alignment.MiddleLeft };
            string title = Title ?? Source.SizeName;
            string[] labels = values.Select(v => LabelFormatter == null ? v.ToString("G6", CultureInfo.InvariantCulture) : LabelFormatter(v) ?? "").ToArray();
            ScottPlot.PixelSize[] measured = labels.Select(l => text.Measure(l, rp.Paint).Size).ToArray();
            ScottPlot.PixelSize head = string.IsNullOrEmpty(title) ? new ScottPlot.PixelSize(0f, 0f) : text.Measure(title, rp.Paint).Size;

            float column = sizes.Max();
            float[] rows = sizes.Select((s, i) => Math.Max(s, measured[i].Height)).ToArray();
            float width = Math.Max(head.Width, column + Gap + measured.Max(m => m.Width)) + 2 * Pad;
            float height = rows.Sum() + Gap * (rows.Length - 1) + (head.Height > 0 ? head.Height + Gap : 0) + 2 * Pad;
            PixelRect box = Place(rp.DataRect, width, height);
            ScottPlot.Drawing.FillRectangle(rp.Canvas, box, rp.Paint, legend.BackgroundFillStyle);
            ScottPlot.Drawing.DrawRectangle(rp.Canvas, box, rp.Paint, legend.OutlineStyle);

            float y = box.Top + Pad;
            if (head.Height > 0)
            {
                text.Render(rp.Canvas, new Pixel(box.Left + Pad, y + head.Height / 2), rp.Paint, title);
                y += head.Height + Gap;
            }
            var marker = new ScottPlot.MarkerStyle
            {
                Shape = Source.MarkerShape, FillColor = ink.WithAlpha((byte)50), LineColor = ink, LineWidth = 1, OutlineColor = ink, OutlineWidth = 1,
            };
            for (int i = 0; i < values.Length; i++)
            {
                marker.Size = sizes[i];
                float middle = y + rows[i] / 2;
                if (sizes[i] > 0) ScottPlot.Drawing.DrawMarker(rp.Canvas, rp.Paint, new Pixel(box.Left + Pad + column / 2, middle), marker);
                text.Render(rp.Canvas, new Pixel(box.Left + Pad + column + Gap, middle), rp.Paint, labels[i]);
                y += rows[i] + Gap;
            }
        }

        private PixelRect Place(PixelRect area, float width, float height)
        {
            string at = Alignment.ToString();   // UpperLeft, MiddleCenter, LowerRight...
            float x = at.EndsWith("Left") ? area.Left + Margin : at.EndsWith("Right") ? area.Right - Margin - width : (area.Left + area.Right - width) / 2;
            float y = at.StartsWith("Upper") ? area.Top + Margin : at.StartsWith("Lower") ? area.Bottom - Margin - height : (area.Top + area.Bottom - height) / 2;
            return new PixelRect(x, x + width, y + height, y);
        }
    }
}
