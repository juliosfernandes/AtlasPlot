using System;

namespace Plot3D
{
    /// <summary>A position in control (screen) space, in pixels. Origin at the top-left corner, Y grows downward.</summary>
    public struct Pixel
    {
        public readonly float X;
        public readonly float Y;

        public Pixel(float x, float y) { X = x; Y = y; }

        public float DistanceTo(Pixel other)
        {
            float dx = X - other.X, dy = Y - other.Y;
            return (float)Math.Sqrt(dx * dx + dy * dy);
        }

        public static Pixel operator +(Pixel a, Pixel b) { return new Pixel(a.X + b.X, a.Y + b.Y); }
        public static Pixel operator -(Pixel a, Pixel b) { return new Pixel(a.X - b.X, a.Y - b.Y); }
        public static Pixel operator *(Pixel a, float k) { return new Pixel(a.X * k, a.Y * k); }

        public float Length { get { return (float)Math.Sqrt(X * X + Y * Y); } }

        public Pixel Normalized()
        {
            float len = Length;
            return len > 1e-6f ? new Pixel(X / len, Y / len) : new Pixel(0, 0);
        }

        public override string ToString() { return string.Format("({0:0.#}, {1:0.#})", X, Y); }
    }

    /// <summary>Axis-aligned rectangle in pixels (origin top-left).</summary>
    public struct PixelRect
    {
        public readonly float Left, Top, Right, Bottom;

        public PixelRect(float left, float top, float right, float bottom)
        {
            Left = left; Top = top; Right = right; Bottom = bottom;
        }

        public float Width { get { return Right - Left; } }
        public float Height { get { return Bottom - Top; } }
        public Pixel Center { get { return new Pixel((Left + Right) / 2, (Top + Bottom) / 2); } }

        public override string ToString() { return string.Format("[{0:0}, {1:0}] - [{2:0}, {3:0}]", Left, Top, Right, Bottom); }
    }

    /// <summary>Size of a render target, in pixels.</summary>
    public struct PixelSize
    {
        public readonly int Width;
        public readonly int Height;

        public PixelSize(int width, int height) { Width = width; Height = height; }

        public float AspectRatio { get { return Height > 0 ? (float)Width / Height : 1f; } }
        public bool IsEmpty { get { return Width <= 0 || Height <= 0; } }

        public override string ToString() { return Width + "x" + Height; }
    }
}
