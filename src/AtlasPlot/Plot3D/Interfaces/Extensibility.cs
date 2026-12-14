using Color = ScottPlot.Color;
using Colormap = ScottPlot.Colormap;
using CoordinateRange = ScottPlot.CoordinateRange;
using IColormap = ScottPlot.IColormap;
using LineStyle = ScottPlot.LineStyle;
using MarkerStyle = ScottPlot.MarkerStyle;
using Pixel = ScottPlot.Pixel;
using System.Collections.Generic;

namespace AtlasPlot.Plot3D.Extensibility
{
    /// <summary>
    /// Plottables that may be translucent. Transparent plottables are drawn after the opaque ones,
    /// sorted back-to-front, with depth writes disabled.
    /// </summary>
    public interface ITransparent
    {
        /// <summary>True if the plottable is drawn translucent (it is then drawn after the opaque ones).</summary>
        bool IsTransparent { get; }
    }

    /// <summary>
    /// Objects that "compile" their geometry into GPU buffers (the modern equivalent of display lists).
    /// The PrepareGpuResources action calls <see cref="Prepare"/> for visible plottables that are not prepared,
    /// before anything is drawn; afterwards Render only binds buffers and sets uniforms, so camera
    /// changes (pan, rotate, zoom) cost no CPU geometry work. Call the object's Invalidate method
    /// after changing its data so it is prepared again on the next frame.
    /// </summary>
    public interface IPreparable
    {
        /// <summary>True once the geometry is built and not invalidated since.</summary>
        bool IsPrepared { get; }

        /// <summary>Builds the geometry (and GPU buffers, on GPU backends) for the next renders.</summary>
        void Prepare(RenderPack rp);
    }

    /// <summary>
    /// Plottables that draw something after the axes panels, in screen space and without depth testing
    /// (like ScottPlot's IRenderLast). Called by the RenderPlottablesLast action.
    /// </summary>
    public interface IRenderLast
    {
        /// <summary>Draws in screen space, after everything else.</summary>
        void RenderLast(RenderPack rp);
    }

    /// <summary>
    /// A plottable that hides what is behind it (opaque surfaces). Hit tests ignore elements an occluder covers, so
    /// a vertex behind a face can't be picked through it.
    /// </summary>
    public interface IOccluder
    {
        /// <summary>NDC depth (smaller = nearer) of the nearest opaque face at <paramref name="pixel"/>, if any.</summary>
        bool TryGetFrontDepth(Pixel pixel, out double depth);
    }

    /// <summary>Answers whether a point (pixel + NDC depth) is hidden by an <see cref="IOccluder"/>. Implemented by <see cref="Plot"/>.</summary>
    public interface IOcclusionQuery
    {
        /// <summary>True if something opaque is in front of the point at <paramref name="pixel"/> and NDC <paramref name="depth"/>.</summary>
        bool IsOccluded(Pixel pixel, double depth);
    }

    /// <summary>
    /// Plottables drawn beside the axes (colorbars...) that need room at the canvas edges. Their padding is added to
    /// <c>AxisManager3D.PlotAreaPadding</c> when the plot area is computed.
    /// </summary>
    public interface IReservesPlotArea
    {
        /// <summary>Space the plottable needs at each edge of the canvas, in pixels.</summary>
        Padding RequiredPadding { get; }
    }

    /// <summary>
    /// Plottables that adjust axis limits at render time, before ticks are calculated (like ScottPlot's
    /// IManagesAxisLimits; e.g. streaming data that keeps the latest window in view).
    /// </summary>
    public interface IManagesAxisLimits
    {
        /// <summary>Sets the axis limits of <paramref name="plot"/> for this frame.</summary>
        void UpdateAxisLimits(Plot plot);
    }

    /// <summary>
    /// Something drawn inside the axes, in data units. Called by render actions with the GL context current,
    /// depth testing enabled and <see cref="IPlottable3D.Axes"/> already holding this frame's scene.
    /// The axes themselves are not renderables: they are drawn by dedicated render actions.
    /// </summary>
    public interface IRenderable3D
    {
        /// <summary>Draws with the backend and scene in <paramref name="rp"/>.</summary>
        void Render(RenderPack rp);
    }

    /// <summary>
    /// Objects that own OpenGL objects (buffers, textures...). <see cref="ReleaseGpuResources"/> is always called
    /// by the render thread with the context current; objects removed from the plot are released at the start
    /// of the next frame.
    /// </summary>
    public interface IGpuResource
    {
        /// <summary>Frees the GPU buffers; they are built again when needed.</summary>
        void ReleaseGpuResources();
    }
}
