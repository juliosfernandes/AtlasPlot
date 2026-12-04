namespace Plot3D
{
    /// <summary>Line appearance (like ScottPlot's LineStyle). Widths above 1 px depend on driver support.</summary>
    public class LineStyle
    {
        public bool IsVisible { get; set; } = true;
        public float Width { get; set; } = 1f;
        public Color Color { get; set; } = Colors.Black;

        public bool CanBeRendered { get { return IsVisible && Width > 0 && Color.A > 0; } }
    }

    public enum MarkerShape { None, FilledCircle, FilledSquare }

    /// <summary>Marker appearance (like ScottPlot's MarkerStyle).</summary>
    public class MarkerStyle
    {
        public bool IsVisible { get; set; } = true;
        public MarkerShape Shape { get; set; } = MarkerShape.FilledCircle;
        public float Size { get; set; } = 6f;
        public Color Color { get; set; } = Colors.Black;

        public bool CanBeRendered { get { return IsVisible && Shape != MarkerShape.None && Size > 0 && Color.A > 0; } }
    }
}
