// Conversions between AtlasPlot's and ScottPlot's basic types, so values pass between the two APIs without
// spelling out each field. Not in the netstandard2.0 build, which has no ScottPlot.

namespace AtlasPlot
{
    public partial struct Color
    {
        /// <summary>The same color as a ScottPlot color.</summary>
        public static implicit operator ScottPlot.Color(Color c)
        {
            return new ScottPlot.Color(c.R, c.G, c.B, c.A);
        }

        /// <summary>A ScottPlot color as an AtlasPlot color.</summary>
        public static implicit operator Color(ScottPlot.Color c)
        {
            return new Color(c.R, c.G, c.B, c.A);
        }
    }

    public partial struct Pixel
    {
        /// <summary>The same pixel as a ScottPlot pixel.</summary>
        public static implicit operator ScottPlot.Pixel(Pixel p)
        {
            return new ScottPlot.Pixel(p.X, p.Y);
        }

        /// <summary>A ScottPlot pixel as an AtlasPlot pixel.</summary>
        public static implicit operator Pixel(ScottPlot.Pixel p)
        {
            return new Pixel(p.X, p.Y);
        }
    }

    public partial struct PixelRect
    {
        /// <summary>The same rectangle as a ScottPlot rectangle.</summary>
        public static implicit operator ScottPlot.PixelRect(PixelRect r)
        {
            return new ScottPlot.PixelRect(r.Left, r.Right, r.Bottom, r.Top);
        }

        /// <summary>A ScottPlot rectangle as an AtlasPlot rectangle.</summary>
        public static implicit operator PixelRect(ScottPlot.PixelRect r)
        {
            return new PixelRect(r.Left, r.Top, r.Right, r.Bottom);
        }
    }
}
