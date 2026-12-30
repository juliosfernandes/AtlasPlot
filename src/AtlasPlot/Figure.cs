using System;
using System.Threading;
using System.Collections.Generic;
using System.Linq;
using Color = ScottPlot.Color;
using Colors = ScottPlot.Colors;
using Pixel = ScottPlot.Pixel;
using PixelRect = ScottPlot.PixelRect;

namespace AtlasPlot
{
    /// <summary>
    /// A figure: what a control displays or an image file holds, after matplotlib's Figure. It holds any number of
    /// <see cref="FigureElement"/>s: axes (2D, 3D, polar, ...), overlays and controls, each placed in a grid cell, a
    /// rectangle of the figure or an inset of another element, and drawn in z-order.
    /// </summary>
    public class Figure
    {
        private IReadOnlyList<ElementLayout> lastLayout = new ElementLayout[0];

        /// <summary>The visible elements of the last <see cref="Layout"/>, back to front.</summary>
        internal IReadOnlyList<ElementLayout> LastLayout { get { return lastLayout; } }

        // never changed in place: a change puts a new list here, so that a frame being drawn (or a loop over Elements)
        // goes on with the one it started with while another thread adds and removes
        private volatile List<FigureElement> elements = new List<FigureElement>();
        private readonly object elementsLock = new object();

        private bool Include(FigureElement element)
        {
            lock (elementsLock)
            {
                if (elements.Contains(element)) return false;
                elements = new List<FigureElement>(elements) { element };
                return true;
            }
        }

        private bool Exclude(FigureElement element)
        {
            lock (elementsLock)
            {
                if (!elements.Contains(element)) return false;
                var rest = new List<FigureElement>(elements);
                rest.Remove(element);
                elements = rest;
                return true;
            }
        }

        private readonly object damageLock = new object();
        private bool damagedAll = true;
        private readonly HashSet<FigureElement> damaged = new HashSet<FigureElement>();
        private int deferred;

        /// <summary>
        /// True (the default): when only some elements changed (<see cref="FigureElement.Invalidate"/>), the controls
        /// redraw those elements and what overlaps them over the frame they kept, and replay the others from what they
        /// recorded. False: every frame draws the whole figure again.
        /// </summary>
        public bool PartialRedraws { get; set; } = true;

        /// <summary>Raised when something asked for a new frame: an element changed, or the whole figure did.</summary>
        internal event EventHandler Invalidated;

        /// <summary>
        /// Tells the controls that show this figure that anything in it may have changed: the next frame draws all of
        /// it again. A control's <c>Refresh</c> does the same.
        /// </summary>
        public void Invalidate()
        {
            ContentChanged();
            InvalidateFrame();
        }

        /// <summary>Draws the whole figure again, the same things in it as far as the library knows.</summary>
        internal void InvalidateFrame()
        {
            InvalidateAll();
            RaiseInvalidated();
        }

        /// <summary>The application said that anything may have changed: what the elements keep is to be made again.</summary>
        internal void ContentChanged() { System.Threading.Interlocked.Increment(ref contentVersion); }

        /// <summary>Counts the calls of <see cref="ContentChanged"/>.</summary>
        internal int ContentVersion { get { return contentVersion; } }
        private int contentVersion;

        /// <summary>Marks the whole figure as changed, without asking for a frame.</summary>
        internal void InvalidateAll()
        {
            lock (damageLock)
            {
                damagedAll = true;
                damaged.Clear();
                DamageVersion++;
            }
        }

        /// <summary>Counts the changes recorded, so a host sees whether the input changed something.</summary>
        internal int DamageVersion { get; private set; }

        /// <summary>Marks <paramref name="element"/> as changed and asks for a frame.</summary>
        internal void Invalidate(FigureElement element)
        {
            lock (damageLock)
            {
                if (!damagedAll) damaged.Add(element);
                DamageVersion++;
            }
            RaiseInvalidated();
        }

        /// <summary>
        /// A gesture moved the view of <paramref name="axes"/>: it is drawn again, with the elements that show the view of an axes
        /// (<see cref="FigureElement.FollowsViews"/>); the axes linked to it are found when the frame is drawn.
        /// </summary>
        internal void InvalidateView(Axes axes)
        {
            lock (damageLock)
            {
                if (!damagedAll)
                {
                    damaged.Add(axes);
                    foreach (FigureElement e in elements) if (e.IsVisible && e.FollowsViews) damaged.Add(e);
                }
                DamageVersion++;
            }
            RaiseInvalidated();
        }

        /// <summary>While on (the input being processed), changes are only recorded: the host asks for the frame after.</summary>
        internal void DeferInvalidated(bool on)
        {
            lock (damageLock) deferred += on ? 1 : -1;
        }

        /// <summary>True if something changed since the last <see cref="TakeDamage"/>.</summary>
        internal bool HasDamage
        {
            get { lock (damageLock) return damagedAll || damaged.Count > 0; }
        }

        /// <summary>What changed since the last frame, for tests: "all", or the types of the elements.</summary>
        internal string DescribeDamage()
        {
            lock (damageLock)
                return damagedAll ? "all" : string.Join(", ", damaged.Select(e => e.GetType().Name));
        }

        /// <summary>What changed since the last call, and forgets it.</summary>
        internal Skia.FrameDamage TakeDamage()
        {
            lock (damageLock)
            {
                Skia.FrameDamage damage = damagedAll || !PartialRedraws ? Skia.FrameDamage.All
                    : damaged.Count == 0 ? Skia.FrameDamage.None
                    : new Skia.FrameDamage(new HashSet<FigureElement>(damaged));
                damagedAll = false;
                damaged.Clear();
                return damage;
            }
        }

        /// <summary>
        /// Draws the whole figure again, asking for the frame now even while the input is processed: before code of the
        /// application runs, which may open a dialog (the control paints meanwhile) or fail.
        /// </summary>
        internal void InvalidateFrameNow()
        {
            InvalidateAll();
            EventHandler handler = Invalidated;
            if (handler != null) handler(this, EventArgs.Empty);
        }

        private void RaiseInvalidated()
        {
            lock (damageLock) if (deferred > 0) return;
            EventHandler handler = Invalidated;
            if (handler != null) handler(this, EventArgs.Empty);
        }

        // ---- what could not be drawn ----

        /// <summary>
        /// Raised when an element, or a plottable of an axes, throws while it is drawn. The rest of the figure is drawn, and a
        /// note is shown in its place. Raised on the thread that draws, once for each error: again only when
        /// the message changes, or after it was drawn well in between. Without a handler the error is written to
        /// <see cref="System.Diagnostics.Trace"/>, and saving the figure (<c>SavePng</c>, <c>SaveSvg</c>, a video) throws it,
        /// so that no file is saved with something missing unnoticed.
        /// </summary>
        public event EventHandler<RenderFailedEventArgs> RenderFailed;

        /// <summary>More than 0 while the figure is drawn to be saved.</summary>
        internal int Saving;

        // the messages of a control's errors take the bottom of its room, wrapped at its width: the control is the rest. Room
        // its container did not keep for them (a fixed place) is not taken: the messages go in a tip, with an icon
        private PixelRect MakeRoomForErrors(FigureElement e, PixelRect rect)
        {
            var control = e as Controls.Control;
            if (control == null) return rect;
            var text = e as Controls.TextBlock;
            if (text != null && text.WantsAnotherHeight(rect.Width)) LayoutAgain = true;   // wrapped at another width than it was measured at
            float band = control.ErrorBand(rect.Width);
            float reserved = e.ReservedBandPass == LayoutPass ? e.ReservedBand : 0;
            if (band > 0 && reserved > 0 && Math.Abs(band - reserved) > 0.5f) LayoutAgain = true;   // measured at another width: once more
            float taken = band <= 0 ? 0 : reserved > 0 ? Math.Min(band, reserved) : 0;
            if (taken > 0 && rect.Height - taken < 12) taken = 0;
            bool noRoom = band > 0 && taken <= 0;
            if (control.MessageHasNoRoom != noRoom) { control.MessageHasNoRoom = noRoom; control.Invalidate(); }
            e.ErrorBandHeight = taken;
            return taken > 0 ? new PixelRect(rect.Left, rect.Right, rect.Bottom - taken, rect.Top) : rect;
        }

        private object lastErrorTip;

        /// <summary>A frame when the tip of an error to show changed (the pointer came to an error, or left it).</summary>
        internal void CheckErrorTip()
        {
            ScottPlot.PixelRect target;
            List<string> messages;
            string font;
            object key;
            object now = Controls.ValidationPainter.TipNow(this, out target, out messages, out font, out key) ? key : null;
            if (Equals(now, lastErrorTip)) return;
            lastErrorTip = now;
            InvalidateFrame();
        }

        /// <summary>The controls (and lists, for their cells) that have errors now: their tips and their messages.</summary>
        internal readonly HashSet<Controls.Control> ErrorElements = new HashSet<Controls.Control>();

        /// <summary>
        /// How the control that shows the figure opens a link (an Avalonia view: its launcher; a page: a new tab); null: the
        /// system's browser or mail program. True when it was opened.
        /// </summary>
        internal Func<Uri, bool> UriLauncher;

        /// <summary>Opens <paramref name="uri"/> as the control that shows the figure does, or with the system's program for it.</summary>
        internal bool LaunchUri(Uri uri)
        {
            Func<Uri, bool> launcher = UriLauncher;
            if (launcher != null) return launcher(uri);
            try
            {
                using (System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true })) { }
                return true;
            }
            catch (Exception) { return false; }   // no browser, no mail program
        }

        // --- the thread that shows the figure -------------------------------------------------------------------------
        // Lists and choices made of a collection change their rows on that thread alone. It is the thread of the control
        // that hosts the figure (its timer, FigureHost.Tick), else the last thread that drew it or made its rows; never one
        // that draws it for an export (a picture, a video) or that only built it.

        [ThreadStatic] private static int drawingForExport;
        private int showingThread;   // read and written with Volatile and Interlocked: several threads look at it
        private int shownByHost;
        private SynchronizationContext showingContext;
        private int frameWantedElsewhere;
        private readonly System.Collections.Concurrent.ConcurrentQueue<Action> showingThreadWork = new System.Collections.Concurrent.ConcurrentQueue<Action>();

        /// <summary>This thread draws for an export while the scope lasts: it never becomes the thread that shows the figure.</summary>
        internal static IDisposable DrawingForExport()
        {
            drawingForExport++;
            return new ExportScope();
        }

        private sealed class ExportScope : IDisposable
        {
            private bool done;
            public void Dispose() { if (!done) { done = true; drawingForExport--; } }
        }

        /// <summary>The control that hosts the figure is on this thread (called by its timer): it is the thread that shows it.</summary>
        internal void ShownByHost()
        {
            int id = Thread.CurrentThread.ManagedThreadId;
            SynchronizationContext context = SynchronizationContext.Current;
            if (id != Volatile.Read(ref showingThread)) Volatile.Write(ref showingContext, context);
            else if (context != null) Volatile.Write(ref showingContext, context);   // a context that came after: used from now on
            Volatile.Write(ref showingThread, id);
            Volatile.Write(ref shownByHost, 1);
            // what other threads left for this one (a drawing on a render thread: the objects of its rows to listen to)
            Action work;
            while (showingThreadWork.TryDequeue(out work)) work();
        }

        /// <summary>
        /// From any thread: <paramref name="work"/> done on the thread that shows the figure, at the host's next tick (a frame is
        /// asked for). Without a host it waits for one.
        /// </summary>
        internal void PostToShowingThread(Action work)
        {
            showingThreadWork.Enqueue(work);
            RequestFrameFromAnyThread();
        }

        /// <summary>
        /// Called on the thread that draws the figure or makes rows of it: true when it is the thread that shows it. With no
        /// host yet, a thread that draws (not for an export) becomes that thread.
        /// </summary>
        internal bool ClaimShowingThread()
        {
            int id = Thread.CurrentThread.ManagedThreadId;
            int owner = Volatile.Read(ref showingThread);
            if (id == owner)
            {
                if (Volatile.Read(ref showingContext) == null) Volatile.Write(ref showingContext, SynchronizationContext.Current);
                return true;
            }
            if (drawingForExport > 0 || Volatile.Read(ref shownByHost) == 1) return false;
            // one thread at a time takes it: two drawing at once before any host, only one wins
            if (Interlocked.CompareExchange(ref showingThread, id, owner) != owner) return Volatile.Read(ref showingThread) == id;
            Volatile.Write(ref showingContext, SynchronizationContext.Current);
            return true;
        }

        /// <summary>A thread that built the figure: the thread that shows it until one draws it.</summary>
        internal void ClaimShowingThreadIfNone()
        {
            if (Volatile.Read(ref showingThread) == 0 && drawingForExport == 0) ClaimShowingThread();
        }

        /// <summary>True on the thread that shows the figure (none known yet: true).</summary>
        internal bool OnShowingThread
        {
            get { int owner = Volatile.Read(ref showingThread); return owner == 0 ? drawingForExport == 0 : Thread.CurrentThread.ManagedThreadId == owner; }
        }

        /// <summary>The synchronization context of the thread that shows the figure, or null.</summary>
        internal SynchronizationContext ShowingContext { get { return Volatile.Read(ref showingContext); } }

        /// <summary>
        /// From any thread: a frame wanted, asked of the host from its own thread at its next tick (nothing that draws runs here).
        /// </summary>
        internal void RequestFrameFromAnyThread() { Interlocked.Exchange(ref frameWantedElsewhere, 1); }

        /// <summary>True once after <see cref="RequestFrameFromAnyThread"/>.</summary>
        internal bool TakeFrameWantedElsewhere() { return Interlocked.Exchange(ref frameWantedElsewhere, 0) == 1; }

        private readonly System.Runtime.CompilerServices.ConditionalWeakTable<object, string> failures = new System.Runtime.CompilerServices.ConditionalWeakTable<object, string>();
        private volatile bool anyFailure;

        /// <summary>Tells that <paramref name="element"/> (or <paramref name="plottable"/> in it) threw as it was drawn; throws it again when it is not to be passed over.</summary>
        internal void OnRenderFailed(FigureElement element, object plottable, Exception exception)
        {
            EventHandler<RenderFailedEventArgs> handler = RenderFailed;
            if (handler == null && System.Threading.Volatile.Read(ref Saving) > 0) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(exception).Throw();
            object what = plottable ?? element;
            string text = exception.GetType().FullName + ": " + exception.Message, before;
            lock (failures)
            {
                if (failures.TryGetValue(what, out before))
                {
                    if (before == text) return;
                    failures.Remove(what);
                }
                failures.Add(what, text);
                anyFailure = true;
            }
            if (handler != null) handler(this, new RenderFailedEventArgs(element, plottable, exception));
            else System.Diagnostics.Trace.TraceError("AtlasPlot: " + what.GetType().Name + " could not be drawn: " + exception);
        }

        /// <summary>It was drawn: its next error is news.</summary>
        internal void OnRendered(object what)
        {
            if (anyFailure) lock (failures) failures.Remove(what);
        }

        /// <summary>Title drawn at the top of the figure, over all its axes. Empty: no title and no space for it.</summary>
        public string Title { get; set; } = "";

        /// <summary>Background color of the whole figure.</summary>
        public Color Background
        {
            get { return background; }
            set { background = value; backgroundByHand = true; }
        }

        private Color background = Colors.White;
        private bool backgroundByHand;
        private Theme theme;
        private object dataContext;

        /// <summary>
        /// The data context of the elements that have none of their own (<see cref="FigureElement.DataContext"/>), as a
        /// window's in Avalonia: <c>figure.DataContext = model</c> and every binding without a source reads the model.
        /// </summary>
        public object DataContext
        {
            get { return dataContext; }
            set
            {
                if (ReferenceEquals(dataContext, value)) return;
                dataContext = value;
                foreach (FigureElement e in elements.ToArray())
                    if (!e.HasOwnDataContext && e.RoutingParent == null) e.NotifyDataContextChanged();
            }
        }

        /// <summary>The element called <paramref name="name"/> (<see cref="FigureElement.Name"/>), or null.</summary>
        public FigureElement FindName(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            return elements.FirstOrDefault(e => e.Name == name);
        }

        /// <summary>
        /// The look of the whole figure: its background, its axes and its controls, those added later too. What you styled
        /// yourself (a control's style, a color, the background) keeps your style. Null (the default): every element has
        /// the look it was made with. Change a theme's values before setting it, or set it again after.
        /// </summary>
        public Theme Theme
        {
            get { return theme; }
            set { SetTheme(value, false); }
        }

        /// <summary>Sets the theme; with <paramref name="force"/>, over what was styled by hand until now.</summary>
        internal void SetTheme(Theme value, bool force)
        {
            theme = value;
            if (value == null) return;
            if (value.StylesAxes && !backgroundByHand) background = value.Background;
            Input.ApplyTheme(value, force);
            foreach (FigureElement e in elements.ToList()) value.ApplyTo(e, force);
            Invalidate();
        }

        /// <summary>
        /// The input processor of this figure, made with it: bindings, responses and events. Every control that shows the
        /// figure sends its mouse, touch and keyboard here, so what is set up on it works in all of them.
        /// </summary>
        public Interactivity.UserInputProcessor Input
        {
            get
            {
                if (input == null) input = new Interactivity.UserInputProcessor(this);
                return input;
            }
        }

        private Interactivity.UserInputProcessor input;

        /// <summary>
        /// Code the controls run right before each frame they draw, such as a simulation or a game; see
        /// <see cref="Animations.IFrameUpdate"/> and <c>figure.OnEachFrame(time =&gt; ...)</c>.
        /// </summary>
        public System.Collections.Generic.List<Animations.IFrameUpdate> FrameUpdates { get; } = new System.Collections.Generic.List<Animations.IFrameUpdate>();

        /// <summary>Empty space around the axes area, in pixels.</summary>
        public float Padding { get; set; } = 8;

        /// <summary>Height of the title band, in pixels, when there is a title.</summary>
        public float TitleHeight { get; set; } = 40;

        /// <summary>
        /// The window the figure is shown in, given by the control that shows it (WinForms, Avalonia), or null (a
        /// browser, an image): a <see cref="Controls.TitleBar"/> moves, minimizes, maximizes and closes it.
        /// </summary>
        public Interactivity.IFigureWindow Window { get; set; }

        /// <summary>
        /// Every element of the figure (axes, overlays, controls), in the order they were added: the list as it is now,
        /// which stays as it is when elements are added or removed. Any thread may add and remove elements.
        /// </summary>
        public IReadOnlyList<FigureElement> Elements { get { return elements; } }

        /// <summary>The axes of this figure, in the order they were added.</summary>
        public IReadOnlyList<Axes> Axes { get { return elements.OfType<Axes>().ToList(); } }

        /// <summary>Adds an element at its own <see cref="FigureElement.Placement"/> (by default, the whole figure).</summary>
        public T Add<T>(T element) where T : FigureElement
        {
            if (element == null) throw new ArgumentNullException(nameof(element));
            return Add(element, element.Placement ?? FigureRect.Full);
        }

        /// <summary>
        /// Adds an element at the given place: a grid cell, a <see cref="FigureRect"/>, an <see cref="InsetRect"/> or a
        /// <see cref="PixelPlacement"/>.
        /// </summary>
        public T Add<T>(T element, Placement placement) where T : FigureElement
        {
            if (element == null) throw new ArgumentNullException(nameof(element));
            if (placement == null) throw new ArgumentNullException(nameof(placement));
            if (element.Figure != null && element.Figure != this) throw new InvalidOperationException("this element already belongs to another figure");
            var inset = placement as InsetRect;
            if (inset != null && inset.Parent.Figure != this) throw new InvalidOperationException("an inset's parent must be in the same figure");
            element.Placement = placement;
            element.Figure = this;
            Include(element);
            InvalidateAll();
            var container = element as ContainerElement;
            if (container != null) container.AttachChildren(this);
            if (theme != null) theme.ApplyTo(element);
            element.OnAdded();
            // what left with it comes back (when nothing else was done with it meanwhile)
            List<FigureElement> hosted = element.Hosted.ToList();
            element.Hosted.Clear();
            foreach (FigureElement h in hosted)
                if (h.Figure == null && h.Placement != null && h.Placement.Host == element) Add(h, h.Placement);
            // in the figure, it takes its container's data context (or the figure's): its bindings read it
            if (!element.HasOwnDataContext) element.NotifyDataContextChanged();
            return element;
        }

        /// <summary>Removes an element, and the insets that sit in it.</summary>
        public bool Remove(FigureElement element)
        {
            if (element == null || !Exclude(element)) return false;
            element.Figure = null;
            InvalidateAll();
            // what it hosts leaves with it (insets, a view cube, a container's children) and comes back when it is added
            // again: a container's children as its children, the others remembered here
            foreach (FigureElement hosted in elements.Where(e => e.Placement != null && e.Placement.Host == element).ToList())
            {
                Remove(hosted);
                if (!(hosted.Placement is ContainerSlot) && !element.Hosted.Contains(hosted)) element.Hosted.Add(hosted);
            }
            return true;
        }

        /// <summary>Removes every element.</summary>
        public void Clear()
        {
            List<FigureElement> removed;
            lock (elementsLock)
            {
                removed = elements;
                elements = new List<FigureElement>();
            }
            foreach (FigureElement e in removed) e.Figure = null;
            InvalidateAll();
        }

        /// <summary>
        /// The root of a user interface that fills the figure (under its title, inside what is docked): usually a panel
        /// (<see cref="Controls.Grid"/>, <see cref="Controls.DockPanel"/>) with controls, axes and other panels in it, as the
        /// content of a window. Setting it takes the previous one out. Null (the default): none.
        /// </summary>
        public FigureElement Content
        {
            get { return content != null && content.Figure == this ? content : null; }
            set
            {
                FigureElement before = Content;
                if (before == value) return;
                if (before != null) Remove(before);
                content = value;
                if (value == null) return;
                if (value.Parent != null) value.Parent.Remove(value);
                Add(value, new ContentPlacement(this));
            }
        }

        private FigureElement content;

        private sealed class ContentPlacement : Placement
        {
            private readonly Figure figure;
            public ContentPlacement(Figure figure) { this.figure = figure; }

            public override PixelRect Resolve(PixelRect area, Func<FigureElement, PixelRect> rectOf)
            {
                PixelRect r = figure.ContentArea(figure.LastWidth, figure.LastHeight);
                float top = string.IsNullOrEmpty(figure.Title) ? 0 : figure.TitleHeight;
                return new PixelRect(r.Left, r.Right, r.Bottom, Math.Min(r.Bottom, r.Top + top));
            }

            public override PixelRect ResolveFor(FigureElement element, PixelRect area, Func<FigureElement, PixelRect> rectOf)
            {
                PixelRect r = Resolve(area, rectOf);
                return element != null ? element.PlaceIn(r) : r;
            }
        }

        /// <summary>A grid of <paramref name="rows"/> × <paramref name="columns"/> cells to place axes in (matplotlib's GridSpec).</summary>
        public GridSpec Grid(int rows, int columns)
        {
            return new GridSpec(rows, columns);
        }

        /// <summary>
        /// Creates <paramref name="rows"/> × <paramref name="columns"/> axes in a grid, like matplotlib's
        /// <c>plt.subplots</c>, with <paramref name="create"/> making each one. Returns them as [row, column].
        /// </summary>
        public T[,] Subplots<T>(int rows, int columns, Func<T> create) where T : Axes
        {
            GridSpec grid = Grid(rows, columns);
            var result = new T[rows, columns];
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < columns; c++)
                    result[r, c] = Add(create(), grid[r, c]);
            return result;
        }

        /// <summary>
        /// The area left for axes in a figure of the given size: what docked elements (<see cref="DockPlacement"/>)
        /// leave, inside the padding, under the title.
        /// </summary>
        public PixelRect AxesArea(float width, float height)
        {
            PixelRect content = ContentArea(width, height);
            float top = string.IsNullOrEmpty(Title) ? 0 : TitleHeight;
            return PrimitiveExtensions.Edges(content.Left, content.Top + top, content.Right, content.Bottom).Contract(Padding);
        }

        /// <summary>
        /// What docked elements (<see cref="DockPlacement"/>) leave of a figure of the given size: the title, the padding
        /// and the axes are inside it.
        /// </summary>
        public PixelRect ContentArea(float width, float height)
        {
            Dictionary<FigureElement, PixelRect> docked;
            return ArrangeDocked(width, height, out docked);
        }

        // the docked elements take their strips in the order they were added, each from what the others left
        private PixelRect ArrangeDocked(float width, float height, out Dictionary<FigureElement, PixelRect> docked)
        {
            docked = new Dictionary<FigureElement, PixelRect>();
            float left = 0, top = 0, right = width, bottom = height;
            foreach (FigureElement e in elements)
            {
                var dock = e.Placement as DockPlacement;
                if (dock == null) continue;
                bool across = dock.Side == Controls.Dock.Top || dock.Side == Controls.Dock.Bottom;
                float size = dock.Size;
                if (size <= 0 && e.HasWantedSize) size = across ? e.WantedSize().Height : e.WantedSize().Width;
                if (!e.IsVisible) size = 0;
                switch (dock.Side)
                {
                    case Controls.Dock.Top: size = Math.Min(size, bottom - top); docked[e] = new PixelRect(left, right, top + size, top); top += size; break;
                    case Controls.Dock.Bottom: size = Math.Min(size, bottom - top); docked[e] = new PixelRect(left, right, bottom, bottom - size); bottom -= size; break;
                    case Controls.Dock.Left: size = Math.Min(size, right - left); docked[e] = new PixelRect(left, left + size, bottom, top); left += size; break;
                    default: size = Math.Min(size, right - left); docked[e] = new PixelRect(right - size, right, bottom, top); right -= size; break;
                }
            }
            return new PixelRect(left, right, bottom, top);
        }

        /// <summary>
        /// Set by a host that shows the popups (<see cref="Controls.IPopup"/>) in windows of their own: the room a popup opened
        /// at a pixel has, in figure pixels (the screen there, usually larger than the figure). The frames then leave the
        /// popups out: the host draws each with <see cref="Skia.SkiaBackend.RenderPopup"/>. Null (the default): popups open in the figure.
        /// </summary>
        internal Func<Pixel, PixelRect> PopupArea { get; set; }

        /// <summary>Whether the host shows <paramref name="element"/> in a window of its own (<see cref="PopupArea"/>).</summary>
        internal bool ShowsOutside(FigureElement element) 
        {
            var popup = PopupArea == null ? null : element as Controls.IPopup;
            return popup != null && popup.IsPopup;
        }

        // the size of the last layout, for elements that fit themselves to the figure (a dialog on a phone)
        internal float LastWidth { get; private set; }

        internal float LastHeight { get; private set; }

        /// <summary>
        /// Places every visible element in a figure of the given size. Returns them back to front (z-order, then the
        /// order they were added), each with its rectangle, and stores the rectangle in <see cref="FigureElement.LastRect"/>.
        /// </summary>
        public IReadOnlyList<ElementLayout> Layout(float width, float height)
        {
            LayoutPass = nextPass = nextPass == int.MaxValue ? 1 : nextPass + 1;
            try
            {
                LayoutAgain = false;
                IReadOnlyList<ElementLayout> laid = Arrange(width, height);
                // a panel whose height depends on the width it gets (a WrapPanel) measured with another width: once more, a few
                // times at most (a WrapPanel in a WrapPanel settles one level a pass)
                for (int again = 0; again < 3 && LayoutAgain; again++)
                {
                    LayoutAgain = false;
                    LayoutPass = nextPass = nextPass == int.MaxValue ? 1 : nextPass + 1;
                    laid = Arrange(width, height);
                }
                return laid;
            }
            finally { LayoutPass = 0; LayoutAgain = false; }
        }

        private int nextPass;

        /// <summary>
        /// Set during a layout by an element that measured itself for a room other than the one it got (a WrapPanel, whose
        /// height depends on its width): the figure is laid out once more, with what it learned.
        /// </summary>
        internal bool LayoutAgain { get; set; }

        /// <summary>The number of the layout being done, so sizes are measured once in it; 0 out of a layout.</summary>
        internal int LayoutPass { get; private set; }

        private IReadOnlyList<ElementLayout> Arrange(float width, float height)
        {
            LastWidth = width;
            LastHeight = height;
            PixelRect area = AxesArea(width, height);
            Dictionary<FigureElement, PixelRect> docked;
            ArrangeDocked(width, height, out docked);
            var rects = docked.ToDictionary(d => d.Key, d => d.Key.PlaceIn(d.Value));
            var resolving = new HashSet<FigureElement>();
            Func<FigureElement, PixelRect> rectOf = null;
            rectOf = e =>
            {
                PixelRect rect;
                if (rects.TryGetValue(e, out rect)) return rect;
                if (!resolving.Add(e)) throw new InvalidOperationException("insets form a loop: " + e);
                rect = e.Placement.ResolveFor(e, area, rectOf);
                resolving.Remove(e);
                rects[e] = rect;
                return rect;
            };

            // a child of a container is shown while the container is, and clipped to its viewport; an element hosted
            // by another (an inset, a view cube in an axes) is shown with its host and clipped as the host is
            var visited = new Dictionary<FigureElement, bool>();
            Func<FigureElement, bool> shown = null;
            shown = e =>
            {
                bool known;
                if (visited.TryGetValue(e, out known)) return known;
                visited[e] = false;   // a loop of hosts shows nothing
                bool isShown = e.IsVisible;
                if (isShown)
                {
                    var slot = e.Placement as ContainerSlot;
                    FigureElement host = e.Placement != null ? e.Placement.Host : null;
                    if (slot != null)
                        isShown = slot.Container.ShowsChildren && slot.Container.ShowsChild(e) && slot.Container.Figure == this && shown(slot.Container);
                    else if (host != null && host != e)
                        isShown = host.Figure == this && shown(host);
                }
                visited[e] = isShown;
                return isShown;
            };
            var clips = new Dictionary<FigureElement, PixelRect>();
            Func<FigureElement, PixelRect> clipOf = null;
            clipOf = e =>
            {
                PixelRect clip;
                if (clips.TryGetValue(e, out clip)) return clip;
                clips[e] = Unbounded;   // a loop of hosts clips nothing
                var slot = e.Placement as ContainerSlot;
                FigureElement host = e.Placement != null ? e.Placement.Host : null;
                clip = slot != null ? Intersect(slot.Container.Viewport(rectOf(slot.Container)), clipOf(slot.Container))
                    : host != null && host != e && host.Figure == this ? clipOf(host) : Unbounded;
                clips[e] = clip;
                return clip;
            };

            var result = new List<ElementLayout>();
            List<FigureElement> all = elements;
            for (int i = 0; i < all.Count; i++)
            {
                FigureElement e = all[i];
                PixelRect rect = rectOf(e);
                rect = MakeRoomForErrors(e, rect);
                e.LastRect = rect;
                if (shown(e)) result.Add(new ElementLayout(e, rect, i, clipOf(e)));
            }
            result.Sort((x, y) => x.Element.ZIndex != y.Element.ZIndex ? x.Element.ZIndex.CompareTo(y.Element.ZIndex) : x.Index.CompareTo(y.Index));
            lastLayout = result;
            return result;
        }

        private static readonly PixelRect Unbounded = new PixelRect(-1e7f, 1e7f, 1e7f, -1e7f);

        private static PixelRect Intersect(PixelRect a, PixelRect b)
        {
            float left = Math.Max(a.Left, b.Left), right = Math.Min(a.Right, b.Right);
            float top = Math.Max(a.Top, b.Top), bottom = Math.Min(a.Bottom, b.Bottom);
            return new PixelRect(left, Math.Max(left, right), Math.Max(top, bottom), top);
        }

        private static bool Hits(ElementLayout item, Pixel pixel)
        {
            return item.Element.IsHitTestVisible && item.Rect.Contains(pixel) && item.Clip.Contains(pixel);
        }

        /// <summary>
        /// The topmost element under <paramref name="pixel"/> that takes the mouse, in the last <see cref="Layout"/>,
        /// or null.
        /// </summary>
        public FigureElement ElementAt(Pixel pixel)
        {
            for (int i = lastLayout.Count - 1; i >= 0; i--)
                if (Hits(lastLayout[i], pixel)) return lastLayout[i].Element;
            return null;
        }

        /// <summary>
        /// The elements under <paramref name="pixel"/> that take the mouse, topmost first, in the last <see cref="Layout"/>.
        /// </summary>
        public IReadOnlyList<FigureElement> ElementsAt(Pixel pixel)
        {
            var found = new List<FigureElement>();
            for (int i = lastLayout.Count - 1; i >= 0; i--)
                if (Hits(lastLayout[i], pixel)) found.Add(lastLayout[i].Element);
            return found;
        }

        /// <summary>The topmost visible axes under <paramref name="pixel"/> in the last <see cref="Layout"/>, or null.</summary>
        public Axes AxesAt(Pixel pixel)
        {
            for (int i = lastLayout.Count - 1; i >= 0; i--)
            {
                var axes = lastLayout[i].Element as Axes;
                if (axes != null && lastLayout[i].Rect.Contains(pixel) && lastLayout[i].Clip.Contains(pixel)) return axes;
            }
            return null;
        }
    }

    /// <summary>What could not be drawn, and why (<see cref="Figure.RenderFailed"/>).</summary>
    public sealed class RenderFailedEventArgs : EventArgs
    {
        internal RenderFailedEventArgs(FigureElement element, object plottable, Exception exception)
        {
            Element = element; Plottable = plottable; Exception = exception;
        }

        /// <summary>The element that failed, or the axes of the plottable that did.</summary>
        public FigureElement Element { get; private set; }

        /// <summary>The plottable that threw (a ScottPlot one, a 3D one), or null when the element itself did.</summary>
        public object Plottable { get; private set; }

        /// <summary>What it threw.</summary>
        public Exception Exception { get; private set; }
    }

    /// <summary>An element and the rectangle it occupies in a figure, as <see cref="Figure.Layout"/> returns them.</summary>
    public sealed class ElementLayout
    {
        internal ElementLayout(FigureElement element, PixelRect rect, int index, PixelRect clip)
        {
            Element = element; Rect = rect; Index = index; Clip = clip;
        }

        /// <summary>Where it can be seen, in figure pixels: the viewport of the containers it is in (unbounded otherwise).</summary>
        public PixelRect Clip { get; private set; }

        /// <summary>The element.</summary>
        public FigureElement Element { get; private set; }
        /// <summary>Its rectangle, in figure pixels.</summary>
        public PixelRect Rect { get; private set; }

        /// <summary>The position of the element in <see cref="Figure.Elements"/>.</summary>
        public int Index { get; private set; }
    }
}
