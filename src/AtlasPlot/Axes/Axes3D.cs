namespace AtlasPlot
{
    /// <summary>
    /// A 3D Cartesian axes. Its content is built on <see cref="Plot"/>, the 3D plot that came from Plot3D:
    /// <c>axes.Plot.Add.Surface(...)</c>, its camera, axes, lighting and legend. Backends draw it in its rectangle of
    /// the figure: Skia (screen, PNG, SVG) and OpenGL.
    /// </summary>
    public class Axes3D : Axes, IRotatable, IPannable, IZoomable, IAutoScalable
    {
        public Axes3D()
        {
            Plot = new Plot3D.Plot();
        }

        /// <summary>The 3D plot that holds this axes' content: plottables, camera, axes, lighting, legend.</summary>
        public Plot3D.Plot Plot { get; private set; }

        public override CoordinateSystem CoordinateSystem { get { return CoordinateSystem.Cartesian3D; } }

        /// <summary>
        /// Fits the camera to the content at every render (keeping its rotation) until the view is moved by
        /// <see cref="Rotate"/>, <see cref="Pan"/> or <see cref="Zoom"/>. On by default, so a new axes frames its data.
        /// </summary>
        public bool AutoZoomOnRender { get; set; } = true;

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

        public void Rotate(double azimuth, double elevation)
        {
            Plot.Camera.Orbit((float)azimuth, (float)elevation);
            AutoZoomOnRender = false;
            PushView();
        }

        public void Pan(float dx, float dy)
        {
            Plot.Camera.Pan(dx, dy, (int)System.Math.Max(1, LastRect.Height));
            AutoZoomOnRender = false;
        }

        public void Zoom(double factor, Pixel center)
        {
            if (factor > 0) Plot.Camera.Zoom((float)(1 / factor));
            AutoZoomOnRender = false;
        }

        /// <summary>Fits the axis limits to the data and the camera to the axes.</summary>
        public void AutoScale()
        {
            Plot.AutoScale();
            Plot.AutoZoom();
        }
    }
}
