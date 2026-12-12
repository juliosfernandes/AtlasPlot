namespace AtlasPlot.Overlays
{
    /// <summary>
    /// Something drawn over every axes of a figure, in figure pixels: the rectangle of a mouse drag, and later the
    /// control bar of an animation player or your own heads-up display. Overlays are kept in
    /// <see cref="Figure.Overlays"/> and take no part in layout or input.
    /// </summary>
    public interface IFigureOverlay
    {
        /// <summary>Hidden overlays are not drawn.</summary>
        bool IsVisible { get; }
    }

    /// <summary>A filled, outlined rectangle over the figure, like the one drawn while dragging a zoom rectangle.</summary>
    public class RectangleOverlay : IFigureOverlay
    {
        public bool IsVisible { get; set; } = true;

        /// <summary>The rectangle, in figure pixels.</summary>
        public PixelRect Rect { get; set; }

        /// <summary>Fill color (use a translucent color to see the content through it).</summary>
        public Color Fill { get; set; } = Color.FromRgb(0, 160, 0, 50);

        /// <summary>Outline color.</summary>
        public Color Line { get; set; } = Color.FromRgb(0, 140, 0, 200);

        /// <summary>Outline width in pixels (0: no outline).</summary>
        public float LineWidth { get; set; } = 1;
    }

    /// <summary>How a rectangle drawn with the mouse looks: its fill and outline.</summary>
    public sealed class RectangleStyle
    {
        public RectangleStyle(Color fill, Color line, float lineWidth = 1)
        {
            Fill = fill; Line = line; LineWidth = lineWidth;
        }

        public Color Fill { get; set; }
        public Color Line { get; set; }
        public float LineWidth { get; set; }

        /// <summary>Translucent green: zoom to the rectangle (dragged left to right).</summary>
        public static RectangleStyle Zoom { get { return new RectangleStyle(Color.FromRgb(0, 170, 0, 45), Color.FromRgb(0, 140, 0, 200)); } }

        /// <summary>Translucent red: reset the view (dragged right to left).</summary>
        public static RectangleStyle Reset { get { return new RectangleStyle(Color.FromRgb(220, 0, 0, 40), Color.FromRgb(200, 0, 0, 200)); } }

        /// <summary>Translucent blue: select what is inside (Ctrl, dragged left to right).</summary>
        public static RectangleStyle Select { get { return new RectangleStyle(Color.FromRgb(0, 110, 230, 40), Color.FromRgb(0, 90, 210, 200)); } }

        /// <summary>Translucent gray: deselect what is inside (Ctrl, dragged right to left).</summary>
        public static RectangleStyle Deselect { get { return new RectangleStyle(Color.FromRgb(90, 90, 90, 40), Color.FromRgb(70, 70, 70, 200)); } }
    }
}
