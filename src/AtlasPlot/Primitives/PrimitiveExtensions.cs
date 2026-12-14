using System;
using System.Numerics;
using ScottPlot;
using IColormap = ScottPlot.IColormap;

namespace AtlasPlot
{
    /// <summary>
    /// What AtlasPlot needs from ScottPlot's primitive types (<see cref="ScottPlot.Color"/>, <see cref="ScottPlot.Pixel"/>,
    /// <see cref="ScottPlot.PixelRect"/>, <see cref="ScottPlot.PixelSize"/>, <see cref="ScottPlot.CoordinateRange"/>)
    /// beyond their own members.
    /// </summary>
    public static class PrimitiveExtensions
    {
        /// <summary>The components as floats between 0 and 1 (R, G, B, A), as shaders take them.</summary>
        public static Vector4 ToVector4(this Color color)
        {
            return new Vector4(color.R / 255f, color.G / 255f, color.B / 255f, color.A / 255f);
        }

        /// <summary>The color a fraction <paramref name="t"/> (0 to 1) of the way from <paramref name="from"/> to <paramref name="to"/>, alpha included.</summary>
        public static Color Lerp(this Color from, Color to, double t)
        {
            t = t < 0 ? 0 : (t > 1 ? 1 : t);
            return new Color(
                (byte)Math.Round(from.R + (to.R - from.R) * t), (byte)Math.Round(from.G + (to.G - from.G) * t),
                (byte)Math.Round(from.B + (to.B - from.B) * t), (byte)Math.Round(from.A + (to.A - from.A) * t));
        }

        /// <summary>The distance of the pixel from (0, 0).</summary>
        public static float Length(this Pixel pixel)
        {
            return (float)Math.Sqrt(pixel.X * pixel.X + pixel.Y * pixel.Y);
        }

        /// <summary>The pixel scaled to length 1 (0, 0 for a zero vector).</summary>
        public static Pixel Normalized(this Pixel pixel)
        {
            float length = pixel.Length();
            return length > 1e-6f ? new Pixel(pixel.X / length, pixel.Y / length) : new Pixel(0, 0);
        }

        /// <summary>The sum of two pixels, as vectors.</summary>
        public static Pixel Plus(this Pixel a, Pixel b) { return new Pixel(a.X + b.X, a.Y + b.Y); }

        /// <summary>The difference of two pixels, as vectors.</summary>
        public static Pixel Minus(this Pixel a, Pixel b) { return new Pixel(a.X - b.X, a.Y - b.Y); }

        /// <summary>The rectangle with the given edges (ScottPlot's constructor takes them as left, right, bottom, top).</summary>
        public static PixelRect Edges(float left, float top, float right, float bottom)
        {
            return new PixelRect(left, right, bottom, top);
        }

        /// <summary>The rectangle with the given top-left corner and size.</summary>
        public static PixelRect FromSize(float left, float top, float width, float height)
        {
            return new PixelRect(left, left + width, top + height, top);
        }

        /// <summary>
        /// The part of the rectangle at fractions <paramref name="x"/>, <paramref name="y"/> (from its top-left corner)
        /// and <paramref name="width"/> by <paramref name="height"/> (fractions of its size).
        /// </summary>
        public static PixelRect Fraction(this PixelRect rect, double x, double y, double width, double height)
        {
            return FromSize((float)(rect.Left + x * rect.Width), (float)(rect.Top + y * rect.Height),
                (float)(width * rect.Width), (float)(height * rect.Height));
        }

        /// <summary>Width over height (1 for an empty size).</summary>
        public static float AspectRatio(this PixelSize size) { return size.Height > 0 ? size.Width / size.Height : 1f; }

        /// <summary>True if the size has no area.</summary>
        public static bool IsEmpty(this PixelSize size) { return !(size.Width > 0 && size.Height > 0); }

        /// <summary>True if both ends of the range are finite numbers (not <see cref="CoordinateRange.NoLimits"/>, not infinite).</summary>
        public static bool IsReal(this CoordinateRange range) { return IsFinite(range.Min) && IsFinite(range.Max); }

        /// <summary>
        /// The range grown to include <paramref name="value"/>, starting from a single value when the range is not real yet
        /// (unlike <see cref="CoordinateRange.Expanded"/>, which keeps NaN): accumulate from <see cref="CoordinateRange.NoLimits"/>.
        /// </summary>
        public static CoordinateRange Including(this CoordinateRange range, double value)
        {
            if (!IsFinite(value)) return range;
            if (!range.IsReal()) return new CoordinateRange(value, value);
            return new CoordinateRange(Math.Min(range.Min, value), Math.Max(range.Max, value));
        }

        /// <summary>The smallest range containing both ranges (a range that is not real is ignored).</summary>
        public static CoordinateRange Union(this CoordinateRange range, CoordinateRange other)
        {
            if (!other.IsReal()) return range;
            if (!range.IsReal()) return other;
            return new CoordinateRange(Math.Min(range.Min, other.Min), Math.Max(range.Max, other.Max));
        }

        /// <summary>The range with a fractional margin added at both ends; a zero-span range is widened around its value.</summary>
        public static CoordinateRange WithMargin(this CoordinateRange range, double fraction)
        {
            if (!range.IsReal()) return range;
            double span = range.Span;
            if (span <= 0)
            {
                double half = Math.Abs(range.Min) > 0 ? Math.Abs(range.Min) * 0.1 : 0.5;
                return new CoordinateRange(range.Min - half, range.Max + half);
            }
            return new CoordinateRange(range.Min - span * fraction, range.Max + span * fraction);
        }

        /// <summary>Maps a value to [0, 1] within the range (0.5 for a zero-span range).</summary>
        public static double Normalize(this CoordinateRange range, double value)
        {
            double span = range.Span;
            return span > 0 ? (value - range.Min) / span : 0.5;
        }

        /// <summary>
        /// The colormap's color at <paramref name="fraction"/>, clamped to [0, 1] (NaN gives the first color): ScottPlot's
        /// colormaps index a table with it and throw outside that range.
        /// </summary>
        public static Color ColorAt(this IColormap colormap, double fraction)
        {
            if (double.IsNaN(fraction) || fraction < 0) fraction = 0;
            else if (fraction > 1) fraction = 1;
            return colormap.GetColor(fraction);
        }

        private static bool IsFinite(double v) { return !double.IsNaN(v) && !double.IsInfinity(v); }
    }
}

namespace AtlasPlot
{
    using ScottPlot;

    /// <summary>What the 3D engine needs from ScottPlot's style types.</summary>
    internal static class StyleExtensions
    {
        /// <summary>True for shapes drawn as outlines or strokes, in the color of their line.</summary>
        public static bool IsOpen(this MarkerShape shape)
        {
            switch (shape)
            {
                case MarkerShape.FilledCircle:
                case MarkerShape.FilledSquare:
                case MarkerShape.FilledDiamond:
                case MarkerShape.FilledTriangleUp:
                case MarkerShape.FilledTriangleDown:
                    return false;
                default:
                    return true;
            }
        }

        /// <summary>The marker's color: its line color for open shapes, its fill color for filled ones.</summary>
        public static Color GetColor(this MarkerStyle style)
        {
            return style.Shape.IsOpen() ? style.LineColor : style.FillColor;
        }

        /// <summary>True if the marker draws something.</summary>
        public static bool CanBeRendered(this MarkerStyle style)
        {
            return style.IsVisible && style.Shape != MarkerShape.None && style.Size > 0 && style.GetColor().A > 0;
        }

        /// <summary>A marker style with AtlasPlot's 3D defaults: filled circles of 6 pixels, 1.5-pixel lines.</summary>
        public static MarkerStyle DefaultMarker(Color color)
        {
            return new MarkerStyle { Shape = MarkerShape.FilledCircle, Size = 6, LineWidth = 1.5f, MarkerColor = color };
        }

        /// <summary>A line style of the given width and color (ScottPlot's default width is 0).</summary>
        public static LineStyle Line(float width, Color color)
        {
            return new LineStyle { Width = width, Color = color };
        }

        /// <summary>True if the legend item has a label to show.</summary>
        public static bool HasLabel(this LegendItem item) { return item != null && item.IsVisible && !string.IsNullOrEmpty(item.LabelText); }
    }
}
