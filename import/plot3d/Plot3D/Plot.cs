using System;
using System.Collections.Generic;
using System.Linq;

namespace Plot3D
{
    /// <summary>
    /// The 3D plot: plottables, axes, camera, legend and render pipeline (like ScottPlot's Plot).
    /// Rendering must happen on the thread that owns the GL context; the control does that.
    /// </summary>
    public class Plot : IDisposable
    {
        private readonly List<IGpuResource> pendingRelease = new List<IGpuResource>();

        public Plot()
        {
            Axes = new AxisManager3D(this);
            Add = new PlottableAdder(this);
            Legend = new Legend(this);
            RenderManager = new RenderManager(this);
            Camera = new Camera();
            AutoZoom();
        }

        /// <summary>Lock held during rendering. Take it when changing data from another thread.</summary>
        public object Sync { get; } = new object();

        public List<IPlottable3D> PlottableList { get; } = new List<IPlottable3D>();
        public PlottableAdder Add { get; private set; }
        public AxisManager3D Axes { get; private set; }
        public Camera Camera { get; private set; }
        public Legend Legend { get; private set; }
        public RenderManager RenderManager { get; private set; }

        public Color FigureBackgroundColor { get; set; } = Colors.White;

        /// <summary>Scene of the last frame (null before the first render). Used by interactions and hit testing.</summary>
        public SceneTransform LastRender { get; internal set; }

        public event EventHandler<SelectionChangedEventArgs> SelectionChanged;

        /// <summary>Raised when the hover highlight moves to another element or plottable (or is cleared).</summary>
        public event EventHandler<HighlightChangedEventArgs> HighlightChanged;

        /// <summary>The current hover highlight, or null.</summary>
        public HitTestResult CurrentHighlight { get; private set; }

        #region Rendering

        /// <summary>Renders a frame with the on-screen backend. For OpenGL the context must be current.</summary>
        public void Render(int width, int height) { RenderManager.Render(new PixelSize(width, height)); }

        public void Render(PixelSize size) { RenderManager.Render(size); }

        internal void ReleasePendingGpuResources()
        {
            foreach (var r in pendingRelease) r.ReleaseGpuResources();
            pendingRelease.Clear();
        }

        /// <summary>Points the primary axes and every plottable's axes at <paramref name="scene"/>.</summary>
        internal void AssignScene(SceneTransform scene)
        {
            Axes.Primary.Scene = scene;
            foreach (var p in PlottableList)
                if (p.Axes != null) p.Axes.Scene = scene;
        }

        /// <summary>Renders one frame with any backend (e.g. a <c>SkiaBackend</c>) at the given size.</summary>
        public void Render(Rendering.IRenderBackend backend, int width, int height)
        {
            RenderManager.Render(new PixelSize(width, height), backend);
        }

        #endregion

        #region Export

        /// <summary>Renders the plot as SVG (vector) text, like ScottPlot's GetSvgXml.</summary>
        public string GetSvgXml(int width, int height)
        {
            using (var svg = new Rendering.Svg.SvgBackend())
            {
                Render(svg, width, height);
                return svg.GetSvgXml();
            }
        }

        public void SaveSvg(string path, int width, int height)
        {
            System.IO.File.WriteAllText(path, GetSvgXml(width, height), new System.Text.UTF8Encoding(false));
        }

        #endregion

        #region Plottables

        public IEnumerable<IPlottable3D> GetPlottables() { return PlottableList; }

        public IEnumerable<T> GetPlottables<T>() where T : IPlottable3D { return PlottableList.OfType<T>(); }

        internal void OnPlottablesChanged()
        {
            if (Axes.AutoScaleOnChange) Axes.InvalidateLimits();
        }

        /// <summary>Removes a plottable. Its GPU resources are released at the start of the next frame.</summary>
        public void Remove(IPlottable3D plottable)
        {
            lock (Sync)
            {
                if (!PlottableList.Remove(plottable)) return;
                if (CurrentHighlight != null && CurrentHighlight.Plottable == plottable) CurrentHighlight = null;
                var gpu = plottable as IGpuResource;
                if (gpu != null) pendingRelease.Add(gpu);
            }
            OnPlottablesChanged();
        }

        public void Remove<T>() where T : IPlottable3D
        {
            foreach (var p in PlottableList.OfType<T>().ToList()) Remove(p);
        }

        public void Clear()
        {
            foreach (var p in PlottableList.ToList()) Remove(p);
        }

        /// <summary>Moves the plottable to the end of the list so it is rendered last.</summary>
        public void MoveToFront(IPlottable3D plottable)
        {
            if (PlottableList.Remove(plottable)) PlottableList.Add(plottable);
        }

        public void MoveToBack(IPlottable3D plottable)
        {
            if (PlottableList.Remove(plottable)) PlottableList.Insert(0, plottable);
        }

        #endregion

        #region Coordinates, hit testing and selection

        /// <summary>Pixel of a data point on the primary axes, as of the last render.</summary>
        public bool TryGetPixel(Coordinates3D coordinates, out Pixel pixel)
        {
            return Axes.Primary.TryGetPixel(coordinates, out pixel);
        }

        /// <summary>Topmost <see cref="IHitTestable"/> element within <paramref name="tolerancePx"/> of the pixel.</summary>
        public HitTestResult HitTest(Pixel pixel, float tolerancePx = 8f)
        {
            if (LastRender == null) return null;
            HitTestResult best = null;
            foreach (var p in PlottableList)
            {
                var hitTestable = p as IHitTestable;
                if (!p.IsVisible || hitTestable == null) continue;
                var hit = hitTestable.HitTest(pixel, tolerancePx);
                if (hit != null && hit.IsBetterThan(best)) best = hit; // closest in pixels, then nearest the camera
            }
            return best;
        }

        /// <summary>
        /// Hit-tests at <paramref name="pixel"/> and selects the element found. Without <paramref name="additive"/>
        /// the previous selection is cleared first. Raises <see cref="SelectionChanged"/>.
        /// </summary>
        public HitTestResult SelectAt(Pixel pixel, bool additive, float tolerancePx = 8f)
        {
            var hit = HitTest(pixel, tolerancePx);
            if (!additive) ClearSelectionSilently();
            if (hit != null)
            {
                var selectable = hit.Plottable as ISelectable;
                if (selectable != null) selectable.Select(hit, additive);
            }
            RaiseSelectionChanged(hit);
            return hit;
        }

        /// <summary>
        /// Hover: hit-tests the plottables that have highlighting enabled (<see cref="IHighlightable"/> +
        /// <see cref="IHitTestable"/>) and moves the highlight to the best hit. Returns true if the highlighted
        /// element or plottable changed (i.e. a redraw is needed).
        /// </summary>
        public bool HighlightAt(Pixel pixel, float tolerancePx = 8f)
        {
            if (LastRender == null) return false;

            HitTestResult best = null;
            foreach (var p in PlottableList)
            {
                var highlightable = p as IHighlightable;
                var hitTestable = p as IHitTestable;
                if (!p.IsVisible || highlightable == null || !highlightable.IsHighlightEnabled || hitTestable == null) continue;
                var hit = hitTestable.HitTest(pixel, tolerancePx);
                if (hit != null && hit.IsBetterThan(best)) best = hit;
            }
            return SetHighlight(best);
        }

        /// <summary>Removes the hover highlight. Returns true if something was highlighted.</summary>
        public bool ClearHighlight()
        {
            return SetHighlight(null);
        }

        private bool SetHighlight(HitTestResult hit)
        {
            HitTestResult previous = CurrentHighlight;
            if (SameHighlightTarget(hit, previous))
            {
                // same target: keep the latest hit (e.g. new point under the cursor) without asking for a redraw
                if (hit != null) ((IHighlightable)hit.Plottable).SetHighlight(hit);
                CurrentHighlight = hit;
                return false;
            }

            if (previous != null) ((IHighlightable)previous.Plottable).SetHighlight(null);
            if (hit != null) ((IHighlightable)hit.Plottable).SetHighlight(hit);
            CurrentHighlight = hit;

            var handler = HighlightChanged;
            if (handler != null) handler(this, new HighlightChangedEventArgs(hit, previous));
            return true;
        }

        private static bool SameHighlightTarget(HitTestResult a, HitTestResult b)
        {
            if (a == null || b == null) return a == null && b == null;
            if (a.Plottable != b.Plottable) return false;
            var h = a.Plottable as IHighlightable;
            return (h != null && h.HighlightTarget == HighlightTarget.Plottable) || (a.Index == b.Index && a.Kind == b.Kind);
        }

        public IEnumerable<ISelectable> GetSelected()
        {
            return PlottableList.OfType<ISelectable>().Where(s => s.IsSelected);
        }

        public void ClearSelection()
        {
            ClearSelectionSilently();
            RaiseSelectionChanged(null);
        }

        private void ClearSelectionSilently()
        {
            foreach (var s in PlottableList.OfType<ISelectable>()) s.ClearSelection();
        }

        private void RaiseSelectionChanged(HitTestResult hit)
        {
            var handler = SelectionChanged;
            if (handler != null) handler(this, new SelectionChangedEventArgs(hit));
        }

        #endregion

        #region View

        /// <summary>Fits the axis limits to the data.</summary>
        public void AutoScale() { Axes.AutoScale(); }

        /// <summary>Re-centers the camera and fits the axis box in the view, keeping the rotation.</summary>
        public void AutoZoom()
        {
            float aspect = LastRender != null ? LastRender.Size.AspectRatio : 4f / 3f;
            Camera.FitToBox(Axes.BoxAspect, aspect);
        }

        /// <summary>Default orientation + auto-zoom.</summary>
        public void ResetView()
        {
            Camera.Reset();
            AutoZoom();
        }

        public void SetView(ViewPreset preset)
        {
            Camera.SetView(preset);
            AutoZoom();
        }

        #endregion

        /// <summary>Releases all GPU resources. Call with the GL context current (the control does it).</summary>
        public void Dispose()
        {
            lock (Sync)
            {
                ReleasePendingGpuResources();
                var owners = PlottableList.Cast<object>()
                    .Concat(Axes.Grids)
                    .Concat(Axes.GetPanels());
                foreach (var owner in owners)
                {
                    var gpu = owner as IGpuResource;
                    if (gpu != null) gpu.ReleaseGpuResources();
                }
                RenderManager.Dispose();
            }
        }
    }
}
