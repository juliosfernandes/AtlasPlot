using System.Diagnostics;
using Plot3D.Rendering;

namespace Plot3D
{
    /// <summary>
    /// Everything a render action, panel, grid or plottable needs for the current frame (like ScottPlot's
    /// RenderPack). <see cref="Camera"/>, <see cref="Scene"/> and <see cref="AxesLayout"/> are filled in by the
    /// CalculateScene action; render actions copy the scene into each plottable's <see cref="IAxes3D.Scene"/>
    /// before calling Render (as ScottPlot assigns DataRect).
    /// </summary>
    public sealed class RenderPack
    {
        internal RenderPack(Plot plot, PixelSize size, ShaderLibrary shaders, LabelRenderer labels, PrimitiveRenderer primitives)
        {
            Plot = plot;
            Size = size;
            Shaders = shaders;
            Labels = labels;
            Primitives = primitives;
            Stopwatch = Stopwatch.StartNew();
        }

        public Plot Plot { get; private set; }
        public PixelSize Size { get; private set; }
        public ShaderLibrary Shaders { get; private set; }

        /// <summary>Screen-space text.</summary>
        public LabelRenderer Labels { get; private set; }

        /// <summary>Small per-frame lines and triangles with a uniform color.</summary>
        public PrimitiveRenderer Primitives { get; private set; }

        public Stopwatch Stopwatch { get; private set; }

        /// <summary>
        /// Camera of this frame: position, orientation and projection. Use it to choose what to draw
        /// depending on the viewpoint (null before CalculateScene runs).
        /// </summary>
        public CameraState Camera { get; set; }

        /// <summary>Matrices and viewport of this frame (null before CalculateScene runs).</summary>
        public SceneTransform Scene { get; set; }

        /// <summary>
        /// Back faces / front edges of the primary axes box for this camera, computed once per frame
        /// (null before CalculateScene runs or while the primary axes have no limits).
        /// </summary>
        public AxesLayout AxesLayout { get; set; }
    }
}
