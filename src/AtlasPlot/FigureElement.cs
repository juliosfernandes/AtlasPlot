using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using AtlasPlot.Interactivity;
using PixelRect = ScottPlot.PixelRect;

namespace AtlasPlot
{
    /// <summary>
    /// Anything that lives in a <see cref="Figure"/>: axes, overlays (such as the rectangle of a mouse drag), and
    /// controls (such as buttons). Every element has a place (<see cref="Placement"/>), a drawing order
    /// (<see cref="ZIndex"/>) and a visibility, and can take part in mouse input.
    /// </summary>
    public abstract class FigureElement : INotifyPropertyChanged
    {
        private int? zOrder;

        /// <summary>The figure this element belongs to, or null before it is added to one.</summary>
        public Figure Figure
        {
            get { return figure; }
            internal set
            {
                bool moved = (figure == null) != (value == null);
                figure = value;
                EventHandler handler = AttachedChanged;
                if (moved && handler != null) handler(this, EventArgs.Empty);
            }
        }

        private Figure figure;

        /// <summary>It joined a figure, or left the one it was in.</summary>
        internal event EventHandler AttachedChanged;

        /// <summary>Where the element sits: a grid cell, a rectangle of the figure, an inset of another element, or fixed pixels.</summary>
        public Placement Placement
        {
            get { return placement; }
            set
            {
                Placement before = placement;
                placement = value ?? FigureRect.Full;
                placement.OnAttached(this);
                if (before == null || !before.SameAs(placement)) Invalidate();
            }
        }

        private Placement placement = FigureRect.Full;

        /// <summary>
        /// Drawing order: an element with a higher z-order is drawn over the ones below and gets the mouse first. Unless
        /// set, an inset is one above the element it sits in, and other elements use <see cref="DefaultZIndex"/>.
        /// </summary>
        public int ZIndex
        {
            get
            {
                if (zOrder.HasValue) return zOrder.Value;
                FigureElement host = Placement != null ? Placement.Host : null;
                if (host == null || host == this) return DefaultZIndex;
                // an inset and a container's child sit just above their host; an element anchored in one (a view
                // cube in an axes) keeps its own z-order, raised above the host when the host is higher (in a dialog)
                if (Placement is InsetRect || Placement is ContainerSlot) return host.ZIndex + 1;
                return Math.Max(DefaultZIndex, host.ZIndex + 1);
            }
            set
            {
                if (zOrder == value) return;
                zOrder = value;
                Invalidate();
            }
        }

        #region Layout

        /// <summary>The container it is a child of (a panel, a group box, a window), or null.</summary>
        public ContainerElement Parent { get { var slot = Placement as ContainerSlot; return slot != null ? slot.Container : null; } }

        /// <summary>Space kept around it in the room its panel (or its placement) gives it, in pixels.</summary>
        public Controls.Thickness Margin { get { return margin; } set { SetProperty(ref margin, value); } }
        private Controls.Thickness margin;

        /// <summary>Its width, in pixels; <see cref="float.NaN"/> (the default): what it wants, or the room it has when stretched.</summary>
        public float Width { get { return width; } set { SetProperty(ref width, value); } }
        private float width = float.NaN;

        /// <summary>Its height, in pixels; <see cref="float.NaN"/> (the default): what it wants, or the room it has when stretched.</summary>
        public float Height { get { return height; } set { SetProperty(ref height, value); } }
        private float height = float.NaN;

        /// <summary>The least width a panel gives it.</summary>
        public float MinWidth { get { return minWidth; } set { SetProperty(ref minWidth, value); } }
        private float minWidth;

        /// <summary>The least height a panel gives it.</summary>
        public float MinHeight { get { return minHeight; } set { SetProperty(ref minHeight, value); } }
        private float minHeight;

        /// <summary>The most width it takes.</summary>
        public float MaxWidth { get { return maxWidth; } set { SetProperty(ref maxWidth, value); } }
        private float maxWidth = float.PositiveInfinity;

        /// <summary>The most height it takes.</summary>
        public float MaxHeight { get { return maxHeight; } set { SetProperty(ref maxHeight, value); } }
        private float maxHeight = float.PositiveInfinity;

        /// <summary>How it sits across its room: it fills it (the default), or keeps its width at a side or in the middle.</summary>
        public Controls.HorizontalAlignment HorizontalAlignment { get { return horizontalAlignment; } set { SetProperty(ref horizontalAlignment, value); } }
        private Controls.HorizontalAlignment horizontalAlignment;

        /// <summary>How it sits down its room: it fills it (the default), or keeps its height at an end or in the middle.</summary>
        public Controls.VerticalAlignment VerticalAlignment { get { return verticalAlignment; } set { SetProperty(ref verticalAlignment, value); } }
        private Controls.VerticalAlignment verticalAlignment;

        // where a DockPanel and a Grid put it (their static Set methods)
        internal Controls.Dock PanelDock { get; set; } = Controls.Dock.Left;
        internal int PanelRow { get; set; }
        internal int PanelColumn { get; set; }
        internal int PanelRowSpan { get; set; } = 1;
        internal int PanelColumnSpan { get; set; } = 1;
        // where a Canvas puts it: distances to its edges, NaN where not set
        internal double PanelLeft { get; set; } = double.NaN;
        internal double PanelTop { get; set; } = double.NaN;
        internal double PanelRight { get; set; } = double.NaN;
        internal double PanelBottom { get; set; } = double.NaN;

        /// <summary>True when it says how large it wants to be.</summary>
        internal bool HasWantedSize { get { return this is IDesiredSize || !float.IsNaN(Width) || !float.IsNaN(Height); } }

        private ScottPlot.PixelSize wantedSize;
        private int wantedPass;

        /// <summary>The height of the messages of its errors below it, in the last layout (see <see cref="Controls.Control.ErrorDisplay"/>).</summary>
        internal float ErrorBandHeight { get; set; }

        /// <summary>The room its container gave its messages when it measured it (in the layout pass <see cref="ReservedBandPass"/>).</summary>
        internal float ReservedBand { get; private set; }

        internal int ReservedBandPass { get; private set; }

        /// <summary>The size it wants with its margin: its width and height, or its desired size, within its limits.</summary>
        internal ScottPlot.PixelSize WantedSize()
        {
            // asked once per layout, however deep the tree
            int pass = Figure != null ? Figure.LayoutPass : 0;
            if (pass != 0 && pass == wantedPass) return wantedSize;
            var desired = this as IDesiredSize;
            ScottPlot.PixelSize size = !float.IsNaN(Width) && !float.IsNaN(Height) ? default(ScottPlot.PixelSize)
                : desired != null ? desired.DesiredSize : this is Axes ? new ScottPlot.PixelSize(320, 240) : new ScottPlot.PixelSize(120, 32);
            float w = Limit(float.IsNaN(Width) ? size.Width : Width, MinWidth, MaxWidth);
            float h = Limit(float.IsNaN(Height) ? size.Height : Height, MinHeight, MaxHeight);
            // the messages of its errors below it: room of their own (the box keeps its height)
            // measured at the width it will have: its own, the room it was given last when it stretches, else the one it wants
            var checkedControl = this as Controls.Control;
            float bandWidth = !float.IsNaN(Width) ? w : HorizontalAlignment == Controls.HorizontalAlignment.Stretch && !float.IsNaN(OfferedWidth) ? Limit(OfferedWidth, MinWidth, MaxWidth) : w;
            float band = checkedControl == null ? 0 : checkedControl.ErrorBand(bandWidth);
            ReservedBand = band;
            ReservedBandPass = pass;
            // a picture given one side only: the other follows its proportions
            var keeps = this as IKeepsAspectRatio;
            float ratio = keeps != null ? keeps.WantedAspectRatio : 0;
            if (ratio > 0 && float.IsNaN(Width) != float.IsNaN(Height))
            {
                if (float.IsNaN(Height)) h = Limit(w / ratio, MinHeight, MaxHeight);
                else w = Limit(h * ratio, MinWidth, MaxWidth);
            }
            else if (ratio > 0 && float.IsNaN(Width) && size.Width > 0 && size.Height > 0 && (w != size.Width || h != size.Height))
            {
                // its own size, held by a limit on one side: both sides by the same factor
                float f = Math.Min(Math.Min(1, MaxWidth / size.Width), MaxHeight / size.Height);
                f = Math.Max(f, Math.Max(MinWidth / size.Width, MinHeight / size.Height));
                w = Limit(size.Width * f, MinWidth, MaxWidth);
                h = Limit(size.Height * f, MinHeight, MaxHeight);
            }
            wantedSize = new ScottPlot.PixelSize(w + Margin.Left + Margin.Right, h + band + Margin.Top + Margin.Bottom);
            wantedPass = pass;
            return wantedSize;
        }

        /// <summary>The room it was last given, inside its margin and before its alignments (NaN: never placed).</summary>
        internal float OfferedWidth { get; private set; } = float.NaN;

        /// <summary>See <see cref="OfferedWidth"/>.</summary>
        internal float OfferedHeight { get; private set; } = float.NaN;

        /// <summary>Where it sits in <paramref name="room"/>, by its margin, its alignments and its size.</summary>
        internal PixelRect PlaceIn(PixelRect room)
        {
            bool sized = !float.IsNaN(Width) || !float.IsNaN(Height) || HorizontalAlignment != Controls.HorizontalAlignment.Stretch || VerticalAlignment != Controls.VerticalAlignment.Stretch;
            float left = room.Left + Margin.Left, right = Math.Max(left, room.Right - Margin.Right);
            float top = room.Top + Margin.Top, bottom = Math.Max(top, room.Bottom - Margin.Bottom);
            OfferedWidth = right - left;
            OfferedHeight = bottom - top;
            ScottPlot.PixelSize wanted = sized ? WantedSize() : default(ScottPlot.PixelSize);
            Sit((int)HorizontalAlignment, float.IsNaN(Width) ? float.NaN : wanted.Width - Margin.Left - Margin.Right, wanted.Width - Margin.Left - Margin.Right, MaxWidth, ref left, ref right);
            Sit((int)VerticalAlignment, float.IsNaN(Height) ? float.NaN : wanted.Height - Margin.Top - Margin.Bottom, wanted.Height - Margin.Top - Margin.Bottom, MaxHeight, ref top, ref bottom);
            return new PixelRect(left, right, bottom, top);
        }

        // how: 0 stretch, 1 start, 2 center, 3 end; what is stretched but smaller than its room is centered in it
        private static void Sit(int how, float set, float wanted, float max, ref float a, ref float b)
        {
            float room = b - a, size = how == 0 ? (float.IsNaN(set) ? Math.Min(room, max) : set) : Math.Min(wanted, room);
            if (size >= room) return;
            if (how == 1) b = a + size;
            else if (how == 3) a = b - size;
            else { a = (float)Math.Round(a + (room - size) / 2); b = a + size; }
        }

        private static float Limit(float v, float min, float max) { return Math.Max(min, Math.Min(max, v)); }

        #endregion

        /// <summary>Called when the element has been added to <see cref="Figure"/>.</summary>
        protected internal virtual void OnAdded() { }

        /// <summary>The z-order of this kind of element when none is set: 0 for axes, higher for controls and overlays.</summary>
        protected virtual int DefaultZIndex { get { return 0; } }

        /// <summary>
        /// The element that opened this one, for a dropdown, a menu or a panel that belongs to a control: it is drawn
        /// (and takes the mouse) above that control, even when the control sits in a dialog.
        /// </summary>
        internal FigureElement Opener { get; set; }

        /// <summary>The elements it hosted that left the figure with it (see <see cref="AtlasPlot.Placement.Host"/>).</summary>
        internal List<FigureElement> Hosted { get; } = new List<FigureElement>();

        /// <summary>
        /// Adds <paramref name="element"/> at <paramref name="placement"/> (hosted by this one) to this element's figure,
        /// or, before this element is in a figure (an axes in a dialog not shown yet), when it joins one.
        /// </summary>
        internal T AddHosted<T>(T element, Placement placement) where T : FigureElement
        {
            element.Placement = placement;
            if (Figure != null) return Figure.Add(element, placement);
            if (!Hosted.Contains(element)) Hosted.Add(element);
            return element;
        }

        /// <summary>The z-order of a popup: 1000, or above its <see cref="Opener"/> when that one is higher (in a dialog).</summary>
        internal int PopupZIndex { get { return Opener == null || Opener == this ? 1000 : Math.Max(1000, Opener.ZIndex + 1); } }

        /// <summary>
        /// Pixels around the element's rectangle that its drawing may cover, such as a shadow or a focus ring: it is
        /// clipped to its rectangle grown by them (and still to the viewport of its containers). Input uses the rectangle.
        /// </summary>
        protected internal virtual float InkOverflow { get { return 0; } }

        /// <summary>
        /// Tells the figure that this element looks different (a label whose text you changed, a control of your own
        /// whose hover state changed): the controls draw a frame that redraws this element and what overlaps it, and keep
        /// the rest of the figure as it was. A change that is not followed by this call, a <see cref="AtlasPlot.Figure.Invalidate()"/>
        /// or a redraw the input asked for (an <see cref="Interactivity.InputResult"/> with
        /// <see cref="Interactivity.InputResult.NeedsRedraw"/>) is not seen until the next frame that draws everything.
        /// </summary>
        public void Invalidate()
        {
            OnInvalidating();
            Figure figure = Figure;
            if (figure != null) figure.Invalidate(this);
        }

        /// <summary>
        /// Whether it may look different when the user moves the view of an axes (a view cube, a status bar with coordinates):
        /// it is then drawn again with that axes. Elements of your own do; the library's say so.
        /// </summary>
        internal virtual bool FollowsViews { get { return !(this is Axes) && GetType().Assembly != typeof(FigureElement).Assembly; } }

        /// <summary>It was told that it changed: what it keeps from one frame to the next is to be made again.</summary>
        internal virtual void OnInvalidating() { }

        /// <summary>
        /// Sets the field of a property and, if the value changed, calls <see cref="Invalidate"/>: what the properties of
        /// the library's elements do, so a change made from code shows without a refresh. Returns true if it changed.
        /// Use it in the setters of your own elements; an object changed inside (a style's color, the items of a list)
        /// is not seen: call <see cref="Invalidate"/> after.
        /// </summary>
        protected bool SetProperty<T>(ref T field, T value, [CallerMemberName] string propertyName = null)
        {
            if (EqualityComparer<T>.Default.Equals(field, value)) return false;
            field = value;
            Invalidate();
            RaisePropertyChanged(propertyName);
            return true;
        }

        /// <summary>
        /// Raised when a property changed (<see cref="SetProperty{T}"/>, or <see cref="RaisePropertyChanged"/>): a binding
        /// follows the element through it, as it follows an object of yours.
        /// </summary>
        public event PropertyChangedEventHandler PropertyChanged;

        /// <summary>Raises <see cref="PropertyChanged"/> for <paramref name="propertyName"/>.</summary>
        protected void RaisePropertyChanged([CallerMemberName] string propertyName = null)
        {
            PropertyChangedEventHandler handler = PropertyChanged;
            if (handler != null) handler(this, new PropertyChangedEventArgs(propertyName));
        }

        // ---- the name and the data ----

        /// <summary>
        /// A name for the element: <see cref="AtlasPlot.Figure.FindName"/> finds it, and a binding names it as its source
        /// (<see cref="Controls.Binding.ElementName"/>), as Avalonia's <c>Name</c> (<c>x:Name</c>).
        /// </summary>
        public string Name { get { return name; } set { SetProperty(ref name, value); } }
        private string name;

        /// <summary>
        /// The menu it opens, as Avalonia's ContextMenu: on a right click, with the menu key, or with Shift+F10 while it
        /// has the keyboard (then beside it). An axes shows it instead of its own menu. Null (the default): a control
        /// passes the click to the first container around it that has one; an axes shows its own menu, and a text field
        /// what it showed before. Its items take the element's <see cref="DataContext"/>.
        /// </summary>
        public Controls.ContextMenu ContextMenu { get { return contextMenu; } set { SetProperty(ref contextMenu, value); } }
        private Controls.ContextMenu contextMenu;

        /// <summary>
        /// The element whose <see cref="ContextMenu"/> a right click on this one opens: itself, or the first container
        /// around it with one; null where an axes or a text field, which have menus of their own, comes first.
        /// </summary>
        internal FigureElement ContextMenuOwner { get { return ContextMenuOwnerAt(null); } }

        /// <summary>
        /// The same, for a right click at <paramref name="pixel"/>: none where an element on the way has a menu of its own
        /// there (a tab, the header of a list, an embedded figure).
        /// </summary>
        internal FigureElement ContextMenuOwnerAt(ScottPlot.Pixel? pixel)
        {
            for (FigureElement e = this; e != null; e = e.RoutingParent)
            {
                if (e.ContextMenu != null) return e;
                if (e is Axes || e is Controls.TextBox || e is Controls.TextArea || e is Controls.ContextMenu || e is Controls.FigurePresenter) return null;
                if (pixel.HasValue && e.HasOwnMenuAt(pixel.Value)) return null;
            }
            return null;
        }

        /// <summary>True where a right click at <paramref name="pixel"/> opens a menu of its own (a tab's, a column header's).</summary>
        internal virtual bool HasOwnMenuAt(ScottPlot.Pixel pixel) { return false; }

        private object dataContext;
        private bool dataContextSet;

        /// <summary>
        /// The object its bindings read from when they name no source, as Avalonia's DataContext: set on an element, it is
        /// the data context of the elements inside it (the children of a panel, the controls of a dialog) that have none of
        /// their own; not set, it is the container's, then the figure's (<see cref="AtlasPlot.Figure.DataContext"/>).
        /// Changing it rebinds them all.
        /// </summary>
        public object DataContext
        {
            get
            {
                if (dataContextSet) return dataContext;
                // a menu opened by a control: the control's
                FigureElement parent = RoutingParent ?? (this is Controls.ContextMenu ? Opener : null);
                if (parent != null) return parent.DataContext;
                return Figure != null ? Figure.DataContext : null;
            }
            set
            {
                if (dataContextSet && ReferenceEquals(dataContext, value)) return;
                dataContext = value;
                dataContextSet = true;
                NotifyDataContextChanged();
            }
        }

        /// <summary>Forgets the data context set on it: it takes its container's (or the figure's) again.</summary>
        public void ClearDataContext()
        {
            if (!dataContextSet) return;
            dataContext = null;
            dataContextSet = false;
            NotifyDataContextChanged();
        }

        /// <summary>True if a data context was set on it (not taken from a container).</summary>
        public bool HasOwnDataContext { get { return dataContextSet; } }

        /// <summary>Raised when its <see cref="DataContext"/> changed: set on it, on a container above it, or on the figure.</summary>
        public event EventHandler DataContextChanged;

        // the data context changed here: the elements inside that take it hear it too
        internal void NotifyDataContextChanged()
        {
            EventHandler handler = DataContextChanged;
            if (handler != null) handler(this, EventArgs.Empty);
            RaisePropertyChanged(nameof(DataContext));
            Figure figure = Figure;
            if (figure == null) return;
            foreach (FigureElement e in figure.Elements.ToArray())
                if (e != this && !e.dataContextSet && e.RoutingParent == this) e.NotifyDataContextChanged();
        }

        /// <summary>
        /// Raises <paramref name="handler"/> (when someone listens) after a change of this element, and asks for a frame:
        /// of the whole figure when there was a handler, since your code may change anything, else of this element.
        /// </summary>
        protected void RaiseChanged(EventHandler handler)
        {
            if (handler != null) handler(this, EventArgs.Empty);
            InvalidateAfter(handler);
        }

        /// <summary>After an event of this element: the whole figure when it had a handler, else this element.</summary>
        internal void InvalidateAfter(Delegate handler)
        {
            Figure figure = Figure;
            if (figure == null) return;
            if (handler != null) figure.Invalidate();
            else figure.Invalidate(this);
        }

        /// <summary>Hidden elements are neither drawn nor hit by the mouse.</summary>
        public bool IsVisible { get { return isVisible; } set { if (SetProperty(ref isVisible, value)) RefreshErrorsAbove(); } }

        // hidden or disabled, shown or enabled again: the errors in it count or no longer count for the panels around it
        internal void RefreshErrorsAbove()
        {
            for (FigureElement e = this; e != null; e = e.RoutingParent)
            {
                var container = e as ContainerElement;
                if (container != null) container.RefreshHasErrors();
            }
        }

        /// <summary>True while it and every panel around it are visible and enabled: what Validate checks and HasErrors counts.</summary>
        internal bool IsCheckedForErrors
        {
            get
            {
                for (FigureElement e = this; e != null; e = e.RoutingParent)
                {
                    if (!e.IsVisible) return false;
                    var control = e as Controls.Control;
                    if (control != null && !control.IsEnabled) return false;
                    var tab = e as Controls.TabItem;
                    if (tab != null && !tab.IsEnabled) return false;
                }
                return true;
            }
        }
        private bool isVisible = true;

        /// <summary>
        /// False: the element is drawn on screen but left out of what is saved (PNG, JPEG, SVG and PDF files, the image
        /// copied to the clipboard) and of the frames of exported videos. The rest of the figure keeps its place, as on
        /// screen. The elements in a container that is not exported are not exported either. True by default; false for
        /// the animation player bar, tooltips, toasts and popup menus.
        /// </summary>
        public bool IsExported { get { return isExported; } set { SetProperty(ref isExported, value); } }
        private bool isExported = true;

        /// <summary>False when this element or a container it is in is not exported (<see cref="IsExported"/>).</summary>
        internal bool IsExportedWithContainers
        {
            get
            {
                for (FigureElement e = this; e != null; )
                {
                    if (!e.IsExported) return false;
                    FigureElement next = e.Parent;
                    if (next == e) break;
                    e = next;
                }
                return true;
            }
        }

        #region Theme

        private HashSet<string> byHand;   // the themed properties the user set
        private bool applyingTheme;

        /// <summary>The theme it got its look from, or null.</summary>
        internal Theme AppliedTheme { get; set; }

        /// <summary>Called by a themed property (a style, a color) when it is set: from now on a theme leaves it alone.</summary>
        internal void SetByHand(string property)
        {
            if (applyingTheme) return;
            if (byHand == null) byHand = new HashSet<string>();
            byHand.Add(property);
        }

        internal bool IsSetByHand(string property) { return byHand != null && byHand.Contains(property); }

        /// <summary>What was set until now is the element's default look (a constructor's choice), which a theme may change.</summary>
        internal void LooksDefault() { byHand = null; }

        internal void WithTheme(Action set)
        {
            applyingTheme = true;
            try { set(); }
            finally { applyingTheme = false; }
        }

        #endregion

        #region Keyboard focus

        private bool? focusable;
        private bool focusRaised;

        /// <summary>True for the kinds of element that take the keyboard focus unless told otherwise (most controls).</summary>
        protected virtual bool FocusableByDefault { get { return false; } }

        /// <summary>
        /// True if the element can have the keyboard focus: Tab reaches it, a click gives it the focus, and the keys go
        /// to it wherever the mouse is. True for the controls the user can change; false for axes, labels and panels.
        /// </summary>
        public bool Focusable { get { return focusable ?? FocusableByDefault; } set { focusable = value; } }

        /// <summary>
        /// Its turn when Tab moves through its container (or the figure): lower first, and in the order the elements were
        /// added when equal (all 0 by default). Negative: Tab skips it, a click still gives it the focus.
        /// </summary>
        public int TabIndex { get; set; }

        /// <summary>False: Tab skips it; a click still gives it the focus.</summary>
        public bool IsTabStop { get; set; } = true;

        /// <summary>True while it has the keyboard focus.</summary>
        public bool IsFocused
        {
            get
            {
                Figure figure = Figure;   // once: another thread may take the element out of its figure meanwhile
                return figure != null && figure.Input.KeyboardFocus == this;
            }
        }

        // ---- routed events ----

        private sealed class Handler
        {
            public Delegate Callback;
            public bool HandledEventsToo;
        }

        private Dictionary<RoutedEvent, List<Handler>> handlers;

        /// <summary>
        /// Listens to <paramref name="routedEvent"/> on this element: raised on it, or on an element inside it (a
        /// child of a panel, a control in a dialog). With <paramref name="handledEventsToo"/>, also after a handler
        /// below set <see cref="RoutedEventArgs.Handled"/>.
        /// </summary>
        public void AddHandler<TEventArgs>(RoutedEvent<TEventArgs> routedEvent, EventHandler<TEventArgs> handler, bool handledEventsToo = false)
            where TEventArgs : RoutedEventArgs
        {
            if (routedEvent == null || handler == null) return;
            if (handlers == null) handlers = new Dictionary<RoutedEvent, List<Handler>>();
            List<Handler> list;
            if (!handlers.TryGetValue(routedEvent, out list)) handlers[routedEvent] = list = new List<Handler>();
            list.Add(new Handler { Callback = handler, HandledEventsToo = handledEventsToo });
        }

        /// <summary>Stops listening with <paramref name="handler"/>.</summary>
        public void RemoveHandler<TEventArgs>(RoutedEvent<TEventArgs> routedEvent, EventHandler<TEventArgs> handler)
            where TEventArgs : RoutedEventArgs
        {
            List<Handler> list;
            if (handlers == null || routedEvent == null || !handlers.TryGetValue(routedEvent, out list)) return;
            int i = list.FindIndex(h => Equals(h.Callback, handler));
            if (i >= 0) list.RemoveAt(i);
        }

        /// <summary>
        /// Raises <paramref name="e"/> (its <see cref="RoutedEventArgs.RoutedEvent"/>) on this element, then on the
        /// containers above it until a handler sets <see cref="RoutedEventArgs.Handled"/>. When someone heard it, the
        /// whole figure is drawn again, since a handler may change anything.
        /// </summary>
        public void RaiseEvent(RoutedEventArgs e)
        {
            if (e == null || e.RoutedEvent == null) return;
            if (e.Source == null) e.Source = this;
            bool heard = false;
            for (FigureElement element = this; element != null; element = element.RoutingParent)
                heard |= element.InvokeHandlers(e);
            if (heard && Figure != null) Figure.Invalidate();
        }

        /// <summary>True if this element or a container above it listens to <paramref name="routedEvent"/>.</summary>
        internal bool HasRoute(RoutedEvent routedEvent)
        {
            for (FigureElement element = this; element != null; element = element.RoutingParent)
            {
                List<Handler> list;
                if (element.handlers != null && element.handlers.TryGetValue(routedEvent, out list) && list.Count > 0) return true;
            }
            return false;
        }

        // a routed event goes from an element to the container holding it, or to the element hosting it
        internal FigureElement RoutingParent
        {
            get
            {
                FigureElement parent = Parent;
                if (parent != null) return parent;
                return Placement != null && Placement.Host != this ? Placement.Host : null;
            }
        }

        private bool InvokeHandlers(RoutedEventArgs e)
        {
            List<Handler> list;
            if (handlers == null || !handlers.TryGetValue(e.RoutedEvent, out list) || list.Count == 0) return false;
            bool heard = false;
            foreach (Handler h in list.ToArray())
            {
                if (e.Handled && !h.HandledEventsToo) continue;
                h.Callback.DynamicInvoke(this, e);
                heard = true;
            }
            return heard;
        }

        /// <summary>True if it takes drops (<see cref="DragDrop.SetAllowDrop"/>).</summary>
        internal bool AllowDrop { get; set; }

        /// <summary>
        /// What the element does itself when a drag is over it, after the handlers of <see cref="DragDrop.DragOverEvent"/>
        /// that did not handle it: a list shows where the rows would go. It sets <see cref="DragEventArgs.DragEffects"/>.
        /// </summary>
        protected internal virtual void OnDragOver(DragEventArgs e) { }

        /// <summary>
        /// What the element does itself with a drop, after the handlers of <see cref="DragDrop.DropEvent"/> that did not
        /// handle it: a list inserts the rows dropped. It sets <see cref="DragEventArgs.DragEffects"/> to what it did.
        /// </summary>
        protected internal virtual void OnDrop(DragEventArgs e) { }

        /// <summary>The drag over it ended (left, dropped or cancelled): what <see cref="OnDragOver"/> showed goes.</summary>
        protected internal virtual void OnDragLeave() { }

        /// <summary>A button went down over the element (the containers above it hear it too).</summary>
        public static readonly RoutedEvent<PointerPressedEventArgs> PointerPressedEvent = new RoutedEvent<PointerPressedEventArgs>("PointerPressed", typeof(FigureElement));

        /// <summary>The pointer moved over the element, or anywhere while a button pressed on it is held.</summary>
        public static readonly RoutedEvent<PointerEventArgs> PointerMovedEvent = new RoutedEvent<PointerEventArgs>("PointerMoved", typeof(FigureElement));

        /// <summary>A button pressed on the element went up, wherever the pointer is.</summary>
        public static readonly RoutedEvent<PointerReleasedEventArgs> PointerReleasedEvent = new RoutedEvent<PointerReleasedEventArgs>("PointerReleased", typeof(FigureElement));

        /// <summary>
        /// A button went down over the element, or over an element inside it. Setting <see cref="RoutedEventArgs.Handled"/>
        /// keeps the press from the element itself and from the gestures; the element pressed gets the moves and the
        /// release that follow, wherever the pointer goes. Starting a drag (<see cref="DragDrop.DoDragDrop"/>) is done here
        /// or in <see cref="PointerMoved"/>.
        /// </summary>
        public event EventHandler<PointerPressedEventArgs> PointerPressed
        {
            add { AddHandler(PointerPressedEvent, value); }
            remove { RemoveHandler(PointerPressedEvent, value); }
        }

        /// <summary>The pointer moved over the element, or anywhere while a button pressed on it is held.</summary>
        public event EventHandler<PointerEventArgs> PointerMoved
        {
            add { AddHandler(PointerMovedEvent, value); }
            remove { RemoveHandler(PointerMovedEvent, value); }
        }

        /// <summary>A button pressed on the element went up.</summary>
        public event EventHandler<PointerReleasedEventArgs> PointerReleased
        {
            add { AddHandler(PointerReleasedEvent, value); }
            remove { RemoveHandler(PointerReleasedEvent, value); }
        }

        /// <summary>Raised when it gets the keyboard focus.</summary>
        public event EventHandler GotFocus;

        /// <summary>Raised when it loses the keyboard focus.</summary>
        public event EventHandler LostFocus;

        /// <summary>Gives it the keyboard focus (nothing for an element that takes no input, or a disabled control).</summary>
        public void Focus()
        {
            var input = this as Interactivity.IInputElement;
            if (Figure == null || input == null || !CanTakeFocus) return;
            Figure.Input.KeyboardFocus = input;
        }

        /// <summary>Lets the keyboard focus go, if it has it.</summary>
        public void Unfocus()
        {
            if (IsFocused) Figure.Input.KeyboardFocus = null;
            RaiseLostFocus();
        }

        /// <summary>False while it cannot have the focus (a disabled control).</summary>
        internal virtual bool CanTakeFocus { get { return true; } }

        /// <summary>True for an element that wants every key while it has the focus (text being edited): no shortcut runs.</summary>
        internal virtual bool TakesAllKeys { get { return !Focusable; } }

        /// <summary>
        /// Writes what was typed in it as leaving it would (its bindings, the cell it edits), keeping the keyboard and the caret:
        /// a shortcut is about to run a command (Ctrl+S saves what is on the screen).
        /// </summary>
        internal virtual void CommitTyped() { }

        /// <summary>True for an element that uses Tab itself.</summary>
        internal virtual bool TakesTab { get { return false; } }

        /// <summary>How many stops Tab makes in it (a dialog: one per button).</summary>
        internal virtual int FocusParts { get { return 1; } }

        /// <summary>The stop Tab is at, of <see cref="FocusParts"/>.</summary>
        internal virtual int FocusPart { get { return 0; } set { } }

        /// <summary>What the focus ring goes around, for an element drawn in <paramref name="rect"/>; empty: it draws its own.</summary>
        internal virtual PixelRect FocusRing(PixelRect rect) { return rect; }

        internal void RaiseGotFocus()
        {
            if (focusRaised) return;
            focusRaised = true;
            OnFocusChanged(true);
            EventHandler handler = GotFocus;
            if (handler != null) handler(this, EventArgs.Empty);
        }

        internal void RaiseLostFocus()
        {
            if (!focusRaised) return;
            focusRaised = false;
            OnFocusChanged(false);
            var control = this as Controls.Control;
            if (control != null) control.LeftByFocus();   // touched: its errors show
            EventHandler handler = LostFocus;
            if (handler != null) handler(this, EventArgs.Empty);
        }

        /// <summary>Called when it gets or loses the keyboard focus, before the events.</summary>
        internal virtual void OnFocusChanged(bool focused) { }

        #endregion

        #region Screen readers

        internal string AutomationName { get; set; }
        internal string AutomationHelpText { get; set; }
        private Automation.AutomationPeer automationPeer;

        /// <summary>What a screen reader is told of it.</summary>
        internal Automation.AutomationPeer AutomationPeer
        {
            get { return automationPeer ?? (automationPeer = OnCreateAutomationPeer() ?? new Automation.AutomationPeer(this)); }
        }

        /// <summary>
        /// Makes what describes the element to a screen reader, once: override it in an element of your own to say what it is
        /// and what its value is (see <see cref="Automation.AutomationPeer"/>).
        /// </summary>
        protected virtual Automation.AutomationPeer OnCreateAutomationPeer() { return new Automation.AutomationPeer(this); }

        #endregion

        /// <summary>False for elements the mouse goes through (overlays), so the element under them gets the input.</summary>
        public virtual bool IsHitTestVisible { get { return true; } }

        /// <summary>The rectangle the element occupied at the last layout of its figure, in figure pixels.</summary>
        public PixelRect LastRect { get; internal set; }

        /// <inheritdoc/>
        public override string ToString()
        {
            return GetType().Name + " (z " + ZIndex + ")";
        }
    }
}
