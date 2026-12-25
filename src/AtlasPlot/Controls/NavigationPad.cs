using System;
using AtlasPlot.Animations;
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
    /// On-screen navigation for an axes, for a touch screen or a mouse: a joystick in a ring of four arrows, and
    /// zoom in, zoom out and home buttons. Dragging the joystick turns a 3D view (pans a 2D one) as long as it is
    /// held, faster the farther it is pushed; the arrows pan while pressed; the buttons zoom while pressed. It works
    /// with any axes through its capabilities (<see cref="IRotatable"/>, <see cref="IPannable"/>,
    /// <see cref="IZoomable"/>, <see cref="IAutoScalable"/>). <see cref="AddTo"/> puts one in a corner of an axes.
    /// </summary>
    public class NavigationPad : Control, ISkiaRenderable, IInputElement, IHoverable, IDesiredSize
    {
        internal override bool FollowsViews { get { return true; } }

        private enum Part { None, Stick, Up, Down, Left, Right, ZoomIn, ZoomOut, Home }

        private Part held = Part.None, hover = Part.None;
        private SKPoint stick;            // the joystick's offset from its center, in pixels
        private IFrameUpdate repeat;
        private double lastTime = double.NaN;

        /// <summary>A pad that moves <paramref name="axes"/>.</summary>
        public NavigationPad(Axes axes)
        {
            Axes = axes ?? throw new ArgumentNullException(nameof(axes));
        }

        /// <summary>The axes it moves.</summary>
        public Axes Axes { get; private set; }

        /// <summary>Degrees a second the view turns with the joystick pushed all the way.</summary>
        public double RotationSpeed { get { return rotationSpeed; } set { SetProperty(ref rotationSpeed, value); } }
        private double rotationSpeed = 120;
        /// <summary>Pixels a second the view pans (an arrow, or the joystick of a 2D axes).</summary>
        public double PanSpeed { get { return panSpeed; } set { SetProperty(ref panSpeed, value); } }
        private double panSpeed = 300;
        /// <summary>Zoom factor a second while a zoom button is held.</summary>
        public double ZoomSpeed { get { return zoomSpeed; } set { SetProperty(ref zoomSpeed, value); } }
        private double zoomSpeed = 2.5;

        /// <summary>The ring and the buttons.</summary>
        public Color FillColor { get { return fillColor; } set { SetProperty(ref fillColor, value); SetByHand("FillColor"); } }
        private Color fillColor = new Color(255, 255, 255, 220);
        /// <summary>The joystick, the arrows and the icons.</summary>
        public Color InkColor { get { return inkColor; } set { SetProperty(ref inkColor, value); SetByHand("InkColor"); } }
        private Color inkColor = new Color(66, 66, 66);
        /// <summary>The joystick's knob.</summary>
        public Color KnobColor { get { return knobColor; } set { SetProperty(ref knobColor, value); SetByHand("KnobColor"); } }
        private Color knobColor = new Color(15, 108, 189);
        /// <summary>What is held or under the mouse.</summary>
        public Color HoverColor { get { return hoverColor; } set { SetProperty(ref hoverColor, value); } }
        private Color hoverColor = new Color(15, 108, 189, 40);
        /// <summary>Border of the ring and the buttons.</summary>
        public Color BorderColor { get { return borderColor; } set { SetProperty(ref borderColor, value); SetByHand("BorderColor"); } }
        private Color borderColor = new Color(209, 209, 209);

        /// <inheritdoc/>
        protected override int DefaultZIndex { get { return Axes.ZIndex + 50; } }

        /// <inheritdoc/>
        public ScottPlot.PixelSize DesiredSize { get { return new ScottPlot.PixelSize(150, 110); } }

        /// <summary>Puts a pad in the bottom left corner of <paramref name="axes"/> and returns it.</summary>
        public static NavigationPad AddTo(Axes axes)
        {
            var pad = new NavigationPad(axes);
            axes.AddHosted(pad, new AnchorPlacement(AnchorEdges.Bottom | AnchorEdges.Left, 150, 110) { Parent = axes }.WithMargin(8));
            return pad;
        }

        private void Geometry(PixelRect r, out SKPoint center, out float radius, out SKRect zoomIn, out SKRect zoomOut, out SKRect home)
        {
            radius = Math.Min(r.Height, r.Width - 44) / 2 - 2;
            center = new SKPoint(r.Left + radius + 2, (r.Top + r.Bottom) / 2);
            float bx = center.X + radius + 10, size = Math.Min(30, (r.Height - 8) / 3);
            zoomIn = SKRect.Create(bx, center.Y - size * 1.5f - 4, size, size);
            home = SKRect.Create(bx, center.Y - size / 2, size, size);
            zoomOut = SKRect.Create(bx, center.Y + size / 2 + 4, size, size);
        }

        private Part PartAt(Pixel p)
        {
            SKPoint c;
            float radius;
            SKRect zi, zo, home;
            Geometry(LastRect, out c, out radius, out zi, out zo, out home);
            if (zi.Contains(p.X, p.Y)) return Part.ZoomIn;
            if (zo.Contains(p.X, p.Y)) return Part.ZoomOut;
            if (home.Contains(p.X, p.Y)) return Part.Home;
            float dx = p.X - c.X, dy = p.Y - c.Y, d = (float)Math.Sqrt(dx * dx + dy * dy);
            if (d > radius) return Part.None;
            if (d < radius * 0.5f) return Part.Stick;
            if (Math.Abs(dx) > Math.Abs(dy)) return dx > 0 ? Part.Right : Part.Left;
            return dy > 0 ? Part.Down : Part.Up;
        }

        private void Step(double dt)
        {
            SKPoint c;
            float radius;
            SKRect zi, zo, home;
            Geometry(LastRect, out c, out radius, out zi, out zo, out home);
            var rot = Axes as IRotatable;
            var pan = Axes as IPannable;
            var zoom = Axes as IZoomable;
            float reach = radius * 0.5f;
            switch (held)
            {
                case Part.Stick:
                    double fx = stick.X / reach, fy = stick.Y / reach;
                    if (rot != null) rot.Rotate(-fx * RotationSpeed * dt, fy * RotationSpeed * dt);
                    else if (pan != null) pan.Pan((float)(-fx * PanSpeed * dt), (float)(-fy * PanSpeed * dt));
                    break;
                case Part.Up: if (pan != null) pan.Pan(0, (float)(PanSpeed * dt)); break;
                case Part.Down: if (pan != null) pan.Pan(0, (float)(-PanSpeed * dt)); break;
                case Part.Left: if (pan != null) pan.Pan((float)(PanSpeed * dt), 0); break;
                case Part.Right: if (pan != null) pan.Pan((float)(-PanSpeed * dt), 0); break;
                case Part.ZoomIn: if (zoom != null) zoom.Zoom(Math.Pow(ZoomSpeed, dt), Axes.LastRect.Center); break;
                case Part.ZoomOut: if (zoom != null) zoom.Zoom(Math.Pow(ZoomSpeed, -dt), Axes.LastRect.Center); break;
            }
        }

        private void StartRepeat()
        {
            if (repeat != null || Figure == null) return;
            lastTime = double.NaN;
            repeat = new FrameUpdate(time =>
            {
                if (held == Part.None || held == Part.Home) { Figure.FrameUpdates.Remove(repeat); repeat = null; return false; }
                if (!double.IsNaN(lastTime)) Step(Math.Min(0.1, time - lastTime));
                lastTime = time;
                return true;
            });
            Figure.FrameUpdates.Add(repeat);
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
                    Part part = PartAt(button.Pixel);
                    if (part == Part.None) return InputResult.None;
                    held = part;
                    stick = new SKPoint();
                    if (part == Part.Home)
                    {
                        var auto = Axes as IAutoScalable;
                        var axes3 = Axes as Axes3D;
                        if (axes3 != null) axes3.SetOrientation(Plot3D.Camera.DefaultAzimuth, Plot3D.Camera.DefaultElevation);
                        if (auto != null) auto.AutoScale();
                    }
                    else
                    {
                        Step(0.06);   // a click moves a little at once
                        StartRepeat();
                    }
                    return InputResult.Primary;
                }
                if (held == Part.None) return InputResult.None;
                held = Part.None;
                stick = new SKPoint();
                return InputResult.Done;
            }
            if (held == Part.Stick && mouse is MouseMove)
            {
                SKPoint c;
                float radius;
                SKRect zi, zo, home;
                Geometry(LastRect, out c, out radius, out zi, out zo, out home);
                float dx = mouse.Pixel.X - c.X, dy = mouse.Pixel.Y - c.Y, d = (float)Math.Sqrt(dx * dx + dy * dy), reach = radius * 0.5f;
                if (d > reach) { dx *= reach / d; dy *= reach / d; }
                stick = new SKPoint(dx, dy);
                return InputResult.Primary;
            }
            if (held != Part.None) return InputResult.Primary;
            if (mouse is MouseMove)
            {
                Part now = PartAt(mouse.Pixel);
                if (now == hover) return now == Part.None ? InputResult.None : InputResult.Consumed;
                hover = now;
                Invalidate();   // only its own look changed
                return InputResult.Consumed;
            }
            return PartAt(mouse.Pixel) == Part.None ? InputResult.None : InputResult.Consumed;
        }

        void IHoverable.OnPointerEntered(ItemPointerEventArgs e) { }

        void IHoverable.OnPointerExited(ItemPointerEventArgs e) { hover = Part.None; }

        /// <inheritdoc/>
        public void Render(SKCanvas canvas, PixelRect rect, SkiaRenderOptions options)
        {
            SKPoint c;
            float radius;
            SKRect zi, zo, home;
            Geometry(rect, out c, out radius, out zi, out zo, out home);
            using (SKPaint fill = ControlPainter.Fill(FillColor, new Color(0, 0, 0, 40), 8, 2)) canvas.DrawCircle(c, radius, fill);
            using (SKPaint border = ControlPainter.Stroke(BorderColor, 1)) canvas.DrawCircle(c, radius - 0.5f, border);
            // the arrows; the one held or under the mouse lit
            Part[] arrows = { Part.Up, Part.Right, Part.Down, Part.Left };
            for (int i = 0; i < 4; i++)
            {
                double angle = -Math.PI / 2 + i * Math.PI / 2;
                float ax = c.X + (float)Math.Cos(angle) * radius * 0.76f, ay = c.Y + (float)Math.Sin(angle) * radius * 0.76f;
                bool lit = (held == arrows[i] || hover == arrows[i]) && !options.Vector;
                if (lit) using (SKPaint hot = ControlPainter.Fill(HoverColor)) canvas.DrawCircle(ax, ay, radius * 0.22f, hot);
                using (var path = new SKPath())
                using (SKPaint ink = ControlPainter.Fill(InkColor))
                {
                    float s = radius * 0.1f;
                    float ux = (float)Math.Cos(angle), uy = (float)Math.Sin(angle);
                    path.MoveTo(ax + ux * s, ay + uy * s);
                    path.LineTo(ax - ux * s - uy * s, ay - uy * s + ux * s);
                    path.LineTo(ax - ux * s + uy * s, ay - uy * s - ux * s);
                    path.Close();
                    canvas.DrawPath(path, ink);
                }
            }
            // the joystick
            float knob = radius * 0.3f;
            using (SKPaint well = ControlPainter.Fill(InkColor.WithAlpha(25))) canvas.DrawCircle(c, radius * 0.5f, well);
            using (SKPaint k = ControlPainter.Fill(held == Part.Stick || hover == Part.Stick && !options.Vector ? KnobColor : KnobColor.WithAlpha(200), new Color(0, 0, 0, 60), 4, 1.5f))
                canvas.DrawCircle(c.X + stick.X, c.Y + stick.Y, knob, k);
            // the buttons: +, −, home
            Part[] parts = { Part.ZoomIn, Part.Home, Part.ZoomOut };
            SKRect[] boxes = { zi, home, zo };
            for (int i = 0; i < 3; i++)
            {
                SKRect b = boxes[i];
                bool lit = (held == parts[i] || hover == parts[i]) && !options.Vector;
                using (SKPaint fill = ControlPainter.Fill(lit ? HoverColor.WithAlpha(255) : FillColor, new Color(0, 0, 0, 40), 6, 1.5f)) canvas.DrawRoundRect(b, 7, 7, fill);
                using (SKPaint border = ControlPainter.Stroke(BorderColor, 1)) canvas.DrawRoundRect(b, 7, 7, border);
                using (SKPaint ink = ControlPainter.Stroke(InkColor, 1.8f))
                {
                    float x = b.MidX, y = b.MidY, s = b.Width * 0.22f;
                    if (parts[i] != Part.Home) canvas.DrawLine(x - s, y, x + s, y, ink);
                    if (parts[i] == Part.ZoomIn) canvas.DrawLine(x, y - s, x, y + s, ink);
                    if (parts[i] == Part.Home)
                        using (var house = new SKPath())
                        {
                            house.MoveTo(x - s, y); house.LineTo(x, y - s); house.LineTo(x + s, y);
                            house.MoveTo(x - s * 0.7f, y - s * 0.2f); house.LineTo(x - s * 0.7f, y + s); house.LineTo(x + s * 0.7f, y + s); house.LineTo(x + s * 0.7f, y - s * 0.2f);
                            canvas.DrawPath(house, ink);
                        }
                }
            }
        }
    }
}
