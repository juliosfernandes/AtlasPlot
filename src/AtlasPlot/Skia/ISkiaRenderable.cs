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
    }

    /// <summary>
    /// A figure element (axes, widget, overlay) that draws itself on a Skia canvas: the screen, a PNG or an SVG file all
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
