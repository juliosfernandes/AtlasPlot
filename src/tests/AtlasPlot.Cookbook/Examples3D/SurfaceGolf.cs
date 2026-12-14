using System;
using System.Numerics;
using AtlasPlot.Animations;
using ScottPlot.Colormaps;
using AtlasPlot.Cookbook.Pages;
using AtlasPlot.Interactivity;
using AtlasPlot.Interactivity.Responses;
using AtlasPlot.Interactivity.UserActions;
using AtlasPlot.Plot3D;
using AtlasPlot.Plot3D.Plottables;
using Color = ScottPlot.Color;
using Colors = ScottPlot.Colors;
using Pixel = ScottPlot.Pixel;
using Alignment = ScottPlot.Alignment;

namespace AtlasPlot.Cookbook
{
    /// <summary>
    /// Golf on a surface z = f(x, y): press on the ball, pull back and let go; the farther you pull, the harder the
    /// shot. The ball rolls under gravity along the slopes, slows down by friction and bounces off the edges of the
    /// course. Three holes, each in a hollow of the surface; the strokes are counted.
    /// </summary>
    /// <remarks>
    /// One class plays both parts the controls need: an <see cref="Axes3DResponse"/> (the mouse or a finger aims and
    /// shoots) and an <see cref="IFrameUpdate"/> (the ball moves between frames, and asks for frames only while it
    /// moves). The ball is a sphere placed by its <see cref="Plottable3DBase.Transform"/>: moving it changes a matrix,
    /// not the mesh.
    /// </remarks>
    public class SurfaceGolf : Axes3DResponse, IFrameUpdate
    {
        // (start x, start y, hole x, hole y): each hole is in a hollow of the course
        private static readonly double[][] Holes =
        {
            new[] { 2.4, -2.4, 0.30, 0.32 },
            new[] { -2.5, 2.5, -1.35, 0.20 },
            new[] { 2.5, 2.5, 0.23, -1.63 },
        };

        private const double Radius = 0.13;        // of the ball, in x and y units
        private const double HoleRadius = 0.2;
        private const double Gravity = 9.8;
        private const double RollingFriction = 0.9; // deceleration, units/s²
        private const double Drag = 0.35;           // deceleration per unit of speed, 1/s
        private const double MaxPull = 2.0;         // a pull this long (x, y units) is the strongest shot
        private const double MaxSpeed = 7.0;

        private readonly Func<double, double, double> f;
        private readonly double xMin, xMax, yMin, yMax;
        private readonly ParametricSurface3D ball;
        private readonly Scatter3D aim, ring, pole, flag;
        private readonly Annotation status;
        private readonly float zStretch;   // z units per x unit on screen: the ball is drawn round

        private int hole, strokes, total;
        private double x, y, vx, vy;
        private bool aiming, rolling, sinking, holed;
        private double sinkStart, lastTime = double.NaN, shotX, shotY;

        /// <summary>A course on <paramref name="axes"/>: the surface z = f(x, y) over [-3, 3]², a ball, a hole and a flag.</summary>
        public SurfaceGolf(Axes3D axes, Func<double, double, double> f) : base(axes)
        {
            this.f = f;
            xMin = yMin = -3;
            xMax = yMax = 3;
            Plot plot = axes.Plot;

            Surface3D course = plot.Add.Function(f, xMin, xMax, yMin, yMax, 60, 60);
            course.Colormap = new Speed();
            ball = plot.Add.Sphere(new Coordinates3D(0, 0, 0), Radius, 24, 16);
            ball.SolidColor = Colors.White;
            ball.ShowEdges = false;
            ring = plot.Add.Scatter(new double[2], new double[2], new double[2], new Color(25, 25, 25));
            ring.LineWidth = 3;
            pole = plot.Add.Scatter(new double[2], new double[2], new double[2], new Color(240, 240, 240));
            pole.LineWidth = 2;
            flag = plot.Add.Scatter(new double[2], new double[2], new double[2], new Color(220, 30, 30));
            flag.LineWidth = 6;
            aim = plot.Add.Scatter(new double[2], new double[2], new double[2], new Color(255, 255, 255));
            aim.LineWidth = 3;
            aim.IsVisible = false;
            status = plot.Add.Annotation("", Alignment.UpperLeft);

            // fixed limits (the ball must not rescale the view) and a box with true proportions in x and y
            plot.Axes.SetLimits(xMin, xMax, yMin, yMax, -7, 9);
            plot.Axes.FillMode = AxesFillMode.Cube;
            plot.Axes.BoxAspect = new Vector3(1, 1, 0.6f);
            zStretch = (float)((16 / (2 * 0.6)) / (6 / 2.0));
            ball.Transform.Scale = new Vector3(1, 1, zStretch);
            plot.Camera.Azimuth = -60;
            plot.Camera.Elevation = 35;

            StartHole(0);
        }

        /// <summary>Strokes on the current hole.</summary>
        public int Strokes { get { return strokes; } }

        private double Ground(double px, double py) { return f(px, py); }

        private void StartHole(int index)
        {
            hole = index % Holes.Length;
            if (hole == 0) total = 0;
            double[] h = Holes[hole];
            x = h[0];
            y = h[1];
            vx = vy = 0;
            strokes = 0;
            rolling = sinking = holed = aiming = false;
            aim.IsVisible = false;

            // the hole: a dark ring on the ground; the flag: a pole and a pennant
            double hx = h[2], hy = h[3];
            const int n = 40;
            var rx = new double[n + 1];
            var ry = new double[n + 1];
            var rz = new double[n + 1];
            for (int k = 0; k <= n; k++)
            {
                double a = 2 * Math.PI * k / n;
                rx[k] = hx + HoleRadius * Math.Cos(a);
                ry[k] = hy + HoleRadius * Math.Sin(a);
                rz[k] = Ground(rx[k], ry[k]) + 0.03;
            }
            ring.SetData(rx, ry, rz);
            double z0 = Ground(hx, hy);
            pole.SetData(new[] { hx, hx }, new[] { hy, hy }, new[] { z0, z0 + 3.2 });
            flag.SetData(new[] { hx, hx + 0.45 }, new[] { hy, hy }, new[] { z0 + 3.2, z0 + 2.9 });
            PlaceBall();
            Say("Hole " + (hole + 1) + " of " + Holes.Length + ": press on the ball, pull back and let go.");
        }

        private void PlaceBall()
        {
            double z = Ground(x, y) + Radius * zStretch;
            if (sinking) z -= 2.5 * Radius * zStretch * Math.Min(1, (lastTime - sinkStart) / 0.4);
            ball.Transform.Translation = new Coordinates3D(x, y, z);
        }

        private void Say(string text) { status.Text = text; }

        /// <inheritdoc/>
        protected override InputResult Execute(Plot plot, IUserAction action, KeyboardState keys)
        {
            var button = action as IMouseButtonAction;
            if (button != null && button.Button == MouseButton.Left)
            {
                if (button.IsPressed)
                {
                    if (holed && !sinking) { StartHole(hole + 1); return InputResult.Done; }
                    if (rolling || sinking || !NearBall(plot, button.Pixel)) return InputResult.None;
                    aiming = true;
                    shotX = shotY = 0;
                    return InputResult.Primary;
                }
                if (!aiming) return InputResult.None;
                aiming = false;
                aim.IsVisible = false;
                double power = Math.Sqrt(shotX * shotX + shotY * shotY);
                if (power < 0.05) return InputResult.Redraw;   // a tap on the ball: no shot
                vx = shotX * MaxSpeed;
                vy = shotY * MaxSpeed;
                rolling = true;
                strokes++;
                lastTime = double.NaN;
                Say("Hole " + (hole + 1) + ": stroke " + strokes);
                return InputResult.Redraw;
            }

            var mouse = action as IMouseAction;
            if (!aiming || mouse == null) return InputResult.None;
            // the pull: from the ball to the pointer, on the horizontal plane through the ball; the shot goes the other way
            var center = new Coordinates3D(x, y, Ground(x, y));
            Coordinates3D under;
            if (!ScreenMath.SolveOnHorizontalPlane(plot, center, mouse.Pixel, out under)) return InputResult.Primary;
            double dx = x - under.X, dy = y - under.Y, length = Math.Sqrt(dx * dx + dy * dy);
            double strength = Math.Min(length, MaxPull) / MaxPull;   // 0 to 1
            shotX = length > 0 ? dx / length * strength : 0;
            shotY = length > 0 ? dy / length * strength : 0;
            ShowAim(strength);
            return InputResult.Primary;
        }

        // the direction and strength of the shot: a line ahead of the ball, longer and redder when stronger
        private void ShowAim(double strength)
        {
            double z = Ground(x, y) + Radius * zStretch;
            const double reach = 1.6;
            aim.SetData(new[] { x, x + shotX * reach }, new[] { y, y + shotY * reach }, new[] { z, z });
            aim.LineColor = new Color(255, (byte)(255 * (1 - strength)), (byte)(255 * (1 - strength)));
            aim.IsVisible = strength > 0.02;
            Say("Hole " + (hole + 1) + ": strength " + Math.Round(strength * 100) + "%");
        }

        private bool NearBall(Plot plot, Pixel pixel)
        {
            Pixel center, edge;
            var c = new Coordinates3D(x, y, Ground(x, y) + Radius * zStretch);
            if (!plot.TryGetPixel(c, out center)) return false;
            float radius = plot.TryGetPixel(new Coordinates3D(x + Radius, y, c.Z), out edge) ? edge.DistanceFrom(center) : 0;
            return pixel.DistanceFrom(center) <= Math.Max(28, radius + 16);   // generous: a finger is wider than the ball
        }

        /// <inheritdoc/>
        public bool Update(double time)
        {
            double dt = double.IsNaN(lastTime) ? 0 : Math.Min(0.05, time - lastTime);
            lastTime = time;
            if (sinking)
            {
                if (time - sinkStart >= 0.4)
                {
                    sinking = false;
                    total += strokes;
                    Say("In the hole in " + strokes + (strokes == 1 ? " stroke!" : " strokes!")
                        + (hole + 1 < Holes.Length ? " Click or tap for the next hole." : " Course done in " + total + ". Click or tap to play again."));
                }
                PlaceBall();
                return sinking;
            }
            if (!rolling) return false;

            const int steps = 4;
            double h = dt / steps;
            for (int s = 0; s < steps && rolling; s++) Step(h);
            if (InHole())   // rolling over it slowly enough, or come to rest in it
            {
                rolling = false;
                holed = sinking = true;
                sinkStart = time;
                double[] hh = Holes[hole];
                x = hh[2];
                y = hh[3];
            }
            PlaceBall();
            return true;
        }

        // one step of a ball on the surface: gravity along the slope, rolling friction and drag, edges that bounce
        private void Step(double h)
        {
            const double e = 1e-3;
            double gx = (Ground(x + e, y) - Ground(x - e, y)) / (2 * e);
            double gy = (Ground(x, y + e) - Ground(x, y - e)) / (2 * e);
            double k = Gravity / (1 + gx * gx + gy * gy);
            double ax = -k * gx, ay = -k * gy;
            double speed = Math.Sqrt(vx * vx + vy * vy);
            double slope = Math.Sqrt(ax * ax + ay * ay);
            if (speed < 0.06 && slope < 1.2)
            {
                // too slow to keep going and the ground too flat to start it again: the ball stops
                vx = vy = 0;
                rolling = false;
                if (!InHole()) Say("Hole " + (hole + 1) + ": stroke " + strokes + ". Shoot again.");
                return;
            }
            if (speed > 0)
            {
                ax -= (RollingFriction + Drag * speed) * vx / speed;
                ay -= (RollingFriction + Drag * speed) * vy / speed;
            }
            vx += ax * h;
            vy += ay * h;
            x += vx * h;
            y += vy * h;
            // the edges of the course: the ball bounces back, losing half its speed
            double r = Radius;
            if (x < xMin + r) { x = xMin + r; vx = Math.Abs(vx) * 0.5; }
            if (x > xMax - r) { x = xMax - r; vx = -Math.Abs(vx) * 0.5; }
            if (y < yMin + r) { y = yMin + r; vy = Math.Abs(vy) * 0.5; }
            if (y > yMax - r) { y = yMax - r; vy = -Math.Abs(vy) * 0.5; }
        }

        // over the hole and slow enough to drop in
        private bool InHole()
        {
            double[] h = Holes[hole];
            double dx = x - h[2], dy = y - h[3];
            return dx * dx + dy * dy < HoleRadius * HoleRadius && vx * vx + vy * vy < 2.5 * 2.5;
        }

        /// <inheritdoc/>
        protected override void Reset(Plot plot)
        {
            aiming = false;
            aim.IsVisible = false;
        }
    }
}
