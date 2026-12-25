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

    /// <summary>
    /// Points (and, optionally, a line through them) in a 2D axes, with the AtlasPlot capabilities that ScottPlot's own
    /// plottables do not have: a click selects a point, a rectangle selects or deselects the points inside it, and the
    /// point under the mouse is highlighted. Add it with <c>axes.Plot.Add.Scatter2D(xs, ys)</c>.
    /// </summary>
    public class Scatter2D : ScottPlot.IPlottable, IHitTestable, ISelectable, ISelectableRegion, ISelectionPreview, IHighlightable, IDraggable
    {
        private readonly SortedSet<int> selected = new SortedSet<int>();
        private Pixel[] pixels = new Pixel[0];   // where each point was drawn at the last render, in figure pixels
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

        /// <summary>Replaces the points (the selection is cleared).</summary>
        public void SetData(double[] xs, double[] ys)
        {
            if (xs == null || ys == null || xs.Length != ys.Length) throw new ArgumentException("one y per x");
            Xs = xs;
            Ys = ys;
            pixels = new Pixel[0];
            highlight = null;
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
            SetData(xs.ToArray(), ys.ToArray());   // clears the selection and raises SelectionChanged
            return removed;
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
                return new[] { new ScottPlot.LegendItem { LabelText = LegendText, LineStyle = LineStyle, MarkerStyle = MarkerStyle } };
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

            if (LineStyle.IsVisible && LineStyle.Width > 0 && drawn.Length > 1)
                ScottPlot.Drawing.DrawLines(canvas, rp.Paint, ThinnedLine(drawn), LineStyle);

            if (MarkerStyle.IsVisible && MarkerStyle.Size > 0)
                ScottPlot.Drawing.DrawMarkers(canvas, rp.Paint, ThinnedMarkers(drawn, rp.DataRect), MarkerStyle);

            if (selected.Count > 0)
                using (var halo = Paint(Colors.White, SKPaintStyle.Stroke, 4))
                using (var ring = Paint(SelectionColor, SKPaintStyle.Stroke, 2))
                    foreach (int i in selected)
                    {
                        if (i < 0 || i >= drawn.Length) continue;
                        canvas.DrawCircle(drawn[i].X, drawn[i].Y, SelectionMarkerSize / 2, halo);
                        canvas.DrawCircle(drawn[i].X, drawn[i].Y, SelectionMarkerSize / 2, ring);
                    }

            int highlighted = highlight == null ? -1 : highlight.Index;
            if (highlighted >= 0 && highlighted < drawn.Length)
                using (var fill = Paint(HighlightColor, SKPaintStyle.Fill, 0))
                using (var edge = Paint(Colors.Black, SKPaintStyle.Stroke, 1))
                {
                    float r = HighlightMarkerSize / 2;
                    canvas.DrawCircle(drawn[highlighted].X, drawn[highlighted].Y, r, fill);
                    canvas.DrawCircle(drawn[highlighted].X, drawn[highlighted].Y, r, edge);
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
            for (int i = 0; i < pixels.Length; i++)
            {
                float d = pixels[i].DistanceFrom(pixel);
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
