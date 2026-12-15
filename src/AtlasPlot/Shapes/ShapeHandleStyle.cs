using Color = ScottPlot.Color;

namespace AtlasPlot.Shapes
{
    /// <summary>
    /// How a <see cref="ShapeLayer"/> draws the selection: the frame, the size handles, the rotation handle, the yellow
    /// handles and the selection rectangle. <see cref="Office"/> (the default) looks like PowerPoint.
    /// </summary>
    public class ShapeHandleStyle
    {
        /// <summary>Diameter of the size and yellow handles, in pixels.</summary>
        public float HandleSize { get; set; } = 9;

        /// <summary>Fill of the size handles.</summary>
        public Color HandleFill { get; set; } = new Color(255, 255, 255);

        /// <summary>Outline of the size handles.</summary>
        public Color HandleLine { get; set; } = new Color(128, 128, 128);

        /// <summary>Shadow under the handles (transparent: none).</summary>
        public Color HandleShadow { get; set; } = new Color(0, 0, 0, 40);

        /// <summary>The line around a selected shape.</summary>
        public Color FrameColor { get; set; } = new Color(132, 145, 165);

        /// <summary>Fill of the yellow handles.</summary>
        public Color AdjustFill { get; set; } = new Color(255, 209, 0);

        /// <summary>Outline of the yellow handles.</summary>
        public Color AdjustLine { get; set; } = new Color(96, 96, 96);

        /// <summary>The rotation arrow.</summary>
        public Color RotateColor { get; set; } = new Color(96, 96, 96);

        /// <summary>Distance from the top edge to the rotation handle, in pixels.</summary>
        public float RotateOffset { get; set; } = 20;

        /// <summary>Size of the rotation arrow, in pixels.</summary>
        public float RotateSize { get; set; } = 14;

        /// <summary>Fill of the selection rectangle.</summary>
        public Color LassoFill { get; set; } = new Color(160, 160, 160, 40);

        /// <summary>Outline of the selection rectangle.</summary>
        public Color LassoLine { get; set; } = new Color(120, 120, 120);

        /// <summary>The text caret.</summary>
        public Color CaretColor { get; set; } = new Color(0, 0, 0);

        /// <summary>PowerPoint's look (the default).</summary>
        public static ShapeHandleStyle Office() { return new ShapeHandleStyle(); }

        /// <summary>For a dark figure background.</summary>
        public static ShapeHandleStyle OfficeDark()
        {
            return new ShapeHandleStyle
            {
                HandleFill = new Color(60, 60, 60), HandleLine = new Color(200, 200, 200), FrameColor = new Color(170, 180, 200),
                RotateColor = new Color(210, 210, 210), LassoFill = new Color(200, 200, 200, 40), LassoLine = new Color(200, 200, 200),
                CaretColor = new Color(255, 255, 255),
            };
        }
    }
}
