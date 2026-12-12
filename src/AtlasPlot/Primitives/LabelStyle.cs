namespace AtlasPlot
{
    /// <summary>Text and style of a label (axis title, tick labels...), like ScottPlot's LabelStyle.</summary>
    public class LabelStyle
    {
        /// <summary>False to hide the text.</summary>
        public bool IsVisible { get; set; } = true;
        /// <summary>The text.</summary>
        public string Text { get; set; } = string.Empty;
        /// <summary>Text size, in pixels.</summary>
        public float FontSize { get; set; } = 12f;
        /// <summary>Text color.</summary>
        public Color FontColor { get; set; } = new Color(30, 30, 30);
    }

    /// <summary>A tick position and its label (like ScottPlot's Tick).</summary>
    public struct Tick
    {
        /// <summary>Where the tick is, in data units.</summary>
        public readonly double Position;
        /// <summary>The text under the tick (empty for minor ticks).</summary>
        public readonly string Label;
        /// <summary>True for a major tick (labeled, major grid line).</summary>
        public readonly bool IsMajor;

        /// <summary>A tick at <paramref name="position"/>.</summary>
        public Tick(double position, string label, bool isMajor = true)
        {
            Position = position;
            Label = label;
            IsMajor = isMajor;
        }

        /// <inheritdoc/>
        public override string ToString() { return Label + " @ " + Position; }
    }

    /// <summary>One entry of a legend (like ScottPlot's LegendItem).</summary>
    public class LegendItem
    {
        /// <summary>The text shown in the legend (no text: not shown).</summary>
        public string LabelText { get; set; }
        /// <summary>Color of the line sample.</summary>
        public Color LineColor { get; set; }
        /// <summary>Width of the line sample, in pixels (0: none).</summary>
        public float LineWidth { get; set; }
        /// <summary>Color of the marker sample.</summary>
        public Color MarkerColor { get; set; }
        /// <summary>Size of the marker sample, in pixels (0: none).</summary>
        public float MarkerSize { get; set; }
        /// <summary>Color of the filled sample (surfaces).</summary>
        public Color FillColor { get; set; }
        /// <summary>True when there is text to show.</summary>
        public bool IsVisible { get { return !string.IsNullOrEmpty(LabelText); } }
    }
}
