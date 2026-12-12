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
        public const float DefaultAzimuth = -60f;
        /// <summary>Elevation of the default view, in degrees.</summary>
        public const float DefaultElevation = 30f;

        private float azimuth = DefaultAzimuth;

        /// <summary>
        /// Rotation around the Z axis, in degrees. Kept within <see cref="MinAzimuth"/> and <see cref="MaxAzimuth"/>
        /// when both are set.
        /// </summary>
        public float Azimuth
        {
            get { return azimuth; }
            set { azimuth = HasAzimuthLimits ? MathUtil.Clamp(value, minAzimuth, maxAzimuth) : value; }
        }

        private float elevation = DefaultElevation;

        /// <summary>
        /// Angle above the XY plane, in degrees. Kept within <see cref="MinElevation"/> and <see cref="MaxElevation"/>
        /// (never beyond ±89.9, to keep the up vector valid).
        /// </summary>
        public float Elevation
        {
            get { return elevation; }
            set
            {
                float lo = float.IsNaN(minElevation) ? -89.9f : Math.Max(minElevation, -89.9f);
                float hi = float.IsNaN(maxElevation) ? 89.9f : Math.Min(maxElevation, 89.9f);
                elevation = MathUtil.Clamp(value, lo, Math.Max(lo, hi));
            }
        }

        private float minElevation = -89.9f, maxElevation = 89.9f;
        private float minAzimuth = float.NaN, maxAzimuth = float.NaN;

        /// <summary>
        /// Lowest elevation the camera can reach, in degrees (default −89.9: no limit). 0 keeps the camera at or above
        /// the XY plane, so the data is never seen from below. Applies to mouse, touch, keyboard and code alike.
        /// </summary>
        public float MinElevation
        {
            get { return minElevation; }
            set { SetLimits(ref minElevation, value, ref maxElevation, false); Elevation = elevation; }
        }

        /// <summary>Highest elevation the camera can reach, in degrees (default 89.9: no limit).</summary>
        public float MaxElevation
        {
            get { return maxElevation; }
            set { SetLimits(ref maxElevation, value, ref minElevation, true); Elevation = elevation; }
        }

        /// <summary>
        /// Smallest azimuth, in degrees. Azimuth limits apply only when both <see cref="MinAzimuth"/> and
        /// <see cref="MaxAzimuth"/> are set (NaN, the default, means no limit). The azimuth is not wrapped: give the
        /// limits around the angles you use, such as −150 to 30 around the default −60.
        /// </summary>
        public float MinAzimuth
        {
            get { return minAzimuth; }
            set { SetLimits(ref minAzimuth, value, ref maxAzimuth, false); Azimuth = azimuth; }
        }

        /// <summary>Largest azimuth, in degrees (see <see cref="MinAzimuth"/>).</summary>
        public float MaxAzimuth
        {
            get { return maxAzimuth; }
            set { SetLimits(ref maxAzimuth, value, ref minAzimuth, true); Azimuth = azimuth; }
        }

        private bool HasAzimuthLimits { get { return !float.IsNaN(minAzimuth) && !float.IsNaN(maxAzimuth); } }

        /// <summary>Sets one limit; if it crosses the other one, the other one follows.</summary>
        private static void SetLimits(ref float limit, float value, ref float other, bool isMax)
        {
            if (float.IsInfinity(value)) value = float.NaN;
            limit = value;
            if (float.IsNaN(value) || float.IsNaN(other)) return;
            if (isMax ? other > value : other < value) other = value;
        }

        /// <summary>Removes every rotation limit.</summary>
        public void ClearRotationLimits()
        {
            minElevation = -89.9f; maxElevation = 89.9f;
            minAzimuth = float.NaN; maxAzimuth = float.NaN;
        }

        private float distance = 5f;

        /// <summary>Distance from the eye to <see cref="Target"/>, in world units.</summary>
        public float Distance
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
        public float SnapAngle { get; set; } = 15f;

        /// <summary>The angle rounded to the nearest multiple of <see cref="SnapAngle"/>, if <see cref="Snap"/> is on.</summary>
        public float SnapToStep(float degrees)
        {
            if (!Snap || !(SnapAngle > 0)) return degrees;
            return (float)(Math.Round(degrees / SnapAngle) * SnapAngle);
        }

        /// <summary>Closest the camera can zoom, in units of the normalized scene.</summary>
        public float MinDistance { get; set; } = 0.05f;
        /// <summary>Farthest the camera can zoom out, in units of the normalized scene.</summary>
        public float MaxDistance { get; set; } = 200f;

        /// <summary>Vertical field of view, in degrees (also used to size the orthographic view).</summary>
        public float FieldOfView { get; set; } = 35f;

        /// <summary>Orthographic projection (default). Set to false for perspective.</summary>
        public bool Orthographic { get; set; } = true;

        /// <summary>Point the camera orbits around, in world coordinates.</summary>
        public Vector3 Target { get; set; } = Vector3.Zero;

        /// <summary>Eye position in world coordinates.</summary>
        public Vector3 Eye
        {
            get
            {
                float az = MathUtil.DegreesToRadians(Azimuth);
                float el = MathUtil.DegreesToRadians(Elevation);
                var dir = new Vector3(
                    (float)(Math.Cos(el) * Math.Cos(az)),
                    (float)(Math.Cos(el) * Math.Sin(az)),
                    (float)Math.Sin(el));
                return Target + dir * Distance;
            }
        }

        /// <summary>Unit vector from the eye to the target.</summary>
        public Vector3 Forward { get { return Vector3.Normalize(Target - Eye); } }
        /// <summary>Unit vector pointing to the right of the view.</summary>
        public Vector3 Right { get { return Vector3.Normalize(Vector3.Cross(Forward, Vector3.UnitZ)); } }
        /// <summary>Unit vector pointing up in the view.</summary>
        public Vector3 Up { get { return Vector3.Cross(Right, Forward); } }

        /// <summary>The view matrix (world to camera).</summary>
        public Matrix4x4 GetViewMatrix()
        {
            return MathUtil.LookAt(Eye, Target, Vector3.UnitZ);
        }

        /// <summary>The projection matrix (camera to clip space) for a viewport of the given width/height.</summary>
        public Matrix4x4 GetProjectionMatrix(float aspectRatio)
        {
            float fov = MathUtil.DegreesToRadians(FieldOfView);
            if (Orthographic)
            {
                float height = 2f * Distance * (float)Math.Tan(fov / 2);
                return MathUtil.Orthographic(height * aspectRatio, height, -Distance - 50f, Distance + 50f);
            }
            return MathUtil.PerspectiveFieldOfView(fov, aspectRatio, 0.01f, 500f);
        }

        /// <summary>World units covered by one pixel at the target depth.</summary>
        public float WorldUnitsPerPixel(int viewportHeightPx)
        {
            float fov = MathUtil.DegreesToRadians(FieldOfView);
            return 2f * Distance * (float)Math.Tan(fov / 2) / Math.Max(1, viewportHeightPx);
        }

        /// <summary>Turns the camera around the target by the given degrees; the elevation stays within ±90°.</summary>
        public void Orbit(float deltaAzimuthDeg, float deltaElevationDeg)
        {
            Azimuth += deltaAzimuthDeg;
            Elevation += deltaElevationDeg;
        }

        /// <summary>Moves the target in the screen plane. Positive dx drags the scene to the right.</summary>
        public void Pan(float dxPx, float dyPx, int viewportHeightPx)
        {
            float k = WorldUnitsPerPixel(viewportHeightPx);
            Target += (-dxPx * Right + dyPx * Up) * k;
        }

        /// <summary>Multiplies the distance by <paramref name="factor"/> (&lt; 1 zooms in).</summary>
        public void Zoom(float factor)
        {
            Distance *= factor;
        }

        /// <summary>
        /// Auto-zoom: re-centers on the world origin and chooses the distance so that a sphere of radius
        /// <paramref name="boundingRadius"/> (the normalized data box) fits the view. Keeps the rotation.
        /// </summary>
        public void FitToBox(float boundingRadius)
        {
            Target = Vector3.Zero;
            float fov = MathUtil.DegreesToRadians(FieldOfView);
            Distance = boundingRadius / (float)Math.Sin(fov / 2) * 1.05f;
        }

        /// <summary>
        /// Auto-zoom for a box with the given world half-extents centered at the origin. Orthographic views fit the
        /// box's projection (tight framing for XY/XZ/YZ views); perspective views fit its bounding sphere.
        /// </summary>
        public void FitToBox(Vector3 halfExtents, float aspectRatio, float margin = 1.35f)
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
            float fov = MathUtil.DegreesToRadians(FieldOfView);
            Distance = half / (float)Math.Tan(fov / 2);
        }

        /// <summary>Sets the orientation; the projection (<see cref="Orthographic"/>) is left unchanged.</summary>
        public void SetView(ViewPreset preset)
        {
            switch (preset)
            {
                case ViewPreset.XY: Azimuth = -90f; Elevation = 89.9f; break;
                case ViewPreset.XZ: Azimuth = -90f; Elevation = 0f; break;
                case ViewPreset.YZ: Azimuth = 0f; Elevation = 0f; break;
                default: Azimuth = DefaultAzimuth; Elevation = DefaultElevation; break;
            }
        }

        /// <summary>
        /// Distance that means "zoom 1" in <see cref="AxesFillMode.StretchToFill"/>: the box exactly fills the plot area.
        /// Zooming changes <see cref="Distance"/>; the extra magnification is ReferenceDistance / Distance.
        /// </summary>
        public const float StretchReferenceDistance = 5f;

        /// <summary>Magnification on top of the stretch-to-fill fit.</summary>
        public float StretchZoom { get { return StretchReferenceDistance / Distance; } }

        /// <summary>Restores the default orientation and target (distance is set by <see cref="FitToBox(float)"/>).</summary>
        public void Reset()
        {
            SetView(ViewPreset.Isometric);
            Target = Vector3.Zero;
        }
    }
}
