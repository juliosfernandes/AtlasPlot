using System;
using System.Linq;
using AtlasPlot.Interactivity;
using AtlasPlot.Interactivity.UserActions;
using AtlasPlot.Skia;
using SkiaSharp;
using Color = ScottPlot.Color;
using Pixel = ScottPlot.Pixel;
using PixelRect = ScottPlot.PixelRect;

namespace AtlasPlot.Widgets
{
    /// <summary>
    /// A window drawn in the figure, such as a tool palette: a title bar that drags it around (it stays inside the
    /// figure), buttons to collapse it to its title bar and to close it, and the controls it stacks below, which
    /// scroll when they do not fit. A press anywhere on it brings it in front of the other windows.
    /// </summary>
    public class FloatingWindow : StackContainer
    {
        private const float ButtonSize = 22;
        private bool collapsed, moving;
        private int pressedButton = -1;   // the collapse (0) or close (1) button held down
        private Pixel grab;
        private float grabX, grabY;
        private int hoverButton = -1;   // 0 collapse, 1 close
        private static int topZ = 500;

        /// <summary>A window titled <paramref name="title"/> at (<paramref name="x"/>, <paramref name="y"/>), <paramref name="width"/> × <paramref name="height"/> pixels.</summary>
        public FloatingWindow(string title, float x = 20, float y = 20, float width = 260, float height = 300)
        {
            Title = title;
            X = x;
            Y = y;
            Width = width;
            Height = height;
            Placement = new WindowPlacement(this);
        }

        /// <summary>The title.</summary>
        public string Title { get { return titleValue; } set { SetProperty(ref titleValue, value); } }
        private string titleValue;
        /// <summary>Left edge, in figure pixels (kept inside the figure).</summary>
        public float X { get { return xValue; } set { SetProperty(ref xValue, value); } }
        private float xValue;
        /// <summary>Top edge, in figure pixels (kept inside the figure).</summary>
        public float Y { get { return yValue; } set { SetProperty(ref yValue, value); } }
        private float yValue;
        /// <summary>Width, in pixels.</summary>
        public float Width { get { return widthValue; } set { SetProperty(ref widthValue, value); } }
        private float widthValue;
        /// <summary>Height when open, in pixels (0: as high as its controls want).</summary>
        public float Height { get { return heightValue; } set { SetProperty(ref heightValue, value); } }
        private float heightValue;
        /// <summary>Shows the button that collapses it to its title bar.</summary>
        public bool CanCollapse { get { return canCollapse; } set { SetProperty(ref canCollapse, value); } }
        private bool canCollapse = true;
        /// <summary>Shows the button that closes (hides) it.</summary>
        public bool CanClose { get { return canClose; } set { SetProperty(ref canClose, value); } }
        private bool canClose = true;

        /// <summary>Raised when the close button hides it.</summary>
        public event EventHandler Closed;

        /// <inheritdoc/>
        protected override int DefaultZOrder { get { return 500; } }

        /// <summary>True when only its title bar shows.</summary>
        public bool IsCollapsed { get { return collapsed; } set { SetProperty(ref collapsed, value); } }

        /// <inheritdoc/>
        protected internal override bool ShowsChildren { get { return !collapsed; } }

        /// <inheritdoc/>
        protected override bool CanScroll { get { return true; } }

        /// <inheritdoc/>
        protected override float HeaderHeight { get { return Style.TitleFontSize + 20; } }

        /// <summary>Brings it in front of the other windows.</summary>
        public void BringToFront()
        {
            if (Figure != null && Figure.Elements.OfType<FloatingWindow>().Any(w => w != this && w.ZOrder >= ZOrder)) ZOrder = ++topZ;
        }

        /// <summary>Its rectangle in a figure area: where it was put, kept inside.</summary>
        private sealed class WindowPlacement : Placement
        {
            private readonly FloatingWindow window;
            public WindowPlacement(FloatingWindow window) { this.window = window; }

            public override PixelRect Resolve(PixelRect area, Func<FigureElement, PixelRect> rectOf)
            {
                FloatingWindow w = window;
                float width = Math.Min(w.Width, area.Width);
                float height = w.collapsed ? w.HeaderHeight : w.Height > 0 ? w.Height : w.DesiredSize.Height;
                height = Math.Min(height, area.Height);
                float x = Math.Max(area.Left, Math.Min(area.Right - width, w.X));
                float y = Math.Max(area.Top, Math.Min(area.Bottom - height, w.Y));
                return new PixelRect((float)Math.Round(x), (float)Math.Round(x + width), (float)Math.Round(y + height), (float)Math.Round(y));
            }
        }

        private SKRect ButtonRect(PixelRect r, int which)
        {
            float right = r.Right - 8 - (which == 1 ? 0 : (CanClose ? ButtonSize + 4 : 0));
            float mid = r.Top + HeaderHeight / 2;
            return new SKRect(right - ButtonSize, mid - ButtonSize / 2, right, mid + ButtonSize / 2);
        }

        private int ButtonAt(Pixel p)
        {
            PixelRect r = LastRect;
            if (CanClose && ButtonRect(r, 1).Contains(p.X, p.Y)) return 1;
            if (CanCollapse && ButtonRect(r, 0).Contains(p.X, p.Y)) return 0;
            return -1;
        }

        /// <inheritdoc/>
        protected override InputResult Execute(UserInputProcessor input, IUserAction action)
        {
            var button = action as IMouseButtonAction;
            if (button != null && button.IsPressed) BringToFront();
            return base.Execute(input, action);
        }

        /// <inheritdoc/>
        protected override InputResult OnHeaderInput(UserInputProcessor input, IUserAction action, Pixel pixel)
        {
            var button = action as IMouseButtonAction;
            if (moving)
            {
                if (action is MouseMove)
                {
                    X = grabX + pixel.X - grab.X;
                    Y = grabY + pixel.Y - grab.Y;
                    return InputResult.Primary;
                }
                if (button != null && !button.IsPressed)
                {
                    moving = false;
                    HeaderHeld = false;
                    // the placement kept it inside: remember where it really is
                    X = LastRect.Left;
                    Y = LastRect.Top;
                    return InputResult.Done;
                }
                return InputResult.Primary;
            }
            // the buttons act when released over them, and keep the whole click: the release must not reach what is
            // under the window once it closes (a player bar would pause)
            if (pressedButton >= 0)
            {
                if (button == null || button.IsPressed) return InputResult.Primary;
                int held = pressedButton;
                pressedButton = -1;
                HeaderHeld = false;
                if (ButtonAt(pixel) != held) return InputResult.Done;
                if (held == 0) { collapsed = !collapsed; return InputResult.Done; }
                IsVisible = false;
                RaiseChanged(Closed);
                return InputResult.Done;
            }
            if (button == null || button.Button != MouseButton.Left || !button.IsPressed) return InputResult.Consumed;
            int b = ButtonAt(pixel);
            if (b >= 0)
            {
                pressedButton = b;
                HeaderHeld = true;
                return InputResult.Primary;
            }
            moving = true;
            HeaderHeld = true;
            grab = pixel;
            grabX = LastRect.Left;
            grabY = LastRect.Top;
            return InputResult.Primary;
        }

        /// <inheritdoc/>
        protected override bool OnHover(Pixel? pixel)
        {
            int now = pixel.HasValue ? ButtonAt(pixel.Value) : -1;
            if (now == hoverButton) return false;
            hoverButton = now;
            return true;
        }

        /// <inheritdoc/>
        protected override void DrawHeader(SKCanvas canvas, PixelRect rect, SkiaRenderOptions options)
        {
            PanelStyle s = Style;
            float h = HeaderHeight, mid = rect.Top + h / 2;
            DrawTitle(canvas, Title, rect.Left + s.Padding, mid, rect.Right - 8 - 2 * (ButtonSize + 4));
            if (!collapsed)
                using (var line = new SKPaint { Color = ControlPainter.Sk(s.TabLineColor), StrokeWidth = 1 })
                    canvas.DrawLine(rect.Left + 1, (float)Math.Round(rect.Top + h) - 0.5f, rect.Right - 1, (float)Math.Round(rect.Top + h) - 0.5f, line);
            for (int which = 0; which < 2; which++)
            {
                if (which == 0 && !CanCollapse || which == 1 && !CanClose) continue;
                SKRect b = ButtonRect(rect, which);
                if (hoverButton == which && !options.Vector)
                    using (SKPaint fill = ControlPainter.Fill(which == 1 ? new Color(239, 68, 68, 40) : new Color(s.TitleColor.R, s.TitleColor.G, s.TitleColor.B, 22)))
                        canvas.DrawRoundRect(b, 5, 5, fill);
                using (SKPaint ink = ControlPainter.Stroke(s.TitleColor, 1.6f))
                {
                    if (which == 1)
                    {
                        canvas.DrawLine(b.MidX - 4, b.MidY - 4, b.MidX + 4, b.MidY + 4, ink);
                        canvas.DrawLine(b.MidX - 4, b.MidY + 4, b.MidX + 4, b.MidY - 4, ink);
                    }
                    else if (collapsed)
                        using (var path = new SKPath())
                        {
                            path.MoveTo(b.MidX - 4.5f, b.MidY - 2); path.LineTo(b.MidX, b.MidY + 2.5f); path.LineTo(b.MidX + 4.5f, b.MidY - 2);
                            canvas.DrawPath(path, ink);
                        }
                    else canvas.DrawLine(b.MidX - 5, b.MidY, b.MidX + 5, b.MidY, ink);
                }
            }
        }
    }
}
