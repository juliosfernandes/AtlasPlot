using System;
using System.Collections.Generic;
using SkiaSharp;
using Color = ScottPlot.Color;
using Colors = ScottPlot.Colors;
using Pixel = ScottPlot.Pixel;
using PixelRect = ScottPlot.PixelRect;

namespace AtlasPlot.Plottables
{
    /// <summary>What dragging a plottable's item moves.</summary>
    public enum DragMode
    {
        /// <summary>Not draggable: the drag goes on to the next gesture (the zoom rectangle).</summary>
        None,

        /// <summary>The item under the mouse.</summary>
        Item,

        /// <summary>The whole plottable.</summary>
        Plottable,

        /// <summary>The selected items when the drag starts on one of them, otherwise the item under the mouse.</summary>
        Selection,
    }

    /// <summary>What of a marker is in proportion to its value of <see cref="Scatter2D.SizeValues"/>.</summary>
    public enum MarkerSizeScale
    {
        /// <summary>Its area, which is what the eye compares: twice the value looks twice as large.</summary>
        Area,

        /// <summary>Its diameter: twice the value has four times the area.</summary>
        Diameter,
    }

    /// <summary>
    /// Points (and, optionally, a line through them) in a 2D axes, with the AtlasPlot capabilities that ScottPlot's own
    /// plottables do not have: a click selects a point, a rectangle selects or deselects the points inside it, and the
    /// point under the mouse is highlighted. A third and a fourth variable can set the size (<see cref="SizeValues"/>) and
    /// the color (<see cref="ColorValues"/>) of each marker. Add it with <c>axes.Plot.Add.Scatter2D(xs, ys)</c>.
    /// </summary>
    public class Scatter2D : ScottPlot.IPlottable, ScottPlot.IHasColorAxis, IHitTestable, ISelectable, ISelectableRegion, ISelectionPreview, IHighlightable, IDraggable
    {
        private readonly SortedSet<int> selected = new SortedSet<int>();
        private Pixel[] pixels = new Pixel[0];   // where each point was drawn at the last render, in figure pixels
        private float[] sizes;                   // and with which diameter; null: MarkerSize for all
        private HitTestResult highlight;

        /// <summary>Points at (<paramref name="xs"/>[i], <paramref name="ys"/>[i]); the arrays are used, not copied.</summary>
        public Scatter2D(double[] xs, double[] ys)
        {
            SetData(xs, ys);
        }

        /// <summary>The X values (dragging changes them).</summary>
        public double[] Xs { get; private set; }
        /// <summary>The Y values (dragging changes them).</summary>
        public double[] Ys { get; private set; }
        /// <summary>Number of points.</summary>
        public int Count { get { return Xs.Length; } }

        /// <summary>Replaces the points (the selection is cleared, and the values, colors and sizes per point when their number is another).</summary>
        public void SetData(double[] xs, double[] ys)
        {
            if (xs == null || ys == null || xs.Length != ys.Length) throw new ArgumentException("one y per x");
            Xs = xs;
            Ys = ys;
            pixels = new Pixel[0];
            sizes = null;
            highlight = null;
            // what was given per point no longer fits another number of them
            if (colorValues != null && colorValues.Length != xs.Length) colorValues = null;
            if (pointColors != null && pointColors.Length != xs.Length) pointColors = null;
            if (sizeValues != null && sizeValues.Length != xs.Length) sizeValues = null;
            if (pointSizes != null && pointSizes.Length != xs.Length) pointSizes = null;
            if (selected.Count > 0) { selected.Clear(); OnSelectionChanged(); }
        }

        /// <summary>The markers (ScottPlot's style): filled circles of 6 pixels by default.</summary>
        public ScottPlot.MarkerStyle MarkerStyle { get; } = new ScottPlot.MarkerStyle
        {
            Shape = ScottPlot.MarkerShape.FilledCircle, Size = 6, LineWidth = 1.5f, MarkerColor = Color.FromHex("#1F77B4"),
        };

        /// <summary>The line through the points (ScottPlot's style); not drawn while its width is 0, the default.</summary>
        public ScottPlot.LineStyle LineStyle { get; } = new ScottPlot.LineStyle { Width = 0, Color = Color.FromHex("#1F77B4") };

        /// <summary>Color of the markers (<see cref="MarkerStyle"/>).</summary>
        public Color MarkerColor { get { return MarkerStyle.MarkerColor; } set { MarkerStyle.MarkerColor = value; } }

        /// <summary>Diameter of the markers, in pixels (<see cref="MarkerStyle"/>).</summary>
        public float MarkerSize { get { return MarkerStyle.Size; } set { MarkerStyle.Size = value; } }

        /// <summary>Shape of the markers (<see cref="MarkerStyle"/>).</summary>
        public ScottPlot.MarkerShape MarkerShape { get { return MarkerStyle.Shape; } set { MarkerStyle.Shape = value; } }

        /// <summary>Color of the line (<see cref="LineStyle"/>).</summary>
        public Color LineColor { get { return LineStyle.Color; } set { LineStyle.Color = value; } }

        /// <summary>Width of the line in pixels (<see cref="LineStyle"/>); 0, the default, draws no line.</summary>
        public float LineWidth { get { return LineStyle.Width; } set { LineStyle.Width = value; } }

        /// <summary>Text of the scatter in the legend (null: not in the legend).</summary>
        public string LegendText { get; set; }

        /// <summary>Color of the ring around selected points.</summary>
        public Color SelectionColor { get; set; } = new Color(255, 130, 0);

        /// <summary>Diameter of the ring around selected points, in pixels.</summary>
        public float SelectionMarkerSize { get; set; } = 11;

        /// <summary>Diameter of the marker drawn over the point under the mouse, in pixels.</summary>
        public float HighlightMarkerSize { get; set; } = 10;

        /// <summary>Sets <see cref="MarkerColor"/> and <see cref="LineColor"/> together; reads <see cref="MarkerColor"/>.</summary>
        public Color Color
        {
            get { return MarkerColor; }
            set { MarkerColor = value; LineColor = value; }
        }

        /// <summary>Color of the point under the mouse.</summary>
        public Color HighlightColor { get; set; } = new Color(255, 190, 0);

        // a color per point

        private double[] colorValues, sizeValues;
        private Color[] pointColors;
        private float[] pointSizes;

        /// <summary>
        /// A value per point, shown as its color through the <see cref="Colormap"/> (null: none). Setting it without a colormap
        /// sets Viridis. A colorbar shows the scale: <c>axes.Plot.Add.ColorBar(scatter)</c>. A point whose value is NaN is gray.
        /// </summary>
        public double[] ColorValues
        {
            get { return colorValues; }
            set
            {
                CheckLength(value);
                colorValues = value;
                if (value != null && Colormap == null) Colormap = new ScottPlot.Colormaps.Viridis();
            }
        }

        /// <summary>If set, the markers are colored by <see cref="ColorValues"/>, or by their Y value without them. The line keeps its color.</summary>
        public ScottPlot.IColormap Colormap { get; set; }

        /// <summary>The values at the ends of the colormap (null: the least and the greatest of the data).</summary>
        public ScottPlot.CoordinateRange? ColormapRange { get; set; }

        /// <summary>A color per point, instead of the colormap and <see cref="MarkerColor"/> (null: none).</summary>
        public Color[] PointColors { get { return pointColors; } set { CheckLength(value); pointColors = value; } }

        /// <summary>What <see cref="ColorValues"/> are, for the label of the point under the mouse.</summary>
        public string ColorName { get; set; }

        /// <summary>The values at the ends of the colormap, and of a colorbar.</summary>
        public ScottPlot.Range GetRange()
        {
            if (ColormapRange.HasValue) return new ScottPlot.Range(ColormapRange.Value.Min, ColormapRange.Value.Max);
            double min = double.PositiveInfinity, max = double.NegativeInfinity;
            foreach (double v in colorValues ?? Ys)
            {
                if (double.IsNaN(v) || double.IsInfinity(v)) continue;
                if (v < min) min = v;
                if (v > max) max = v;
            }
            return min <= max ? new ScottPlot.Range(min, max) : new ScottPlot.Range(0, 0);
        }

        // a size per point

        /// <summary>
        /// A value per point, shown as the size of its marker (null: none): in proportion to it, by area
        /// (<see cref="SizeScale"/>), the greatest with the largest diameter of <see cref="SizeRange"/>. A point whose value is
        /// zero, negative or NaN has no marker. The small markers are drawn over the large ones, and
        /// <c>axes.Plot.Add.SizeLegend(scatter)</c> shows the scale.
        /// </summary>
        public double[] SizeValues { get { return sizeValues; } set { CheckLength(value); sizeValues = value; } }

        /// <summary>
        /// The diameters of the markers of <see cref="SizeValues"/>, in pixels: the greatest value has the largest, and those
        /// that would be smaller than the least are drawn with it, so that they are seen. Default 3 to 40.
        /// </summary>
        public ScottPlot.CoordinateRange SizeRange { get; set; } = new ScottPlot.CoordinateRange(3, 40);

        /// <summary>Whether the area of a marker is in proportion to its value (the default) or its diameter.</summary>
        public MarkerSizeScale SizeScale { get; set; }

        /// <summary>The value drawn with the largest diameter (null: the greatest of the data). Set the same in several scatters to compare their sizes.</summary>
        public double? SizeValueMax { get; set; }

        /// <summary>The diameter of each marker in pixels, instead of <see cref="SizeValues"/> and <see cref="MarkerSize"/> (null: none); 0 for no marker.</summary>
        public float[] PointSizes { get { return pointSizes; } set { CheckLength(value); pointSizes = value; } }

        /// <summary>What <see cref="SizeValues"/> are, for the label of the point under the mouse and the title of a <see cref="SizeLegend"/>.</summary>
        public string SizeName { get; set; }

        /// <summary>The value drawn with the largest diameter: <see cref="SizeValueMax"/>, or the greatest of <see cref="SizeValues"/>; 0 when there is none.</summary>
        public double GetSizeValueMax()
        {
            if (SizeValueMax.HasValue) return SizeValueMax.Value;
            double max = 0;
            if (sizeValues != null) foreach (double v in sizeValues) if (v > max && !double.IsInfinity(v)) max = v;
            return max;
        }

        /// <summary>The diameter, in pixels, of the marker of a point whose value of <see cref="SizeValues"/> is <paramref name="value"/>.</summary>
        public float GetMarkerSize(double value) { return GetMarkerSize(value, GetSizeValueMax()); }

        private float GetMarkerSize(double value, double max)
        {
            if (!(value > 0) || !(max > 0) || double.IsInfinity(value)) return 0;
            double part = SizeScale == MarkerSizeScale.Area ? Math.Sqrt(value / max) : value / max;
            return (float)Math.Max(SizeRange.Min, part * SizeRange.Max);
        }

        private void CheckLength(Array values)
        {
            if (values != null && values.Length != Xs.Length) throw new ArgumentException("one value per point is required");
        }

        // the label of the point under the mouse

        /// <summary>Writes the values of the point under the mouse beside it, when it has any (<see cref="SizeValues"/>, <see cref="ColorValues"/>) or there is a <see cref="HighlightLabelFormatter"/>. True by default.</summary>
        public bool ShowHighlightLabel { get; set; } = true;

        /// <summary>The text of the label of the point under the mouse, from its index; null (the default) for its size and color values.</summary>
        public Func<int, string> HighlightLabelFormatter { get; set; }

        /// <summary>The label of the point under the mouse.</summary>
        public ScottPlot.LabelStyle HighlightLabelStyle { get; } = MouseLabel.NewStyle();

        private string HighlightText(int index)
        {
            if (HighlightLabelFormatter != null) return HighlightLabelFormatter(index);
            string text = sizeValues == null ? "" : ValueText(SizeName ?? Localization.Get("Size"), sizeValues[index]);
            if (colorValues != null) text += (text.Length > 0 ? "\n" : "") + ValueText(ColorName ?? Localization.Get("Color"), colorValues[index]);
            return text;
        }

        private static string ValueText(string name, double value)
        {
            return (name.Length > 0 ? name + ": " : "") + value.ToString("G6", System.Globalization.CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// What a left drag on a point moves: nothing (the default, so the drag zooms), that point, or all the points.
        /// Dragging changes the values in <see cref="Xs"/> and <see cref="Ys"/>, the arrays given to the constructor.
        /// </summary>
        public DragMode DragMode { get; set; }

        /// <summary>Raised while the points are dragged (<see cref="DraggedIndex"/> says which one; -1: several).</summary>
        public event EventHandler Dragged;

        /// <summary>The point being dragged, -1 when the whole plottable is dragged, or when nothing is.</summary>
        public int DraggedIndex { get; private set; } = -1;

        private bool draggingAll;
        private int[] draggingSet;   // DragMode.Selection: the points moved together
        private ScottPlot.Coordinates dragFrom;

        /// <inheritdoc/>
        public bool BeginDrag(HitTestResult hit)
        {
            if (DragMode == DragMode.None || hit == null || hit.Plottable != this) return false;
            int index = hit.Index;
            if (index < 0 || index >= Xs.Length) return false;
            Pixel pixel = float.IsNaN(hit.Pixel.X) ? pixels[index] : hit.Pixel;
            draggingAll = DragMode == DragMode.Plottable;
            draggingSet = DragMode == DragMode.Selection && selected.Contains(index) ? new List<int>(selected).ToArray() : null;
            DraggedIndex = draggingAll || draggingSet != null ? -1 : index;
            dragFrom = Axes.GetCoordinates(pixel);
            return true;
        }

        /// <inheritdoc/>
        public void DragTo(Pixel pixel)
        {
            ScottPlot.Coordinates to = Axes.GetCoordinates(pixel);
            if (draggingAll)
            {
                double dx = to.X - dragFrom.X, dy = to.Y - dragFrom.Y;
                for (int i = 0; i < Xs.Length; i++) { Xs[i] += dx; Ys[i] += dy; }
                dragFrom = to;
            }
            else if (draggingSet != null)
            {
                double dx = to.X - dragFrom.X, dy = to.Y - dragFrom.Y;
                foreach (int i in draggingSet) { Xs[i] += dx; Ys[i] += dy; }
                dragFrom = to;
            }
            else if (DraggedIndex >= 0)
            {
                Xs[DraggedIndex] = to.X;
                Ys[DraggedIndex] = to.Y;
            }
            else return;
            EventHandler handler = Dragged;
            if (handler != null) handler(this, EventArgs.Empty);
        }

        /// <inheritdoc/>
        public void EndDrag()
        {
            DraggedIndex = -1;
            draggingAll = false;
            draggingSet = null;
        }

        /// <summary>Removes the selected points (new <see cref="Xs"/> and <see cref="Ys"/> arrays); returns how many.</summary>
        public int RemoveSelected()
        {
            int removed = selected.Count;
            if (removed == 0) return 0;
            var xs = new List<double>(Xs.Length - removed);
            var ys = new List<double>(Xs.Length - removed);
            for (int i = 0; i < Xs.Length; i++)
                if (!selected.Contains(i)) { xs.Add(Xs[i]); ys.Add(Ys[i]); }
            double[] keptColorValues = Unselected(colorValues), keptSizeValues = Unselected(sizeValues);
            Color[] keptColors = Unselected(pointColors);
            float[] keptSizes = Unselected(pointSizes);
            colorValues = sizeValues = null;
            pointColors = null;
            pointSizes = null;
            var before = new SortedSet<int>(selected);
            selected.Clear();
            SetData(xs.ToArray(), ys.ToArray());
            colorValues = keptColorValues;
            sizeValues = keptSizeValues;
            pointColors = keptColors;
            pointSizes = keptSizes;
            if (before.Count > 0) OnSelectionChanged();   // once the points and all they have are the new ones
            return removed;
        }

        private T[] Unselected<T>(T[] values)
        {
            if (values == null) return null;
            var kept = new List<T>(values.Length);
            for (int i = 0; i < values.Length; i++) if (!selected.Contains(i)) kept.Add(values[i]);
            return kept.ToArray();
        }

        // ScottPlot.IPlottable

        /// <inheritdoc/>
        public bool IsVisible { get; set; } = true;

        /// <inheritdoc/>
        public ScottPlot.IAxes Axes { get; set; } = new ScottPlot.Axes();

        /// <inheritdoc/>
        public IEnumerable<ScottPlot.LegendItem> LegendItems
        {
            get
            {
                if (string.IsNullOrEmpty(LegendText)) return ScottPlot.LegendItem.None;
                ScottPlot.MarkerStyle marker = MarkerStyle;
                if (Colormap != null && pointColors == null)
                    marker = new ScottPlot.MarkerStyle(MarkerStyle.Shape, MarkerStyle.Size, Colormap.GetColor(0.5)) { LineWidth = MarkerStyle.LineWidth };
                return new[] { new ScottPlot.LegendItem { LabelText = LegendText, LineStyle = LineStyle, MarkerStyle = marker } };
            }
        }

        /// <inheritdoc/>
        public ScottPlot.AxisLimits GetAxisLimits()
        {
            double left = double.PositiveInfinity, right = double.NegativeInfinity, bottom = double.PositiveInfinity, top = double.NegativeInfinity;
            for (int i = 0; i < Xs.Length; i++)
            {
                if (double.IsNaN(Xs[i]) || double.IsNaN(Ys[i])) continue;
                left = Math.Min(left, Xs[i]); right = Math.Max(right, Xs[i]);
                bottom = Math.Min(bottom, Ys[i]); top = Math.Max(top, Ys[i]);
            }
            return left <= right ? new ScottPlot.AxisLimits(left, right, bottom, top) : ScottPlot.AxisLimits.NoLimits;
        }

        /// <inheritdoc/>
        public void Render(ScottPlot.RenderPack rp)
        {
            SKCanvas canvas = rp.Canvas;
            var drawn = new Pixel[Xs.Length];
            for (int i = 0; i < Xs.Length; i++)
            {
                ScottPlot.Pixel p = Axes.GetPixel(new ScottPlot.Coordinates(Xs[i], Ys[i]));
                drawn[i] = new Pixel(p.X, p.Y);
            }
            pixels = drawn;
            float[] diameters = Diameters();
            sizes = diameters;

            if (LineStyle.IsVisible && LineStyle.Width > 0 && drawn.Length > 1)
                ScottPlot.Drawing.DrawLines(canvas, rp.Paint, ThinnedLine(drawn), LineStyle);

            Func<int, Color> colors = Coloring();
            if (diameters != null || colors != null) DrawEach(rp, drawn, diameters, colors);
            else if (MarkerStyle.IsVisible && MarkerStyle.Size > 0)
                ScottPlot.Drawing.DrawMarkers(canvas, rp.Paint, ThinnedMarkers(drawn, rp.DataRect), MarkerStyle);

            if (selected.Count > 0)
                using (var halo = Paint(Colors.White, SKPaintStyle.Stroke, 4))
                using (var ring = Paint(SelectionColor, SKPaintStyle.Stroke, 2))
                    foreach (int i in selected)
                    {
                        if (i < 0 || i >= drawn.Length) continue;
                        float r = Math.Max(SelectionMarkerSize, diameters == null ? 0 : diameters[i] + 5) / 2;
                        canvas.DrawCircle(drawn[i].X, drawn[i].Y, r, halo);
                        canvas.DrawCircle(drawn[i].X, drawn[i].Y, r, ring);
                    }

            int highlighted = highlight == null ? -1 : highlight.Index;
            if (highlighted < 0 || highlighted >= drawn.Length) return;
            float around = HighlightMarkerSize / 2;
            if (diameters != null || colors != null)
            {
                // its size and its color say something: the marker again, over those that cover it, and a ring around it
                DrawOne(rp, drawn, diameters, colors, highlighted);
                around = Math.Max(around, (diameters == null ? MarkerStyle.Size : diameters[highlighted]) / 2 + 2);
                using (var edge = Paint(Colors.Black, SKPaintStyle.Stroke, 4))
                using (var ring = Paint(HighlightColor, SKPaintStyle.Stroke, 2.5f))
                {
                    canvas.DrawCircle(drawn[highlighted].X, drawn[highlighted].Y, around, edge);
                    canvas.DrawCircle(drawn[highlighted].X, drawn[highlighted].Y, around, ring);
                }
            }
            else
                using (var fill = Paint(HighlightColor, SKPaintStyle.Fill, 0))
                using (var edge = Paint(Colors.Black, SKPaintStyle.Stroke, 1))
                {
                    canvas.DrawCircle(drawn[highlighted].X, drawn[highlighted].Y, around, fill);
                    canvas.DrawCircle(drawn[highlighted].X, drawn[highlighted].Y, around, edge);
                }
            if (ShowHighlightLabel && IsFinite(drawn[highlighted]))
                MouseLabel.Draw(rp, HighlightLabelStyle, HighlightText(highlighted), drawn[highlighted], around + 5, around + 5);
        }

        // the diameter of each marker, or null when all have MarkerSize
        private float[] Diameters()
        {
            if (pointSizes != null) return (float[])pointSizes.Clone();
            if (sizeValues == null) return null;
            double max = GetSizeValueMax();
            return Array.ConvertAll(sizeValues, v => GetMarkerSize(v, max));
        }

        // the color of each marker, or null when all have MarkerColor
        private Func<int, Color> Coloring()
        {
            Color[] own = pointColors;
            if (own != null) return i => own[i];
            ScottPlot.IColormap map = Colormap;
            if (map == null) return null;
            double[] values = colorValues ?? Ys;
            ScottPlot.Range range = GetRange();
            byte alpha = MarkerStyle.MarkerColor.A;
            // 256 colors, found once
            var table = new Color[256];
            for (int k = 0; k < table.Length; k++) table[k] = map.GetColor(k / 255.0).WithAlpha(alpha);
            double span = range.Max - range.Min;
            return i =>
            {
                double v = values[i];
                if (double.IsNaN(v)) return new Color(160, 160, 160, alpha);
                double part = span > 0 ? (v - range.Min) / span : 0.5;
                return table[(int)Math.Round(255 * Math.Max(0, Math.Min(1, part)))];
            };
        }

        // the markers one by one: in their order when they have one size, the largest first when not, so that none hides a smaller one
        private void DrawEach(ScottPlot.RenderPack rp, Pixel[] points, float[] diameters, Func<int, Color> colors)
        {
            PixelRect area = rp.DataRect;
            float left = area.Left, right = area.Right, top = Math.Min(area.Top, area.Bottom), bottom = Math.Max(area.Top, area.Bottom);
            var order = new List<int>(points.Length);
            for (int i = 0; i < points.Length; i++)
            {
                float reach = (diameters == null ? MarkerStyle.Size : diameters[i]) / 2 + MarkerStyle.LineWidth + MarkerStyle.OutlineWidth;
                Pixel p = points[i];
                if (p.X >= left - reach && p.X <= right + reach && p.Y >= top - reach && p.Y <= bottom + reach) order.Add(i);
            }
            if (diameters != null)
            {
                int[] sorted = order.ToArray();
                Array.Sort(sorted, (a, b) => { int c = diameters[b].CompareTo(diameters[a]); return c != 0 ? c : a.CompareTo(b); });
                order = new List<int>(sorted);
            }
            else if (points.Length >= ThinningCount && MarkerStyle.MarkerColor.A == 255 && pointColors == null)
            {
                // of the points on the same pixel, the last covers the others
                var taken = new HashSet<long>();
                var kept = new List<int>();
                for (int k = order.Count - 1; k >= 0; k--)
                    if (taken.Add((long)Math.Floor(points[order[k]].X) << 32 | (uint)(int)Math.Floor(points[order[k]].Y))) kept.Add(order[k]);
                kept.Reverse();
                order = kept;
            }
            foreach (int i in order) DrawOne(rp, points, diameters, colors, i);
        }

        private void DrawOne(ScottPlot.RenderPack rp, Pixel[] points, float[] diameters, Func<int, Color> colors, int index)
        {
            float size = MarkerStyle.Size;
            Color fill = MarkerStyle.FillColor, line = MarkerStyle.LineColor;
            float diameter = diameters == null ? size : diameters[index];
            if (!MarkerStyle.IsVisible || !(diameter > 0) || !IsFinite(points[index])) return;
            try
            {
                MarkerStyle.Size = diameter;
                if (colors != null) MarkerStyle.FillColor = MarkerStyle.LineColor = colors(index);
                ScottPlot.Drawing.DrawMarker(rp.Canvas, rp.Paint, points[index], MarkerStyle);
            }
            finally
            {
                MarkerStyle.Size = size;
                MarkerStyle.FillColor = fill;
                MarkerStyle.LineColor = line;
            }
        }

        /// <summary>
        /// The number of points from which only those that change the picture are drawn: of the points of the line in the
        /// same column of pixels, the first, the last, the lowest and the highest; of the markers, those inside the data
        /// area, one per pixel. Default 10,000; <c>int.MaxValue</c> draws every point. All of them can still be hit and selected.
        /// </summary>
        public int ThinningCount { get; set; } = 10000;

        private Pixel[] ThinnedLine(Pixel[] points)
        {
            if (points.Length < ThinningCount ) return points;
            var kept = new List<Pixel>(points.Length / 4);
            int i = 0;
            while (i < points.Length)
            {
                if (!IsFinite(points[i])) { kept.Add(points[i++]); continue; }
                double column = Math.Floor(points[i].X);
                int first = i, low = i, high = i;
                for (i++; i < points.Length && IsFinite(points[i]) && Math.Floor(points[i].X) == column; i++)
                {
                    if (points[i].Y < points[low].Y) low = i;
                    if (points[i].Y > points[high].Y) high = i;
                }
                // in their order along the line
                int last = i - 1, a = Math.Min(low, high), b = Math.Max(low, high);
                kept.Add(points[first]);
                if (a != first && a != last) kept.Add(points[a]);
                if (b != a && b != first && b != last) kept.Add(points[b]);
                if (last != first) kept.Add(points[last]);
            }
            return kept.ToArray();
        }

        private Pixel[] ThinnedMarkers(Pixel[] points, PixelRect area)
        {
            if (points.Length < ThinningCount) return points;
            float margin = MarkerStyle.Size + MarkerStyle.LineWidth;
            float left = area.Left - margin, top = Math.Min(area.Top, area.Bottom) - margin;
            int width = (int)(Math.Abs(area.Right - area.Left) + 2 * margin) + 1, height = (int)(Math.Abs(area.Bottom - area.Top) + 2 * margin) + 1;
            if (width < 1 || height < 1 || (long)width * height > 1 << 28) return points;
            // translucent markers on one another add up: all of those inside are drawn
            bool all = MarkerStyle.MarkerColor.A < 255;
            var taken = new System.Collections.BitArray(all ? 0 : width * height);
            var kept = new List<Pixel>();
            foreach (Pixel p in points)
            {
                float x = p.X - left, y = p.Y - top;
                if (!(x >= 0 && y >= 0 && x < width && y < height)) continue;
                if (!all)
                {
                    int cell = (int)y * width + (int)x;
                    if (taken[cell]) continue;
                    taken[cell] = true;
                }
                kept.Add(p);
            }
            return kept.ToArray();
        }

        private static bool IsFinite(Pixel p) { return !(float.IsNaN(p.X) || float.IsInfinity(p.X) || float.IsNaN(p.Y) || float.IsInfinity(p.Y)); }

        private static SKPaint Paint(Color c, SKPaintStyle style, float width)
        {
            return new SKPaint { Color = new SKColor(c.R, c.G, c.B, c.A), Style = style, StrokeWidth = width, IsAntialias = true };
        }

        // AtlasPlot capabilities

        /// <inheritdoc/>
        public HitTestResult HitTest(Pixel pixel, float tolerance)
        {
            int best = -1;
            float bestDistance = tolerance;
            float[] diameters = sizes;
            if (diameters != null && diameters.Length != pixels.Length) diameters = null;
            for (int i = 0; i < pixels.Length; i++)
            {
                float d = pixels[i].DistanceFrom(pixel);
                if (diameters != null)
                {
                    // to the edge of the marker; of those the mouse is inside, the smallest, which is drawn over the others
                    if (!(diameters[i] > 0)) continue;
                    d = Math.Max(0, d - diameters[i] / 2);
                    if (d == bestDistance && best >= 0 && diameters[i] > diameters[best]) continue;
                }
                if (d <= bestDistance) { bestDistance = d; best = i; }
            }
            if (best < 0) return null;
            return new HitTestResult(this, best, new Coordinates3D(Xs[best], Ys[best], 0), bestDistance);
        }

        /// <inheritdoc/>
        public IReadOnlyCollection<int> SelectedIndices { get { return new List<int>(selected); } }

        /// <inheritdoc/>
        public event EventHandler SelectionChanged;

        /// <inheritdoc/>
        public void Select(HitTestResult hit, bool add)
        {
            if (hit == null || hit.Plottable != this) return;
            int index = hit.Index;
            if (index < 0 || index >= Xs.Length) return;
            if (!add) selected.Clear();
            if (add && selected.Contains(index)) selected.Remove(index);   // Ctrl-click toggles
            else selected.Add(index);
            OnSelectionChanged();
        }

        /// <inheritdoc/>
        public void ClearSelection()
        {
            if (selected.Count == 0) return;
            selected.Clear();
            OnSelectionChanged();
        }

        /// <inheritdoc/>
        public void SelectRegion(PixelRect region, bool deselect)
        {
            bool changed = false;
            for (int i = 0; i < pixels.Length; i++)
            {
                if (!region.Contains(pixels[i])) continue;
                changed |= deselect ? selected.Remove(i) : selected.Add(i);
            }
            if (changed) OnSelectionChanged();
        }

        private SortedSet<int> previewBase;   // the selection before the rectangle being dragged

        /// <inheritdoc/>
        public void PreviewRegion(PixelRect region, bool deselect)
        {
            if (previewBase == null) previewBase = new SortedSet<int>(selected);
            selected.Clear();
            selected.UnionWith(previewBase);
            for (int i = 0; i < pixels.Length; i++)
            {
                if (!region.Contains(pixels[i])) continue;
                if (deselect) selected.Remove(i); else selected.Add(i);
            }
        }

        /// <inheritdoc/>
        public void EndPreview()
        {
            if (previewBase == null) return;
            selected.Clear();
            selected.UnionWith(previewBase);
            previewBase = null;
        }

        /// <inheritdoc/>
        public HitTestResult Highlight
        {
            get { return highlight; }
            set { highlight = value; }
        }

        private void OnSelectionChanged()
        {
            EventHandler handler = SelectionChanged;
            if (handler != null) handler(this, EventArgs.Empty);
        }
    }
}
