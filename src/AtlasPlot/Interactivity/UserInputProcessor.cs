using System;
using AtlasPlot.Controls;
using System.Collections.Generic;
using AtlasPlot.Overlays;
using System.Threading.Tasks;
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
            builtInActions = new Dictionary<FigureIntent, Action<FigureActionEventArgs>>(defaultActions);
            rectangleStyles = CreateRectangleStyles();
            gestures = new GestureEngine(this);
            Figure.Layout(Width, Height);   // so pixel positions (axes.GetPixel) are known before the first event
        }

        /// <summary>
        /// True while an element (a control, a player bar) or a response holds the mouse: it took the last press and gets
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
        /// What a left drag with no key, and a drag of one finger, do over an axes, as MATLAB's zoom, pan and brush modes:
        /// <see cref="FigureIntent.Pan"/>, <see cref="FigureIntent.ZoomToRectangle"/>, <see cref="FigureIntent.SelectRegion"/>
        /// or an intent of your own (an item under the pointer is still dragged first). Null, the default: the bindings
        /// decide (a left drag zooms to a rectangle) and a finger moves the view. An <see cref="Controls.AxesToolbar"/> sets it.
        /// </summary>
        public FigureIntent DragMode
        {
            get { return dragMode; }
            set
            {
                if (dragMode == value) return;
                dragMode = value;
                EventHandler handler = DragModeChanged;
                if (handler != null) handler(this, EventArgs.Empty);
            }
        }
        private FigureIntent dragMode;

        /// <summary>Raised when <see cref="DragMode"/> changes.</summary>
        public event EventHandler DragModeChanged;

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
        private readonly Dictionary<FigureIntent, Action<FigureActionEventArgs>> builtInActions;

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
        /// True (the default): the context menu is drawn in the figure (<see cref="Controls.ContextMenu"/>, with
        /// <see cref="ContextMenuStyle"/>), the same in every control. False: the control shows its own native menu.
        /// </summary>
        public bool DrawsContextMenus { get; set; } = true;

        /// <summary>The look of the drawn context menu (<see cref="Controls.MenuStyle.Light"/> by default).</summary>
        public Controls.MenuStyle ContextMenuStyle
        {
            get { return contextMenuStyle; }
            set { contextMenuStyle = value; contextMenuByHand = true; }
        }

        private Controls.MenuStyle contextMenuStyle = Controls.MenuStyle.Light();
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
            defaultActions = new Dictionary<FigureIntent, Action<FigureActionEventArgs>>(builtInActions);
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
            ChangedViewsOnly = false;
            if (!IsEnabled || action == null) return false;
            // a drag in progress has the mouse and the keys (Esc cancels it, a modifier changes the effect)
            if (DragSession != null)
            {
                Keys.Process(action);
                var pointer = action as IMouseAction;
                if (pointer != null) LastMousePixel = pointer.Pixel;
                Figure.Layout(Width, Height);
                return DragSession.Process(action);
            }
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
            // a drag belongs to what it started on until the button is up, also while it crosses a ribbon
            bool held = action is IMouseAction && (captured != null || primary != null || gestures.IsDragging);
            // typing: the field keeps its keys; another key with Ctrl or Alt (not both: AltGr types), or F1 to F12, runs a
            // command of the figure once what was typed is written, the field keeping the keyboard and the caret
            if (down != null && typing && !modal && !menuOpen && RunShortcutWhileTyping(down.Key, Keys.Modifiers)) { Keys.Process(action); return true; }
            if (!typing && !modal && !held)
                foreach (FigureElement e in new List<FigureElement>(Figure.Elements))
                {
                    var filter = e as IActionFilter;
                    if (filter == null || !e.IsVisible) continue;
                    InputResult own = filter.Filter(this, action);
                    if (own.Handled) { Keys.Process(action); return own.NeedsRedraw | watched; }
                    if (own.NeedsRedraw) e.Invalidate();   // it let the action go on, but looks different
                }
            // the shortcut of a command of a button or a menu bar of the figure (a ribbon runs its own, as a filter)
            if (down != null && !typing && !modal && !menuOpen && !down.Key.IsModifier)
            {
                // a focused control keeps the keys it uses with Ctrl or Alt (Ctrl+C in a list) before a command takes them
                if (focused != null && (Keys.Modifiers & (Modifiers.Control | Modifiers.Alt)) != 0)
                {
                    InputResult own = SendToFocused(down);
                    if (own.Handled) { Keys.Process(action); return own.NeedsRedraw | watched; }
                }
                Action run = FindShortcut(down.Key, Keys.Modifiers);
                if (run != null) { run(); Keys.Process(action); return true; }
            }
            bool changed = ProcessAction(action);
            if (watched) ChangedViewsOnly = false;
            return changed | watched;
        }

        /// <summary>
        /// True for the keys a field that is typed in keeps, with any modifier, even when they do nothing there now: the
        /// arrows, Home, End, Page Up and Down, Delete, Backspace, Insert, Enter, Tab, Escape, and Ctrl with C, V, X, A, Z or Y.
        /// </summary>
        internal static bool IsTypingKey(Key key, Modifiers modifiers)
        {
            switch (key.Name)
            {
                case "Left": case "Right": case "Up": case "Down": case "Home": case "End": case "PageUp": case "PageDown":
                case "Delete": case "Back": case "Insert": case "Enter": case "Tab": case "Escape":
                    return true;
                case "C": case "V": case "X": case "A": case "Z": case "Y":
                    return (modifiers & Modifiers.Control) != 0;
            }
            return false;
        }

        /// <summary>
        /// True for keys that may be a shortcut while a field is typed in: F1 to F12, or Ctrl or Alt (not both: AltGr, which
        /// types a character) with a key the field does not keep. A key with neither is always text.
        /// </summary>
        internal static bool IsShortcutWhileTyping(Key key, Modifiers modifiers)
        {
            if (key.IsModifier || IsTypingKey(key, modifiers)) return false;
            string n = key.Name;
            int f;
            if (n.Length >= 2 && n[0] == 'F' && int.TryParse(n.Substring(1), out f) && f >= 1 && f <= 12) return true;
            bool ctrl = (modifiers & Modifiers.Control) != 0, alt = (modifiers & Modifiers.Alt) != 0;
            return ctrl != alt;
        }

        /// <summary>
        /// While a field is typed in (this figure's, or the system's box over it): runs the command whose shortcut these keys
        /// are, after the field writes what was typed (to its binding, its cell), the field keeping the keyboard. True when one ran.
        /// </summary>
        internal bool RunShortcutWhileTyping(Key key, Modifiers modifiers)
        {
            if (ModalDialog != null || OpenMenu != null || !IsShortcutWhileTyping(key, modifiers)) return false;
            Action run = FindShortcut(key, modifiers);
            if (run == null) return false;
            var field = KeyboardFocus as FigureElement;
            if (field != null) field.CommitTyped();
            run();
            return true;
        }

        // what runs the command whose Shortcut is these keys: of a ribbon, a button or a menu bar shown and enabled; or null
        private Action FindShortcut(Key key, Modifiers modifiers)
        {
            if (key.IsModifier) return null;
            foreach (FigureElement e in new List<FigureElement>(Figure.Elements))
            {
                if (!e.IsVisible) continue;
                var ribbon = e as Controls.Ribbon;
                if (ribbon != null)
                {
                    if (!ribbon.BindsShortcuts) continue;
                    foreach (FigureCommand c in ribbon.Commands())
                        if (c.Matches(key, modifiers)) { FigureCommand found = c; return () => found.Run(); }
                    continue;
                }
                var button = e as Controls.Button;
                var command = button != null ? button.Command as FigureCommand : null;
                if (command != null && button.IsEnabled && command.Matches(key, modifiers) && button.IsCheckedForErrors) return button.PerformClick;
                var bar = e as Controls.Menu;
                if (bar == null || !bar.IsCheckedForErrors) continue;
                Controls.MenuItem item = FindShortcut(bar.Items, key, modifiers);
                if (item != null) return item.Invoke;   // as a click on it: its OnClick, else its command
            }
            return null;
        }

        private static Controls.MenuItem FindShortcut(IEnumerable<Controls.MenuItem> items, Key key, Modifiers modifiers)
        {
            foreach (Controls.MenuItem item in items)
            {
                if (item.Command != null && item.IsEnabled && item.Command.Matches(key, modifiers)) return item;
                if (item.HasSubMenu)
                {
                    Controls.MenuItem inner = FindShortcut(item.Items, key, modifiers);
                    if (inner != null) return inner;
                }
            }
            return null;
        }

        /// <summary>
        /// True when the last action (<see cref="Process"/>) changed nothing but the views it marked itself
        /// (<see cref="Figure.InvalidateView"/>): the host asks for a frame of those, not of the whole figure.
        /// </summary>
        internal bool ChangedViewsOnly { get; private set; }

        private bool RunGestures(IUserAction action, bool changed)
        {
            bool moved = gestures.Execute(action);
            ChangedViewsOnly = moved && gestures.ChangedViewsOnly && !changed;
            return moved | changed;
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

        private Controls.Dialog ModalDialog
        {
            get
            {
                Controls.Dialog top = null;
                foreach (FigureElement e in Figure.Elements)
                {
                    var d = e as Controls.Dialog;
                    if (d != null && d.IsVisible && (top == null || d.ZIndex >= top.ZIndex)) top = d;
                }
                return top;
            }
        }

        private Controls.ContextMenu OpenMenu
        {
            get
            {
                Controls.ContextMenu menu = null;
                foreach (FigureElement e in Figure.Elements) menu = e as Controls.ContextMenu ?? menu;
                return menu;
            }
        }

        // the controls Tab goes through: shown, enabled, container by container; only those of an open dialog
        private List<FocusStop> FocusStops()
        {
            var shown = new HashSet<FigureElement>();
            foreach (ElementLayout l in Figure.LastLayout) shown.Add(l.Element);
            var stops = new List<FocusStop>();
            Controls.Dialog dialog = ModalDialog;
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
            bool after = container is Controls.Dialog;   // a dialog's buttons come after what is in it
            if (container != null && after) AddStops(container.Children, shown, stops);
            if (e.Focusable && e.CanTakeFocus && e.TabIndex >= 0 && e.IsTabStop && e is IInputElement)
                for (int part = 0; part < e.FocusParts; part++) stops.Add(new FocusStop { Element = e, Part = part });
            if (container != null && !after) AddStops(container.Children, shown, stops);
        }

        internal void BringIntoView(FigureElement element)
        {
            // a control scrolled far away is not laid out: the panels scroll to the child it is in (where the panel arranges
            // it), then again once it is laid out, until nothing moves
            for (int pass = 0; pass < 4; pass++)
            {
                Figure.Layout(Width, Height);
                bool laidOut = false;
                foreach (ElementLayout l in Figure.LastLayout) if (l.Element == element) { laidOut = true; break; }
                bool moved = false;
                FigureElement child = element;
                for (var slot = element.Placement as ContainerSlot; slot != null; child = slot.Container, slot = slot.Container.Placement as ContainerSlot)
                {
                    var stack = slot.Container as Controls.StackContainer;
                    if (stack == null) continue;
                    float before = stack.ScrollOffset;
                    stack.BringIntoView(laidOut ? element.LastRect : stack.ChildRect(child, stack.LastRect));
                    moved |= stack.ScrollOffset != before;
                }
                if (!moved) break;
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
            Controls.Dialog dialog = ModalDialog;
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
                var dialog = slot.Container as Controls.Dialog;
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
            if (hit != null && hit.Focusable && hit is IInputElement)
            {
                if (hit.CanTakeFocus && !hit.TakesAllKeys && !hit.TakesTab) KeyboardFocus = (IInputElement)hit;   // a text field takes it itself
                return;
            }
            if (focused != null && focused.Focusable && !focused.TakesAllKeys && (hit == null || hit is Axes || hit is Controls.StackContainer || hit is Controls.Panel))
                KeyboardFocus = null;
        }

        #endregion

        /// <summary>True while the actions come from a finger (the touch gestures make them).</summary>
        internal bool IsTouch { get; set; }

        /// <summary>The drag in progress (<see cref="DragDrop.DoDragDrop"/>), or null.</summary>
        internal DragSession DragSession { get; set; }

        private DropTargets dropTargets;

        /// <summary>The element a drag is over, for drags of the figure and of the system.</summary>
        internal DropTargets DropTargets { get { return dropTargets ?? (dropTargets = new DropTargets(this)); } }

        /// <summary>
        /// The system's drag and drop, when the control has it: starts dragging the data, after the input being processed,
        /// and ends with what the drop did. Null: the drag stays in the figure.
        /// </summary>
        internal Func<IDataObject, DragDropEffects, Action<DragDropEffects>, Task<DragDropEffects>> SystemDragDrop { get; set; }

        private static readonly System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();

        /// <summary>Seconds on a steady clock.</summary>
        internal static double Now() { return clock.Elapsed.TotalSeconds; }

        // DragDrop.DoDragDrop: what held the mouse lets go, then the system's drag or one in the figure
        internal Task<DragDropEffects> StartDrag(FigureElement source, IDataObject data, DragDropEffects allowed, Pixel pixel,
                                                 Action<DragDropEffects> completed = null)
        {
            if (DragSession != null || dragStarting) return Task.FromResult(DragDropEffects.None);
            // what held the mouse (a pressed button) lets go, away from itself: no click
            if (captured != null) captured.Execute(this, new UserActions.LeftMouseUp(new Pixel(-100000, -100000)));
            captured = null;
            primary = null;
            pointerPressedOn = null;
            pressHandled = false;
            leftDown = rightDown = middleDown = false;
            gestures.Reset();
            // the source's own ending (a list removing the rows moved) runs with the input, before the task ends
            Func<IDataObject, DragDropEffects, Action<DragDropEffects>, Task<DragDropEffects>> system = SystemDragDrop;
            if (system != null)
            {
                dragStarting = true;
                return system(data, allowed, effect => { dragStarting = false; if (completed != null) completed(effect); });
            }
            DragSession = new DragSession(this, data, allowed, pixel, completed);
            return DragSession.Task;
        }

        private volatile bool dragStarting;

        private FigureElement pointerPressedOn;   // gets the moves and the release after a press, as a capture
        private bool pressHandled;                // a handler took the press: the release is not anyone else's either
        private bool leftDown, rightDown, middleDown;
        private DateTime lastPressTime;
        private Pixel lastPressPixel;
        private int clickCount;

        // raises PointerPressed, PointerMoved and PointerReleased on the element concerned; true if a handler handled it
        private bool RaisePointerEvent(IUserAction action, IMouseAction mouse)
        {
            var button = action as IMouseButtonAction;
            if (button != null)
            {
                if (button.Button == MouseButton.Left) leftDown = button.IsPressed;
                else if (button.Button == MouseButton.Right) rightDown = button.IsPressed;
                else if (button.Button == MouseButton.Middle) middleDown = button.IsPressed;
            }
            bool release = button != null && !button.IsPressed;
            bool press = button != null && button.IsPressed;
            if (!press && !release && !(action is UserActions.MouseMove)) return false;
            FigureElement target = (pointerPressedOn != null && !press) ? pointerPressedOn : TopmostAt(mouse.Pixel);
            if (press)
            {
                bool again = (action.DateTime - lastPressTime).TotalMilliseconds < 500 && lastPressPixel.DistanceFrom(mouse.Pixel) <= DragThreshold;
                clickCount = again ? clickCount + 1 : 1;
                lastPressTime = action.DateTime;
                lastPressPixel = mouse.Pixel;
                pointerPressedOn = target;
                pressHandled = false;
            }
            bool handled = false;
            if (target != null)
            {
                RoutedEvent kind = press ? (RoutedEvent)FigureElement.PointerPressedEvent
                    : release ? (RoutedEvent)FigureElement.PointerReleasedEvent : FigureElement.PointerMovedEvent;
                if (target.HasRoute(kind))
                {
                    Pointer pointer = IsTouch ? Pointer.Touch : Pointer.Mouse;
                    KeyModifiers keys = PointerEventArgs.From(Keys.Modifiers);
                    var buttons = new PointerPointProperties(leftDown, rightDown, middleDown);
                    PointerEventArgs e = press ? new PointerPressedEventArgs(target, this, pointer, mouse.Pixel, keys, buttons, action.DateTime, clickCount)
                        : release ? new PointerReleasedEventArgs(target, this, pointer, mouse.Pixel, keys, buttons, action.DateTime, button.Button)
                        : (PointerEventArgs)new PointerEventArgs(FigureElement.PointerMovedEvent, target, this, pointer, mouse.Pixel, keys, buttons, action.DateTime);
                    target.RaiseEvent(e);
                    handled = e.Handled;
                }
            }
            if (press && handled) pressHandled = true;
            if (release)
            {
                handled |= pressHandled;
                if (!leftDown && !rightDown && !middleDown) { pointerPressedOn = null; pressHandled = false; }
            }
            return handled || (pressHandled && action is UserActions.MouseMove);
        }

        /// <summary>The topmost element under <paramref name="pixel"/> that takes the mouse (an enabled control, an axes...), or null.</summary>
        internal FigureElement TopmostAt(Pixel pixel)
        {
            foreach (FigureElement e in Figure.ElementsAt(pixel))
            {
                var control = e as Controls.Control;
                if (control != null && !control.IsEnabled) return null;
                return e;
            }
            return null;
        }

        private FigureElement menuPressedOn;   // the element whose ContextMenu a right press is over
        private Pixel menuPressedAt;

        // the menu key or Shift+F10: the context menu of what has the keyboard, beside it
        private bool OpenMenuFromKeyboard(IUserAction action)
        {
            var down = action as UserActions.KeyDown;
            if (down == null || OpenMenu != null) return false;
            if (!down.Key.Equals(Key.Apps) && !(down.Key.Name == "F10" && Keys.Modifiers == Modifiers.Shift)) return false;
            CheckFocus();
            var focused = KeyboardFocus as FigureElement;
            if (focused == null || focused.Figure != Figure) return false;
            Figure.Layout(Width, Height);
            FigureElement owner = focused.ContextMenuOwner;
            if (owner != null && !(owner is Axes))
            {
                // a list that has the keyboard: below its current row
                var list = focused as Controls.ItemsControl;
                owner.ContextMenu.Open(owner, default(Pixel), true, list != null ? list.MenuAnchor : (ScottPlot.PixelRect?)null);
                return true;
            }
            var axes = focused as Axes;
            if (axes == null) return false;
            ScottPlot.PixelRect r = axes.LastRect;
            var e = new FigureActionEventArgs(FigureIntent.ContextMenu, axes) { Pixel = new Pixel((r.Left + r.Right) / 2, (r.Top + r.Bottom) / 2) };
            OpenContextMenu(e);
            return true;
        }

        // a right click on an element whose ContextMenu (its own or a container's) opens there; an axes opens its own through
        // the gestures (a right drag zooms it)
        private bool OpenMenuFromMouse(IUserAction action, IMouseAction mouse)
        {
            var button = action as IMouseButtonAction;
            if (button == null || button.Button != MouseButton.Right || captured != null) return false;
            FigureElement under = TopmostAt(mouse.Pixel);
            FigureElement owner = under != null ? under.ContextMenuOwnerAt(mouse.Pixel) : null;
            if (owner is Axes) owner = null;
            if (button.IsPressed)
            {
                menuPressedOn = owner;
                menuPressedAt = mouse.Pixel;
                // a row of a list, a tree or a grid on the way: chosen first, as in Windows
                if (owner != null)
                    for (FigureElement e = under; e != null; e = e.RoutingParent)
                    {
                        var list = e as Controls.ItemsControl;
                        if (list != null) { list.SelectForMenu(mouse.Pixel); break; }
                        if (e == owner) break;
                    }
                return owner != null;
            }
            // a click: released over the same, not dragged
            bool open = owner != null && owner == menuPressedOn && menuPressedAt.DistanceFrom(mouse.Pixel) <= DragThreshold;
            bool took = menuPressedOn != null;
            menuPressedOn = null;
            if (!open) return took;   // a right press it took: its release too
            owner.ContextMenu.Open(owner, mouse.Pixel, false);
            return true;
        }

        private bool ProcessAction(IUserAction action)
        {
            Keys.Process(action);
            if (OpenMenuFromKeyboard(action)) return true;
            if (action is IKeyboardAction || action is UserActions.TextInput)
            {
                CheckFocus();
                var element = KeyboardFocus as FigureElement;
                bool exclusive = KeyboardFocus != null && (element == null || element.TakesAllKeys);
                Controls.ContextMenu menu = OpenMenu;
                InputResult first = menu != null ? ((IInputElement)menu).Execute(this, action) : InputResult.None;   // an open menu has the keys first, also over a text field
                if (first.Handled) return first.NeedsRedraw;
                if (menu != null && !exclusive) { }   // the menu had them (a field that takes all keys gets those it left)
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
                else if (KeyboardFocus != null && action is UserActions.TextInput)
                {
                    InputResult own = KeyboardFocus.Execute(this, action);   // a number begins to be typed
                    if (own.Handled) return own.NeedsRedraw;
                }
            }
            var mouse = action as IMouseAction;
            if (mouse != null) LastMousePixel = mouse.Pixel;
            Figure.Layout(Width, Height);   // every axes knows its rectangle before a response looks at it
            if (mouse != null) Figure.CheckErrorTip();   // the pointer came to an error, or left it: its tip

            // the pointer events of the elements: a handler that handles a press keeps it from the rest
            if (mouse != null && RaisePointerEvent(action, mouse))
            {
                // a release that a handler took ends the drag all the same: else its rectangle would stay, and follow the mouse
                var released = action as IMouseButtonAction;
                if (released != null && !released.IsPressed) gestures.Forget(released.Button);
                return false;   // a handler ran: the figure is drawn again
            }
            if (DragSession != null) return true;   // a handler started a drag
            if (mouse != null && OpenMenuFromMouse(action, mouse)) return true;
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

            // elements that take input themselves (controls, a player bar) get the actions over them before any gesture:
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
                    var disabled = e as Controls.Control;
                    if (disabled != null && !disabled.IsEnabled)
                    {
                        // a disabled control does nothing, and what is below it gets no click or wheel either
                        if (action is IMouseButtonAction || action is UserActions.MouseWheelUp || action is UserActions.MouseWheelDown) return redraw;
                        continue;
                    }
                    var element = e as IInputElement;
                    if (element == null) continue;
                    // the keys go to the control under the mouse only while no control has the focus
                    if (action is IKeyboardAction && e.Focusable && KeyboardFocus != null) continue;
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
            if (gestures.IsDragging) return RunGestures(action, redraw);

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
            return RunGestures(action, refresh | redraw);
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
                var control = element as Controls.Control;
                if (control != null && !control.IsEnabled) return null;   // no hover or click on a disabled control, nor below it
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
            bool viewOnly;
            return PerformMarked(action, out viewOnly);
        }

        // viewOnly: nothing but the view of the target changed, and it was marked (Figure.InvalidateView). Not when code of
        // yours ran, a handler or an action of your own: it may have changed anything
        internal bool PerformMarked(FigureActionEventArgs action, out bool viewOnly)
        {
            viewOnly = false;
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
            Action<FigureActionEventArgs> builtIn;
            if (action.Changed && action.Target != null && starting == null && completed == null && MovesView(action.Intent)
                && builtInActions.TryGetValue(action.Intent, out builtIn) && builtIn == run)
            {
                viewOnly = true;
                Figure.InvalidateView(action.Target);
            }
            return action.Changed;
        }

        private static bool MovesView(FigureIntent intent)
        {
            return intent == FigureIntent.Pan || intent == FigureIntent.Zoom || intent == FigureIntent.Rotate || intent == FigureIntent.AutoScale
                || intent == FigureIntent.ZoomToRectangle || intent == FigureIntent.SetView;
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
            // a menu of the axes' own, set on it, instead of the built-in one
            if (e.Target != null && e.Target.ContextMenu != null)
            {
                e.Target.ContextMenu.Open(e.Target, e.Pixel, false);
                e.Changed = true;
                return;
            }
            var menu = new ContextMenuEventArgs(e.Pixel, e.Target) { Hit = e.Hit };
            menu.Items.Add(new MenuItem(Localization.Get("Autoscale"), () => Perform(new FigureActionEventArgs(FigureIntent.AutoScale, e.Target) { Pixel = e.Pixel })));
            menu.Items.Add(new MenuItem(Localization.Get("Autoscale all axes"), () => Perform(new FigureActionEventArgs(FigureIntent.AutoScale, null) { Pixel = e.Pixel })));
            EventHandler<ContextMenuEventArgs> handler = ContextMenuRequested;
            if (handler != null) handler(this, menu);
            if (DrawsContextMenus && !menu.Handled && menu.Items.Count > 0)
            {
                Controls.ContextMenu.Show(Figure, menu.Items, e.Pixel, ContextMenuStyle);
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
            Items = new List<MenuItem>();
        }

        /// <summary>Where the menu opens, in figure pixels.</summary>
        public Pixel Pixel { get; private set; }

        /// <summary>The axes under the mouse, or null.</summary>
        public Axes Target { get; private set; }

        /// <summary>What is under the mouse (a plottable's item or part), or null: add items for it.</summary>
        public HitTestResult Hit { get; set; }

        /// <summary>The menu items; add yours, remove or reorder the built-in ones.</summary>
        public List<MenuItem> Items { get; private set; }

        /// <summary>
        /// True when the menu was shown already (drawn in the figure, or by a handler of yours): the control does not
        /// show a native one.
        /// </summary>
        public bool Handled { get; set; }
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
