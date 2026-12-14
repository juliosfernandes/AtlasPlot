using System.Numerics;

namespace AtlasPlot.Plot3D
{
    /// <summary>
    /// Immutable snapshot of the camera for one frame, available as <see cref="RenderPack.Camera"/>.
    /// Renderables use it to adapt to the viewpoint (e.g. which box faces are behind the data,
    /// which edge carries the axis labels, back-to-front sorting). All vectors are in world space,
    /// where every axes box is centered at the origin.
    /// </summary>
    public sealed class CameraState
    {
        /// <summary>A copy of <paramref name="camera"/>'s current state.</summary>
        internal CameraState(Camera camera)
        {
            Position = camera.Eye;
            Target = camera.Target;
            Forward = camera.Forward;
            Right = camera.Right;
            Up = camera.Up;
            Azimuth = camera.Azimuth;
            Elevation = camera.Elevation;
            Distance = camera.Distance;
            FieldOfView = camera.FieldOfView;
            Orthographic = camera.Orthographic;
        }

        /// <summary>Eye position (world).</summary>
        public Vector3 Position { get; private set; }
        /// <summary>The point the camera looks at.</summary>
        public Vector3 Target { get; private set; }

        /// <summary>Unit vector from the eye towards the target.</summary>
        public Vector3 Forward { get; private set; }

        /// <summary>Screen-right direction (world).</summary>
        public Vector3 Right { get; private set; }

        /// <summary>Screen-up direction (world).</summary>
        public Vector3 Up { get; private set; }

        /// <summary>Azimuth, in degrees.</summary>
        public double Azimuth { get; private set; }
        /// <summary>Elevation, in degrees.</summary>
        public double Elevation { get; private set; }
        /// <summary>Distance from the eye to the target.</summary>
        public double Distance { get; private set; }
        /// <summary>Vertical field of view of the perspective projection, in degrees.</summary>
        public double FieldOfView { get; private set; }
        /// <summary>True for an orthographic projection.</summary>
        public bool Orthographic { get; private set; }

        /// <summary>Distance from the eye to a world point (for back-to-front sorting).</summary>
        public float DistanceTo(Vector3 worldPoint) { return (worldPoint - Position).Length(); }

        /// <summary>
        /// Direction from which a world point is seen: for orthographic projection it is -Forward everywhere,
        /// for perspective it points from the point towards the eye.
        /// </summary>
        public Vector3 DirectionToViewer(Vector3 worldPoint)
        {
            if (Orthographic) return -Forward;
            Vector3 d = Position - worldPoint;
            return d.LengthSquared() > 0 ? Vector3.Normalize(d) : -Forward;
        }

        /// <summary>True if a face with outward normal <paramref name="worldNormal"/> at <paramref name="worldPoint"/> faces the camera.</summary>
        public bool IsFacing(Vector3 worldPoint, Vector3 worldNormal)
        {
            return Vector3.Dot(worldNormal, DirectionToViewer(worldPoint)) > 0;
        }
    }
}
