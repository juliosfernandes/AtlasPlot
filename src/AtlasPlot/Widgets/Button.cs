using System;
using AtlasPlot.Interactivity;
using AtlasPlot.Skia;
using SkiaSharp;
using Color = ScottPlot.Color;
using Colors = ScottPlot.Colors;
using PixelRect = ScottPlot.PixelRect;

namespace AtlasPlot.Widgets
{
    /// <summary>
    /// A push button drawn in the figure, over the axes: <see cref="Click"/> is raised when it is pressed and
    /// released with the left button. Place it like any element (a <see cref="FigureRect"/>, an inset of an axes, ...).
    /// </summary>
    public class Button : FigureElement, ISkiaRenderable, IInputElement
    {
        /// <summary>A button with no text.</summary>
        public Button() { }

        /// <summary>A button showing <paramref name="text"/>.</summary>
        public Button(string text)
        {
            Text = text;
        }

        /// <summary>The text on the button.</summary>
        public string Text { get; set; } = "";

        /// <summary>Raised when the button is clicked.</summary>
        public event EventHandler Click;

        /// <summary>True while the left button is held down on it.</summary>
        public bool IsPressed { get; private set; }

        /// <summary>False to show the button grayed out and ignore clicks.</summary>
        public bool IsEnabled { get; set; } = true;

        /// <summary>Background color.</summary>
        public Color FillColor { get; set; } = new Color(245, 245, 245);
        /// <summary>Background color while pressed.</summary>
        public Color PressedFillColor { get; set; } = new Color(210, 225, 245);
        /// <summary>Border color.</summary>
        public Color LineColor { get; set; } = new Color(150, 150, 150);
        /// <summary>Text color.</summary>
        public Color FontColor { get; set; } = Colors.Black;
        /// <summary>Text size, in pixels.</summary>
        public float FontSize { get; set; } = 13;

        /// <inheritdoc/>
        protected override int DefaultZOrder { get { return 100; } }

        /// <summary>Clicks the button from code.</summary>
        public void PerformClick()
        {
            if (!IsEnabled) return;
            EventHandler handler = Click;
            if (handler != null) handler(this, EventArgs.Empty);
        }

        /// <inheritdoc/>
        public InputResult Execute(UserInputProcessor input, IUserAction action)
        {
            var button = action as IMouseButtonAction;
            if (button != null && button.Button == MouseButton.Left && IsEnabled)
            {
                if (button.IsPressed)
                {
                    IsPressed = true;
                    return InputResult.Primary;
                }
                if (!IsPressed) return InputResult.None;
                IsPressed = false;
                if (LastRect.Contains(button.Pixel)) PerformClick();
                return InputResult.Done;
            }
            // while held, the button keeps the mouse; elsewhere it lets the gestures have it
            return IsPressed ? InputResult.Primary : InputResult.None;
        }

        /// <inheritdoc/>
        public void Render(SKCanvas canvas, PixelRect rect, SkiaRenderOptions options)
        {
            var r = new SKRect(rect.Left + 0.5f, rect.Top + 0.5f, rect.Right - 0.5f, rect.Bottom - 0.5f);
            Color back = IsPressed ? PressedFillColor : FillColor;
            using (var fill = new SKPaint { Color = new SKColor(back.R, back.G, back.B, back.A), Style = SKPaintStyle.Fill, IsAntialias = true })
                canvas.DrawRoundRect(r, 4, 4, fill);
            using (var border = new SKPaint { Color = new SKColor(LineColor.R, LineColor.G, LineColor.B, LineColor.A), Style = SKPaintStyle.Stroke, StrokeWidth = 1, IsAntialias = true })
                canvas.DrawRoundRect(r, 4, 4, border);
            if (string.IsNullOrEmpty(Text)) return;
            Color ink = IsEnabled ? FontColor : new Color(150, 150, 150);
            using (var text = new SKPaint { Color = new SKColor(ink.R, ink.G, ink.B, ink.A), TextSize = FontSize, IsAntialias = true, TextAlign = SKTextAlign.Center })
            {
                SKFontMetrics m = text.FontMetrics;
                canvas.DrawText(Text, rect.Center.X, rect.Center.Y - (m.Ascent + m.Descent) / 2, text);
            }
        }
    }
}
