using System;
using AtlasPlot.Controls;
using PixelRect = ScottPlot.PixelRect;

namespace AtlasPlot
{
    internal static class DockSides
    {
        // the side an element is docked on, in the figure or in a container; the top otherwise
        public static Dock DockSide(this Placement placement)
        {
            var dock = placement as DockPlacement;
            if (dock != null) return dock.Side;
            var slot = placement as ContainerSlot;
            return slot != null && slot.Dock.HasValue ? slot.Dock.Value : Controls.Dock.Top;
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
        public DockPlacement(Dock side, float size = 0)
        {
            Side = side;
            Size = size;
        }

        /// <summary>The side.</summary>
        public Dock Side { get; private set; }

        /// <summary>Thickness in pixels: the height along the top or bottom, the width on a side (0: the desired size).</summary>
        public float Size { get; set; }

        /// <summary>Along the top.</summary>
        public static DockPlacement Top { get { return new DockPlacement(Dock.Top); } }

        /// <summary>Along the bottom.</summary>
        public static DockPlacement Bottom { get { return new DockPlacement(Dock.Bottom); } }

        /// <summary>On the left side.</summary>
        public static DockPlacement Left { get { return new DockPlacement(Dock.Left); } }

        /// <summary>On the right side.</summary>
        public static DockPlacement Right { get { return new DockPlacement(Dock.Right); } }

        /// <inheritdoc/>
        public override PixelRect Resolve(PixelRect area, Func<FigureElement, PixelRect> rectOf)
        {
            return area;   // the figure gives docked elements their strips before anything else is placed
        }
    }
}
