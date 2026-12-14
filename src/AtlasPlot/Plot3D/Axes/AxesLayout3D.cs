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

            var layout = new AxesLayout3D
            {
                Limits = l,
                IsCameraOnPositiveX = eye.X > 0,
                IsCameraOnPositiveY = eye.Y > 0,
                IsCameraAbove = eye.Z > 0,
                BackX = eye.X > 0 ? l.XMin : l.XMax,
                BackY = eye.Y > 0 ? l.YMin : l.YMax,
                BackZ = eye.Z > 0 ? l.ZMin : l.ZMax,
            };
            layout.FrontX = eye.X > 0 ? l.XMax : l.XMin;
            layout.FrontY = eye.Y > 0 ? l.YMax : l.YMin;

            // Z labels go on one of the two "side" vertical edges: the one further left on screen.
            layout.ZEdgeX = layout.FrontX;
            layout.ZEdgeY = layout.BackY;
            double zMid = (l.ZMin + l.ZMax) / 2;
            Pixel a, b;
            bool okA = axes.TryGetPixel(new Coordinates3D(layout.FrontX, layout.BackY, zMid), out a);
            bool okB = axes.TryGetPixel(new Coordinates3D(layout.BackX, layout.FrontY, zMid), out b);
            if (okA && okB && b.X < a.X)
            {
                layout.ZEdgeX = layout.BackX;
                layout.ZEdgeY = layout.FrontY;
            }
            return layout;
        }
    }
}
