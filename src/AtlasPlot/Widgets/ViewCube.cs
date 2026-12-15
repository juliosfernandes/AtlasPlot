using System;
using System.Collections.Generic;
using AtlasPlot.Animations;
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
    /// The navigation cube of CAD programs, for a 3D axes: a cube turned as the view is, with its faces named (Top,
    /// Front, Right...). A click on a face looks straight at it; on an edge or a corner, between the faces around it.
    /// The camera turns there smoothly while a control shows the figure. The small house button goes back to the
    /// default view. <see cref="AddTo"/> puts one in the top right corner of an axes.
    /// </summary>
    public class ViewCube : FigureElement, ISkiaRenderable, IInputElement, IHoverable, IDesiredSize
    {
        private struct Region
        {
            public SKPoint[] Corners;   // projected, in the element's pixels
            public Vec Direction;        // where the camera goes, from the target
            public double Depth;
            public int Face;             // which face it belongs to
            public bool IsCenter;
        }

        private struct Vec
        {
            public double X, Y, Z;
            public Vec(double x, double y, double z) { X = x; Y = y; Z = z; }
            public static Vec operator +(Vec a, Vec b) { return new Vec(a.X + b.X, a.Y + b.Y, a.Z + b.Z); }
            public static Vec operator *(Vec a, double k) { return new Vec(a.X * k, a.Y * k, a.Z * k); }
            public double Dot(Vec b) { return X * b.X + Y * b.Y + Z * b.Z; }
        }

        private static readonly Vec[] Normals =
        {
            new Vec(0, 0, 1), new Vec(0, 0, -1), new Vec(0, -1, 0), new Vec(0, 1, 0), new Vec(1, 0, 0), new Vec(-1, 0, 0),
        };

        private readonly List<Region> regions = new List<Region>();
        private int hover = -1;
        private bool hoverHome;
        private IFrameUpdate turning;

        /// <summary>A cube that turns <paramref name="axes"/>.</summary>
        public ViewCube(Axes3D axes)
        {
            Axes = axes ?? throw new ArgumentNullException(nameof(axes));
        }

        /// <summary>The axes it turns.</summary>
        public Axes3D Axes { get; private set; }

        /// <summary>The names on the faces: top, bottom, front (−Y), back (+Y), right (+X), left (−X).</summary>
        public string[] FaceNames { get; set; } = { "Top", "Bottom", "Front", "Back", "Right", "Left" };

        /// <summary>Color of the faces.</summary>
        public Color FaceColor { get; set; } = new Color(243, 244, 246, 235);
        /// <summary>Color of the part under the mouse.</summary>
        public Color HoverColor { get; set; } = new Color(96, 165, 250, 220);
        /// <summary>Color of the edges and the names.</summary>
        public Color EdgeColor { get; set; } = new Color(75, 85, 99);
        /// <summary>Seconds the camera takes to turn (0: at once).</summary>
        public double AnimationSeconds { get; set; } = 0.35;

        /// <inheritdoc/>
        protected override int DefaultZOrder { get { return Axes.ZOrder + 50; } }

        /// <inheritdoc/>
        public ScottPlot.PixelSize DesiredSize { get { return new ScottPlot.PixelSize(110, 110); } }

        /// <summary>Puts a cube in the top right corner of <paramref name="axes"/> and returns it.</summary>
        public static ViewCube AddTo(Axes3D axes, float size = 110)
        {
            if (axes.Figure == null) throw new InvalidOperationException("add the axes to a figure first");
            var cube = new ViewCube(axes);
            axes.Figure.Add(cube, new AnchorPlacement(AnchorEdges.Top | AnchorEdges.Right, size, size) { Parent = axes }.WithMargin(6));
            return cube;
        }

        // the camera's direction (from the target to the camera) and its right and up vectors
        private void Basis(out Vec view, out Vec right, out Vec up)
        {
            double az = Axes.Plot.Camera.Azimuth * Math.PI / 180, el = Axes.Plot.Camera.Elevation * Math.PI / 180;
            view = new Vec(Math.Cos(el) * Math.Cos(az), Math.Cos(el) * Math.Sin(az), Math.Sin(el));
            right = new Vec(-Math.Sin(az), Math.Cos(az), 0);
            up = new Vec(-Math.Sin(el) * Math.Cos(az), -Math.Sin(el) * Math.Sin(az), Math.Cos(el));
        }

        private SKRect CubeArea(PixelRect rect)
        {
            float size = Math.Min(rect.Width, rect.Height);
            return SKRect.Create(rect.Left + (rect.Width - size) / 2, rect.Top + (rect.Height - size) / 2, size, size);
        }

        private SKRect HomeButton(PixelRect rect)
        {
            SKRect area = CubeArea(rect);
            return SKRect.Create(area.Left, area.Top, 20, 20);
        }

        /// <summary>Projects the visible faces, each in 3 × 3 parts (the middle, the edges, the corners).</summary>
        private void Build(PixelRect rect)
        {
            regions.Clear();
            Vec view, right, up;
            Basis(out view, out right, out up);
            SKRect area = CubeArea(rect);
            float scale = area.Width * 0.3f;
            float cx = area.MidX, cy = area.MidY + 4;
            Func<Vec, SKPoint> project = p => new SKPoint(cx + (float)p.Dot(right) * scale, cy - (float)p.Dot(up) * scale);
            for (int f = 0; f < 6; f++)
            {
                Vec n = Normals[f];
                if (n.Dot(view) <= 0.01) continue;   // facing away
                // two axes along the face
                Vec a = Math.Abs(n.Z) > 0.5 ? new Vec(1, 0, 0) : new Vec(0, 0, 1);
                Vec b = new Vec(n.Y * a.Z - n.Z * a.Y, n.Z * a.X - n.X * a.Z, n.X * a.Y - n.Y * a.X);
                double[] cuts = { -1, -0.45, 0.45, 1 };
                for (int i = 0; i < 3; i++)
                    for (int j = 0; j < 3; j++)
                    {
                        var corners = new SKPoint[4];
                        Vec mid = n;
                        double ui = (cuts[i] + cuts[i + 1]) / 2, vj = (cuts[j] + cuts[j + 1]) / 2;
                        corners[0] = project(n + a * cuts[i] + b * cuts[j]);
                        corners[1] = project(n + a * cuts[i + 1] + b * cuts[j]);
                        corners[2] = project(n + a * cuts[i + 1] + b * cuts[j + 1]);
                        corners[3] = project(n + a * cuts[i] + b * cuts[j + 1]);
                        // the direction: the face's normal, plus the neighbouring faces' at its edges and corners
                        Vec dir = n;
                        if (i != 1) dir = dir + a * Math.Sign(ui);
                        if (j != 1) dir = dir + b * Math.Sign(vj);
                        regions.Add(new Region { Corners = corners, Direction = dir, Depth = (n + a * ui + b * vj).Dot(view), Face = f, IsCenter = i == 1 && j == 1 });
                    }
            }
            regions.Sort((x, y) => x.Depth.CompareTo(y.Depth));
        }

        private static bool Inside(SKPoint[] poly, float x, float y)
        {
            bool inside = false;
            for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
                if ((poly[i].Y > y) != (poly[j].Y > y) && x < (poly[j].X - poly[i].X) * (y - poly[i].Y) / (poly[j].Y - poly[i].Y) + poly[i].X)
                    inside = !inside;
            return inside;
        }

        private int RegionAt(Pixel p)
        {
            Build(LastRect);
            for (int i = regions.Count - 1; i >= 0; i--) if (Inside(regions[i].Corners, p.X, p.Y)) return i;
            return -1;
        }

        /// <summary>Turns the camera to look from <paramref name="azimuth"/>, <paramref name="elevation"/> (degrees).</summary>
        public void TurnTo(double azimuth, double elevation)
        {
            if (turning != null && Figure != null) Figure.FrameUpdates.Remove(turning);
            turning = null;
            double fromAz = Axes.Plot.Camera.Azimuth, fromEl = Axes.Plot.Camera.Elevation;
            double dAz = ((azimuth - fromAz) % 360 + 540) % 360 - 180;   // the short way round
            if (AnimationSeconds <= 0 || Figure == null) { Axes.SetOrientation(fromAz + dAz, elevation); return; }
            double start = double.NaN;
            turning = new FrameUpdate(time =>
            {
                if (double.IsNaN(start)) start = time;
                double t = Math.Min(1, (time - start) / AnimationSeconds);
                double e = t < 0.5 ? 4 * t * t * t : 1 - Math.Pow(-2 * t + 2, 3) / 2;
                Axes.SetOrientation(fromAz + dAz * e, fromEl + (elevation - fromEl) * e);
                if (t < 1) return true;
                if (Figure != null) Figure.FrameUpdates.Remove(turning);
                turning = null;
                return false;
            });
            Figure.FrameUpdates.Add(turning);
        }

        private void Go(Vec d)
        {
            double len = Math.Sqrt(d.Dot(d));
            d = d * (1 / len);
            double el = Math.Asin(Math.Max(-1, Math.Min(1, d.Z))) * 180 / Math.PI;
            double az = Math.Abs(d.X) < 1e-9 && Math.Abs(d.Y) < 1e-9 ? -90 : Math.Atan2(d.Y, d.X) * 180 / Math.PI;
            TurnTo(az, Math.Max(-89.9, Math.Min(89.9, el)));
        }

        InputResult IInputElement.Execute(UserInputProcessor input, IUserAction action)
        {
            var mouse = action as IMouseAction;
            if (mouse == null) return InputResult.None;
            var button = mouse as IMouseButtonAction;
            bool onHome = HomeButton(LastRect).Contains(mouse.Pixel.X, mouse.Pixel.Y);
            int at = onHome ? -1 : RegionAt(mouse.Pixel);
            if (button != null)
            {
                if (button.Button != MouseButton.Left) return at >= 0 || onHome ? InputResult.Consumed : InputResult.None;
                if (button.IsPressed) return at >= 0 || onHome ? InputResult.Consumed : InputResult.None;
                if (onHome) { TurnTo(Plot3D.Camera.DefaultAzimuth, Plot3D.Camera.DefaultElevation); return InputResult.Done; }
                if (at < 0) return InputResult.None;
                Go(regions[at].Direction);
                return InputResult.Done;
            }
            if (mouse is MouseMove)
            {
                if (at == hover && onHome == hoverHome) return at >= 0 || onHome ? InputResult.Consumed : InputResult.None;
                hover = at;
                hoverHome = onHome;
                return InputResult.Done;
            }
            return at >= 0 ? InputResult.Consumed : InputResult.None;
        }

        void IHoverable.OnPointerEntered(ItemPointerEventArgs e) { }

        void IHoverable.OnPointerExited(ItemPointerEventArgs e) { hover = -1; hoverHome = false; }

        /// <inheritdoc/>
        public void Render(SKCanvas canvas, PixelRect rect, SkiaRenderOptions options)
        {
            Build(rect);
            using (SKPaint face = ControlPainter.Fill(FaceColor))
            using (SKPaint hot = ControlPainter.Fill(HoverColor))
            using (SKPaint thin = ControlPainter.Stroke(EdgeColor.WithAlpha(60), 0.8f))
            using (var path = new SKPath())
            {
                for (int i = 0; i < regions.Count; i++)
                {
                    path.Reset();
                    path.AddPoly(regions[i].Corners, true);
                    canvas.DrawPath(path, i == hover && !options.Vector ? hot : face);
                    canvas.DrawPath(path, thin);
                }
            }
            // the outline of each visible face, and its name
            using (SKPaint edge = ControlPainter.Stroke(EdgeColor, 1.2f))
            using (SKPaint text = ControlPainter.Text(null, Math.Max(8, CubeArea(rect).Width * 0.11f), true, EdgeColor, SKTextAlign.Center))
                foreach (Region r in regions)
                {
                    if (!r.IsCenter) continue;
                    var faceCorners = new List<SKPoint>();
                    foreach (Region other in regions)
                        if (other.Face == r.Face && !other.IsCenter && Math.Abs(other.Direction.Dot(Normals[r.Face])) > 0 && IsCorner(other, r.Face))
                            faceCorners.Add(Far(other, r));
                    float sx = 0, sy = 0;
                    foreach (SKPoint p in r.Corners) { sx += p.X; sy += p.Y; }
                    SKPoint c = new SKPoint(sx / 4, sy / 4);
                    // the name, squeezed with the face as it turns away
                    float w = Math.Abs(r.Corners[1].X - r.Corners[0].X) + Math.Abs(r.Corners[3].X - r.Corners[0].X);
                    if (w > 6)
                    {
                        canvas.Save();
                        canvas.Translate(c.X, c.Y);
                        float squeeze = Math.Min(1, w / Math.Max(1, text.MeasureText(FaceNames[r.Face]) * 0.9f));
                        canvas.Scale(squeeze, 1);
                        ControlPainter.DrawTextMiddle(canvas, FaceNames[r.Face], 0, 0, text);
                        canvas.Restore();
                    }
                    if (faceCorners.Count == 4)
                        using (var outline = new SKPath())
                        {
                            outline.AddPoly(Hull(faceCorners), true);
                            canvas.DrawPath(outline, edge);
                        }
                }
            // the house button
            SKRect home = HomeButton(rect);
            if (hoverHome && !options.Vector)
                using (SKPaint hot = ControlPainter.Fill(HoverColor)) canvas.DrawRoundRect(home, 4, 4, hot);
            using (SKPaint ink = ControlPainter.Stroke(EdgeColor, 1.4f))
            using (var house = new SKPath())
            {
                float x = home.MidX, y = home.MidY;
                house.MoveTo(x - 6, y); house.LineTo(x, y - 6); house.LineTo(x + 6, y);
                house.MoveTo(x - 4, y - 1); house.LineTo(x - 4, y + 6); house.LineTo(x + 4, y + 6); house.LineTo(x + 4, y - 1);
                canvas.DrawPath(house, ink);
            }
        }

        private static bool IsCorner(Region r, int face)
        {
            // a corner part has a direction with three non-zero parts
            Vec d = r.Direction;
            int n = (Math.Abs(d.X) > 1e-9 ? 1 : 0) + (Math.Abs(d.Y) > 1e-9 ? 1 : 0) + (Math.Abs(d.Z) > 1e-9 ? 1 : 0);
            return n == 3;
        }

        // the corner of a corner part farthest from the face's center: a corner of the face
        private static SKPoint Far(Region corner, Region center)
        {
            float sx = 0, sy = 0;
            foreach (SKPoint p in center.Corners) { sx += p.X; sy += p.Y; }
            var c = new SKPoint(sx / 4, sy / 4);
            SKPoint best = corner.Corners[0];
            float bestD = -1;
            foreach (SKPoint p in corner.Corners)
            {
                float d = (p.X - c.X) * (p.X - c.X) + (p.Y - c.Y) * (p.Y - c.Y);
                if (d > bestD) { bestD = d; best = p; }
            }
            return best;
        }

        private static SKPoint[] Hull(List<SKPoint> points)
        {
            float cx = 0, cy = 0;
            foreach (SKPoint p in points) { cx += p.X; cy += p.Y; }
            cx /= points.Count; cy /= points.Count;
            points.Sort((a, b) => Math.Atan2(a.Y - cy, a.X - cx).CompareTo(Math.Atan2(b.Y - cy, b.X - cx)));
            return points.ToArray();
        }
    }
}
