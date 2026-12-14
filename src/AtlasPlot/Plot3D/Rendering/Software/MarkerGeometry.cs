using System;
using System.Collections.Generic;
using Pixel = ScottPlot.Pixel;
using MarkerShape = ScottPlot.MarkerShape;

namespace AtlasPlot.Plot3D.Rendering.Software
{
    /// <summary>
    /// Outlines of marker shapes in screen pixels, shared by 2D engines (SVG, Skia) so markers look the
    /// same as the OpenGL shader version. All sizes are screen pixels, independent of data units.
    /// </summary>
    internal static class MarkerGeometry
    {
        /// <summary>Polygon vertices for square, diamond and triangle shapes centered at (cx, cy).</summary>
        public static Pixel[] Polygon(MarkerShape shape, float cx, float cy, float size)
        {
            float r = size / 2;
            switch (shape)
            {
                case MarkerShape.FilledSquare:
                case MarkerShape.OpenSquare:
                    return new[] { new Pixel(cx - r, cy - r), new Pixel(cx + r, cy - r), new Pixel(cx + r, cy + r), new Pixel(cx - r, cy + r) };
                case MarkerShape.FilledDiamond:
                case MarkerShape.OpenDiamond:
                    return new[] { new Pixel(cx, cy - r), new Pixel(cx + r, cy), new Pixel(cx, cy + r), new Pixel(cx - r, cy) };
                case MarkerShape.FilledTriangleUp:
                case MarkerShape.OpenTriangleUp:
                    return new[] { new Pixel(cx, cy - r), new Pixel(cx + r, cy + 0.8f * r), new Pixel(cx - r, cy + 0.8f * r) };
                default:
                    return new Pixel[0];
            }
        }

        /// <summary>Line segments (pairs of points) for cross and eks shapes.</summary>
        public static Pixel[] Segments(MarkerShape shape, float cx, float cy, float size)
        {
            float r = size / 2;
            if (shape == MarkerShape.Cross)
                return new[] { new Pixel(cx - r, cy), new Pixel(cx + r, cy), new Pixel(cx, cy - r), new Pixel(cx, cy + r) };
            if (shape == MarkerShape.Eks)
            {
                float d = r * 0.7071f;
                return new[] { new Pixel(cx - d, cy - d), new Pixel(cx + d, cy + d), new Pixel(cx - d, cy + d), new Pixel(cx + d, cy - d) };
            }
            return new Pixel[0];
        }

        /// <summary>True for the circle shapes.</summary>
        public static bool IsCircle(MarkerShape shape)
        {
            return shape == MarkerShape.FilledCircle || shape == MarkerShape.OpenCircle;
        }

        /// <summary>True for the shapes made of segments (Cross, Eks).</summary>
        public static bool IsSegments(MarkerShape shape)
        {
            return shape == MarkerShape.Cross || shape == MarkerShape.Eks;
        }
    }
}
