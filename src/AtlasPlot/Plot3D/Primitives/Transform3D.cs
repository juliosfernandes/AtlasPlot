using System;
using System.Numerics;

namespace AtlasPlot.Plot3D
{
    /// <summary>
    /// Rigid placement of a plottable: where it is and how it is turned, without touching its data. The data stays in
    /// its own coordinates (the body frame); each point is drawn at
    /// <c>Pivot + Translation + Rotation · (Scale ⊙ (point − Pivot))</c>, then through <see cref="Parent"/> if there is one.
    /// Changing a transform costs nothing per vertex: GPU backends only receive a new matrix, so large meshes can be
    /// moved and rotated every frame.
    /// </summary>
    /// <remarks>
    /// The transform works in data units. Rotations keep shapes undistorted only when the axes have the same scale in
    /// X, Y and Z (equal spans with the default cube box, or a box aspect matching the spans).
    /// </remarks>
    public class Transform3D
    {
        /// <summary>This transform and its parents in double precision.</summary>
        internal Affine3D ToAffine()
        {
            Affine3D a = Affine3D.Create(Pivot, scale, Rotation, Translation);
            for (var t = parent; t != null; t = t.parent) a = a.Then(Affine3D.Create(t.Pivot, t.scale, t.Rotation, t.Translation));
            return a;
        }

        private Transform3D parent;
        private Vector3 scale = Vector3.One;

        /// <summary>Displacement of the whole body, in the parent's coordinates (data units without a parent).</summary>
        public Coordinates3D Translation { get; set; }

        /// <summary>Orientation (identity: as the data is). See <see cref="SetRotation(double, double, double)"/>.</summary>
        public Quaternion Rotation { get; set; } = Quaternion.Identity;

        /// <summary>
        /// Point of the data (body frame) that rotation and scale turn around, such as a center of gravity. Setting it
        /// alone moves nothing.
        /// </summary>
        public Coordinates3D Pivot { get; set; }

        /// <summary>
        /// Scale around the <see cref="Pivot"/> along each axis of the body frame, applied before the rotation:
        /// <c>new Vector3(1, 1, 2)</c> stretches the body along its own Z, <c>new Vector3(0.5f)</c> halves it.
        /// </summary>
        public Vector3 Scale
        {
            get { return scale; }
            set
            {
                if (!(value.X > 0 && value.Y > 0 && value.Z > 0) || float.IsInfinity(value.X + value.Y + value.Z))
                    throw new ArgumentOutOfRangeException(nameof(value), "Scale factors must be positive and finite.");
                scale = value;
            }
        }

        /// <summary>
        /// Transform this one is relative to (the body of a car relative to the car, for example). Moving the
        /// parent moves this one with it. Null: relative to the axes.
        /// </summary>
        public Transform3D Parent
        {
            get { return parent; }
            set
            {
                for (var t = value; t != null; t = t.parent)
                    if (ReferenceEquals(t, this)) throw new ArgumentException("A transform cannot be its own ancestor.", nameof(value));
                parent = value;
            }
        }

        /// <summary>True when this transform and its parents leave the data where it is.</summary>
        public bool IsIdentity
        {
            get
            {
                for (var t = this; t != null; t = t.parent)
                {
                    bool moved = t.Rotation != Quaternion.Identity || t.scale != Vector3.One
                        || t.Translation.X != 0 || t.Translation.Y != 0 || t.Translation.Z != 0;
                    if (moved) return false;
                }
                return true;
            }
        }

        /// <summary>
        /// Matrix from the body frame to data units, parents included (System.Numerics convention: row vectors,
        /// <c>Vector3.Transform(point, Matrix)</c>).
        /// </summary>
        public Matrix4x4 Matrix
        {
            get
            {
                Matrix4x4 m = LocalMatrix;
                for (var t = parent; t != null; t = t.parent) m *= t.LocalMatrix;
                return m;
            }
        }

        /// <summary>This transform alone, without the parents.</summary>
        public Matrix4x4 LocalMatrix
        {
            get
            {
                Matrix4x4 m = Matrix4x4.CreateTranslation(-(float)Pivot.X, -(float)Pivot.Y, -(float)Pivot.Z);
                if (scale != Vector3.One) m *= Matrix4x4.CreateScale(scale);
                if (Rotation != Quaternion.Identity) m *= Matrix4x4.CreateFromQuaternion(Quaternion.Normalize(Rotation));
                m *= Matrix4x4.CreateTranslation((float)(Pivot.X + Translation.X), (float)(Pivot.Y + Translation.Y), (float)(Pivot.Z + Translation.Z));
                return m;
            }
        }

        /// <summary>Converts a point of the data (body frame) to data units on the axes.</summary>
        public Coordinates3D Apply(Coordinates3D point)
        {
            if (IsIdentity) return point;
            return ToAffine().Apply(point);
        }

        /// <summary>Converts a point in data units on the axes back to the body frame.</summary>
        public Coordinates3D ApplyInverse(Coordinates3D point)
        {
            if (IsIdentity) return point;
            Affine3D inverse;
            return ToAffine().TryInvert(out inverse) ? inverse.Apply(point) : point;
        }

        /// <summary>Limits of the body-frame box <paramref name="limits"/> once transformed (all 8 corners).</summary>
        public AxisLimits3D Apply(AxisLimits3D limits)
        {
            if (!limits.IsReal || IsIdentity) return limits;
            Affine3D m = ToAffine();
            var result = AxisLimits3D.NoLimits;
            for (int k = 0; k < 8; k++)
            {
                var corner = new Vector3d(
                    (k & 1) == 0 ? limits.XMin : limits.XMax,
                    (k & 2) == 0 ? limits.YMin : limits.YMax,
                    (k & 4) == 0 ? limits.ZMin : limits.ZMax);
                Vector3d p = m.Apply(corner);
                result = result.Expanded(p.X, p.Y, p.Z);
            }
            return result;
        }

        /// <summary>
        /// Sets <see cref="Rotation"/> from angles in degrees about the axes X (roll), Y (pitch) and Z (yaw), applied
        /// in that order about the fixed axes (equivalently: yaw, then pitch, then roll about the body's own axes).
        /// Right-handed: with the nose along +X, a positive pitch lowers it towards −Z and a positive yaw turns it
        /// towards +Y.
        /// </summary>
        public void SetRotation(double rollDegrees, double pitchDegrees, double yawDegrees)
        {
            Rotation = FromEuler(rollDegrees, pitchDegrees, yawDegrees);
        }

        /// <summary>Rotation from angles in degrees, as in <see cref="SetRotation(double, double, double)"/>.</summary>
        public static Quaternion FromEuler(double rollDegrees, double pitchDegrees, double yawDegrees)
        {
            Quaternion roll = FromAxisAngle(Vector3.UnitX, rollDegrees);
            Quaternion pitch = FromAxisAngle(Vector3.UnitY, pitchDegrees);
            Quaternion yaw = FromAxisAngle(Vector3.UnitZ, yawDegrees);
            return Quaternion.Normalize(Quaternion.Concatenate(Quaternion.Concatenate(roll, pitch), yaw));
        }

        /// <summary>Rotation of <paramref name="degrees"/> about <paramref name="axis"/> (right-hand rule).</summary>
        public static Quaternion FromAxisAngle(Vector3 axis, double degrees)
        {
            if (axis.LengthSquared() == 0) return Quaternion.Identity;
            return Quaternion.CreateFromAxisAngle(Vector3.Normalize(axis), (float)(degrees * Math.PI / 180));
        }

        /// <summary>
        /// Interpolates between two orientations along the shortest arc (slerp), for animations: no gimbal lock, and
        /// no jump when an angle wraps from 359° to 0°.
        /// </summary>
        public static Quaternion Interpolate(Quaternion from, Quaternion to, double fraction)
        {
            return Quaternion.Normalize(Quaternion.Slerp(from, to, (float)fraction));
        }

        /// <summary>Back to identity (keeps <see cref="Parent"/>).</summary>
        public void Reset()
        {
            Translation = new Coordinates3D();
            Pivot = new Coordinates3D();
            Rotation = Quaternion.Identity;
            scale = Vector3.One;
        }
    }
}
