using System;
using System.Linq;
using System.Threading.Tasks;
using AtlasPlot.Skia;
using SkiaSharp;
using Pixel = ScottPlot.Pixel;
using PixelRect = ScottPlot.PixelRect;

namespace AtlasPlot.Interactivity
{
    /// <summary>
    /// The element a drag is over, whoever drags (a drag of the figure or one from the system): finds the element that
    /// takes drops under the pointer, raises DragEnter, DragOver, DragLeave and Drop on it, and says what a drop does.
    /// </summary>
    internal sealed class DropTargets
    {
        private readonly UserInputProcessor input;
        private FigureElement current;

        public DropTargets(UserInputProcessor input) { this.input = input; }

        /// <summary>The element that takes the drop now, or null.</summary>
        public FigureElement Current { get { return current; } }

        /// <summary>The drag is at <paramref name="pixel"/>: what a drop there would do.</summary>
        public DragDropEffects Over(Pixel pixel, IDataObject data, DragDropEffects allowed, KeyModifiers keys)
        {
            FigureElement target = TargetAt(pixel);
            if (target != current)
            {
                Leave(data, pixel, keys);
                current = target;
                if (current != null) Raise(DragDrop.DragEnterEvent, pixel, data, allowed, keys);
            }
            if (current == null) return DragDropEffects.None;
            return Raise(DragDrop.DragOverEvent, pixel, data, allowed, keys);
        }

        /// <summary>The drag left the figure, or was cancelled.</summary>
        public void Leave(IDataObject data, Pixel pixel, KeyModifiers keys)
        {
            if (current == null) return;
            FigureElement left = current;
            current = null;
            var e = new DragEventArgs(DragDrop.DragLeaveEvent, data, left, pixel, keys);
            left.RaiseEvent(e);
            left.OnDragLeave();
        }

        /// <summary>The data was dropped at <paramref name="pixel"/>: what was done.</summary>
        public DragDropEffects Drop(Pixel pixel, IDataObject data, DragDropEffects allowed, KeyModifiers keys)
        {
            DragDropEffects over = Over(pixel, data, allowed, keys);
            FigureElement target = current;
            current = null;
            if (target == null) return DragDropEffects.None;
            if (over == DragDropEffects.None)
            {
                target.RaiseEvent(new DragEventArgs(DragDrop.DragLeaveEvent, data, target, pixel, keys));
                target.OnDragLeave();
                return DragDropEffects.None;
            }
            var e = new DragEventArgs(DragDrop.DropEvent, data, target, pixel, keys) { DragEffects = over };
            target.RaiseEvent(e);
            if (!e.Handled) target.OnDrop(e);
            target.OnDragLeave();
            return DragDrop.Single(e.DragEffects & allowed);
        }

        private DragDropEffects Raise(RoutedEvent<DragEventArgs> kind, Pixel pixel, IDataObject data, DragDropEffects allowed, KeyModifiers keys)
        {
            var e = new DragEventArgs(kind, data, current, pixel, keys) { DragEffects = DragDrop.Preferred(allowed, keys) };
            FigureElement target = current;
            target.RaiseEvent(e);
            // the element's own handling (a list placing the rows) after the handlers, unless one handled it
            if (!e.Handled)
            {
                if (kind == DragDrop.DragOverEvent || kind == DragDrop.DragEnterEvent) target.OnDragOver(e);
            }
            DragDropEffects effects = e.DragEffects & allowed;
            return (effects & e.DragEffects) == 0 ? DragDropEffects.None : PreferredOf(effects, keys);
        }

        private static DragDropEffects PreferredOf(DragDropEffects effects, KeyModifiers keys)
        {
            return DragDrop.Preferred(effects, keys);
        }

        // the topmost element under the pointer, or the first container above it, that takes drops
        private FigureElement TargetAt(Pixel pixel)
        {
            for (FigureElement e = input.TopmostAt(pixel); e != null; e = e.RoutingParent)
                if (e.AllowDrop) return e;
            return null;
        }
    }

    /// <summary>
    /// A drag inside the figure, in a control without the system's drag and drop (or in tests): it has the mouse and Esc
    /// until the button goes up, and draws a ghost of the data by the pointer.
    /// </summary>
    internal sealed class DragSession
    {
        private readonly UserInputProcessor input;
        private readonly IDataObject data;
        private readonly DragDropEffects allowed;
        private readonly TaskCompletionSource<DragDropEffects> done = new TaskCompletionSource<DragDropEffects>(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly DragGhost ghost;
        private readonly FigureCursor cursorBefore;
        private Pixel pixel;
        private double lastOver;

        private readonly Action<DragDropEffects> completed;

        public DragSession(UserInputProcessor input, IDataObject data, DragDropEffects allowed, Pixel start, Action<DragDropEffects> completed)
        {
            this.input = input;
            this.completed = completed;
            this.data = data;
            this.allowed = allowed;
            pixel = start;
            cursorBefore = input.Cursor;
            ghost = new DragGhost(DragGhost.Describe(data));
            input.Figure.Add(ghost);
            Move(start, null);
        }

        public Task<DragDropEffects> Task { get { return done.Task; } }

        private KeyModifiers Keys { get { return PointerEventArgs.From(input.Keys.Modifiers); } }

        /// <summary>Takes every action while the drag lasts; returns true to redraw.</summary>
        public bool Process(IUserAction action)
        {
            var key = action as UserActions.KeyDown;
            if (key != null && key.Key == Key.Escape) { Finish(cancelled: true); return true; }
            if (action is IKeyboardAction) { Move(pixel, null); return true; }   // a modifier changes the effect
            if (action is UserActions.MouseLeave) { input.DropTargets.Leave(data, pixel, Keys); ghost.Effect = DragDropEffects.None; ghost.IsVisible = false; return true; }
            var mouse = action as IMouseAction;
            if (mouse == null) return false;
            var button = action as IMouseButtonAction;
            if (button != null && !button.IsPressed && button.Button == MouseButton.Left) { pixel = button.Pixel; Finish(cancelled: false); return true; }
            // the same place again changes nothing (the ticks raise DragOver while it rests)
            if (action is UserActions.MouseMove && (mouse.Pixel.X != pixel.X || mouse.Pixel.Y != pixel.Y || !ghost.IsVisible)) Move(mouse.Pixel, action);
            return false;
        }

        /// <summary>A few times a second while the drag rests: DragOver again (a list scrolls by its edge, a node opens).</summary>
        public void Tick(double now)
        {
            if (now - lastOver < 0.1 || !ghost.IsVisible) return;
            Move(pixel, null);
        }

        private void Move(Pixel at, IUserAction action)
        {
            pixel = at;
            lastOver = UserInputProcessor.Now();
            DragDropEffects effect = input.DropTargets.Over(at, data, allowed, Keys);
            ghost.IsVisible = true;
            if (ghost.At.X != at.X || ghost.At.Y != at.Y || ghost.Effect != effect)
            {
                ghost.At = at;
                ghost.Effect = effect;
                ghost.Invalidate();
            }
            input.Cursor = effect == DragDropEffects.None ? FigureCursor.No : FigureCursor.Default;
        }

        private void Finish(bool cancelled)
        {
            DragDropEffects effect = DragDropEffects.None;
            if (cancelled) input.DropTargets.Leave(data, pixel, Keys);
            else effect = input.DropTargets.Drop(pixel, data, allowed, Keys);
            input.Figure.Remove(ghost);
            input.Cursor = cursorBefore;
            input.DragSession = null;
            if (completed != null) completed(effect);
            done.TrySetResult(effect);
        }
    }

    /// <summary>What a drag inside the figure shows by the pointer: the data (a text, a number of items) and the effect.</summary>
    internal sealed class DragGhost : FigureElement, ISkiaRenderable
    {
        private readonly string text;

        public DragGhost(string text)
        {
            this.text = text;
            Placement = WholeFigure.Instance;
            ZIndex = 6000;
        }

        public Pixel At { get; set; }

        public DragDropEffects Effect { get; set; }

        public override bool IsHitTestVisible { get { return false; } }

        /// <summary>A line about the data: its text (first line, shortened), else its files, else its first format.</summary>
        public static string Describe(IDataObject data)
        {
            string text = data.GetText();
            if (string.IsNullOrEmpty(text))
            {
                var files = data.GetFiles();
                if (files != null)
                {
                    IStorageItem[] all = files.ToArray();
                    text = all.Length == 1 ? all[0].Name : all.Length + " files";
                }
            }
            if (string.IsNullOrEmpty(text)) text = data.GetDataFormats().FirstOrDefault() ?? "";
            string[] lines = text.Replace("\r", "").Split('\n');
            string first = lines[0];
            if (first.Length > 40) first = first.Substring(0, 39) + "…";
            if (lines.Length > 1) first += "  +" + (lines.Length - 1);
            return first;
        }

        public void Render(SKCanvas canvas, PixelRect rect, SkiaRenderOptions options)
        {
            Controls.ControlStyle s = Controls.ControlStyle.Light();
            string badge = Effect == DragDropEffects.Copy ? "+" : Effect == DragDropEffects.Link ? "↗" : Effect == DragDropEffects.None ? "⊘" : "";
            using (SKPaint paint = Controls.ControlPainter.Text(s.FontName, s.FontSize, false, s.TextColor))
            {
                float w = paint.MeasureText(text) + (badge.Length > 0 ? 22 : 0) + 16, h = s.FontSize + 12;
                var box = SKRect.Create(At.X + 14, At.Y + 10, w, h);
                using (SKPaint fill = Controls.ControlPainter.Fill(s.FillColor.WithAlpha(230))) canvas.DrawRoundRect(box, 5, 5, fill);
                using (SKPaint border = Controls.ControlPainter.Stroke(s.BorderColor, 1)) canvas.DrawRoundRect(box, 5, 5, border);
                Controls.ControlPainter.DrawTextMiddle(canvas, text, box.Left + 8, box.MidY, paint);
                if (badge.Length > 0)
                {
                    var spot = SKRect.Create(box.Right - 22, box.Top + (h - 16) / 2, 16, 16);
                    ScottPlot.Color color = Effect == DragDropEffects.None ? new ScottPlot.Color(220, 38, 38) : new ScottPlot.Color(15, 108, 189);
                    using (SKPaint dot = Controls.ControlPainter.Fill(color)) canvas.DrawOval(spot, dot);
                    using (SKPaint mark = Controls.ControlPainter.Text(s.FontName, 11, true, ScottPlot.Colors.White))
                    {
                        float mw = mark.MeasureText(badge);
                        Controls.ControlPainter.DrawTextMiddle(canvas, badge, spot.MidX - mw / 2, spot.MidY, mark);
                    }
                }
            }
        }
    }
}
