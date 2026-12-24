using System;
using System.Collections.Generic;
using System.Linq;
using AtlasPlot.Interactivity.UserActions;
using AtlasPlot.Overlays;
using Pixel = ScottPlot.Pixel;
using PixelRect = ScottPlot.PixelRect;

namespace AtlasPlot.Interactivity
{
    // Turns mouse and keyboard actions into gestures, and gestures into intents through the processor's bindings.
    internal sealed class GestureEngine
    {
        private readonly UserInputProcessor input;
        private readonly RectangleOverlay overlay = new RectangleOverlay();

        // the press in progress
        private MouseButton pressedButton;
        private Pixel start, previous;
        private Modifiers pressModifiers;
        private Axes target;

        // the drag in progress, once the press moved past the threshold
        private bool dragDecided;
        private GestureBinding drag;

        // the last click, for double clicks
        private MouseButton lastClickButton;
        private Pixel lastClickPixel;
        private DateTime lastClickTime = DateTime.MinValue;

        public GestureEngine(UserInputProcessor input)
        {
            this.input = input;
        }

        /// <summary>True while a drag is in progress: the engine wants every action until the release.</summary>
        public bool IsDragging { get { return drag != null; } }

        public void Reset()
        {
            pressedButton = null;
            dragDecided = false;
            drag = null;
            if (target != null) target.EndSelectionPreview();
            // the focus lost during the drag: no input asks for the frame without the rectangle
            if (input.Figure.Remove(overlay)) input.Figure.InvalidateFrame();
        }

        /// <summary>The release of <paramref name="button"/> went to something else: the gesture it was pressed for is over.</summary>
        public void Forget(MouseButton button)
        {
            if (pressedButton != null && pressedButton.Equals(button)) Reset();
        }

        /// <summary>True when all the last action changed is marked in the figure: the views it moved, or the rectangle being drawn.</summary>
        public bool ChangedViewsOnly { get { return marked && !unmarked; } }

        private bool marked, unmarked;

        private bool Perform(FigureActionEventArgs args)
        {
            bool viewOnly, changed = input.PerformMarked(args, out viewOnly);
            if (viewOnly) marked = true;
            else if (changed) unmarked = true;
            return changed;
        }

        public bool Execute(IUserAction action)
        {
            marked = unmarked = false;
            var button = action as IMouseButtonAction;
            if (button != null) return button.IsPressed ? Press(button) : Release(button);

            var move = action as MouseMove;
            if (move != null) return pressedButton != null ? DragMove(move.Pixel) : Hover(move.Pixel);

            if (action is MouseLeave) return pressedButton == null && Hover(new Pixel(float.NaN, float.NaN));

            if (action is MouseWheelUp || action is MouseWheelDown)
            {
                Pixel p = ((IMouseAction)action).Pixel;
                double factor = action is MouseWheelUp ? input.WheelZoomFactor : 1 / input.WheelZoomFactor;
                return Run(Gesture.Wheel(input.Keys.Modifiers), input.AxesAt(p), p, e => e.Factor = factor);
            }

            var key = action as KeyDown;
            if (key != null && !key.Key.IsModifier)
                return Run(Gesture.KeyPress(key.Key, input.Keys.Modifiers), input.AxesAt(input.LastMousePixel), input.LastMousePixel, null);

            return false;
        }

        // clicks, double clicks, keys and the wheel: the bindings are tried in order until one changes something
        // (or is cancelled, which uses the gesture up)
        private bool Run(Gesture gesture, Axes axes, Pixel pixel, Action<FigureActionEventArgs> values)
        {
            foreach (GestureBinding binding in input.Bindings[gesture])
            {
                FigureActionEventArgs args = Args(binding, axes, pixel, gesture.Modifiers);
                if (values != null) values(args);
                if (binding.Setup != null) binding.Setup(args);
                bool changed = Perform(args);
                if (changed || args.Cancel) return changed;
            }
            return false;
        }

        private static FigureActionEventArgs Args(GestureBinding binding, Axes axes, Pixel pixel, Modifiers modifiers)
        {
            return new FigureActionEventArgs(binding.Intent, axes) { Pixel = pixel, Modifiers = modifiers };
        }

        private bool Hover(Pixel pixel)
        {
            Modifiers m = input.Keys.Modifiers;
            Gesture gesture = Gesture.Move(m);
            if (m != Modifiers.None && input.Bindings[gesture].Count == 0) gesture = Gesture.Move();
            Axes axes = float.IsNaN(pixel.X) ? null : input.AxesAt(pixel);
            return Run(gesture, axes, pixel, null);
        }

        private bool Press(IMouseButtonAction button)
        {
            // the same button pressed again: its release was never seen (the mouse let go outside the view, or a
            // figure set up mid-gesture), so the old gesture is forgotten and this press starts a new one
            if (pressedButton != null && pressedButton.Equals(button.Button)) Reset();
            if (pressedButton != null) return false;   // a second button during a gesture is ignored
            pressedButton = button.Button;
            start = previous = button.Pixel;
            pressModifiers = input.Keys.Modifiers;
            target = input.AxesAt(button.Pixel);
            dragDecided = false;
            drag = null;
            return false;
        }

        private bool DragMove(Pixel pixel)
        {
            if (!dragDecided)
            {
                if (Math.Abs(pixel.X - start.X) < input.DragThreshold && Math.Abs(pixel.Y - start.Y) < input.DragThreshold) return false;
                dragDecided = true;
                drag = ChooseDrag();
                if (drag == null) return false;
            }
            if (drag == null) return false;

            bool changed;
            switch (drag.Intent.Drag)
            {
                case DragKind.Rectangle:
                    if (ShowRectangle(pixel)) marked = true;
                    else unmarked = true;
                    changed = true;
                    break;
                default:
                    FigureActionEventArgs args = DragArgs(drag, DragPhase.Move, pixel);
                    changed = Perform(args);
                    break;
            }
            previous = pixel;
            return changed;
        }

        // the first binding of the drag gesture that takes the drag
        private GestureBinding ChooseDrag()
        {
            foreach (GestureBinding binding in DragBindings())
            {
                if (binding.Intent.Drag == DragKind.Rectangle) return binding;
                FigureActionEventArgs begin = DragArgs(binding, DragPhase.Begin, start);
                bool changed = Perform(begin);
                if (begin.Cancel) continue;
                if (binding.Intent.Drag == DragKind.Item && !changed) continue;   // nothing to drag there
                return binding;
            }
            return null;
        }

        // the bindings of the drag; in a drag mode (Input.DragMode), a left drag with no key does the mode's intent,
        // after dragging an item under the pointer
        private IEnumerable<GestureBinding> DragBindings()
        {
            Gesture gesture = Gesture.Drag(pressedButton, pressModifiers);
            FigureIntent mode = input.DragMode;
            if (mode == null || !pressedButton.Equals(MouseButton.Left) || pressModifiers != Modifiers.None) return input.Bindings[gesture];
            var bindings = input.Bindings[gesture].Where(b => b.Intent.Drag == DragKind.Item).ToList();
            bindings.Add(new GestureBinding(gesture, mode, null));
            return bindings;
        }

        private FigureActionEventArgs DragArgs(GestureBinding binding, DragPhase phase, Pixel pixel)
        {
            FigureActionEventArgs args = Args(binding, target, pixel, pressModifiers);
            args.Phase = phase;
            args.Start = start;
            args.Delta = new Pixel(pixel.X - previous.X, pixel.Y - previous.Y);
            if (binding.Setup != null) binding.Setup(args);
            return args;
        }

        private bool Release(IMouseButtonAction button)
        {
            if (pressedButton == null || !button.Button.Equals(pressedButton)) return false;
            MouseButton released = pressedButton;
            pressedButton = null;

            if (drag != null)
            {
                GestureBinding binding = drag;
                drag = null;
                if (binding.Intent.Drag == DragKind.Rectangle)
                {
                    if (target != null) target.EndSelectionPreview();
                    // asked for before the action, whose handlers (SelectionChanged...) may open a dialog or fail
                    if (input.Figure.Remove(overlay)) input.Figure.InvalidateFrameNow();
                    bool forward = button.Pixel.X >= start.X;
                    FigureIntent intent = forward || binding.Intent.Reverse == null ? binding.Intent : binding.Intent.Reverse;
                    FigureActionEventArgs args = Args(binding, target, button.Pixel, pressModifiers);
                    args.Intent = intent;
                    args.Start = start;
                    args.Rectangle = RectangleFrom(button.Pixel, intent);
                    if (binding.Setup != null) binding.Setup(args);
                    Perform(args);
                    unmarked = true;   // the rectangle is gone
                    return true;
                }
                unmarked = true;
                Perform(DragArgs(binding, DragPhase.End, button.Pixel));
                return true;
            }
            if (dragDecided) return false;   // moved, but no binding took the drag: not a click either

            // a click, and maybe the second of a double click
            bool changed = Run(Gesture.Click(released, pressModifiers), target, button.Pixel, null);
            DateTime now = DateTime.Now;
            bool second = released.Equals(lastClickButton) && (now - lastClickTime).TotalMilliseconds <= input.DoubleClickMilliseconds
                && lastClickPixel.DistanceFrom(button.Pixel) <= input.DragThreshold;
            if (second)
            {
                changed |= Run(Gesture.DoubleClick(released, pressModifiers), target, button.Pixel, null);
                lastClickTime = DateTime.MinValue;   // a third click starts over
            }
            else
            {
                lastClickButton = released;
                lastClickPixel = button.Pixel;
                lastClickTime = now;
            }
            return changed;
        }

        // true when the rectangle was there already: only it (and the preview of a selection) changed, and is marked
        private bool ShowRectangle(Pixel pixel)
        {
            bool shown = overlay.Figure == input.Figure;
            bool forward = pixel.X >= start.X;
            FigureIntent intent = forward || drag.Intent.Reverse == null ? drag.Intent : drag.Intent.Reverse;
            RectangleStyle style;
            if (!input.RectangleStyles.TryGetValue(intent, out style)) style = RectangleStyle.Select;
            overlay.Rect = RectangleFrom(pixel, intent);
            overlay.FillColor = style.FillColor;
            overlay.LineColor = style.LineColor;
            overlay.LineWidth = style.LineWidth;
            if (overlay.Figure != input.Figure) input.Figure.Add(overlay, overlay.Placement);
            // what the rectangle would select shows while it is dragged
            bool selecting = intent == FigureIntent.SelectRegion || intent == FigureIntent.DeselectRegion;
            if (selecting && target != null && target.IsInteractive && target.IsEnabled(intent))
            {
                target.PreviewSelectRegion(overlay.Rect, intent == FigureIntent.DeselectRegion);
                target.Invalidate();
            }
            return shown;
        }

        // the rectangle from where the drag began, kept inside the axes it began in; a 2D zoom rectangle almost
        // vertical (the same x, within a few pixels) takes the whole width of the data area, and zooms Y only; almost
        // horizontal, the whole height, and zooms X only
        private PixelRect RectangleFrom(Pixel pixel, FigureIntent intent)
        {
            var r = PrimitiveExtensions.Edges(Math.Min(start.X, pixel.X), Math.Min(start.Y, pixel.Y), Math.Max(start.X, pixel.X), Math.Max(start.Y, pixel.Y));
            if (target == null) return r;
            PixelRect a = target.LastRect;
            r = PrimitiveExtensions.Edges(Math.Max(r.Left, a.Left), Math.Max(r.Top, a.Top), Math.Min(r.Right, a.Right), Math.Min(r.Bottom, a.Bottom));
            var flat = target as Axes2D;
            if (flat == null || intent != FigureIntent.ZoomToRectangle) return r;
            float tolerance = Math.Max(8, 2 * input.DragThreshold);
            bool narrow = r.Width < tolerance, low = r.Height < tolerance;
            if (narrow == low) return r;
            PixelRect d = flat.DataAreaIn(a);
            return narrow ? PrimitiveExtensions.Edges(d.Left, r.Top, d.Right, r.Bottom) : PrimitiveExtensions.Edges(r.Left, d.Top, r.Right, d.Bottom);
        }
    }
}
