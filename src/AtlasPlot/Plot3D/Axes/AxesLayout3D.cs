using System;
using System.Numerics;
using Pixel = ScottPlot.Pixel;

namespace AtlasPlot.Plot3D
{
    /// <summary>
    /// Which faces of the axis box are "back" (panes and grid) and "front" (axis lines with labels)
    /// for the current camera. Like matplotlib's mplot3d, panes go on the three faces farthest from the
    /// eye so they never hide the data.
    /// </summary>
    public sealed class AxesLayout3D
    {
        private AxesLayout3D() { }

        /// <summary>The axis limits the layout was computed for.</summary>
        public AxisLimits3D Limits { get; private set; }

        /// <summary>X of the back YZ pane (the side of the box farthest from the camera).</summary>
        public double BackX { get; private set; }
        /// <summary>Y of the back XZ pane.</summary>
        public double BackY { get; private set; }
        /// <summary>Z of the back XY pane (the floor seen from above, the top seen from below).</summary>
        public double BackZ { get; private set; }
        /// <summary>X of the front edges, which carry the Y labels.</summary>
        public double FrontX { get; private set; }
        /// <summary>Y of the front edges, which carry the X labels.</summary>
        public double FrontY { get; private set; }

        /// <summary>X, Y of the vertical edge that carries the Z labels.</summary>
        public double ZEdgeX { get; private set; }
        /// <summary>Y of the vertical edge that carries the Z labels.</summary>
        public double ZEdgeY { get; private set; }

        /// <summary>Camera is on the +X side of the box center (so the X back pane is at XMin).</summary>
        public bool IsCameraOnPositiveX { get; private set; }

        /// <summary>Camera is on the +Y side of the box center (so the Y back pane is at YMin).</summary>
        public bool IsCameraOnPositiveY { get; private set; }

        /// <summary>Camera is above the box center (so the floor pane is at ZMin).</summary>
        public bool IsCameraAbove { get; private set; }

        /// <summary>Computes the layout of <paramref name="axes"/> for its current scene. Requires real limits.</summary>
        internal static AxesLayout3D Compute(IAxes3D axes)
        {
            AxisLimits3D l = axes.GetLimits();
            // Only the camera's direction (its octant) decides which faces are at the back, never where the eye is:
            // panning moves the target and the eye with it, and a close perspective eye can sit beside the box, yet
            // the same azimuth and elevation must always give the same panes.
            Vector3 eye = axes.Scene.ViewDirection;   // unit vector from the target towards the camera
            // a level camera (elevation 0, give or take rounding) counts as above: the X and Y labels go to the top
            // edges only when the camera looks from below
            bool above = eye.Z > -1e-6f;

            var layout = new AxesLayout3D
            {
                Limits = l,
                IsCameraOnPositiveX = eye.X > 0,
                IsCameraOnPositiveY = eye.Y > 0,
                IsCameraAbove = above,
                BackX = eye.X > 0 ? l.XMin : l.XMax,
                BackY = eye.Y > 0 ? l.YMin : l.YMax,
                BackZ = above ? l.ZMin : l.ZMax,
            };
            layout.FrontX = eye.X > 0 ? l.XMax : l.XMin;
            layout.FrontY = eye.Y > 0 ? l.YMax : l.YMin;

            // Z labels go on one of the two "side" vertical edges: the one further left on screen, unless the labeled
            // X or Y edge that meets it at the bottom (top, seen from below) corner looks almost along it, as when the
            // camera looks along X or Y, or close in perspective: the two columns of labels would then overlap.
            var left = new Coordinates3D(layout.FrontX, layout.BackY, 0);   // meets the Y axis edge
            var right = new Coordinates3D(layout.BackX, layout.FrontY, 0);  // meets the X axis edge
            double zMid = (l.ZMin + l.ZMax) / 2;
            Pixel a, b;
            if (axes.TryGetPixel(new Coordinates3D(right.X, right.Y, zMid), out b)
                && axes.TryGetPixel(new Coordinates3D(left.X, left.Y, zMid), out a) && b.X < a.X)
            {
                Coordinates3D swap = left;
                left = right;
                right = swap;
            }
            bool leftClear = IsClear(axes, layout, left), rightClear = IsClear(axes, layout, right);
            Coordinates3D edge = leftClear || !rightClear ? left : right;
            layout.ZEdgeX = edge.X;
            layout.ZEdgeY = edge.Y;
            return layout;
        }

        /// <summary>
        /// The smallest angle on screen, in degrees, between a Z edge and the labeled X or Y edge it meets, under which
        /// their tick labels run into each other.
        /// </summary>
        private const double MinCornerAngle = 40;

        /// <summary>
        /// True when the Z edge at <paramref name="edge"/> (X, Y) is not drawn almost along the labeled X or Y edge that
        /// meets it at the back Z (or when that edge is too short on screen to carry labels).
        /// </summary>
        private static bool IsClear(IAxes3D axes, AxesLayout3D layout, Coordinates3D edge)
        {
            AxisLimits3D l = layout.Limits;
            var corner = new Coordinates3D(edge.X, edge.Y, layout.BackZ);
            var zEnd = new Coordinates3D(edge.X, edge.Y, layout.BackZ == l.ZMin ? l.ZMax : l.ZMin);
            // the Y axis edge (at FrontX) or the X axis edge (at FrontY): it runs along the other horizontal axis
            Coordinates3D axisEnd = edge.X == layout.FrontX
                ? new Coordinates3D(edge.X, edge.Y == l.YMin ? l.YMax : l.YMin, layout.BackZ)
                : new Coordinates3D(edge.X == l.XMin ? l.XMax : l.XMin, edge.Y, layout.BackZ);
            Pixel c, z, e;
            if (!axes.TryGetPixel(corner, out c) || !axes.TryGetPixel(zEnd, out z) || !axes.TryGetPixel(axisEnd, out e)) return true;
            Pixel u = z - c, v = e - c;
            double lu = u.Length(), lv = v.Length();
            if (lu < 1 || lv < 0.12 * lu) return true;   // a Z or an axis seen end-on carries no labels
            // a much longer axis spreads its labels: only its first one is near the corner
            if (lv > 4 * lu) return true;
            double cos = Math.Abs(u.X * v.X + u.Y * v.Y) / (lu * lv);
            return cos < Math.Cos(MinCornerAngle * Math.PI / 180);
        }
    }
}
