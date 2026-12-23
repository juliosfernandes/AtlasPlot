using System;
using System.Collections.Generic;
using System.Linq;
using AtlasPlot.Interactivity;
using AtlasPlot.Interactivity.UserActions;
using AtlasPlot.Skia;
using SkiaSharp;
using Coordinates = ScottPlot.Coordinates;
using Pixel = ScottPlot.Pixel;
using PixelRect = ScottPlot.PixelRect;

namespace AtlasPlot.Shapes
{
    // the mouse and the keys: drawing, selecting, moving, resizing, turning, yellow handles, typing; and the handles drawn
    public partial class ShapeLayer
    {
        private enum Grab { None, Create, Move, Resize, Rotate, Adjust, LineEnd, Lasso, Handle, Gesture }

        private Grab grab;
        private Pixel down, current;
        private bool dragged, ctrlAtDown, shiftAtDown, deselectOnClick, duplicated;
        private Shape2D grabbed, clickedShape;
        private int handle;                     // resize: 0..7 from the top left, clockwise; adjust: its index; line end: 0 or 1
        private ShapeTool creating;
        private ShapeToolDefinition creatingWith;
        private Shape2D preview;
        private readonly List<Pixel> trail = new List<Pixel>();   // where the mouse was during a gesture of the shape's own
        private readonly Dictionary<Shape2D, ShapeState> startStates = new Dictionary<Shape2D, ShapeState>();
        private ShapeMap gestureMap;
        private DateTime lastClick;
        private Shape2D lastClickShape;
        private Pixel lastClickPixel;

        // text being typed
        private Shape2D editing;
        private int caret;
        private ShapeState editBefore;

        private static readonly int[,] Sides = { { -1, -1 }, { 0, -1 }, { 1, -1 }, { 1, 0 }, { 1, 1 }, { 0, 1 }, { -1, 1 }, { -1, 0 } };

        /// <summary>The shape whose text is being typed, or null.</summary>
        public Shape2D EditingText { get { return editing; } }

        InputResult IInputElement.Execute(UserInputProcessor input, IUserAction action)
        {
            if (mode == ShapeLayerMode.View) return InputResult.None;
            if (drawing != null) return DrawingExecute(input, action);
            if (pointsShape != null)
            {
                InputResult points = PointsExecute(input, action);
                if (points.Handled) return points;
            }
            var button = action as IMouseButtonAction;
            if (button != null && button.Button == MouseButton.Left)
                return button.IsPressed ? LeftDown(input, button.Pixel) : LeftUp(input, button.Pixel);
            var move = action as MouseMove;
            if (move != null) return Move(input, move.Pixel);
            if (action is MouseLeave)
            {
                if (grab == Grab.None) input.Cursor = FigureCursor.Default;
                return InputResult.None;
            }
            var key = action as KeyDown;
            if (key != null) return KeyPressed(input, key.Key);
            var text = action as TextInput;
            if (text != null) return Typed(input, text.Text);
            return grab != Grab.None ? InputResult.Primary : InputResult.None;
        }

        #region mouse

        private bool InData(Pixel p, ShapeMap map)
        {
            PixelRect r = map.DataRect;
            return p.X >= r.Left && p.X <= r.Right && p.Y >= r.Top && p.Y <= r.Bottom;
        }

        private InputResult LeftDown(UserInputProcessor input, Pixel p)
        {
            ShapeMap map = Map();
            // the handles of a shape near the edge may stand outside the data area
            int outsideIndex;
            bool onHandle = selection.Any(s => !s.IsLocked && HandleAt(s, p, map, out outsideIndex) != Grab.None);
            if (!InData(p, map) && !onHandle) return InputResult.None;
            Modifiers mods = input.Keys.Modifiers;
            down = current = p;
            dragged = false;
            duplicated = false;
            ctrlAtDown = (mods & Modifiers.Control) != 0;
            shiftAtDown = (mods & Modifiers.Shift) != 0;
            gestureMap = map;
            startStates.Clear();

            if (customTool != null && customTool.Gesture != ShapeToolGesture.Box || Tool == ShapeTool.Curve || Tool == ShapeTool.Freeform || Tool == ShapeTool.Scribble) return StartDrawing(p, map, (mods & Modifiers.Alt) != 0);
            if (Tool != ShapeTool.Select)
            {
                EndTextEditing();
                creating = Tool;
                creatingWith = customTool;
                preview = creatingWith != null ? creatingWith.CreateShape() : NewShape(creating);
                grab = Grab.Create;
                input.Cursor = creatingWith != null ? creatingWith.Cursor : FigureCursor.Cross;
                return InputResult.Primary;
            }

            // a click in the text being typed moves the caret
            if (editing != null)
            {
                if (HitShape(editing, p))
                {
                    caret = CaretAt(editing, p, map);
                    return InputResult.Done;
                }
                EndTextEditing();
            }

            // the handles of the selected shapes come first, the topmost shape first
            foreach (Shape2D s in selection.AsEnumerable().Reverse())
            {
                if (s.IsLocked) continue;
                int index;
                Grab g = HandleAt(s, p, map, out index);
                if (g == Grab.None) continue;
                if (g == Grab.Handle && s == lastClickShape && (DateTime.Now - lastClick).TotalMilliseconds < 500 && Distance(lastClickPixel, p) < 5)
                {
                    lastClickShape = null;
                    ShapeGesture twice = Gesture(s, p, mods, map, index);
                    if (EditByUser(s, () => s.OnDoubleClick(twice))) return InputResult.Done;
                }
                grab = g;
                grabbed = s;
                handle = index;
                trail.Clear();
                trail.Add(p);
                startStates[s] = s.GetState();
                return InputResult.Primary;
            }

            Shape2D hit = ShapeAt(p);
            if (hit != null)
            {
                // a second click (not a drag) on the same shape, soon and at the same place
                bool doubleClick = hit == lastClickShape && (DateTime.Now - lastClick).TotalMilliseconds < 500 && Distance(lastClickPixel, p) < 5;
                lastClickShape = null;
                if (doubleClick && !hit.IsLocked)
                {
                    ShapeGesture twice = Gesture(hit, p, mods, map, -1);
                    if (EditByUser(hit, () => hit.OnDoubleClick(twice))) { Select(hit); return InputResult.Done; }
                }
                var open = hit as PathShape;
                if (doubleClick && open != null && !open.IsClosed && !hit.IsLocked)
                {
                    EditPoints(hit);
                    return InputResult.Done;
                }
                if (doubleClick && hit.HasText && !hit.IsLocked)
                {
                    lastClickShape = null;
                    Select(hit);
                    StartTextEditing(hit, CaretAt(hit, p, map));
                    return InputResult.Done;
                }
                deselectOnClick = false;
                clickedShape = hit;
                if (ctrlAtDown || shiftAtDown)
                {
                    // toggled on release if the mouse did not move; Ctrl + drag copies
                    if (!IsSelected(hit)) Select(hit, true);
                    else deselectOnClick = true;
                }
                else if (!IsSelected(hit)) Select(hit);
                grab = Grab.Move;
                grabbed = hit;
                trail.Clear();
                trail.Add(p);
                if (!hit.IsLocked && hit.OnPressed(Gesture(hit, p, mods, map, -1)))
                {
                    grab = Grab.Gesture;
                    startStates[hit] = hit.GetState();
                    return InputResult.Primary;
                }
                foreach (Shape2D s in selection) startStates[s] = s.GetState();
                return InputResult.Primary;
            }

            // an empty part of the axes: the axes' own gestures (zoom rectangle, Ctrl region selection), unless the
            // drag is a lasso (Shift, or LassoOnEmptyDrag); a click there clears the selection either way
            lastClickShape = null;
            bool lasso = (shiftAtDown || LassoOnEmptyDrag) && Shapes.Count > 0;   // no shapes: nothing to lasso
            bool hadSelection = selection.Count > 0;
            if (!ctrlAtDown && !shiftAtDown) ClearSelection();
            if (!lasso) return hadSelection && selection.Count == 0 ? InputResult.Redraw : InputResult.None;
            grab = Grab.Lasso;
            return InputResult.Primary;
        }

        private InputResult Move(UserInputProcessor input, Pixel p)
        {
            if (grab == Grab.None)
            {
                input.Cursor = CursorAt(p);
                return InputResult.None;
            }
            current = p;
            if (!dragged && Math.Abs(p.X - down.X) + Math.Abs(p.Y - down.Y) < 3) return InputResult.Primary;
            dragged = true;
            bool shift = (input.Keys.Modifiers & Modifiers.Shift) != 0;
            bool ctrl = (input.Keys.Modifiers & Modifiers.Control) != 0;
            bool alt = (input.Keys.Modifiers & Modifiers.Alt) != 0;
            ShapeMap map = gestureMap;
            switch (grab)
            {
                case Grab.Create:
                    if (creatingWith != null) creatingWith.Place(preview, Snap(down, map, alt), Snap(p, map, alt), input.Keys.Modifiers, map);
                    else PlaceByDrag(preview, Snap(down, map, alt), Snap(p, map, alt), shift, ctrl, map);
                    var creatingArgs = new ShapeChangingEventArgs(preview, ShapeChange.Create, null, preview.GetState());
                    RaiseChanging(creatingArgs);
                    if (!creatingArgs.Cancel) preview.SetState(creatingArgs.Proposed);
                    break;
                case Grab.Move:
                    if (ctrlAtDown && !duplicated) DuplicateForMove();
                    var delta = new Pixel(p.X - down.X, p.Y - down.Y);
                    if (shift) { if (Math.Abs(delta.X) > Math.Abs(delta.Y)) delta = new Pixel(delta.X, 0); else delta = new Pixel(0, delta.Y); }
                    if (GridSize > 0 && !alt && grabbed != null) delta = SnapDelta(grabbed, delta, map);
                    foreach (Shape2D s in startStates.Keys.ToList())
                        if (!s.IsLocked && s.CanMove) Propose(s, ShapeChange.Move, x => x.MoveBy(delta, map));
                    input.Cursor = FigureCursor.Move;
                    break;
                case Grab.Resize:
                    Propose(grabbed, ShapeChange.Resize, x => Resize(x, p, shift, ctrl, map));
                    break;
                case Grab.Rotate:
                    Propose(grabbed, ShapeChange.Rotate, x => Rotate(x, p, shift, map));
                    break;
                case Grab.Adjust:
                    Propose(grabbed, ShapeChange.Adjust, x => x.AdjustOnScreen(handle, p, map));
                    break;
                case Grab.Handle:
                case Grab.Gesture:
                    trail.Add(p);
                    Modifiers held = input.Keys.Modifiers;
                    Propose(grabbed, ShapeChange.Data, x => OwnStep(x, p, held, map, false));
                    break;
                case Grab.LineEnd:
                    Propose(grabbed, ShapeChange.Resize, x => MoveLineEnd((LineShape)x, p, shift, alt, map));
                    break;
            }
            return InputResult.Primary;
        }

        private InputResult LeftUp(UserInputProcessor input, Pixel p)
        {
            if (grab == Grab.None) return InputResult.None;
            Grab g = grab;
            grab = Grab.None;
            ShapeMap map = gestureMap;
            switch (g)
            {
                case Grab.Create:
                    FinishCreate(map, p);
                    break;
                case Grab.Lasso:
                    if (dragged)
                    {
                        PixelRect r = Lasso();
                        foreach (Shape2D s in Shapes)
                        {
                            if (!s.IsVisible) continue;
                            SKRect b;
                            using (SKPath path = s.OutlineOnScreen(map)) b = path.Bounds;
                            if (b.Left >= r.Left && b.Right <= r.Right && b.Top >= r.Top && b.Bottom <= r.Bottom && !IsSelected(s)) selection.Add(s);
                        }
                        OnSelectionChanged();
                    }
                    break;
                case Grab.Move:
                    lastClickShape = dragged ? null : clickedShape;
                    lastClick = DateTime.Now;
                    lastClickPixel = p;
                    if (!dragged)
                    {
                        if (deselectOnClick) Deselect(clickedShape);
                        else if (!ctrlAtDown && !shiftAtDown && selection.Count > 1) Select(clickedShape);
                    }
                    FinishGesture(ShapeChange.Move);
                    break;
                case Grab.Resize:
                case Grab.LineEnd:
                    FinishGesture(ShapeChange.Resize);
                    break;
                case Grab.Handle:
                case Grab.Gesture:
                    lastClickShape = dragged ? null : grabbed;
                    lastClick = DateTime.Now;
                    lastClickPixel = p;
                    if (g == Grab.Gesture)
                    {
                        grab = g;
                        Modifiers held = input.Keys.Modifiers;
                        Propose(grabbed, ShapeChange.Data, x => OwnStep(x, p, held, map, true));
                        grab = Grab.None;
                    }
                    FinishGesture(ShapeChange.Data);
                    break;
                case Grab.Rotate:
                    FinishGesture(ShapeChange.Rotate);
                    break;
                case Grab.Adjust:
                    FinishGesture(ShapeChange.Adjust);
                    break;
            }
            startStates.Clear();
            grabbed = null;
            input.Cursor = CursorAt(p);
            return InputResult.Done;
        }

        // ---- the gestures of a shape's own

        private ShapeGesture Gesture(Shape2D s, Pixel p, Modifiers mods, ShapeMap map, int ownHandle)
        {
            ShapeFrame f = s.GetFrame(map);
            IReadOnlyList<ShapeHandle> handles = ownHandle >= 0 ? s.GetHandles(f.Width / 2, f.Height / 2) : null;
            return new ShapeGesture(s, map, down, p, mods, handles != null && ownHandle < handles.Count ? handles[ownHandle] : null, trail.ToArray());
        }

        private void OwnStep(Shape2D s, Pixel p, Modifiers mods, ShapeMap map, bool released)
        {
            if (grab == Grab.Handle) { s.OnHandleDragged(Gesture(s, p, mods, map, handle)); return; }
            ShapeGesture g = Gesture(s, p, mods, map, -1);
            if (dragged) s.OnDragged(g);
            if (released) s.OnReleased(g);
        }

        // a change the shape makes by itself (a double click, a key): Changing may stop it, and it is a step of undo
        private bool EditByUser(Shape2D s, Func<bool> change)
        {
            ShapeState before = s.GetState();
            if (!change()) return false;
            ShapeState after = s.GetState();
            if (after.SameAs(before) || s.Layer != this) return true;
            var e = new ShapeChangingEventArgs(s, ShapeChange.Data, before.Clone(), after);
            if (!RaiseChanging(e)) { s.SetState(before); return true; }
            s.SetState(e.Proposed);
            after = s.GetState();
            var entry = new StateEntry(ShapeChange.Data);
            entry.Changes.Add(new StateChange(s, before, after));
            Record(entry);
            RaiseChanged(new ShapeChangedEventArgs(s, ShapeChange.Data, before, after, true));
            return true;
        }

        private void CancelGesture()
        {
            foreach (KeyValuePair<Shape2D, ShapeState> kv in startStates) kv.Key.SetState(kv.Value);
            startStates.Clear();
            grab = Grab.None;
            preview = null;
        }

        // the step of a gesture, computed from where the shape was when it started
        private void Propose(Shape2D shape, ShapeChange kind, Action<Shape2D> apply)
        {
            ShapeState start;
            if (!startStates.TryGetValue(shape, out start)) return;
            ShapeState previous = shape.GetState();
            shape.SetState(start.Clone());
            apply(shape);
            var e = new ShapeChangingEventArgs(shape, kind, start.Clone(), shape.GetState());
            shape.SetState(RaiseChanging(e) ? e.Proposed : previous);
        }

        private void FinishGesture(ShapeChange kind)
        {
            var entry = new StateEntry(kind);
            foreach (KeyValuePair<Shape2D, ShapeState> kv in startStates)
            {
                ShapeState now = kv.Key.GetState();
                if (now.SameAs(kv.Value)) continue;
                entry.Changes.Add(new StateChange(kv.Key, kv.Value, now));
            }
            if (duplicated)
            {
                // the copies were added at the start of the drag: one step of undo removes them
                var all = new CompositeEntry();
                foreach (Shape2D s in startStates.Keys) all.Parts.Add(new PresenceEntry(s, IndexOf(s), true));
                Record(all);
                foreach (Shape2D s in startStates.Keys)
                    RaiseChanged(new ShapeChangedEventArgs(s, ShapeChange.Create, null, s.GetState(), true));
                return;
            }
            if (entry.Changes.Count == 0) return;
            Record(entry);
            foreach (StateChange c in entry.Changes) RaiseChanged(new ShapeChangedEventArgs(c.Shape, kind, c.Before, c.After, true));
        }

        // Ctrl + drag: the selection is copied, and the copies move
        private void DuplicateForMove()
        {
            duplicated = true;
            var copies = new List<Shape2D>();
            foreach (Shape2D s in startStates.Keys.ToList())
            {
                s.SetState(startStates[s]);
                Shape2D copy = ShapeJson.Clone(s);
                Insert(copy, -1);
                copies.Add(copy);
            }
            startStates.Clear();
            foreach (Shape2D c in copies) startStates[c] = c.GetState();
            if (grabbed != null) grabbed = copies.FirstOrDefault();
            selection.Clear();
            selection.AddRange(copies);
            OnSelectionChanged();
        }

        private PixelRect Lasso()
        {
            return new PixelRect(Math.Min(down.X, current.X), Math.Max(down.X, current.X), Math.Max(down.Y, current.Y), Math.Min(down.Y, current.Y));
        }

        #endregion

        #region creating

        internal static Shape2D NewShape(ShapeTool tool)
        {
            switch (tool)
            {
                case ShapeTool.Line: return new LineShape();
                case ShapeTool.Arrow: return new LineShape { EndCap = LineCap.Arrow };
                case ShapeTool.DoubleArrow: return new LineShape { StartCap = LineCap.Arrow, EndCap = LineCap.Arrow };
                case ShapeTool.RoundedRectangle: return new RectangleShape { IsRounded = true, CornerRadius = 0.1667 };
                case ShapeTool.Ellipse: return new EllipseShape();
                case ShapeTool.Diamond: return new DiamondShape();
                case ShapeTool.TextBox: return new TextBoxShape();
                case ShapeTool.Elbow: return new ElbowLineShape { EndCap = LineCap.Arrow };
                case ShapeTool.Triangle: return new TriangleShape();
                case ShapeTool.RightTriangle: return new TriangleShape { IsRight = true };
                case ShapeTool.Parallelogram: return new ParallelogramShape();
                case ShapeTool.Trapezoid: return new TrapezoidShape();
                case ShapeTool.Pentagon: return new RegularPolygonShape(new Coordinates(0, 0), 1, 1, 5);
                case ShapeTool.Hexagon: return new RegularPolygonShape(new Coordinates(0, 0), 1, 1, 6);
                case ShapeTool.Octagon: return new RegularPolygonShape(new Coordinates(0, 0), 1, 1, 8);
                case ShapeTool.Star: return new StarShape();
                case ShapeTool.Arc: return new ArcShape();
                case ShapeTool.Pie: return new PieShape();
                case ShapeTool.BlockArrow: return new BlockArrowShape();
                case ShapeTool.Callout: return new CalloutShape();
                default: return new RectangleShape();
            }
        }

        // Shift: square (or a line in steps of 15°); Ctrl: from the center
        internal static void PlaceByDrag(Shape2D shape, Pixel a, Pixel b, bool shift, bool ctrl, ShapeMap map)
        {
            var line = shape as LineShape;
            if (line != null)
            {
                if (shift) b = SnapAngle(a, b);
                if (ctrl) a = new Pixel(2 * a.X - b.X, 2 * a.Y - b.Y);
                line.Start = map.ToUnits(a, line.Units);
                line.End = map.ToUnits(b, line.Units);
                return;
            }
            float dx = b.X - a.X, dy = b.Y - a.Y;
            if (shift)
            {
                float side = Math.Max(Math.Abs(dx), Math.Abs(dy));
                dx = Math.Sign(dx == 0 ? 1 : dx) * side;
                dy = Math.Sign(dy == 0 ? 1 : dy) * side;
            }
            Pixel center = ctrl ? a : new Pixel(a.X + dx / 2, a.Y + dy / 2);
            float w = ctrl ? 2 * Math.Abs(dx) : Math.Abs(dx), h = ctrl ? 2 * Math.Abs(dy) : Math.Abs(dy);
            shape.SetFrame(new ShapeFrame(center, Math.Max(1, w), Math.Max(1, h), 0, false, false), map);
        }

        private void FinishCreate(ShapeMap map, Pixel p)
        {
            Shape2D shape = preview;
            preview = null;
            if (shape == null) return;
            if (!dragged)
            {
                // a click: the default size, centered on the click (a line goes right from it)
                var size = new ScottPlot.PixelSize(DefaultSize, DefaultSize);
                if (creatingWith != null && creatingWith.DefaultSize.HasValue) size = creatingWith.DefaultSize.Value;
                Pixel from = shape is LineShape ? p : new Pixel(p.X - size.Width / 2, p.Y - size.Height / 2);
                var to = new Pixel(from.X + size.Width, shape is LineShape ? p.Y : from.Y + size.Height);
                if (creatingWith != null) creatingWith.Place(shape, from, to, Modifiers.None, map);
                else PlaceByDrag(shape, from, to, false, false, map);
                if (shape is TextBoxShape)
                {
                    var box = (TextBoxShape)shape;
                    ShapeFrame tf = box.GetFrame(map);
                    tf.Width = DefaultSize * 1.5f;
                    tf.Height = box.FittedHeight(tf);
                    tf.Center = new Pixel(p.X + tf.Width / 2, p.Y + tf.Height / 2);
                    box.SetFrame(tf, map);
                }
            }
            Insert(shape, -1);
            Record(new PresenceEntry(shape, IndexOf(shape), true));
            RaiseChanged(new ShapeChangedEventArgs(shape, ShapeChange.Create, null, shape.GetState(), true));
            if (!KeepTool) Tool = ShapeTool.Select;
            Select(shape);
            if (shape is TextBoxShape || shape is CalloutShape || creatingWith != null && creatingWith.StartsTyping) StartTextEditing(shape, shape.Text.Length);
        }

        #endregion

        #region handles

        private float HandleRadius { get { return HandleStyle.HandleSize / 2 + 3; } }

        private static Pixel Unflip(Pixel local, ShapeFrame f)
        {
            return new Pixel(f.FlipH ? -local.X : local.X, f.FlipV ? -local.Y : local.Y);
        }

        private static float Distance(Pixel a, Pixel b)
        {
            float dx = a.X - b.X, dy = a.Y - b.Y;
            return (float)Math.Sqrt(dx * dx + dy * dy);
        }

        // where the handles of a selected shape are, in figure pixels
        private Pixel[] ResizeHandles(Shape2D s, ShapeFrame f)
        {
            if (s is LineShape)
            {
                var line = (LineShape)s;
                return new[] { f.ToWorld(new Pixel(-f.Width / 2, 0)), f.ToWorld(new Pixel(f.Width / 2, 0)) };
            }
            var result = new Pixel[8];
            for (int i = 0; i < 8; i++) result[i] = f.ToWorld(new Pixel(Sides[i, 0] * f.Width / 2, Sides[i, 1] * f.Height / 2));
            return result;
        }

        private Pixel RotateHandle(ShapeFrame f)
        {
            return f.ToWorld(new Pixel(0, -f.Height / 2 - HandleStyle.RotateOffset));
        }



        private Grab HandleAt(Shape2D s, Pixel p, ShapeMap map, out int index)
        {
            index = -1;
            ShapeFrame f = s.GetFrame(map);
            float r = HandleRadius;
            IReadOnlyList<ShapeHandle> own = s.GetHandles(f.Width / 2, f.Height / 2);
            for (int i = 0; i < own.Count; i++) if (Distance(f.FromShape(own[i].Position), p) <= r) { index = i; return Grab.Handle; }
            if (s is LineShape)
            {
                Pixel[] ends = ResizeHandles(s, f);
                for (int i = 0; i < 2 && s.CanResize; i++) if (Distance(ends[i], p) <= r) { index = i; return Grab.LineEnd; }
                Pixel[] bends = s.AdjustHandlesOnScreen(map);
                for (int i = 0; i < bends.Length; i++) if (Distance(bends[i], p) <= r) { index = i; return Grab.Adjust; }
                return Grab.None;
            }
            if (s.CanRotate && Distance(RotateHandle(f), p) <= HandleStyle.RotateSize / 2 + 3) return Grab.Rotate;
            Pixel[] adjust = s.AdjustHandlesOnScreen(map);
            for (int i = 0; i < adjust.Length; i++) if (Distance(adjust[i], p) <= r) { index = i; return Grab.Adjust; }
            Pixel[] sides = ResizeHandles(s, f);
            for (int i = 0; i < sides.Length && s.CanResize; i++) if (Distance(sides[i], p) <= r) { index = i; return Grab.Resize; }
            return Grab.None;
        }

        private Shape2D ShapeAt(Pixel p)
        {
            HitTestResult best = null;
            foreach (Shape2D s in Shapes.AsEnumerable().Reverse())
            {
                HitTestResult hit = s.HitTest(p, Axes.HitTolerance);
                if (hit != null && hit.IsBetterThan(best)) best = hit;
            }
            return best == null ? null : (Shape2D)best.Plottable;
        }

        private bool HitShape(Shape2D s, Pixel p) { return s.HitTest(p, Axes.HitTolerance) != null; }

        private FigureCursor CursorAt(Pixel p)
        {
            ShapeMap map = Map();
            bool inData = InData(p, map);
            if (Tool != ShapeTool.Select) return !inData ? FigureCursor.Default : customTool != null ? customTool.Cursor : FigureCursor.Cross;
            if (inData && editing != null && HitShape(editing, p)) return FigureCursor.Text;
            foreach (Shape2D s in selection.AsEnumerable().Reverse())
            {
                if (s.IsLocked) continue;
                int index;
                Grab g = HandleAt(s, p, map, out index);
                if (g == Grab.Rotate) return FigureCursor.Rotate;
                if (g == Grab.Adjust) return FigureCursor.Hand;
                if (g == Grab.LineEnd) return FigureCursor.Cross;
                if (g == Grab.Handle)
                {
                    ShapeFrame own = s.GetFrame(map);
                    return s.GetHandles(own.Width / 2, own.Height / 2)[index].Cursor;
                }
                if (g == Grab.Resize) return SizeCursor(s.GetFrame(map), index);
            }
            if (!inData) return FigureCursor.Default;
            Shape2D hit = ShapeAt(p);
            if (hit == null || hit.IsLocked) return FigureCursor.Default;
            ShapeFrame box = hit.GetFrame(map);
            return hit.GetCursor(box.ToShape(p), box.Width / 2, box.Height / 2) ?? (hit.CanMove ? FigureCursor.Move : FigureCursor.Default);
        }

        // the double arrow nearest the handle's direction once the shape is turned
        private static FigureCursor SizeCursor(ShapeFrame f, int index)
        {
            double angle = Math.Atan2(Sides[index, 1] * Math.Max(f.Height, 1), Sides[index, 0] * Math.Max(f.Width, 1)) * 180 / Math.PI + f.Rotation;
            angle = ((angle % 180) + 180) % 180;
            int step = (int)Math.Round(angle / 45) % 4;
            switch (step)
            {
                case 0: return FigureCursor.SizeWE;
                case 1: return FigureCursor.SizeNWSE;
                case 2: return FigureCursor.SizeNS;
                default: return FigureCursor.SizeNESW;
            }
        }

        #endregion

        #region geometry of the gestures

        private void Resize(Shape2D s, Pixel p, bool shift, bool ctrl, ShapeMap map)
        {
            ShapeFrame f = s.GetFrame(map);
            int sx = Sides[handle, 0], sy = Sides[handle, 1];
            float hw = f.Width / 2, hh = f.Height / 2;
            Pixel m = f.ToLocal(p);
            float ax = -sx * hw, ay = -sy * hh;          // the handle across stays where it is
            float w = sx == 0 ? 2 * hw : ctrl ? 2 * m.X * sx : (m.X - ax) * sx;
            float h = sy == 0 ? 2 * hh : ctrl ? 2 * m.Y * sy : (m.Y - ay) * sy;
            if (s.KeepsProportions) shift = !shift;   // pictures keep their proportions unless Shift
            if (shift && sx != 0 && sy != 0 && hw > 0 && hh > 0)
            {
                float k = Math.Max(Math.Abs(w) / (2 * hw), Math.Abs(h) / (2 * hh));
                w = Math.Sign(w == 0 ? 1 : w) * k * 2 * hw;
                h = Math.Sign(h == 0 ? 1 : h) * k * 2 * hh;
            }
            float cx = sx == 0 || ctrl ? 0 : ax + sx * w / 2;
            float cy = sy == 0 || ctrl ? 0 : ay + sy * h / 2;
            var frame = new ShapeFrame(f.ToWorld(new Pixel(cx, cy)), Math.Max(1, Math.Abs(w)), Math.Max(1, Math.Abs(h)), f.Rotation,
                                       w < 0 ? !f.FlipH : f.FlipH, h < 0 ? !f.FlipV : f.FlipV);
            s.SetFrame(frame, map);
        }

        private static void Rotate(Shape2D s, Pixel p, bool shift, ShapeMap map)
        {
            ShapeFrame f = s.GetFrame(map);
            double angle = Math.Atan2(p.Y - f.Center.Y, p.X - f.Center.X) * 180 / Math.PI + 90;
            if (shift) angle = Math.Round(angle / 15) * 15;
            angle = ((angle % 360) + 360) % 360;
            f.Rotation = (float)angle;
            s.SetFrame(f, map);
        }

        private void MoveLineEnd(LineShape line, Pixel p, bool shift, bool alt, ShapeMap map)
        {
            Pixel other = map.ToPixel(handle == 0 ? line.End : line.Start, line.Units);
            if (shift) p = SnapAngle(other, p);
            else p = Snap(p, map, alt);
            if (handle == 0) line.Start = map.ToUnits(p, line.Units);
            else line.End = map.ToUnits(p, line.Units);
        }

        private static Pixel SnapAngle(Pixel from, Pixel to)
        {
            double dx = to.X - from.X, dy = to.Y - from.Y, length = Math.Sqrt(dx * dx + dy * dy);
            double angle = Math.Round(Math.Atan2(dy, dx) / (Math.PI / 12)) * (Math.PI / 12);
            return new Pixel((float)(from.X + length * Math.Cos(angle)), (float)(from.Y + length * Math.Sin(angle)));
        }

        private Pixel Snap(Pixel p, ShapeMap map, bool alt)
        {
            if (GridSize <= 0 || alt) return p;
            Coordinates c = map.ToUnits(p, ShapeUnits.Data);
            return map.ToPixel(new Coordinates(Math.Round(c.X / GridSize) * GridSize, Math.Round(c.Y / GridSize) * GridSize), ShapeUnits.Data);
        }

        // the move that puts the grabbed shape's top left corner on the grid
        private Pixel SnapDelta(Shape2D grabbedShape, Pixel delta, ShapeMap map)
        {
            ShapeState start;
            if (!startStates.TryGetValue(grabbedShape, out start)) return delta;
            ShapeState now = grabbedShape.GetState();
            grabbedShape.SetState(start);
            ShapeFrame f = grabbedShape.GetFrame(map);
            grabbedShape.SetState(now);
            var corner = new Pixel(f.Center.X - f.Width / 2 + delta.X, f.Center.Y - f.Height / 2 + delta.Y);
            Pixel snapped = Snap(corner, map, false);
            return new Pixel(delta.X + snapped.X - corner.X, delta.Y + snapped.Y - corner.Y);
        }

        #endregion

        #region keys and text

        private InputResult KeyPressed(UserInputProcessor input, Key key)
        {
            Modifiers mods = input.Keys.Modifiers;
            bool ctrl = (mods & Modifiers.Control) != 0, shift = (mods & Modifiers.Shift) != 0;
            if (editing != null) return TextKey(key, ctrl);
            if (ctrl && key.Equals(Key.Character('z'))) { if (shift) Redo(); else Undo(); return InputResult.Done; }
            if (ctrl && key.Equals(Key.Character('y'))) { Redo(); return InputResult.Done; }
            if (ctrl && key.Equals(Key.Character('a'))) { SelectAll(); return InputResult.Done; }
            if (key.Equals(Key.Escape))
            {
                if (grab != Grab.None) { CancelGesture(); return InputResult.Done; }
                if (Tool != ShapeTool.Select) { Tool = ShapeTool.Select; input.Cursor = FigureCursor.Default; return InputResult.Done; }
                if (selection.Count > 0) { ClearSelection(); return InputResult.Done; }
                return InputResult.None;
            }
            if (selection.Count == 0) return InputResult.None;
            Shape2D alone = selection.Count == 1 && !selection[0].IsLocked ? selection[0] : null;
            if (alone != null && grab == Grab.None && EditByUser(alone, () => alone.OnKey(key, mods))) return InputResult.Done;
            if (ctrl && key.Equals(Key.Character('d'))) { Duplicate(); return InputResult.Done; }
            if (key.Equals(Key.Delete) || key.Equals(Key.Back)) { DeleteSelection(); return InputResult.Done; }
            float step = shift ? 10 : 1;
            Pixel nudge = key.Equals(Key.Left) ? new Pixel(-step, 0) : key.Equals(Key.Right) ? new Pixel(step, 0)
                        : key.Equals(Key.Up) ? new Pixel(0, -step) : key.Equals(Key.Down) ? new Pixel(0, step) : new Pixel(0, 0);
            if (nudge.X != 0 || nudge.Y != 0)
            {
                Nudge(nudge);
                return InputResult.Done;
            }
            if (key.Equals(Key.Enter) && selection.Count == 1 && selection[0].HasText && !selection[0].IsLocked)
            {
                StartTextEditing(selection[0], selection[0].Text.Length);
                return InputResult.Done;
            }
            return InputResult.None;
        }

        private void Nudge(Pixel delta)
        {
            ShapeMap map = Map();
            var entry = new StateEntry(ShapeChange.Move);
            foreach (Shape2D s in selection.Where(x => !x.IsLocked && x.CanMove))
            {
                ShapeState before = s.GetState();
                startStates[s] = before;
                Propose(s, ShapeChange.Move, x => x.MoveBy(delta, map));
                ShapeState after = s.GetState();
                if (!after.SameAs(before)) entry.Changes.Add(new StateChange(s, before, after));
            }
            startStates.Clear();
            if (entry.Changes.Count == 0) return;
            Record(entry);
            foreach (StateChange c in entry.Changes) RaiseChanged(new ShapeChangedEventArgs(c.Shape, ShapeChange.Move, c.Before, c.After, true));
        }

        /// <summary>Deletes the selected shapes, as the Delete key does (recorded for undo).</summary>
        public void DeleteSelection()
        {
            List<Shape2D> gone = selection.Where(s => !s.IsLocked).ToList();
            if (gone.Count == 0) return;
            var entry = new CompositeEntry();
            foreach (Shape2D s in gone)
            {
                ShapeState state = s.GetState();
                entry.Parts.Add(new PresenceEntry(s, IndexOf(s), false));
                Remove(s);
                RaiseChanged(new ShapeChangedEventArgs(s, ShapeChange.Delete, state, null, true));
            }
            Record(entry);
        }

        /// <summary>Copies the selected shapes a little lower right and selects the copies, as Ctrl+D (recorded for undo).</summary>
        public void Duplicate()
        {
            if (selection.Count == 0) return;
            ShapeMap map = Map();
            var copies = new List<Shape2D>();
            var entry = new CompositeEntry();
            foreach (Shape2D s in selection)
            {
                Shape2D copy = ShapeJson.Clone(s);
                copy.MoveBy(new Pixel(12, 12), map);
                Insert(copy, -1);
                entry.Parts.Add(new PresenceEntry(copy, IndexOf(copy), true));
                copies.Add(copy);
            }
            Record(entry);
            foreach (Shape2D c in copies) RaiseChanged(new ShapeChangedEventArgs(c, ShapeChange.Create, null, c.GetState(), true));
            selection.Clear();
            selection.AddRange(copies);
            OnSelectionChanged();
        }

        /// <summary>Starts typing in <paramref name="shape"/>, the caret at <paramref name="caretIndex"/> (-1: at the end).</summary>
        public void StartTextEditing(Shape2D shape, int caretIndex = -1)
        {
            if (shape == null || shape.Layer != this || !shape.HasText) return;
            if (editing != null && editing != shape) EndTextEditing();
            if (editing == null) editBefore = shape.GetState();
            editing = shape;
            caret = caretIndex < 0 ? shape.Text.Length : Math.Min(caretIndex, shape.Text.Length);
            UpdateKeyboardFocus();
        }

        /// <summary>Stops typing: <see cref="Changed"/> is raised once if the text changed.</summary>
        public void EndTextEditing()
        {
            if (editing == null) return;
            Shape2D shape = editing;
            ShapeState before = editBefore;
            editing = null;
            editBefore = null;
            UpdateKeyboardFocus();
            ShapeState after = shape.GetState();
            if (before == null || after.SameAs(before)) return;
            var entry = new StateEntry(ShapeChange.Text);
            entry.Changes.Add(new StateChange(shape, before, after));
            Record(entry);
            RaiseChanged(new ShapeChangedEventArgs(shape, ShapeChange.Text, before, after, true));
        }

        private InputResult Typed(UserInputProcessor input, string text)
        {
            string printable = new string((text ?? "").Where(c => c >= ' ').ToArray());
            if (printable.Length == 0) return InputResult.None;
            if (editing == null)
            {
                // typing with one shape selected types in it, as in PowerPoint
                if (selection.Count != 1 || !selection[0].HasText || selection[0].IsLocked) return InputResult.None;
                StartTextEditing(selection[0], -1);
            }
            ChangeText(editing.Text.Insert(caret, printable), caret + printable.Length);
            return InputResult.Done;
        }

        private InputResult TextKey(Key key, bool ctrl)
        {
            string t = editing.Text;
            if (key.Equals(Key.Escape)) { EndTextEditing(); return InputResult.Done; }
            if (key.Equals(Key.Enter)) { ChangeText(t.Insert(caret, "\n"), caret + 1); return InputResult.Done; }
            if (key.Equals(Key.Back)) { if (caret > 0) ChangeText(t.Remove(caret - 1, 1), caret - 1); return InputResult.Done; }
            if (key.Equals(Key.Delete)) { if (caret < t.Length) ChangeText(t.Remove(caret, 1), caret); return InputResult.Done; }
            if (key.Equals(Key.Left)) { caret = Math.Max(0, caret - 1); return InputResult.Done; }
            if (key.Equals(Key.Right)) { caret = Math.Min(t.Length, caret + 1); return InputResult.Done; }
            if (key.Equals(Key.Home)) { caret = t.LastIndexOf('\n', Math.Max(0, caret - 1)) + 1; if (caret > 0 && t[caret - 1] != '\n') caret = 0; return InputResult.Done; }
            if (key.Equals(Key.End)) { int n = t.IndexOf('\n', caret); caret = n < 0 ? t.Length : n; return InputResult.Done; }
            if (ctrl && key.Equals(Key.Character('a'))) { caret = t.Length; return InputResult.Done; }
            // letters come as typed text; the key itself is taken so that no shortcut fires while typing
            return key.IsModifier ? InputResult.None : InputResult.Consumed;
        }

        private void ChangeText(string text, int newCaret)
        {
            Shape2D shape = editing;
            ShapeState before = shape.GetState();
            ShapeState proposed = before.Clone();
            proposed.Text = text;
            var box = shape as TextBoxShape;
            if (box != null && box.AutoHeight)
            {
                // the box grows or shrinks down from its top edge
                ShapeMap map = Map();
                shape.SetState(proposed);
                ShapeFrame f = shape.GetFrame(map);
                float h = box.FittedHeight(f), dh = (h - f.Height) / 2;
                Pixel shift = f.ToWorld(new Pixel(0, dh));
                f.Center = shift;
                f.Height = h;
                shape.SetFrame(f, map);
                proposed = shape.GetState();
                shape.SetState(before);
            }
            var e = new ShapeChangingEventArgs(shape, ShapeChange.Text, editBefore.Clone(), proposed);
            if (!RaiseChanging(e)) return;
            shape.SetState(e.Proposed);
            caret = Math.Max(0, Math.Min(newCaret, shape.Text.Length));
        }

        private int CaretAt(Shape2D shape, Pixel p, ShapeMap map)
        {
            ShapeFrame f = shape.GetFrame(map);
            List<TextLine> lines = shape.LayoutText(f, shape.Text);
            if (lines.Count == 0) return 0;
            Pixel local = f.ToLocal(p);
            TextLine line = lines.LastOrDefault(l => l.Top <= local.Y) ?? lines[0];
            int best = 0;
            for (int i = 1; i < line.Advances.Length; i++)
                if (Math.Abs(line.X + line.Advances[i] - local.X) < Math.Abs(line.X + line.Advances[best] - local.X)) best = i;
            return line.Start + best;
        }

        #endregion

        #region drawing

        /// <inheritdoc/>
        public void Render(SKCanvas canvas, PixelRect rect, SkiaRenderOptions options)
        {
            if (options.Export || mode == ShapeLayerMode.View) return;
            if (preview == null && selection.Count == 0 && grab != Grab.Lasso && editing == null && drawing == null && pointsShape == null) return;
            ShapeMap map = Map();
            PixelRect data = map.DataRect;
            canvas.Save();
            canvas.ClipRect(new SKRect(rect.Left, rect.Top, rect.Right, rect.Bottom));   // handles may stand outside the data area
            canvas.Save();
            canvas.ClipRect(new SKRect(data.Left, data.Top, data.Right, data.Bottom));
            if (preview != null && dragged) preview.Draw(canvas, map, true);
            if (drawing != null) DrawDrawing(canvas, map);
            canvas.Restore();
            foreach (Shape2D s in selection) if (s.Layer == this && s.IsVisible && s != pointsShape) DrawSelected(canvas, s, map);
            if (grab == Grab.Lasso && dragged)
            {
                PixelRect r = Lasso();
                var box = new SKRect(r.Left, r.Top, r.Right, r.Bottom);
                using (var fill = new SKPaint { Color = Shape2D.Sk(HandleStyle.LassoFill), Style = SKPaintStyle.Fill })
                using (var line = new SKPaint { Color = Shape2D.Sk(HandleStyle.LassoLine), Style = SKPaintStyle.Stroke, StrokeWidth = 1 })
                {
                    canvas.DrawRect(box, fill);
                    canvas.DrawRect(box, line);
                }
            }
            if (editing != null && editing.Layer == this) DrawCaret(canvas, editing, map);
            DrawPoints(canvas, map);
            canvas.Restore();
        }

        private void DrawSelected(SKCanvas canvas, Shape2D s, ShapeMap map)
        {
            ShapeFrame f = s.GetFrame(map);
            ShapeHandleStyle st = HandleStyle;
            if (!(s is LineShape))
                using (var frame = new SKPaint { Color = Shape2D.Sk(st.FrameColor), Style = SKPaintStyle.Stroke, StrokeWidth = 1, IsAntialias = true })
                using (var path = new SKPath())
                {
                    path.AddRect(new SKRect(-f.Width / 2, -f.Height / 2, f.Width / 2, f.Height / 2));
                    path.Transform(f.LocalToWorldUnflipped());
                    canvas.DrawPath(path, frame);
                }
            if (s.IsLocked) return;
            if (s.CanResize) foreach (Pixel h in ResizeHandles(s, f)) DrawHandle(canvas, h, st.HandleFill, st.HandleLine);
            if (!(s is LineShape) && s.CanRotate) DrawRotateHandle(canvas, RotateHandle(f));
            foreach (Pixel h in s.AdjustHandlesOnScreen(map)) DrawHandle(canvas, h, st.AdjustFill, st.AdjustLine);
            foreach (ShapeHandle h in s.GetHandles(f.Width / 2, f.Height / 2))
                DrawHandle(canvas, f.FromShape(h.Position), h.Fill ?? st.AdjustFill, h.Line ?? st.AdjustLine, h.Look);
        }

        private void DrawHandle(SKCanvas canvas, Pixel at, ScottPlot.Color fill, ScottPlot.Color line, ShapeHandleLook look = ShapeHandleLook.Circle)
        {
            float r = HandleStyle.HandleSize / 2;
            if (look != ShapeHandleLook.Circle)
            {
                using (var shape = new SKPath())
                using (var paint = new SKPaint { Color = Shape2D.Sk(fill), IsAntialias = true })
                {
                    if (look == ShapeHandleLook.Square) shape.AddRect(new SKRect(at.X - r, at.Y - r, at.X + r, at.Y + r));
                    else
                    {
                        float d = r * 1.3f;
                        shape.MoveTo(at.X, at.Y - d);
                        shape.LineTo(at.X + d, at.Y);
                        shape.LineTo(at.X, at.Y + d);
                        shape.LineTo(at.X - d, at.Y);
                        shape.Close();
                    }
                    canvas.DrawPath(shape, paint);
                    paint.Color = Shape2D.Sk(line);
                    paint.Style = SKPaintStyle.Stroke;
                    paint.StrokeWidth = 1;
                    canvas.DrawPath(shape, paint);
                }
                return;
            }
            if (HandleStyle.HandleShadow.A > 0)
                using (var shadow = new SKPaint { Color = Shape2D.Sk(HandleStyle.HandleShadow), IsAntialias = true })
                    canvas.DrawCircle(at.X + 0.5f, at.Y + 1, r + 0.5f, shadow);
            using (var paint = new SKPaint { Color = Shape2D.Sk(fill), IsAntialias = true })
                canvas.DrawCircle(at.X, at.Y, r, paint);
            using (var paint = new SKPaint { Color = Shape2D.Sk(line), IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 1 })
                canvas.DrawCircle(at.X, at.Y, r, paint);
        }

        // a circular arrow, as PowerPoint's rotation handle
        private void DrawRotateHandle(SKCanvas canvas, Pixel at)
        {
            float r = HandleStyle.RotateSize / 2 - 1.5f;
            using (var ink = new SKPaint { Color = Shape2D.Sk(HandleStyle.RotateColor), IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 2, StrokeCap = SKStrokeCap.Round })
            using (var head = new SKPaint { Color = Shape2D.Sk(HandleStyle.RotateColor), IsAntialias = true })
            using (var arc = new SKPath())
            using (var tip = new SKPath())
            {
                arc.AddArc(new SKRect(at.X - r, at.Y - r, at.X + r, at.Y + r), -60, 300);
                canvas.DrawPath(arc, ink);
                // the arrowhead at the arc's start (-60°), pointing back along the arc
                double a = -60 * Math.PI / 180;
                float ex = at.X + r * (float)Math.Cos(a), ey = at.Y + r * (float)Math.Sin(a);
                tip.MoveTo(ex + 4, ey - 1);
                tip.LineTo(ex - 2.5f, ey - 4);
                tip.LineTo(ex - 1, ey + 3.5f);
                tip.Close();
                canvas.DrawPath(tip, head);
            }
        }

        private void DrawCaret(SKCanvas canvas, Shape2D shape, ShapeMap map)
        {
            ShapeFrame f = shape.GetFrame(map);
            List<TextLine> lines = shape.LayoutText(f, shape.Text);
            float x, top, height;
            TextLine line = lines.LastOrDefault(l => l.Start <= caret) ?? lines.FirstOrDefault();
            if (line == null)
            {
                SKRect box = shape.GetTextRect(f.Width / 2, f.Height / 2);
                using (SKPaint p = shape.TextPaint()) { x = box.MidX; top = box.MidY - p.FontSpacing / 2; height = p.FontSpacing; }
            }
            else
            {
                int i = Math.Max(0, Math.Min(caret - line.Start, line.Text.Length));
                x = line.X + line.Advances[i];
                top = line.Top;
                height = line.Height;
            }
            canvas.Save();
            SKMatrix toWorld = f.LocalToWorldUnflipped();
            canvas.Concat(ref toWorld);
            using (var paint = new SKPaint { Color = Shape2D.Sk(HandleStyle.CaretColor), StrokeWidth = 1.2f, IsAntialias = true })
                canvas.DrawLine(x, top + 2, x, top + height - 2, paint);
            canvas.Restore();
        }

        #endregion
    }
}
