namespace AtlasPlot.Plot3D
{
    /// <summary>Text and style of a label (axis title, tick labels...), like ScottPlot's LabelStyle.</summary>
    public class LabelStyle
    {
        public bool IsVisible { get; set; } = true;
        public string Text { get; set; } = string.Empty;
        public float FontSize { get; set; } = 12f;
        public Color ForeColor { get; set; } = new Color(30, 30, 30);
    }

    /// <summary>A tick position and its label (like ScottPlot's Tick).</summary>
    public struct Tick
    {
        public readonly double Position;
        public readonly string Label;
        public readonly bool IsMajor;

        public Tick(double position, string label, bool isMajor = true)
        {
            Position = position;
            Label = label;
            IsMajor = isMajor;
        }

        public override string ToString() { return Label + " @ " + Position; }
    }

    /// <summary>One entry of a legend (like ScottPlot's LegendItem).</summary>
    public class LegendItem
    {
        public string LabelText { get; set; }
        public Color LineColor { get; set; }
        public float LineWidth { get; set; }
        public Color MarkerColor { get; set; }
        public float MarkerSize { get; set; }
        public Color FillColor { get; set; }
        public bool IsVisible { get { return !string.IsNullOrEmpty(LabelText); } }
    }
}
