using System;
using System.Collections.Generic;
using System.Diagnostics;
using Plot3D.RenderActions;
using Plot3D.Rendering;

namespace Plot3D
{
    /// <summary>
    /// Runs the ordered list of <see cref="IRenderAction"/>s that make up a frame. Mirrors ScottPlot's
    /// RenderManager: users can insert, remove or replace actions to customize the pipeline.
    /// </summary>
    public class RenderManager : IDisposable
    {
        private readonly Plot plot;

        internal RenderManager(Plot plot)
        {
            this.plot = plot;
            RenderActions = DefaultRenderActions();
        }

        public List<IRenderAction> RenderActions { get; private set; }

        public ShaderLibrary Shaders { get; } = new ShaderLibrary();
        public LabelRenderer Labels { get; } = new LabelRenderer();

        public bool EnableRendering { get; set; } = true;
        public int RenderCount { get; private set; }
        public TimeSpan LastRenderDuration { get; private set; }

        /// <summary>Raised after the RenderPack is created, before the first action runs.</summary>
        public event EventHandler<RenderPack> RenderStarting;

        /// <summary>Raised after the last action runs (GL context still current).</summary>
        public event EventHandler<RenderPack> RenderFinished;

        public static List<IRenderAction> DefaultRenderActions()
        {
            return new List<IRenderAction>
            {
                new ClearCanvas(),
                new AutoScaleIfNeeded(),
                new CalculateTransforms(),
                new RenderGrid(),
                new RenderPlottables(),
                new RenderTransparentPlottables(),
                new RenderAxesFrame(),
                new RenderAxisLabels(),
                new RenderPlottableOverlays(),
                new RenderOrientationGizmo(),
            };
        }

        /// <summary>Renders a frame. The caller must have made the GL context current.</summary>
        public void Render(PixelSize size)
        {
            if (!EnableRendering || size.IsEmpty) return;

            lock (plot.Sync)
            {
                plot.ReleasePendingGpuResources();

                var sw = Stopwatch.StartNew();
                var rp = new RenderPack(plot, size, Shaders, Labels);

                var starting = RenderStarting;
                if (starting != null) starting(this, rp);

                foreach (var action in RenderActions)
                    action.Render(rp);

                plot.LastRender = rp.Transform;
                RenderCount++;
                LastRenderDuration = sw.Elapsed;

                var finished = RenderFinished;
                if (finished != null) finished(this, rp);
            }
        }

        /// <summary>Releases shaders, label textures and GPU resources owned by render actions.</summary>
        public void Dispose()
        {
            foreach (var action in RenderActions)
            {
                var gpu = action as IGpuResource;
                if (gpu != null) gpu.ReleaseGpuResources();
            }
            Labels.Dispose();
            Shaders.Dispose();
        }
    }
}
