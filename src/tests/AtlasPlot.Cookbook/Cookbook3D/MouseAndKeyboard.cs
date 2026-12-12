using System;
using System.Collections.Generic;
using System.Numerics;
using AtlasPlot.Plot3D.Interactivity;
using AtlasPlot.Plot3D.Interactivity.UserActionResponses;
using AtlasPlot.Interactivity.UserActions;
using AtlasPlot.Plot3D.Plottables;
using AtlasPlot.Plot3D;
using AtlasPlot.Interactivity;

namespace AtlasPlot.Cookbook.Pages
{
    [CookbookCategory(24, "3d-interaction", "3D: Mouse and keyboard", "The default mouse bindings are only a starting list: remap buttons, add selection, lock rotation, or write your own responses, such as dragging data. Each recipe shows the code to run on your control's Plot3DInputProcessor; try them in the demos.")]
    public static class MouseAndKeyboard
    {
        [Recipe("Rotate with the left button", "Remap the defaults (right drag rotates, middle drag pans) to left drag rotates, right drag zooms and double-click autoscales, as in ScottPlot and MATLAB.")]
        public static void LeftButtonRotates(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            var surface = plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 49, 49);
            surface.ShowEdges = true;
            plot.Axes.ApplyStyle(AxesStyle.Matlab);

            // In an app: run the lambda's body on controlPlot.Plot3DInputProcessor (or AvaPlot3D / Plot3DView's)
            RecipeInteractions.Configure(plot, input =>
            {
                var responses = input.UserActionResponses;
                responses.RemoveAll(r => r is MouseDragRotate);
                responses.Add(new MouseDragRotate(StandardMouseButtons.Left));
                responses.Add(new MouseDragZoom(StandardMouseButtons.Right));
                responses.Add(new DoubleClickAutoScale(StandardMouseButtons.Left));
            });
        }

        [Recipe("Click to select", "SingleClickSelect puts selection on the left button (Ctrl adds to it, Esc clears it); hover highlights what a click would pick.")]
        public static void ClickToSelect(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            var rand = new Random(3);
            for (int k = 0; k < 3; k++)
            {
                int n = 40;
                var xs = new double[n];
                var ys = new double[n];
                var zs = new double[n];
                for (int i = 0; i < n; i++)
                {
                    xs[i] = 2 * k + rand.NextDouble();
                    ys[i] = rand.NextDouble() * 3;
                    zs[i] = rand.NextDouble() * 2;
                }
                var cloud = plot.Add.ScatterPoints(xs, ys, zs);
                cloud.MarkerSize = 9;
                cloud.IsHighlightEnabled = true;
                cloud.LegendText = "group " + (k + 1);
            }
            plot.Legend.IsVisible = true;

            RecipeInteractions.Configure(plot, input =>
                input.UserActionResponses.Add(new SingleClickSelect(StandardMouseButtons.Left)));
        }

        [Recipe("Lock the rotation", "For a map seen from above, remove MouseDragRotate: pan and zoom still work, and the view never tilts.")]
        public static void LockRotation(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            var surface = plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 80, 80);
            surface.IsLit = false;
            plot.Add.Colorbar(surface, "z");
            plot.SetView(ViewPreset.XY);

            RecipeInteractions.Configure(plot, input =>
            {
                input.UserActionResponses.RemoveAll(r => r is MouseDragRotate);
                input.UserActionResponses.Add(new MouseDragPan(StandardMouseButtons.Left));   // pan with either button
            });
        }

        [Recipe("Probe the surface from the XY plane", "Over the XY panel, a cross follows the mouse on that plane, a dashed line rises to the surface and the cross is projected onto the surface as two profiles. Over the surface, the same lines start from the point under the cursor (projected down to the plane) and a box shows its coordinates. Elsewhere, nothing is drawn.")]
        public static void XYProbe(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            Func<double, double, double> f = SampleData.Peaks;
            var surface = plot.Add.Function(f, -3, 3, -3, 3, 49, 49);
            surface.Opacity = 0.75f;                    // the vertical line and the cross show through the surface

            var probe = new XYProbe(plot, surface, f);  // adds its (hidden) lines and label to the plot
            plot.Axes.SetLimits(-3, 3, -3, 3, -8, 9);   // after adding everything: fixed limits, never rescaled
            probe.MoveTo(plot, 0.6, -1.2, true);        // initial position (for this figure); the mouse moves it

            // In an app: controlPlot.Plot3DInputProcessor.UserActionResponses.Insert(0, probe);
            RecipeInteractions.Add(plot, probe);
        }

        [Recipe("Your own response: click to mark a point", "A response is one class with Execute: here a left click on the surface adds a marker and its coordinates at the nearest node.")]
        public static void ClickToMark(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            var surface = plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 31, 31);
            plot.Add.Annotation("Left-click the surface to mark points", Alignment.UpperLeft);

            RecipeInteractions.Add(plot, new ClickToMarkPoint(surface));
        }

        [Recipe("Drag a vertex up and down", "Press on a node with the left button and drag: its z follows the mouse, so the vertex stays under the cursor (along the screen direction of the Z axis). The right button still rotates.")]
        public static void VertexZ(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            var surface = plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 21, 21);
            surface.ShowMarkers(MarkerShape.FilledCircle, 5);    // show the nodes you can grab
            surface.IsHighlightEnabled = true;                   // ring on the node under the mouse
            surface.ColormapRange = new CoordinateRange(-8, 8);  // colors do not shift while editing
            plot.Axes.SetLimitsZ(-10, 10);                       // fixed limits: the view does not rescale mid-drag
            plot.Add.Colorbar(surface, "z");

            // In an app: controlPlot.Plot3DInputProcessor.UserActionResponses.Insert(0, new DragVertexZ(surface));
            RecipeInteractions.Add(plot, new DragVertexZ(surface));
        }

        [Recipe("Move objects", "Press on the cube, the pyramid or the sphere with the left button and drag it across the floor: the point you grabbed stays under the cursor. Hold Shift to lift or lower it instead.")]
        public static void MoveObjects(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            var cube = Shapes3D.Box(plot, new Coordinates3D(-2.2, -1.5, 0), new Coordinates3D(-0.8, -0.1, 1.4), new Color(31, 119, 180));
            var pyramid = Shapes3D.Pyramid(plot, new Coordinates3D(1.6, -1.2, 0), 1.6, 1.8, new Color(255, 127, 14));
            var sphere = plot.Add.Sphere(new Coordinates3D(0.2, 1.8, 0.9), 0.9, 32, 20);
            sphere.SolidColor = new Color(44, 160, 44);
            sphere.ShowEdges = false;

            plot.Axes.SetLimits(-4, 4, -4, 4, 0, 3);
            plot.Axes.EqualScale = true;                       // a cube looks like a cube

            // In an app: controlPlot.Plot3DInputProcessor.UserActionResponses.Insert(0, new DragObjects(cube, pyramid, new[] { sphere }));
            RecipeInteractions.Add(plot, new DragObjects(cube, pyramid, new[] { sphere }));
        }
    }

    /// <summary>
    /// Probes a surface z = f(x, y) from the XY panel of the axes box: a cross on that plane, a dashed vertical line
    /// between the plane and the surface, and the cross projected onto the surface (the profiles z(x, y0) and
    /// z(x0, y)). With the mouse over empty space on the panel the cross is under the cursor; over the surface, the
    /// point under the cursor is projected down to the panel and a box in the corner shows its coordinates. Hidden
    /// over other plottables, outside the panel, and when the mouse leaves the control.
    /// </summary>
    public class XYProbe : IUserActionResponse
    {
        private const int N = 200;   // samples per profile
        private readonly Surface3D surface;
        private readonly Func<double, double, double> f;
        private readonly Scatter3D crossX, crossY, vertical, profileX, profileY;
        private readonly Scatter3D[] lines;
        private readonly Annotation label;

        public XYProbe(Plot plot, Surface3D surface, Func<double, double, double> f)
        {
            this.surface = surface;
            this.f = f;
            crossX = Line(plot, 2, Colors.Black);
            crossY = Line(plot, 2, Colors.Black);
            vertical = Line(plot, 2, Colors.Black);
            vertical.LineStyle.Pattern = LinePattern.Dashed;
            profileX = Line(plot, N, Colors.Red);
            profileY = Line(plot, N, Colors.Red);
            lines = new[] { crossX, crossY, vertical, profileX, profileY };
            label = plot.Add.Annotation("", Alignment.UpperRight);
            label.IsVisible = false;
        }

        private static Scatter3D Line(Plot plot, int n, Color color)
        {
            var s = plot.Add.ScatterLine(new double[n], new double[n], new double[n]);
            s.LineColor = color;
            s.LineWidth = 2;
            s.MarkerStyle.IsVisible = false;
            s.IsVisible = false;
            return s;
        }

        public ResponseInfo Execute(Plot plot, IUserAction action, KeyboardState keys)
        {
            if (action is MouseLeave) return Hide();
            var move = action as MouseMove;
            if (move == null) return ResponseInfo.NoActionRequired;   // buttons, wheel and keys are for others

            // The probe's own lines always pass under the cursor: hide them before hit testing (hidden plottables
            // are skipped), then show them again only where the probe applies.
            bool wasVisible = label.IsVisible || crossX.IsVisible;
            SetVisible(false, false);
            ResponseInfo nothing = wasVisible ? ResponseInfo.Refresh : ResponseInfo.NoActionRequired;
            CoordinateRange xr = plot.Axes.XAxis.Range, yr = plot.Axes.YAxis.Range;

            // Surface3D hit tests its nodes, so the tolerance must cover the on-screen spacing of the grid
            HitTestResult hit = plot.HitTest(move.Pixel, 12);
            if (hit != null && hit.Plottable != surface) return nothing;    // over something else
            if (hit != null)
            {
                // The front-most surface point under the cursor. The node the hit test returns is not enough: with
                // a translucent surface nothing is occluded, so it may lie on the far side of a peak, and both
                // sides project onto the same pixel.
                double sx, sy;
                if (ScreenMath.FrontPointOnGrid(plot, surface.Xs, surface.Ys, f, move.Pixel, out sx, out sy))
                {
                    MoveTo(plot, sx, sy, true);
                    return ResponseInfo.Refresh;
                }
                // a node was near, but the cursor is off the surface: treat it as empty space
            }

            double z0 = PlaneZ(plot);
            double px, py;
            if (!ScreenMath.SolveOnSurface(plot, (x, y) => new Coordinates3D(x, y, z0),
                    (xr.Min + xr.Max) / 2, (yr.Min + yr.Max) / 2, move.Pixel, out px, out py)
                || px < xr.Min || px > xr.Max || py < yr.Min || py > yr.Max)
                return nothing;                                          // outside the XY panel
            MoveTo(plot, px, py, false);
            return ResponseInfo.Refresh;
        }

        /// <summary>Shows the probe at (x, y); with <paramref name="onSurface"/>, also the coordinates box.</summary>
        public void MoveTo(Plot plot, double x, double y, bool onSurface)
        {
            CoordinateRange xr = plot.Axes.XAxis.Range, yr = plot.Axes.YAxis.Range;
            double z0 = PlaneZ(plot), z = f(x, y);
            double lift = 0.003 * plot.Axes.ZAxis.Range.Span;          // keeps the profiles just above the surface
            Set(crossX, 0, xr.Min, y, z0); Set(crossX, 1, xr.Max, y, z0);
            Set(crossY, 0, x, yr.Min, z0); Set(crossY, 1, x, yr.Max, z0);
            Set(vertical, 0, x, y, z); Set(vertical, 1, x, y, z0);      // from the surface down to the plane
            for (int i = 0; i < N; i++)
            {
                double t = i / (N - 1.0);
                double xi = xr.Min + t * xr.Span, yi = yr.Min + t * yr.Span;
                Set(profileX, i, xi, y, f(xi, y) + lift);
                Set(profileY, i, x, yi, f(x, yi) + lift);
            }
            foreach (Scatter3D s in lines) s.Invalidate();
            label.Text = string.Format("x = {0:0.000}   y = {1:0.000}   z = {2:0.000}", x, y, z);
            SetVisible(true, onSurface);
        }

        private ResponseInfo Hide()
        {
            if (!label.IsVisible && !crossX.IsVisible) return ResponseInfo.NoActionRequired;
            SetVisible(false, false);
            return ResponseInfo.Refresh;
        }

        private void SetVisible(bool lineVisible, bool labelVisible)
        {
            foreach (Scatter3D s in lines) s.IsVisible = lineVisible;
            label.IsVisible = labelVisible;
        }

        /// <summary>The XY panel is the floor of the box seen from above, and its top seen from below.</summary>
        private static double PlaneZ(Plot plot)
        {
            CoordinateRange zr = plot.Axes.ZAxis.Range;
            return plot.Camera.Elevation < 0 ? zr.Max : zr.Min;
        }

        private static void Set(Scatter3D s, int i, double x, double y, double z)
        {
            s.Xs[i] = x;
            s.Ys[i] = y;
            s.Zs[i] = z;
        }

        public void ResetState(Plot plot) { }
    }

    /// <summary>A left click (press and release without moving) on the surface adds a marker and a coordinate label.</summary>
    public class ClickToMarkPoint : IUserActionResponse
    {
        private readonly IPlottable3D target;
        private Pixel down;
        private bool pressed;

        public ClickToMarkPoint(IPlottable3D target) { this.target = target; }

        public ResponseInfo Execute(Plot plot, IUserAction action, KeyboardState keys)
        {
            var button = action as IMouseButtonAction;
            if (button == null || button.Button != StandardMouseButtons.Left) return ResponseInfo.NoActionRequired;
            if (button.IsPressed) { pressed = true; down = button.Pixel; return ResponseInfo.NoActionRequired; }
            if (!pressed) return ResponseInfo.NoActionRequired;
            pressed = false;
            if (Math.Abs(button.Pixel.X - down.X) > 3 || Math.Abs(button.Pixel.Y - down.Y) > 3) return ResponseInfo.NoActionRequired;

            HitTestResult hit = plot.HitTest(button.Pixel, 8);
            if (hit == null || hit.Plottable != target) return ResponseInfo.NoActionRequired;
            Coordinates3D p = hit.Coordinates;
            var marker = plot.Add.ScatterPoints(new[] { p.X }, new[] { p.Y }, new[] { p.Z }, Colors.Red);
            marker.MarkerSize = 10;
            plot.Add.Text(string.Format("({0:0.00}, {1:0.00}, {2:0.00})", p.X, p.Y, p.Z), p.X, p.Y, p.Z);
            return ResponseInfo.Refresh;
        }

        public void ResetState(Plot plot) { pressed = false; }
    }

    /// <summary>
    /// Drags the z of the <see cref="Surface3D"/> node under the mouse. The node keeps the screen position the cursor
    /// had relative to it when pressed, measured along the screen direction of the Z axis.
    /// </summary>
    public class DragVertexZ : IUserActionResponse
    {
        private readonly Surface3D surface;
        private int i = -1, j;
        private Pixel grabOffset;

        public DragVertexZ(Surface3D surface) { this.surface = surface; }

        public ResponseInfo Execute(Plot plot, IUserAction action, KeyboardState keys)
        {
            var button = action as IMouseButtonAction;
            if (button != null && button.Button == StandardMouseButtons.Left)
            {
                if (button.IsPressed)
                {
                    HitTestResult hit = plot.HitTest(button.Pixel, 10);
                    if (hit == null || hit.Plottable != surface) return ResponseInfo.NoActionRequired;  // not ours: let others respond
                    i = hit.Index / surface.Ys.Length;
                    j = hit.Index % surface.Ys.Length;
                    Pixel node;
                    plot.TryGetPixel(Node(surface.Zs[i, j]), out node);
                    grabOffset = new Pixel(button.Pixel.X - node.X, button.Pixel.Y - node.Y);
                    return ResponseInfo.RefreshPrimary;   // primary: every action goes to us until the button is released
                }
                if (i < 0) return ResponseInfo.NoActionRequired;
                i = -1;
                return ResponseInfo.Refresh;              // not primary any more: the other responses work again
            }

            var mouse = action as IMouseAction;
            if (i < 0 || mouse == null) return ResponseInfo.NoActionRequired;
            var target = new Pixel(mouse.Pixel.X - grabOffset.X, mouse.Pixel.Y - grabOffset.Y);
            surface.Zs[i, j] = ScreenMath.SolveAlongZ(plot, Node, surface.Zs[i, j], target);
            surface.Invalidate();
            return ResponseInfo.RefreshPrimary;
        }

        public void ResetState(Plot plot) { i = -1; }

        private Coordinates3D Node(double z) { return new Coordinates3D(surface.Xs[i], surface.Ys[j], z); }
    }

    /// <summary>
    /// Moves groups of <see cref="ParametricSurface3D"/> (an object made of several faces) by dragging any of them.
    /// The grabbed point slides on the horizontal plane through it and stays under the cursor; with Shift it moves
    /// along Z.
    /// </summary>
    public class DragObjects : IUserActionResponse
    {
        private readonly List<ParametricSurface3D[]> objects = new List<ParametricSurface3D[]>();
        private ParametricSurface3D[] dragged;
        private Coordinates3D grab;   // the grabbed point, moved along with the object

        public DragObjects(params ParametricSurface3D[][] objects) { this.objects.AddRange(objects); }

        public ResponseInfo Execute(Plot plot, IUserAction action, KeyboardState keys)
        {
            var button = action as IMouseButtonAction;
            if (button != null && button.Button == StandardMouseButtons.Left)
            {
                if (button.IsPressed)
                {
                    HitTestResult hit = plot.HitTest(button.Pixel, 4);
                    dragged = hit == null ? null : objects.Find(o => Array.IndexOf(o, hit.Plottable) >= 0);
                    if (dragged == null) return ResponseInfo.NoActionRequired;
                    grab = hit.Coordinates;              // the point on the face under the cursor
                    return ResponseInfo.RefreshPrimary;
                }
                if (dragged == null) return ResponseInfo.NoActionRequired;
                dragged = null;
                return ResponseInfo.Refresh;
            }

            var mouse = action as IMouseAction;
            if (dragged == null || mouse == null) return ResponseInfo.NoActionRequired;

            Coordinates3D moved;
            if (keys.IsPressed(StandardKeys.Shift))
            {
                double z = ScreenMath.SolveAlongZ(plot, v => new Coordinates3D(grab.X, grab.Y, v), grab.Z, mouse.Pixel);
                moved = new Coordinates3D(grab.X, grab.Y, z);
            }
            else if (!ScreenMath.SolveOnHorizontalPlane(plot, grab, mouse.Pixel, out moved))
                return ResponseInfo.RefreshPrimary;      // looking along the plane: no well-defined position

            double dx = moved.X - grab.X, dy = moved.Y - grab.Y, dz = moved.Z - grab.Z;
            foreach (ParametricSurface3D face in dragged)
            {
                for (int a = 0; a < face.Nu; a++)
                    for (int b = 0; b < face.Nv; b++)
                    {
                        face.Xs[a, b] += dx;
                        face.Ys[a, b] += dy;
                        face.Zs[a, b] += dz;
                    }
                face.Invalidate();
            }
            grab = moved;
            return ResponseInfo.RefreshPrimary;
        }

        public void ResetState(Plot plot) { dragged = null; }
    }

    /// <summary>Screen-space solvers built on <see cref="Plot.TryGetPixel"/> (exact for orthographic views).</summary>
    public static class ScreenMath
    {
        /// <summary>
        /// The z for which <paramref name="point"/>(z) projects closest to <paramref name="target"/>, moving only
        /// along the screen direction of the Z axis. Keeps <paramref name="z"/> when Z points at the viewer.
        /// </summary>
        public static double SolveAlongZ(Plot plot, Func<double, Coordinates3D> point, double z, Pixel target)
        {
            double h = Step(plot.Axes.ZAxis.Range);
            for (int k = 0; k < 3; k++)   // one step is exact in orthographic projection; a few more for perspective
            {
                Pixel p0, p1;
                if (!plot.TryGetPixel(point(z), out p0) || !plot.TryGetPixel(point(z + h), out p1)) break;
                double ux = (p1.X - p0.X) / h, uy = (p1.Y - p0.Y) / h, len2 = ux * ux + uy * uy;
                if (len2 < 1e-9) break;
                z += ((target.X - p0.X) * ux + (target.Y - p0.Y) * uy) / len2;
            }
            return z;
        }

        /// <summary>
        /// The point of the surface z = f(x, y), sampled on the grid <paramref name="xs"/> × <paramref name="ys"/>, that
        /// projects onto <paramref name="target"/> and is nearest the camera. Every grid cell whose projection contains
        /// the pixel gives a candidate (refined with Newton's method); the one with the smallest depth wins.
        /// </summary>
        public static bool FrontPointOnGrid(Plot plot, double[] xs, double[] ys, Func<double, double, double> f,
            Pixel target, out double x, out double y)
        {
            x = y = double.NaN;
            int nx = xs.Length, ny = ys.Length;
            var px = new float[nx, ny];
            var py = new float[nx, ny];
            var ok = new bool[nx, ny];
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < ny; j++)
                {
                    Pixel p;
                    ok[i, j] = plot.TryGetPixel(new Coordinates3D(xs[i], ys[j], f(xs[i], ys[j])), out p);
                    px[i, j] = p.X;
                    py[i, j] = p.Y;
                }

            Matrix4x4 toClip = plot.Axes.Primary.DataToClip;
            double bestDepth = double.MaxValue;
            Func<double, double, Coordinates3D> point = (u, v) => new Coordinates3D(u, v, f(u, v));
            for (int i = 0; i + 1 < nx; i++)
                for (int j = 0; j + 1 < ny; j++)
                {
                    if (!ok[i, j] || !ok[i + 1, j] || !ok[i, j + 1] || !ok[i + 1, j + 1]) continue;
                    // the cell as two triangles: (i,j) (i+1,j) (i+1,j+1) and (i,j) (i+1,j+1) (i,j+1)
                    for (int t = 0; t < 2; t++)
                    {
                        int bi = i + 1, bj = t == 0 ? j : j + 1, ci = t == 0 ? i + 1 : i, cj = j + 1;
                        double w1, w2;
                        if (!Barycentric(target, px[i, j], py[i, j], px[bi, bj], py[bi, bj], px[ci, cj], py[ci, cj], out w1, out w2))
                            continue;
                        double u0 = xs[i] + w1 * (xs[bi] - xs[i]) + w2 * (xs[ci] - xs[i]);
                        double v0 = ys[j] + w1 * (ys[bj] - ys[j]) + w2 * (ys[cj] - ys[j]);
                        double u, v;
                        if (!SolveOnSurface(plot, point, u0, v0, target, out u, out v)) { u = u0; v = v0; }
                        if (u < xs[0] || u > xs[nx - 1] || v < ys[0] || v > ys[ny - 1]) continue;
                        Vector4 clip = Vector4.Transform(new Vector4((float)u, (float)v, (float)f(u, v), 1f), toClip);
                        double depth = clip.Z / clip.W;   // smaller is nearer the camera
                        if (depth < bestDepth) { bestDepth = depth; x = u; y = v; }
                    }
                }
            return bestDepth < double.MaxValue;
        }

        private static bool Barycentric(Pixel p, float ax, float ay, float bx, float by, float cx, float cy, out double w1, out double w2)
        {
            double d = (bx - ax) * (double)(cy - ay) - (cx - ax) * (double)(by - ay);
            w1 = w2 = 0;
            if (Math.Abs(d) < 1e-9) return false;
            w1 = ((p.X - ax) * (double)(cy - ay) - (cx - ax) * (double)(p.Y - ay)) / d;
            w2 = ((bx - ax) * (double)(p.Y - ay) - (p.X - ax) * (double)(by - ay)) / d;
            return w1 >= 0 && w2 >= 0 && w1 + w2 <= 1;
        }

        /// <summary>
        /// The (x, y) for which <paramref name="point"/>(x, y), a plane or a surface z = f(x, y), projects onto
        /// <paramref name="target"/>; Newton's method from (x0, y0) on the 2×2 screen Jacobian.
        /// </summary>
        public static bool SolveOnSurface(Plot plot, Func<double, double, Coordinates3D> point, double x0, double y0,
            Pixel target, out double x, out double y)
        {
            double hx = Step(plot.Axes.XAxis.Range), hy = Step(plot.Axes.YAxis.Range);
            x = x0;
            y = y0;
            for (int k = 0; k < 8; k++)
            {
                Pixel p, px, py;
                if (!plot.TryGetPixel(point(x, y), out p)
                    || !plot.TryGetPixel(point(x + hx, y), out px)
                    || !plot.TryGetPixel(point(x, y + hy), out py)) return false;
                double a = (px.X - p.X) / hx, b = (py.X - p.X) / hy;
                double c = (px.Y - p.Y) / hx, d = (py.Y - p.Y) / hy;
                double det = a * d - b * c;
                if (Math.Abs(det) < 1e-9) return false;   // looking along the plane or the surface
                double ex = target.X - p.X, ey = target.Y - p.Y;
                if (ex * ex + ey * ey < 0.01) return true; // within 0.1 px
                x += (d * ex - b * ey) / det;
                y += (a * ey - c * ex) / det;
            }
            Pixel last;
            return plot.TryGetPixel(point(x, y), out last)
                && Math.Abs(last.X - target.X) < 1 && Math.Abs(last.Y - target.Y) < 1;
        }

        /// <summary>The point of the horizontal plane through <paramref name="start"/> that projects onto <paramref name="target"/>.</summary>
        public static bool SolveOnHorizontalPlane(Plot plot, Coordinates3D start, Pixel target, out Coordinates3D result)
        {
            double hx = Step(plot.Axes.XAxis.Range), hy = Step(plot.Axes.YAxis.Range);
            double x = start.X, y = start.Y;
            result = start;
            for (int k = 0; k < 3; k++)   // Newton on the 2×2 screen Jacobian
            {
                Pixel p, px, py;
                if (!plot.TryGetPixel(new Coordinates3D(x, y, start.Z), out p)
                    || !plot.TryGetPixel(new Coordinates3D(x + hx, y, start.Z), out px)
                    || !plot.TryGetPixel(new Coordinates3D(x, y + hy, start.Z), out py)) return false;
                double a = (px.X - p.X) / hx, b = (py.X - p.X) / hy;
                double c = (px.Y - p.Y) / hx, d = (py.Y - p.Y) / hy;
                double det = a * d - b * c;
                if (Math.Abs(det) < 1e-6) return false;
                double ex = target.X - p.X, ey = target.Y - p.Y;
                x += (d * ex - b * ey) / det;
                y += (a * ey - c * ex) / det;
            }
            result = new Coordinates3D(x, y, start.Z);
            return true;
        }

        private static double Step(CoordinateRange range)
        {
            double span = range.Span;
            return span > 0 && !double.IsNaN(span) ? span * 1e-3 : 1e-3;
        }
    }

    /// <summary>Flat-shaded solids: one <see cref="ParametricSurface3D"/> per face, so edges stay sharp.</summary>
    public static class Shapes3D
    {
        public static ParametricSurface3D[] Box(Plot plot, Coordinates3D min, Coordinates3D max, Color color)
        {
            double x0 = min.X, y0 = min.Y, z0 = min.Z, x1 = max.X, y1 = max.Y, z1 = max.Z;
            return new[]
            {
                Quad(plot, color, x0, y0, z0, x1, y0, z0, x1, y1, z0, x0, y1, z0),   // bottom
                Quad(plot, color, x0, y0, z1, x1, y0, z1, x1, y1, z1, x0, y1, z1),   // top
                Quad(plot, color, x0, y0, z0, x1, y0, z0, x1, y0, z1, x0, y0, z1),   // front
                Quad(plot, color, x0, y1, z0, x1, y1, z0, x1, y1, z1, x0, y1, z1),   // back
                Quad(plot, color, x0, y0, z0, x0, y1, z0, x0, y1, z1, x0, y0, z1),   // left
                Quad(plot, color, x1, y0, z0, x1, y1, z0, x1, y1, z1, x1, y0, z1),   // right
            };
        }

        public static ParametricSurface3D[] Pyramid(Plot plot, Coordinates3D baseCenter, double size, double height, Color color)
        {
            double h = size / 2, cx = baseCenter.X, cy = baseCenter.Y, z = baseCenter.Z, tz = z + height;
            var faces = new List<ParametricSurface3D>
            {
                Quad(plot, color, cx - h, cy - h, z, cx + h, cy - h, z, cx + h, cy + h, z, cx - h, cy + h, z),   // base
            };
            double[,] corners = { { -h, -h }, { h, -h }, { h, h }, { -h, h } };
            for (int k = 0; k < 4; k++)
            {
                int n = (k + 1) % 4;
                faces.Add(Quad(plot, color,
                    cx + corners[k, 0], cy + corners[k, 1], z, cx + corners[n, 0], cy + corners[n, 1], z,
                    cx, cy, tz, cx, cy, tz));                                                                  // side (apex twice)
            }
            return faces.ToArray();
        }

        private static ParametricSurface3D Quad(Plot plot, Color color, params double[] p)
        {
            // corners in order around the face (x, y, z each): grid rows (c0 c1) and (c3 c2)
            var xs = new[,] { { p[0], p[3] }, { p[9], p[6] } };
            var ys = new[,] { { p[1], p[4] }, { p[10], p[7] } };
            var zs = new[,] { { p[2], p[5] }, { p[11], p[8] } };
            var face = plot.Add.ParametricSurface(xs, ys, zs);
            face.SolidColor = color;
            face.ShowEdges = true;
            face.EdgeLineStyle.Color = new Color(0, 0, 0, 140);
            return face;
        }
    }

    /// <summary>
    /// Mouse responses a recipe wants installed. A recipe only receives a <see cref="Plot"/>, while responses belong to
    /// the control, so the demos call <see cref="Apply"/> after creating a recipe's plot.
    /// </summary>
    public static class RecipeInteractions
    {
        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Plot, List<IUserActionResponse>> Table =
            new System.Runtime.CompilerServices.ConditionalWeakTable<Plot, List<IUserActionResponse>>();

        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Plot, List<Action<Plot3DInputProcessor>>> Setups =
            new System.Runtime.CompilerServices.ConditionalWeakTable<Plot, List<Action<Plot3DInputProcessor>>>();

        /// <summary>Puts a response first in line (it sees every action before the defaults).</summary>
        public static void Add(Plot plot, IUserActionResponse response)
        {
            Table.GetOrCreateValue(plot).Add(response);
        }

        /// <summary>Any change to the control's responses, applied after the defaults are restored.</summary>
        public static void Configure(Plot plot, Action<Plot3DInputProcessor> setup)
        {
            Setups.GetOrCreateValue(plot).Add(setup);
        }

        /// <summary>Restores the default responses, then puts the plot's own responses first.</summary>
        public static void Apply(Plot plot, Plot3DInputProcessor input)
        {
            input.RestoreDefaults();
            List<Action<Plot3DInputProcessor>> setups;
            if (Setups.TryGetValue(plot, out setups))
                foreach (Action<Plot3DInputProcessor> setup in setups) setup(input);
            List<IUserActionResponse> responses;
            if (!Table.TryGetValue(plot, out responses)) return;
            for (int k = responses.Count - 1; k >= 0; k--) input.UserActionResponses.Insert(0, responses[k]);
        }
    }
}
