using System.Diagnostics;
using AtlasPlot.Plot3D.Rendering;
using Color = ScottPlot.Color;
using Pixel = ScottPlot.Pixel;
using PixelRect = ScottPlot.PixelRect;
using PixelSize = ScottPlot.PixelSize;
using Alignment = ScottPlot.Alignment;

namespace AtlasPlot.Plot3D
{
    /// <summary>
    /// Everything a render action, panel, grid or plottable needs for the current frame (like ScottPlot's
    /// RenderPack). Drawing goes through <see cref="Graphics"/>, so the same renderables work with any
    /// backend (OpenGL on screen, SVG/Skia for export). <see cref="Camera"/>, <see cref="Scene"/> and
    /// <see cref="AxesLayout3D"/> are filled in by the CalculateScene action.
    /// </summary>
    public sealed class RenderPack
    {
        internal RenderPack(Plot plot, PixelSize size, IRenderBackend graphics, PrimitiveRenderer primitives)
        {
            Plot = plot;
            Size = size;
            Graphics = graphics;
            Primitives = primitives;
            Stopwatch = Stopwatch.StartNew();
        }

        /// <summary>The plot being rendered.</summary>
        public Plot Plot { get; private set; }
        /// <summary>The frame size, in pixels.</summary>
        public PixelSize Size { get; private set; }

        /// <summary>The drawing engine of this frame (the counterpart of ScottPlot's SKCanvas).</summary>
        public IRenderBackend Graphics { get; private set; }

        /// <summary>Small per-frame lines and triangles built on the fly and sent to <see cref="Graphics"/>.</summary>
        internal PrimitiveRenderer Primitives { get; private set; }

        /// <summary>Times the render, from its start.</summary>
        internal Stopwatch Stopwatch { get; private set; }

        /// <summary>
        /// Camera of this frame: position, orientation and projection. Use it to choose what to draw
        /// depending on the viewpoint (null before CalculateScene runs).
        /// </summary>
        public CameraState Camera { get; internal set; }

        /// <summary>Matrices and viewport of this frame (null before CalculateScene runs).</summary>
        public SceneTransform Scene { get; internal set; }

        /// <summary>
        /// Back faces / front edges of the primary axes box for this camera, computed once per frame
        /// (null before CalculateScene runs or while the primary axes have no limits).
        /// </summary>
        public AxesLayout3D AxesLayout3D { get; internal set; }

        /// <summary>
        /// Rectangle (pixels) the axis box is fitted into: the canvas minus <c>plot.Axes.GetEffectivePadding()</c>.
        /// Panels drawn beside the axes (colorbars) align to it.
        /// </summary>
        public PixelRect PlotArea { get; internal set; }

        /// <summary>Shortcut for <see cref="IRenderBackend.DrawText"/>.</summary>
        public void DrawText(string text, Pixel anchor, float fontSizePx, Color color, Alignment alignment)
        {
            Graphics.DrawText(text, anchor, fontSizePx, color, alignment);
        }
    }
}
