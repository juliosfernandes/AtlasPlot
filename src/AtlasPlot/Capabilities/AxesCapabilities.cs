namespace AtlasPlot
{
    // What an axes can do when the user (or code) moves its view. Mouse and keyboard actions look for these
    // interfaces and do nothing on axes that lack them: rotating a 2D axes, for example. All pixels are figure pixels.

    /// <summary>The view can be moved by a pixel distance.</summary>
    public interface IPannable
    {
        /// <summary>Moves the view so that the content follows the mouse by (<paramref name="dx"/>, <paramref name="dy"/>) pixels.</summary>
        void Pan(float dx, float dy);
    }

    /// <summary>The view can be zoomed around a point.</summary>
    public interface IZoomable
    {
        /// <summary>Zooms in (<paramref name="factor"/> &gt; 1) or out (&lt; 1), keeping the content under <paramref name="center"/> fixed.</summary>
        void Zoom(double factor, Pixel center);
    }

    /// <summary>The view can be zoomed to show a rectangle drawn with the mouse.</summary>
    public interface IZoomToRectangle
    {
        /// <summary>Zooms so that the content inside <paramref name="rectangle"/> fills the view.</summary>
        void ZoomTo(PixelRect rectangle);
    }

    /// <summary>The view can be rotated (3D axes).</summary>
    public interface IRotatable
    {
        /// <summary>Rotates the view by the given azimuth and elevation steps, in degrees.</summary>
        void Rotate(double azimuth, double elevation);
    }

    /// <summary>The items of the axes (points, curves, surfaces) can be selected with a click.</summary>
    public interface IItemSelectable
    {
        /// <summary>
        /// Selects the item under <paramref name="pixel"/>; <paramref name="add"/> keeps the current selection (Ctrl),
        /// otherwise it is replaced. A click on nothing clears the selection unless <paramref name="add"/>.
        /// </summary>
        void SelectAt(Pixel pixel, bool add);

        /// <summary>Deselects everything.</summary>
        void ClearSelection();
    }

    /// <summary>The items inside a rectangle drawn with the mouse can be selected or deselected.</summary>
    public interface IRegionSelectable
    {
        /// <summary>Selects (or, with <paramref name="deselect"/>, deselects) the items inside <paramref name="rectangle"/>.</summary>
        void SelectRegion(PixelRect rectangle, bool deselect);
    }

    /// <summary>The axes highlights the item under the mouse (its plottables that are <see cref="IHighlightable"/>).</summary>
    public interface IHoverable
    {
        /// <summary>Highlights what is under <paramref name="pixel"/> (or nothing, outside the axes). Returns true if something changed.</summary>
        bool HoverAt(Pixel pixel);
    }

    /// <summary>The view can fit its content.</summary>
    public interface IAutoScalable
    {
        /// <summary>Sets the view so that all the content is visible.</summary>
        void AutoScale();
    }

    /// <summary>An axes whose plottables can be dragged (it passes the drag to an <see cref="IDraggable"/> plottable).</summary>
    public interface IItemDraggable
    {
        /// <summary>Starts dragging what is under <paramref name="pixel"/>; false if nothing there can be dragged.</summary>
        bool BeginDrag(Pixel pixel);

        void DragTo(Pixel pixel);

        void EndDrag();
    }
}
