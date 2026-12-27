using System;
using AtlasPlot.Controls;
using System.Collections.Generic;
using System.Linq;
using AtlasPlot.Interactivity;
using AtlasPlot.Interactivity.UserActions;
using SkiaSharp;
using Coordinates = ScottPlot.Coordinates;
using Pixel = ScottPlot.Pixel;

namespace AtlasPlot.Shapes
{
    // the Curve and Freeform tools, the Edit Points mode, converting a shape to a path, and the shapes' context menu
    public partial class ShapeLayer
    {
        #region drawing a curve or a freeform

        private List<Pixel> drawing;       // the points clicked (and drawn by hand), in figure pixels, while a path is drawn
        private ShapeTool drawingTool;
        private ShapeToolDefinition drawingWith;
        private bool drawingHeld;
        private DateTime drawingLastDown;
        private Pixel drawingLastPixel, drawingMouse;

        private const float CloseDistance = 8;

        private InputResult StartDrawing(Pixel p, ShapeMap map, bool alt)
        {
            EndTextEditing();
            drawingTool = Tool;
            drawingWith = customTool;
            drawing = new List<Pixel> { Snap(p, map, alt) };
            drawingHeld = true;
            drawingLastDown = DateTime.Now;
            drawingLastPixel = drawingMouse = p;
            UpdateKeyboardFocus();
            return InputResult.Primary;
        }

        // by hand while the button is held; and only so, ending with it
        private bool DrawsByHand { get { return drawingWith != null ? drawingWith.Gesture == ShapeToolGesture.Freehand : drawingTool != ShapeTool.Curve; } }

        private bool DrawsStroke { get { return drawingWith != null ? drawingWith.Gesture == ShapeToolGesture.Freehand : drawingTool == ShapeTool.Scribble; } }

        private InputResult DrawingExecute(UserInputProcessor input, IUserAction action)
        {
            ShapeMap map = Map();
            bool alt = (input.Keys.Modifiers & Modifiers.Alt) != 0;
            var button = action as IMouseButtonAction;
            if (button != null && button.Button == MouseButton.Left)
            {
                Pixel p = button.Pixel;
                if (!button.IsPressed)
                {
                    drawingHeld = false;
                    // a scribble ends with the stroke, closed when it ends where it began
                    if (DrawsStroke) return FinishDrawing(map, drawing.Count > 3 && Distance(p, drawing[0]) <= CloseDistance);
                    return InputResult.Primary;
                }
                bool again = (DateTime.Now - drawingLastDown).TotalMilliseconds < 500 && Distance(p, drawingLastPixel) < 5;
                drawingLastDown = DateTime.Now;
                drawingLastPixel = p;
                if (again) return FinishDrawing(map, false);
                if (drawing.Count >= 3 && Distance(p, drawing[0]) <= CloseDistance) return FinishDrawing(map, true);
                drawing.Add(Snap(p, map, alt));
                if (drawingWith != null && drawingWith.MaxPoints > 0 && drawing.Count >= drawingWith.MaxPoints) return FinishDrawing(map, false);
                drawingHeld = true;
                return InputResult.Primary;
            }
            var move = action as MouseMove;
            if (move != null)
            {
                drawingMouse = move.Pixel;
                // the Freeform tool draws by hand while the button is held
                if (drawingHeld && DrawsByHand && Distance(move.Pixel, drawing[drawing.Count - 1]) >= 3) drawing.Add(move.Pixel);
                input.Cursor = drawing.Count >= 3 && Distance(move.Pixel, drawing[0]) <= CloseDistance ? FigureCursor.Hand : FigureCursor.Cross;
                return InputResult.Primary;
            }
            var key = action as KeyDown;
            if (key != null)
            {
                if (key.Key.Equals(Key.Enter)) return FinishDrawing(map, false);
                if (key.Key.Equals(Key.Escape)) { CancelDrawing(); return InputResult.Done; }
                if (key.Key.Equals(Key.Back))
                {
                    drawing.RemoveAt(drawing.Count - 1);
                    if (drawing.Count == 0) { CancelDrawing(); return InputResult.Done; }
                }
            }
            return InputResult.Primary;
        }

        private void CancelDrawing()
        {
            drawing = null;
            drawingHeld = false;
            UpdateKeyboardFocus();
        }

        private InputResult FinishDrawing(ShapeMap map, bool closed)
        {
            List<Pixel> points = drawing;
            CancelDrawing();
            if (drawingTool == ShapeTool.Freeform) points = Simplify(points, 1.0f);
            if (DrawsStroke) points = Simplify(points, 1.5f);
            if (points.Count < (drawingWith != null ? Math.Max(1, drawingWith.MinPoints) : 2)) return InputResult.Done;
            Shape2D path;
            if (drawingWith != null)
            {
                path = drawingWith.CreateShape();
                path.SetPoints(points, closed, map);
            }
            else path = PathFromPixels(points, closed, drawingTool == ShapeTool.Curve, map);
            Insert(path, -1);
            Record(new PresenceEntry(path, IndexOf(path), true));
            RaiseChanged(new ShapeChangedEventArgs(path, ShapeChange.Create, null, path.GetState(), true));
            if (!KeepTool) Tool = ShapeTool.Select;
            Select(path);
            if (drawingWith != null && drawingWith.StartsTyping) StartTextEditing(path, path.Text.Length);
            return InputResult.Done;
        }

        /// <summary>A path through points on screen: the box is their bounds, the nodes in fractions of it.</summary>
        internal static PathShape PathFromPixels(IList<Pixel> points, bool closed, bool smooth, ShapeMap map)
        {
            var path = new PathShape();
            SetPath(path, points, closed, smooth, map);
            if (!closed)
            {
                // an open path is a line: no fill, the blue of lines
                path.FillStyle.IsVisible = false;
                path.LineStyle.Color = Shape2D.DefaultFillColor;
                path.LineStyle.Width = 1.5f;
            }
            return path;
        }

        internal static void SetPath(PathShape path, IEnumerable<Pixel> through, bool closed, bool smooth, ShapeMap map)
        {
            List<Pixel> points = through.ToList();
            path.IsClosed = closed;
            path.Nodes.Clear();
            float left = points.Min(p => p.X), right = points.Max(p => p.X), top = points.Min(p => p.Y), bottom = points.Max(p => p.Y);
            float w = Math.Max(1, right - left), h = Math.Max(1, bottom - top);
            var center = new Pixel((left + right) / 2, (top + bottom) / 2);
            path.SetFrame(new ShapeFrame(center, w, h, 0, false, false), map);
            foreach (Pixel p in points)
                path.Nodes.Add(new PathNode((p.X - center.X) / w, (p.Y - center.Y) / h, smooth ? PathNodeType.Smooth : PathNodeType.Corner));
            if (smooth) path.SmoothTangents();
            path.FitBox(map);
        }

        // Ramer-Douglas-Peucker: the fewest points within the tolerance of the stroke drawn by hand
        private static List<Pixel> Simplify(List<Pixel> points, float tolerance)
        {
            if (points.Count < 3) return points.ToList();
            var keep = new bool[points.Count];
            keep[0] = keep[points.Count - 1] = true;
            var stack = new Stack<Tuple<int, int>>();
            stack.Push(Tuple.Create(0, points.Count - 1));
            while (stack.Count > 0)
            {
                Tuple<int, int> span = stack.Pop();
                int a = span.Item1, b = span.Item2, worst = -1;
                float worstDistance = tolerance;
                for (int i = a + 1; i < b; i++)
                {
                    float d = SegmentDistance(points[i], points[a], points[b]);
                    if (d > worstDistance) { worstDistance = d; worst = i; }
                }
                if (worst < 0) continue;
                keep[worst] = true;
                stack.Push(Tuple.Create(a, worst));
                stack.Push(Tuple.Create(worst, b));
            }
            return points.Where((p, i) => keep[i]).ToList();
        }

        private static float SegmentDistance(Pixel p, Pixel a, Pixel b)
        {
            float dx = b.X - a.X, dy = b.Y - a.Y, l2 = dx * dx + dy * dy;
            float t = l2 == 0 ? 0 : Math.Max(0, Math.Min(1, ((p.X - a.X) * dx + (p.Y - a.Y) * dy) / l2));
            return Distance(p, new Pixel(a.X + t * dx, a.Y + t * dy));
        }

        private void DrawDrawing(SKCanvas canvas, ShapeMap map)
        {
            var points = drawing.ToList();
            if (!drawingHeld || !DrawsByHand) points.Add(drawingMouse);
            if (drawingWith != null && points.Count >= Math.Max(1, drawingWith.MinPoints))
            {
                Shape2D shape = drawingWith.CreateShape();
                shape.SetPoints(points, false, map);
                shape.Draw(canvas, map, true);
                return;
            }
            if (points.Count < 2) return;
            PathShape preview = PathFromPixels(points, false, drawingTool == ShapeTool.Curve, map);
            preview.Draw(canvas, map, false);
        }

        #endregion

        #region converting to a path

        /// <summary>
        /// Replaces <paramref name="shape"/> with a <see cref="PathShape"/> of the same outline, style, text and place
        /// (PowerPoint's "Convert to Freeform"), and returns it; recorded for undo.
        /// </summary>
        public PathShape ConvertToPath(Shape2D shape)
        {
            if (shape == null || shape.Layer != this) return null;
            var path = shape as PathShape;
            if (path != null) return path;
            ShapeMap map = Map();
            path = ToPath(shape, map);
            int index = IndexOf(shape);
            bool selected = IsSelected(shape);
            ShapeState before = shape.GetState();
            var entry = new CompositeEntry();
            entry.Parts.Add(new PresenceEntry(shape, index, false));
            Remove(shape);
            RaiseChanged(new ShapeChangedEventArgs(shape, ShapeChange.Delete, before, null, true));
            Insert(path, index);
            entry.Parts.Add(new PresenceEntry(path, IndexOf(path), true));
            Record(entry);
            RaiseChanged(new ShapeChangedEventArgs(path, ShapeChange.Create, null, path.GetState(), true));
            if (selected) Select(path, true);
            return path;
        }

        private static PathShape ToPath(Shape2D shape, ShapeMap map)
        {
            PathShape path;
            var line = shape as LineShape;
            if (line != null)
            {
                path = PathFromPixels(line.Points(map), false, false, map);
            }
            else
            {
                path = new PathShape();
                ShapeFrame f = shape.GetFrame(map);
                path.Units = shape.Units;
                path.SetFrame(f, map);
                float w = Math.Max(1, f.Width), h = Math.Max(1, f.Height);
                using (var outline = new SKPath())
                {
                    shape.AddOutline(outline, f.Width / 2, f.Height / 2);
                    AddNodes(outline, path, w, h);
                }
                path.Text = shape.Text;
                path.TextAlignment = shape.TextAlignment;
                path.TextPadding = shape.TextPadding;
            }
            path.FillStyle.IsVisible = shape.FillStyle.IsVisible;
            path.FillStyle.Color = shape.FillStyle.Color;
            path.LineStyle.IsVisible = shape.LineStyle.IsVisible;
            path.LineStyle.Color = shape.LineStyle.Color;
            path.LineStyle.Width = shape.LineStyle.Width;
            path.LineStyle.Pattern = shape.LineStyle.Pattern;
            path.LabelStyle.FontName = shape.LabelStyle.FontName;
            path.LabelStyle.FontSize = shape.LabelStyle.FontSize;
            path.LabelStyle.Bold = shape.LabelStyle.Bold;
            path.LabelStyle.ForeColor = shape.LabelStyle.ForeColor;
            path.Name = shape.Name;
            path.Tag = shape.Tag;
            path.IsLocked = shape.IsLocked;
            path.IsVisible = shape.IsVisible;
            return path;
        }

        // the first contour of a Skia path as nodes (conics and quadratics become cubics)
        private static void AddNodes(SKPath outline, PathShape path, float w, float h)
        {
            var pts = new SKPoint[4];
            Func<SKPoint, PathNode> node = p => new PathNode(p.X / w, p.Y / h);
            using (SKPath.RawIterator it = outline.CreateRawIterator())
            {
                SKPathVerb verb;
                bool started = false;
                while ((verb = it.Next(pts)) != SKPathVerb.Done)
                {
                    PathNode last = path.Nodes.Count > 0 ? path.Nodes[path.Nodes.Count - 1] : null;
                    switch (verb)
                    {
                        case SKPathVerb.Move:
                            if (started) return;
                            started = true;
                            path.Nodes.Add(node(pts[0]));
                            break;
                        case SKPathVerb.Line:
                            path.Nodes.Add(node(pts[1]));
                            break;
                        case SKPathVerb.Quad:
                            AddCubic(path, last, pts[0], Lerp(pts[0], pts[1], 2f / 3), Lerp(pts[2], pts[1], 2f / 3), pts[2], w, h);
                            break;
                        case SKPathVerb.Conic:
                            // one cubic per conic, as PowerPoint's four points of an ellipse (exact enough for a quarter circle)
                            float k = 4 * it.ConicWeight() / (3 * (1 + it.ConicWeight()));
                            AddCubic(path, last, pts[0], Lerp(pts[0], pts[1], k), Lerp(pts[2], pts[1], k), pts[2], w, h);
                            break;
                        case SKPathVerb.Cubic:
                            AddCubic(path, last, pts[0], pts[1], pts[2], pts[3], w, h);
                            break;
                        case SKPathVerb.Close:
                            path.IsClosed = true;
                            break;
                    }
                }
            }
            // a closed contour that ends on its first point: the two nodes become one
            if (path.IsClosed && path.Nodes.Count > 2)
            {
                PathNode first = path.Nodes[0], end = path.Nodes[path.Nodes.Count - 1];
                if (Math.Abs(first.X - end.X) < 1e-6 && Math.Abs(first.Y - end.Y) < 1e-6)
                {
                    first.InX = end.InX; first.InY = end.InY;
                    path.Nodes.RemoveAt(path.Nodes.Count - 1);
                }
            }
            foreach (PathNode n in path.Nodes)
            {
                if (!n.HasIn || !n.HasOut) continue;
                double cross = (n.X - n.InX) * (n.OutY - n.Y) - (n.Y - n.InY) * (n.OutX - n.X);
                double scale = Math.Sqrt((n.X - n.InX) * (n.X - n.InX) + (n.Y - n.InY) * (n.Y - n.InY)) * Math.Sqrt((n.OutX - n.X) * (n.OutX - n.X) + (n.OutY - n.Y) * (n.OutY - n.Y));
                if (scale > 0 && Math.Abs(cross) / scale < 1e-3) n.Type = PathNodeType.Smooth;
            }
        }

        private static SKPoint Lerp(SKPoint a, SKPoint b, float t) { return new SKPoint(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t); }

        private static void AddCubic(PathShape path, PathNode last, SKPoint p0, SKPoint c1, SKPoint c2, SKPoint p3, float w, float h)
        {
            if (last != null) { last.OutX = c1.X / w; last.OutY = c1.Y / h; }
            path.Nodes.Add(new PathNode(p3.X / w, p3.Y / h) { InX = c2.X / w, InY = c2.Y / h });
        }

        #endregion

        #region Edit Points

        private enum PointGrab { None, Node, In, Out }

        private PathShape pointsShape;
        private int pointIndex = -1;
        private PointGrab pointGrab;
        private ShapeState pointsBefore;
        private Pixel pointsDown;
        private PathNode pointStart;

        /// <summary>The path in the Edit Points mode, or null.</summary>
        public PathShape PointsEditing { get { return pointsShape; } }

        /// <summary>
        /// Starts PowerPoint's Edit Points mode on <paramref name="shape"/> (other shapes become paths first, see
        /// <see cref="ConvertToPath"/>): drag a node or a tangent; drag a segment, or Ctrl + click it, to add a node;
        /// Ctrl + click a node to delete it; the context menu changes the type of a node or a segment and opens or closes
        /// the path; Esc or a click elsewhere ends the mode.
        /// </summary>
        public PathShape EditPoints(Shape2D shape)
        {
            if (shape == null || shape.Layer != this || shape.IsLocked) return null;
            EndTextEditing();
            PathShape path = ConvertToPath(shape);
            pointsShape = path;
            pointIndex = -1;
            pointGrab = PointGrab.None;
            Select(path);
            UpdateKeyboardFocus();
            return path;
        }

        /// <summary>Ends the Edit Points mode.</summary>
        public void ExitEditPoints()
        {
            if (pointsShape == null) return;
            pointsShape = null;
            pointIndex = -1;
            pointGrab = PointGrab.None;
            UpdateKeyboardFocus();
        }

        // a node's point in figure pixels
        private static Pixel NodePixel(ShapeFrame f, double x, double y)
        {
            Pixel local = PathShape.Local(x, y, f);
            return f.ToWorld(new Pixel(f.FlipH ? -local.X : local.X, f.FlipV ? -local.Y : local.Y));
        }

        // a pixel in the box's fractions
        private static void ToFraction(ShapeFrame f, Pixel p, out double x, out double y)
        {
            Pixel l = f.ToLocal(p);
            x = (f.FlipH ? -l.X : l.X) / Math.Max(1e-6, f.Width);
            y = (f.FlipV ? -l.Y : l.Y) / Math.Max(1e-6, f.Height);
        }

        private InputResult PointsExecute(UserInputProcessor input, IUserAction action)
        {
            PathShape path = pointsShape;
            if (path.Layer != this) { ExitEditPoints(); return InputResult.None; }
            ShapeMap map = Map();
            ShapeFrame f = path.GetFrame(map);
            var button = action as IMouseButtonAction;
            if (button != null && button.Button == MouseButton.Left)
            {
                Pixel p = button.Pixel;
                if (!button.IsPressed)
                {
                    if (pointGrab == PointGrab.None) return InputResult.None;
                    pointGrab = PointGrab.None;
                    FinishPoints(map);
                    return InputResult.Done;
                }
                bool ctrl = (input.Keys.Modifiers & Modifiers.Control) != 0;
                float r = HandleRadius;
                if (pointIndex >= 0 && pointIndex < path.Nodes.Count)
                {
                    PathNode sel = path.Nodes[pointIndex];
                    if (sel.HasIn && Distance(NodePixel(f, sel.InX, sel.InY), p) <= r) return GrabPoint(path, pointIndex, PointGrab.In, p);
                    if (sel.HasOut && Distance(NodePixel(f, sel.OutX, sel.OutY), p) <= r) return GrabPoint(path, pointIndex, PointGrab.Out, p);
                }
                for (int i = path.Nodes.Count - 1; i >= 0; i--)
                {
                    if (Distance(NodePixel(f, path.Nodes[i].X, path.Nodes[i].Y), p) > r) continue;
                    if (ctrl) { DeleteNode(i); return InputResult.Done; }
                    return GrabPoint(path, i, PointGrab.Node, p);
                }
                int segment;
                double t;
                if (NearestSegment(path, f, p, out segment, out t) <= Axes.HitTolerance)
                {
                    pointsBefore = path.GetState();
                    int index = SplitSegment(path, segment, t);
                    if (ctrl) { pointIndex = index; FinishPoints(map); return InputResult.Done; }
                    return GrabPoint(path, index, PointGrab.Node, p, false);
                }
                if (HitShape(path, p)) return InputResult.None;   // the body still moves the shape
                ExitEditPoints();
                return InputResult.None;
            }
            var move = action as MouseMove;
            if (move != null)
            {
                Pixel p = move.Pixel;
                if (pointGrab != PointGrab.None)
                {
                    DragPoint(path, f, p, (input.Keys.Modifiers & Modifiers.Shift) != 0);
                    return InputResult.Primary;
                }
                int segment;
                double t;
                bool overNode = path.Nodes.Any(n => Distance(NodePixel(f, n.X, n.Y), p) <= HandleRadius);
                if (overNode) { input.Cursor = FigureCursor.Move; return InputResult.Consumed; }
                if (NearestSegment(path, f, p, out segment, out t) <= Axes.HitTolerance) { input.Cursor = FigureCursor.Cross; return InputResult.Consumed; }
                return InputResult.None;
            }
            var key = action as KeyDown;
            if (key != null)
            {
                if (key.Key.Equals(Key.Escape)) { ExitEditPoints(); return InputResult.Done; }
                if ((key.Key.Equals(Key.Delete) || key.Key.Equals(Key.Back)) && pointIndex >= 0) { DeleteNode(pointIndex); return InputResult.Done; }
            }
            return pointGrab != PointGrab.None ? InputResult.Primary : InputResult.None;
        }

        private InputResult GrabPoint(PathShape path, int index, PointGrab what, Pixel p, bool keepBefore = true)
        {
            if (keepBefore) pointsBefore = path.GetState();
            pointIndex = index;
            pointGrab = what;
            pointsDown = p;
            pointStart = path.Nodes[index].Clone();
            return InputResult.Primary;
        }

        private void DragPoint(PathShape path, ShapeFrame f, Pixel p, bool shift)
        {
            PathNode node = path.Nodes[pointIndex];
            double x, y, x0, y0;
            ToFraction(f, p, out x, out y);
            ToFraction(f, pointsDown, out x0, out y0);
            ShapeState previous = path.GetState();
            PathNode now = pointStart.Clone();
            if (pointGrab == PointGrab.Node)
            {
                now.Offset(x - x0, y - y0);
            }
            else
            {
                bool isIn = pointGrab == PointGrab.In;
                double tx = (isIn ? pointStart.InX : pointStart.OutX) + x - x0, ty = (isIn ? pointStart.InY : pointStart.OutY) + y - y0;
                double ox = isIn ? now.OutX : now.InX, oy = isIn ? now.OutY : now.InY;
                double dx = tx - now.X, dy = ty - now.Y, len = Math.Sqrt(dx * dx + dy * dy);
                if (now.Type != PathNodeType.Corner && len > 1e-9)
                {
                    double other = now.Type == PathNodeType.Symmetric ? len : Math.Sqrt((ox - now.X) * (ox - now.X) + (oy - now.Y) * (oy - now.Y));
                    ox = now.X - dx / len * other;
                    oy = now.Y - dy / len * other;
                }
                if (isIn) { now.InX = tx; now.InY = ty; now.OutX = ox; now.OutY = oy; }
                else { now.OutX = tx; now.OutY = ty; now.InX = ox; now.InY = oy; }
            }
            path.Nodes[pointIndex] = now;
            var e = new ShapeChangingEventArgs(path, ShapeChange.Points, pointsBefore.Clone(), path.GetState());
            path.SetState(RaiseChanging(e) ? e.Proposed : previous);
        }

        // the box fits the path again, one step of undo, Changed
        private void FinishPoints(ShapeMap map)
        {
            PathShape path = pointsShape;
            if (path == null || pointsBefore == null) return;
            path.FitBox(map);
            ShapeState after = path.GetState();
            ShapeState before = pointsBefore;
            pointsBefore = null;
            if (after.SameAs(before)) return;
            var entry = new StateEntry(ShapeChange.Points);
            entry.Changes.Add(new StateChange(path, before, after));
            Record(entry);
            RaiseChanged(new ShapeChangedEventArgs(path, ShapeChange.Points, before, after, true));
        }

        private void ChangePoints(Action<PathShape> change)
        {
            PathShape path = pointsShape;
            if (path == null) return;
            pointsBefore = path.GetState();
            change(path);
            FinishPoints(Map());
        }

        private void DeleteNode(int index)
        {
            ChangePoints(path =>
            {
                if (path.Nodes.Count <= 2 || index < 0 || index >= path.Nodes.Count) return;
                path.Nodes.RemoveAt(index);
                pointIndex = -1;
            });
        }

        private static Pixel Bezier(Pixel a, Pixel b, Pixel c, Pixel d, double t)
        {
            double u = 1 - t;
            return new Pixel((float)(u * u * u * a.X + 3 * u * u * t * b.X + 3 * u * t * t * c.X + t * t * t * d.X),
                             (float)(u * u * u * a.Y + 3 * u * u * t * b.Y + 3 * u * t * t * c.Y + t * t * t * d.Y));
        }

        private static double NearestSegment(PathShape path, ShapeFrame f, Pixel p, out int segment, out double t)
        {
            segment = -1;
            t = 0;
            double best = double.MaxValue;
            int n = path.Nodes.Count, count = path.IsClosed ? n : n - 1;
            for (int i = 0; i < count; i++)
            {
                PathNode a = path.Nodes[i], b = path.Nodes[(i + 1) % n];
                Pixel pa = NodePixel(f, a.X, a.Y), pb = NodePixel(f, a.OutX, a.OutY), pc = NodePixel(f, b.InX, b.InY), pd = NodePixel(f, b.X, b.Y);
                for (int k = 1; k < 64; k++)
                {
                    double s = k / 64.0;
                    float d = Distance(Bezier(pa, pb, pc, pd, s), p);
                    if (d < best) { best = d; segment = i; t = s; }
                }
            }
            return best;
        }

        // de Casteljau: the segment is cut at t into two, with a new node there; returns its index
        private static int SplitSegment(PathShape path, int segment, double t)
        {
            int n = path.Nodes.Count;
            PathNode a = path.Nodes[segment], b = path.Nodes[(segment + 1) % n];
            bool straight = !a.HasOut && !b.HasIn;
            Func<double, double, double> lerp = (u, v) => u + (v - u) * t;
            double abx = lerp(a.X, a.OutX), aby = lerp(a.Y, a.OutY), bcx = lerp(a.OutX, b.InX), bcy = lerp(a.OutY, b.InY), cdx = lerp(b.InX, b.X), cdy = lerp(b.InY, b.Y);
            double abcx = lerp(abx, bcx), abcy = lerp(aby, bcy), bcdx = lerp(bcx, cdx), bcdy = lerp(bcy, cdy);
            double mx = lerp(abcx, bcdx), my = lerp(abcy, bcdy);
            var node = new PathNode(mx, my, straight ? PathNodeType.Corner : PathNodeType.Smooth);
            if (!straight)
            {
                a.OutX = abx; a.OutY = aby;
                node.InX = abcx; node.InY = abcy;
                node.OutX = bcdx; node.OutY = bcdy;
                b.InX = cdx; b.InY = cdy;
            }
            path.Nodes.Insert(segment + 1, node);
            return segment + 1;
        }

        private static void SetNodeType(PathShape path, int index, PathNodeType type)
        {
            PathNode node = path.Nodes[index];
            int n = path.Nodes.Count;
            node.Type = type;
            if (type == PathNodeType.Corner) return;
            PathNode prev = path.Nodes[(index - 1 + n) % n], next = path.Nodes[(index + 1) % n];
            double dx = node.HasOut || node.HasIn ? (node.OutX - node.InX) : (next.X - prev.X), dy = node.HasOut || node.HasIn ? (node.OutY - node.InY) : (next.Y - prev.Y);
            double len = Math.Sqrt(dx * dx + dy * dy);
            if (len < 1e-9) return;
            dx /= len; dy /= len;
            double lin = node.HasIn ? Math.Sqrt((node.X - node.InX) * (node.X - node.InX) + (node.Y - node.InY) * (node.Y - node.InY)) : Chord(node, prev) / 3;
            double lout = node.HasOut ? Math.Sqrt((node.OutX - node.X) * (node.OutX - node.X) + (node.OutY - node.Y) * (node.OutY - node.Y)) : Chord(node, next) / 3;
            if (type == PathNodeType.Symmetric) lin = lout = (lin + lout) / 2;
            node.InX = node.X - dx * lin; node.InY = node.Y - dy * lin;
            node.OutX = node.X + dx * lout; node.OutY = node.Y + dy * lout;
        }

        private static double Chord(PathNode a, PathNode b) { return Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y)); }

        private static void SetSegmentCurved(PathShape path, int segment, bool curved)
        {
            int n = path.Nodes.Count;
            PathNode a = path.Nodes[segment], b = path.Nodes[(segment + 1) % n];
            if (!curved) { a.OutX = a.X; a.OutY = a.Y; b.InX = b.X; b.InY = b.Y; return; }
            a.OutX = a.X + (b.X - a.X) / 3; a.OutY = a.Y + (b.Y - a.Y) / 3;
            b.InX = b.X - (b.X - a.X) / 3; b.InY = b.Y - (b.Y - a.Y) / 3;
        }

        // opens a closed path at a segment: the path now starts after it
        private static void OpenAt(PathShape path, int segment)
        {
            int n = path.Nodes.Count;
            var order = new List<PathNode>();
            for (int k = 1; k <= n; k++) order.Add(path.Nodes[(segment + k) % n]);
            path.Nodes.Clear();
            path.Nodes.AddRange(order);
            path.IsClosed = false;
        }

        private void DrawPoints(SKCanvas canvas, ShapeMap map)
        {
            PathShape path = pointsShape;
            if (path == null || path.Layer != this) return;
            ShapeFrame f = path.GetFrame(map);
            using (SKPath outline = path.OutlineOnScreen(map))
            using (var red = new SKPaint { Color = new SKColor(192, 0, 0), Style = SKPaintStyle.Stroke, StrokeWidth = 1, IsAntialias = true })
                canvas.DrawPath(outline, red);
            using (var black = new SKPaint { Color = SKColors.Black, IsAntialias = true })
            using (var white = new SKPaint { Color = SKColors.White, IsAntialias = true })
            using (var blue = new SKPaint { Color = new SKColor(0, 112, 192), Style = SKPaintStyle.Stroke, StrokeWidth = 1, IsAntialias = true })
            {
                const float h = 3.5f;
                for (int i = 0; i < path.Nodes.Count; i++)
                {
                    PathNode n = path.Nodes[i];
                    Pixel at = NodePixel(f, n.X, n.Y);
                    var square = new SKRect(at.X - h, at.Y - h, at.X + h, at.Y + h);
                    if (i == pointIndex)
                    {
                        foreach (bool isIn in new[] { true, false })
                        {
                            if (isIn ? !n.HasIn : !n.HasOut) continue;
                            Pixel t = NodePixel(f, isIn ? n.InX : n.OutX, isIn ? n.InY : n.OutY);
                            canvas.DrawLine(at.X, at.Y, t.X, t.Y, blue);
                            var tangent = new SKRect(t.X - h, t.Y - h, t.X + h, t.Y + h);
                            canvas.DrawRect(tangent, white);
                            canvas.DrawRect(tangent, blue);
                        }
                        canvas.DrawRect(square, white);
                        using (var edge = new SKPaint { Color = SKColors.Black, Style = SKPaintStyle.Stroke, StrokeWidth = 1.5f })
                            canvas.DrawRect(square, edge);
                    }
                    else canvas.DrawRect(square, black);
                }
            }
        }

        #endregion

        #region the context menu

        /// <inheritdoc/>
        protected internal override void OnAdded()
        {
            base.OnAdded();
            Figure.Input.ContextMenuRequested += OnContextMenu;
        }

        private void OnContextMenu(object sender, ContextMenuEventArgs e)
        {
            if (mode != ShapeLayerMode.Edit || drawing != null) return;
            ShapeMap map = Map();
            if (!InData(e.Pixel, map)) return;
            var items = new List<MenuItem>();
            PathShape path = pointsShape;
            if (path != null && path.Layer == this)
            {
                ShapeFrame f = path.GetFrame(map);
                int node = -1;
                for (int i = 0; i < path.Nodes.Count; i++) if (Distance(NodePixel(f, path.Nodes[i].X, path.Nodes[i].Y), e.Pixel) <= HandleRadius) node = i;
                int segment;
                double t;
                if (node >= 0)
                {
                    pointIndex = node;
                    items.Add(new MenuItem(Localization.Get("Smooth Point"), () => ChangePoints(p => SetNodeType(p, node, PathNodeType.Smooth))));
                    items.Add(new MenuItem(Localization.Get("Straight Point"), () => ChangePoints(p => SetNodeType(p, node, PathNodeType.Symmetric))));
                    items.Add(new MenuItem(Localization.Get("Corner Point"), () => ChangePoints(p => SetNodeType(p, node, PathNodeType.Corner))));
                    items.Add(new MenuItem(Localization.Get("Delete Point"), () => DeleteNode(node)) { IsEnabled = path.Nodes.Count > 2 });
                }
                else if (NearestSegment(path, f, e.Pixel, out segment, out t) <= Axes.HitTolerance)
                {
                    PathNode a = path.Nodes[segment], b = path.Nodes[(segment + 1) % path.Nodes.Count];
                    bool curved = a.HasOut || b.HasIn;
                    items.Add(new MenuItem(Localization.Get("Add Point"), () => ChangePoints(p => pointIndex = SplitSegment(p, segment, t))));
                    items.Add(new MenuItem(curved ? "Straight Segment" : "Curved Segment", () => ChangePoints(p => SetSegmentCurved(p, segment, !curved))));
                    if (path.IsClosed) items.Add(new MenuItem(Localization.Get("Open Path"), () => ChangePoints(p => OpenAt(p, segment))));
                }
                if (!path.IsClosed && path.Nodes.Count > 2) items.Add(new MenuItem(Localization.Get("Close Path"), () => ChangePoints(p => p.IsClosed = true)));
                items.Add(new MenuItem(Localization.Get("Exit Edit Points"), ExitEditPoints));
            }
            else
            {
                Shape2D shape = ShapeAt(e.Pixel);
                if (shape == null) return;
                if (!IsSelected(shape)) Select(shape);
                if (!shape.IsLocked)
                {
                    if (shape.CanEditPoints) items.Add(new MenuItem(Localization.Get("Edit Points"), () => EditPoints(shape)));
                    if (shape.HasText) items.Add(new MenuItem(Localization.Get("Edit Text"), () => { Select(shape); StartTextEditing(shape); }));
                    if (!(shape is PathShape) && shape.CanEditPoints) items.Add(new MenuItem(Localization.Get("Convert to Freeform"), () => ConvertToPath(shape)));
                    shape.AddMenuItems(items, new ShapeGesture(shape, map, e.Pixel, e.Pixel, Figure.Input.Keys.Modifiers, null, null));
                }
                items.Add(new MenuItem(Localization.Get("Bring to Front"), () => BringToFront(Selection.ToArray())));
                items.Add(new MenuItem(Localization.Get("Send to Back"), () => SendToBack(Selection.ToArray())));
                items.Add(new MenuItem(Localization.Get("Duplicate"), Duplicate) { InputGesture = "Ctrl+D" });
                items.Add(new MenuItem(Localization.Get("Delete"), DeleteSelection) { InputGesture = "Delete" });
            }
            // the shape's items first, then the axes' own
            if (e.Items.Count > 0) items.Add(MenuItem.Separator());
            e.Items.InsertRange(0, items);
        }

        #endregion
    }
}
