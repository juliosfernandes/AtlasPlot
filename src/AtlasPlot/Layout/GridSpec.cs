using System;
using PixelRect = ScottPlot.PixelRect;

namespace AtlasPlot
{
    /// <summary>
    /// A grid of rows and columns that axes are placed in, like matplotlib's GridSpec. Every cell has the same size;
    /// an axes can span several cells: <c>grid[0, 0]</c> is one cell, <c>grid.Cell(0, 0, 1, 2)</c> spans two columns.
    /// </summary>
    public sealed class GridSpec
    {
        /// <summary>A grid of <paramref name="rows"/> × <paramref name="columns"/> cells over the whole axes area.</summary>
        public GridSpec(int rows, int columns)
        {
            if (rows < 1 || columns < 1) throw new ArgumentOutOfRangeException(nameof(rows), "a grid has at least one row and one column");
            Rows = rows;
            Columns = columns;
        }

        /// <summary>Number of rows.</summary>
        public int Rows { get; private set; }
        /// <summary>Number of columns.</summary>
        public int Columns { get; private set; }

        /// <summary>Space between neighbouring cells, in pixels.</summary>
        public float Spacing { get; set; } = 8;

        /// <summary>The part of the figure's axes area the grid fills (default: all of it).</summary>
        public FigureRect Region { get; set; } = FigureRect.Full;

        /// <summary>The cell at <paramref name="row"/>, <paramref name="column"/> (from 0, top-left).</summary>
        public GridSpecCell this[int row, int column]
        {
            get { return new GridSpecCell(this, row, column, 1, 1); }
        }

        /// <summary>A cell spanning <paramref name="rowSpan"/> rows and <paramref name="columnSpan"/> columns.</summary>
        public GridSpecCell Cell(int row, int column, int rowSpan = 1, int columnSpan = 1)
        {
            return new GridSpecCell(this, row, column, rowSpan, columnSpan);
        }

        /// <summary>The pixel rectangle of a (spanning) cell, given the figure's axes area.</summary>
        public PixelRect CellRect(PixelRect area, int row, int column, int rowSpan, int columnSpan)
        {
            PixelRect region = Region.Resolve(area, null);
            float cellW = (region.Width - Spacing * (Columns - 1)) / Columns;
            float cellH = (region.Height - Spacing * (Rows - 1)) / Rows;
            float left = region.Left + column * (cellW + Spacing);
            float top = region.Top + row * (cellH + Spacing);
            float width = columnSpan * cellW + (columnSpan - 1) * Spacing;
            float height = rowSpan * cellH + (rowSpan - 1) * Spacing;
            return PrimitiveExtensions.FromSize(left, top, Math.Max(0, width), Math.Max(0, height));
        }
    }
}
