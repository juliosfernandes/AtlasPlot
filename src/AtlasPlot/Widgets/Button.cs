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
    /// released with the left button (or a finger). It lights up under the mouse and looks the way its
    /// <see cref="Style"/> says (<see cref="ControlStyle.Light"/> by default: rounded, a soft shadow). Place it like any
    /// element (a <see cref="FigureRect"/>, an inset of an axes, ...).
    /// </summary>
    public class Button : FigureElement, ISkiaRenderable, IInputElement, IHoverable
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

        /// <summary>True while the mouse is over it.</summary>
        public bool IsPointerOver { get; private set; }

        /// <summary>False to show the button grayed out and ignore clicks.</summary>
        public bool IsEnabled { get; set; } = true;

        /// <summary>The look: corners, colors of each state, border, shadow, font. Presets: <see cref="ControlStyle.Light"/>, Dark, Accent, Outline.</summary>
        public ControlStyle Style { get; set; } = ControlStyle.Light();

        /// <summary>Background color (<see cref="ControlStyle.Fill"/> of <see cref="Style"/>).</summary>
        public Color FillColor { get { return Style.Fill; } set { Style.Fill = value; } }

        /// <summary>Background color while pressed (<see cref="ControlStyle.PressedFill"/>).</summary>
        public Color PressedFillColor { get { return Style.PressedFill; } set { Style.PressedFill = value; } }

        /// <summary>Border color (<see cref="ControlStyle.BorderColor"/>).</summary>
        public Color LineColor { get { return Style.BorderColor; } set { Style.BorderColor = value; } }

        /// <summary>Text color (<see cref="ControlStyle.TextColor"/>).</summary>
        public Color FontColor { get { return Style.TextColor; } set { Style.TextColor = value; } }

        /// <summary>Text size, in pixels (<see cref="ControlStyle.FontSize"/>).</summary>
        public float FontSize { get { return Style.FontSize; } set { Style.FontSize = value; } }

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

        void IHoverable.OnPointerEntered(ItemPointerEventArgs e) { IsPointerOver = true; }

        void IHoverable.OnPointerExited(ItemPointerEventArgs e) { IsPointerOver = false; }

        /// <inheritdoc/>
        public void Render(SKCanvas canvas, PixelRect rect, SkiaRenderOptions options)
        {
            ControlPainter.Draw(canvas, rect, Style, ControlPainter.StateOf(IsEnabled, IsPressed, IsPointerOver && !options.Vector), Text);
        }
    }
}
