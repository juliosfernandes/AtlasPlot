using System;
using System.Collections.Generic;
using AtlasPlot.Interactivity.Responses;

namespace AtlasPlot.Interactivity
{
    /// <summary>What a response did with a user action.</summary>
    public struct InputResult
    {
        /// <summary>The figure changed and must be redrawn.</summary>
        public bool NeedsRedraw;

        /// <summary>The response wants every following action until it lets go (during a drag).</summary>
        public bool IsPrimary;

        /// <summary>The action is used up: later responses in the list do not see it.</summary>
        public bool Handled;

        public static readonly InputResult None = new InputResult();
        public static readonly InputResult Redraw = new InputResult { NeedsRedraw = true };
        public static readonly InputResult Primary = new InputResult { NeedsRedraw = true, IsPrimary = true, Handled = true };
        public static readonly InputResult Done = new InputResult { NeedsRedraw = true, Handled = true };
    }

    /// <summary>
    /// A gesture: turns mouse and keyboard actions into intents (<see cref="UserInputProcessor.Perform"/>).
    /// Responses keep state between actions, such as where a drag began.
    /// </summary>
    public interface IFigureResponse
    {
        InputResult Execute(UserInputProcessor input, IUserAction action);

        /// <summary>Forgets a gesture in progress.</summary>
        void Reset(UserInputProcessor input);
    }

    /// <summary>
    /// A figure element that takes mouse input itself, such as a button: it gets the actions over it before any
    /// gesture, and every action while it holds the mouse (<see cref="InputResult.IsPrimary"/>).
    /// </summary>
    public interface IInputElement
    {
        InputResult HandleInput(UserInputProcessor input, IUserAction action);
    }

    /// <summary>
    /// Mouse and keyboard input for a whole figure: one processor per figure, which sends every action to the
    /// topmost axes under the mouse that can respond. Each action goes through five steps, and each can be changed:
    /// <list type="number">
    /// <item><b>Gesture</b>: a control passes mouse and keyboard actions to <see cref="Process"/>.</item>
    /// <item><b>Intent map</b>: the <see cref="Responses"/> turn gestures into intents (pan, zoom, rotate, ...).
    /// Replace or reorder them to change which gesture does what.</item>
    /// <item><b>Before</b>: <see cref="ActionStarting"/> can cancel the action, change its target or its intent.</item>
    /// <item><b>Default action</b>: <see cref="DefaultActions"/> does it through the target's capabilities
    /// (<see cref="IPannable"/>, <see cref="IZoomable"/>, ...). Replace an entry to change what an intent does.</item>
    /// <item><b>After</b>: <see cref="ActionCompleted"/> reports what was done.</item>
    /// </list>
    /// </summary>
    public class UserInputProcessor
    {
        private IFigureResponse primary;
        private IInputElement captured;

        public UserInputProcessor(Figure figure)
        {
            if (figure == null) throw new ArgumentNullException(nameof(figure));
            Figure = figure;
            Responses = DefaultResponses();
            DefaultActions = CreateDefaultActions();
            Figure.Layout(Width, Height);   // so pixel positions (axes.GetPixel) are known before the first event
        }

        public Figure Figure { get; private set; }

        /// <summary>Width of the figure on screen, in pixels: the control sets it (<see cref="SetSize"/>).</summary>
        public float Width { get; private set; } = 640;

        /// <summary>Height of the figure on screen, in pixels.</summary>
        public float Height { get; private set; } = 480;

        /// <summary>Tells the processor the size the figure is drawn at, so that it finds the axes under the mouse.</summary>
        public void SetSize(float width, float height)
        {
            Width = width;
            Height = height;
        }

        public bool IsEnabled { get; set; } = true;

        /// <summary>The keys held down (Ctrl, Shift, ...), updated from the keyboard actions.</summary>
        public KeyboardState Keys { get; } = new KeyboardState();

        /// <summary>The last mouse position, in figure pixels.</summary>
        public Pixel LastMousePixel { get; private set; }

        /// <summary>The intent map: gestures, tried in order. Insert yours at the front to take precedence.</summary>
        public List<IFigureResponse> Responses { get; private set; }

        /// <summary>What each intent does by default. Replace an entry to change it for this figure.</summary>
        public Dictionary<FigureIntent, Action<FigureActionEventArgs>> DefaultActions { get; private set; }

        /// <summary>Before an action: cancel it, or change its intent, target or values.</summary>
        public event EventHandler<FigureActionEventArgs> ActionStarting;

        /// <summary>After an action has been done.</summary>
        public event EventHandler<FigureActionEventArgs> ActionCompleted;

        /// <summary>
        /// The context menu intent: the control shows <see cref="ContextMenuEventArgs.Items"/> at the mouse. Add,
        /// remove or reorder items here.
        /// </summary>
        public event EventHandler<ContextMenuEventArgs> ContextMenuRequested;

        /// <summary>
        /// The AtlasPlot gestures: middle drag pans, middle click autoscales, wheel zooms, right drag rotates (3D),
        /// right click opens the context menu, left drag draws a rectangle (left to right zooms, right to left resets;
        /// with Ctrl it selects or deselects), left click selects an item (Ctrl adds), A autoscales.
        /// </summary>
        public static List<IFigureResponse> DefaultResponses()
        {
            return new List<IFigureResponse>
            {
                new MouseDragPan(StandardMouseButtons.Middle),
                new MouseClick(StandardMouseButtons.Middle, FigureIntent.AutoScale),
                new MouseWheelZoom(),
                new MouseDragRotate(StandardMouseButtons.Right),
                new MouseClick(StandardMouseButtons.Right, FigureIntent.ContextMenu),
                new MouseDragItem(StandardMouseButtons.Left) { ForbiddenKey = StandardKeys.Control },
                new MouseDragRectangle(StandardMouseButtons.Left),
                new MouseClick(StandardMouseButtons.Left, FigureIntent.SelectItem),
                new KeyPress(StandardKeys.Character('A'), FigureIntent.AutoScale),
                new KeyPress(StandardKeys.Delete, FigureIntent.Delete),
                new KeyPress(StandardKeys.Escape, FigureIntent.ClearSelection),
                new KeyViewPresets(),
                new MouseHover(),
            };
        }

        /// <summary>Back to the default gestures and default actions.</summary>
        public void RestoreDefaults()
        {
            Responses = DefaultResponses();
            DefaultActions = CreateDefaultActions();
            Reset();
        }

        /// <summary>Forgets any gesture in progress (and the keys held).</summary>
        public void Reset()
        {
            primary = null;
            captured = null;
            Keys.Reset();
            foreach (IFigureResponse r in Responses) r.Reset(this);
        }

        /// <summary>The topmost visible axes under <paramref name="pixel"/>, or null.</summary>
        public Axes AxesAt(Pixel pixel)
        {
            return Figure.AxesAt(pixel, Width, Height);
        }

        /// <summary>Step 1: a mouse or keyboard action from the control. Returns true if the figure must be redrawn.</summary>
        public bool Process(IUserAction action)
        {
            if (!IsEnabled || action == null) return false;
            Keys.Process(action);
            var mouse = action as IMouseAction;
            if (mouse != null) LastMousePixel = mouse.Pixel;
            Figure.Layout(Width, Height);   // every axes knows its rectangle before a response looks at it

            // an element that holds the mouse (a pressed button) gets everything until it lets go
            if (captured != null)
            {
                InputResult own = captured.HandleInput(this, action);
                if (!own.IsPrimary) captured = null;
                return own.NeedsRedraw;
            }

            // an element that takes input itself (a widget) gets the actions over it before any gesture
            if (primary == null && mouse != null)
            {
                var element = Figure.ElementAt(mouse.Pixel, Width, Height) as IInputElement;
                if (element != null)
                {
                    InputResult own = element.HandleInput(this, action);
                    if (own.IsPrimary) captured = element;
                    if (own.IsPrimary || own.Handled) return own.NeedsRedraw;
                }
            }

            if (primary != null)
            {
                InputResult result = primary.Execute(this, action);
                if (!result.IsPrimary) primary = null;
                return result.NeedsRedraw;
            }

            bool refresh = false;
            foreach (IFigureResponse response in Responses.ToArray())
            {
                InputResult result = response.Execute(this, action);
                refresh |= result.NeedsRedraw;
                if (result.IsPrimary)
                {
                    primary = response;
                    // the others forget the press they saw: they will not see the release
                    foreach (IFigureResponse other in Responses) if (other != response) other.Reset(this);
                    break;
                }
                if (result.Handled) break;
            }
            return refresh;
        }

        /// <summary>
        /// Steps 3 to 5 for one action: raises <see cref="ActionStarting"/>, runs the default action for the (possibly
        /// changed) intent, raises <see cref="ActionCompleted"/>. Responses call it; you can too. Returns true if the
        /// figure changed.
        /// </summary>
        public bool Perform(FigureActionEventArgs action)
        {
            // what is under the mouse, for the intents that act on an item: before the handlers, so they can see it
            HitTestPurpose purpose;
            if (action.Hit == null && action.Target != null && NeedsHit(action, out purpose))
                action.Hit = action.Target.HitTest(action.Pixel, purpose);

            EventHandler<FigureActionEventArgs> starting = ActionStarting;
            if (starting != null) starting(this, action);
            if (action.Cancel) return false;

            Action<FigureActionEventArgs> run;
            if (DefaultActions.TryGetValue(action.Intent, out run) && run != null) run(action);

            EventHandler<FigureActionEventArgs> completed = ActionCompleted;
            if (completed != null) completed(this, action);
            return action.Changed;
        }

        private Dictionary<FigureIntent, Action<FigureActionEventArgs>> CreateDefaultActions()
        {
            return new Dictionary<FigureIntent, Action<FigureActionEventArgs>>
            {
                { FigureIntent.Pan, e => Apply<IPannable>(e, a => a.Pan(e.Delta.X, e.Delta.Y)) },
                { FigureIntent.Zoom, e => Apply<IZoomable>(e, a => a.Zoom(e.Factor, e.Pixel)) },
                { FigureIntent.Rotate, e => Apply<IRotatable>(e, a => a.Rotate(e.Delta.X, e.Delta.Y)) },
                { FigureIntent.ZoomToRectangle, e => Apply<IZoomToRectangle>(e, a => a.ZoomTo(e.Rectangle)) },
                { FigureIntent.AutoScale, AutoScale },
                { FigureIntent.SelectItem, e => OnTarget(e, a => a.Select(e.Hit, e.AddToSelection)) },
                { FigureIntent.SelectRegion, e => OnTarget(e, a => a.SelectRegion(e.Rectangle, false)) },
                { FigureIntent.DeselectRegion, e => OnTarget(e, a => a.SelectRegion(e.Rectangle, true)) },
                { FigureIntent.ContextMenu, OpenContextMenu },
                { FigureIntent.Hover, Hover },
                { FigureIntent.DragItem, DragItem },
                { FigureIntent.ClearSelection, ClearAllSelections },
                { FigureIntent.SetView, e => { var axes = e.Target as Axes3D; if (axes != null) { axes.SetView(e.View); e.Changed = true; } } },
            };
        }

        // runs a capability of the target; an axes without it ignores the intent
        private void ClearAllSelections(FigureActionEventArgs e)
        {
            foreach (Axes axes in Figure.Axes) axes.ClearSelection();
            e.Changed = true;
        }

        private static bool NeedsHit(FigureActionEventArgs e, out HitTestPurpose purpose)
        {
            purpose = e.Intent.HitPurpose ?? HitTestPurpose.Any;
            if (e.Intent.HitPurpose == null) return false;
            return e.Intent != FigureIntent.DragItem || e.Phase == DragPhase.Begin;   // a drag tests where it starts
        }

        private static void DragItem(FigureActionEventArgs e)
        {
            Axes axes = e.Target;
            if (axes == null) return;
            if (e.Phase == DragPhase.Begin) e.Changed = axes.BeginDrag(e.Hit);
            else if (e.Phase == DragPhase.Move) { axes.DragTo(e.Pixel); e.Changed = true; }
            else { axes.EndDrag(); e.Changed = true; }
        }

        private static void OnTarget(FigureActionEventArgs e, Action<Axes> act)
        {
            if (e.Target == null) return;
            act(e.Target);
            e.Changed = true;
        }

        private static void Apply<T>(FigureActionEventArgs e, Action<T> act) where T : class
        {
            var capable = e.Target as T;
            if (capable == null) return;
            act(capable);
            e.Changed = true;
        }

        // the target if there is one, otherwise every axes
        private void AutoScale(FigureActionEventArgs e)
        {
            IEnumerable<Axes> targets = e.Target != null ? new[] { e.Target } : (IEnumerable<Axes>)Figure.Axes;
            foreach (Axes a in targets)
            {
                var s = a as IAutoScalable;
                if (s == null) continue;
                s.AutoScale();
                e.Changed = true;
            }
        }

        // the axes under the mouse highlights its item there; the axes the mouse just left clears its highlight
        private Axes hovered;

        private void Hover(FigureActionEventArgs e)
        {
            if (hovered != null && hovered != e.Target)
            {
                if (hovered.Hover(null)) e.Changed = true;
            }
            hovered = e.Target;
            if (e.Target != null && e.Target.Hover(e.Hit)) e.Changed = true;
        }

        private void OpenContextMenu(FigureActionEventArgs e)
        {
            var menu = new ContextMenuEventArgs(e.Pixel, e.Target) { Hit = e.Hit };
            menu.Items.Add(new FigureMenuItem("Autoscale", () => Perform(new FigureActionEventArgs(FigureIntent.AutoScale, e.Target) { Pixel = e.Pixel })));
            menu.Items.Add(new FigureMenuItem("Autoscale all axes", () => Perform(new FigureActionEventArgs(FigureIntent.AutoScale, null) { Pixel = e.Pixel })));
            EventHandler<ContextMenuEventArgs> handler = ContextMenuRequested;
            if (handler != null) handler(this, menu);
        }
    }

    /// <summary>A context menu about to open: its items, which the control shows.</summary>
    public class ContextMenuEventArgs : EventArgs
    {
        public ContextMenuEventArgs(Pixel pixel, Axes target)
        {
            Pixel = pixel;
            Target = target;
            Items = new List<FigureMenuItem>();
        }

        public Pixel Pixel { get; private set; }

        /// <summary>The axes under the mouse, or null.</summary>
        public Axes Target { get; private set; }

        /// <summary>What is under the mouse (a plottable's item or part), or null: add items for it.</summary>
        public HitTestResult Hit { get; set; }

        /// <summary>The menu items; add yours, remove or reorder the built-in ones.</summary>
        public List<FigureMenuItem> Items { get; private set; }
    }

    /// <summary>One item of a figure's context menu.</summary>
    public class FigureMenuItem
    {
        public FigureMenuItem(string text, Action onClick)
        {
            Text = text;
            OnClick = onClick;
        }

        public string Text { get; set; }
        public Action OnClick { get; set; }
        public bool IsEnabled { get; set; } = true;
    }
}
