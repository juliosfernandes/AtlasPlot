using System;
using System.Collections.Generic;
using System.Linq;
using Color = ScottPlot.Color;
using Colors = ScottPlot.Colors;
using Pixel = ScottPlot.Pixel;
using PixelSize = ScottPlot.PixelSize;
using Alignment = ScottPlot.Alignment;
using AtlasPlot.Plot3D.Extensibility;

namespace AtlasPlot.Plot3D
{
    /// <summary>
    /// The 3D plot: plottables, axes, camera, legend and render pipeline (like ScottPlot's Plot).
    /// Rendering must happen on the thread that owns the GL context; the control does that.
    /// </summary>
    public class Plot : IDisposable
    {
        private readonly List<IGpuResource> pendingRelease = new List<IGpuResource>();

        /// <summary>An empty plot with the default axes, camera, lighting and render actions.</summary>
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

        /// <summary>Your plottables: the data, legend entries, hit tests and autoscale come from here.</summary>
        public List<IPlottable3D> PlottableList { get; } = new List<IPlottable3D>();

        /// <summary>
        /// Screen layer drawn over everything, after the plottables and the orientation gizmo: the title, a video
        /// player's control bar, your own HUD elements. Items draw in pixels with <see cref="IRenderLast.RenderLast"/>
        /// and may reserve room with <see cref="IReservesPlotArea"/>. Kept apart from <see cref="PlottableList"/>, so
        /// clearing or filtering the data never removes them, and they take no part in the legend, hit tests or
        /// autoscale.
        /// </summary>
        public List<IRenderLast> Overlays { get; } = new List<IRenderLast>();
        /// <summary>Adds plottables: <c>plot.Add.Surface(...)</c>, <c>plot.Add.Scatter(...)</c>...</summary>
        public PlottableAdder Add { get; private set; }
        /// <summary>The axes, their limits, grid and style.</summary>
        public AxisManager3D Axes { get; private set; }
        /// <summary>The camera: rotation, zoom, projection.</summary>
        public Camera Camera { get; private set; }
        /// <summary>The legend.</summary>
        public Legend Legend { get; private set; }
        /// <summary>Renders the plot: render actions, backend, last frame.</summary>
        public RenderManager RenderManager { get; private set; }

        /// <summary>The color the 3D view is cleared with: the background of its axes (the figure's is <see cref="AtlasPlot.Figure.Background"/>).</summary>
        public Color Background { get; set; } = Colors.White;

        /// <summary>The directional light used by lit plottables (camera-relative by default, like MATLAB's camlight right).</summary>
        public Lighting Lighting { get; } = new Lighting();

        /// <summary>Scene of the last frame (null before the first render). Used by interactions and hit testing.</summary>
        public SceneTransform LastRender { get; internal set; }

        /// <summary>Raised when the selection changes.</summary>
        public event EventHandler<SelectionChangedEventArgs> SelectionChanged;

        /// <summary>Raised when the element under the cursor changes (or the hover is cleared).</summary>
        public event EventHandler<HoverChangedEventArgs> HoverChanged;

        /// <summary>
        /// Hit under the cursor, or null. Maintained by <see cref="Hover"/> (the figure's hover gesture calls it);
        /// plottables read it while rendering to decide whether and how to highlight themselves.
        /// </summary>
        public HitTestResult CurrentHover { get; private set; }

        #region Rendering

        /// <summary>Renders a frame with the on-screen backend. For OpenGL the context must be current.</summary>
        internal void Render(int width, int height) { RenderManager.Render(new PixelSize(width, height)); }

        /// <summary>Renders a frame of the given size with the current backend.</summary>
        internal void Render(PixelSize size) { RenderManager.Render(size); }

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
            {
                if (p.Axes != null) p.Axes.Scene = scene;
                var basePlottable = p as Plottables.Plottable3DBase;
                if (basePlottable != null) basePlottable.Occlusion = HitTestOcclusion ? occlusion : null;
            }
        }

        /// <summary>
        /// If true (default), hit tests, hover and selection ignore elements hidden behind opaque surfaces
        /// (<see cref="IOccluder"/>): only what is visible can be picked.
        /// </summary>
        public bool HitTestOcclusion { get; set; } = true;

        /// <summary>Tolerance (NDC depth) so elements lying on a surface are not hidden by that same surface.</summary>
        public double OcclusionDepthTolerance { get; set; } = 1e-5;

        private OcclusionQuery occlusionField;
        private OcclusionQuery occlusion { get { return occlusionField ?? (occlusionField = new OcclusionQuery(this)); } }

        private sealed class OcclusionQuery : IOcclusionQuery
        {
            private readonly Plot plot;
            public OcclusionQuery(Plot plot) { this.plot = plot; }

            public bool IsOccluded(Pixel pixel, double depth)
            {
                foreach (var p in plot.PlottableList)
                {
                    var occluder = p as IOccluder;
                    double front;
                    if (occluder != null && p.IsVisible && occluder.TryGetFrontDepth(pixel, out front) &&
                        front < depth - plot.OcclusionDepthTolerance)
                        return true;
                }
                return false;
            }
        }

        /// <summary>Final check for any <see cref="IHitTestable"/> (including user plottables): is the hit hidden?</summary>
        private bool IsHidden(HitTestResult hit)
        {
            var hitPlottable = hit == null ? null : hit.Plottable as IPlottable3D;
            if (!HitTestOcclusion || hitPlottable == null || hitPlottable.Axes == null || hitPlottable.Axes.Scene == null) return false;
            Pixel p;
            var c = hit.Coordinates;
            if (!hitPlottable.Axes.TryGetPixel(c, out p)) return false;
            return occlusion.IsOccluded(p, hit.Depth);
        }

        private Plottables.Annotation titleAnnotation;

        /// <summary>The text of <see cref="Title"/>, or null.</summary>
        internal string TitleText { get { return titleAnnotation == null ? null : titleAnnotation.Text; } }

        /// <summary>Title centered above the plot (like ScottPlot's <c>plot.Title()</c>). Calling it again updates the text.</summary>
        public Plottables.Annotation Title(string text, float fontSize = 15f)
        {
            if (titleAnnotation == null || !Overlays.Contains(titleAnnotation))
            {
                titleAnnotation = new Plottables.Annotation(text, Alignment.UpperCenter);
                lock (Sync) Overlays.Add(titleAnnotation);   // a screen overlay: clearing the plottables keeps it
                titleAnnotation.FillColor = Colors.Transparent;
                titleAnnotation.BorderStyle.IsVisible = false;
                titleAnnotation.ReservesSpace = true;   // a taller title pushes the axes down instead of covering them
            }
            titleAnnotation.Text = text;
            titleAnnotation.FontSize = fontSize;
            return titleAnnotation;
        }

        /// <summary>Renders one frame with any backend (e.g. a <c>SkiaBackend</c>) at the given size.</summary>
        internal void Render(Rendering.IRenderBackend backend, int width, int height)
        {
            RenderManager.Render(new PixelSize(width, height), backend);
        }

        /// <summary>
        /// Renders the on-screen frame with a backend created by the host (e.g. a new <c>SkiaBackend</c> per frame):
        /// unlike an export, <see cref="LastRender"/> follows it, so zoom, pan and hit testing match what is shown.
        /// </summary>
        internal void RenderScreen(Rendering.IRenderBackend backend, int width, int height)
        {
            RenderManager.Render(new PixelSize(width, height), backend, true);
        }

        #endregion

        #region Plottables

        /// <summary>The plottables, in drawing order.</summary>
        public IEnumerable<IPlottable3D> GetPlottables() { return PlottableList; }

        /// <summary>The plottables of type <typeparamref name="T"/>.</summary>
        public IEnumerable<T> GetPlottables<T>() where T : IPlottable3D { return PlottableList.OfType<T>(); }

        /// <summary>What to do with a plottable that threw as it was drawn (its axes tells the figure); null: it throws out of the render.</summary>
        internal Action<IPlottable3D, Exception> PlottableFailed { get; set; }

        /// <summary>Called when a plottable was drawn.</summary>
        internal Action<IPlottable3D> PlottableRendered { get; set; }

        internal void OnPlottablesChanged(IPlottable3D plottable)
        {
            // plottables without data limits (colorbars, annotations) don't discard limits set by the user
            if (plottable != null && !plottable.GetAxisLimits().IsReal) return;
            if (Axes.AutoScaleOnChange) Axes.InvalidateLimits();
        }

        /// <summary>Removes a plottable. Its GPU resources are released at the start of the next frame.</summary>
        public void Remove(IPlottable3D plottable)
        {
            lock (Sync)
            {
                if (!PlottableList.Remove(plottable)) return;
                if (CurrentHover != null && CurrentHover.Plottable == plottable) CurrentHover = null;
                var gpu = plottable as IGpuResource;
                if (gpu != null) pendingRelease.Add(gpu);
            }
            OnPlottablesChanged(plottable);
        }

        /// <summary>Removes every plottable of type <typeparamref name="T"/>.</summary>
        public void Remove<T>() where T : IPlottable3D
        {
            foreach (var p in PlottableList.OfType<T>().ToList()) Remove(p);
        }

        /// <summary>Removes every plottable and annotation.</summary>
        public void Clear()
        {
            foreach (var p in PlottableList.ToList()) Remove(p);
        }

        /// <summary>Moves the plottable to the end of the list so it is rendered last.</summary>
        public void MoveToFront(IPlottable3D plottable)
        {
            if (PlottableList.Remove(plottable)) PlottableList.Add(plottable);
        }

        /// <summary>Moves <paramref name="plottable"/> to the start of the drawing order (drawn first, under the others).</summary>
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

        /// <summary>Topmost <see cref="IHitTestable"/> element within <paramref name="tolerance"/> of the pixel.</summary>
        public HitTestResult HitTest(Pixel pixel, float tolerance = 8f, Func<IPlottable3D, bool> filter = null)
        {
            if (LastRender == null) return null;
            HitTestResult best = null;
            foreach (var p in PlottableList)
            {
                var hitTestable = p as IHitTestable;
                if (!p.IsVisible || hitTestable == null || (filter != null && !filter(p))) continue;
                var hit = hitTestable.HitTest(pixel, tolerance);
                if (hit != null && !IsHidden(hit) && hit.IsBetterThan(best)) best = hit; // closest in pixels, then nearest the camera
            }
            if (best != null) best.Pixel = pixel;
            return best;
        }

        /// <summary>
        /// Selects what <paramref name="hit"/> found (null: nothing). Without <paramref name="add"/> the previous
        /// selection is cleared first. Raises <see cref="SelectionChanged"/>.
        /// </summary>
        public void Select(HitTestResult hit, bool add)
        {
            if (!add) ClearSelectionSilently();
            var selectable = hit == null ? null : hit.Plottable as ISelectable;
            if (selectable != null) selectable.Select(hit, add);
            RaiseSelectionChanged(hit);
        }

        /// <summary>Hovers what <paramref name="hit"/> found (null: nothing). Returns true if the hovered element changed.</summary>
        public bool Hover(HitTestResult hit)
        {
            return SetHover(hit);
        }

        private bool SetHover(HitTestResult hit)
        {
            HitTestResult previous = CurrentHover;
            CurrentHover = hit;
            if (SameElement(hit, previous)) return false;

            var handler = HoverChanged;
            if (handler != null) handler(this, new HoverChangedEventArgs(hit, previous));
            return true;
        }

        private static bool SameElement(HitTestResult a, HitTestResult b)
        {
            if (a == null || b == null) return a == null && b == null;
            return a.Plottable == b.Plottable && a.Index == b.Index && a.Kind == b.Kind;
        }

        /// <summary>The plottables with selected items.</summary>
        public IEnumerable<ISelectable> GetSelected()
        {
            return PlottableList.OfType<ISelectable>().Where(s => s.SelectedIndices.Count > 0);
        }

        /// <summary>Deselects everything and raises <see cref="SelectionChanged"/>.</summary>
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

        /// <summary>
        /// Moves the camera so the scene follows the cursor one-to-one: every point on the plane through the camera
        /// target (every point, in orthographic views) moves exactly (<paramref name="dx"/>, <paramref name="dy"/>)
        /// pixels. Uses the same projection as rendering, stretch-to-fill included.
        /// </summary>
        public void Pan(float dx, float dy)
        {
            SceneTransform scene = RenderActions.CalculateScene.ComputeScene(this, InteractionSize());
            float a, b;
            if (!SolveScreenPlane(scene, dx, dy, out a, out b))
            {
                Camera.Pan(dx, dy, (int)scene.Size.Height);
                return;
            }
            // moving the target by +v moves the scene by -J v on screen
            Camera.Target -= a * Camera.Right + b * Camera.Up;
        }

        /// <summary>
        /// Zooms by <paramref name="factor"/> (&lt; 1 zooms in) keeping the point under <paramref name="center"/> fixed
        /// on screen.
        /// </summary>
        public void Zoom(double factor, Pixel center)
        {
            Pixel pixel = center;
            PixelSize size = InteractionSize();
            SceneTransform before = RenderActions.CalculateScene.ComputeScene(this, size);
            System.Numerics.Vector3 anchor;
            if (!PointOnTargetPlane(before, pixel, out anchor))
            {
                Camera.Zoom((float)factor);
                return;
            }

            Camera.Zoom((float)factor);
            SceneTransform after = RenderActions.CalculateScene.ComputeScene(this, size);
            Pixel moved;
            if (after.TryGetPixelFromWorld(anchor, out moved))
                Pan(pixel.X - moved.X, pixel.Y - moved.Y);
        }

        private PixelSize InteractionSize()
        {
            return LastRender != null ? LastRender.Size : new PixelSize(800, 600);
        }

        /// <summary>World point on the plane through the camera target (normal to the view) that projects to <paramref name="pixel"/>.</summary>
        private bool PointOnTargetPlane(SceneTransform scene, Pixel pixel, out System.Numerics.Vector3 point)
        {
            point = Camera.Target;
            Pixel center;
            if (!scene.TryGetPixelFromWorld(Camera.Target, out center)) return false;
            float a, b;
            if (!SolveScreenPlane(scene, pixel.X - center.X, pixel.Y - center.Y, out a, out b)) return false;
            point = Camera.Target + a * Camera.Right + b * Camera.Up;
            return true;
        }

        /// <summary>
        /// Solves J (a, b) = (dx, dy), where J is the pixel displacement of a world step along the camera's Right (a)
        /// and Up (b) directions at the target (exact for orthographic projections, linear there).
        /// </summary>
        private bool SolveScreenPlane(SceneTransform scene, float dx, float dy, out float a, out float b)
        {
            a = b = 0;
            System.Numerics.Vector3 t = Camera.Target;
            Pixel p0, pr, pu;
            if (!scene.TryGetPixelFromWorld(t, out p0) ||
                !scene.TryGetPixelFromWorld(t + Camera.Right, out pr) ||
                !scene.TryGetPixelFromWorld(t + Camera.Up, out pu)) return false;
            double j11 = pr.X - p0.X, j21 = pr.Y - p0.Y, j12 = pu.X - p0.X, j22 = pu.Y - p0.Y;
            double det = j11 * j22 - j12 * j21;
            if (Math.Abs(det) < 1e-12) return false;
            a = (float)((dx * j22 - dy * j12) / det);
            b = (float)((dy * j11 - dx * j21) / det);
            return true;
        }

        /// <summary>Re-centers the camera and fits the axis box in the view, keeping the rotation.</summary>
        public void AutoZoom()
        {
            AutoZoom(LastRender != null ? LastRender.Size.AspectRatio() : 4f / 3f);
        }

        /// <summary>Auto-zoom for a view of the given width / height (before a frame of that size has been drawn).</summary>
        public void AutoZoom(float aspectRatio)
        {
            if (Axes.FillMode == AxesFillMode.StretchToFill)
            {
                Camera.Target = System.Numerics.Vector3.Zero;
                Camera.Distance = Camera.StretchReferenceDistance;
                return;
            }
            // limits are normally computed on the first render; fit the real box even before it
            if (Axes.HasUnsetAxes) Axes.AutoScaleUnset();
            float aspect = aspectRatio > 0 ? aspectRatio : 4f / 3f;
            bool framed = Axes.GetAllAxes().Any(a => a.IsVisible);
            // the plot area padding already leaves room for tick labels and titles (FitIntoPlotArea)
            Camera.FitToBox(Axes.GetWorldHalfExtents(), aspect, framed ? 1.12f : 1.03f);
        }

        /// <summary>Default orientation + auto-zoom.</summary>
        public void ResetView()
        {
            Camera.Reset();
            AutoZoom();
        }

        /// <summary>Shows the plot from a preset direction.</summary>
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
