using System;
using System.Numerics;

namespace AtlasPlot.Plot3D
{
    /// <summary>
    /// Orbit camera, Z-up. It looks at <see cref="Target"/> in world space, where the data box is
    /// normalized to roughly [-1, 1]^3 (see <see cref="IAxes3D.GetWorldPosition"/>).
    /// </summary>
    public class Camera
    {
        /// <summary>Azimuth of the default view, in degrees.</summary>
        public const double DefaultAzimuth = -60;
        /// <summary>Elevation of the default view, in degrees.</summary>
        public const double DefaultElevation = 30;

        private double azimuth = DefaultAzimuth;

        /// <summary>
        /// Rotation around the Z axis, in degrees. Kept within <see cref="MinAzimuth"/> and <see cref="MaxAzimuth"/>
        /// when both are set.
        /// </summary>
        public double Azimuth
        {
            get { return azimuth; }
            set { azimuth = HasAzimuthLimits ? MathUtil.Clamp(value, minAzimuth, maxAzimuth) : value; }
        }

        private double elevation = DefaultElevation;

        /// <summary>
        /// Angle above the XY plane, in degrees. Kept within <see cref="MinElevation"/> and <see cref="MaxElevation"/>
        /// (never beyond ±89.9, to keep the up vector valid).
        /// </summary>
        public double Elevation
        {
            get { return elevation; }
            set
            {
                double lo = double.IsNaN(minElevation) ? -89.9 : Math.Max(minElevation, -89.9);
                double hi = double.IsNaN(maxElevation) ? 89.9 : Math.Min(maxElevation, 89.9);
                elevation = MathUtil.Clamp(value, lo, Math.Max(lo, hi));
            }
        }

        private double minElevation = -89.9, maxElevation = 89.9;
        private double minAzimuth = double.NaN, maxAzimuth = double.NaN;

        /// <summary>
        /// Lowest elevation the camera can reach, in degrees (default −89.9: no limit). 0 keeps the camera at or above
        /// the XY plane, so the data is never seen from below. Applies to mouse, touch, keyboard and code alike.
        /// </summary>
        public double MinElevation
        {
            get { return minElevation; }
            set { SetLimits(ref minElevation, value, ref maxElevation, false); Elevation = elevation; }
        }

        /// <summary>Highest elevation the camera can reach, in degrees (default 89.9: no limit).</summary>
        public double MaxElevation
        {
            get { return maxElevation; }
            set { SetLimits(ref maxElevation, value, ref minElevation, true); Elevation = elevation; }
        }

        /// <summary>
        /// Smallest azimuth, in degrees. Azimuth limits apply only when both <see cref="MinAzimuth"/> and
        /// <see cref="MaxAzimuth"/> are set (NaN, the default, means no limit). The azimuth is not wrapped: give the
        /// limits around the angles you use, such as −150 to 30 around the default −60.
        /// </summary>
        public double MinAzimuth
        {
            get { return minAzimuth; }
            set { SetLimits(ref minAzimuth, value, ref maxAzimuth, false); Azimuth = azimuth; }
        }

        /// <summary>Largest azimuth, in degrees (see <see cref="MinAzimuth"/>).</summary>
        public double MaxAzimuth
        {
            get { return maxAzimuth; }
            set { SetLimits(ref maxAzimuth, value, ref minAzimuth, true); Azimuth = azimuth; }
        }

        private bool HasAzimuthLimits { get { return !double.IsNaN(minAzimuth) && !double.IsNaN(maxAzimuth); } }

        /// <summary>Sets one limit; if it crosses the other one, the other one follows.</summary>
        private static void SetLimits(ref double limit, double value, ref double other, bool isMax)
        {
            if (double.IsInfinity(value)) value = double.NaN;
            limit = value;
            if (double.IsNaN(value) || double.IsNaN(other)) return;
            if (isMax ? other > value : other < value) other = value;
        }

        /// <summary>Removes every rotation limit.</summary>
        public void ClearRotationLimits()
        {
            minElevation = -89.9; maxElevation = 89.9;
            minAzimuth = double.NaN; maxAzimuth = double.NaN;
        }

        private double distance = 5;

        /// <summary>Distance from the eye to <see cref="Target"/>, in world units.</summary>
        public double Distance
        {
            get { return distance; }
            set { distance = MathUtil.Clamp(value, MinDistance, MaxDistance); }
        }

        /// <summary>
        /// Snaps interactive rotation (mouse drag, touch) to steps of <see cref="SnapAngle"/>: azimuth and elevation
        /// move to the nearest multiple of the step. The axis-aligned views are multiples of 90°, so with any step
        /// that divides 90 (15, 30, 45, 90) they are easy to land on: the top view (elevation 90°, along Z) and the
        /// XZ and YZ planes (elevation 0°, azimuth a multiple of 90°). Off by default.
        /// </summary>
        public bool Snap { get; set; }

        /// <summary>Step of <see cref="Snap"/>, in degrees (default 15). Zero or less disables snapping.</summary>
        public double SnapAngle { get; set; } = 15;

        /// <summary>The angle rounded to the nearest multiple of <see cref="SnapAngle"/>, if <see cref="Snap"/> is on.</summary>
        public double SnapToStep(double degrees)
        {
            if (!Snap || !(SnapAngle > 0)) return degrees;
            return Math.Round(degrees / SnapAngle) * SnapAngle;
        }

        /// <summary>Closest the camera can zoom, in units of the normalized scene.</summary>
        public double MinDistance { get; set; } = 0.05;
        /// <summary>Farthest the camera can zoom out, in units of the normalized scene.</summary>
        public double MaxDistance { get; set; } = 200;

        /// <summary>Vertical field of view, in degrees (also used to size the orthographic view).</summary>
        public double FieldOfView { get; set; } = 35;

        /// <summary>Orthographic projection (default). Set to false for perspective.</summary>
        public bool Orthographic { get; set; } = true;

        /// <summary>Point the camera orbits around, in world coordinates.</summary>
        public Vector3 Target { get; set; } = Vector3.Zero;

        /// <summary>Eye position in world coordinates.</summary>
        public Vector3 Eye
        {
            get
            {
                double az = Azimuth * Math.PI / 180;
                double el = Elevation * Math.PI / 180;
                var dir = new Vector3(
                    (float)(Math.Cos(el) * Math.Cos(az)),
                    (float)(Math.Cos(el) * Math.Sin(az)),
                    (float)Math.Sin(el));
                return Target + dir * (float)Distance;
            }
        }

        /// <summary>Unit vector from the eye to the target.</summary>
        public Vector3 Forward { get { return Vector3.Normalize(Target - Eye); } }
        /// <summary>Unit vector pointing to the right of the view.</summary>
        public Vector3 Right { get { return Vector3.Normalize(Vector3.Cross(Forward, Vector3.UnitZ)); } }
        /// <summary>Unit vector pointing up in the view.</summary>
        public Vector3 Up { get { return Vector3.Cross(Right, Forward); } }

        /// <summary>The view matrix (world to camera).</summary>
        internal Matrix4x4 GetViewMatrix()
        {
            return MathUtil.LookAt(Eye, Target, Vector3.UnitZ);
        }

        /// <summary>The projection matrix (camera to clip space) for a viewport of the given width/height.</summary>
        internal Matrix4x4 GetProjectionMatrix(float aspectRatio)
        {
            float fov = (float)(FieldOfView * Math.PI / 180);
            float distance = (float)Distance;
            if (Orthographic)
            {
                float height = 2f * distance * (float)Math.Tan(fov / 2);
                return MathUtil.Orthographic(height * aspectRatio, height, -distance - 50f, distance + 50f);
            }
            return MathUtil.PerspectiveFieldOfView(fov, aspectRatio, 0.01f, 500f);
        }

        /// <summary>World units covered by one pixel at the target depth.</summary>
        internal double WorldUnitsPerPixel(int viewportHeight)
        {
            return 2 * Distance * Math.Tan(FieldOfView * Math.PI / 360) / Math.Max(1, viewportHeight);
        }

        /// <summary>Turns the camera around the target by <paramref name="azimuth"/> and <paramref name="elevation"/> degrees; the elevation stays within ±90°.</summary>
        public void Orbit(double azimuth, double elevation)
        {
            Azimuth += azimuth;
            Elevation += elevation;
        }

        /// <summary>Moves the target in the screen plane by (<paramref name="dx"/>, <paramref name="dy"/>) pixels of a viewport <paramref name="viewportHeight"/> pixels high. Positive dx drags the scene to the right.</summary>
        public void Pan(double dx, double dy, int viewportHeight)
        {
            float k = (float)WorldUnitsPerPixel(viewportHeight);
            Target += (-(float)dx * Right + (float)dy * Up) * k;
        }

        /// <summary>Multiplies the distance by <paramref name="factor"/> (&lt; 1 zooms in).</summary>
        public void Zoom(double factor)
        {
            Distance *= factor;
        }

        /// <summary>
        /// Auto-zoom: re-centers on the world origin and chooses the distance so that a sphere of radius
        /// <paramref name="boundingRadius"/> (the normalized data box) fits the view. Keeps the rotation.
        /// </summary>
        internal void FitToBox(float boundingRadius)
        {
            Target = Vector3.Zero;
            Distance = boundingRadius / Math.Sin(FieldOfView * Math.PI / 360) * 1.05;
        }

        /// <summary>
        /// Auto-zoom for a box with the given world half-extents centered at the origin. Orthographic views fit the
        /// box's projection (tight framing for XY/XZ/YZ views); perspective views fit its bounding sphere.
        /// </summary>
        internal void FitToBox(Vector3 halfExtents, float aspectRatio, float margin = 1.35f)
        {
            if (!Orthographic)
            {
                FitToBox(halfExtents.Length());
                return;
            }

            Target = Vector3.Zero;
            Vector3 right = Right, up = Up;
            float halfWidth = 0, halfHeight = 0;
            for (int i = 0; i < 8; i++)
            {
                var corner = new Vector3(
                    (i & 1) == 0 ? -halfExtents.X : halfExtents.X,
                    (i & 2) == 0 ? -halfExtents.Y : halfExtents.Y,
                    (i & 4) == 0 ? -halfExtents.Z : halfExtents.Z);
                halfWidth = Math.Max(halfWidth, Math.Abs(Vector3.Dot(corner, right)));
                halfHeight = Math.Max(halfHeight, Math.Abs(Vector3.Dot(corner, up)));
            }

            // margin leaves room around the box for tick labels and axis titles
            float half = Math.Max(halfHeight, halfWidth / Math.Max(aspectRatio, 0.1f)) * margin;
            Distance = half / Math.Tan(FieldOfView * Math.PI / 360);
        }

        /// <summary>Sets the orientation; the projection (<see cref="Orthographic"/>) is left unchanged.</summary>
        public void SetView(ViewPreset preset)
        {
            switch (preset)
            {
                case ViewPreset.XY: Azimuth = -90; Elevation = 89.9; break;
                case ViewPreset.XZ: Azimuth = -90; Elevation = 0; break;
                case ViewPreset.YZ: Azimuth = 0; Elevation = 0; break;
                default: Azimuth = DefaultAzimuth; Elevation = DefaultElevation; break;
            }
        }

        /// <summary>
        /// Distance that means "zoom 1" in <see cref="AxesFillMode.StretchToFill"/>: the box exactly fills the plot area.
        /// Zooming changes <see cref="Distance"/>; the extra magnification is ReferenceDistance / Distance.
        /// </summary>
        internal const double StretchReferenceDistance = 5;

        /// <summary>Magnification on top of the stretch-to-fill fit.</summary>
        internal double StretchZoom { get { return StretchReferenceDistance / Distance; } }

        /// <summary>Restores the default orientation and target (distance is set by <see cref="FitToBox(float)"/>).</summary>
        public void Reset()
        {
            SetView(ViewPreset.Isometric);
            Target = Vector3.Zero;
        }
    }
}
