// Conversions between AtlasPlot's and ScottPlot's basic types, so values pass between the two APIs without
// spelling out each field. Not in the netstandard2.0 build, which has no ScottPlot.

namespace AtlasPlot
{
    public partial struct Color
    {
        public static implicit operator ScottPlot.Color(Color c)
        {
            return new ScottPlot.Color(c.R, c.G, c.B, c.A);
        }

        public static implicit operator Color(ScottPlot.Color c)
        {
            return new Color(c.R, c.G, c.B, c.A);
        }
    }

    public partial struct Pixel
    {
        public static implicit operator ScottPlot.Pixel(Pixel p)
        {
            return new ScottPlot.Pixel(p.X, p.Y);
        }

        public static implicit operator Pixel(ScottPlot.Pixel p)
        {
            return new Pixel(p.X, p.Y);
        }
    }

    public partial struct PixelRect
    {
        public static implicit operator ScottPlot.PixelRect(PixelRect r)
        {
            return new ScottPlot.PixelRect(r.Left, r.Right, r.Bottom, r.Top);
        }

        public static implicit operator PixelRect(ScottPlot.PixelRect r)
        {
            return new PixelRect(r.Left, r.Top, r.Right, r.Bottom);
        }
    }
}
