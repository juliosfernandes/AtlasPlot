using System;
using System.Collections.Generic;

namespace AtlasPlot.Plot3D.Rendering
{
    /// <summary>
    /// Finds which of many items are near a pixel without looking at all of them: a grid over the canvas whose cells list
    /// the items that touch them. Built once per view, so moving the mouse over a large mesh costs next to nothing.
    /// </summary>
    internal sealed class ScreenIndex
    {
        /// <summary>Items up to this far outside the canvas are kept: hit tests may look this far around a pixel.</summary>
        public const float Margin = 32;

        private readonly int columns, rows;
        private readonly float cellWidth, cellHeight;
        private readonly int[] start, items, stamp;
        private readonly List<int> found = new List<int>();
        private int query;

        /// <summary>Indexes boxes: item i covers minX[i]..maxX[i], minY[i]..maxY[i] in pixels; NaN leaves it out.</summary>
        public ScreenIndex(float[] minX, float[] maxX, float[] minY, float[] maxY, float width, float height)
        {
            int n = minX.Length;
            float w = Math.Max(width, 1) + 2 * Margin, h = Math.Max(height, 1) + 2 * Margin;
            int size = Math.Max(1, Math.Min(256, (int)Math.Sqrt(n)));
            while (true)
            {
                // items larger than a cell are listed in several: a coarser grid when that would take too much room
                columns = rows = size;
                cellWidth = w / columns;
                cellHeight = h / rows;
                long total = 0;
                for (int i = 0; i < n; i++)
                {
                    int c0, c1, r0, r1;
                    if (Cells(minX[i], maxX[i], minY[i], maxY[i], out c0, out c1, out r0, out r1)) total += (long)(c1 - c0 + 1) * (r1 - r0 + 1);
                }
                if (size == 1 || total <= 8L * n + 4096) break;
                size /= 2;
            }

            start = new int[columns * rows + 1];
            stamp = new int[n];
            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 0; i < n; i++)
                {
                    int c0, c1, r0, r1;
                    if (!Cells(minX[i], maxX[i], minY[i], maxY[i], out c0, out c1, out r0, out r1)) continue;
                    for (int r = r0; r <= r1; r++)
                        for (int c = c0; c <= c1; c++)
                        {
                            int cell = r * columns + c;
                            if (pass == 0) start[cell]++;
                            else items[--start[cell]] = i;
                        }
                }
                if (pass == 1) break;
                int sum = 0;
                for (int cell = 0; cell < start.Length; cell++) { sum += start[cell]; start[cell] = sum; }
                items = new int[sum];
            }
        }

        private bool Cells(float x0, float x1, float y0, float y1, out int c0, out int c1, out int r0, out int r1)
        {
            c0 = c1 = r0 = r1 = 0;
            float w = cellWidth * columns, h = cellHeight * rows;
            x0 += Margin; x1 += Margin; y0 += Margin; y1 += Margin;
            if (!(x1 >= 0 && x0 <= w && y1 >= 0 && y0 <= h)) return false;   // outside, or NaN
            c0 = Math.Max(0, Math.Min(columns - 1, (int)(Math.Max(x0, 0) / cellWidth)));
            c1 = Math.Max(0, Math.Min(columns - 1, (int)(Math.Min(x1, w) / cellWidth)));
            r0 = Math.Max(0, Math.Min(rows - 1, (int)(Math.Max(y0, 0) / cellHeight)));
            r1 = Math.Max(0, Math.Min(rows - 1, (int)(Math.Min(y1, h) / cellHeight)));
            return true;
        }

        /// <summary>
        /// The items that may touch the square of half side <paramref name="radius"/> (up to <see cref="Margin"/>) around a pixel, in ascending order. The
        /// list is reused by the next call.
        /// </summary>
        public List<int> Near(float x, float y, float radius)
        {
            found.Clear();
            query++;
            int c0, c1, r0, r1;
            if (!Cells(x - radius, x + radius, y - radius, y + radius, out c0, out c1, out r0, out r1)) return found;
            for (int r = r0; r <= r1; r++)
                for (int c = c0; c <= c1; c++)
                {
                    int cell = r * columns + c;
                    for (int k = start[cell]; k < start[cell + 1]; k++)
                    {
                        int i = items[k];
                        if (stamp[i] == query) continue;
                        stamp[i] = query;
                        found.Add(i);
                    }
                }
            found.Sort();
            return found;
        }
    }
}
