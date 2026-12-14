using System;
using System.Collections.Generic;
using System.Diagnostics;
using AtlasPlot.Plot3D.RenderActions;
using AtlasPlot.Plot3D.Rendering;
using PixelSize = ScottPlot.PixelSize;
using AtlasPlot.Plot3D.Extensibility;

namespace AtlasPlot.Plot3D
{
    /// <summary>
    /// Runs the ordered list of <see cref="IRenderAction"/>s that make up a frame (like ScottPlot's
    /// RenderManager) against an <see cref="IRenderBackend"/>. Users can insert, remove or replace actions.
    /// </summary>
    public class RenderManager : IDisposable
    {
        private readonly Plot plot;
        private readonly PrimitiveRenderer primitives = new PrimitiveRenderer();

        internal RenderManager(Plot plot)
        {
            this.plot = plot;
            RenderActions = DefaultRenderActions();
        }

        /// <summary>The steps of a render, in order; insert or replace steps to change how the plot is drawn.</summary>
        public List<IRenderAction> RenderActions { get; private set; }

        /// <summary>
        /// Backend used for on-screen rendering, set by the control that shows the plot (ControlPlot3D uses the OpenGL
        /// backend; other controls may use Skia). Null for plots that are only exported: export methods render with
        /// their own backend without touching this one.
        /// </summary>
        public IRenderBackend Backend { get; set; }

        /// <summary>False to skip rendering (while changing many things at once).</summary>
        public bool EnableRendering { get; set; } = true;
        /// <summary>How many frames have been rendered.</summary>
        public int RenderCount { get; private set; }
        /// <summary>How long the last frame took.</summary>
        public TimeSpan LastRenderDuration { get; private set; }

        /// <summary>Raised after the RenderPack is created, before the first action runs.</summary>
        public event EventHandler<RenderPack> RenderStarting;

        /// <summary>Raised after the last action runs.</summary>
        public event EventHandler<RenderPack> RenderFinished;

        /// <summary>The default render steps.</summary>
        public static List<IRenderAction> DefaultRenderActions()
        {
            return new List<IRenderAction>
            {
                new ClearCanvas(),
                new ReplaceNullAxesWithDefaults(),
                new AutoScaleUnsetAxes(),
                new ExecutePlottableAxisManagers(),
                new ApplyAxisRules(),
                new CalculateScene(),
                new PrepareGpuResources(),
                new RegenerateTicks(),
                new RenderGridsBelowPlottables(),
                new RenderPlottables(),
                new RenderGridsAbovePlottables(),
                new RenderPanels(),
                new RenderLegends(),
                new RenderPlottablesLast(),
                new RenderOrientationGizmo(),
                new RenderOverlays(),
            };
        }

        /// <summary>Renders a frame with <see cref="Backend"/>. For OpenGL the context must be current.</summary>
        internal void Render(PixelSize size)
        {
            if (Backend == null)
                throw new InvalidOperationException("No on-screen backend: set plot.RenderManager.Backend, or render/export with an explicit backend (SaveSvg, SavePng, Render(backend, w, h)).");
            Render(size, Backend);
        }

        /// <summary>
        /// Renders a frame with any backend. Rendering with a backend other than <see cref="Backend"/> (an export)
        /// does not change <see cref="Plot.LastRender"/>, so interactions keep using the on-screen scene.
        /// </summary>
        internal void Render(PixelSize size, IRenderBackend backend)
        {
            Render(size, backend, backend == Backend);
        }

        /// <summary>
        /// Renders a frame with any backend; <paramref name="isScreen"/> says it is what the user sees (hosts that paint
        /// the screen with a new backend each frame, such as Blazor or the Skia path of Avalonia), so
        /// <see cref="Plot.LastRender"/> follows it and interactions (zoom at a pixel, pan, hit test) use its size.
        /// </summary>
        internal void Render(PixelSize size, IRenderBackend backend, bool isScreen)
        {
            if (backend == null) throw new ArgumentNullException(nameof(backend));
            if (!EnableRendering || size.IsEmpty()) return;

            lock (plot.Sync)
            {
                plot.ReleasePendingGpuResources(); // marks meshes of removed plottables; backends free them

                SceneTransform previousScene = plot.LastRender;
                var sw = Stopwatch.StartNew();

                backend.BeginFrame(size);
                var rp = new RenderPack(plot, size, backend, primitives);

                var starting = RenderStarting;
                if (starting != null) starting(this, rp);

                foreach (var action in RenderActions)
                    action.Render(rp);

                backend.EndFrame();

                if (isScreen)
                {
                    plot.LastRender = rp.Scene;
                    RenderCount++;
                    LastRenderDuration = sw.Elapsed;
                }
                else if (previousScene != null)
                {
                    plot.AssignScene(previousScene); // keep hit testing consistent with what is on screen
                }

                var finished = RenderFinished;
                if (finished != null) finished(this, rp);
            }
        }

        /// <summary>Releases backend resources and GPU resources owned by render actions.</summary>
        public void Dispose()
        {
            foreach (var action in RenderActions)
            {
                var gpu = action as IGpuResource;
                if (gpu != null) gpu.ReleaseGpuResources();
            }
            if (Backend != null) Backend.Dispose();
        }
    }
}
