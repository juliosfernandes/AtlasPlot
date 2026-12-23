using System;
using SkiaSharp;
using Coordinates = ScottPlot.Coordinates;
using Pixel = ScottPlot.Pixel;

namespace AtlasPlot.Shapes
{
    /// <summary>
    /// A rectangle, square-cornered or rounded: its yellow handle sets <see cref="CornerRadius"/>, as a fraction of its
    /// shorter side.
    /// </summary>
    public class RectangleShape : Shape2D
    {
        /// <summary>A rectangle of <paramref name="width"/> × <paramref name="height"/> centered on <paramref name="center"/>.</summary>
        public RectangleShape(Coordinates center, double width, double height) : base(1)
        {
            Center = center; Width = width; Height = height;
        }

        /// <summary>A rectangle centered on (0, 0), 1 × 1.</summary>
        public RectangleShape() : this(new Coordinates(0, 0), 1, 1) { }

        /// <inheritdoc/>
        public override string Kind { get { return "Rectangle"; } }

        /// <summary>The radius of the corners, from 0 (square) to 0.5 (half the shorter side).</summary>
        public double CornerRadius
        {
            get { return Adjustments[0]; }
            set { Adjustments[0] = Math.Max(0, Math.Min(0.5, value)); }
        }

        /// <summary>True for a rounded rectangle: only these have the yellow handle.</summary>
        public bool IsRounded { get; set; }

        /// <inheritdoc/>
        protected internal override void AddOutline(SKPath path, float hw, float hh)
        {
            float r = IsRounded ? (float)(CornerRadius * 2 * Math.Min(hw, hh)) : 0;
            if (r > 0) path.AddRoundRect(new SKRect(-hw, -hh, hw, hh), r, r);
            else path.AddRect(new SKRect(-hw, -hh, hw, hh));
        }

        /// <inheritdoc/>
        protected internal override Pixel[] GetAdjustHandles(float hw, float hh)
        {
            if (!IsRounded) return new Pixel[0];
            return new[] { new Pixel(-hw + (float)(CornerRadius * 2 * Math.Min(hw, hh)), -hh) };
        }

        /// <inheritdoc/>
        protected internal override void SetAdjustment(int index, Pixel local, float hw, float hh)
        {
            float side = 2 * Math.Min(hw, hh);
            if (side > 0) CornerRadius = (local.X + hw) / side;
        }
    }

    /// <summary>An ellipse (a circle when its width and height are the same on screen).</summary>
    public class EllipseShape : Shape2D
    {
        /// <summary>An ellipse of <paramref name="width"/> × <paramref name="height"/> centered on <paramref name="center"/>.</summary>
        public EllipseShape(Coordinates center, double width, double height)
        {
            Center = center; Width = width; Height = height;
        }

        /// <summary>An ellipse centered on (0, 0), 1 × 1.</summary>
        public EllipseShape() : this(new Coordinates(0, 0), 1, 1) { }

        /// <inheritdoc/>
        public override string Kind { get { return "Ellipse"; } }

        /// <inheritdoc/>
        protected internal override void AddOutline(SKPath path, float hw, float hh)
        {
            path.AddOval(new SKRect(-hw, -hh, hw, hh));
        }

        /// <inheritdoc/>
        protected internal override SKRect GetTextRect(float hw, float hh)
        {
            // the rectangle inscribed in the ellipse
            float k = 0.7071f, p = TextPadding;
            return new SKRect(-hw * k + p, -hh * k + p, hw * k - p, hh * k - p);
        }
    }

    /// <summary>A diamond (rhombus): the four midpoints of its box.</summary>
    public class DiamondShape : Shape2D
    {
        /// <summary>A diamond of <paramref name="width"/> × <paramref name="height"/> centered on <paramref name="center"/>.</summary>
        public DiamondShape(Coordinates center, double width, double height)
        {
            Center = center; Width = width; Height = height;
        }

        /// <summary>A diamond centered on (0, 0), 1 × 1.</summary>
        public DiamondShape() : this(new Coordinates(0, 0), 1, 1) { }

        /// <inheritdoc/>
        public override string Kind { get { return "Diamond"; } }

        /// <inheritdoc/>
        protected internal override void AddOutline(SKPath path, float hw, float hh)
        {
            path.MoveTo(0, -hh);
            path.LineTo(hw, 0);
            path.LineTo(0, hh);
            path.LineTo(-hw, 0);
            path.Close();
        }

        /// <inheritdoc/>
        protected internal override SKRect GetTextRect(float hw, float hh)
        {
            float p = TextPadding;
            return new SKRect(-hw / 2 + p, -hh / 2 + p, hw / 2 - p, hh / 2 - p);
        }
    }

    /// <summary>
    /// A text box: text with no fill and no outline, from the top left. While <see cref="AutoHeight"/> is true its
    /// height follows the text as it is typed, as Office's "resize shape to fit text".
    /// </summary>
    public class TextBoxShape : Shape2D
    {
        /// <summary>A text box of <paramref name="width"/> × <paramref name="height"/> centered on <paramref name="center"/>.</summary>
        public TextBoxShape(Coordinates center, double width, double height, string text = "")
        {
            Center = center; Width = width; Height = height; Text = text ?? "";
            FillStyle.IsVisible = false;
            LineStyle.IsVisible = false;
            LabelStyle.ForeColor = new ScottPlot.Color(30, 30, 30);
            TextAlignment = ScottPlot.Alignment.UpperLeft;
        }

        /// <summary>An empty text box centered on (0, 0), 1 × 1.</summary>
        public TextBoxShape() : this(new Coordinates(0, 0), 1, 1) { }

        /// <inheritdoc/>
        public override string Kind { get { return "TextBox"; } }

        /// <inheritdoc/>
        public override bool CanEditPoints { get { return false; } }

        /// <summary>The height follows the text while it is typed (true by default).</summary>
        public bool AutoHeight { get; set; } = true;

        /// <inheritdoc/>
        protected override bool HitsInside { get { return true; } }

        /// <inheritdoc/>
        protected internal override void AddOutline(SKPath path, float hw, float hh)
        {
            path.AddRect(new SKRect(-hw, -hh, hw, hh));
        }

        /// <summary>The height, in pixels, that holds the text at the current width.</summary>
        internal float FittedHeight(ShapeFrame frame)
        {
            int lines = Math.Max(1, LayoutText(frame, Text).Count);
            using (SKPaint paint = TextPaint()) return lines * paint.FontSpacing + 2 * TextPadding;
        }
    }
}
