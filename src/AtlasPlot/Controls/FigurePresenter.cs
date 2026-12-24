using System;
using System.Collections.Generic;
using System.Linq;
using AtlasPlot.Interactivity;
using AtlasPlot.Interactivity.UserActions;
using AtlasPlot.Skia;
using SkiaSharp;
using Pixel = ScottPlot.Pixel;
using PixelRect = ScottPlot.PixelRect;

namespace AtlasPlot.Controls
{
    /// <summary>
    /// A whole figure shown inside another, as live as in a control of its own: its controls and axes take the mouse and
    /// the keyboard, its animations play, and what it opens stays in it. With <see cref="DpiScale"/> it is laid out in
    /// fewer pixels, each drawn larger, as a window is on a screen at 150%.
    /// </summary>
    public class FigurePresenter : Control, ISkiaRenderable, IInputElement, IHoverable, IHostTick
    {
        private readonly FigureHost host;
        private readonly HashSet<MouseButton> held = new HashSet<MouseButton>();
        private bool rendering, again, inside;
        private Pixel? lastMove;

        /// <summary>Shows <paramref name="content"/>.</summary>
        public FigurePresenter(Figure content)
        {
            if (content == null) throw new ArgumentNullException(nameof(content));
            host = new FigureHost(content);
            content.Input.WrapsFocus = false;   // after its last control, Tab goes on in this figure
            host.RedrawRequested += (sender, e) =>
            {
                if (rendering) again = true; else Invalidate();
            };
            LostFocus += (sender, e) => host.Input.KeyboardFocus = null;
        }

        /// <summary>The figure shown.</summary>
        public Figure Content { get { return host.Figure; } }

        /// <summary>Pixels of this figure for each of the content's (1: the same size). From 0.25 to 8.</summary>
        public float DpiScale
        {
            get { return dpiScale; }
            set { if (!float.IsNaN(value)) SetProperty(ref dpiScale, Math.Max(0.25f, Math.Min(8, value))); }
        }
        private float dpiScale = 1;

        /// <inheritdoc/>
        protected override bool FocusableByDefault { get { return true; } }

        // the field being edited in the content gets every key, and Tab goes through its controls first
        internal override bool TakesAllKeys
        {
            get
            {
                var focused = host.Input.KeyboardFocus as FigureElement;
                return host.Input.KeyboardFocus != null && (focused == null || focused.TakesAllKeys);
            }
        }

        internal override bool TakesTab
        {
            get
            {
                var focused = host.Input.KeyboardFocus as FigureElement;
                bool back = Figure != null && (Figure.Input.Keys.Modifiers & Modifiers.Shift) != 0;
                return (focused != null && focused.TakesTab) || host.Input.HasNextFocus(!back);
            }
        }

        // a control of the content shows the ring, not this one around it all
        internal override PixelRect FocusRing(PixelRect rect) { return host.Input.KeyboardFocus != null ? default(PixelRect) : rect; }

        InputResult IInputElement.Execute(UserInputProcessor input, IUserAction action)
        {
            var mouse = action as IMouseAction;
            if (mouse == null)
            {
                if (action is MouseLeave)
                {
                    if (held.Count > 0) return InputResult.Held;   // a drag goes on outside
                    Leave();
                    return InputResult.None;
                }
                if (!IsFocused) return held.Count > 0 ? InputResult.Held : InputResult.None;
                bool tab = action is KeyDown && ((KeyDown)action).Key.Name == "Tab";
                if (tab && !TakesTab) return InputResult.None;
                Send(input, action);
                return held.Count > 0 ? InputResult.Held : InputResult.Consumed;
            }
            inside = true;
            var button = action as IMouseButtonAction;
            if (button != null)
            {
                if (button.IsPressed) { held.Add(button.Button); input.KeyboardFocus = this; }
                else held.Remove(button.Button);
            }
            var at = new Pixel((mouse.Pixel.X - LastRect.Left) / DpiScale, (mouse.Pixel.Y - LastRect.Top) / DpiScale);
            // a move to where the mouse is already changes nothing: no frame for it
            bool moved = action is MouseMove, still = moved && lastMove.HasValue && lastMove.Value.X == at.X && lastMove.Value.Y == at.Y;
            lastMove = moved ? at : (Pixel?)null;
            if (!still) Send(input, UserAction.At(action, at));
            return held.Count > 0 ? InputResult.Held : InputResult.Consumed;
        }

        private void Send(UserInputProcessor input, IUserAction action)
        {
            Fit(LastRect);
            host.Input.Clipboard = input.Clipboard;
            Modifiers keys = input.Keys.Modifiers;
            host.Send(action, (keys & Modifiers.Shift) != 0, (keys & Modifiers.Control) != 0, (keys & Modifiers.Alt) != 0);
            input.Cursor = host.Input.Cursor;
        }

        private void Leave()
        {
            if (!inside) return;
            inside = false;
            lastMove = null;
            host.Send(new MouseLeave());
            if (Figure != null) Figure.Input.Cursor = FigureCursor.Default;
        }

        void IHoverable.OnPointerEntered(ItemPointerEventArgs e) { }

        void IHoverable.OnPointerExited(ItemPointerEventArgs e) { if (held.Count == 0) Leave(); }

        // its animations, blinking caret and tooltips, on the timer of the control that shows it all
        void IHostTick.OnHostTick(double seconds)
        {
            host.Tick();
            if (!again) return;
            again = false;
            Invalidate();
        }

        // the content's size, at 100%
        private void Fit(PixelRect rect)
        {
            int w = Math.Max(1, (int)Math.Ceiling(rect.Width / DpiScale - 0.001f)), h = Math.Max(1, (int)Math.Ceiling(rect.Height / DpiScale - 0.001f));
            if (host.Width != w || host.Height != h) host.SetSize(w, h);
        }

        /// <inheritdoc/>
        public void Render(SKCanvas canvas, PixelRect rect, SkiaRenderOptions options)
        {
            if (rect.Width < 1 || rect.Height < 1) return;
            rendering = true;
            canvas.Save();
            try
            {
                Fit(rect);
                if (!options.Export && !options.Vector) host.PrepareFrame();
                long before = Views();
                canvas.ClipRect(new SKRect(rect.Left, rect.Top, rect.Right, rect.Bottom));
                canvas.Translate(rect.Left, rect.Top);
                canvas.Scale(DpiScale);
                SkiaBackend.Render(Content, canvas, (int)host.Width, (int)host.Height, new SkiaRenderOptions { Export = options.Export, Vector = options.Vector });
                host.TakeFrameDamage();
                if (Views() != before) again = true;   // the frame moved a view (its margins, an autoscale): one more settles it
            }
            finally
            {
                canvas.Restore();
                rendering = false;
            }
        }

        private long Views()
        {
            long stamp = 17;
            foreach (Axes axes in Content.Elements.OfType<Axes>()) stamp = unchecked(stamp * 31 + axes.ViewStamp);
            return stamp;
        }
    }
}
