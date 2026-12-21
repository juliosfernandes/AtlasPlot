using System;
using System.Collections.Generic;
using System.Linq;
using AtlasPlot.Animations;
using AtlasPlot.Interactivity;
using AtlasPlot.Interactivity.UserActions;
using AtlasPlot.Skia;
using SkiaSharp;
using Color = ScottPlot.Color;
using Pixel = ScottPlot.Pixel;
using PixelRect = ScottPlot.PixelRect;

namespace AtlasPlot.Controls
{
    /// <summary>The kind of a toast: its icon and accent color.</summary>
    public enum ToastKind
    {
        /// <summary>Information (blue).</summary>
        Info,
        /// <summary>Something went well (green).</summary>
        Success,
        /// <summary>A warning (amber).</summary>
        Warning,
        /// <summary>An error (red).</summary>
        Error,
    }

    /// <summary>Where toasts stack.</summary>
    public enum ToastPosition
    {
        /// <summary>The top right corner, newest on top.</summary>
        TopRight,
        /// <summary>The bottom right corner, newest at the bottom.</summary>
        BottomRight,
        /// <summary>The top middle.</summary>
        TopCenter,
        /// <summary>The bottom middle.</summary>
        BottomCenter,
        /// <summary>The top left corner.</summary>
        TopLeft,
        /// <summary>The bottom left corner.</summary>
        BottomLeft,
    }

    /// <summary>The look of toasts. Presets: <see cref="Light"/> (the default), <see cref="Dark"/>, <see cref="Frosted"/>.</summary>
    public class ToastStyle
    {
        /// <summary>Background.</summary>
        public Color FillColor { get; set; } = new Color(255, 255, 255);
        /// <summary>The message.</summary>
        public Color TextColor { get; set; } = new Color(17, 24, 39);
        /// <summary>Border (transparent: none).</summary>
        public Color BorderColor { get; set; } = new Color(229, 231, 235);
        /// <summary>Corner radius.</summary>
        public float CornerRadius { get; set; } = 10;
        /// <summary>Width of a toast, in pixels.</summary>
        public float Width { get; set; } = 320;
        /// <summary>Font family (null: the default font).</summary>
        public string FontName { get; set; }
        /// <summary>Text size, in pixels.</summary>
        public float FontSize { get; set; } = 13;
        /// <summary>Shadow (transparent: none).</summary>
        public Color ShadowColor { get; set; } = new Color(0, 0, 0, 45);
        /// <summary>Frosted glass: blur of what lies below (0: none).</summary>
        public float BackdropBlur { get; set; }
        /// <summary>Accent of <see cref="ToastKind.Info"/>.</summary>
        public Color InfoColor { get; set; } = new Color(37, 99, 235);
        /// <summary>Accent of <see cref="ToastKind.Success"/>.</summary>
        public Color SuccessColor { get; set; } = new Color(22, 163, 74);
        /// <summary>Accent of <see cref="ToastKind.Warning"/>.</summary>
        public Color WarningColor { get; set; } = new Color(217, 119, 6);
        /// <summary>Accent of <see cref="ToastKind.Error"/>.</summary>
        public Color ErrorColor { get; set; } = new Color(220, 38, 38);

        /// <summary>A copy to change without touching this one.</summary>
        public ToastStyle Clone() { return (ToastStyle)MemberwiseClone(); }

        /// <summary>White cards.</summary>
        public static ToastStyle Light() { return new ToastStyle(); }

        /// <summary>Dark cards.</summary>
        public static ToastStyle Dark()
        {
            return new ToastStyle
            {
                FillColor = new Color(31, 41, 55), TextColor = new Color(243, 244, 246), BorderColor = new Color(55, 65, 81),
                ShadowColor = new Color(0, 0, 0, 90), InfoColor = new Color(96, 165, 250), SuccessColor = new Color(74, 222, 128),
                WarningColor = new Color(251, 191, 36), ErrorColor = new Color(248, 113, 113),
            };
        }

        /// <summary>Frosted glass cards.</summary>
        public static ToastStyle Frosted()
        {
            return new ToastStyle { FillColor = new Color(255, 255, 255, 150), BorderColor = new Color(255, 255, 255, 210), BackdropBlur = 14 };
        }
    }

    /// <summary>One notification of <see cref="Toasts"/>.</summary>
    public sealed class Toast
    {
        internal Toast(string message, ToastKind kind, double seconds, string actionText, Action action)
        {
            Message = message; Kind = kind; Seconds = seconds; ActionText = actionText; Action = action;
        }

        /// <summary>The message.</summary>
        public string Message { get; private set; }
        /// <summary>Its kind.</summary>
        public ToastKind Kind { get; private set; }
        /// <summary>Seconds it stays (0 or less: until closed).</summary>
        public double Seconds { get; private set; }
        /// <summary>The text of its action button (null: none).</summary>
        public string ActionText { get; private set; }
        /// <summary>What its action button does.</summary>
        public Action Action { get; private set; }
        /// <summary>True once it went away.</summary>
        public bool IsDismissed { get; internal set; }

        internal double Shown = double.NaN, Left;   // time it appeared, seconds left
        internal double Opacity = 1;
        internal SKRect Rect, Close, ActionRect;
    }

    /// <summary>
    /// Notifications of a figure (<see cref="FigureToastExtensions.Toasts"/>): short messages stacked in a corner, each
    /// with the icon and color of its <see cref="ToastKind"/>, a close button and optionally an action ("Undo").
    /// They fade in and go away after their time; the mouse over them pauses it.
    /// </summary>
    public class Toasts : FigureElement, ISkiaRenderable, IInputElement, IHoverable, IBackdropBlur
    {
        private readonly List<Toast> toasts = new List<Toast>();
        private IFrameUpdate clock;
        private double last = double.NaN;
        private bool hovered;
        private int hoverPart = -1;   // index * 2 (+1: the action)

        internal Toasts() { Placement = new StackPlacement(this); IsExported = false; }

        /// <summary>The look.</summary>
        public ToastStyle Style { get { return style; } set { SetProperty(ref style, value); SetByHand("Style"); } }
        private ToastStyle style = ToastStyle.Light();
        /// <inheritdoc/>
        protected internal override float InkOverflow { get { return ControlPainter.ShadowRoom(Style.ShadowColor, 16, 4); } }

        /// <summary>Where they stack.</summary>
        public ToastPosition Position { get { return position; } set { SetProperty(ref position, value); } }
        private ToastPosition position = ToastPosition.TopRight;

        /// <summary>The most shown at once (the oldest go first).</summary>
        public int MaxVisible { get { return maxVisible; } set { SetProperty(ref maxVisible, value); } }
        private int maxVisible = 4;

        /// <summary>The toasts shown now, oldest first.</summary>
        public IReadOnlyList<Toast> Shown { get { return toasts; } }

        /// <inheritdoc/>
        protected override int DefaultZIndex { get { return 2500; } }

        /// <summary>Shows <paramref name="message"/> for <paramref name="seconds"/> (0: until closed), with an action button when <paramref name="actionText"/> is given.</summary>
        public Toast Show(string message, ToastKind kind = ToastKind.Info, double seconds = 4, string actionText = null, Action action = null)
        {
            var toast = new Toast(message, kind, seconds, actionText, action) { Left = seconds };
            toasts.Add(toast);
            while (toasts.Count > MaxVisible) Dismiss(toasts[0]);
            if (clock == null && Figure != null)
            {
                clock = new FrameUpdate(Tick);
                Figure.FrameUpdates.Add(clock);
            }
            return toast;
        }

        /// <summary>Takes <paramref name="toast"/> away.</summary>
        public void Dismiss(Toast toast)
        {
            if (toast == null || toast.IsDismissed) return;
            toast.IsDismissed = true;
            toasts.Remove(toast);
        }

        private bool Tick(double time)
        {
            double dt = double.IsNaN(last) ? 0 : time - last;
            last = time;
            foreach (Toast t in toasts.ToList())
            {
                if (double.IsNaN(t.Shown)) t.Shown = time;
                t.Opacity = Math.Min(1, (time - t.Shown) / 0.2);   // fades in
                if (t.Seconds <= 0 || hovered) continue;            // the mouse over them pauses the time
                t.Left -= dt;
                if (t.Left < 0.25) t.Opacity = Math.Max(0, t.Left / 0.25);   // fades out
                if (t.Left <= 0) Dismiss(t);
            }
            if (toasts.Count > 0) return true;
            if (Figure != null) Figure.FrameUpdates.Remove(clock);
            clock = null;
            last = double.NaN;
            return false;
        }

        /// <summary>The place of the stack: the rectangle around the toasts shown (nothing when there are none).</summary>
        private sealed class StackPlacement : Placement
        {
            private readonly Toasts owner;
            public StackPlacement(Toasts owner) { this.owner = owner; }
            public override PixelRect Resolve(PixelRect area, Func<FigureElement, PixelRect> rectOf)
            {
                owner.Arrange(area);
                if (owner.toasts.Count == 0) return new PixelRect(area.Left, area.Left, area.Top, area.Top);
                float l = owner.toasts.Min(t => t.Rect.Left) - 20, r = owner.toasts.Max(t => t.Rect.Right) + 20;
                float top = owner.toasts.Min(t => t.Rect.Top) - 20, bottom = owner.toasts.Max(t => t.Rect.Bottom) + 20;
                return new PixelRect(l, r, bottom, top);
            }
        }

        private float HeightOf(Toast t, SKPaint text, out List<string> lines)
        {
            lines = Wrap(t.Message, text, Style.Width - 48 - 30 - (t.ActionText != null ? text.MeasureText(t.ActionText) + 24 : 0));
            return Math.Max(44, lines.Count * Style.FontSize * 1.4f + 24);
        }

        private static List<string> Wrap(string message, SKPaint paint, float max)
        {
            var lines = new List<string>();
            foreach (string paragraph in (message ?? "").Split('\n'))
            {
                string line = "";
                foreach (string word in paragraph.Split(' '))
                {
                    string next = line.Length == 0 ? word : line + " " + word;
                    if (line.Length > 0 && paint.MeasureText(next) > max) { lines.Add(line); line = word; }
                    else line = next;
                }
                lines.Add(line);
            }
            return lines;
        }

        private void Arrange(PixelRect area)
        {
            const float margin = 12, gap = 8;
            float w = Math.Min(Style.Width, area.Width - 2 * margin);
            bool top = Position == ToastPosition.TopRight || Position == ToastPosition.TopCenter || Position == ToastPosition.TopLeft;
            float x = Position == ToastPosition.TopLeft || Position == ToastPosition.BottomLeft ? area.Left + margin
                : Position == ToastPosition.TopCenter || Position == ToastPosition.BottomCenter ? (area.Left + area.Right - w) / 2
                : area.Right - margin - w;
            float y = top ? area.Top + margin : area.Bottom - margin;
            using (SKPaint text = ControlPainter.Text(Style.FontName, Style.FontSize, false, Style.TextColor))
            {
                // newest nearest the corner
                IEnumerable<Toast> order = Enumerable.Reverse(toasts);
                foreach (Toast t in order)
                {
                    List<string> lines;
                    float h = HeightOf(t, text, out lines);
                    float ty = top ? y : y - h;
                    t.Rect = SKRect.Create(x, ty, w, h);
                    t.Close = SKRect.Create(t.Rect.Right - 28, t.Rect.Top + 8, 20, 20);
                    t.ActionRect = t.ActionText == null ? SKRect.Empty
                        : new SKRect(t.Close.Left - 8 - text.MeasureText(t.ActionText) - 16, t.Rect.MidY - 14, t.Close.Left - 8, t.Rect.MidY + 14);
                    y = top ? y + h + gap : y - h - gap;
                }
            }
        }

        private int PartAt(Pixel p)
        {
            for (int i = 0; i < toasts.Count; i++)
            {
                Toast t = toasts[i];
                if (!t.Rect.Contains(p.X, p.Y)) continue;
                if (t.Close.Contains(p.X, p.Y)) return i * 3;
                if (!t.ActionRect.IsEmpty && t.ActionRect.Contains(p.X, p.Y)) return i * 3 + 1;
                return i * 3 + 2;
            }
            return -1;
        }

        InputResult IInputElement.Execute(UserInputProcessor input, IUserAction action)
        {
            var mouse = action as IMouseAction;
            if (mouse == null) return InputResult.None;
            int part = PartAt(mouse.Pixel);
            if (part < 0) return InputResult.None;   // between the toasts: what is below gets it
            var button = mouse as IMouseButtonAction;
            if (button != null && button.Button == MouseButton.Left && !button.IsPressed)
            {
                Toast t = toasts[part / 3];
                if (part % 3 == 0) Dismiss(t);
                else if (part % 3 == 1) { Dismiss(t); input.RunMenuAction(t.Action); }
                return InputResult.Done;
            }
            if (mouse is MouseMove)
            {
                bool changed = part != hoverPart || !hovered;
                hoverPart = part;
                hovered = true;
                if (changed) Invalidate();   // only its own look changed
                return InputResult.Consumed;
            }
            return InputResult.Consumed;
        }

        void IHoverable.OnPointerEntered(ItemPointerEventArgs e) { }

        void IHoverable.OnPointerExited(ItemPointerEventArgs e) { hovered = false; hoverPart = -1; }

        float IBackdropBlur.BackdropBlur { get { return Style.BackdropBlur; } }

        IEnumerable<SKRoundRect> IBackdropBlur.BackdropShapes { get { return toasts.Select(t => new SKRoundRect(t.Rect, Style.CornerRadius)).ToList(); } }

        private Color Accent(ToastKind kind)
        {
            switch (kind)
            {
                case ToastKind.Success: return Style.SuccessColor;
                case ToastKind.Warning: return Style.WarningColor;
                case ToastKind.Error: return Style.ErrorColor;
                default: return Style.InfoColor;
            }
        }

        /// <inheritdoc/>
        public void Render(SKCanvas canvas, PixelRect rect, SkiaRenderOptions options)
        {
            ToastStyle s = Style;
            using (SKPaint text = ControlPainter.Text(s.FontName, s.FontSize, false, s.TextColor))
                for (int i = 0; i < toasts.Count; i++)
                {
                    Toast t = toasts[i];
                    bool fading = t.Opacity < 1 && clock != null;
                    if (fading) canvas.SaveLayer(new SKPaint { Color = new SKColor(255, 255, 255, (byte)(255 * t.Opacity)) });
                    using (var shape = new SKRoundRect(t.Rect, s.CornerRadius))
                    {
                        ControlPainter.DrawShadow(canvas, shape, s.ShadowColor, 16, 4);
                        using (SKPaint fill = ControlPainter.Fill(s.FillColor)) canvas.DrawRoundRect(shape, fill);
                        if (s.BorderColor.A > 0) using (SKPaint border = ControlPainter.Stroke(s.BorderColor, 1)) canvas.DrawRoundRect(shape, border);
                        // a stripe of the kind's color along the left edge
                        canvas.Save();
                        canvas.ClipRoundRect(shape, SKClipOperation.Intersect, true);
                        using (SKPaint stripe = ControlPainter.Fill(Accent(t.Kind))) canvas.DrawRect(new SKRect(t.Rect.Left, t.Rect.Top, t.Rect.Left + 4, t.Rect.Bottom), stripe);
                        canvas.Restore();
                    }
                    DrawIcon(canvas, t.Kind, t.Rect.Left + 24, t.Rect.Top + 22, Accent(t.Kind));
                    List<string> lines;
                    HeightOf(t, text, out lines);
                    float y = t.Rect.Top + 12 + s.FontSize * 0.7f;
                    foreach (string line in lines) { ControlPainter.DrawTextMiddle(canvas, line, t.Rect.Left + 44, y, text); y += s.FontSize * 1.4f; }
                    if (t.ActionText != null)
                        using (SKPaint action = ControlPainter.Text(s.FontName, s.FontSize, true, Accent(t.Kind), SKTextAlign.Center))
                        {
                            if (hoverPart == i * 3 + 1 && !options.Vector)
                                using (SKPaint hi = ControlPainter.Fill(Accent(t.Kind).WithAlpha(28))) canvas.DrawRoundRect(t.ActionRect, 6, 6, hi);
                            ControlPainter.DrawTextMiddle(canvas, t.ActionText, t.ActionRect.MidX, t.ActionRect.MidY, action);
                        }
                    using (SKPaint x = ControlPainter.Stroke(s.TextColor.WithAlpha((byte)(hoverPart == i * 3 ? 230 : 120)), 1.5f))
                    {
                        SKRect c = t.Close;
                        canvas.DrawLine(c.MidX - 4, c.MidY - 4, c.MidX + 4, c.MidY + 4, x);
                        canvas.DrawLine(c.MidX - 4, c.MidY + 4, c.MidX + 4, c.MidY - 4, x);
                    }
                    if (fading) canvas.Restore();
                }
        }

        private static void DrawIcon(SKCanvas canvas, ToastKind kind, float cx, float cy, Color color)
        {
            using (SKPaint fill = ControlPainter.Fill(color)) canvas.DrawCircle(cx, cy, 10, fill);
            using (SKPaint ink = ControlPainter.Stroke(new Color(255, 255, 255), 2))
            using (SKPaint dot = ControlPainter.Fill(new Color(255, 255, 255)))
            {
                switch (kind)
                {
                    case ToastKind.Success: ControlPainter.DrawCheck(canvas, SKRect.Create(cx - 7, cy - 7, 14, 14), new Color(255, 255, 255), 2.2f); break;
                    case ToastKind.Error:
                        canvas.DrawLine(cx - 4, cy - 4, cx + 4, cy + 4, ink);
                        canvas.DrawLine(cx - 4, cy + 4, cx + 4, cy - 4, ink);
                        break;
                    case ToastKind.Warning:
                        canvas.DrawLine(cx, cy - 5, cx, cy + 1.5f, ink);
                        canvas.DrawCircle(cx, cy + 5, 1.3f, dot);
                        break;
                    default:
                        canvas.DrawCircle(cx, cy - 5, 1.3f, dot);
                        canvas.DrawLine(cx, cy - 1.5f, cx, cy + 5, ink);
                        break;
                }
            }
        }
    }

    /// <summary>Toasts for a figure.</summary>
    public static class FigureToastExtensions
    {
        /// <summary>The toasts of <paramref name="figure"/> (made the first time it is asked for).</summary>
        public static Toasts Toasts(this Figure figure)
        {
            Toasts toasts = figure.Elements.OfType<Toasts>().FirstOrDefault();
            if (toasts == null)
            {
                toasts = new Toasts();
                figure.Add(toasts);
            }
            return toasts;
        }
    }
}
