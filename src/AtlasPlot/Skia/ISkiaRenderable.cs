using SkiaSharp;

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
    /// An axes that draws itself on a Skia canvas: the screen, a PNG or an SVG file all go through this one method,
    /// so every export matches the screen. Axes that do not implement it (such as <see cref="Axes3D"/>, whose engine is renderer-neutral) are drawn
    /// by renderers registered with <see cref="SkiaBackend.RegisterRenderer{T}"/> instead.
    /// </summary>
    /// <summary>A figure overlay that draws itself on the Skia canvas, over every axes.</summary>
    public interface ISkiaOverlay : AtlasPlot.Overlays.IFigureOverlay
    {
        /// <summary>Draws the overlay over a figure of <paramref name="width"/> × <paramref name="height"/> pixels.</summary>
        void Render(SKCanvas canvas, int width, int height, SkiaRenderOptions options);
    }

    public interface ISkiaRenderable
    {
        /// <summary>Draws the axes inside <paramref name="rect"/> (figure pixels). The canvas is clipped to it.</summary>
        void Render(SKCanvas canvas, PixelRect rect, SkiaRenderOptions options);
    }
}
