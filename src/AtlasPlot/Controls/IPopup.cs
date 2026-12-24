using SkiaSharp;
using Pixel = ScottPlot.Pixel;

namespace AtlasPlot.Controls
{
    /// <summary>
    /// An element that opens over the others and closes again (a menu, the list of a combo box, a tooltip). A host may show it in a
    /// window of its own, so it can reach past the figure (<see cref="Figure.PopupArea"/>).
    /// </summary>
    internal interface IPopup
    {
        /// <summary>False for one that is a part of the figure (a <see cref="Calendar"/> placed in it, not opened by a picker).</summary>
        bool IsPopup { get; }

        /// <summary>Where it opens from, in figure pixels: the room it has is that of the screen there.</summary>
        Pixel PopupAnchor { get; }

        /// <summary>All it draws, shadow included, in figure pixels (empty: nothing to show).</summary>
        SKRect PopupBounds { get; }

        /// <summary>Closes it.</summary>
        void Close();
    }
}
