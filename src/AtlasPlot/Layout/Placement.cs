using System;
using PixelRect = ScottPlot.PixelRect;

namespace AtlasPlot
{
    /// <summary>
    /// Where an axes sits in its figure. The figure resolves it to a pixel rectangle at every layout, so axes follow
    /// the figure when it is resized.
    /// </summary>
    public abstract class Placement
    {
        /// <summary>
        /// The rectangle of the axes, in figure pixels, given the area left for axes in the figure
        /// (<paramref name="area"/>) and the rectangles of the other elements (<paramref name="rectOf"/>).
        /// </summary>
        public abstract PixelRect Resolve(PixelRect area, Func<FigureElement, PixelRect> rectOf);

        /// <summary>True if <paramref name="other"/> places an element as this one does (setting it changes nothing).</summary>
        internal virtual bool SameAs(Placement other) { return ReferenceEquals(this, other); }

        /// <summary>
        /// The rectangle of <paramref name="element"/>: what <see cref="Resolve"/> gives, unless the placement depends
        /// on the element itself (its <see cref="IDesiredSize"/>), as anchors and table cells do.
        /// </summary>
        public virtual PixelRect ResolveFor(FigureElement element, PixelRect area, Func<FigureElement, PixelRect> rectOf)
        {
            return Resolve(area, rectOf);
        }

        /// <summary>Called when the placement is given to <paramref name="element"/> (a table learns its cells' elements).</summary>
        protected internal virtual void OnAttached(FigureElement element) { }

        /// <summary>
        /// The element this placement puts its element in (an inset's or an anchor's parent, a container), or null. The
        /// element goes with its host: it is drawn above it, shown only while the host is, clipped to the containers
        /// the host is in, and it leaves the figure with the host and comes back with it.
        /// </summary>
        public virtual FigureElement Host { get { return null; } }
    }

    /// <summary>
    /// An element that knows the size it would like (a button: its text and padding), used by placements that size
    /// elements themselves: an <see cref="AnchorPlacement"/> without a size, a <see cref="TableLayout"/>'s auto rows
    /// and columns and its aligned cells.
    /// </summary>
    public interface IDesiredSize
    {
        /// <summary>The size it would like, in pixels.</summary>
        ScottPlot.PixelSize DesiredSize { get; }
    }

    // an element whose wanted size keeps a proportion (a picture): given only its width, its height follows, and back
    internal interface IKeepsAspectRatio
    {
        // width over height; 0: none (each side on its own)
        float WantedAspectRatio { get; }
    }

    /// <summary>
    /// A rectangle given as fractions of the figure's axes area (0 to 1, from its top-left corner), like matplotlib's
    /// <c>fig.add_axes([left, bottom, width, height])</c> but measured from the top.
    /// </summary>
    public sealed class FigureRect : Placement
    {
        /// <summary>The whole axes area of the figure.</summary>
        public static readonly FigureRect Full = new FigureRect(0, 0, 1, 1);

        /// <summary>A rectangle in fractions of the axes area: (0, 0) is the top left, (1, 1) the bottom right.</summary>
        public FigureRect(double x, double y, double width, double height)
        {
            X = x; Y = y; Width = width; Height = height;
        }

        /// <summary>Left edge, as a fraction of the axes area's width.</summary>
        public double X { get; private set; }
        /// <summary>Top edge, as a fraction of the axes area's height.</summary>
        public double Y { get; private set; }
        /// <summary>Width, as a fraction of the axes area's width.</summary>
        public double Width { get; private set; }
        /// <summary>Height, as a fraction of the axes area's height.</summary>
        public double Height { get; private set; }

        /// <inheritdoc/>
        public override PixelRect Resolve(PixelRect area, Func<FigureElement, PixelRect> rectOf)
        {
            return area.Fraction(X, Y, Width, Height);
        }
    }

    /// <summary>
    /// A rectangle inside another element (usually an axes), as fractions of its rectangle (0 to 1, from its top-left corner), like
    /// matplotlib's <c>ax.inset_axes(...)</c>. The inset follows its parent and is drawn over it (one z-order higher).
    /// </summary>
    public sealed class InsetRect : Placement
    {
        /// <summary>A rectangle in fractions of <paramref name="parent"/>'s rectangle: (0, 0) is its top left, (1, 1) its bottom right.</summary>
        public InsetRect(FigureElement parent, double x, double y, double width, double height)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            Parent = parent; X = x; Y = y; Width = width; Height = height;
        }

        /// <summary>The element (usually an axes) the inset sits in.</summary>
        public FigureElement Parent { get; private set; }
        /// <summary>Left edge, as a fraction of the parent's width.</summary>
        public double X { get; private set; }
        /// <summary>Top edge, as a fraction of the parent's height.</summary>
        public double Y { get; private set; }
        /// <summary>Width, as a fraction of the parent's width.</summary>
        public double Width { get; private set; }
        /// <summary>Height, as a fraction of the parent's height.</summary>
        public double Height { get; private set; }

        /// <inheritdoc/>
        public override FigureElement Host { get { return Parent; } }

        /// <inheritdoc/>
        public override PixelRect Resolve(PixelRect area, Func<FigureElement, PixelRect> rectOf)
        {
            return rectOf(Parent).Fraction(X, Y, Width, Height);
        }
    }

    /// <summary>A fixed rectangle in figure pixels, such as the rectangle of a mouse drag.</summary>
    public sealed class PixelPlacement : Placement
    {
        /// <summary>A fixed rectangle in figure pixels.</summary>
        public PixelPlacement(PixelRect rect)
        {
            Rect = rect;
        }

        /// <summary>The rectangle, in figure pixels.</summary>
        public PixelRect Rect { get; private set; }

        /// <inheritdoc/>
        public override PixelRect Resolve(PixelRect area, Func<FigureElement, PixelRect> rectOf)
        {
            return Rect;
        }

        internal override bool SameAs(Placement other)
        {
            var p = other as PixelPlacement;
            return p != null && Skia.ElementPictureCache.Same(p.Rect, Rect);
        }
    }

    /// <summary>
    /// The whole figure, docked elements included (a ribbon, a status bar): for what may open anywhere over it, such
    /// as a menu or a tooltip.
    /// </summary>
    internal sealed class WholeFigure : Placement
    {
        public static readonly WholeFigure Instance = new WholeFigure();

        public override PixelRect Resolve(PixelRect area, Func<FigureElement, PixelRect> rectOf) { return area; }

        public override PixelRect ResolveFor(FigureElement element, PixelRect area, Func<FigureElement, PixelRect> rectOf)
        {
            Figure figure = element != null ? element.Figure : null;
            if (figure == null || figure.LastWidth <= 0 || figure.LastHeight <= 0) return area;
            return new PixelRect(0, figure.LastWidth, figure.LastHeight, 0);
        }
    }

    /// <summary>
    /// For an <see cref="Controls.IPopup"/>: the whole figure, and all the room the popup has around it where the host shows
    /// popups outside the figure (<see cref="Figure.PopupArea"/>), so it takes the mouse everywhere.
    /// </summary>
    internal sealed class PopupPlacement : Placement
    {
        public static readonly PopupPlacement Instance = new PopupPlacement();

        /// <summary>The room of a popup opened at <paramref name="anchor"/>: the figure, or the screen there where the host shows popups outside it.</summary>
        public static PixelRect Room(Figure figure, ScottPlot.Pixel anchor)
        {
            return figure.PopupArea != null ? figure.PopupArea(anchor) : new PixelRect(0, figure.Input.Width, figure.Input.Height, 0);
        }

        /// <summary>
        /// Where a panel of <paramref name="size"/> opened by a control at <paramref name="opener"/> goes: below it, above
        /// where there is no room, its left edge (or its right one) at the control's, kept in the room there is.
        /// </summary>
        public static PixelRect Beside(Figure figure, PixelRect opener, ScottPlot.PixelSize size, bool alignRight)
        {
            PixelRect room = Room(figure, new ScottPlot.Pixel(opener.Left, opener.Top));
            float x = (float)Math.Round(Math.Max(room.Left + 2, Math.Min(room.Right - size.Width - 2, alignRight ? opener.Right - size.Width : opener.Left)));
            float y = opener.Bottom + 6;
            if (y + size.Height > room.Bottom - 2) y = Math.Max(room.Top + 2, opener.Top - 6 - size.Height);
            y = (float)Math.Round(y);
            return new PixelRect(x, x + size.Width, y + size.Height, y);
        }

        /// <summary>All a popup filling <paramref name="rect"/> draws: with its shadow, <paramref name="ink"/> pixels, or a focus ring.</summary>
        public static SkiaSharp.SKRect Bounds(PixelRect rect, float ink)
        {
            var b = new SkiaSharp.SKRect(rect.Left, rect.Top, rect.Right, rect.Bottom);
            if (b.Width < 1 || b.Height < 1) return SkiaSharp.SKRect.Empty;
            b.Inflate(Math.Max(ink, 6), Math.Max(ink, 6));
            return b;
        }

        public override PixelRect Resolve(PixelRect area, Func<FigureElement, PixelRect> rectOf) { return area; }

        public override PixelRect ResolveFor(FigureElement element, PixelRect area, Func<FigureElement, PixelRect> rectOf)
        {
            PixelRect whole = WholeFigure.Instance.ResolveFor(element, area, rectOf);
            Figure figure = element != null ? element.Figure : null;
            var popup = element as Controls.IPopup;
            if (popup == null || figure == null || figure.PopupArea == null) return whole;
            PixelRect room = Room(figure, popup.PopupAnchor);
            return new PixelRect(Math.Min(whole.Left, room.Left), Math.Max(whole.Right, room.Right),
                                 Math.Max(whole.Bottom, room.Bottom), Math.Min(whole.Top, room.Top));
        }
    }

    /// <summary>One cell of a <see cref="GridSpec"/>, possibly spanning several rows and columns.</summary>
    public sealed class GridSpecCell : Placement
    {
        internal GridSpecCell(GridSpec grid, int row, int column, int rowSpan, int columnSpan)
        {
            if (row < 0 || column < 0 || rowSpan < 1 || columnSpan < 1
                || row + rowSpan > grid.Rows || column + columnSpan > grid.Columns)
                throw new ArgumentOutOfRangeException(nameof(row), string.Format(
                    "cell ({0}, {1}) spanning {2} x {3} does not fit in a {4} x {5} grid",
                    row, column, rowSpan, columnSpan, grid.Rows, grid.Columns));
            Grid = grid; Row = row; Column = column; RowSpan = rowSpan; ColumnSpan = columnSpan;
        }

        /// <summary>The grid the cell belongs to.</summary>
        public GridSpec Grid { get; private set; }
        /// <summary>The first row, from 0.</summary>
        public int Row { get; private set; }
        /// <summary>The first column, from 0.</summary>
        public int Column { get; private set; }
        /// <summary>How many rows the cell spans.</summary>
        public int RowSpan { get; private set; }
        /// <summary>How many columns the cell spans.</summary>
        public int ColumnSpan { get; private set; }

        /// <inheritdoc/>
        public override PixelRect Resolve(PixelRect area, Func<FigureElement, PixelRect> rectOf)
        {
            return Grid.CellRect(area, Row, Column, RowSpan, ColumnSpan);
        }
    }
}
