using System.Numerics;
using Pixel = ScottPlot.Pixel;
using PixelSize = ScottPlot.PixelSize;

namespace AtlasPlot.Plot3D
{
    /// <summary>
    /// Camera and viewport of one frame (the 3D analogue of ScottPlot's DataRect). Shared by all
    /// <see cref="IAxes3D"/>: each axes maps its own data ranges into the same world box, then this
    /// transform takes world coordinates to clip space and pixels.
    /// </summary>
    public sealed class SceneTransform
    {
        /// <summary>The projection of a frame of <paramref name="size"/> with the given camera and matrices.</summary>
        internal SceneTransform(PixelSize size, CameraState camera, Matrix4x4 view, Matrix4x4 projection,
                              Vector3 boxAspect, bool equalScale, Vector3? axisScale = null)
            : this(size, view, projection, camera.Position, camera.Target, boxAspect, equalScale, axisScale)
        {
            Camera = camera;
        }

        /// <summary>The projection of a frame with an explicit eye and target (no camera).</summary>
        internal SceneTransform(PixelSize size, Matrix4x4 view, Matrix4x4 projection, Vector3 eye, Vector3 target,
                              Vector3 boxAspect, bool equalScale, Vector3? axisScale = null)
        {
            AxisScale = axisScale ?? Vector3.One;
            Size = size;
            View = view;
            Projection = projection;
            Eye = eye;
            Target = target;
            BoxAspect = boxAspect;
            EqualScale = equalScale;
            ViewProjection = view * projection;
            // MATLAB's "camlight right": a light 30 degrees right of and above the camera, so faces turned towards
            // the viewer get different shades (a pure headlight lights them all alike)
            Vector3 toEye = (eye - target).LengthSquared() > 0 ? Vector3.Normalize(eye - target) : Vector3.UnitZ;
            var right = new Vector3(view.M11, view.M21, view.M31);
            var up = new Vector3(view.M12, view.M22, view.M32);
            const float tan30 = 0.577f;
            Vector3 light = toEye + tan30 * right + tan30 * up;
            LightDirection = light.LengthSquared() > 0 ? Vector3.Normalize(light) : toEye;
        }

        /// <summary>The frame size, in pixels.</summary>
        public PixelSize Size { get; private set; }

        /// <summary>Camera snapshot this scene was built from (may be null for scenes built from raw matrices).</summary>
        public CameraState Camera { get; private set; }
        /// <summary>The view matrix.</summary>
        public Matrix4x4 View { get; private set; }
        /// <summary>The projection matrix.</summary>
        public Matrix4x4 Projection { get; private set; }
        /// <summary>View × projection.</summary>
        public Matrix4x4 ViewProjection { get; private set; }

        /// <summary>Eye position in world coordinates.</summary>
        public Vector3 Eye { get; private set; }
        /// <summary>The point the camera looks at.</summary>
        public Vector3 Target { get; private set; }

        /// <summary>Direction towards the light in world coordinates (headlight).</summary>
        public Vector3 LightDirection { get; internal set; }

        /// <summary>Unit direction from the target towards the camera (world space), for two-sided lighting.</summary>
        public Vector3 ViewDirection
        {
            get
            {
                Vector3 d = Eye - Target;
                return d.LengthSquared() > 0 ? Vector3.Normalize(d) : Vector3.UnitZ;
            }
        }

        /// <summary>Half-extents of the world box that every axes maps its data into.</summary>
        public Vector3 BoxAspect { get; private set; }

        /// <summary>If true, axes use the same data→world scale on X, Y and Z (times <see cref="AxisScale"/>).</summary>
        public bool EqualScale { get; private set; }

        /// <summary>Stretch of each axis with <see cref="EqualScale"/> (see AxisManager3D.AxisScale).</summary>
        public Vector3 AxisScale { get; private set; }

        /// <summary>Projects a point given in the space that <paramref name="toClip"/> starts from.</summary>
        public bool Project(Matrix4x4 toClip, double x, double y, double z, out Pixel pixel)
        {
            Vector4 clip = MathUtil.Transform(new Vector4((float)x, (float)y, (float)z, 1f), toClip);
            if (clip.W <= 1e-6f)
            {
                pixel = new Pixel(float.NaN, float.NaN);
                return false;
            }
            float nx = clip.X / clip.W;
            float ny = clip.Y / clip.W;
            pixel = new Pixel((nx + 1f) * 0.5f * Size.Width, (1f - ny) * 0.5f * Size.Height);
            return true;
        }

        /// <summary>The pixel of a point of the normalized scene; false if it is behind the camera.</summary>
        public bool TryGetPixelFromWorld(Vector3 world, out Pixel pixel)
        {
            return Project(ViewProjection, world.X, world.Y, world.Z, out pixel);
        }
    }
}
