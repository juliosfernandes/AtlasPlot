using System;
using System.Numerics;

namespace AtlasPlot.Plot3D
{
    /// <summary>
    /// Math helpers on System.Numerics types. Matrices follow the row-vector convention (v' = v * M), like
    /// System.Numerics and OpenTK 3. Projections use the OpenGL clip-space convention (z in [-w, w]), copied from
    /// OpenTK so results are identical to the previous versions; System.Numerics' own projections map z to [0, w].
    /// </summary>
    internal static class MathUtil
    {
        public static float Clamp(float v, float min, float max) { return v < min ? min : (v > max ? max : v); }
        public static double Clamp(double v, double min, double max) { return v < min ? min : (v > max ? max : v); }

        public static float DegreesToRadians(float degrees) { return degrees * (float)(Math.PI / 180.0); }

        /// <summary>Row-vector times matrix: v' = v * M.</summary>
        public static Vector4 Transform(Vector4 v, Matrix4x4 m)
        {
            return new Vector4(
                v.X * m.M11 + v.Y * m.M21 + v.Z * m.M31 + v.W * m.M41,
                v.X * m.M12 + v.Y * m.M22 + v.Z * m.M32 + v.W * m.M42,
                v.X * m.M13 + v.Y * m.M23 + v.Z * m.M33 + v.W * m.M43,
                v.X * m.M14 + v.Y * m.M24 + v.Z * m.M34 + v.W * m.M44);
        }

        /// <summary>Right-handed view matrix (same as OpenTK's Matrix4.LookAt and Matrix4x4.CreateLookAt).</summary>
        public static Matrix4x4 LookAt(Vector3 eye, Vector3 target, Vector3 up)
        {
            Vector3 z = Vector3.Normalize(eye - target);
            Vector3 x = Vector3.Normalize(Vector3.Cross(up, z));
            Vector3 y = Vector3.Normalize(Vector3.Cross(z, x));
            return new Matrix4x4(
                x.X, y.X, z.X, 0,
                x.Y, y.Y, z.Y, 0,
                x.Z, y.Z, z.Z, 0,
                -(x.X * eye.X + x.Y * eye.Y + x.Z * eye.Z),
                -(y.X * eye.X + y.Y * eye.Y + y.Z * eye.Z),
                -(z.X * eye.X + z.Y * eye.Y + z.Z * eye.Z), 1);
        }

        /// <summary>Orthographic projection, OpenGL convention (OpenTK's Matrix4.CreateOrthographicOffCenter).</summary>
        public static Matrix4x4 OrthographicOffCenter(float left, float right, float bottom, float top, float zNear, float zFar)
        {
            float invRL = 1.0f / (right - left);
            float invTB = 1.0f / (top - bottom);
            float invFN = 1.0f / (zFar - zNear);
            var m = Matrix4x4.Identity;
            m.M11 = 2 * invRL;
            m.M22 = 2 * invTB;
            m.M33 = -2 * invFN;
            m.M41 = -(right + left) * invRL;
            m.M42 = -(top + bottom) * invTB;
            m.M43 = -(zFar + zNear) * invFN;
            return m;
        }

        /// <summary>Centered orthographic projection (OpenTK's Matrix4.CreateOrthographic).</summary>
        public static Matrix4x4 Orthographic(float width, float height, float zNear, float zFar)
        {
            return OrthographicOffCenter(-width / 2, width / 2, -height / 2, height / 2, zNear, zFar);
        }

        /// <summary>Perspective projection, OpenGL convention (OpenTK's Matrix4.CreatePerspectiveFieldOfView).</summary>
        public static Matrix4x4 PerspectiveFieldOfView(float fovy, float aspect, float zNear, float zFar)
        {
            float yMax = zNear * (float)Math.Tan(0.5f * fovy);
            float yMin = -yMax;
            float xMin = yMin * aspect;
            float xMax = yMax * aspect;
            float x = 2.0f * zNear / (xMax - xMin);
            float y = 2.0f * zNear / (yMax - yMin);
            float a = (xMax + xMin) / (xMax - xMin);
            float b = (yMax + yMin) / (yMax - yMin);
            float c = -(zFar + zNear) / (zFar - zNear);
            float d = -(2.0f * zFar * zNear) / (zFar - zNear);
            return new Matrix4x4(
                x, 0, 0, 0,
                0, y, 0, 0,
                a, b, c, -1,
                0, 0, d, 0);
        }

        /// <summary>The matrix with its translation removed (rotation/scale only).</summary>
        public static Matrix4x4 WithoutTranslation(Matrix4x4 m)
        {
            m.M41 = 0; m.M42 = 0; m.M43 = 0;
            return m;
        }

        /// <summary>2D scale + translation applied after a projection (affects x and y of clip space only).</summary>
        public static Matrix4x4 ClipScaleTranslate(float sx, float sy, float tx, float ty)
        {
            return new Matrix4x4(
                sx, 0, 0, 0,
                0, sy, 0, 0,
                0, 0, 1, 0,
                tx, ty, 0, 1);
        }
    }
}
