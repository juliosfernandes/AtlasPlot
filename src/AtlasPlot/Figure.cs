using System;
using System.Collections.Generic;
using System.Linq;
using AtlasPlot.Overlays;

namespace AtlasPlot
{
    /// <summary>
    /// A figure: what a control displays or an image file holds, after matplotlib's Figure. It holds any number of
    /// <see cref="Axes"/> (2D, 3D, polar, ...), each placed in a grid cell, a rectangle of the figure or an inset of
    /// another axes, and drawn in z-order.
    /// </summary>
    public class Figure
    {
        private readonly List<Axes> axes = new List<Axes>();

        /// <summary>Title drawn at the top of the figure, over all its axes. Empty: no title and no space for it.</summary>
        public string Title { get; set; } = "";

        /// <summary>Background color of the whole figure.</summary>
        public Color Background { get; set; } = Colors.White;

        /// <summary>Empty space around the axes area, in pixels.</summary>
        public float Padding { get; set; } = 8;

        /// <summary>Height of the title band, in pixels, when there is a title.</summary>
        public float TitleHeight { get; set; } = 40;

        /// <summary>
        /// Things drawn over every axes, in figure pixels: the rectangle of a mouse drag, a player's control bar,
        /// your own heads-up display. They take no part in layout or input.
        /// </summary>
        public List<IFigureOverlay> Overlays { get; } = new List<IFigureOverlay>();

        /// <summary>The axes of this figure, in the order they were added.</summary>
        public IReadOnlyList<Axes> Axes { get { return axes; } }

        /// <summary>Adds an axes that fills the figure.</summary>
        public T Add<T>(T axes) where T : Axes
        {
            return Add(axes, axes.Placement ?? FigureRect.Full);
        }

        /// <summary>Adds an axes at the given place: a grid cell, a <see cref="FigureRect"/> or an <see cref="InsetRect"/>.</summary>
        public T Add<T>(T axes, Placement placement) where T : Axes
        {
            if (axes == null) throw new ArgumentNullException(nameof(axes));
            if (placement == null) throw new ArgumentNullException(nameof(placement));
            if (axes.Figure != null && axes.Figure != this) throw new InvalidOperationException("this axes already belongs to another figure");
            var inset = placement as InsetRect;
            if (inset != null && inset.Parent.Figure != this) throw new InvalidOperationException("an inset's parent must be in the same figure");
            axes.Placement = placement;
            axes.Figure = this;
            if (!this.axes.Contains(axes)) this.axes.Add(axes);
            return axes;
        }

        /// <summary>Removes an axes, and the insets that sit in it.</summary>
        public bool Remove(Axes axes)
        {
            if (!this.axes.Remove(axes)) return false;
            axes.Figure = null;
            foreach (Axes child in this.axes.Where(a => a.Placement is InsetRect && ((InsetRect)a.Placement).Parent == axes).ToList())
                Remove(child);
            return true;
        }

        /// <summary>Removes every axes.</summary>
        public void Clear()
        {
            foreach (Axes a in axes) a.Figure = null;
            axes.Clear();
        }

        /// <summary>A grid of <paramref name="rows"/> × <paramref name="columns"/> cells to place axes in (matplotlib's GridSpec).</summary>
        public GridSpec Grid(int rows, int columns)
        {
            return new GridSpec(rows, columns);
        }

        /// <summary>
        /// Creates <paramref name="rows"/> × <paramref name="columns"/> axes in a grid, like matplotlib's
        /// <c>plt.subplots</c>, with <paramref name="create"/> making each one. Returns them as [row, column].
        /// </summary>
        public T[,] Subplots<T>(int rows, int columns, Func<T> create) where T : Axes
        {
            GridSpec grid = Grid(rows, columns);
            var result = new T[rows, columns];
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < columns; c++)
                    result[r, c] = Add(create(), grid[r, c]);
            return result;
        }

        /// <summary>The area left for axes in a figure of the given size: inside the padding, under the title.</summary>
        public PixelRect AxesArea(float width, float height)
        {
            float top = string.IsNullOrEmpty(Title) ? 0 : TitleHeight;
            return new PixelRect(0, top, width, height).Contract(Padding);
        }

        /// <summary>
        /// Places every visible axes in a figure of the given size. Returns them back to front (z-order, then the
        /// order they were added), each with its rectangle, and stores the rectangle in <see cref="AtlasPlot.Axes.LastRect"/>.
        /// </summary>
        public IReadOnlyList<AxesLayout> Layout(float width, float height)
        {
            PixelRect area = AxesArea(width, height);
            var rects = new Dictionary<Axes, PixelRect>();
            Func<Axes, PixelRect> rectOf = null;
            var resolving = new HashSet<Axes>();
            rectOf = a =>
            {
                PixelRect rect;
                if (rects.TryGetValue(a, out rect)) return rect;
                if (!resolving.Add(a)) throw new InvalidOperationException("insets form a loop: " + a);
                rect = a.Placement.Resolve(area, rectOf);
                resolving.Remove(a);
                rects[a] = rect;
                return rect;
            };

            var result = new List<AxesLayout>();
            for (int i = 0; i < axes.Count; i++)
            {
                Axes a = axes[i];
                PixelRect rect = rectOf(a);
                a.LastRect = rect;
                if (a.IsVisible) result.Add(new AxesLayout(a, rect, i));
            }
            result.Sort((x, y) => x.Axes.ZOrder != y.Axes.ZOrder ? x.Axes.ZOrder.CompareTo(y.Axes.ZOrder) : x.Index.CompareTo(y.Index));
            return result;
        }

        /// <summary>The topmost visible axes under <paramref name="pixel"/> in a figure of the given size, or null.</summary>
        public Axes AxesAt(Pixel pixel, float width, float height)
        {
            IReadOnlyList<AxesLayout> layout = Layout(width, height);
            for (int i = layout.Count - 1; i >= 0; i--)
                if (layout[i].Rect.Contains(pixel)) return layout[i].Axes;
            return null;
        }
    }

    /// <summary>An axes and the rectangle it occupies in a figure, as <see cref="Figure.Layout"/> returns them.</summary>
    public sealed class AxesLayout
    {
        internal AxesLayout(Axes axes, PixelRect rect, int index)
        {
            Axes = axes; Rect = rect; Index = index;
        }

        public Axes Axes { get; private set; }
        public PixelRect Rect { get; private set; }

        /// <summary>The position of the axes in <see cref="Figure.Axes"/>.</summary>
        public int Index { get; private set; }
    }
}
