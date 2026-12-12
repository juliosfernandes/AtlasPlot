using SkiaSharp;

namespace AtlasPlot.Skia
{
    /// <summary>
    /// An axes that draws itself on a Skia canvas: the screen, a PNG or an SVG file all go through this one method,
    /// so every export matches the screen.
    /// </summary>
    public interface ISkiaRenderable
    {
        /// <summary>Draws the axes inside <paramref name="rect"/> (figure pixels). The canvas is clipped to it.</summary>
        void Render(SKCanvas canvas, PixelRect rect);
    }
}
