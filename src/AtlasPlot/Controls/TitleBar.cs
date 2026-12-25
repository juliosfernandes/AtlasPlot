using System;
using AtlasPlot.Icons;
using AtlasPlot.Interactivity;
using AtlasPlot.Interactivity.UserActions;
using AtlasPlot.Skia;
using SkiaSharp;
using Color = ScottPlot.Color;
using Pixel = ScottPlot.Pixel;
using PixelRect = ScottPlot.PixelRect;

namespace AtlasPlot.Controls
{
    /// <summary>A button of a <see cref="TitleBar"/>.</summary>
    public enum TitleBarButton
    {
        /// <summary>Minimizes the window.</summary>
        Minimize,
        /// <summary>Maximizes the window, or restores it.</summary>
        Maximize,
        /// <summary>Closes the window.</summary>
        Close,
    }

    /// <summary>What a click on a <see cref="TitleBar"/> button is about to do; <see cref="Cancel"/> stops it.</summary>
    public class TitleBarButtonEventArgs : EventArgs
    {
        /// <summary>A click on <paramref name="button"/>.</summary>
        public TitleBarButtonEventArgs(TitleBarButton button) { Button = button; }

        /// <summary>The button clicked.</summary>
        public TitleBarButton Button { get; private set; }

        /// <summary>True to keep the window as it is (ask before closing, say).</summary>
        public bool Cancel { get; set; }
    }

    /// <summary>The look of a <see cref="TitleBar"/>.</summary>
    public class TitleBarStyle
    {
        /// <summary>Background.</summary>
        public Color FillColor { get; set; } = new Color(245, 245, 245);

        /// <summary>The title and the button glyphs.</summary>
        public Color TextColor { get; set; } = new Color(36, 36, 36);

        /// <summary>The title and the button glyphs while another window is the active one (<see cref="TitleBar.IsActive"/>).</summary>
        public Color InactiveTextColor { get; set; } = new Color(140, 146, 156);

        /// <summary>Background of a button under the mouse.</summary>
        public Color HoverColor { get; set; } = new Color(0, 0, 0, 22);

        /// <summary>Background of a button pressed.</summary>
        public Color PressedColor { get; set; } = new Color(0, 0, 0, 40);

        /// <summary>Background of the close button under the mouse.</summary>
        public Color CloseHoverColor { get; set; } = new Color(196, 43, 28);

        /// <summary>The glyph of the close button under the mouse.</summary>
        public Color CloseHoverTextColor { get; set; } = new Color(255, 255, 255);

        /// <summary>A line along the bottom (transparent for none).</summary>
        public Color BorderColor { get; set; } = new Color(224, 224, 224);

        /// <summary>Font family, or null for the default.</summary>
        public string FontName { get; set; }

        /// <summary>Font size of the title.</summary>
        public float FontSize { get; set; } = 13;

        /// <summary>Bold title.</summary>
        public bool Bold { get; set; }

        /// <summary>Height of the bar.</summary>
        public float Height { get; set; } = 32;

        /// <summary>Width of each button.</summary>
        public float ButtonWidth { get; set; } = 46;

        /// <summary>A copy, to change without touching this one.</summary>
        public TitleBarStyle Clone() { return (TitleBarStyle)MemberwiseClone(); }

        /// <summary>Light gray, as Windows 11.</summary>
        public static TitleBarStyle Light() { return new TitleBarStyle(); }

        /// <summary>Dark gray.</summary>
        public static TitleBarStyle Dark()
        {
            return new TitleBarStyle
            {
                FillColor = new Color(32, 32, 32),
                TextColor = new Color(245, 245, 245),
                InactiveTextColor = new Color(140, 146, 156),
                HoverColor = new Color(255, 255, 255, 25),
                PressedColor = new Color(255, 255, 255, 45),
                BorderColor = new Color(61, 61, 61),
            };
        }

        /// <summary>A colored bar with white text.</summary>
        public static TitleBarStyle Accent(Color? color = null)
        {
            Color c = color ?? new Color(15, 108, 189);
            return new TitleBarStyle
            {
                FillColor = c,
                TextColor = new Color(255, 255, 255),
                InactiveTextColor = new Color(255, 255, 255, 150),
                HoverColor = new Color(255, 255, 255, 40),
                PressedColor = new Color(255, 255, 255, 70),
                BorderColor = ScottPlot.Colors.Transparent,
            };
        }
    }

    /// <summary>
    /// A window's title bar drawn in the figure: an icon, a title, and minimize, maximize (restore) and close buttons.
    /// A drag on it moves the window and a double click maximizes or restores it, through the window the control gives
    /// the figure (<see cref="Figure.Window"/>). Dock it along the top (<c>figure.Add(bar, DockPlacement.Top)</c>). The
    /// WinForms control's <c>ReplaceTitleBar()</c> and the Avalonia view's do it in place of the window's own bar. In a
    /// browser (no window) the buttons only raise <see cref="ButtonClicked"/>.
    /// </summary>
    public class TitleBar : Control, ISkiaRenderable, IInputElement, IHoverable, IDesiredSize
    {
        private int hover = -1, pressed = -1;   // the button under the mouse and the one held: 0 minimize, 1 maximize, 2 close
        private DateTime lastPress;
        private Pixel lastPressPixel;

        /// <summary>A title bar showing <paramref name="title"/>.</summary>
        public TitleBar(string title = "") { Title = title; }

        /// <summary>The title.</summary>
        public string Title { get { return titleValue; } set { SetProperty(ref titleValue, value); } }
        private string titleValue;

        /// <summary>The picture at the left, or null.</summary>
        public IconSource Icon { get { return iconValue; } set { SetProperty(ref iconValue, value); } }
        private IconSource iconValue;

        /// <summary>Where the title goes: at the left (after the icon) or centered.</summary>
        public bool CenterTitle { get { return centerTitle; } set { SetProperty(ref centerTitle, value); } }
        private bool centerTitle;

        /// <summary>Whether the minimize button shows.</summary>
        public bool ShowMinimize { get { return showMinimize; } set { SetProperty(ref showMinimize, value); } }
        private bool showMinimize = true;

        /// <summary>Whether the maximize (restore) button shows.</summary>
        public bool ShowMaximize { get { return showMaximize; } set { SetProperty(ref showMaximize, value); } }
        private bool showMaximize = true;

        /// <summary>Whether the close button shows.</summary>
        public bool ShowClose { get { return showClose; } set { SetProperty(ref showClose, value); } }
        private bool showClose = true;

        /// <summary>Whether a drag on the bar moves the window and a double click maximizes it (default true).</summary>
        public bool CanMove { get { return canMove; } set { SetProperty(ref canMove, value); } }
        private bool canMove = true;

        /// <summary>False to show the title and the glyphs in <see cref="TitleBarStyle.InactiveTextColor"/>, as a window that is not the active one does.</summary>
        public bool IsActive { get { return isActive; } set { SetProperty(ref isActive, value); } }
        private bool isActive = true;

        /// <summary>The look.</summary>
        public TitleBarStyle Style { get { return style; } set { SetProperty(ref style, value); SetByHand("Style"); } }
        private TitleBarStyle style = TitleBarStyle.Light();

        /// <summary>Raised when a button is clicked, before the window does it (set Cancel to stop it).</summary>
        public event EventHandler<TitleBarButtonEventArgs> ButtonClicked;

        /// <inheritdoc/>
        public ScottPlot.PixelSize DesiredSize { get { return new ScottPlot.PixelSize(400, Style.Height); } }

        /// <inheritdoc/>
        protected override int DefaultZIndex { get { return 120; } }

        private bool IsMaximized { get { return Figure != null && Figure.Window != null && Figure.Window.IsMaximized; } }

        private bool Shows(int button)
        {
            return button == 0 ? ShowMinimize : button == 1 ? ShowMaximize : ShowClose;
        }

        // the buttons from the right: close, maximize, minimize
        private SKRect ButtonRect(PixelRect r, int button) { return ButtonRect(r, button, Style.ButtonWidth); }

        private SKRect ButtonRect(PixelRect r, int button, float width)
        {
            float right = r.Right;
            for (int b = 2; b >= 0; b--)
            {
                if (!Shows(b)) continue;
                var rect = new SKRect(right - width, r.Top, right, r.Bottom);
                if (b == button) return rect;
                right -= width;
            }
            return SKRect.Empty;
        }

        private int ButtonAt(Pixel p)
        {
            for (int b = 0; b < 3; b++)
                if (Shows(b) && ButtonRect(LastRect, b).Contains(p.X, p.Y)) return b;
            return -1;
        }

        /// <summary>Does what <paramref name="button"/> does, as a click on it (raises <see cref="ButtonClicked"/> first).</summary>
        public void PerformClick(TitleBarButton button)
        {
            var e = new TitleBarButtonEventArgs(button);
            EventHandler<TitleBarButtonEventArgs> handler = ButtonClicked;
            if (handler != null) handler(this, e);
            if (e.Cancel || Figure == null || Figure.Window == null) return;
            IFigureWindow window = Figure.Window;
            switch (button)
            {
                case TitleBarButton.Minimize: window.Minimize(); break;
                case TitleBarButton.Maximize: window.ToggleMaximize(); break;
                default: window.Close(); break;
            }
        }

        InputResult IInputElement.Execute(UserInputProcessor input, IUserAction action)
        {
            if (!IsEnabled) return InputResult.None;
            var button = action as IMouseButtonAction;
            if (action is MouseMove)
            {
                int h = ButtonAt(((MouseMove)action).Pixel);
                if (h == hover) return pressed >= 0 ? InputResult.Primary : InputResult.None;
                hover = h;
                Invalidate();
                return pressed >= 0 ? InputResult.Held : InputResult.None;
            }
            if (button == null || button.Button != MouseButton.Left) return pressed >= 0 ? InputResult.Primary : InputResult.None;

            // the buttons act when released over them, and keep the whole click
            if (!button.IsPressed)
            {
                if (pressed < 0) return InputResult.None;
                int held = pressed;
                pressed = -1;
                if (ButtonAt(button.Pixel) == held) PerformClick((TitleBarButton)held);
                return InputResult.Done;
            }
            int b = ButtonAt(button.Pixel);
            if (b >= 0)
            {
                pressed = b;
                return InputResult.Primary;
            }
            if (!CanMove) return InputResult.Done;
            // a second press soon after the first, near it, is a double click: maximize or restore
            DateTime now = DateTime.Now;
            bool twice = (now - lastPress).TotalMilliseconds <= input.DoubleClickMilliseconds && lastPressPixel.DistanceFrom(button.Pixel) <= input.DragThreshold;
            lastPress = twice ? DateTime.MinValue : now;
            lastPressPixel = button.Pixel;
            if (Figure != null && Figure.Window != null)
            {
                if (twice) { if (ShowMaximize) PerformClick(TitleBarButton.Maximize); }
                else Figure.Window.BeginMove();
            }
            return InputResult.Done;
        }

        void IHoverable.OnPointerEntered(ItemPointerEventArgs e) { }

        void IHoverable.OnPointerExited(ItemPointerEventArgs e) { hover = -1; }

        /// <inheritdoc/>
        public void Render(SKCanvas canvas, PixelRect rect, SkiaRenderOptions options) { Draw(canvas, rect, !options.Vector, hover, pressed, Style.ButtonWidth, false); }

        // of a minimized window inside another, which is nothing but its bar: short, and its first button restores
        internal const float MinimizedButtonWidth = 22;

        internal void DrawMinimized(SKCanvas canvas, PixelRect rect, int over, int down) { Draw(canvas, rect, true, over, down, MinimizedButtonWidth, true); }

        internal int MinimizedButtonAt(PixelRect rect, Pixel p)
        {
            for (int b = 0; b < 3; b++)
                if (Shows(b) && ButtonRect(rect, b, MinimizedButtonWidth).Contains(p.X, p.Y)) return b;
            return -1;
        }

        private void Draw(SKCanvas canvas, PixelRect rect, bool live, int hover, int pressed, float buttonWidth, bool minimized)
        {
            TitleBarStyle s = Style;
            var r = new SKRect(rect.Left, rect.Top, rect.Right, rect.Bottom);
            using (SKPaint fill = ControlPainter.Fill(s.FillColor)) canvas.DrawRect(r, fill);
            if (s.BorderColor.A > 0)
                using (SKPaint line = ControlPainter.Stroke(s.BorderColor, 1)) canvas.DrawLine(r.Left, r.Bottom - 0.5f, r.Right, r.Bottom - 0.5f, line);

            Color ink = IsActive ? s.TextColor : s.InactiveTextColor;
            float x = r.Left + (minimized ? 6 : 10);
            if (Icon != null)
            {
                float size = Math.Min(minimized ? 16 : 18, r.Height - 10);
                Icon.Draw(canvas, new SKRect(x, r.MidY - size / 2, x + size, r.MidY + size / 2), ink);
                x += size + (minimized ? 5 : 8);
            }
            float buttons = 0;
            for (int b = 0; b < 3; b++) if (Shows(b)) buttons += buttonWidth;
            using (SKPaint text = ControlPainter.Text(s.FontName, minimized ? s.FontSize - 1 : s.FontSize, s.Bold, ink, CenterTitle && !minimized ? SKTextAlign.Center : SKTextAlign.Left))
            {
                string title = Title ?? "";
                float room = r.Right - buttons - (minimized ? 3 : 8) - x;
                while (title.Length > 1 && text.MeasureText(title) > room) title = title.Substring(0, title.Length - 2) + "…";
                ControlPainter.DrawTextMiddle(canvas, title, CenterTitle && !minimized ? r.MidX : x, r.MidY, text);
            }

            for (int b = 0; b < 3; b++)
            {
                if (!Shows(b)) continue;
                SKRect br = ButtonRect(rect, b, buttonWidth);
                bool over = live && hover == b, down = over && pressed == b;
                Color glyph = over ? s.TextColor : ink;
                if (b == 2 && over)
                {
                    using (SKPaint fill = ControlPainter.Fill(down ? Darker(s.CloseHoverColor) : s.CloseHoverColor)) canvas.DrawRect(br, fill);
                    glyph = s.CloseHoverTextColor;
                }
                else if (over)
                    using (SKPaint fill = ControlPainter.Fill(down ? s.PressedColor : s.HoverColor)) canvas.DrawRect(br, fill);
                DrawGlyph(canvas, minimized && b == 0 ? 3 : b, br.MidX, br.MidY, IsEnabled ? glyph : glyph.WithAlpha((byte)110));
            }
        }

        private static Color Darker(Color c) { return new Color((byte)(c.R * 0.85), (byte)(c.G * 0.85), (byte)(c.B * 0.85), c.A); }

        private void DrawGlyph(SKCanvas canvas, int button, float cx, float cy, Color color)
        {
            using (SKPaint line = ControlPainter.Stroke(color, 1))
            {
                const float h = 5;
                if (button == 0) canvas.DrawLine(cx - h, cy + 0.5f, cx + h, cy + 0.5f, line);
                else if (button == 1 || button == 3)
                {
                    if (IsMaximized || button == 3)
                    {
                        // restore: two overlapping squares
                        canvas.DrawRect(new SKRect(cx - h + 0.5f, cy - h + 2.5f, cx + h - 1.5f, cy + h + 0.5f), line);
                        using (var path = new SKPath())
                        {
                            path.MoveTo(cx - h + 2.5f, cy - h + 2.5f);
                            path.LineTo(cx - h + 2.5f, cy - h + 0.5f);
                            path.LineTo(cx + h + 0.5f, cy - h + 0.5f);
                            path.LineTo(cx + h + 0.5f, cy + h - 1.5f);
                            path.LineTo(cx + h - 1.5f, cy + h - 1.5f);
                            canvas.DrawPath(path, line);
                        }
                    }
                    else canvas.DrawRect(new SKRect(cx - h + 0.5f, cy - h + 0.5f, cx + h - 0.5f, cy + h - 0.5f), line);
                }
                else
                {
                    line.StrokeWidth = 1.1f;
                    canvas.DrawLine(cx - h, cy - h, cx + h, cy + h, line);
                    canvas.DrawLine(cx - h, cy + h, cx + h, cy - h, line);
                }
            }
        }
    }
}
