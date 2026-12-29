using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using SkiaSharp;
using Color = ScottPlot.Color;
using Colors = ScottPlot.Colors;
using Coordinates = ScottPlot.Coordinates;
using IColormap = ScottPlot.IColormap;
using LabelStyle = ScottPlot.LabelStyle;
using LineStyle = ScottPlot.LineStyle;
using Pixel = ScottPlot.Pixel;
using PixelRect = ScottPlot.PixelRect;

namespace AtlasPlot.Plottables
{
    /// <summary>One connected line of a <see cref="Contour2D"/>: a level can have several.</summary>
    public sealed class ContourCurve
    {
        internal ContourCurve(double level, bool isMajor, Coordinates[] points, bool isClosed)
        {
            Level = level;
            IsMajor = isMajor;
            Points = points;
            IsClosed = isClosed;
        }

        /// <summary>The value all along the curve.</summary>
        public double Level { get; }

        /// <summary>Whether it is one of the thick lines (<see cref="Contour2D.MajorLineStyle"/>).</summary>
        public bool IsMajor { get; }

        /// <summary>The curve, in data units; the first point comes again at the end of a closed one.</summary>
        public IReadOnlyList<Coordinates> Points { get; }

        /// <summary>Whether the curve comes back to its start, rather than ending at an edge of the data.</summary>
        public bool IsClosed { get; }

        /// <inheritdoc/>
        public override string ToString()
        {
            return Level.ToString("G6", CultureInfo.InvariantCulture) + (IsMajor ? " (major)" : "") + ", " + Points.Count + " points";
        }
    }

    /// <summary>
    /// Contour lines of values on a grid, zs[i, j] at (xs[i], ys[j]), in a 2D axes: thick lines with thin ones between
    /// them, as on a map (<see cref="MinorPerMajor"/>), the value written along the thick ones (or those of
    /// <see cref="LabelLevels"/>), and the curve under the mouse highlighted with its value. NaN values leave gaps.
    /// Add it with <c>axes.Plot.Add.Contour2D(xs, ys, zs)</c>.
    /// </summary>
    public class Contour2D : ScottPlot.IPlottable, ScottPlot.IHasColorAxis, IHitTestable, IHighlightable
    {
        private const int MaxLevels = 5000;

        private double[] levels, majorLevels;
        private int levelCount = 20, minorPerMajor = 4;
        private double? levelStep;
        private ScottPlot.Range range;
        private ContourCurve[] curves;               // null: to be found again
        private Piece[] drawn = new Piece[0];        // what was drawn at the last render, in figure pixels
        private PixelRect drawnArea;
        private HitTestResult highlight;

        /// <summary>The contours of zs[i, j] over (xs[i], ys[j]), at the given <paramref name="levels"/> or, without them, at round values.</summary>
        public Contour2D(double[] xs, double[] ys, double[,] zs, double[] levels = null)
        {
            this.levels = levels;
            SetData(xs, ys, zs);
        }

        /// <summary>The X values of the grid.</summary>
        public double[] Xs { get; private set; }
        /// <summary>The Y values of the grid.</summary>
        public double[] Ys { get; private set; }
        /// <summary>The values: Zs[i, j] at (Xs[i], Ys[j]).</summary>
        public double[,] Zs { get; private set; }

        /// <summary>Replaces the grid (the arrays are used, not copied: after changing their values, call it again with them).</summary>
        public void SetData(double[] xs, double[] ys, double[,] zs)
        {
            if (xs == null) throw new ArgumentNullException(nameof(xs));
            if (ys == null) throw new ArgumentNullException(nameof(ys));
            if (zs == null) throw new ArgumentNullException(nameof(zs));
            if (zs.GetLength(0) != xs.Length || zs.GetLength(1) != ys.Length) throw new ArgumentException("zs must be [xs.Length, ys.Length]");
            Xs = xs; Ys = ys; Zs = zs;
            double min = double.PositiveInfinity, max = double.NegativeInfinity;
            foreach (double z in zs)
            {
                if (double.IsNaN(z) || double.IsInfinity(z)) continue;
                if (z < min) min = z;
                if (z > max) max = z;
            }
            range = min <= max ? new ScottPlot.Range(min, max) : new ScottPlot.Range(0, 0);
            Reset();
        }

        private void Reset()
        {
            curves = null;
            highlight = null;
            drawn = new Piece[0];
        }

        // which lines

        /// <summary>The values of the lines; null (the default) for round ones, <see cref="LevelStep"/> apart.</summary>
        public double[] Levels { get { return levels; } set { levels = value; Reset(); } }

        /// <summary>The distance between the lines, thin ones included; null (the default) for a round one that gives about <see cref="LevelCount"/> lines.</summary>
        public double? LevelStep
        {
            get { return levelStep; }
            set
            {
                if (value.HasValue && !(value.Value > 0 && !double.IsInfinity(value.Value))) throw new ArgumentOutOfRangeException(nameof(value), "the step must be above zero");
                levelStep = value;
                Reset();
            }
        }

        /// <summary>About how many lines to draw, thin ones included, while neither <see cref="Levels"/> nor <see cref="LevelStep"/> is set. Default 20.</summary>
        public int LevelCount { get { return levelCount; } set { levelCount = Math.Max(1, value); Reset(); } }

        /// <summary>
        /// How many thin lines there are between two thick ones: 4 by default, 0 for thick lines only. The thick lines
        /// are at the multiples of <see cref="MinorPerMajor"/> + 1 steps; of the <see cref="Levels"/> given, the first
        /// is thick, and so on from it.
        /// </summary>
        public int MinorPerMajor { get { return minorPerMajor; } set { minorPerMajor = Math.Max(0, value); Reset(); } }

        /// <summary>The values of the thick lines, whatever <see cref="MinorPerMajor"/> says (drawn even when not among the others); null, the default, to follow it.</summary>
        public double[] MajorLevels { get { return majorLevels; } set { majorLevels = value; Reset(); } }

        /// <summary>The curves, found from the grid when first asked for; <see cref="HitTestResult.Index"/> is an index of this list.</summary>
        public IReadOnlyList<ContourCurve> Curves { get { return curves ?? (curves = FindCurves()); } }

        // how they look

        /// <summary>The thick lines: 2 pixels wide by default. Their color is used when <see cref="Colormap"/> is null.</summary>
        public LineStyle MajorLineStyle { get; } = new LineStyle { Width = 2, Color = new Color(40, 40, 40) };

        /// <summary>The thin lines: 0.75 pixels wide by default. Their color is used when <see cref="Colormap"/> is null.</summary>
        public LineStyle MinorLineStyle { get; } = new LineStyle { Width = 0.75f, Color = new Color(40, 40, 40) };

        /// <summary>Colors each line by its value (Viridis by default); null draws them in the colors of their styles.</summary>
        public IColormap Colormap { get; set; } = new ScottPlot.Colormaps.Viridis();

        /// <summary>Draws all the lines in one color: sets it in both styles and takes the <see cref="Colormap"/> away. Reads the color of the thick ones.</summary>
        public Color Color
        {
            get { return MajorLineStyle.Color; }
            set { MajorLineStyle.Color = value; MinorLineStyle.Color = value; Colormap = null; }
        }

        /// <summary>Text of the contours in the legend (null: not in the legend).</summary>
        public string LegendText { get; set; }

        // labels

        /// <summary>Writes the value along the lines, which stop to give it room. True by default; which lines, <see cref="LabelLevels"/> says.</summary>
        public bool ShowLabels { get; set; } = true;

        /// <summary>The values of the lines with a label, thick or thin; null (the default) for all the thick ones.</summary>
        public double[] LabelLevels { get; set; }

        /// <summary>The text of a label from its value: six digits at most by default.</summary>
        public Func<double, string> LabelFormatter { get; set; } = v => v.ToString("G6", CultureInfo.InvariantCulture);

        /// <summary>The font of the labels, and their background and border, if any.</summary>
        public LabelStyle LabelStyle { get; } = new LabelStyle { FontSize = 11, Alignment = ScottPlot.Alignment.MiddleCenter, ForeColor = new Color(40, 40, 40) };

        /// <summary>Writes each label in the color of its line (the default) rather than in that of <see cref="LabelStyle"/>.</summary>
        public bool LabelsInLineColor { get; set; } = true;

        /// <summary>The least distance between two labels of the same curve, in pixels along it. Default 400.</summary>
        public float LabelSpacing { get; set; } = 400;

        // the curve under the mouse

        /// <summary>Color of the curve under the mouse.</summary>
        public Color HighlightColor { get; set; } = new Color(255, 190, 0);

        /// <summary>Width of the curve under the mouse, in pixels.</summary>
        public float HighlightLineWidth { get; set; } = 3.5f;

        /// <summary>Writes the value of the curve under the mouse beside it. True by default.</summary>
        public bool ShowHighlightLabel { get; set; } = true;

        /// <summary>The label of the curve under the mouse.</summary>
        public LabelStyle HighlightLabelStyle { get; } = new LabelStyle
        {
            FontSize = 12, Bold = true, Alignment = ScottPlot.Alignment.MiddleCenter, ForeColor = Colors.Black,
            BackgroundColor = Colors.White, BorderColor = new Color(120, 120, 120), BorderWidth = 1, Padding = 4,
        };

        /// <summary>The curve under the mouse, or null. While the mouse goes along the same curve its label stays where the mouse came to it.</summary>
        public HitTestResult Highlight
        {
            get { return highlight; }
            set { if (value == null || highlight == null || value.Index != highlight.Index) highlight = value; }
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
                return new[] { new ScottPlot.LegendItem { LabelText = LegendText, LineStyle = InColor(MajorLineStyle, (range.Min + range.Max) / 2) } };
            }
        }

        /// <summary>The least and the greatest value, the ends of the colormap (and of a colorbar: <c>axes.Plot.Add.ColorBar(contour)</c>).</summary>
        public ScottPlot.Range GetRange() { return range; }

        /// <inheritdoc/>
        public ScottPlot.AxisLimits GetAxisLimits()
        {
            double left = double.PositiveInfinity, right = double.NegativeInfinity, bottom = double.PositiveInfinity, top = double.NegativeInfinity;
            foreach (double x in Xs) { if (IsFinite(x)) { left = Math.Min(left, x); right = Math.Max(right, x); } }
            foreach (double y in Ys) { if (IsFinite(y)) { bottom = Math.Min(bottom, y); top = Math.Max(top, y); } }
            return left <= right && bottom <= top ? new ScottPlot.AxisLimits(left, right, bottom, top) : ScottPlot.AxisLimits.NoLimits;
        }

        /// <inheritdoc/>
        public void Render(ScottPlot.RenderPack rp)
        {
            IReadOnlyList<ContourCurve> all = Curves;
            PixelRect area = rp.DataRect;
            var pieces = new List<Piece>();
            for (int c = 0; c < all.Count; c++) AddPieces(pieces, c, all[c]);
            pieces.RemoveAll(p => !p.Touches(area));
            drawnArea = area;
            drawn = pieces.ToArray();

            List<Label> labels = ShowLabels ? PlaceLabels(all, pieces, area, rp.Paint) : new List<Label>();
            // no other line crosses a label either (cut here: a clip that leaves out a part does not reach the SVG)
            foreach (Label label in labels)
                foreach (Piece p in pieces) label.CutOut(p);
            foreach (bool major in new[] { false, true })   // the thick lines over the thin ones
            {
                LineStyle style = major ? MajorLineStyle : MinorLineStyle;
                if (!style.CanBeRendered) continue;
                foreach (IGrouping<double, Piece> level in pieces.Where(p => all[p.Curve].IsMajor == major).GroupBy(p => all[p.Curve].Level))
                    using (var path = new SKPath())
                    {
                        foreach (Piece p in level) p.AddTo(path);
                        ScottPlot.Drawing.DrawPath(rp.Canvas, rp.Paint, path, InColor(style, level.Key));
                    }
            }


            HitTestResult under = highlight;
            if (under != null && (under.Index < 0 || under.Index >= all.Count)) under = null;
            if (under != null)
                using (var path = new SKPath())
                {
                    foreach (Piece p in pieces) if (p.Curve == under.Index) p.AddTo(path);
                    ScottPlot.Drawing.DrawPath(rp.Canvas, rp.Paint, path, new LineStyle(HighlightLineWidth + 1.5f, Colors.Black));
                    ScottPlot.Drawing.DrawPath(rp.Canvas, rp.Paint, path, new LineStyle(HighlightLineWidth, HighlightColor));
                }

            foreach (Label label in labels) DrawLabel(rp, label);
            if (under != null && ShowHighlightLabel) DrawHighlightLabel(rp, all[under.Index], under);
        }

        private LineStyle InColor(LineStyle style, double level)
        {
            if (Colormap == null) return style;
            LineStyle colored = style.Clone();
            colored.Color = ColorOf(style, level);
            return colored;
        }

        private Color ColorOf(LineStyle style, double level)
        {
            return Colormap == null ? style.Color : Colormap.GetColor(range.Max > range.Min ? (level - range.Min) / (range.Max - range.Min) : 0.5);
        }

        private string TextOf(double level)
        {
            Func<double, string> formatter = LabelFormatter;
            return (formatter == null ? level.ToString("G6", CultureInfo.InvariantCulture) : formatter(level)) ?? string.Empty;
        }

        private void DrawLabel(ScottPlot.RenderPack rp, Label label)
        {
            Color own = LabelStyle.ForeColor;
            rp.Canvas.Save();
            try
            {
                if (LabelsInLineColor) LabelStyle.ForeColor = label.Color;
                rp.Canvas.Translate(label.Center.X, label.Center.Y);
                rp.Canvas.RotateDegrees(label.Angle);
                LabelStyle.Render(rp.Canvas, new Pixel(0, 0), rp.Paint, label.Text);
            }
            finally
            {
                rp.Canvas.Restore();
                LabelStyle.ForeColor = own;
            }
        }

        private void DrawHighlightLabel(ScottPlot.RenderPack rp, ContourCurve curve, HitTestResult hit)
        {
            Pixel at = Axes.GetPixel(new Coordinates(hit.Coordinates.X, hit.Coordinates.Y));
            PixelRect area = rp.DataRect;
            if (!IsFinite(at) || !area.Contains(at)) return;
            string text = TextOf(curve.Level);
            ScottPlot.PixelSize size = HighlightLabelStyle.Measure(text, rp.Paint).Size;
            ScottPlot.PixelPadding padding = HighlightLabelStyle.PixelPadding;
            float w = size.Width / 2 + Math.Max(padding.Left, padding.Right) + 2, h = size.Height / 2 + Math.Max(padding.Top, padding.Bottom) + 2;
            // above the mouse, inside the data area; below it where there is no room
            float y = at.Y - h - 10;
            if (y - h < area.Top) y = at.Y + h + 18;
            float x = Math.Max(area.Left + w, Math.Min(area.Right - w, at.X));
            HighlightLabelStyle.Render(rp.Canvas, new Pixel(x, y), rp.Paint, text);
        }

        // hit test

        /// <summary>The curve nearest to <paramref name="pixel"/>: its index in <see cref="Curves"/>, and the nearest place on it.</summary>
        public HitTestResult HitTest(Pixel pixel, float tolerance)
        {
            Piece[] pieces = drawn;
            if (pieces.Length == 0 || !drawnArea.Contains(pixel)) return null;
            int best = -1;
            float bestDistance = tolerance;
            var nearest = new Pixel();
            foreach (Piece piece in pieces)
            {
                if (pixel.X < piece.Left - bestDistance || pixel.X > piece.Right + bestDistance || pixel.Y < piece.Top - bestDistance || pixel.Y > piece.Bottom + bestDistance) continue;
                for (int i = 0; i + 1 < piece.Points.Length; i++)
                {
                    Pixel a = piece.Points[i], b = piece.Points[i + 1];
                    double dx = b.X - (double)a.X, dy = b.Y - (double)a.Y, square = dx * dx + dy * dy;
                    double t = square > 0 ? Math.Max(0, Math.Min(1, ((pixel.X - a.X) * dx + (pixel.Y - a.Y) * dy) / square)) : 0;
                    var on = new Pixel((float)(a.X + t * dx), (float)(a.Y + t * dy));
                    float distance = on.DistanceFrom(pixel);
                    if (distance > bestDistance || (distance == bestDistance && best >= 0)) continue;
                    best = piece.Curve;
                    bestDistance = distance;
                    nearest = on;
                }
            }
            if (best < 0) return null;
            Coordinates at = Axes.GetCoordinates(nearest);
            return new HitTestResult(this, best, new Coordinates3D(at.X, at.Y, 0), bestDistance, 0, HitElementKind.Line);
        }

        // from values to pixels

        // a curve in pixels; in several pieces where the axes cannot show a part of it (zero on a logarithmic axis)
        private sealed class Piece
        {
            public readonly int Curve;
            public readonly Pixel[] Points;
            public readonly float Left, Right, Top, Bottom;
            private readonly bool closed;
            public readonly List<KeyValuePair<double, double>> Gaps = new List<KeyValuePair<double, double>>();   // for the labels, in pixels along it
            private double[] along;

            public Piece(int curve, Pixel[] points, bool closed)
            {
                Curve = curve;
                Points = points;
                this.closed = closed;
                Left = Top = float.PositiveInfinity;
                Right = Bottom = float.NegativeInfinity;
                foreach (Pixel p in points)
                {
                    Left = Math.Min(Left, p.X); Right = Math.Max(Right, p.X);
                    Top = Math.Min(Top, p.Y); Bottom = Math.Max(Bottom, p.Y);
                }
            }

            public bool Touches(PixelRect area) { return Left <= area.Right && Right >= area.Left && Top <= area.Bottom && Bottom >= area.Top; }

            /// <summary>The distance along the piece at which each point is.</summary>
            public double[] Along
            {
                get
                {
                    if (along != null) return along;
                    along = new double[Points.Length];
                    for (int i = 1; i < along.Length; i++) along[i] = along[i - 1] + Points[i].DistanceFrom(Points[i - 1]);
                    return along;
                }
            }

            public double Length { get { return Along[Points.Length - 1]; } }

            public Pixel At(double distance)
            {
                int i = Array.BinarySearch(Along, distance);
                if (i >= 0) return Points[i];
                i = ~i;
                if (i <= 0) return Points[0];
                if (i >= Points.Length) return Points[Points.Length - 1];
                float t = (float)((distance - along[i - 1]) / (along[i] - along[i - 1]));
                return new Pixel(Points[i - 1].X + t * (Points[i].X - Points[i - 1].X), Points[i - 1].Y + t * (Points[i].Y - Points[i - 1].Y));
            }

            /// <summary>Adds the line to <paramref name="path"/>, but for its gaps.</summary>
            public void AddTo(SKPath path)
            {
                if (Gaps.Count == 0)
                {
                    path.MoveTo(Points[0].X, Points[0].Y);
                    int last = closed ? Points.Length - 1 : Points.Length;
                    for (int i = 1; i < last; i++) path.LineTo(Points[i].X, Points[i].Y);
                    if (closed) path.Close();
                    return;
                }
                double from = 0;
                foreach (KeyValuePair<double, double> gap in Gaps.OrderBy(g => g.Key))
                {
                    AddTo(path, from, gap.Key);
                    from = Math.Max(from, gap.Value);
                }
                AddTo(path, from, Length);
            }

            private void AddTo(SKPath path, double from, double to)
            {
                if (!(to > from)) return;
                Pixel start = At(from), end = At(to);
                path.MoveTo(start.X, start.Y);
                int i = Array.BinarySearch(Along, from);
                for (i = i < 0 ? ~i : i + 1; i < Points.Length && along[i] < to; i++) path.LineTo(Points[i].X, Points[i].Y);
                path.LineTo(end.X, end.Y);
            }
        }

        private void AddPieces(List<Piece> pieces, int index, ContourCurve curve)
        {
            var points = new List<Pixel>(curve.Points.Count);
            bool whole = true;
            foreach (Coordinates c in curve.Points)
            {
                Pixel p = Axes.GetPixel(c);
                if (IsFinite(p)) { points.Add(p); continue; }
                whole = false;
                if (points.Count > 1) pieces.Add(new Piece(index, points.ToArray(), false));
                points.Clear();
            }
            if (points.Count > 1) pieces.Add(new Piece(index, points.ToArray(), curve.IsClosed && whole));
        }

        private struct Label
        {
            public string Text;
            public Pixel Center;
            public float Angle, Width, Height;
            public Color Color;

            /// <summary>Whether the two are on one another: each as three circles along its text.</summary>
            public bool Overlaps(Label other)
            {
                float reach = Radius + other.Radius;
                for (int i = -1; i <= 1; i++)
                    for (int j = -1; j <= 1; j++)
                        if (Circle(i).DistanceFrom(other.Circle(j)) < reach) return true;
                return false;
            }

            /// <summary>Opens a gap in <paramref name="piece"/> wherever it goes through the text.</summary>
            public void CutOut(Piece piece)
            {
                float w = Width / 2 + 2, h = Height * 0.4f, reach = w + h;
                if (piece.Left > Center.X + reach || piece.Right < Center.X - reach || piece.Top > Center.Y + reach || piece.Bottom < Center.Y - reach) return;
                double angle = Angle * Math.PI / 180, cos = Math.Cos(angle), sin = Math.Sin(angle);
                for (int i = 0; i + 1 < piece.Points.Length; i++)
                {
                    // the segment as the text sees it: x along the text, y across it
                    double ax = piece.Points[i].X - Center.X, ay = piece.Points[i].Y - Center.Y;
                    double bx = piece.Points[i + 1].X - Center.X, by = piece.Points[i + 1].Y - Center.Y;
                    double t0 = 0, t1 = 1;
                    if (!Clip(ax * cos + ay * sin, bx * cos + by * sin, -w, w, ref t0, ref t1) || !Clip(ay * cos - ax * sin, by * cos - bx * sin, -h, h, ref t0, ref t1)) continue;
                    double from = piece.Along[i], length = piece.Along[i + 1] - from;
                    piece.Gaps.Add(new KeyValuePair<double, double>(from + t0 * length, from + t1 * length));
                }
            }

            private float Radius { get { return Math.Max(Height / 2, Width / 6) + 2; } }

            private Pixel Circle(int i)
            {
                double a = Angle * Math.PI / 180, d = i * Width / 3;
                return new Pixel((float)(Center.X + d * Math.Cos(a)), (float)(Center.Y + d * Math.Sin(a)));
            }
        }

        // each label goes where its curve is straightest, inside the area and off the labels already there
        private List<Label> PlaceLabels(IReadOnlyList<ContourCurve> all, List<Piece> pieces, PixelRect area, ScottPlot.Paint paint)
        {
            var labels = new List<Label>();
            var sizes = new Dictionary<double, Label>();
            foreach (Piece piece in pieces.OrderByDescending(p => p.Length))   // the short ones have less choice, but matter less
            {
                ContourCurve curve = all[piece.Curve];
                if (!HasLabel(curve)) continue;
                Label label;
                if (!sizes.TryGetValue(curve.Level, out label))
                {
                    label.Text = TextOf(curve.Level);
                    ScottPlot.PixelSize size = LabelStyle.Measure(label.Text, paint).Size;
                    label.Width = size.Width + LabelStyle.PixelPadding.Left + LabelStyle.PixelPadding.Right;
                    label.Height = size.Height + LabelStyle.PixelPadding.Top + LabelStyle.PixelPadding.Bottom;
                    label.Color = ColorOf(curve.IsMajor ? MajorLineStyle : MinorLineStyle, curve.Level);
                    sizes[curve.Level] = label;
                }
                if (label.Text.Length == 0 || piece.Length < Math.Max(80, 4 * label.Width)) continue;

                double half = label.Width / 2 + 3;
                var places = new List<KeyValuePair<double, double>>();   // how straight the curve is there, where
                foreach (double at in Places(piece, area, 8))
                {
                    if (at < 2 * half || at > piece.Length - 2 * half) continue;
                    double straight = piece.At(at - half).DistanceFrom(piece.At(at + half)) / (2 * half);
                    if (straight > 0.9) places.Add(new KeyValuePair<double, double>(Math.Round(straight, 3), at));
                }
                var taken = new List<double>();
                foreach (KeyValuePair<double, double> place in places.OrderByDescending(p => p.Key))
                {
                    double at = place.Value;
                    if (taken.Any(t => Math.Abs(t - at) < Math.Max(LabelSpacing, 3 * half))) continue;
                    Pixel a = piece.At(at - half), b = piece.At(at + half);
                    label.Center = new Pixel((a.X + b.X) / 2, (a.Y + b.Y) / 2);
                    double angle = Math.Atan2(b.Y - a.Y, b.X - a.X) * 180 / Math.PI;
                    label.Angle = (float)(angle > 90 ? angle - 180 : angle <= -90 ? angle + 180 : angle);   // never upside down
                    float margin = label.Height / 2 + 1;
                    if (!Inside(a, area, margin) || !Inside(b, area, margin) || labels.Any(l => l.Overlaps(label))) continue;
                    taken.Add(at);
                    labels.Add(label);
                    piece.Gaps.Add(new KeyValuePair<double, double>(at - half, at + half));
                }
            }
            return labels;
        }

        private bool HasLabel(ContourCurve curve)
        {
            double[] chosen = LabelLevels;
            return chosen == null ? curve.IsMajor : Contains(chosen, curve.Level);
        }

        private bool Contains(double[] values, double level)
        {
            double tolerance = 1e-9 * Math.Max(range.Max - range.Min, Math.Abs(level));
            return values.Any(v => Math.Abs(v - level) <= tolerance);
        }

        private static bool Inside(Pixel p, PixelRect area, float margin)
        {
            return p.X >= area.Left + margin && p.X <= area.Right - margin && p.Y >= area.Top + margin && p.Y <= area.Bottom - margin;
        }

        // places along the piece, step pixels apart, only where it is inside the area (zoomed in, a curve can be very long)
        private static IEnumerable<double> Places(Piece piece, PixelRect area, double step)
        {
            double next = 0;
            for (int i = 0; i + 1 < piece.Points.Length; i++)
            {
                Pixel a = piece.Points[i], b = piece.Points[i + 1];
                double from = piece.Along[i], length = piece.Along[i + 1] - from, t0 = 0, t1 = 1;
                if (!Clip(a.X, b.X, area.Left, area.Right, ref t0, ref t1) || !Clip(a.Y, b.Y, area.Top, area.Bottom, ref t0, ref t1)) continue;
                for (double at = Math.Max(next, from + t0 * length); at <= from + t1 * length; at += step)
                {
                    yield return at;
                    next = at + step;
                }
            }
        }

        private static bool Clip(double a, double b, double low, double high, ref double t0, ref double t1)
        {
            if (a == b) return a >= low && a <= high;
            double u = (low - a) / (b - a), v = (high - a) / (b - a);
            t0 = Math.Max(t0, Math.Min(u, v));
            t1 = Math.Min(t1, Math.Max(u, v));
            return t0 <= t1;
        }

        private static bool IsFinite(double v) { return !double.IsNaN(v) && !double.IsInfinity(v); }

        private static bool IsFinite(Pixel p) { return IsFinite(p.X) && IsFinite(p.Y); }

        // from the grid to curves

        private ContourCurve[] FindCurves()
        {
            var found = new List<ContourCurve>();
            List<KeyValuePair<double, bool>> at = FindLevels();
            Coordinates[][][] lines = ContourTracer.Trace(Xs, Ys, Zs, at.Select(l => l.Key).ToArray());
            for (int k = 0; k < at.Count; k++)
                foreach (Coordinates[] line in lines[k])
                    found.Add(new ContourCurve(at[k].Key, at[k].Value, line, line.Length > 3 && line[0].Equals(line[line.Length - 1])));
            return found.ToArray();
        }

        // the values of the lines, ascending, and whether each is thick
        private List<KeyValuePair<double, bool>> FindLevels()
        {
            var found = new List<KeyValuePair<double, bool>>();
            double[] thick = majorLevels;
            if (levels != null)
                for (int i = 0; i < levels.Length; i++) found.Add(new KeyValuePair<double, bool>(levels[i], i % (minorPerMajor + 1) == 0));
            else if (range.Max > range.Min && IsFinite(range.Max - range.Min))
            {
                double step = levelStep ?? RoundStep((range.Max - range.Min) / levelCount);
                double first = Math.Ceiling(range.Min / step), last = Math.Floor(range.Max / step);
                if (last - first >= MaxLevels) throw new InvalidOperationException("a LevelStep of " + step.ToString(CultureInfo.InvariantCulture) + " gives too many contour lines");
                for (double k = first; k <= last; k++)
                    if (k * step > range.Min && k * step < range.Max) found.Add(new KeyValuePair<double, bool>(k == 0 ? 0 : k * step, k % (minorPerMajor + 1) == 0));
            }
            if (thick != null)
            {
                found = found.Where(l => !Contains(thick, l.Key)).Select(l => new KeyValuePair<double, bool>(l.Key, false)).ToList();
                found.AddRange(thick.Distinct().Select(v => new KeyValuePair<double, bool>(v, true)));
            }
            return found.Where(l => IsFinite(l.Key)).OrderBy(l => l.Key).ToList();
        }

        /// <summary>The nearest of 1, 2 and 5 times a power of ten.</summary>
        private static double RoundStep(double step)
        {
            double power = Math.Pow(10, Math.Floor(Math.Log10(step))), mantissa = step / power;
            return (mantissa < 1.5 ? 1 : mantissa < 3.5 ? 2 : mantissa < 7.5 ? 5 : 10) * power;
        }
    }

    /// <summary>Follows the lines of equal value on a grid from cell to cell (marching squares), into whole curves.</summary>
    internal static class ContourTracer
    {
        // the pieces of line of one level: each joins two edges of a cell, and an edge is shared by two cells at most
        private sealed class Segments
        {
            public readonly List<int> A = new List<int>(), B = new List<int>();
            public readonly Dictionary<int, int[]> At = new Dictionary<int, int[]>();   // edge: its segments, -1 for none

            public void Add(int a, int b)
            {
                Join(a);
                Join(b);
                A.Add(a);
                B.Add(b);
            }

            private void Join(int edge)
            {
                int[] two;
                if (!At.TryGetValue(edge, out two)) At[edge] = new[] { A.Count, -1 };
                else two[1] = A.Count;
            }
        }

        /// <summary>
        /// The curves of zs[i, j] over (xs[i], ys[j]) for each level; a closed one has its first point again at the end.
        /// Cells with a corner that is not finite have none.
        /// </summary>
        public static Coordinates[][][] Trace(double[] xs, double[] ys, double[,] zs, double[] levels)
        {
            var segments = new Segments[levels.Length];
            for (int k = 0; k < levels.Length; k++) segments[k] = new Segments();
            var sorted = (double[])levels.Clone();
            var order = Enumerable.Range(0, levels.Length).ToArray();
            Array.Sort(sorted, order);
            int ny = ys.Length;
            for (int i = 0; i + 1 < xs.Length; i++)
                for (int j = 0; j + 1 < ny; j++)
                {
                    double a = zs[i, j], b = zs[i + 1, j], c = zs[i + 1, j + 1], d = zs[i, j + 1];
                    double sum = a + b + c + d + xs[i] + xs[i + 1] + ys[j] + ys[j + 1];
                    if (double.IsNaN(sum) || double.IsInfinity(sum)) continue;
                    double low = Math.Min(Math.Min(a, b), Math.Min(c, d)), high = Math.Max(Math.Max(a, b), Math.Max(c, d));
                    int first = Array.BinarySearch(sorted, low);
                    first = first < 0 ? ~first : first;
                    while (first > 0 && sorted[first - 1] == low) first--;
                    for (int s = first; s < sorted.Length && sorted[s] <= high; s++)
                    {
                        // an edge is known by its lower corner: even along x, odd along y
                        double z = sorted[s];
                        int bottom = 2 * (i * ny + j), left = bottom + 1, top = 2 * (i * ny + j + 1), right = 2 * ((i + 1) * ny + j) + 1;
                        Cell(segments[order[s]], a >= z, b >= z, c >= z, d >= z, (a + b + c + d) / 4 >= z, bottom, right, top, left);
                    }
                }
            return levels.Select((z, k) => Follow(segments[k], xs, ys, zs, z)).ToArray();
        }

        private static void Cell(Segments to, bool a, bool b, bool c, bool d, bool middle, int bottom, int right, int top, int left)
        {
            bool onBottom = a != b, onRight = b != c, onTop = c != d, onLeft = d != a;
            if (onBottom && onRight && onTop && onLeft)
            {
                // a saddle: the corners on the side of the middle are joined through it, the two others are cut off
                if (a == middle) { to.Add(bottom, right); to.Add(top, left); }
                else { to.Add(left, bottom); to.Add(right, top); }
                return;
            }
            int from = -1;
            if (onBottom) from = bottom;
            if (onRight) { if (from >= 0) { to.Add(from, right); return; } from = right; }
            if (onTop) { if (from >= 0) { to.Add(from, top); return; } from = top; }
            if (onLeft && from >= 0) to.Add(from, left);
        }

        private static Coordinates[][] Follow(Segments of, double[] xs, double[] ys, double[,] zs, double z)
        {
            var curves = new List<Coordinates[]>();
            var used = new bool[of.A.Count];
            // the open curves first, from an end (an edge with one segment); what is left then is closed
            foreach (KeyValuePair<int, int[]> end in of.At)
                if (end.Value[1] < 0 && !used[end.Value[0]]) Add(curves, Walk(of, used, end.Key, end.Value[0], xs, ys, zs, z));
            for (int s = 0; s < used.Length; s++)
                if (!used[s]) Add(curves, Walk(of, used, of.A[s], s, xs, ys, zs, z));
            return curves.ToArray();
        }

        private static void Add(List<Coordinates[]> curves, List<Coordinates> points)
        {
            if (points.Count > 1) curves.Add(points.ToArray());   // one point: the tip of a peak just at the level
        }

        private static List<Coordinates> Walk(Segments of, bool[] used, int edge, int segment, double[] xs, double[] ys, double[,] zs, double z)
        {
            var points = new List<Coordinates> { Crossing(edge, xs, ys, zs, z) };
            while (segment >= 0 && !used[segment])
            {
                used[segment] = true;
                edge = of.A[segment] == edge ? of.B[segment] : of.A[segment];
                Coordinates p = Crossing(edge, xs, ys, zs, z);
                if (!p.Equals(points[points.Count - 1])) points.Add(p);   // a line through a node crosses several edges there
                int[] two = of.At[edge];
                segment = two[0] == segment ? two[1] : two[0];
            }
            return points;
        }

        private static Coordinates Crossing(int edge, double[] xs, double[] ys, double[,] zs, double z)
        {
            int node = edge / 2, i = node / ys.Length, j = node % ys.Length;
            double from = zs[i, j];
            if (edge % 2 == 0) return new Coordinates(xs[i] + (z - from) / (zs[i + 1, j] - from) * (xs[i + 1] - xs[i]), ys[j]);
            return new Coordinates(xs[i], ys[j] + (z - from) / (zs[i, j + 1] - from) * (ys[j + 1] - ys[j]));
        }
    }
}
