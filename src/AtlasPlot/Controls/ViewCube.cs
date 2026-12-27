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

namespace AtlasPlot.Controls
{
    /// <summary>
    /// The navigation cube of CAD programs, for a 3D axes: a cube turned as the view is, with its faces named (Top,
    /// Front, Right...). A click on a face looks straight at it; on an edge or a corner, between the faces around it.
    /// The camera turns there smoothly while a control shows the figure. The small house button goes back to the
    /// default view. <see cref="AddTo"/> puts one in the top right corner of an axes.
    /// </summary>
    public class ViewCube : Control, ISkiaRenderable, IInputElement, IHoverable, IDesiredSize
    {
        internal override bool FollowsViews { get { return true; } }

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
        private readonly SKPoint[][] outlines = new SKPoint[6][];   // the corners of each visible face, null when hidden
        private readonly SKPoint[][] innerLines = new SKPoint[6][]; // the lines between the parts of each visible face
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
        public string[] FaceNames { get { return faceNames; } set { SetProperty(ref faceNames, value); } }
        private string[] faceNames = { Localization.Get("Top"), Localization.Get("Bottom"), Localization.Get("Front"), Localization.Get("Back"), Localization.Get("Right"), Localization.Get("Left") };

        /// <summary>Color of the faces.</summary>
        public Color FaceColor { get { return faceColor; } set { SetProperty(ref faceColor, value); SetByHand("FaceColor"); } }
        private Color faceColor = new Color(245, 245, 245);
        /// <summary>Color of the part under the mouse.</summary>
        public Color HoverColor { get { return hoverColor; } set { SetProperty(ref hoverColor, value); } }
        private Color hoverColor = new Color(71, 158, 245, 220);
        /// <summary>Color of the edges and the names.</summary>
        public Color EdgeColor { get { return edgeColor; } set { SetProperty(ref edgeColor, value); SetByHand("EdgeColor"); } }
        private Color edgeColor = new Color(66, 66, 66);
        /// <summary>Whether the lines between the parts of each face (its corners, edges and center) are drawn.</summary>
        public bool ShowInnerEdges { get { return showInnerEdges; } set { SetProperty(ref showInnerEdges, value); } }
        private bool showInnerEdges = true;
        /// <summary>Color of the lines between the parts of each face.</summary>
        public Color InnerEdgeColor { get { return innerEdgeColor; } set { SetProperty(ref innerEdgeColor, value); SetByHand("InnerEdgeColor"); } }
        private Color innerEdgeColor = new Color(66, 66, 66, 110);
        /// <summary>Seconds the camera takes to turn (0: at once).</summary>
        public double AnimationSeconds { get { return animationSeconds; } set { SetProperty(ref animationSeconds, value); } }
        private double animationSeconds = 0.35;

        /// <inheritdoc/>
        protected override int DefaultZIndex { get { return Axes.ZIndex + 50; } }

        /// <inheritdoc/>
        public ScottPlot.PixelSize DesiredSize { get { return new ScottPlot.PixelSize(120, 120); } }

        /// <summary>Puts a cube in the top right corner of <paramref name="axes"/> and returns it.</summary>
        public static ViewCube AddTo(Axes3D axes, float size = 120)
        {
            var cube = new ViewCube(axes);
            axes.AddHosted(cube, new AnchorPlacement(AnchorEdges.Top | AnchorEdges.Right, size, size) { Parent = axes }.WithMargin(6));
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
            // a corner reaches √3 half-sides from the middle (an isometric view): the cube fits in its area at any angle
            const float drop = 2;   // a little below the middle, away from the house button
            float scale = (area.Width / 2 - drop - 2) / (float)Math.Sqrt(3);
            float cx = area.MidX, cy = area.MidY + drop;
            Func<Vec, SKPoint> project = p => new SKPoint(cx + (float)p.Dot(right) * scale, cy - (float)p.Dot(up) * scale);
            for (int f = 0; f < 6; f++)
            {
                Vec n = Normals[f];
                outlines[f] = null;
                innerLines[f] = null;
                if (n.Dot(view) <= 0.01) continue;   // facing away
                // two axes along the face
                Vec a = Math.Abs(n.Z) > 0.5 ? new Vec(1, 0, 0) : new Vec(0, 0, 1);
                Vec b = new Vec(n.Y * a.Z - n.Z * a.Y, n.Z * a.X - n.X * a.Z, n.X * a.Y - n.Y * a.X);
                outlines[f] = new[] { project(n + a * -1 + b * -1), project(n + a + b * -1), project(n + a + b), project(n + a * -1 + b) };
                double[] cuts = { -1, -0.45, 0.45, 1 };
                innerLines[f] = new[]
                {
                    project(n + a * cuts[1] + b * -1), project(n + a * cuts[1] + b),
                    project(n + a * cuts[2] + b * -1), project(n + a * cuts[2] + b),
                    project(n + a * -1 + b * cuts[1]), project(n + a + b * cuts[1]),
                    project(n + a * -1 + b * cuts[2]), project(n + a + b * cuts[2]),
                };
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

        /// <summary>Turns the camera to look from <paramref name="azimuth"/>, <paramref name="elevation"/> (degrees), keeping its zoom and its target.</summary>
        public void TurnTo(double azimuth, double elevation) { MoveTo(azimuth, elevation, false); }

        /// <summary>Goes back to the default view, as the house does: the default direction, the axes centered and fitted.</summary>
        public void GoHome() { MoveTo(Plot3D.Camera.DefaultAzimuth, Plot3D.Camera.DefaultElevation, true); }

        private void MoveTo(double azimuth, double elevation, bool fit)
        {
            if (turning != null && Figure != null) Figure.FrameUpdates.Remove(turning);
            turning = null;
            double fromAz = Axes.Plot.Camera.Azimuth, fromEl = Axes.Plot.Camera.Elevation;
            double dAz = ((azimuth - fromAz) % 360 + 540) % 360 - 180;   // the short way round
            System.Numerics.Vector3 from = Axes.Plot.Camera.Target, to = from;
            double fromDistance = Axes.Plot.Camera.Distance, distance = fromDistance;
            if (fit)
            {
                Axes.FittedView(fromAz + dAz, elevation, out to, out distance);
                from = Axes.Plot.Camera.Target;   // of a view never drawn: fitted just now
                fromDistance = Axes.Plot.Camera.Distance;
            }
            // the zoom changes by the same factor in equal times; e is 0 to 1
            Action<double> move = e =>
            {
                double az = fromAz + dAz * e, el = fromEl + (elevation - fromEl) * e;
                if (fit) Axes.SetCamera(az, el, from + (to - from) * (float)e, fromDistance * Math.Pow(distance / fromDistance, e));
                else Axes.SetOrientation(az, el);
            };
            if (AnimationSeconds <= 0 || Figure == null) { move(1); return; }
            double start = double.NaN;
            turning = new FrameUpdate(time =>
            {
                if (double.IsNaN(start)) start = time;
                double t = Math.Min(1, (time - start) / AnimationSeconds);
                double e = t < 0.5 ? 4 * t * t * t : 1 - Math.Pow(-2 * t + 2, 3) / 2;
                move(e);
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
                if (onHome) { GoHome(); return InputResult.Done; }
                if (at < 0) return InputResult.None;
                Go(regions[at].Direction);
                return InputResult.Done;
            }
            if (mouse is MouseMove)
            {
                if (at == hover && onHome == hoverHome) return at >= 0 || onHome ? InputResult.Consumed : InputResult.None;
                hover = at;
                hoverHome = onHome;
                Invalidate();   // only its own look changed
                return InputResult.Consumed;
            }
            return at >= 0 ? InputResult.Consumed : InputResult.None;
        }

        void IHoverable.OnPointerEntered(ItemPointerEventArgs e) { }

        void IHoverable.OnPointerExited(ItemPointerEventArgs e) { hover = -1; hoverHome = false; }

        /// <inheritdoc/>
        public void Render(SKCanvas canvas, PixelRect rect, SkiaRenderOptions options)
        {
            Build(rect);
            Vec view, right, up;
            Basis(out view, out right, out up);
            // each visible face is filled whole (no seams between its parts), shaded by how much it turns away
            var faces = new List<int>();
            for (int f = 0; f < 6; f++) if (outlines[f] != null) faces.Add(f);
            faces.Sort((x, y) => Normals[x].Dot(view).CompareTo(Normals[y].Dot(view)));
            using (var path = new SKPath())
            using (SKPaint fill = ControlPainter.Fill(FaceColor))
            {
                foreach (int f in faces)
                {
                    float shade = (float)(0.86 + 0.14 * Normals[f].Dot(view));
                    fill.Color = new SKColor((byte)(FaceColor.R * shade), (byte)(FaceColor.G * shade), (byte)(FaceColor.B * shade), FaceColor.A);
                    path.Reset();
                    path.AddPoly(outlines[f], true);
                    canvas.DrawPath(path, fill);
                }
                if (hover >= 0 && hover < regions.Count && !options.Vector)
                    using (SKPaint hot = ControlPainter.Fill(HoverColor))
                    {
                        path.Reset();
                        path.AddPoly(regions[hover].Corners, true);
                        canvas.DrawPath(path, hot);
                    }
            }
            // the lines between the corners, edges and center of each face
            if (ShowInnerEdges)
                using (SKPaint inner = ControlPainter.Stroke(InnerEdgeColor, 0.8f))
                using (var lines = new SKPath())
                {
                    foreach (int f in faces)
                        for (int k = 0; k < innerLines[f].Length; k += 2)
                        {
                            lines.MoveTo(innerLines[f][k]);
                            lines.LineTo(innerLines[f][k + 1]);
                        }
                    canvas.DrawPath(lines, inner);
                }
            // the names, squeezed with their face as it turns away, then the edges over everything
            using (SKPaint text = ControlPainter.Text(null, Math.Max(8, CubeArea(rect).Width * 0.1f), true, EdgeColor, SKTextAlign.Center))
                foreach (Region r in regions)
                {
                    if (!r.IsCenter) continue;
                    float sx = 0, sy = 0;
                    foreach (SKPoint p in r.Corners) { sx += p.X; sy += p.Y; }
                    SKPoint c = new SKPoint(sx / 4, sy / 4);
                    float w = Math.Abs(r.Corners[1].X - r.Corners[0].X) + Math.Abs(r.Corners[3].X - r.Corners[0].X);
                    if (w <= 6) continue;
                    canvas.Save();
                    canvas.Translate(c.X, c.Y);
                    float squeeze = Math.Min(1, w / Math.Max(1, text.MeasureText(FaceNames[r.Face]) * 0.9f));
                    canvas.Scale(squeeze, 1);
                    ControlPainter.DrawTextMiddle(canvas, FaceNames[r.Face], 0, 0, text);
                    canvas.Restore();
                }
            using (SKPaint edge = ControlPainter.Stroke(EdgeColor, 1.2f))
            using (var outline = new SKPath())
            {
                foreach (int f in faces) outline.AddPoly(outlines[f], true);
                canvas.DrawPath(outline, edge);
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
    }
}
