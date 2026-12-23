using System;
using AtlasPlot.Skia;
using SkiaSharp;
using Color = ScottPlot.Color;
using PixelRect = ScottPlot.PixelRect;
using AtlasPlot.Xml;

namespace AtlasPlot.Controls
{
    /// <summary>
    /// A line of text drawn in the figure, such as the label of a row in a <see cref="TableLayout"/> form. It does not
    /// take the mouse. Its desired size is its text's.
    /// </summary>
    public class TextBlock : Control, ISkiaRenderable, IDesiredSize
    {
        /// <summary>A label showing <paramref name="text"/>.</summary>
        public TextBlock(string text = null) { Text = text; }

        /// <summary>The text.</summary>
        [Content]
        public string Text { get { return textValue; } set { SetProperty(ref textValue, value); } }
        private string textValue;
        /// <summary>Font family (null: the default font).</summary>
        public string FontFamily { get { return fontName; } set { SetProperty(ref fontName, value); } }
        private string fontName;
        /// <summary>Text size, in pixels.</summary>
        public float FontSize { get { return fontSize; } set { SetProperty(ref fontSize, value); } }
        private float fontSize = 13;
        /// <summary>How heavy the text is (normal by default).</summary>
        public FontWeight FontWeight { get { return fontWeight; } set { SetProperty(ref fontWeight, value); } }
        private FontWeight fontWeight = FontWeight.Normal;

        private bool Bold { get { return FontWeight >= FontWeight.Bold; } }
        /// <summary>Text color.</summary>
        public Color Foreground { get { return textColor; } set { SetProperty(ref textColor, value); SetByHand("TextColor"); } }
        private Color textColor = new Color(55, 65, 81);
        /// <summary>Where the text sits across its rectangle (left by default); it is in the middle down it.</summary>
        public TextAlignment TextAlignment { get { return alignment; } set { SetProperty(ref alignment, value); } }
        private TextAlignment alignment;

        /// <summary>What it does when its room is narrower than the text (it goes on, by default).</summary>
        public TextTrimming TextTrimming { get { return trimming; } set { SetProperty(ref trimming, value); } }
        private TextTrimming trimming;

        // the longest start of the text that fits, with an ellipsis
        private string Fitted(SKPaint p, float width)
        {
            if (TextTrimming == TextTrimming.None || p.MeasureText(Text) <= width) return Text;
            int n = (int)p.BreakText(Text, Math.Max(0, width - p.MeasureText("…")));
            return Text.Substring(0, Math.Min(n, Text.Length)).TrimEnd() + "…";
        }

        /// <inheritdoc/>
        public override bool IsHitTestVisible { get { return false; } }

        /// <inheritdoc/>
        protected override int DefaultZIndex { get { return 100; } }

        /// <inheritdoc/>
        public ScottPlot.PixelSize DesiredSize
        {
            get
            {
                using (SKPaint p = ControlPainter.Text(FontFamily, FontSize, Bold, Foreground))
                    return new ScottPlot.PixelSize((float)Math.Ceiling(p.MeasureText(Text ?? "") + 2), (float)Math.Ceiling(FontSize * 1.6f));
            }
        }

        /// <inheritdoc/>
        public void Render(SKCanvas canvas, PixelRect rect, SkiaRenderOptions options)
        {
            if (string.IsNullOrEmpty(Text)) return;
            SKTextAlign align = TextAlignment == TextAlignment.Left ? SKTextAlign.Left : TextAlignment == TextAlignment.Right ? SKTextAlign.Right : SKTextAlign.Center;
            float x = align == SKTextAlign.Left ? rect.Left : align == SKTextAlign.Right ? rect.Right : (rect.Left + rect.Right) / 2;
            float y = (rect.Top + rect.Bottom) / 2;
            using (SKPaint p = ControlPainter.Text(FontFamily, FontSize, Bold, Foreground, align))
                ControlPainter.DrawTextMiddle(canvas, Fitted(p, rect.Width), x, y, p);
        }
    }
}
