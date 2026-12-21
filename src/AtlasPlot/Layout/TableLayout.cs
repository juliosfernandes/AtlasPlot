using System;
using System.Collections.Generic;
using System.Linq;
using PixelRect = ScottPlot.PixelRect;

namespace AtlasPlot
{
    /// <summary>How a row or a column of a <see cref="TableLayout"/> is sized.</summary>
    public enum TableSizeKind
    {
        /// <summary>A number of pixels.</summary>
        Pixels,
        /// <summary>A fraction of the table's region (0 to 1).</summary>
        Fraction,
        /// <summary>A share of the room left by the others, in proportion to its weight (1*, 2*...).</summary>
        Star,
        /// <summary>As large as the largest desired size (<see cref="IDesiredSize"/>) of its elements.</summary>
        Auto,
    }

    /// <summary>The size of a row or a column of a <see cref="TableLayout"/>.</summary>
    public struct TableSize
    {
        /// <summary>A size of <paramref name="kind"/> with <paramref name="value"/>.</summary>
        public TableSize(TableSizeKind kind, double value) { Kind = kind; Value = value; }
        /// <summary>The kind of size.</summary>
        public TableSizeKind Kind { get; private set; }
        /// <summary>Pixels, a fraction or a weight, as <see cref="Kind"/> says.</summary>
        public double Value { get; private set; }

        /// <summary><paramref name="pixels"/> pixels.</summary>
        public static TableSize Pixels(double pixels) { return new TableSize(TableSizeKind.Pixels, pixels); }
        /// <summary>A fraction of the table's region.</summary>
        public static TableSize Fraction(double fraction) { return new TableSize(TableSizeKind.Fraction, fraction); }
        /// <summary>A share of what is left, <paramref name="weight"/> times the share of a 1* row or column.</summary>
        public static TableSize Star(double weight = 1) { return new TableSize(TableSizeKind.Star, weight); }
        /// <summary>The size its elements want.</summary>
        public static TableSize Auto { get { return new TableSize(TableSizeKind.Auto, 0); } }
    }

    /// <summary>How an element sits in a <see cref="TableLayout"/> cell, across or down.</summary>
    public enum CellAlignment
    {
        /// <summary>It fills the cell.</summary>
        Stretch,
        /// <summary>At its size, at the start (left or top).</summary>
        Start,
        /// <summary>At its size, in the middle.</summary>
        Center,
        /// <summary>At its size, at the end (right or bottom).</summary>
        End,
    }

    /// <summary>
    /// A table of rows and columns of different sizes, as WPF's Grid: fixed pixels, fractions of the region, shares of
    /// what is left (Star) or the size of their elements (Auto). Elements go in cells (<see cref="Cell"/>), which may
    /// span rows and columns, and fill them or sit in them aligned at their desired size. The table fills a
    /// <see cref="Region"/> of the figure (any placement: a fraction of it, an anchor...), and follows it when the
    /// figure is resized.
    /// </summary>
    public sealed class TableLayout
    {
        private readonly List<TableCell> cells = new List<TableCell>();

        /// <summary>A table with these columns and rows.</summary>
        public TableLayout(IEnumerable<TableSize> columns, IEnumerable<TableSize> rows)
        {
            Columns = new List<TableSize>(columns);
            Rows = new List<TableSize>(rows);
        }

        /// <summary>The columns, left to right.</summary>
        public List<TableSize> Columns { get; private set; }
        /// <summary>The rows, top to bottom.</summary>
        public List<TableSize> Rows { get; private set; }
        /// <summary>Space between columns, in pixels.</summary>
        public float ColumnSpacing { get; set; } = 8;
        /// <summary>Space between rows, in pixels.</summary>
        public float RowSpacing { get; set; } = 6;
        /// <summary>Space between the region's edges and the cells, in pixels.</summary>
        public float Padding { get; set; }
        /// <summary>Where the table is (default: the figure's whole axes area).</summary>
        public Placement Region { get; set; } = FigureRect.Full;

        /// <summary>The cell at <paramref name="row"/>, <paramref name="column"/> (from 0), filling it.</summary>
        public TableCell this[int row, int column] { get { return Cell(row, column); } }

        /// <summary>
        /// A cell spanning <paramref name="rowSpan"/> rows and <paramref name="columnSpan"/> columns, the element
        /// aligned in it as <paramref name="horizontal"/> and <paramref name="vertical"/> say.
        /// </summary>
        public TableCell Cell(int row, int column, int rowSpan = 1, int columnSpan = 1,
            CellAlignment horizontal = CellAlignment.Stretch, CellAlignment vertical = CellAlignment.Stretch)
        {
            if (row < 0 || column < 0 || rowSpan < 1 || columnSpan < 1 || row + rowSpan > Rows.Count || column + columnSpan > Columns.Count)
                throw new ArgumentOutOfRangeException(nameof(row), string.Format("cell ({0}, {1}) spanning {2} x {3} does not fit in a {4} x {5} table",
                    row, column, rowSpan, columnSpan, Rows.Count, Columns.Count));
            var cell = new TableCell(this, row, column, rowSpan, columnSpan) { Horizontal = horizontal, Vertical = vertical };
            cells.Add(cell);
            return cell;
        }

        /// <summary>The edges of the columns and the rows in <paramref name="region"/> (count + 1 each).</summary>
        internal void Edges(PixelRect region, out float[] xs, out float[] ys)
        {
            var inner = new PixelRect(region.Left + Padding, region.Right - Padding, region.Bottom - Padding, region.Top + Padding);
            xs = Edges(Columns, inner.Left, inner.Width, ColumnSpacing, c => c.Column, c => c.ColumnSpan, s => s.Width);
            ys = Edges(Rows, inner.Top, inner.Height, RowSpacing, c => c.Row, c => c.RowSpan, s => s.Height);
        }

        private float[] Edges(List<TableSize> sizes, float start, float length, float spacing,
            Func<TableCell, int> index, Func<TableCell, int> span, Func<ScottPlot.PixelSize, float> extent)
        {
            int n = sizes.Count;
            var widths = new float[n];
            float room = Math.Max(0, length - spacing * Math.Max(0, n - 1));
            float used = 0, stars = 0;
            for (int i = 0; i < n; i++)
            {
                TableSize s = sizes[i];
                switch (s.Kind)
                {
                    case TableSizeKind.Pixels: widths[i] = (float)s.Value; break;
                    case TableSizeKind.Fraction: widths[i] = (float)(s.Value * length); break;
                    case TableSizeKind.Auto:
                        // the largest desired size of the elements that sit in this row or column alone
                        foreach (TableCell cell in cells)
                        {
                            if (cell.Element == null || !cell.Element.HasWantedSize || index(cell) != i || span(cell) != 1 || !cell.Element.IsVisible) continue;
                            widths[i] = Math.Max(widths[i], extent(cell.Element.WantedSize()) + cell.Margin * 2);
                        }
                        break;
                    case TableSizeKind.Star: stars += (float)Math.Max(0, s.Value); break;
                }
                if (s.Kind != TableSizeKind.Star) used += widths[i];
            }
            float left = Math.Max(0, room - used);
            for (int i = 0; i < n; i++)
                if (sizes[i].Kind == TableSizeKind.Star) widths[i] = stars > 0 ? left * (float)Math.Max(0, sizes[i].Value) / stars : 0;
            var edges = new float[n + 1];
            edges[0] = start;
            for (int i = 0; i < n; i++) edges[i + 1] = edges[i] + widths[i] + (i < n - 1 ? spacing : 0);
            return edges;
        }
    }

    /// <summary>A cell of a <see cref="TableLayout"/>: the placement of the element in it.</summary>
    public sealed class TableCell : Placement
    {
        internal TableCell(TableLayout table, int row, int column, int rowSpan, int columnSpan)
        {
            Table = table; Row = row; Column = column; RowSpan = rowSpan; ColumnSpan = columnSpan;
        }

        /// <summary>The table.</summary>
        public TableLayout Table { get; private set; }
        /// <summary>The first row, from 0.</summary>
        public int Row { get; private set; }
        /// <summary>The first column, from 0.</summary>
        public int Column { get; private set; }
        /// <summary>How many rows it spans.</summary>
        public int RowSpan { get; private set; }
        /// <summary>How many columns it spans.</summary>
        public int ColumnSpan { get; private set; }
        /// <summary>How the element sits across the cell.</summary>
        public CellAlignment Horizontal { get; set; }
        /// <summary>How the element sits down the cell.</summary>
        public CellAlignment Vertical { get; set; }
        /// <summary>Space around the element inside the cell, in pixels.</summary>
        public float Margin { get; set; }
        /// <summary>The element in the cell (known once it is placed there).</summary>
        public FigureElement Element { get; private set; }

        /// <inheritdoc/>
        protected internal override void OnAttached(FigureElement element) { Element = element; }

        /// <inheritdoc/>
        public override PixelRect Resolve(PixelRect area, Func<FigureElement, PixelRect> rectOf) { return ResolveFor(Element, area, rectOf); }

        /// <inheritdoc/>
        public override PixelRect ResolveFor(FigureElement element, PixelRect area, Func<FigureElement, PixelRect> rectOf)
        {
            PixelRect region = Table.Region.ResolveFor(null, area, rectOf);
            float[] xs, ys;
            Table.Edges(region, out xs, out ys);
            float left = xs[Column] + Margin, right = xs[Column + ColumnSpan] - Margin;
            float top = ys[Row] + Margin, bottom = ys[Row + RowSpan] - Margin;
            // the spacing after the last spanned column or row is not the cell's
            if (Column + ColumnSpan < Table.Columns.Count) right -= Table.ColumnSpacing;
            if (Row + RowSpan < Table.Rows.Count) bottom -= Table.RowSpacing;
            ScottPlot.PixelSize size = element != null && element.HasWantedSize ? element.WantedSize() : new ScottPlot.PixelSize(right - left, bottom - top);
            Align(Horizontal, size.Width, ref left, ref right);
            Align(Vertical, size.Height, ref top, ref bottom);
            var room = new PixelRect((float)Math.Round(left), (float)Math.Round(right), (float)Math.Round(bottom), (float)Math.Round(top));
            return element != null ? element.PlaceIn(room) : room;
        }

        private static void Align(CellAlignment how, float size, ref float a, ref float b)
        {
            size = Math.Min(size, b - a);
            switch (how)
            {
                case CellAlignment.Start: b = a + size; break;
                case CellAlignment.Center: a = (a + b - size) / 2; b = a + size; break;
                case CellAlignment.End: a = b - size; break;
            }
        }
    }
}
