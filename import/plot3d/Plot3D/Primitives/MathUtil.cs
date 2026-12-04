using OpenTK;

namespace Plot3D
{
    internal static class MathUtil
    {
        public static float Clamp(float v, float min, float max) { return v < min ? min : (v > max ? max : v); }
        public static double Clamp(double v, double min, double max) { return v < min ? min : (v > max ? max : v); }

        /// <summary>Row-vector times matrix (OpenTK convention: v' = v * M).</summary>
        public static Vector4 Transform(Vector4 v, Matrix4 m)
        {
            return v.X * m.Row0 + v.Y * m.Row1 + v.Z * m.Row2 + v.W * m.Row3;
        }
    }
}
