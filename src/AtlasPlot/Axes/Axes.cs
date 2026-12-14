using Pixel = ScottPlot.Pixel;
using PixelRect = ScottPlot.PixelRect;

namespace AtlasPlot
{
    /// <summary>The coordinate system of an axes: how data coordinates map onto the 2D canvas or the 3D scene.</summary>
    public enum CoordinateSystem
    {
        /// <summary>(x, y) on a plane.</summary>
        Cartesian2D,

        /// <summary>(r, θ) on a plane.</summary>
        Polar,

        /// <summary>(x, y, z) in space.</summary>
        Cartesian3D,
    }

    /// <summary>Which plottables a hit test considers.</summary>
    public enum HitTestPurpose
    {
        /// <summary>Every hit-testable plottable.</summary>
        Any,

        /// <summary>Plottables that can be selected (<see cref="ISelectable"/>).</summary>
        Select,

        /// <summary>Plottables that can be dragged (<see cref="IDraggable"/>).</summary>
        Drag,

        /// <summary>Plottables that highlight the item under the mouse.</summary>
        Highlight,

        /// <summary>A plottable that can be pressed and clicked (<see cref="IClickable"/>).</summary>
        Click,

        /// <summary>A plottable told when the pointer comes over it and leaves (<see cref="IHoverable"/>).</summary>
        Hover,
    }

    /// <summary>
    /// One coordinate system in a <see cref="Figure"/>, after matplotlib's Axes: a <see cref="FigureElement"/> that
    /// holds plottables and draws them in its rectangle. Concrete axes (2D, polar, 3D) derive from this class; a figure
    /// can hold any number of them.
    /// </summary>
    public abstract class Axes : FigureElement
    {
        /// <summary>The coordinate system of this axes.</summary>
        public abstract CoordinateSystem CoordinateSystem { get; }

        /// <inheritdoc/>
        public override string ToString()
        {
            return GetType().Name + " (" + CoordinateSystem + ", z " + ZOrder + ")";
        }

        /// <summary>
        /// The best hit among this axes' plottables at <paramref name="pixel"/> (figure pixels), or null: the nearest,
        /// the topmost on a tie. <paramref name="purpose"/> says which plottables take part (those that can be
        /// selected, dragged, highlighted, or any). This asks the axes, which asks its plottables through
        /// <see cref="IHitTestable.HitTest"/> with its <c>HitTolerance</c>; a plottable answers only for itself.
        /// </summary>
        public virtual HitTestResult HitTest(Pixel pixel, HitTestPurpose purpose = HitTestPurpose.Any)
        {
            return null;
        }

        // What the axes does with its plottables when the user selects, hovers or drags. The default does nothing;
        // each kind of axes passes the action on to the plottables that can take it (ISelectable, ISelectableRegion,
        // IHighlightable, IDraggable).

        /// <summary>
        /// Selects what <paramref name="hit"/> found; <paramref name="add"/> keeps the current selection (Ctrl),
        /// otherwise it is replaced. A null hit (a click on nothing) clears the selection unless <paramref name="add"/>.
        /// </summary>
        public virtual void Select(HitTestResult hit, bool add)
        {
        }

        /// <summary>Deselects everything in this axes.</summary>
        public virtual void ClearSelection()
        {
        }

        /// <summary>Selects (or, with <paramref name="deselect"/>, deselects) the items inside <paramref name="rectangle"/> (figure pixels).</summary>
        public virtual void SelectRegion(PixelRect rectangle, bool deselect)
        {
        }

        /// <summary>Highlights what <paramref name="hit"/> found, or nothing when it is null. Returns true if something changed.</summary>
        public virtual bool Hover(HitTestResult hit)
        {
            return false;
        }

        /// <summary>Starts dragging what <paramref name="hit"/> found; false if it cannot be dragged (or the hit is null).</summary>
        public virtual bool BeginDrag(HitTestResult hit)
        {
            return false;
        }

        /// <summary>Moves what is being dragged so that it follows the mouse, now at <paramref name="pixel"/> (figure pixels).</summary>
        public virtual void DragTo(Pixel pixel)
        {
        }

        /// <summary>Ends the drag.</summary>
        public virtual void EndDrag()
        {
        }
    }
}
