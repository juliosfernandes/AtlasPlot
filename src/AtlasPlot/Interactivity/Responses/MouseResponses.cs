using System;
using AtlasPlot.Overlays;

namespace AtlasPlot.Interactivity.Responses
{
    /// <summary>Base of the drag gestures: a button pressed over an axes, moved past a few pixels, released.</summary>
    public abstract class MouseDragBase : IFigureResponse
    {
        /// <summary>Movement, in pixels, below which a press and release count as a click, not a drag.</summary>
        public const float DragThreshold = 4;

        private bool pressed, dragging;

        protected MouseDragBase(MouseButton button)
        {
            Button = button;
        }

        public MouseButton Button { get; set; }

        /// <summary>A key that must be held for this gesture (null: none), such as Ctrl for region selection.</summary>
        public Key RequiredKey { get; set; }

        /// <summary>A key that must not be held (null: none), so that the same button can do something else with it.</summary>
        public Key ForbiddenKey { get; set; }

        /// <summary>Where the drag began, in figure pixels.</summary>
        protected Pixel Start { get; private set; }

        /// <summary>The previous mouse position during the drag.</summary>
        protected Pixel Previous { get; private set; }

        /// <summary>The axes under the mouse when the drag began.</summary>
        protected Axes Target { get; private set; }

        public InputResult Execute(UserInputProcessor input, IUserAction action)
        {
            var button = action as IMouseButtonAction;
            if (button != null && button.Button == Button)
            {
                if (button.IsPressed)
                {
                    if (!KeysMatch(input)) return InputResult.None;
                    pressed = true;
                    dragging = false;
                    Start = Previous = button.Pixel;
                    Target = input.AxesAt(button.Pixel);
                    return InputResult.None;
                }
                if (!pressed) return InputResult.None;
                pressed = false;
                if (!dragging) return InputResult.None;
                dragging = false;
                bool changed = OnDragEnd(input, button.Pixel);
                return new InputResult { NeedsRedraw = true, Handled = true, IsPrimary = false };
            }

            var move = action as IMouseAction;
            if (move != null && pressed && action is UserActions.MouseMove)
            {
                if (!dragging)
                {
                    if (Math.Abs(move.Pixel.X - Start.X) < DragThreshold && Math.Abs(move.Pixel.Y - Start.Y) < DragThreshold)
                        return InputResult.None;
                    dragging = true;
                }
                OnDrag(input, move.Pixel);
                Previous = move.Pixel;
                return InputResult.Primary;
            }
            return InputResult.None;
        }

        private bool KeysMatch(UserInputProcessor input)
        {
            if (RequiredKey != null && !input.Keys.IsPressed(RequiredKey)) return false;
            if (ForbiddenKey != null && input.Keys.IsPressed(ForbiddenKey)) return false;
            return true;
        }

        public virtual void Reset(UserInputProcessor input)
        {
            pressed = dragging = false;
        }

        /// <summary>The mouse moved during the drag.</summary>
        protected abstract void OnDrag(UserInputProcessor input, Pixel pixel);

        /// <summary>The button was released after a drag. Returns true if the figure changed.</summary>
        protected virtual bool OnDragEnd(UserInputProcessor input, Pixel pixel) { return true; }
    }

    /// <summary>Drag to pan the axes under the mouse (default: middle button).</summary>
    public class MouseDragPan : MouseDragBase
    {
        public MouseDragPan(MouseButton button) : base(button) { }

        protected override void OnDrag(UserInputProcessor input, Pixel pixel)
        {
            input.Perform(new FigureActionEventArgs(FigureIntent.Pan, Target)
            {
                Pixel = pixel,
                Delta = new Pixel(pixel.X - Previous.X, pixel.Y - Previous.Y),
            });
        }
    }

    /// <summary>
    /// Drag a plottable or one of its items (default: left button, without Ctrl). When the drag does not start on
    /// something draggable it lets the action go on, so the same button still draws the zoom rectangle.
    /// </summary>
    public class MouseDragItem : IFigureResponse
    {
        private bool pressed, dragging;
        private Pixel start;
        private Axes target;

        public MouseDragItem(MouseButton button)
        {
            Button = button;
        }

        public MouseButton Button { get; set; }

        /// <summary>A key that must be held (default: none).</summary>
        public Key RequiredKey { get; set; }

        /// <summary>A key that must not be held (default for the left button: Ctrl, which selects instead).</summary>
        public Key ForbiddenKey { get; set; }

        public InputResult Execute(UserInputProcessor input, IUserAction action)
        {
            var button = action as IMouseButtonAction;
            if (button != null && button.Button == Button)
            {
                if (button.IsPressed)
                {
                    pressed = (RequiredKey == null || input.Keys.IsPressed(RequiredKey))
                        && (ForbiddenKey == null || !input.Keys.IsPressed(ForbiddenKey));
                    dragging = false;
                    start = button.Pixel;
                    target = input.AxesAt(button.Pixel);
                    return InputResult.None;
                }
                if (!dragging) { pressed = false; return InputResult.None; }
                pressed = dragging = false;
                input.Perform(Args(DragPhase.End, button.Pixel));
                return InputResult.Done;
            }

            if (pressed && action is UserActions.MouseMove)
            {
                Pixel p = ((IMouseAction)action).Pixel;
                if (!dragging)
                {
                    if (Math.Abs(p.X - start.X) < MouseDragBase.DragThreshold && Math.Abs(p.Y - start.Y) < MouseDragBase.DragThreshold)
                        return InputResult.None;
                    pressed = false;   // decided once per press: drag an item, or leave it to the next gesture
                    if (target == null || !input.Perform(Args(DragPhase.Begin, start))) return InputResult.None;
                    pressed = dragging = true;
                }
                input.Perform(Args(DragPhase.Move, p));
                return InputResult.Primary;
            }
            return InputResult.None;
        }

        private FigureActionEventArgs Args(DragPhase phase, Pixel pixel)
        {
            return new FigureActionEventArgs(FigureIntent.DragItem, target) { Phase = phase, Pixel = pixel, Start = start };
        }

        public void Reset(UserInputProcessor input)
        {
            pressed = dragging = false;
        }
    }

    /// <summary>Drag to rotate the 3D axes under the mouse (default: right button).</summary>
    public class MouseDragRotate : MouseDragBase
    {
        public MouseDragRotate(MouseButton button) : base(button) { }

        /// <summary>Degrees of rotation per pixel of mouse movement.</summary>
        public float DegreesPerPixel { get; set; } = 0.4f;

        protected override void OnDrag(UserInputProcessor input, Pixel pixel)
        {
            input.Perform(new FigureActionEventArgs(FigureIntent.Rotate, Target)
            {
                Pixel = pixel,
                Delta = new Pixel(-(pixel.X - Previous.X) * DegreesPerPixel, (pixel.Y - Previous.Y) * DegreesPerPixel),
            });
        }
    }

    /// <summary>
    /// Drag a rectangle (default: left button), drawn while dragging and cleared on release. Left to right zooms to it,
    /// right to left resets the view; with <see cref="SelectionKey"/> held (Ctrl) left to right selects what is inside
    /// and right to left deselects it. The look of each kind is set by its <see cref="RectangleStyle"/>.
    /// </summary>
    public class MouseDragRectangle : MouseDragBase
    {
        private readonly RectangleOverlay overlay = new RectangleOverlay();
        private bool selecting;

        public MouseDragRectangle(MouseButton button) : base(button) { }

        /// <summary>The key that turns the rectangle into a selection (default: Ctrl).</summary>
        public Key SelectionKey { get; set; } = StandardKeys.Control;

        public RectangleStyle ZoomStyle { get; set; } = RectangleStyle.Zoom;
        public RectangleStyle ResetStyle { get; set; } = RectangleStyle.Reset;
        public RectangleStyle SelectStyle { get; set; } = RectangleStyle.Select;
        public RectangleStyle DeselectStyle { get; set; } = RectangleStyle.Deselect;

        protected override void OnDrag(UserInputProcessor input, Pixel pixel)
        {
            selecting = SelectionKey != null && input.Keys.IsPressed(SelectionKey);
            bool forward = pixel.X >= Start.X;
            RectangleStyle style = selecting ? (forward ? SelectStyle : DeselectStyle) : (forward ? ZoomStyle : ResetStyle);
            overlay.Rect = Clip(RectangleBetween(Start, pixel));
            overlay.FillColor = style.FillColor;
            overlay.LineColor = style.LineColor;
            overlay.LineWidth = style.LineWidth;
            if (overlay.Figure != input.Figure) input.Figure.Add(overlay, overlay.Placement);
        }

        protected override bool OnDragEnd(UserInputProcessor input, Pixel pixel)
        {
            input.Figure.Remove(overlay);
            bool forward = pixel.X >= Start.X;
            FigureIntent intent = selecting
                ? (forward ? FigureIntent.SelectRegion : FigureIntent.DeselectRegion)
                : (forward ? FigureIntent.ZoomToRectangle : FigureIntent.AutoScale);
            return input.Perform(new FigureActionEventArgs(intent, Target)
            {
                Pixel = pixel,
                Rectangle = Clip(RectangleBetween(Start, pixel)),
            });
        }

        public override void Reset(UserInputProcessor input)
        {
            base.Reset(input);
            input.Figure.Remove(overlay);
        }

        private static PixelRect RectangleBetween(Pixel a, Pixel b)
        {
            return new PixelRect(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Max(a.X, b.X), Math.Max(a.Y, b.Y));
        }

        // the rectangle stays inside the axes it began in
        private PixelRect Clip(PixelRect r)
        {
            if (Target == null) return r;
            PixelRect a = Target.LastRect;
            return new PixelRect(Math.Max(r.Left, a.Left), Math.Max(r.Top, a.Top), Math.Min(r.Right, a.Right), Math.Min(r.Bottom, a.Bottom));
        }
    }

    /// <summary>A click (press and release without moving) that performs an intent at the mouse, with no modifier needed.</summary>
    public class MouseClick : IFigureResponse
    {
        private bool pressed;
        private Pixel start;
        private Axes target;

        public MouseClick(MouseButton button, FigureIntent intent)
        {
            Button = button;
            Intent = intent;
        }

        public MouseButton Button { get; set; }
        public FigureIntent Intent { get; set; }

        /// <summary>The key that, held during the click, sets <see cref="FigureActionEventArgs.AddToSelection"/> (default: Ctrl).</summary>
        public Key AddKey { get; set; } = StandardKeys.Control;

        public InputResult Execute(UserInputProcessor input, IUserAction action)
        {
            var button = action as IMouseButtonAction;
            if (button == null || button.Button != Button) return InputResult.None;
            if (button.IsPressed)
            {
                pressed = true;
                start = button.Pixel;
                target = input.AxesAt(button.Pixel);
                return InputResult.None;
            }
            if (!pressed) return InputResult.None;
            pressed = false;
            if (Math.Abs(button.Pixel.X - start.X) >= MouseDragBase.DragThreshold || Math.Abs(button.Pixel.Y - start.Y) >= MouseDragBase.DragThreshold)
                return InputResult.None;
            var args = new FigureActionEventArgs(Intent, target)
            {
                Pixel = button.Pixel,
                AddToSelection = AddKey != null && input.Keys.IsPressed(AddKey),
            };
            bool changed = input.Perform(args);
            // a click that changed nothing goes on to the next response, so an application's click intent placed first
            // only takes the clicks it uses; a cancelled click is used up: nothing after it sees it
            return new InputResult { NeedsRedraw = changed, Handled = changed || args.Cancel };
        }

        public void Reset(UserInputProcessor input) { pressed = false; }
    }

    /// <summary>The wheel zooms the axes under the mouse, keeping the point under the cursor fixed.</summary>
    public class MouseWheelZoom : IFigureResponse
    {
        /// <summary>Zoom factor per wheel notch.</summary>
        public double ZoomFactor { get; set; } = 1.15;

        public InputResult Execute(UserInputProcessor input, IUserAction action)
        {
            bool up = action is UserActions.MouseWheelUp, down = action is UserActions.MouseWheelDown;
            if (!up && !down) return InputResult.None;
            Pixel pixel = ((IMouseAction)action).Pixel;
            bool changed = input.Perform(new FigureActionEventArgs(FigureIntent.Zoom, input.AxesAt(pixel))
            {
                Pixel = pixel,
                Factor = up ? ZoomFactor : 1 / ZoomFactor,
            });
            return new InputResult { NeedsRedraw = changed, Handled = true };
        }

        public void Reset(UserInputProcessor input) { }
    }

    /// <summary>Moving the mouse with no button held highlights the item under it (the Hover intent).</summary>
    public class MouseHover : IFigureResponse
    {
        public InputResult Execute(UserInputProcessor input, IUserAction action)
        {
            var move = action as UserActions.MouseMove;
            if (move == null) return InputResult.None;
            bool changed = input.Perform(new FigureActionEventArgs(FigureIntent.Hover, input.AxesAt(move.Pixel)) { Pixel = move.Pixel });
            return new InputResult { NeedsRedraw = changed };
        }

        public void Reset(UserInputProcessor input) { }
    }

    /// <summary>A key press that performs an intent on the axes under the mouse (or on every axes if none).</summary>
    public class KeyPress : IFigureResponse
    {
        public KeyPress(Key key, FigureIntent intent)
        {
            Key = key;
            Intent = intent;
        }

        public Key Key { get; set; }
        public FigureIntent Intent { get; set; }

        public InputResult Execute(UserInputProcessor input, IUserAction action)
        {
            var key = action as UserActions.KeyDown;
            if (key == null || !Key.Equals(key.Key)) return InputResult.None;
            bool changed = input.Perform(new FigureActionEventArgs(Intent, input.AxesAt(input.LastMousePixel)) { Pixel = input.LastMousePixel });
            return new InputResult { NeedsRedraw = changed, Handled = true };
        }

        public void Reset(UserInputProcessor input) { }
    }

    /// <summary>Keys that show a 3D axes from a preset direction (the <see cref="FigureIntent.SetView"/> intent).</summary>
    public class KeyViewPresets : IFigureResponse
    {
        /// <summary>The key for each direction (default: 0 isometric, 1 XY, 2 XZ, 3 YZ).</summary>
        public System.Collections.Generic.Dictionary<Key, ViewPreset> Keys { get; } = new System.Collections.Generic.Dictionary<Key, ViewPreset>
        {
            { StandardKeys.Character('0'), ViewPreset.Isometric },
            { StandardKeys.Character('1'), ViewPreset.XY },
            { StandardKeys.Character('2'), ViewPreset.XZ },
            { StandardKeys.Character('3'), ViewPreset.YZ },
        };

        public InputResult Execute(UserInputProcessor input, IUserAction action)
        {
            var key = action as UserActions.KeyDown;
            ViewPreset view;
            if (key == null || !Keys.TryGetValue(key.Key, out view)) return InputResult.None;
            var args = new FigureActionEventArgs(FigureIntent.SetView, input.AxesAt(input.LastMousePixel)) { Pixel = input.LastMousePixel, View = view };
            bool changed = input.Perform(args);
            return new InputResult { NeedsRedraw = changed, Handled = changed || args.Cancel };
        }

        public void Reset(UserInputProcessor input) { }
    }
}
