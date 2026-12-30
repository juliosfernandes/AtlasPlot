using System;
using AtlasPlot.Controls;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using AtlasPlot.Animations;
using Tick = ScottPlot.Tick;
using Pixel = ScottPlot.Pixel;

namespace AtlasPlot.Interactivity
{
    /// <summary>An element that does something on the control's timer, about 60 times a second, on the UI thread.</summary>
    internal interface IHostTick
    {
        /// <summary>The time, in seconds.</summary>
        void OnHostTick(double seconds);
    }

    /// <summary>
    /// What every control that shows a figure does, whatever its UI framework (Windows Forms, Avalonia, Blazor...):
    /// sends the user's actions to the figure's <see cref="UserInputProcessor"/>, collects the context menu, advances
    /// the animation players on a timer, and exports their animations in the background. The control turns its
    /// framework's events into <see cref="IUserAction"/>s, calls <see cref="Tick"/> on a timer, redraws when asked,
    /// and shows menus, file dialogs and fullscreen in its framework.
    /// </summary>
    public class FigureHost
    {
        private readonly HashSet<PlayerOverlay> hooked = new HashSet<PlayerOverlay>();
        private ContextMenuEventArgs pendingMenu;
        private Figure figure;

        /// <summary>A host for <paramref name="figure"/>.</summary>
        internal FigureHost(Figure figure)
        {
            Figure = figure;
        }

        /// <summary>
        /// Saves the figure at a size in pixels: SVG, PDF or JPEG by the extension of <paramref name="path"/>, PNG with any other.
        /// </summary>
        public void SaveImage(string path, int width, int height)
        {
            switch ((System.IO.Path.GetExtension(path) ?? "").ToLowerInvariant())
            {
                case ".svg": Figure.SaveSvg(path, width, height); break;
                case ".pdf": Figure.SavePdf(path, width, height); break;
                case ".jpg": case ".jpeg": Figure.SaveJpeg(path, width, height); break;
                default: Figure.SavePng(path, width, height); break;
            }
        }

        /// <summary>
        /// The figure shown. Its <see cref="Figure.Input"/> processor gets the actions, with the bindings and responses
        /// set up on it.
        /// </summary>
        public Figure Figure
        {
            get { return figure; }
            set
            {
                if (value == null) throw new ArgumentNullException(nameof(value));
                lock (Sync)
                {
                    if (figure != null)
                    {
                        if (launcher != null && figure.UriLauncher == launcher) figure.UriLauncher = null;   // no longer shown here
                        figure.Invalidated -= OnFigureInvalidated;
                        figure.PopupArea = null;
                    }
                    figure = value;
                    figure.PopupArea = popupArea;
                    figure.Invalidated += OnFigureInvalidated;
                    if (Input != null) Input.ContextMenuRequested -= OnContextMenuRequested;
                    Input = value.Input;
                    framesWanted = true;   // the new figure's updates run at least once
                    Input.SetSize(Width, Height);
                    Input.ContextMenuRequested += OnContextMenuRequested;
                    Input.DefersMenuActions = true;
                    if (clipboard != null) Input.Clipboard = clipboard;
                    if (launcher != null) value.UriLauncher = launcher;
                    if (Window != null) value.Window = Window;
                }
                RequestRedraw();
            }
        }

        private IFigureClipboard clipboard;
        private Func<Uri, bool> launcher;

        /// <summary>How the control opens a link of the figures it shows (a <see cref="Controls.HyperlinkButton"/>): true when it opened.</summary>
        internal void SetLauncher(Func<Uri, bool> open)
        {
            launcher = open;
            if (figure != null) figure.UriLauncher = open;
        }

        /// <summary>The system's clipboard, for the text controls of every figure shown: how to copy, and how to read (the text may come later).</summary>
        internal void SetClipboard(Action<string> copy, Action<Action<string>> paste)
        {
            clipboard = new HostClipboard(this, copy, paste);
            if (Input != null) Input.Clipboard = clipboard;
        }

        private Func<Pixel, ScottPlot.PixelRect> popupArea;

        /// <summary>
        /// The room of a popup opened at a pixel, given to every figure shown by a control that shows popups in windows of
        /// their own (<see cref="Figure.PopupArea"/>); null: they open in the figure.
        /// </summary>
        internal Func<Pixel, ScottPlot.PixelRect> PopupArea
        {
            get { return popupArea; }
            set
            {
                popupArea = value;
                if (figure != null) figure.PopupArea = value;
            }
        }

        private IFigureWindow window;

        /// <summary>The window of the control, given to every figure it shows (<see cref="Figure.Window"/>).</summary>
        public IFigureWindow Window
        {
            get { return window; }
            set
            {
                window = value;
                if (figure != null) figure.Window = value;
            }
        }

        /// <summary>The figure as a screen reader sees it; a control tells the system's readers of its events.</summary>
        internal Automation.AutomationTree Automation { get { return automation ?? (automation = new Automation.AutomationTree(this)); } }
        private Automation.AutomationTree automation;

        /// <summary>The figure's input processor: bindings, responses, events.</summary>
        internal UserInputProcessor Input { get; private set; }

        /// <summary>
        /// Lock taken while an action is processed or the players advance. A control that draws on another thread
        /// (a render thread) takes it while it draws, so the figure does not change in the middle of a frame.
        /// </summary>
        internal object Sync { get; } = new object();

        /// <summary>Size of the figure in the control, in figure pixels.</summary>
        internal float Width { get; private set; } = 640;

        /// <summary>Size of the figure in the control, in figure pixels.</summary>
        internal float Height { get; private set; } = 480;

        /// <summary>True while an animation is exported: the figure belongs to the export, input is ignored.</summary>
        internal bool IsExporting { get; private set; }

        /// <summary>Raised when the figure has to be drawn again.</summary>
        internal event EventHandler RedrawRequested;

        /// <summary>The figure asks for another mouse cursor (<see cref="UserInputProcessor.Cursor"/>).</summary>
        internal event EventHandler<FigureCursor> CursorChanged;

        private bool cursorChanged;

        /// <summary>
        /// Raised with the items of a context menu to show (after every <see cref="UserInputProcessor.ContextMenuRequested"/>
        /// handler had its say): the control shows them at <see cref="ContextMenuEventArgs.Pixel"/>.
        /// </summary>
        public event EventHandler<ContextMenuEventArgs> ContextMenuShowing;

        /// <summary>
        /// Raised when a <see cref="Controls.TextBox"/> starts being edited, for a control that edits text with a
        /// native box of its own (see <see cref="Controls.TextEditSession"/>). Without a handler the field edits itself.
        /// </summary>
        public event EventHandler<Controls.TextEditSession> TextEditStarted;

        private Controls.TextEditSession textEditing;

        /// <summary>The native text editing in progress, or null.</summary>
        public Controls.TextEditSession TextEditing { get { return textEditing; } }

        internal void EndTextEditing(Controls.TextEditSession session)
        {
            if (textEditing == session) textEditing = null;
        }

        /// <summary>Starts or ends the native editing as the keyboard moves to a text field or away from it.</summary>
        internal void SyncTextEditing()
        {
            Controls.TextBox field;
            lock (Sync) field = Input.KeyboardFocus as Controls.TextBox;
            if (textEditing != null && textEditing.Field != field) textEditing.End();
            EventHandler<Controls.TextEditSession> handler = TextEditStarted;
            if (field == null || textEditing != null || handler == null) return;
            var session = new Controls.TextEditSession(field, this);
            lock (Sync) field.Session = session;
            textEditing = session;
            handler(this, session);
            // the box shows its own caret from now on: a frame without the figure's (the last one may have it)
            RequestOverlayFrame();
        }

        // ---- the system's drag and drop: a drag from another program (or from this figure) over the control ----

        private IDataObject systemDragData;
        private Pixel systemDragPixel;

        /// <summary>
        /// A drag of the system is over the control at <paramref name="pixel"/> (figure pixels): raises the drag events of
        /// the element there and returns what a drop would do.
        /// </summary>
        internal DragDropEffects SystemDragOver(Pixel pixel, IDataObject data, DragDropEffects allowed, KeyModifiers keys)
        {
            if (IsExporting || data == null) return DragDropEffects.None;
            lock (Sync)
            {
                systemDragData = data;
                systemDragPixel = pixel;
                Input.Figure.Layout(Input.Width, Input.Height);
                return Input.DropTargets.Over(pixel, data, allowed, keys);
            }
        }

        /// <summary>The drag of the system left the control, or was cancelled.</summary>
        internal void SystemDragLeave()
        {
            lock (Sync)
            {
                if (systemDragData != null) Input.DropTargets.Leave(systemDragData, systemDragPixel, KeyModifiers.None);
                systemDragData = null;
            }
        }

        /// <summary>The drag of the system was dropped at <paramref name="pixel"/>: what the element there did.</summary>
        internal DragDropEffects SystemDrop(Pixel pixel, IDataObject data, DragDropEffects allowed, KeyModifiers keys)
        {
            if (IsExporting || data == null) return DragDropEffects.None;
            lock (Sync)
            {
                systemDragData = null;
                Input.Figure.Layout(Input.Width, Input.Height);
                return Input.DropTargets.Drop(pixel, data, allowed, keys);
            }
        }

        /// <summary>
        /// Gives the figure the system's drag and drop: <see cref="DragDrop.DoDragDrop"/> then calls
        /// <paramref name="start"/>, after the input being processed, with the data and the effects allowed; it runs the
        /// system's drag and gives back what the drop did, on the control's thread. Null: drags stay in the figure.
        /// </summary>
        internal void UseSystemDragDrop(Func<IDataObject, DragDropEffects, Task<DragDropEffects>> start)
        {
            lock (Sync)
            {
                if (start == null) { Input.SystemDragDrop = null; return; }
                Input.SystemDragDrop = (data, allowed, completed) =>
                {
                    var done = new TaskCompletionSource<DragDropEffects>(TaskCreationOptions.RunContinuationsAsynchronously);
                    start(data, allowed).ContinueWith(t =>
                    {
                        DragDropEffects effect = t.Status == TaskStatus.RanToCompletion ? t.Result : DragDropEffects.None;
                        lock (Sync) completed(effect);
                        RequestRedraw();
                        done.TrySetResult(effect);
                    }, TaskContinuationOptions.ExecuteSynchronously);
                    return done.Task;
                };
            }
        }

        /// <summary>Raised when a player bar's export button is pressed: the control asks for a file, then calls <see cref="ExportAsync"/>.</summary>
        internal event EventHandler<PlayerOverlay> ExportRequested;

        /// <summary>Raised when a player bar's fullscreen button is pressed.</summary>
        internal event EventHandler<PlayerOverlay> FullscreenRequested;

        /// <summary>
        /// Items the host adds to every context menu, before the figure's other handlers run (they can remove them):
        /// the control's own commands, such as "Save image…". "Export animation…" follows them when the figure has a
        /// player bar and the control handles <see cref="ExportRequested"/>.
        /// </summary>
        public List<MenuItem> MenuItems { get; } = new List<MenuItem>();

        /// <summary>The control's size changed.</summary>
        internal void SetSize(float width, float height)
        {
            if (figure != null) figure.InvalidateAll();
            Width = width;
            Height = height;
            lock (Sync) Input.SetSize(width, height);
        }

        /// <summary>Asks the control to draw again.</summary>
        public void RequestRedraw()
        {
            if (figure != null) figure.ContentChanged();
            RedrawAll();
        }

        private void RedrawAll()
        {
            if (figure != null) figure.InvalidateAll();
            EventHandler handler = RedrawRequested;
            if (handler != null) handler(this, EventArgs.Empty);
        }

        // an element changed by itself (FigureElement.Invalidate): a frame that redraws it
        private void OnFigureInvalidated(object sender, EventArgs e)
        {
            EventHandler handler = RedrawRequested;
            if (handler != null) handler(this, EventArgs.Empty);
        }

        /// <summary>
        /// Processes one user action. Returns true if the figure changed (the host has also raised
        /// <see cref="RedrawRequested"/>); a right click may raise <see cref="ContextMenuShowing"/> afterwards.
        /// </summary>
        /// <summary>
        /// Sends a mouse action with the modifier keys its event says are held, so Shift + drag and the like work even
        /// when the key presses did not reach the view.
        /// </summary>
        internal bool Send(IUserAction action, bool shift, bool control, bool alt)
        {
            if (Input != null) lock (Sync) Input.Keys.SetModifiers(shift, control, alt);
            return Send(action);
        }

        internal bool Send(IUserAction action)
        {
            if (IsExporting)
            {
                // the figure belongs to the export: Escape cancels it, nothing else does anything
                var key = action as UserActions.KeyDown;
                if (key != null && key.Key.Equals(Key.Escape)) CancelExport();
                return false;
            }
            if (action == null) return false;
            bool redraw, marked;
            ContextMenuEventArgs menu;
            Action[] chosen;
            lock (Sync)
            {
                pendingMenu = null;
                FigureCursor before = Input.Cursor;
                // the elements that change only themselves (a hover) say so with Invalidate: the frame is asked for after
                figure.DeferInvalidated(true);
                damageBefore = figure.DamageVersion;
                try { redraw = Input.Process(action); }
                finally { figure.DeferInvalidated(false); }
                marked = redraw && Input.ChangedViewsOnly;   // a pan, a zoom: only what moved is drawn again
                if (Input.Cursor != before) cursorChanged = true;
                // typing or clicking shows the caret at once, and the blink starts again
                var caret = Input.KeyboardFocus as Skia.IBlinkingCaret;
                if (caret != null && (action is IKeyboardAction || action is UserActions.TextInput || action is IMouseButtonAction))
                {
                    blinking = caret;
                    blinkStart = clock.Elapsed.TotalSeconds;
                    if (!caret.CaretVisible) { caret.CaretVisible = true; redraw = true; marked = false; }
                }
                menu = pendingMenu;
                pendingMenu = null;
                chosen = Input.TakeMenuActions();
            }
            if (redraw && !marked) RedrawAll();
            else if (marked || figure.DamageVersion != damageBefore) OnFigureInvalidated(this, EventArgs.Empty);
            if (cursorChanged)
            {
                cursorChanged = false;
                EventHandler<FigureCursor> cursor = CursorChanged;
                if (cursor != null) cursor(this, Input.Cursor);
            }
            SyncTextEditing();
            // what an item of a drawn menu does, like a native menu's click: outside the lock
            foreach (Action run in chosen) run();
            if (chosen.Length > 0) { redraw = true; RequestRedraw(); }
            if (menu != null && !menu.Handled)
            {
                EventHandler<ContextMenuEventArgs> handler = ContextMenuShowing;
                if (handler != null) handler(this, menu);
            }
            return redraw;
        }

        private volatile bool overlayFrame;
        private int damageBefore;
        private Skia.IBlinkingCaret blinking;
        private double blinkStart;

        /// <summary>Asks for a frame where only the overlays changed (a caret blinking): a control may draw them over its kept frame.</summary>
        internal void RequestOverlayFrame()
        {
            overlayFrame = true;
            EventHandler handler = RedrawRequested;
            if (handler != null) handler(this, EventArgs.Empty);
        }

        /// <summary>
        /// What the next frame must draw again, and forgets it: what changed in the figure, nothing when only overlays
        /// changed (a caret blinking), everything when the control draws for a reason of its own (a window uncovered, a
        /// control's own refresh).
        /// </summary>
        internal Skia.FrameDamage TakeFrameDamage()
        {
            Skia.FrameDamage damage = figure.TakeDamage();
            bool overlay = overlayFrame;
            overlayFrame = false;
            return damage.IsEmpty && !overlay ? Skia.FrameDamage.All : damage;
        }

        /// <summary>Blinks the caret of the element that has the keyboard: on and off every 0.53 s, on again after each key.</summary>
        private void Blink()
        {
            var caret = Input.KeyboardFocus as Skia.IBlinkingCaret;
            double now = clock.Elapsed.TotalSeconds;
            if (caret == null) { blinking = null; return; }
            // a native text box edits it and blinks its own caret: no frame of the figure for it (with OpenGL, a frame
            // would paint over that box)
            var field = caret as Controls.TextBox;
            if (field != null && field.Session != null) return;
            if (caret != blinking) { blinking = caret; blinkStart = now; caret.CaretVisible = true; return; }
            bool on = (now - blinkStart) % 1.06 < 0.53;
            if (on == caret.CaretVisible) return;
            caret.CaretVisible = on;
            RequestOverlayFrame();
        }

        /// <summary>
        /// Call it on a timer (about 60 times a second): asks for a redraw while a player plays or a bar changes, and
        /// applies a paused player that was not applied yet. Returns true if it asked for a redraw. A playing animation
        /// is applied by <see cref="PrepareFrame"/>, when the frame is drawn, not here.
        /// </summary>
        internal bool Tick()
        {
            figure.ShownByHost();   // this is the thread that shows the figure
            figure.CheckErrorTip();  // the keyboard or a list moved off an error, or onto one: its tip
            if (IsExporting) return false;
            Automation.Watch();
            bool redraw = false;
            SyncTextEditing();   // a text field focused from code
            lock (Sync) Blink();
            lock (Sync) if (Input.DragSession != null) Input.DragSession.Tick(UserInputProcessor.Now());
            lock (Sync)
            {
                foreach (PlayerOverlay overlay in figure.Elements.OfType<PlayerOverlay>())
                {
                    Hook(overlay);
                    if (!overlay.IsVisible) continue;
                    if (overlay.Player.IsPlaying) redraw = true;
                    else redraw |= overlay.Player.Update();
                    redraw |= overlay.NeedsRedraw();
                }
                redraw |= framesWanted && figure.FrameUpdates.Count > 0;
                foreach (IHostTick element in figure.Elements.OfType<IHostTick>().ToArray()) element.OnHostTick(clock.Elapsed.TotalSeconds);
            }
            redraw |= figure.TakeFrameWantedElsewhere();   // a change on another thread asked for a frame
            if (redraw) RedrawAll();
            return redraw;
        }

        /// <summary>
        /// Call it right before drawing a frame: sets every playing animation to this instant, so the time a frame shows
        /// is the time it is drawn. Applied on the timer instead, the time shown lagged the drawing by a varying amount
        /// (frames slower than the timer let several ticks pass), and motion looked uneven.
        /// </summary>
        internal void PrepareFrame()
        {
            if (IsExporting) return;
            lock (Sync)
            {
                // what an animation or an update sets asks for no frame of its own: this frame draws everything anyway
                figure.DeferInvalidated(true);
                try { PrepareFrameLocked(); }
                finally { figure.DeferInvalidated(false); }
            }
        }

        private void PrepareFrameLocked()
        {
            bool changed = false;
            foreach (FigureElement element in figure.Elements)
            {
                var overlay = element as PlayerOverlay;
                if (overlay != null && overlay.IsVisible && overlay.Player.IsPlaying) { overlay.Player.Update(); changed = true; }
            }
            // the figure's own updates (a simulation, a game): more frames while one of them asks
            bool more = false;
            double now = clock.Elapsed.TotalSeconds;
            IFrameUpdate[] updates = figure.FrameUpdates.ToArray();
            foreach (IFrameUpdate update in updates) more |= update.Update(now);
            framesWanted = more;
            // an animation or an update may change anything: this frame draws everything
            if (changed || updates.Length > 0) figure.InvalidateAll();
        }

        private readonly System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
        private bool framesWanted = true;

        /// <summary>The first visible player bar of the figure, or null.</summary>
        public PlayerOverlay Player
        {
            get { return figure.Elements.OfType<PlayerOverlay>().FirstOrDefault(o => o.IsVisible); }
        }

        /// <summary>Tells every player bar whether the control is fullscreen (their button shows it).</summary>
        internal void SetFullscreen(bool on)
        {
            foreach (PlayerOverlay overlay in figure.Elements.OfType<PlayerOverlay>()) overlay.IsFullscreen = on;
            RequestRedraw();
        }

        /// <summary>
        /// Makes the renderer of the frames of a video export (a control's GPU), or null for Skia. Called on the
        /// export's drawing thread; the control does not draw meanwhile.
        /// </summary>
        internal Func<Figure, int, int, IExportFrameRenderer> ExportRenderer { get; set; }

        /// <summary>
        /// True where only one thread runs (a browser): a video export draws and encodes each frame in turn, instead of
        /// encoding on another thread meanwhile (which would never run, and the export would wait forever).
        /// </summary>
        internal bool SingleThreaded { get; set; }

        /// <summary>
        /// Exports the animation of <paramref name="overlay"/>'s player to <paramref name="path"/> (MP4 or GIF by the
        /// extension) at <paramref name="width"/> × <paramref name="height"/>, on a background thread. Meanwhile the
        /// figure belongs to the export: <see cref="IsExporting"/> is true and input and ticks are ignored; the control
        /// keeps its last frame. <paramref name="post"/> runs an action on the UI thread (the progress goes on the bar).
        /// </summary>
        internal Task ExportAsync(PlayerOverlay overlay, string path, int width, int height, Action<Action> post, double maxFrameRate = 0,
            Func<int, int, double, VideoWriter> writerFactory = null)
        {
            if (overlay == null) throw new ArgumentNullException(nameof(overlay));
            if (post == null) throw new ArgumentNullException(nameof(post));
            if (IsExporting) throw new InvalidOperationException("An export is already running.");
            if (SingleThreaded) return ExportInStepsAsync(overlay, path, width, height, maxFrameRate, writerFactory);
            AnimationPlayer player = overlay.Player;
            bool wasPlaying = player.IsPlaying;
            if (wasPlaying) player.Pause();
            var cancel = new System.Threading.CancellationTokenSource();
            exportCancel = cancel;
            IsExporting = true;
            SetExportProgress(0);
            int lastPercent = 0;
            return Task.Run(() =>
            {
                try
                {
                    using (Figure.DrawingForExport())
                    player.Export(path, Math.Max(2, width), Math.Max(2, height), f =>
                    {
                        // cancelled: the drawing stops here, the encoder closes, and the file is deleted below
                        cancel.Token.ThrowIfCancellationRequested();
                        // the UI thread hears of each whole percent only
                        int percent = (int)(100 * f);
                        if (percent == lastPercent) return;
                        lastPercent = percent;
                        post(() => { if (IsExporting) SetExportProgress(f); });
                    }, false, null, ExportRenderer);
                }
                catch (OperationCanceledException)
                {
                    DeletePartial(path);
                    throw;
                }
                finally
                {
                    exportCancel = null;
                    post(() =>
                    {
                        IsExporting = false;
                        SetExportProgress(0);
                        if (wasPlaying) player.Play();
                        RequestRedraw();
                    });
                }
            }, cancel.Token);
        }

        private System.Threading.CancellationTokenSource exportCancel;

        /// <summary>
        /// Stops the running export, if any (Escape or a click on its progress does it too): the file begun is deleted
        /// and the export's task ends cancelled (<see cref="OperationCanceledException"/>).
        /// </summary>
        internal void CancelExport()
        {
            System.Threading.CancellationTokenSource cancel = exportCancel;
            if (cancel != null) cancel.Cancel();
        }

        private static void DeletePartial(string path)
        {
            try { if (System.IO.File.Exists(path)) System.IO.File.Delete(path); }
            catch (System.IO.IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        /// <summary>
        /// The export on one thread (a browser): a frame at a time, giving the thread back between frames so the page
        /// stays alive and can show <see cref="ExportProgress"/>.
        /// </summary>
        private async Task ExportInStepsAsync(PlayerOverlay overlay, string path, int width, int height, double maxFrameRate,
            Func<int, int, double, VideoWriter> writerFactory)
        {
            AnimationPlayer player = overlay.Player;
            bool wasPlaying = player.IsPlaying;
            if (wasPlaying) player.Pause();
            var cancel = new System.Threading.CancellationTokenSource();
            exportCancel = cancel;
            IsExporting = true;
            SetExportProgress(0);
            LastExportStats = new ExportStats();
            try
            {
                var clock = System.Diagnostics.Stopwatch.StartNew();
                foreach (double done in player.ExportSteps(path, Math.Max(2, width), Math.Max(2, height), false, LastExportStats, ExportRenderer, maxFrameRate, writerFactory))
                {
                    if (cancel.IsCancellationRequested) break;   // leaving the loop closes the encoder
                    ExportProgress = done;   // shown at the next pause
                    // a browser paints only when the thread is given back; about ten times a second is enough
                    if (clock.ElapsedMilliseconds > 100)
                    {
                        SetExportProgress(done);
                        RequestRedraw();
                        await Task.Delay(1).ConfigureAwait(true);
                        clock.Restart();
                    }
                }
                if (cancel.IsCancellationRequested)
                {
                    DeletePartial(path);
                    throw new OperationCanceledException(cancel.Token);
                }
            }
            finally
            {
                exportCancel = null;
                IsExporting = false;
                SetExportProgress(0);
                if (wasPlaying) player.Play();
                RequestRedraw();
            }
        }

        /// <summary>What the last export on one thread used and how long it took.</summary>
        internal ExportStats LastExportStats { get; private set; }

        /// <summary>The part of the running export done (0 to 1); 0 when no export runs.</summary>
        internal double ExportProgress { get; private set; }

        /// <summary>
        /// Raised on the UI thread when an export starts, progresses (each whole percent) and ends
        /// (<see cref="IsExporting"/> false): the control shows the progress over its frozen frame.
        /// </summary>
        internal event EventHandler ExportProgressChanged;

        private void SetExportProgress(double done)
        {
            ExportProgress = done;
            EventHandler handler = ExportProgressChanged;
            if (handler != null) handler(this, EventArgs.Empty);
        }

        /// <summary>The text of the export's progress ("Exporting… 42%", and how to cancel it).</summary>
        internal string ExportProgressText
        {
            get { return string.Format(System.Globalization.CultureInfo.InvariantCulture, "Exporting… {0:0}%   ✕ Cancel (Esc)", 100 * ExportProgress); }
        }

        private void OnContextMenuRequested(object sender, ContextMenuEventArgs e)
        {
            e.Items.AddRange(MenuItems);
            PlayerOverlay overlay = Player;
            if (overlay != null && ExportRequested != null)
                e.Items.Add(new MenuItem(Localization.Get("Export animation…"), () => ExportRequested(this, overlay)));
            pendingMenu = e;
        }

        private void Hook(PlayerOverlay overlay)
        {
            if (!hooked.Add(overlay)) return;
            overlay.ExportRequested += (s, e) =>
            {
                EventHandler<PlayerOverlay> handler = ExportRequested;
                if (handler != null) handler(this, overlay);
            };
            overlay.FullscreenRequested += (s, e) =>
            {
                EventHandler<PlayerOverlay> handler = FullscreenRequested;
                if (handler != null) handler(this, overlay);
            };
        }
    }
}
