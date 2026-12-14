using System;
using AtlasPlot.Interactivity;
using Pixel = ScottPlot.Pixel;

namespace AtlasPlot
{
    // Plottables and figure elements that react to the pointer (mouse or finger) themselves, like a button: the
    // input processor tells them when the pointer enters and leaves them, and when they are pressed and released.
    // A plottable is found by the hit test of its axes (HitTestPurpose.Click or Hover), so it can be anything an axes
    // shows: a 2D shape at data coordinates, a 3D object (hidden behind others where they cover it); an element is
    // found by its rectangle. Clicks on them do not reach the gestures (no zoom rectangle, no rotation).

    /// <summary>What the pointer did to a plottable or an element.</summary>
    public class ItemPointerEventArgs : EventArgs
    {
        /// <summary>The pointer at <paramref name="pixel"/> (figure pixels) over <paramref name="hit"/>.</summary>
        public ItemPointerEventArgs(Pixel pixel, HitTestResult hit, Modifiers modifiers, bool isClick = false)
        {
            Pixel = pixel;
            Hit = hit;
            Modifiers = modifiers;
            IsClick = isClick;
        }

        /// <summary>Where the pointer is, in figure pixels.</summary>
        public Pixel Pixel { get; private set; }

        /// <summary>What of a plottable is under the pointer (item, coordinates); null for an element.</summary>
        public HitTestResult Hit { get; private set; }

        /// <summary>The modifier keys held (Ctrl, Shift, Alt), as in <see cref="FigureActionEventArgs.Modifiers"/>.</summary>
        public Modifiers Modifiers { get; private set; }

        /// <summary>On a release: true when it happened over the same plottable or element as the press, a click.</summary>
        public bool IsClick { get; private set; }
    }

    /// <summary>
    /// A plottable or an element that can be pressed and clicked with the left button (or a finger). While pressed it
    /// keeps the pointer: it gets the release wherever it happens.
    /// </summary>
    public interface IClickable
    {
        /// <summary>The left button went down over it.</summary>
        void OnPressed(ItemPointerEventArgs e);

        /// <summary>The left button went up (<see cref="ItemPointerEventArgs.IsClick"/>: over it), or the press was cancelled.</summary>
        void OnReleased(ItemPointerEventArgs e);
    }

    /// <summary>A plottable or an element told when the pointer comes over it and leaves it (a mouse; fingers do not hover).</summary>
    public interface IHoverable
    {
        /// <summary>The pointer came over it.</summary>
        void OnPointerEntered(ItemPointerEventArgs e);

        /// <summary>The pointer left it (or the figure).</summary>
        void OnPointerExited(ItemPointerEventArgs e);
    }
}
