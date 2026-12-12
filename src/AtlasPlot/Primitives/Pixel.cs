using System;

namespace AtlasPlot
{
    /// <summary>A position in control (screen) space, in pixels. Origin at the top-left corner, Y grows downward.</summary>
    public partial struct Pixel
    {
        /// <summary>Horizontal position, in pixels from the left.</summary>
        public readonly float X;
        /// <summary>Vertical position, in pixels from the top.</summary>
        public readonly float Y;

        /// <summary>The pixel (<paramref name="x"/>, <paramref name="y"/>).</summary>
        public Pixel(float x, float y) { X = x; Y = y; }

        /// <summary>Distance to <paramref name="other"/>, in pixels.</summary>
        public float DistanceTo(Pixel other)
        {
            float dx = X - other.X, dy = Y - other.Y;
            return (float)Math.Sqrt(dx * dx + dy * dy);
        }

        /// <summary>Sum, coordinate by coordinate.</summary>
        public static Pixel operator +(Pixel a, Pixel b) { return new Pixel(a.X + b.X, a.Y + b.Y); }
        /// <summary>Difference, coordinate by coordinate.</summary>
        public static Pixel operator -(Pixel a, Pixel b) { return new Pixel(a.X - b.X, a.Y - b.Y); }
        /// <summary>Both coordinates multiplied by <paramref name="k"/>.</summary>
        public static Pixel operator *(Pixel a, float k) { return new Pixel(a.X * k, a.Y * k); }

        /// <summary>Distance from (0, 0), as a vector's length.</summary>
        public float Length { get { return (float)Math.Sqrt(X * X + Y * Y); } }

        /// <summary>The same direction with length 1 (zero stays zero).</summary>
        public Pixel Normalized()
        {
            float len = Length;
            return len > 1e-6f ? new Pixel(X / len, Y / len) : new Pixel(0, 0);
        }

        /// <inheritdoc/>
        public override string ToString() { return string.Format("({0:0.#}, {1:0.#})", X, Y); }
    }

    /// <summary>Axis-aligned rectangle in pixels (origin top-left).</summary>
    public partial struct PixelRect
    {
        /// <summary>Edges, in pixels: Left and Right from the left, Top and Bottom from the top.</summary>
        public readonly float Left, Top, Right, Bottom;

        /// <summary>The rectangle with the given edges.</summary>
        public PixelRect(float left, float top, float right, float bottom)
        {
            Left = left; Top = top; Right = right; Bottom = bottom;
        }

        /// <summary>Right − Left.</summary>
        public float Width { get { return Right - Left; } }
        /// <summary>Bottom − Top.</summary>
        public float Height { get { return Bottom - Top; } }
        /// <summary>The middle of the rectangle.</summary>
        public Pixel Center { get { return new Pixel((Left + Right) / 2, (Top + Bottom) / 2); } }

        /// <summary>A rectangle from its top-left corner and its size.</summary>
        public static PixelRect FromSize(float left, float top, float width, float height)
        {
            return new PixelRect(left, top, left + width, top + height);
        }

        /// <summary>True if the pixel is inside the rectangle (edges included).</summary>
        public bool Contains(Pixel pixel)
        {
            return pixel.X >= Left && pixel.X <= Right && pixel.Y >= Top && pixel.Y <= Bottom;
        }

        /// <summary>The rectangle shrunk by <paramref name="amount"/> pixels on every side (never below zero size).</summary>
        public PixelRect Contract(float amount)
        {
            float l = Left + amount, t = Top + amount, r = Right - amount, b = Bottom - amount;
            if (r < l) l = r = (Left + Right) / 2;
            if (b < t) t = b = (Top + Bottom) / 2;
            return new PixelRect(l, t, r, b);
        }

        /// <summary>The part of this rectangle given by fractions of its width and height (0 to 1, from the top-left).</summary>
        public PixelRect Fraction(double x, double y, double width, double height)
        {
            return FromSize((float)(Left + x * Width), (float)(Top + y * Height), (float)(width * Width), (float)(height * Height));
        }

        /// <inheritdoc/>
        public override string ToString() { return string.Format("[{0:0}, {1:0}] - [{2:0}, {3:0}]", Left, Top, Right, Bottom); }
    }

    /// <summary>Size of a render target, in pixels.</summary>
    public struct PixelSize
    {
        /// <summary>Width, in pixels.</summary>
        public readonly int Width;
        /// <summary>Height, in pixels.</summary>
        public readonly int Height;

        /// <summary>A size of <paramref name="width"/> × <paramref name="height"/> pixels.</summary>
        public PixelSize(int width, int height) { Width = width; Height = height; }

        /// <summary>Width / height (1 when the height is 0).</summary>
        public float AspectRatio { get { return Height > 0 ? (float)Width / Height : 1f; } }
        /// <summary>True if the width or the height is 0 or less.</summary>
        public bool IsEmpty { get { return Width <= 0 || Height <= 0; } }

        /// <inheritdoc/>
        public override string ToString() { return Width + "x" + Height; }
    }
}
