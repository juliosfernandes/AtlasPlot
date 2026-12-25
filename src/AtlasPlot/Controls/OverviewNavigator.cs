using System;
using AtlasPlot.Interactivity;
using AtlasPlot.Interactivity.UserActions;
using AtlasPlot.Skia;
using SkiaSharp;
using Color = ScottPlot.Color;
using Pixel = ScottPlot.Pixel;
using PixelRect = ScottPlot.PixelRect;

namespace AtlasPlot.Controls
{
    /// <summary>
    /// A window over an overview axes (a small plot of the whole data) that shows and sets the X range of a main
    /// axes, as the range selectors of financial and signal charts do. Drag the window to move the range, its edges to
    /// change it, or click beside it to jump there; panning or zooming the main axes moves the window. What lies
    /// outside the range is shaded. <see cref="AddTo"/> puts one over the overview axes.
    /// </summary>
    public class OverviewNavigator : Control, ISkiaRenderable, IInputElement, IHoverable
    {
        internal override bool FollowsViews { get { return true; } }

        private enum Grab { None, Move, Left, Right }

        private Grab grab = Grab.None, hover = Grab.None;
        private double grabX, grabLeft, grabRight;

        /// <summary>A window over <paramref name="overview"/> that sets the X range of <paramref name="main"/>.</summary>
        public OverviewNavigator(Axes2D main, Axes2D overview)
        {
            Main = main ?? throw new ArgumentNullException(nameof(main));
            Overview = overview ?? throw new ArgumentNullException(nameof(overview));
        }

        /// <summary>The axes whose X range it shows and sets.</summary>
        public Axes2D Main { get; private set; }
        /// <summary>The axes it is drawn over (the whole data).</summary>
        public Axes2D Overview { get; private set; }
        /// <summary>The shade over what is outside the range.</summary>
        public Color ShadeColor { get { return shadeColor; } set { SetProperty(ref shadeColor, value); } }
        private Color shadeColor = new Color(36, 36, 36, 70);
        /// <summary>The window's border and handles.</summary>
        public Color WindowColor { get { return windowColor; } set { SetProperty(ref windowColor, value); } }
        private Color windowColor = new Color(15, 108, 189);
        /// <summary>The narrowest range, as a fraction of the overview's X range.</summary>
        public double MinimumFraction { get { return minimumFraction; } set { SetProperty(ref minimumFraction, value); } }
        private double minimumFraction = 0.01;

        /// <summary>Raised when the window changes the main axes' range.</summary>
        public event EventHandler RangeChanged;

        /// <inheritdoc/>
        protected override int DefaultZIndex { get { return Overview.ZIndex + 1; } }

        /// <summary>Puts a navigator over <paramref name="overview"/>, linked to <paramref name="main"/>, and returns it.</summary>
        public static OverviewNavigator AddTo(Axes2D main, Axes2D overview)
        {
            var navigator = new OverviewNavigator(main, overview);
            overview.AddHosted(navigator, new AnchorPlacement(AnchorEdges.All) { Parent = overview });
            return navigator;
        }

        private void Window(out float left, out float right, out SKRect data)
        {
            ScottPlot.AxisLimits main = Main.Plot.Axes.GetLimits();
            ScottPlot.AxisLimits all = Overview.Plot.Axes.GetLimits();
            Pixel a = Overview.GetPixel(all.Left, all.Top), b = Overview.GetPixel(all.Right, all.Bottom);
            data = new SKRect(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Max(a.X, b.X), Math.Max(a.Y, b.Y));
            left = Math.Max(data.Left, Math.Min(data.Right, Overview.GetPixel(main.Left, all.Bottom).X));
            right = Math.Max(data.Left, Math.Min(data.Right, Overview.GetPixel(main.Right, all.Bottom).X));
        }

        private Grab GrabAt(Pixel p)
        {
            float left, right;
            SKRect data;
            Window(out left, out right, out data);
            if (!data.Contains(p.X, p.Y)) return Grab.None;
            if (Math.Abs(p.X - left) <= 6) return Grab.Left;
            if (Math.Abs(p.X - right) <= 6) return Grab.Right;
            return p.X > left && p.X < right ? Grab.Move : Grab.None;
        }

        private void SetRange(double left, double right)
        {
            ScottPlot.AxisLimits all = Overview.Plot.Axes.GetLimits();
            double span = all.Right - all.Left, min = span * MinimumFraction;
            if (right - left < min) { if (grab == Grab.Left) left = right - min; else right = left + min; }
            Main.Plot.Axes.SetLimitsX(left, right);
            RaiseChanged(RangeChanged);
        }

        InputResult IInputElement.Execute(UserInputProcessor input, IUserAction action)
        {
            var mouse = action as IMouseAction;
            if (mouse == null) return InputResult.None;
            var button = mouse as IMouseButtonAction;
            if (button != null && button.Button == MouseButton.Left)
            {
                if (button.IsPressed)
                {
                    float left, right;
                    SKRect data;
                    Window(out left, out right, out data);
                    if (!data.Contains(mouse.Pixel.X, mouse.Pixel.Y)) return InputResult.None;
                    ScottPlot.AxisLimits main = Main.Plot.Axes.GetLimits();
                    grab = GrabAt(mouse.Pixel);
                    double x = Overview.GetCoordinates(mouse.Pixel).X;
                    if (grab == Grab.None)
                    {
                        // beside the window: the range jumps there, centered, and follows the mouse
                        double half = (main.Right - main.Left) / 2;
                        SetRange(x - half, x + half);
                        main = Main.Plot.Axes.GetLimits();
                        grab = Grab.Move;
                    }
                    grabX = x;
                    grabLeft = main.Left;
                    grabRight = main.Right;
                    return InputResult.Primary;
                }
                if (grab == Grab.None) return InputResult.None;
                grab = Grab.None;
                return InputResult.Done;
            }
            if (grab != Grab.None)
            {
                if (mouse is MouseMove)
                {
                    double x = Overview.GetCoordinates(mouse.Pixel).X, dx = x - grabX;
                    if (grab == Grab.Move) SetRange(grabLeft + dx, grabRight + dx);
                    else if (grab == Grab.Left) SetRange(Math.Min(grabLeft + dx, grabRight), grabRight);
                    else SetRange(grabLeft, Math.Max(grabRight + dx, grabLeft));
                }
                return InputResult.Primary;
            }
            if (mouse is MouseMove)
            {
                Grab now = GrabAt(mouse.Pixel);
                if (now == hover) return InputResult.None;
                hover = now;
                return InputResult.Redraw;
            }
            return InputResult.None;
        }

        void IHoverable.OnPointerEntered(ItemPointerEventArgs e) { }

        void IHoverable.OnPointerExited(ItemPointerEventArgs e) { hover = Grab.None; }

        /// <inheritdoc/>
        public void Render(SKCanvas canvas, PixelRect rect, SkiaRenderOptions options)
        {
            float left, right;
            SKRect data;
            Window(out left, out right, out data);
            using (SKPaint shade = ControlPainter.Fill(ShadeColor))
            {
                canvas.DrawRect(new SKRect(data.Left, data.Top, left, data.Bottom), shade);
                canvas.DrawRect(new SKRect(right, data.Top, data.Right, data.Bottom), shade);
            }
            bool active = (grab != Grab.None || hover != Grab.None) && !options.Vector;
            using (SKPaint fill = ControlPainter.Fill(WindowColor.WithAlpha((byte)(active ? 30 : 14)))) canvas.DrawRect(new SKRect(left, data.Top, right, data.Bottom), fill);
            using (SKPaint border = ControlPainter.Stroke(WindowColor, 1.5f)) canvas.DrawRect(new SKRect(left, data.Top + 0.75f, right, data.Bottom - 0.75f), border);
            // grips on both edges
            foreach (float x in new[] { left, right })
                using (SKPaint grip = ControlPainter.Fill(WindowColor))
                {
                    var g = new SKRect(x - 3.5f, data.MidY - 12, x + 3.5f, data.MidY + 12);
                    canvas.DrawRoundRect(g, 3, 3, grip);
                    using (SKPaint line = ControlPainter.Stroke(new Color(255, 255, 255), 1))
                        canvas.DrawLine(x, g.Top + 6, x, g.Bottom - 6, line);
                }
        }
    }
}
