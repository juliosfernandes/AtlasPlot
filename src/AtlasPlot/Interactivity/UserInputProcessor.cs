using System;
using System.Collections.Generic;
using AtlasPlot.Overlays;
using Pixel = ScottPlot.Pixel;

namespace AtlasPlot.Interactivity
{
    /// <summary>What a response did with a user action.</summary>
    public struct InputResult
    {
        /// <summary>The figure changed and must be redrawn.</summary>
        public readonly bool NeedsRedraw;

        /// <summary>The response wants every following action until it lets go (during a drag).</summary>
        public readonly bool IsPrimary;

        /// <summary>The action is used up: later responses in the list do not see it.</summary>
        public readonly bool Handled;

        private InputResult(bool needsRedraw, bool isPrimary, bool handled)
        {
            NeedsRedraw = needsRedraw;
            IsPrimary = isPrimary;
            Handled = handled;
        }

        /// <summary>Nothing to do: the next response gets the action.</summary>
        public static readonly InputResult None = new InputResult(false, false, false);
        /// <summary>The figure changed; the next response still gets the action.</summary>
        public static readonly InputResult Redraw = new InputResult(true, false, false);
        /// <summary>The action is used up, the figure did not change.</summary>
        public static readonly InputResult Consumed = new InputResult(false, false, true);
        /// <summary>The response holds the mouse: it gets every action until it returns something else.</summary>
        public static readonly InputResult Primary = new InputResult(true, true, true);
        /// <summary>
        /// The response holds the mouse, and the figure did not change (or only the element itself, which said so with
        /// <see cref="FigureElement.Invalidate"/>).
        /// </summary>
        public static readonly InputResult Held = new InputResult(false, true, true);
        /// <summary>The figure changed and the action is used up.</summary>
        public static readonly InputResult Done = new InputResult(true, false, true);
    }

    /// <summary>
    /// A gesture of your own that <see cref="InputBindings"/> cannot express: it sees mouse and keyboard actions
    /// before the bindings and turns them into intents (<see cref="UserInputProcessor.Perform"/>) or acts directly.
    /// Responses keep state between actions, such as where a drag began.
    /// </summary>
    public interface IFigureResponse
    {
        /// <summary>Handles <paramref name="action"/>: performs intents with <paramref name="input"/>, or acts directly.</summary>
        InputResult Execute(UserInputProcessor input, IUserAction action);

        /// <summary>Forgets a gesture in progress.</summary>
        void Reset(UserInputProcessor input);
    }

    /// <summary>
    /// A figure element that takes input itself, such as a button or a player bar: it gets the mouse actions over it
    /// and the keys pressed while the mouse is over it, before any gesture, and every action while it holds the mouse
    /// (<see cref="InputResult.IsPrimary"/>). <see cref="UserActions.MouseLeave"/> reaches every such element. An
    /// action it neither handles nor holds goes on to the elements below and then to the gestures.
    /// </summary>
    public interface IInputElement
    {
        /// <summary>Handles <paramref name="action"/>, which happened over the element or while it holds the mouse.</summary>
        InputResult Execute(UserInputProcessor input, IUserAction action);
    }

    /// <summary>
    /// An element that sees every action of the figure before it is routed, wherever the pointer is (a panel that
    /// closes when the mouse leaves it). It only watches: the action goes on as usual.
    /// </summary>
    internal interface IPointerWatcher
    {
        /// <summary>Looks at <paramref name="action"/>; returns true if the figure must be redrawn.</summary>
        bool Watch(UserInputProcessor input, IUserAction action);
    }

    /// <summary>
    /// An element that may take an action before it is routed, wherever the pointer is (a ribbon's shortcuts and key
    /// tips). It is asked after the watchers, and not while an element has the keyboard focus.
    /// </summary>
    internal interface IActionFilter
    {
        /// <summary>Takes <paramref name="action"/> or not; a handled result stops it there.</summary>
        InputResult Filter(UserInputProcessor input, IUserAction action);
    }

    /// <summary>
    /// Mouse and keyboard input for a whole figure: one processor per figure. Each action goes through these steps,
    /// and each can be changed:
    /// <list type="number">
    /// <item><b>Gesture</b>: a control passes mouse and keyboard actions to <see cref="Process"/>.</item>
    /// <item><b>Bindings</b>: <see cref="Bindings"/> says which gesture (click, drag, wheel, key, with or without
    /// Ctrl, Shift, Alt) performs which intent. Rebind gestures, or bind your own intents. Gestures the table
    /// cannot express go in <see cref="Responses"/>, which see every action first.</item>
    /// <item><b>Before</b>: <see cref="ActionStarting"/> can cancel the action, change its target, its intent or its values.</item>
    /// <item><b>Action</b>: <see cref="DefaultActions"/> does it (pan, zoom, select...). <see cref="SetDefaultAction"/> changes
    /// what an intent does, or add one for your own intent.</item>
    /// <item><b>After</b>: <see cref="ActionCompleted"/> reports what was done.</item>
    /// </list>
    /// </summary>
    public class UserInputProcessor
    {
        private readonly GestureEngine gestures;
        private readonly ItemClicks clicks = new ItemClicks();
        private IHoverable pointerOver;
        private IFigureResponse primary;
        private IInputElement captured;

        /// <summary>The processor of <paramref name="figure"/>, with the default bindings and actions.</summary>
        internal UserInputProcessor(Figure figure)
        {
            if (figure == null) throw new ArgumentNullException(nameof(figure));
            Figure = figure;
            Bindings = new InputBindings();
            Responses = new List<IFigureResponse>();
            defaultActions = CreateDefaultActions();
            rectangleStyles = CreateRectangleStyles();
            gestures = new GestureEngine(this);
            Figure.Layout(Width, Height);   // so pixel positions (axes.GetPixel) are known before the first event
        }

        /// <summary>
        /// True while an element (a widget, a player bar) or a response holds the mouse: it took the last press and gets
        /// every action until the release. A touch control uses it to give a drag to what took the press.
        /// </summary>
        public bool IsHeld { get { return captured != null || primary != null; } }

        /// <summary>The figure this processor works on.</summary>
        public Figure Figure { get; private set; }

        /// <summary>Width of the figure on screen, in pixels: the control sets it (<see cref="SetSize"/>).</summary>
        internal float Width { get; private set; } = 640;

        /// <summary>Height of the figure on screen, in pixels.</summary>
        internal float Height { get; private set; } = 480;

        /// <summary>Tells the processor the size the figure is drawn at, so that it finds the axes under the mouse.</summary>
        internal void SetSize(float width, float height)
        {
            Width = width;
            Height = height;
        }

        /// <summary>False to ignore every action (the figure does not react to the mouse or keyboard).</summary>
        public bool IsEnabled { get; set; } = true;

        /// <summary>The keys held down (Ctrl, Shift, ...), updated from the keyboard actions.</summary>
        public KeyboardState Keys { get; } = new KeyboardState();

        /// <summary>The last mouse position, in figure pixels.</summary>
        public Pixel LastMousePixel { get; private set; }

        /// <summary>
        /// The mouse cursor the figure asks for (the shapes set it over their handles); the controls show it. Set it
        /// while handling an action; <see cref="FigureCursor.Default"/> lets the control show its usual arrow.
        /// </summary>
        public FigureCursor Cursor { get; set; }

        /// <summary>Which gesture performs which intent. Starts with the AtlasPlot defaults.</summary>
        public InputBindings Bindings { get; private set; }

        /// <summary>
        /// Gestures of your own, tried in order before <see cref="Bindings"/> (empty by default). A response that
        /// handles an action, or holds the mouse during a drag, keeps it from the bindings.
        /// </summary>
        public List<IFigureResponse> Responses { get; private set; }

        /// <summary>The look of the rectangle drawn for each rectangle intent (others use <see cref="RectangleStyle.Select"/>); <see cref="SetRectangleStyle"/> changes one.</summary>
        public IReadOnlyDictionary<FigureIntent, RectangleStyle> RectangleStyles { get { return rectangleStyles; } }

        private Dictionary<FigureIntent, RectangleStyle> rectangleStyles;

        /// <summary>Sets the rectangle drawn while the gesture of <paramref name="intent"/> is dragged (null: the default select style).</summary>
        public void SetRectangleStyle(FigureIntent intent, RectangleStyle style)
        {
            if (intent == null) throw new ArgumentNullException("intent");
            if (style == null) rectangleStyles.Remove(intent);
            else rectangleStyles[intent] = style;
        }

        /// <summary>Zoom factor of one wheel notch (default 1.15).</summary>
        public double WheelZoomFactor { get; set; } = 1.15;

        /// <summary>Degrees a 3D view turns per pixel of mouse movement (default 0.4).</summary>
        public double RotationDegreesPerPixel { get; set; } = 0.4;

        /// <summary>Pixels the mouse must move, button held, before a press becomes a drag (default 4).</summary>
        public float DragThreshold { get; set; } = 4;

        /// <summary>Longest time between the two clicks of a double click (default 400 ms).</summary>
        public double DoubleClickMilliseconds { get; set; } = 400;

        /// <summary>What each intent does by default, for this figure; <see cref="SetDefaultAction"/> changes an entry.</summary>
        public IReadOnlyDictionary<FigureIntent, Action<FigureActionEventArgs>> DefaultActions { get { return defaultActions; } }

        private Dictionary<FigureIntent, Action<FigureActionEventArgs>> defaultActions;

        /// <summary>
        /// Sets what <paramref name="intent"/> does when no response handled it (null: nothing). Read the current one
        /// from <see cref="DefaultActions"/> to wrap it.
        /// </summary>
        public void SetDefaultAction(FigureIntent intent, Action<FigureActionEventArgs> action)
        {
            if (intent == null) throw new ArgumentNullException("intent");
            if (action == null) defaultActions.Remove(intent);
            else defaultActions[intent] = action;
        }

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
        /// True (the default): the context menu is drawn in the figure (<see cref="Widgets.PopupMenu"/>, with
        /// <see cref="ContextMenuStyle"/>), the same in every control. False: the control shows its own native menu.
        /// </summary>
        public bool DrawsContextMenus { get; set; } = true;

        /// <summary>The look of the drawn context menu (<see cref="Widgets.MenuStyle.Light"/> by default).</summary>
        public Widgets.MenuStyle ContextMenuStyle
        {
            get { return contextMenuStyle; }
            set { contextMenuStyle = value; contextMenuByHand = true; }
        }

        private Widgets.MenuStyle contextMenuStyle = Widgets.MenuStyle.Light();
        private bool contextMenuByHand;

        internal void ApplyTheme(Theme theme, bool force)
        {
            if (force) contextMenuByHand = false;
            if (!contextMenuByHand) contextMenuStyle = theme.ContextMenu();
        }

        private readonly List<Action> menuActions = new List<Action>();

        /// <summary>Set by a control: the chosen items of drawn menus run after the action is processed, outside its lock (a file dialog may open).</summary>
        internal bool DefersMenuActions { get; set; }

        /// <summary>Runs what a drawn menu item does: now, or after the action when a control asked for it.</summary>
        internal void RunMenuAction(Action action)
        {
            if (action == null) return;
            if (DefersMenuActions) menuActions.Add(action);
            else action();
        }

        /// <summary>The menu actions waiting to run (and forgets them).</summary>
        internal Action[] TakeMenuActions()
        {
            Action[] result = menuActions.ToArray();
            menuActions.Clear();
            return result;
        }

        /// <summary>Back to the default bindings, actions and rectangle styles; your responses are removed.</summary>
        public void RestoreDefaults()
        {
            Bindings.RestoreDefaults();
            Responses.Clear();
            defaultActions = CreateDefaultActions();
            rectangleStyles = CreateRectangleStyles();
            Reset();
        }

        /// <summary>Forgets any gesture in progress (and the keys held).</summary>
        public void Reset()
        {
            if (primary == clicks) clicks.Reset(this);
            primary = null;
            captured = null;
            Keys.Reset();
            foreach (IFigureResponse r in Responses) r.Reset(this);
            gestures.Reset();
        }

        /// <summary>The topmost visible axes under <paramref name="pixel"/>, or null.</summary>
        public Axes AxesAt(Pixel pixel)
        {
            return Figure.AxesAt(pixel);
        }

        /// <summary>Step 1: a mouse or keyboard action from the control. Returns true if the figure must be redrawn.</summary>
        public bool Process(IUserAction action)
        {
            if (!IsEnabled || action == null) return false;
            // elements that watch the pointer everywhere (a panel that closes when the mouse leaves it) see it first
            bool watched = false;
            var watchers = new List<IPointerWatcher>();
            foreach (FigureElement e in Figure.Elements) { var w = e as IPointerWatcher; if (w != null) watchers.Add(w); }
            if (watchers.Count > 0)
            {
                Figure.Layout(Width, Height);
                foreach (IPointerWatcher w in watchers) watched |= w.Watch(this, action);
            }
            // with an element holding the keyboard (a text field being edited), the keys go to it, not to the filters
            bool isKey = action is IKeyboardAction || action is UserActions.TextInput;
            if (isKey) CheckFocus();
            var focused = KeyboardFocus as FigureElement;
            bool typing = isKey && KeyboardFocus != null && (focused == null || focused.TakesAllKeys);
            bool modal = isKey && ModalDialog != null;   // no shortcut of the figure runs under a dialog
            // a focused control (a slider) gets a plain key before the shortcuts, which come first with Ctrl or Alt
            var down = action as UserActions.KeyDown;
            bool menuOpen = isKey && OpenMenu != null;
            if (down != null && !menuOpen && MoveFocusWith(down)) { Keys.Process(action); return true; }
            if (down != null && focused != null && !typing && !menuOpen && (Keys.Modifiers & (Modifiers.Control | Modifiers.Alt)) == 0)
            {
                InputResult own = SendToFocused(down);
                if (own.Handled) { Keys.Process(action); return own.NeedsRedraw | watched; }
            }
            if (!typing && !modal)
                foreach (FigureElement e in new List<FigureElement>(Figure.Elements))
                {
                    var filter = e as IActionFilter;
                    if (filter == null || !e.IsVisible) continue;
                    InputResult own = filter.Filter(this, action);
                    if (own.Handled) { Keys.Process(action); return own.NeedsRedraw | watched; }
                }
            return ProcessAction(action) | watched;
        }

        /// <summary>
        /// The element that gets the keys and the typed text first, wherever the mouse is (a text box being edited),
        /// or null. An element sets it on itself when clicked and clears it when done.
        /// </summary>
        public IInputElement KeyboardFocus
        {
            get { return keyboardFocus; }
            set
            {
                if (value == keyboardFocus) return;
                var before = keyboardFocus as FigureElement;
                var now = value as FigureElement;
                keyboardFocus = value;
                if (before != null) before.RaiseLostFocus();
                if (now != null && keyboardFocus == value) now.RaiseGotFocus();
                Figure.Invalidate();
            }
        }

        private IInputElement keyboardFocus;

        #region Keyboard focus

        /// <summary>
        /// True while the focused control shows a ring around it: when the keyboard moved the focus there. A click hides
        /// it, as the mouse already shows where the user is.
        /// </summary>
        public bool ShowsFocusRing { get; set; }

        /// <summary>
        /// True (the default): after the last control, Tab goes back to the first. False: it lets the focus go, so that the
        /// page around a view (a browser's) gets it next.
        /// </summary>
        public bool WrapsFocus { get; set; } = true;

        /// <summary>The clipboard the text controls copy to and paste from: the control sets the system's.</summary>
        public IFigureClipboard Clipboard
        {
            get { return clipboard; }
            set { clipboard = value ?? new MemoryClipboard(); }
        }

        private IFigureClipboard clipboard = new MemoryClipboard();

        private struct FocusStop
        {
            public FigureElement Element;
            public int Part;
        }

        /// <summary>Moves the keyboard focus to the next control, or the previous one, as Tab and Shift+Tab do. Returns false when there is none.</summary>
        public bool MoveFocus(bool forward = true)
        {
            Figure.Layout(Width, Height);
            CheckFocus();
            List<FocusStop> stops = FocusStops();
            if (stops.Count == 0) return false;
            int at = IndexOfFocus(stops);
            int next = at < 0 ? (forward ? 0 : stops.Count - 1) : at + (forward ? 1 : -1);
            if (next < 0 || next >= stops.Count)
            {
                if (!WrapsFocus && ModalDialog == null) { KeyboardFocus = null; return false; }
                next = (next + stops.Count) % stops.Count;
            }
            FocusStop stop = stops[next];
            ShowsFocusRing = true;
            stop.Element.FocusPart = stop.Part;
            KeyboardFocus = (IInputElement)stop.Element;
            BringIntoView(stop.Element);
            Figure.Invalidate();
            return true;
        }

        /// <summary>True if <see cref="MoveFocus"/> has a control to go to (a browser asks before it takes Tab from the page).</summary>
        internal bool HasNextFocus(bool forward)
        {
            List<FocusStop> stops = FocusStops();
            if (stops.Count == 0) return false;
            if (WrapsFocus || ModalDialog != null) return true;
            int at = IndexOfFocus(stops);
            return at < 0 || (forward ? at < stops.Count - 1 : at > 0);
        }

        // where the focus is among the stops: the element, or the control that opened it (a grid's cell editor)
        private int IndexOfFocus(List<FocusStop> stops)
        {
            for (var e = keyboardFocus as FigureElement; e != null; e = e.Opener)
            {
                FigureElement element = e;
                int at = stops.FindIndex(s => s.Element == element && s.Part == element.FocusPart);
                if (at >= 0) return at;
                if (e.Opener == e) break;
            }
            return -1;
        }

        private Widgets.Dialog ModalDialog
        {
            get
            {
                Widgets.Dialog top = null;
                foreach (FigureElement e in Figure.Elements)
                {
                    var d = e as Widgets.Dialog;
                    if (d != null && d.IsVisible && (top == null || d.ZOrder >= top.ZOrder)) top = d;
                }
                return top;
            }
        }

        private Widgets.PopupMenu OpenMenu
        {
            get
            {
                Widgets.PopupMenu menu = null;
                foreach (FigureElement e in Figure.Elements) menu = e as Widgets.PopupMenu ?? menu;
                return menu;
            }
        }

        // the controls Tab goes through: shown, enabled, container by container; only those of an open dialog
        private List<FocusStop> FocusStops()
        {
            var shown = new HashSet<FigureElement>();
            foreach (ElementLayout l in Figure.LastLayout) shown.Add(l.Element);
            var stops = new List<FocusStop>();
            Widgets.Dialog dialog = ModalDialog;
            if (dialog != null) AddStops(dialog, shown, stops);
            else
            {
                var top = new List<FigureElement>();
                foreach (FigureElement e in Figure.Elements) if (!(e.Placement is ContainerSlot)) top.Add(e);
                AddStops(top, shown, stops);
            }
            return stops;
        }

        private static void AddStops(IEnumerable<FigureElement> siblings, HashSet<FigureElement> shown, List<FocusStop> stops)
        {
            foreach (FigureElement e in System.Linq.Enumerable.OrderBy(siblings, s => s.TabIndex)) AddStops(e, shown, stops);
        }

        private static void AddStops(FigureElement e, HashSet<FigureElement> shown, List<FocusStop> stops)
        {
            if (!shown.Contains(e)) return;
            var container = e as ContainerElement;
            bool after = container is Widgets.Dialog;   // a dialog's buttons come after what is in it
            if (container != null && after) AddStops(container.Children, shown, stops);
            if (e.IsFocusable && e.CanTakeFocus && e.TabIndex >= 0 && e is IInputElement)
                for (int part = 0; part < e.FocusParts; part++) stops.Add(new FocusStop { Element = e, Part = part });
            if (container != null && !after) AddStops(container.Children, shown, stops);
        }

        private void BringIntoView(FigureElement element)
        {
            for (var slot = element.Placement as ContainerSlot; slot != null; slot = slot.Container.Placement as ContainerSlot)
            {
                Figure.Layout(Width, Height);
                var stack = slot.Container as Widgets.StackContainer;
                if (stack != null) stack.BringIntoView(element.LastRect);
            }
            Figure.Layout(Width, Height);
        }

        // Tab and Shift+Tab, unless the element that has the keyboard uses them
        private bool MoveFocusWith(UserActions.KeyDown key)
        {
            if (key.Key.Name != "Tab" || (Keys.Modifiers & (Modifiers.Control | Modifiers.Alt)) != 0) return false;
            var focused = keyboardFocus as FigureElement;
            if (keyboardFocus != null && (focused == null || focused.TakesTab)) return false;
            return MoveFocus((Keys.Modifiers & Modifiers.Shift) == 0);
        }

        // an element that left the figure, was hidden or disabled has the focus no more; an open dialog keeps it
        private void CheckFocus()
        {
            var element = keyboardFocus as FigureElement;
            if (element != null && (element.Figure != Figure || !element.IsVisible || !element.CanTakeFocus)) KeyboardFocus = null;
            if (keyboardFocus != null) return;
            Widgets.Dialog dialog = ModalDialog;
            if (dialog == null) return;
            dialog.FocusPart = -1;
            KeyboardFocus = dialog;
        }

        // a key for the focused control, then for the containers it is in (Enter for a dialog's default button)
        private InputResult SendToFocused(UserActions.KeyDown key)
        {
            InputResult own = keyboardFocus.Execute(this, key);
            if (own.Handled) { if (!key.Key.IsModifier) ShowsFocusRing = true; return own; }
            var element = keyboardFocus as FigureElement;
            for (var slot = element == null ? null : element.Placement as ContainerSlot; slot != null; slot = slot.Container.Placement as ContainerSlot)
            {
                var dialog = slot.Container as Widgets.Dialog;
                if (dialog != null) return ((IInputElement)dialog).Execute(this, key);
            }
            return InputResult.None;
        }

        // a press gives the focus to the control under it; on an axes, a panel or nothing, the focused control loses it
        private void FocusWithMouse(IUserAction action)
        {
            var button = action as IMouseButtonAction;
            if (button == null || !button.IsPressed) return;
            ShowsFocusRing = false;
            if (!button.Button.Equals(MouseButton.Left)) return;
            var focused = keyboardFocus as FigureElement;
            FigureElement hit = null;
            foreach (FigureElement e in Figure.ElementsAt(button.Pixel)) { hit = e; break; }
            if (hit != null && focused != null && focused.Opener == hit) return;   // the box of an open calendar: the click closes it
            if (hit != null && hit.IsFocusable && hit is IInputElement)
            {
                if (hit.CanTakeFocus && !hit.TakesAllKeys && !hit.TakesTab) KeyboardFocus = (IInputElement)hit;   // a text field takes it itself
                return;
            }
            if (focused != null && focused.IsFocusable && !focused.TakesAllKeys && (hit == null || hit is Axes || hit is Widgets.StackContainer))
                KeyboardFocus = null;
        }

        #endregion

        private bool ProcessAction(IUserAction action)
        {
            Keys.Process(action);
            if (action is IKeyboardAction || action is UserActions.TextInput)
            {
                CheckFocus();
                var element = KeyboardFocus as FigureElement;
                bool exclusive = KeyboardFocus != null && (element == null || element.TakesAllKeys);
                Widgets.PopupMenu menu = OpenMenu;
                if (menu != null && !exclusive)
                {
                    InputResult own = ((IInputElement)menu).Execute(this, action);
                    if (own.Handled) return own.NeedsRedraw;
                }
                else if (exclusive)
                {
                    InputResult own = KeyboardFocus.Execute(this, action);
                    if (own.Handled) return own.NeedsRedraw;
                }
                else if (KeyboardFocus != null && action is UserActions.KeyDown && (Keys.Modifiers & (Modifiers.Control | Modifiers.Alt)) != 0)
                {
                    // without Ctrl or Alt it had the key before the shortcuts
                    InputResult own = SendToFocused((UserActions.KeyDown)action);
                    if (own.Handled) return own.NeedsRedraw;
                }
            }
            var mouse = action as IMouseAction;
            if (mouse != null) LastMousePixel = mouse.Pixel;
            Figure.Layout(Width, Height);   // every axes knows its rectangle before a response looks at it
            if (captured == null) FocusWithMouse(action);

            // an element that holds the mouse (a pressed button) gets everything until it lets go
            if (captured != null)
            {
                InputResult own = captured.Execute(this, action);
                if (!own.IsPrimary) captured = null;
                return own.NeedsRedraw;
            }

            // what is under the pointer is told when it comes and goes (buttons light up)
            bool redraw = false;
            if (primary == null && !gestures.IsDragging) redraw |= UpdatePointerOver(action);

            // elements that take input themselves (widgets, a player bar) get the actions over them before any gesture:
            // the mouse where it is, the keys where the mouse is, the mouse leaving the control everywhere
            if (primary == null && !gestures.IsDragging)
            {
                IEnumerable<FigureElement> elements =
                    mouse != null ? Figure.ElementsAt(mouse.Pixel)
                    : action is IKeyboardAction ? Figure.ElementsAt(LastMousePixel)
                    : action is UserActions.MouseLeave ? (IEnumerable<FigureElement>)Figure.Elements
                    : new FigureElement[0];
                foreach (FigureElement e in elements)
                {
                    // an axes over a panel or a dialog (one of their children) takes the mouse itself, through the
                    // gestures: what is below it gets nothing
                    if (e is Axes && mouse != null && !(action is UserActions.MouseLeave)) break;
                    var disabled = e as Widgets.Widget;
                    if (disabled != null && !disabled.IsEnabled)
                    {
                        // a disabled control does nothing, and what is below it gets no click or wheel either
                        if (action is IMouseButtonAction || action is UserActions.MouseWheelUp || action is UserActions.MouseWheelDown) return redraw;
                        continue;
                    }
                    var element = e as IInputElement;
                    if (element == null) continue;
                    // the keys go to the control under the mouse only while no control has the focus
                    if (action is IKeyboardAction && e.IsFocusable && KeyboardFocus != null) continue;
                    InputResult own = element.Execute(this, action);
                    redraw |= own.NeedsRedraw;
                    if (own.IsPrimary) captured = element;
                    if (own.IsPrimary || own.Handled) return redraw;
                }
            }

            if (primary != null)
            {
                InputResult result = primary.Execute(this, action);
                if (!result.IsPrimary) primary = null;
                return result.NeedsRedraw;
            }

            // a drag of the bindings gets everything until the release
            if (gestures.IsDragging) return gestures.Execute(action);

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
                    gestures.Reset();
                    return refresh | redraw;
                }
                if (result.Handled) return refresh | redraw;
            }

            // a press on a clickable plottable or element is its own, not a gesture's
            InputResult click = clicks.Execute(this, action);
            if (click.IsPrimary)
            {
                primary = clicks;
                gestures.Reset();
                return true;
            }
            return gestures.Execute(action) | refresh | redraw;
        }

        /// <summary>
        /// The plottable or element under <paramref name="pixel"/> that takes the pointer: clicks
        /// (<paramref name="click"/>, an <see cref="IClickable"/>) or hover (an <see cref="IHoverable"/>), with the hit
        /// for a plottable. The topmost element decides: an axes answers with its hit test and covers what is below.
        /// </summary>
        internal object PointerTarget(Pixel pixel, bool click, out HitTestResult hit)
        {
            hit = null;
            if (float.IsNaN(pixel.X)) return null;
            foreach (FigureElement element in Figure.ElementsAt(pixel))
            {
                var widget = element as Widgets.Widget;
                if (widget != null && !widget.IsEnabled) return null;   // no hover or click on a disabled control, nor below it
                if (click ? element is IClickable : element is IHoverable) return element;
                var axes = element as Axes;
                if (axes == null) continue;
                hit = axes.HitTest(pixel, click ? HitTestPurpose.Click : HitTestPurpose.Hover);
                return hit == null ? null : hit.Plottable;
            }
            return null;
        }

        // tells the plottable or element under the mouse that it came, and the last one that it left
        private bool UpdatePointerOver(IUserAction action)
        {
            IHoverable now = null;
            HitTestResult hit = null;
            Pixel pixel = LastMousePixel;
            if (action is UserActions.MouseMove) now = PointerTarget(pixel, false, out hit) as IHoverable;
            else if (!(action is UserActions.MouseLeave)) return false;
            if (now == pointerOver) return false;
            IHoverable before = pointerOver;
            pointerOver = now;
            if (before != null) before.OnPointerExited(new ItemPointerEventArgs(pixel, null, Keys.Modifiers));
            if (now != null) now.OnPointerEntered(new ItemPointerEventArgs(pixel, hit, Keys.Modifiers));
            return HoverChanged(before) | HoverChanged(now);
        }

        // a control's hover changes only its own look: it alone is drawn again; a plottable's runs your code (its
        // events), which may change anything: the whole figure is
        private static bool HoverChanged(IHoverable hoverable)
        {
            if (hoverable == null) return false;
            var element = hoverable as FigureElement;
            if (element == null || element.Figure == null) return true;
            element.Invalidate();
            return false;
        }

        /// <summary>
        /// Steps 3 to 5 for one action: raises <see cref="ActionStarting"/>, runs the default action for the (possibly
        /// changed) intent, raises <see cref="ActionCompleted"/>. Responses call it; you can too. Returns true if the
        /// figure changed.
        /// </summary>
        public bool Perform(FigureActionEventArgs action)
        {
            // what is under the mouse, for the intents that act on an item: before the handlers, so they can see it
            // an axes can turn some or all gestures off
            if (action.Target != null && ((!action.Target.IsInteractive && action.Intent != FigureIntent.ContextMenu) || !action.Target.IsEnabled(action.Intent)))
            {
                action.Cancel = true;
                return false;
            }
            HitTestPurpose purpose;
            if (action.Hit == null && action.Target != null && NeedsHit(action, out purpose))
                action.Hit = action.Target.HitTest(action.Pixel, purpose);

            EventHandler<FigureActionEventArgs> starting = ActionStarting;
            if (starting != null) starting(this, action);
            if (action.Cancel) return false;

            Action<FigureActionEventArgs> run;
            if (defaultActions.TryGetValue(action.Intent, out run) && run != null) run(action);

            EventHandler<FigureActionEventArgs> completed = ActionCompleted;
            if (completed != null) completed(this, action);
            return action.Changed;
        }

        private Dictionary<FigureIntent, Action<FigureActionEventArgs>> CreateDefaultActions()
        {
            return new Dictionary<FigureIntent, Action<FigureActionEventArgs>>
            {
                { FigureIntent.Pan, e => { if (e.Phase == DragPhase.Move) Apply<IPannable>(e, a => PanFrom(a, e)); } },
                { FigureIntent.Zoom, e => Apply<IZoomable>(e, a => a.Zoom(e.Factor, e.Pixel)) },
                { FigureIntent.Rotate, e => { if (e.Phase == DragPhase.Move) Apply<IRotatable>(e, a => a.Rotate(-e.Delta.X * RotationDegreesPerPixel, e.Delta.Y * RotationDegreesPerPixel)); } },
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

        private static Dictionary<FigureIntent, RectangleStyle> CreateRectangleStyles()
        {
            return new Dictionary<FigureIntent, RectangleStyle>
            {
                { FigureIntent.ZoomToRectangle, RectangleStyle.Zoom },
                { FigureIntent.AutoScale, RectangleStyle.AutoScale },
                { FigureIntent.SelectRegion, RectangleStyle.Select },
                { FigureIntent.DeselectRegion, RectangleStyle.Deselect },
            };
        }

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

        // a 2D pan begun on an axis moves that axis only
        private static void PanFrom(IPannable pannable, FigureActionEventArgs e)
        {
            var axes = pannable as Axes2D;
            if (axes != null) axes.Pan(e.Delta.X, e.Delta.Y, e.Start);
            else pannable.Pan(e.Delta.X, e.Delta.Y);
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
            // a click or a key over an axis of a 2D axes fits that axis only (not a reset rectangle)
            var flat = e.Target as Axes2D;
            if (flat != null && e.Rectangle.Width <= 0 && e.Rectangle.Height <= 0)
            {
                flat.AutoScale(e.Pixel);
                e.Changed = true;
                return;
            }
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
            if (DrawsContextMenus && !menu.Handled && menu.Items.Count > 0)
            {
                Widgets.PopupMenu.Show(Figure, menu.Items, e.Pixel, ContextMenuStyle);
                menu.Handled = true;
                e.Changed = true;
            }
        }
    }

    /// <summary>A context menu about to open: its items, which the control shows.</summary>
    public class ContextMenuEventArgs : EventArgs
    {
        /// <summary>A menu for a right click at <paramref name="pixel"/> over <paramref name="target"/> (null: no axes).</summary>
        public ContextMenuEventArgs(Pixel pixel, Axes target)
        {
            Pixel = pixel;
            Target = target;
            Items = new List<FigureMenuItem>();
        }

        /// <summary>Where the menu opens, in figure pixels.</summary>
        public Pixel Pixel { get; private set; }

        /// <summary>The axes under the mouse, or null.</summary>
        public Axes Target { get; private set; }

        /// <summary>What is under the mouse (a plottable's item or part), or null: add items for it.</summary>
        public HitTestResult Hit { get; set; }

        /// <summary>The menu items; add yours, remove or reorder the built-in ones.</summary>
        public List<FigureMenuItem> Items { get; private set; }

        /// <summary>
        /// True when the menu was shown already (drawn in the figure, or by a handler of yours): the control does not
        /// show a native one.
        /// </summary>
        public bool Handled { get; set; }
    }

    /// <summary>One item of a figure's context menu.</summary>
    public class FigureMenuItem
    {
        /// <summary>A menu item showing <paramref name="text"/> that runs <paramref name="onClick"/>.</summary>
        public FigureMenuItem(string text, Action onClick)
        {
            Text = text;
            OnClick = onClick;
        }

        /// <summary>An item for <paramref name="command"/>: its text, icon, shortcut, state and action.</summary>
        public FigureMenuItem(FigureCommand command)
        {
            Command = command;
            if (command != null && command.Icon != null) SetIcon(command.Icon);
        }

        private string text, shortcut;
        private bool isEnabled = true;
        private bool? isChecked;

        /// <summary>
        /// The command this item shows and runs, or null. Its text, shortcut, enabled and checked state are used where
        /// the item's own are not set, and choosing the item runs it.
        /// </summary>
        public FigureCommand Command { get; set; }

        /// <summary>The text shown.</summary>
        public string Text { get { return text ?? (Command != null ? Command.Text : null); } set { text = value; } }

        /// <summary>What the item does when chosen (with a <see cref="Command"/> and no action, the command runs).</summary>
        public Action OnClick { get; set; }

        /// <summary>False to show the item grayed out.</summary>
        public bool IsEnabled { get { return isEnabled && (Command == null || Command.CanExecute); } set { isEnabled = value; } }

        /// <summary>A key or shortcut shown at the right ("Ctrl+S"); only shown, it does not bind the key.</summary>
        public string Shortcut { get { return shortcut ?? (Command != null ? Command.Shortcut : null); } set { shortcut = value; } }

        /// <summary>
        /// Null: a plain item. True or false: an item with a check mark, which a drawn menu flips before
        /// <see cref="OnClick"/> runs.
        /// </summary>
        public bool? IsChecked
        {
            get { return Command != null && Command.IsChecked.HasValue ? Command.IsChecked : isChecked; }
            set { if (Command != null && Command.IsChecked.HasValue) Command.IsChecked = value; else isChecked = value; }
        }

        /// <summary>
        /// Chooses the item from code, as a native menu does: runs <see cref="OnClick"/>, or else the command (flipping
        /// its checked state).
        /// </summary>
        public void Invoke()
        {
            if (OnClick != null) OnClick();
            else if (Command != null) Command.Run(false);
        }

        /// <summary>What choosing the item runs: <see cref="OnClick"/>, or the command (its check already flipped).</summary>
        internal Action Action
        {
            get
            {
                if (OnClick != null) return OnClick;
                if (Command == null) return null;
                FigureCommand command = Command;
                return () => command.Run(true);
            }
        }

        /// <summary>
        /// A picture drawn before the text in drawn menus (a colormap's gradient, a color, an icon): the canvas and the
        /// square to fill. Null: none. Native menus show no picture.
        /// </summary>
        public Action<SkiaSharp.SKCanvas, SkiaSharp.SKRect> Icon { get; set; }

        /// <summary>Width of the <see cref="Icon"/> in drawn menus, in pixels (0: a square).</summary>
        public float IconWidth { get; set; }

        /// <summary>
        /// Shows <paramref name="icon"/> (an SVG, an image or a drawing; see <see cref="Icons.IconSource"/>) before the
        /// text, in <paramref name="color"/> where its SVG says <c>currentColor</c> (default: dark gray). Returns this item.
        /// </summary>
        public FigureMenuItem SetIcon(Icons.IconSource icon, ScottPlot.Color? color = null)
        {
            if (icon == null) { Icon = null; return this; }
            Icon = icon.ToDrawing(color ?? new ScottPlot.Color(64, 64, 64));
            IconWidth = 0;
            return this;
        }

        /// <summary>Items of a submenu that opens beside this one (drawn menus), or null.</summary>
        public List<FigureMenuItem> Items { get; set; }

        /// <summary>True for a separator line (its text is "-").</summary>
        public bool IsSeparator { get { return string.IsNullOrEmpty(Text) || Text == "-"; } }

        /// <summary>A separator line between groups of items.</summary>
        public static FigureMenuItem Separator() { return new FigureMenuItem("-", null); }

        /// <summary>An item with a check mark; <paramref name="changed"/> gets the new state.</summary>
        public static FigureMenuItem Check(string text, bool isChecked, Action<bool> changed)
        {
            var item = new FigureMenuItem(text, null) { IsChecked = isChecked };
            item.OnClick = () => { if (changed != null) changed(item.IsChecked == true); };
            return item;
        }

        /// <summary>An item that opens a submenu of <paramref name="items"/>.</summary>
        public static FigureMenuItem Submenu(string text, params FigureMenuItem[] items)
        {
            return new FigureMenuItem(text, null) { Items = new List<FigureMenuItem>(items) };
        }
    }

    /// <summary>
    /// The clicks of <see cref="IClickable"/> plottables and elements: the press, then everything until the release,
    /// which is a click when it happens over the same one.
    /// </summary>
    internal sealed class ItemClicks : IFigureResponse
    {
        private IClickable pressed;
        private HitTestResult pressedHit;

        public InputResult Execute(UserInputProcessor input, IUserAction action)
        {
            var button = action as IMouseButtonAction;
            if (pressed == null)
            {
                if (button == null || !button.IsPressed || button.Button != MouseButton.Left) return InputResult.None;
                HitTestResult hit;
                var target = input.PointerTarget(button.Pixel, true, out hit) as IClickable;
                if (target == null) return InputResult.None;
                pressed = target;
                pressedHit = hit;
                target.OnPressed(new ItemPointerEventArgs(button.Pixel, hit, input.Keys.Modifiers));
                return InputResult.Primary;
            }
            if (button != null && !button.IsPressed && button.Button == MouseButton.Left)
            {
                HitTestResult hit;
                bool over = input.PointerTarget(button.Pixel, true, out hit) == pressed;
                IClickable item = pressed;
                pressed = null;
                item.OnReleased(new ItemPointerEventArgs(button.Pixel, over ? hit : pressedHit, input.Keys.Modifiers, over));
                return InputResult.Done;
            }
            return InputResult.Primary;   // pressed: it keeps the pointer until the release
        }

        public void Reset(UserInputProcessor input)
        {
            if (pressed == null) return;
            IClickable item = pressed;
            pressed = null;
            item.OnReleased(new ItemPointerEventArgs(input.LastMousePixel, pressedHit, input.Keys.Modifiers));   // cancelled: no click
        }
    }
}
