using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using AtlasPlot.Controls;
using AtlasPlot.Skia;
using SkiaSharp;
using Control = System.Windows.Forms.Control;
using Pixel = ScottPlot.Pixel;
using PixelRect = ScottPlot.PixelRect;

namespace AtlasPlot.WinForms
{
    /// <summary>
    /// The popups of a figure (<see cref="IPopup"/>: its menus, the lists of its combo boxes, calendars, color panels, tooltips) in layered windows of their
    /// own, so they reach past the control and its form, on any side. The figure lays them out in the screen's working area and
    /// leaves them out of its frames; after each frame every open one is drawn with Skia in its window, whatever draws
    /// the figure. The mouse over a window goes to the figure; the keyboard stays with the control.
    /// </summary>
    internal sealed class PopupWindows : IOutsideClicks, IDisposable
    {
        private readonly FigureControl control;
        private readonly Dictionary<FigureElement, LayeredPopup> windows = new Dictionary<FigureElement, LayeredPopup>();
        private Point shownFrom;       // the corner of the control's surface on the screen when they opened
        private Form form;             // the window whose deactivation closes them
        private bool pending;

        public PopupWindows(FigureControl control) { this.control = control; }

        /// <summary>The room of a popup opened at <paramref name="at"/>: the working area of the screen there, in figure pixels.</summary>
        public PixelRect Room(Pixel at)
        {
            Point corner = control.SurfaceBounds.Location;
            float scale = control.DpiScale;
            Rectangle r = Screen.FromPoint(new Point(corner.X + (int)(at.X * scale), corner.Y + (int)(at.Y * scale))).WorkingArea;
            return new PixelRect((r.Left - corner.X) / scale, (r.Right - corner.X) / scale, (r.Bottom - corner.Y) / scale, (r.Top - corner.Y) / scale);
        }

        /// <summary>A frame was drawn: the windows follow it, once its painting is over.</summary>
        public void FrameDrawn()
        {
            if (pending || !control.IsHandleCreated || (windows.Count == 0 && !OpenPopups().Any())) return;
            pending = true;
            control.BeginInvoke((Action)(() =>
            {
                pending = false;
                if (!control.IsDisposed) Sync();
            }));
        }

        // the popups the figure has open for windows
        private IEnumerable<FigureElement> OpenPopups()
        {
            Figure figure = control.Figure;
            return figure.Elements.Where(e => figure.ShowsOutside(e) && !((IPopup)e).PopupBounds.IsEmpty);
        }

        private void Sync()
        {
            if (control.Host.IsExporting) { Hide(); return; }   // the figure belongs to the export
            Figure figure = control.Figure;
            var open = new HashSet<FigureElement>();
            foreach (ElementLayout item in figure.LastLayout.Where(l => l.Element.Figure == figure && figure.ShowsOutside(l.Element)).ToArray())
            {
                SKRect b = ((IPopup)item.Element).PopupBounds;
                if (b.IsEmpty) continue;
                float scale = control.DpiScale;
                Show(figure, item, SKRectI.Ceiling(new SKRect(b.Left * scale, b.Top * scale, b.Right * scale, b.Bottom * scale), true));
                open.Add(item.Element);
            }
            foreach (FigureElement gone in windows.Keys.Where(e => !open.Contains(e)).ToArray()) Remove(gone);
            if (windows.Count == 0) Stop();
        }

        // b: where, in pixels of the screen from the corner of the control's surface
        private void Show(Figure figure, ElementLayout item, SKRectI b)
        {
            Rectangle surface = control.SurfaceBounds;
            LayeredPopup window;
            if (!windows.TryGetValue(item.Element, out window))
            {
                if (windows.Count == 0) Start(surface);
                LayeredPopup made = window = new LayeredPopup(!item.Element.IsHitTestVisible);
                windows.Add(item.Element, window);
                // its pixels are the figure's, from the corner of the window on the screen
                control.HookPart(made, () =>
                {
                    Point corner = control.SurfaceBounds.Location;
                    return new Point(made.Left - corner.X, made.Top - corner.Y);
                });
            }
            var bounds = new Rectangle(surface.Left + b.Left, surface.Top + b.Top, b.Width, b.Height);
            if (window.Bounds != bounds) window.Bounds = bounds;
            window.Present(bounds.Size, bounds.Location, canvas =>
            {
                canvas.Translate(-b.Left, -b.Top);
                canvas.Scale(control.DpiScale);
                SkiaBackend.RenderPopup(figure, canvas, item);
            });
            if (!window.Visible) window.Show(new Root(control.Handle));
        }

        private void Start(Rectangle surface)
        {
            shownFrom = surface.Location;
            form = control.TopLevelControl as Form;
            if (form != null) form.Deactivate += OnDeactivate;
            OutsideClicks.Watch(this);
        }

        private void Stop()
        {
            if (form != null) form.Deactivate -= OnDeactivate;
            form = null;
            OutsideClicks.Stop(this);
        }

        private void OnDeactivate(object sender, EventArgs e) { Close(); }

        /// <summary>On the control's timer: what is open closes when the control moves on the screen (its form, a panel that scrolls) or is hidden.</summary>
        public void Tick()
        {
            if (windows.Count > 0 && (!control.Visible || control.SurfaceBounds.Location != shownFrom)) Close();
        }

        /// <summary>Closes the popups of the figure, and their windows.</summary>
        public void Close()
        {
            if (windows.Count == 0) return;
            if (!control.Host.IsExporting)
                foreach (FigureElement popup in OpenPopups().ToArray()) ((IPopup)popup).Close();
            Hide();
            control.Redraw();
        }

        /// <summary>Removes the windows; the popups stay open in the figure.</summary>
        public void Hide()
        {
            if (windows.Count == 0) return;
            foreach (FigureElement e in windows.Keys.ToArray()) Remove(e);
            Stop();
        }

        private void Remove(FigureElement element)
        {
            LayeredPopup window = windows[element];
            windows.Remove(element);
            window.Hide();
            window.Dispose();
        }

        /// <summary>Whether <paramref name="window"/> is one of them.</summary>
        public bool Contains(IntPtr window) { return windows.Values.Any(w => w.IsHandleCreated && w.Handle == window); }

        // a click on another control closes them, as it closes a menu; on this one or on them the figure decides
        void IOutsideClicks.ClickedAt(IntPtr window)
        {
            if (Contains(window)) return;
            for (Control c = Control.FromChildHandle(window); c != null; c = c.Parent)
                if (c == control) return;
            Close();
        }

        public void Dispose() { Hide(); }

        /// <summary>The top-level window of a control (a form, an MDI parent, a window of another framework): it owns the popups, which stay above it.</summary>
        private sealed class Root : IWin32Window
        {
            public Root(IntPtr child) { Handle = GetAncestor(child, 2); }   // GA_ROOT

            public IntPtr Handle { get; private set; }

            [DllImport("user32.dll")]
            private static extern IntPtr GetAncestor(IntPtr window, uint flags);
        }
    }
}
