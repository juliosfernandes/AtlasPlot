using System;
using PixelRect = ScottPlot.PixelRect;

namespace AtlasPlot
{
    /// <summary>The side of the figure a <see cref="DockPlacement"/> keeps an element on.</summary>
    public enum DockSide
    {
        /// <summary>Along the top, across the whole width.</summary>
        Top,
        /// <summary>Along the bottom, across the whole width.</summary>
        Bottom,
        /// <summary>Along the left side, from top to bottom.</summary>
        Left,
        /// <summary>Along the right side, from top to bottom.</summary>
        Right,
    }

    internal static class DockSides
    {
        // the side an element is docked on, in the figure or in a container; the top otherwise
        public static DockSide DockSide(this Placement placement)
        {
            var dock = placement as DockPlacement;
            if (dock != null) return dock.Side;
            var slot = placement as ContainerSlot;
            return slot != null && slot.Dock.HasValue ? slot.Dock.Value : AtlasPlot.DockSide.Top;
        }
    }

    /// <summary>
    /// Keeps an element along one side of the figure and takes that strip from it, as WinForms' <c>Dock</c> and WPF's
    /// <c>DockPanel</c>: the title, the axes and the other placements share what is left, so a ribbon or a status bar
    /// never covers a plot. Docked elements take their strips in the order they were added. An element hidden
    /// (<see cref="FigureElement.IsVisible"/>) takes no room.
    /// </summary>
    public sealed class DockPlacement : Placement
    {
        /// <summary>Docks along <paramref name="side"/>, <paramref name="size"/> pixels thick (0: the element's desired size).</summary>
        public DockPlacement(DockSide side, float size = 0)
        {
            Side = side;
            Size = size;
        }

        /// <summary>The side.</summary>
        public DockSide Side { get; private set; }

        /// <summary>Thickness in pixels: the height along the top or bottom, the width on a side (0: the desired size).</summary>
        public float Size { get; set; }

        /// <summary>Along the top.</summary>
        public static DockPlacement Top { get { return new DockPlacement(DockSide.Top); } }

        /// <summary>Along the bottom.</summary>
        public static DockPlacement Bottom { get { return new DockPlacement(DockSide.Bottom); } }

        /// <summary>On the left side.</summary>
        public static DockPlacement Left { get { return new DockPlacement(DockSide.Left); } }

        /// <summary>On the right side.</summary>
        public static DockPlacement Right { get { return new DockPlacement(DockSide.Right); } }

        /// <inheritdoc/>
        public override PixelRect Resolve(PixelRect area, Func<FigureElement, PixelRect> rectOf)
        {
            return area;   // the figure gives docked elements their strips before anything else is placed
        }
    }
}
