using SkiaSharp;
using PixelRect = ScottPlot.PixelRect;

namespace AtlasPlot.Skia
{
    /// <summary>How a figure is being drawn.</summary>
    public sealed class SkiaRenderOptions
    {
        /// <summary>
        /// True when the canvas writes a vector file (SVG): draw shapes one by one, as vectors, rather than in raster
        /// shortcuts.
        /// </summary>
        public bool Vector { get; set; }

        /// <summary>
        /// True when the figure is drawn to be saved (an image or vector file, a video frame) rather than shown: the
        /// elements whose <see cref="FigureElement.IsExported"/> is false are left out.
        /// </summary>
        public bool Export { get; set; }

        /// <summary>
        /// True when the frame is kept to be drawn again under a fresh overlay (a blinking caret): elements leave out
        /// what they draw as an overlay (<see cref="IFrameOverlay"/>), which is drawn on top afterwards.
        /// </summary>
        internal bool SkipOverlays { get; set; }

        /// <summary>True when a popup is drawn in its own window: else the popups the host shows outside the figure are left out.</summary>
        internal bool Popups { get; set; }
    }

    /// <summary>
    /// An element with a small, often changing part (a blinking caret) that can be drawn alone on top of a kept copy
    /// of the last frame, instead of drawing the whole figure again.
    /// </summary>
    internal interface IFrameOverlay
    {
        /// <summary>Draws the overlay part, in the element's rectangle (the canvas is clipped to it).</summary>
        void RenderOverlay(SKCanvas canvas, ScottPlot.PixelRect rect, SkiaRenderOptions options);
    }

    /// <summary>A caret that the host blinks while its element has the keyboard.</summary>
    internal interface IBlinkingCaret
    {
        /// <summary>True in the "on" half of the blink.</summary>
        bool CaretVisible { get; set; }
    }

    /// <summary>
    /// A figure element (axes, control, overlay) that draws itself on a Skia canvas: the screen, a PNG or an SVG file all
    /// go through this one method, so every export matches the screen. Elements that do not implement it (such as
    /// <see cref="Axes3D"/>, whose engine is renderer-neutral) are drawn by renderers registered with
    /// <see cref="SkiaBackend.RegisterRenderer{T}"/> instead.
    /// </summary>
    public interface ISkiaRenderable
    {
        /// <summary>Draws the element inside <paramref name="rect"/> (figure pixels). The canvas is clipped to it.</summary>
        void Render(SKCanvas canvas, PixelRect rect, SkiaRenderOptions options);
    }
}
