namespace AtlasPlot.Plot3D
{
    /// <summary>Dash pattern of a line (MATLAB LineStyle "-", "--", ":", "-.").</summary>
    public enum LinePattern { Solid, Dashed, Dotted, DashDot }

    /// <summary>Line appearance (like ScottPlot's LineStyle). Widths above 1 px depend on driver support in OpenGL.</summary>
    public class LineStyle
    {
        public bool IsVisible { get; set; } = true;
        public float Width { get; set; } = 1f;
        public Color Color { get; set; } = Colors.Black;

        /// <summary>
        /// Dash pattern. Grid lines honor it in every backend (dashes are generated as geometry); other lines
        /// may draw solid.
        /// </summary>
        public LinePattern Pattern { get; set; } = LinePattern.Solid;

        public bool CanBeRendered { get { return IsVisible && Width > 0 && Color.A > 0; } }
    }

    /// <summary>Marker shapes (same names as ScottPlot's MarkerShape).</summary>
    public enum MarkerShape
    {
        None,
        FilledCircle,
        OpenCircle,
        FilledSquare,
        OpenSquare,
        FilledDiamond,
        OpenDiamond,
        FilledTriangleUp,
        OpenTriangleUp,
        Cross,
        Eks,
    }

    /// <summary>Marker appearance (like ScottPlot's MarkerStyle).</summary>
    public class MarkerStyle
    {
        public bool IsVisible { get; set; } = true;
        public MarkerShape Shape { get; set; } = MarkerShape.FilledCircle;

        /// <summary>Diameter in pixels.</summary>
        public float Size { get; set; } = 6f;

        public Color Color { get; set; } = Colors.Black;

        /// <summary>Outline / stroke width in pixels for open shapes, crosses and eks.</summary>
        public float LineWidth { get; set; } = 1.5f;

        public bool CanBeRendered { get { return IsVisible && Shape != MarkerShape.None && Size > 0 && Color.A > 0; } }

        public static bool IsOpen(MarkerShape shape)
        {
            return shape == MarkerShape.OpenCircle || shape == MarkerShape.OpenSquare || shape == MarkerShape.OpenDiamond
                || shape == MarkerShape.OpenTriangleUp || shape == MarkerShape.Cross || shape == MarkerShape.Eks;
        }
    }
}
