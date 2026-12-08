using System;
using System.Numerics;

namespace Plot3D
{
    /// <summary>
    /// Orbit camera, Z-up. It looks at <see cref="Target"/> in world space, where the data box is
    /// normalized to roughly [-1, 1]^3 (see <see cref="Axes3D.GetDataToWorld"/>).
    /// </summary>
    public class Camera
    {
        public const float DefaultAzimuth = -60f;
        public const float DefaultElevation = 30f;

        /// <summary>Rotation around the Z axis, in degrees.</summary>
        public float Azimuth { get; set; } = DefaultAzimuth;

        private float elevation = DefaultElevation;

        /// <summary>Angle above the XY plane, in degrees. Clamped to (-89.9, 89.9) to keep the up vector valid.</summary>
        public float Elevation
        {
            get { return elevation; }
            set { elevation = MathUtil.Clamp(value, -89.9f, 89.9f); }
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

        public float MinDistance { get; set; } = 0.05f;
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

        public Vector3 Forward { get { return Vector3.Normalize(Target - Eye); } }
        public Vector3 Right { get { return Vector3.Normalize(Vector3.Cross(Forward, Vector3.UnitZ)); } }
        public Vector3 Up { get { return Vector3.Cross(Right, Forward); } }

        public Matrix4x4 GetViewMatrix()
        {
            return MathUtil.LookAt(Eye, Target, Vector3.UnitZ);
        }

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

        /// <summary>Restores the default orientation and target (distance is set by <see cref="FitToBox"/>).</summary>
        public void Reset()
        {
            SetView(ViewPreset.Isometric);
            Target = Vector3.Zero;
        }
    }
}
