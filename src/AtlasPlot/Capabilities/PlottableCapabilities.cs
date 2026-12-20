using System;
using System.Collections.Generic;
using Pixel = ScottPlot.Pixel;
using PixelRect = ScottPlot.PixelRect;

namespace AtlasPlot
{
    // What a plottable can do with the mouse. Axes pass the intents (click, rectangle, hover) to the plottables that
    // implement these interfaces and ignore the others: ScottPlot plottables, for example, work as usual but cannot be
    // selected. Any plottable, AtlasPlot's own or yours, gains selection and highlighting by implementing them, and
    // decides how its selected and highlighted items look.
    //
    // Pixels are the plottable's drawing pixels: figure pixels for 2D plottables, the 3D axes' viewport pixels for 3D
    // plottables. The axes converts the mouse position before calling.

    /// <summary>The plottable can say what of it is under the mouse.</summary>
    public interface IHitTestable
    {
        /// <summary>
        /// What is nearest to <paramref name="pixel"/> within <paramref name="tolerance"/> pixels, or null. Store in
        /// <see cref="HitTestResult.Tag"/> anything needed later (which handle, which part).
        /// </summary>
        HitTestResult HitTest(Pixel pixel, float tolerance);
    }

    /// <summary>Items of the plottable can be selected; the plottable keeps them and draws them highlighted.</summary>
    public interface ISelectable
    {
        /// <summary>The indices of the selected items.</summary>
        IReadOnlyCollection<int> SelectedIndices { get; }

        /// <summary>Selects what <paramref name="hit"/> found; <paramref name="add"/> keeps the current selection (Ctrl), otherwise it is replaced.</summary>
        void Select(HitTestResult hit, bool add);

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

    /// <summary>
    /// A plottable that shows what a selection rectangle would select while it is dragged, before the button is
    /// released: the points it would add or remove look selected or not already.
    /// </summary>
    public interface ISelectionPreview : ISelectableRegion
    {
        /// <summary>Shows the selection as if <paramref name="region"/> were selected (or deselected), without changing it.</summary>
        void PreviewRegion(PixelRect region, bool deselect);

        /// <summary>Shows the selection as it is again.</summary>
        void EndPreview();
    }

    /// <summary>The plottable highlights the item under the mouse.</summary>
    public interface IHighlightable
    {
        /// <summary>What is highlighted (one of this plottable's hits), or null. Setting it redraws the plottable that way.</summary>
        HitTestResult Highlight { get; set; }
    }

    /// <summary>
    /// A plottable that can be dragged with the mouse: one of its items, a part, or the whole plottable, as it
    /// decides. The axes hit-tests where the drag starts and calls <see cref="BeginDrag"/> with the hit,
    /// <see cref="DragTo"/> as the mouse moves and <see cref="EndDrag"/> on release.
    /// </summary>
    public interface IDraggable : IHitTestable
    {
        /// <summary>
        /// Grabs what <paramref name="hit"/> found (its <see cref="HitTestResult.Tag"/> can say which part). Returns false
        /// to refuse, and the gesture goes on to the zoom rectangle.
        /// </summary>
        bool BeginDrag(HitTestResult hit);

        /// <summary>Moves what was grabbed so that it follows the mouse, now at <paramref name="pixel"/>.</summary>
        void DragTo(Pixel pixel);

        /// <summary>The button was released.</summary>
        void EndDrag();
    }
}
