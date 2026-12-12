using System;
using System.Collections.Generic;

namespace AtlasPlot
{
    // What a plottable can do with the mouse. Axes pass the intents (click, rectangle, hover) to the plottables that
    // implement these interfaces and ignore the others: ScottPlot plottables, for example, work as usual but cannot be
    // selected. Any plottable, AtlasPlot's own or yours, gains selection and highlighting by implementing them, and
    // decides how its selected and highlighted items look.
    //
    // Pixels are the plottable's drawing pixels: figure pixels for 2D plottables, the 3D axes' viewport pixels for 3D
    // plottables. The axes converts the mouse position before calling.

    /// <summary>The plottable can say which of its items (points, vertices) is under the mouse.</summary>
    public interface IHitTestable
    {
        /// <summary>The index of the item nearest to <paramref name="pixel"/> within <paramref name="tolerance"/> pixels, or -1.</summary>
        int HitTest(Pixel pixel, float tolerance);
    }

    /// <summary>Items of the plottable can be selected; the plottable keeps them and draws them highlighted.</summary>
    public interface ISelectable
    {
        /// <summary>The indices of the selected items.</summary>
        IReadOnlyCollection<int> SelectedIndices { get; }

        /// <summary>Selects item <paramref name="index"/>; <paramref name="add"/> keeps the current selection (Ctrl), otherwise it is replaced.</summary>
        void Select(int index, bool add);

        /// <summary>Deselects everything.</summary>
        void ClearSelection();

        /// <summary>Raised when the selection changes.</summary>
        event EventHandler SelectionChanged;
    }

    /// <summary>The items inside a rectangle drawn with the mouse can be selected or deselected.</summary>
    public interface ISelectableRegion
    {
        /// <summary>Adds the items inside <paramref name="region"/> to the selection or, with <paramref name="deselect"/>, removes them.</summary>
        void SelectRegion(PixelRect region, bool deselect);
    }

    /// <summary>The plottable highlights the item under the mouse.</summary>
    public interface IHighlightable
    {
        /// <summary>The highlighted item, or -1 for none. Setting it redraws the plottable that way.</summary>
        int HighlightedIndex { get; set; }
    }

    /// <summary>
    /// A plottable that can be dragged with the mouse: one of its items, or the whole plottable, as it decides.
    /// The axes calls <see cref="BeginDrag"/> where the drag starts, <see cref="DragTo"/> as the mouse moves and
    /// <see cref="EndDrag"/> on release.
    /// </summary>
    public interface IDraggable
    {
        /// <summary>
        /// Grabs what is under <paramref name="pixel"/> (within <paramref name="tolerance"/> pixels). Returns false if
        /// there is nothing to drag there, and the gesture goes on to the next plottable or the zoom rectangle.
        /// </summary>
        bool BeginDrag(Pixel pixel, float tolerance);

        /// <summary>Moves what was grabbed so that it follows the mouse, now at <paramref name="pixel"/>.</summary>
        void DragTo(Pixel pixel);

        /// <summary>The button was released.</summary>
        void EndDrag();
    }
}
