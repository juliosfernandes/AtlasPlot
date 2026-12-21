using System;
using AtlasPlot.Skia;
using SkiaSharp;
using Color = ScottPlot.Color;
using PixelRect = ScottPlot.PixelRect;

namespace AtlasPlot.Widgets
{
    /// <summary>
    /// A line of text drawn in the figure, such as the label of a row in a <see cref="TableLayout"/> form. It does not
    /// take the mouse. Its desired size is its text's.
    /// </summary>
    public class TextLabel : Widget, ISkiaRenderable, IDesiredSize
    {
        /// <summary>A label showing <paramref name="text"/>.</summary>
        public TextLabel(string text) { Text = text; }

        /// <summary>The text.</summary>
        public string Text { get { return textValue; } set { SetProperty(ref textValue, value); } }
        private string textValue;
        /// <summary>Font family (null: the default font).</summary>
        public string FontName { get { return fontName; } set { SetProperty(ref fontName, value); } }
        private string fontName;
        /// <summary>Text size, in pixels.</summary>
        public float FontSize { get { return fontSize; } set { SetProperty(ref fontSize, value); } }
        private float fontSize = 13;
        /// <summary>Bold text.</summary>
        public bool Bold { get { return bold; } set { SetProperty(ref bold, value); } }
        private bool bold;
        /// <summary>Text color.</summary>
        public Color TextColor { get { return textColor; } set { SetProperty(ref textColor, value); SetByHand("TextColor"); } }
        private Color textColor = new Color(55, 65, 81);
        /// <summary>Where the text sits in its rectangle (middle left by default).</summary>
        public ScottPlot.Alignment Alignment { get { return alignment; } set { SetProperty(ref alignment, value); } }
        private ScottPlot.Alignment alignment = ScottPlot.Alignment.MiddleLeft;

        /// <inheritdoc/>
        public override bool IsHitTestVisible { get { return false; } }

        /// <inheritdoc/>
        protected override int DefaultZOrder { get { return 100; } }

        /// <inheritdoc/>
        public ScottPlot.PixelSize DesiredSize
        {
            get
            {
                using (SKPaint p = ControlPainter.Text(FontName, FontSize, Bold, TextColor))
                    return new ScottPlot.PixelSize((float)Math.Ceiling(p.MeasureText(Text ?? "") + 2), (float)Math.Ceiling(FontSize * 1.6f));
            }
        }

        /// <inheritdoc/>
        public void Render(SKCanvas canvas, PixelRect rect, SkiaRenderOptions options)
        {
            if (string.IsNullOrEmpty(Text)) return;
            string a = Alignment.ToString();
            SKTextAlign align = a.EndsWith("Left") ? SKTextAlign.Left : a.EndsWith("Right") ? SKTextAlign.Right : SKTextAlign.Center;
            float x = align == SKTextAlign.Left ? rect.Left : align == SKTextAlign.Right ? rect.Right : (rect.Left + rect.Right) / 2;
            float y = a.StartsWith("Upper") ? rect.Top + FontSize * 0.8f : a.StartsWith("Lower") ? rect.Bottom - FontSize * 0.8f : (rect.Top + rect.Bottom) / 2;
            using (SKPaint p = ControlPainter.Text(FontName, FontSize, Bold, TextColor, align))
                ControlPainter.DrawTextMiddle(canvas, Text, x, y, p);
        }
    }
}
