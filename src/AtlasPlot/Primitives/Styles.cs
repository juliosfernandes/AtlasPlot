namespace AtlasPlot
{
    /// <summary>Dash pattern of a line (MATLAB LineStyle "-", "--", ":", "-.").</summary>
    public enum LinePattern
    {
        /// <summary>A continuous line.</summary>
        Solid,

        /// <summary>Dashes.</summary>
        Dashed,

        /// <summary>Dots.</summary>
        Dotted,

        /// <summary>Alternating dashes and dots.</summary>
        DashDot,
    }

    /// <summary>Line appearance (like ScottPlot's LineStyle). Widths above 1 px depend on driver support in OpenGL.</summary>
    public class LineStyle
    {
        /// <summary>False to hide the line.</summary>
        public bool IsVisible { get; set; } = true;
        /// <summary>Width, in pixels.</summary>
        public float Width { get; set; } = 1f;
        /// <summary>Color.</summary>
        public Color Color { get; set; } = Colors.Black;

        /// <summary>
        /// Dash pattern. Grid lines honor it in every backend (dashes are generated as geometry); other lines
        /// may draw solid.
        /// </summary>
        public LinePattern Pattern { get; set; } = LinePattern.Solid;

        /// <summary>True if the line would be visible (shown, wide and opaque enough).</summary>
        public bool CanBeRendered { get { return IsVisible && Width > 0 && Color.A > 0; } }
    }

    /// <summary>Marker shapes (same names as ScottPlot's MarkerShape).</summary>
    public enum MarkerShape
    {
        /// <summary>No marker.</summary>
        None,
        /// <summary>A filled circle.</summary>
        FilledCircle,
        /// <summary>A circle outline.</summary>
        OpenCircle,
        /// <summary>A filled square.</summary>
        FilledSquare,
        /// <summary>A square outline.</summary>
        OpenSquare,
        /// <summary>A filled diamond.</summary>
        FilledDiamond,
        /// <summary>A diamond outline.</summary>
        OpenDiamond,
        /// <summary>A filled triangle pointing up.</summary>
        FilledTriangleUp,
        /// <summary>A triangle outline pointing up.</summary>
        OpenTriangleUp,
        /// <summary>A plus sign.</summary>
        Cross,
        /// <summary>An X.</summary>
        Eks,
    }

    /// <summary>Marker appearance (like ScottPlot's MarkerStyle).</summary>
    public class MarkerStyle
    {
        /// <summary>False to hide the markers.</summary>
        public bool IsVisible { get; set; } = true;
        /// <summary>The shape.</summary>
        public MarkerShape Shape { get; set; } = MarkerShape.FilledCircle;

        /// <summary>Diameter in pixels.</summary>
        public float Size { get; set; } = 6f;

        /// <summary>Color (of the fill, or of the outline for open shapes).</summary>
        public Color Color { get; set; } = Colors.Black;

        /// <summary>Outline / stroke width in pixels for open shapes, crosses and eks.</summary>
        public float LineWidth { get; set; } = 1.5f;

        /// <summary>True if the markers would be visible.</summary>
        public bool CanBeRendered { get { return IsVisible && Shape != MarkerShape.None && Size > 0 && Color.A > 0; } }

        /// <summary>True for the outline shapes (OpenCircle, Cross...), drawn with <see cref="LineWidth"/>.</summary>
        public static bool IsOpen(MarkerShape shape)
        {
            return shape == MarkerShape.OpenCircle || shape == MarkerShape.OpenSquare || shape == MarkerShape.OpenDiamond
                || shape == MarkerShape.OpenTriangleUp || shape == MarkerShape.Cross || shape == MarkerShape.Eks;
        }
    }
}
