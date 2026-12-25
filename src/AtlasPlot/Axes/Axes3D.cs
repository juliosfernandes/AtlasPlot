using System;
using Pixel = ScottPlot.Pixel;
using PixelRect = ScottPlot.PixelRect;
namespace AtlasPlot
{
    /// <summary>
    /// A 3D Cartesian axes. Its content is built on <see cref="Plot"/>, the 3D plot that came from Plot3D:
    /// <c>axes.Plot.Add.Surface(...)</c>, its camera, axes, lighting and legend. Backends draw it in its rectangle of
    /// the figure: Skia (screen, PNG, SVG) and OpenGL.
    /// </summary>
    public class Axes3D : Axes, IRotatable, IPannable, IZoomable, IZoomToRectangle, IAutoScalable
    {
        /// <summary>An empty 3D axes, in the AtlasPlot style; build its content on <see cref="Plot"/>.</summary>
        public Axes3D()
        {
            Plot = new Plot3D.Plot();
            Plot.PlottableFailed = (p, e) =>
            {
                Figure figure = Figure;
                if (figure == null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(e).Throw();
                figure.OnRenderFailed(this, p, e);
            };
            Plot.PlottableRendered = p => { Figure figure = Figure; if (figure != null) figure.OnRendered(p); };
            ApplyDefaultStyle();
        }

        // the same look as Axes2D: white panels, light gray major grid, very light minor grid (10 divisions),
        // black box, ticks pointing inward, no minor tick marks
        private void ApplyDefaultStyle()
        {
            Plot.Axes.ApplyStyle(Plot3D.AxesStyle.AtlasPlot);
            frameInk = Plot.Axes.XAxis.FrameLineStyle.Color;
        }

        internal override void ApplyTheme(Theme theme)
        {
            var white = new ScottPlot.Color(255, 255, 255);
            var ink = new ScottPlot.Color(30, 30, 30);
            Plot3D.Grids.DefaultGrid3D grid = Plot.Axes.DefaultGrid;
            ScottPlot.IPalette palette = AtlasPalette.For(Plot.Add.Palette, theme.Surface);
            if (palette != Plot.Add.Palette)
            {
                new PaletteSwap(Plot.Add.Palette, palette).Apply(Plot.GetPlottables());
                Plot.Add.Palette = palette;
            }
            Tint("back", Plot.Background, white, theme.StylesAxes ? theme.Background : white, c => Plot.Background = c);
            Tint("pane", grid.PaneFillColor, white, theme.Surface, c => grid.PaneFillColor = c);
            Tint("major", grid.MajorLineStyle.Color, new ScottPlot.Color(212, 212, 212), theme.MajorGrid, c => grid.MajorLineStyle.Color = c);
            Tint("minor", grid.MinorLineStyle.Color, new ScottPlot.Color(239, 239, 239), theme.MinorGrid, c => grid.MinorLineStyle.Color = c);
            Tint("box", grid.BoxLineStyle.Color, new ScottPlot.Color(0, 0, 0), theme.Text, c => grid.BoxLineStyle.Color = c);
            foreach (Plot3D.IAxis3D axis in new[] { Plot.Axes.XAxis, Plot.Axes.YAxis, Plot.Axes.ZAxis })
            {
                Plot3D.IAxis3D a = axis;
                string name = a == Plot.Axes.XAxis ? "x" : a == Plot.Axes.YAxis ? "y" : "z";
                Tint(name + " label", a.Label.ForeColor, ink, theme.Text, c => a.Label.ForeColor = c);
                Tint(name + " ticks", a.TickLabelStyle.ForeColor, ink, theme.Text, c => a.TickLabelStyle.ForeColor = c);
                Tint(name + " frame", a.FrameLineStyle.Color, frameInk, theme.Text, c => a.FrameLineStyle.Color = c);
            }
            Tint("legend", Plot.Legend.FillColor, new ScottPlot.Color(255, 255, 255, 230), theme.Surface.WithAlpha((byte)230), c => Plot.Legend.FillColor = c);
            Tint("legend text", Plot.Legend.FontColor, ink, theme.Text, c => Plot.Legend.FontColor = c);
            Tint("legend line", Plot.Legend.OutlineStyle.Color, new ScottPlot.Color(0, 0, 0, 120), theme.Border, c => Plot.Legend.OutlineStyle.Color = c);
        }

        private ScottPlot.Color frameInk;   // the frame's color in the default style

        /// <summary>The 3D plot that holds this axes' content: plottables, camera, axes, lighting, legend.</summary>
        public Plot3D.Plot Plot { get; private set; }

        /// <inheritdoc/>
        public override CoordinateSystem CoordinateSystem { get { return CoordinateSystem.Cartesian3D; } }

        internal override long ViewStamp
        {
            get
            {
                Plot3D.Camera c = Plot.Camera;
                long s = Stamp(Stamp(Stamp(17, c.Azimuth), c.Elevation), c.Distance);
                s = Stamp(Stamp(Stamp(s, c.Target.X), c.Target.Y), c.Target.Z);
                s = Stamp(Stamp(s, c.FieldOfView), c.Orthographic ? 1 : 0);
                s = Stamp(Stamp(s, Plot.Axes.XAxis.Min), Plot.Axes.XAxis.Max);
                s = Stamp(Stamp(s, Plot.Axes.YAxis.Min), Plot.Axes.YAxis.Max);
                return Stamp(Stamp(s, Plot.Axes.ZAxis.Min), Plot.Axes.ZAxis.Max);
            }
        }

        /// <summary>
        /// Fits the camera to the content at every render (keeping its rotation) until the view is moved by
        /// <see cref="Rotate"/>, <see cref="Pan"/> or <see cref="Zoom"/>. On by default, so a new axes frames its data.
        /// </summary>
        public bool AutoZoomOnRender { get { return autoZoomOnRender; } set { SetProperty(ref autoZoomOnRender, value); } }
        private bool autoZoomOnRender = true;

        /// <summary>The 3D axes that share this one's view direction (null if none): see <see cref="ShareView"/>.</summary>
        public AxesLink<Axes3D> SharedView { get; private set; }

        /// <summary>
        /// Shares the view direction (azimuth and elevation) with <paramref name="other"/> and the axes either already
        /// shares with: <paramref name="other"/> turns to this axes' view now, and rotating any of them turns all.
        /// </summary>
        public void ShareView(Axes3D other)
        {
            AxesLink<Axes3D> link = AxesLink<Axes3D>.Merge(SharedView, other.SharedView, this, other);
            foreach (Axes3D m in link.Members) m.SharedView = link;
            PushView();
        }

        private void PushView()
        {
            if (SharedView == null) return;
            foreach (Axes3D m in SharedView.Members)
            {
                if (m == this) continue;
                m.Plot.Camera.Azimuth = Plot.Camera.Azimuth;
                m.Plot.Camera.Elevation = Plot.Camera.Elevation;
            }
        }

        // before the first frame the camera has not been fitted yet: fit it, so that a view change starts from it
        private void EnsureFitted()
        {
            if (!AutoZoomOnRender) return;
            Plot.AutoZoom();
            AutoZoomOnRender = false;
        }

        /// <inheritdoc/>
        public void Rotate(double azimuth, double elevation)
        {
            EnsureFitted();
            Plot3D.Camera camera = Plot.Camera;
            if (camera.Snap && camera.SnapAngle > 0)
            {
                // the drag moves an unrounded angle, kept here while the camera stays where the last step put it;
                // the camera takes it rounded to the step (Camera.Snap)
                if (camera.Azimuth != snappedAzimuth || camera.Elevation != snappedElevation)
                {
                    rawAzimuth = camera.Azimuth;
                    rawElevation = camera.Elevation;
                }
                rawAzimuth += azimuth;
                rawElevation = Math.Max(-90, Math.Min(90, rawElevation + elevation));
                camera.Azimuth = camera.SnapToStep(rawAzimuth);
                camera.Elevation = camera.SnapToStep(rawElevation);
                snappedAzimuth = camera.Azimuth;
                snappedElevation = camera.Elevation;
            }
            else camera.Orbit(azimuth, elevation);
            AutoZoomOnRender = false;
            PushView();
        }

        private double rawAzimuth, rawElevation, snappedAzimuth = float.NaN, snappedElevation = float.NaN;

        /// <summary>
        /// Turns the camera to <paramref name="azimuth"/> and <paramref name="elevation"/> (degrees), keeping its zoom and
        /// target; views shared with other axes follow.
        /// </summary>
        public void SetOrientation(double azimuth, double elevation)
        {
            EnsureFitted();
            Plot.Camera.Azimuth = azimuth;
            Plot.Camera.Elevation = elevation;
            AutoZoomOnRender = false;
            PushView();
        }

        /// <summary>The target and the distance that center the axes box and fit it, seen from <paramref name="azimuth"/>, <paramref name="elevation"/>.</summary>
        internal void FittedView(double azimuth, double elevation, out System.Numerics.Vector3 target, out double distance)
        {
            EnsureFitted();
            Plot3D.Camera camera = Plot.Camera;
            double az = camera.Azimuth, el = camera.Elevation, d = camera.Distance;
            System.Numerics.Vector3 t = camera.Target;
            camera.Azimuth = azimuth;
            camera.Elevation = elevation;
            Plot.AutoZoom();
            target = camera.Target;
            distance = camera.Distance;
            camera.Azimuth = az;
            camera.Elevation = el;
            camera.Target = t;
            camera.Distance = d;
        }

        /// <summary>Moves the camera: its angles, target and distance; views shared with other axes follow.</summary>
        internal void SetCamera(double azimuth, double elevation, System.Numerics.Vector3 target, double distance)
        {
            EnsureFitted();
            Plot.Camera.Target = target;
            Plot.Camera.Distance = distance;
            SetOrientation(azimuth, elevation);
        }

        /// <inheritdoc/>
        public void Pan(float dx, float dy)
        {
            EnsureFitted();
            Plot.Camera.Pan(dx, dy, ViewHeight);
            AutoZoomOnRender = false;
        }

        /// <summary>Zooms in (<paramref name="factor"/> &gt; 1) or out, keeping the content under <paramref name="center"/> fixed.</summary>
        public void Zoom(double factor, Pixel center)
        {
            if (factor <= 0) return;
            EnsureFitted();
            Plot.Camera.Zoom((float)(1 / factor));
            // the content scales around the middle of the view: move it back so the point under the cursor stays put
            Pixel mid = LastRect.Center;
            float k = (float)(1 - factor);
            Plot.Camera.Pan((center.X - mid.X) * k, (center.Y - mid.Y) * k, ViewHeight);
            AutoZoomOnRender = false;
        }

        /// <summary>Centers the view on <paramref name="rectangle"/> and zooms until its larger side fills the view.</summary>
        public void ZoomTo(PixelRect rectangle)
        {
            if (rectangle.Width < 1 || rectangle.Height < 1) return;
            EnsureFitted();
            Pixel mid = LastRect.Center, target = rectangle.Center;
            Plot.Camera.Pan(mid.X - target.X, mid.Y - target.Y, ViewHeight);
            double factor = System.Math.Min(LastRect.Width / rectangle.Width, LastRect.Height / rectangle.Height);
            Plot.Camera.Zoom((float)(1 / factor));
            AutoZoomOnRender = false;
        }

        /// <summary>Distance, in pixels, within which a click or the mouse reaches an item.</summary>
        public float HitTolerance { get { return hitTolerance; } set { SetProperty(ref hitTolerance, value); } }
        private float hitTolerance = 8;

        /// <inheritdoc/>
        public override HitTestResult HitTest(Pixel pixel, HitTestPurpose purpose = HitTestPurpose.Any)
        {
            if (float.IsNaN(pixel.X) || !LastRect.Contains(pixel) || !EnsureScene()) return null;
            Func<Plot3D.IPlottable3D, bool> filter;
            switch (purpose)
            {
                case HitTestPurpose.Select: filter = p => p is ISelectable && SelectionEnabled(p); break;
                case HitTestPurpose.Drag: filter = p => p is IDraggable; break;
                case HitTestPurpose.Highlight:
                    filter = p => p is IHighlightable || (p is Plot3D.Plottables.Plottable3DBase && ((Plot3D.Plottables.Plottable3DBase)p).IsHighlightEnabled);
                    break;
                // built-in plottables take part when something listens to their events (sphere.Clicked += ...)
                case HitTestPurpose.Click:
                    filter = p => p is IClickable && (!(p is Plot3D.Plottables.Plottable3DBase) || ((Plot3D.Plottables.Plottable3DBase)p).WantsClicks);
                    break;
                case HitTestPurpose.Hover:
                    filter = p => p is IHoverable && (!(p is Plot3D.Plottables.Plottable3DBase) || ((Plot3D.Plottables.Plottable3DBase)p).WantsHover);
                    break;
                default: filter = null; break;
            }
            return Plot.HitTest(ToLocal(pixel), HitTolerance, filter);   // the hit's pixels are viewport pixels
        }

        /// <inheritdoc/>
        public override void Select(HitTestResult hit, bool add)
        {
            Plot.Select(hit, add);
        }

        // hit tests need the scene of a frame: compute one (without drawing) if none has been drawn at this size yet
        internal bool EnsureScene()
        {
            int w = (int)System.Math.Round(LastRect.Width), h = (int)System.Math.Round(LastRect.Height);
            if (w < 1 || h < 1) return Plot.LastRender != null;
            if (Plot.LastRender != null && Plot.LastRender.Size.Width == w && Plot.LastRender.Size.Height == h) return true;
            Plot.RenderScreen(new Skia.Plot3D.SkiaBackend3D(), w, h);
            if (AutoZoomOnRender)
            {
                Plot.AutoZoom();
                Plot.RenderScreen(new Skia.Plot3D.SkiaBackend3D(), w, h);
            }
            return true;
        }

        // the built-in plottables select only when asked to (IsSelectionEnabled); a plottable of your own that
        // implements ISelectable has asked by doing so
        private static bool SelectionEnabled(object plottable)
        {
            var p = plottable as Plot3D.Plottables.Plottable3DBase;
            return p == null || p.IsSelectionEnabled;
        }

        /// <inheritdoc/>
        public override void ClearSelection()
        {
            Plot.ClearSelection();
        }

        /// <summary>Passes the rectangle to every plottable that can select a region (<see cref="ISelectableRegion"/>).</summary>
        public override void SelectRegion(PixelRect rectangle, bool deselect)
        {
            if (!EnsureScene()) return;
            var local = PrimitiveExtensions.Edges(rectangle.Left - LastRect.Left, rectangle.Top - LastRect.Top, rectangle.Right - LastRect.Left, rectangle.Bottom - LastRect.Top);
            foreach (object p in Plot.PlottableList)
            {
                var region = p as ISelectableRegion;
                if (region != null && SelectionEnabled(p)) region.SelectRegion(local, deselect);
            }
        }

        /// <inheritdoc/>
        public override void PreviewSelectRegion(PixelRect rectangle, bool deselect)
        {
            if (!EnsureScene()) return;
            var local = PrimitiveExtensions.Edges(rectangle.Left - LastRect.Left, rectangle.Top - LastRect.Top, rectangle.Right - LastRect.Left, rectangle.Bottom - LastRect.Top);
            foreach (object p in Plot.PlottableList)
            {
                var preview = p as ISelectionPreview;
                if (preview != null && SelectionEnabled(p)) preview.PreviewRegion(local, deselect);
            }
        }

        /// <inheritdoc/>
        public override void EndSelectionPreview()
        {
            foreach (object p in Plot.PlottableList)
            {
                var preview = p as ISelectionPreview;
                if (preview != null) preview.EndPreview();
            }
        }

        /// <summary>
        /// The figure pixel where the data point <paramref name="point"/> is drawn (NaN when it is behind the camera).
        /// </summary>
        public Pixel GetPixel(Coordinates3D point)
        {
            if (!EnsureScene()) return new Pixel(float.NaN, float.NaN);
            Pixel local;
            if (!Plot.Axes.Primary.TryGetPixel(point, out local)) return new Pixel(float.NaN, float.NaN);
            return new Pixel(local.X + LastRect.Left, local.Y + LastRect.Top);
        }

        /// <summary>Adds a 3D plottable and returns it (the same as <c>Plot.Add.Plottable</c>).</summary>
        public T Add<T>(T plottable) where T : Plot3D.IPlottable3D
        {
            return Plot.Add.Plottable(plottable);
        }

        /// <summary>Shows the axes from a preset direction.</summary>
        public void SetView(ViewPreset preset)
        {
            Plot.SetView(preset);
        }

        /// <inheritdoc/>
        public override bool Hover(HitTestResult hit)
        {
            bool changed = Plot.Hover(hit);
            foreach (object p in Plot.PlottableList)
            {
                var h = p as IHighlightable;   // user 3D plottables that draw their own highlight
                if (h == null) continue;
                HitTestResult mine = hit != null && hit.Plottable == p ? hit : null;
                if (h.Highlight != mine) { h.Highlight = mine; changed = true; }
            }
            return changed;
        }

        // the 3D plot works in pixels of its own viewport
        private Pixel ToLocal(Pixel figurePixel)
        {
            return new Pixel(figurePixel.X - LastRect.Left, figurePixel.Y - LastRect.Top);
        }

        private int ViewHeight { get { return (int)System.Math.Max(1, LastRect.Height); } }

        /// <summary>Fits the axis limits to the data and the camera to the axes.</summary>
        public void AutoScale()
        {
            Plot.AutoScale();
            Plot.AutoZoom();
        }
    }
}
