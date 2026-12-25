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
    /// <summary>The look of tooltips. Presets: <see cref="Dark"/> (the default), <see cref="Light"/>, <see cref="Frosted"/>.</summary>
    public class TooltipStyle
    {
        /// <summary>Background.</summary>
        public Color FillColor { get; set; } = new Color(255, 255, 255);
        /// <summary>Text.</summary>
        public Color TextColor { get; set; } = new Color(36, 36, 36);
        /// <summary>Border (transparent: none).</summary>
        public Color BorderColor { get; set; } = new Color(224, 224, 224);
        /// <summary>Corner radius.</summary>
        public float CornerRadius { get; set; } = 4;
        /// <summary>Space around the text.</summary>
        public float Padding { get; set; } = 7;
        /// <summary>Font family (null: the default font).</summary>
        public string FontName { get; set; }
        /// <summary>Text size, in pixels.</summary>
        public float FontSize { get; set; } = 12;
        /// <summary>The widest a tooltip gets before its text wraps.</summary>
        public float MaxWidth { get; set; } = 260;
        /// <summary>Shadow (transparent: none).</summary>
        public Color ShadowColor { get; set; } = new Color(0, 0, 0, 50);
        /// <summary>Frosted glass: blur of what lies below (0: none).</summary>
        public float BackdropBlur { get; set; }

        /// <summary>A copy to change without touching this one.</summary>
        public TooltipStyle Clone() { return (TooltipStyle)MemberwiseClone(); }

        /// <summary>Almost black, with white text.</summary>
        public static TooltipStyle Dark()
        {
            return new TooltipStyle { FillColor = new Color(41, 41, 41), TextColor = new Color(255, 255, 255), BorderColor = new Color(82, 82, 82) };
        }

        /// <summary>White, with dark text and a border (the default).</summary>
        public static TooltipStyle Light()
        {
            return new TooltipStyle();
        }

        /// <summary>Frosted glass.</summary>
        public static TooltipStyle Frosted()
        {
            return new TooltipStyle
            {
                FillColor = new Color(255, 255, 255, 150), TextColor = new Color(36, 36, 36), BorderColor = new Color(255, 255, 255, 200), BackdropBlur = 10,
            };
        }
    }

    /// <summary>
    /// The tooltips of a figure (<see cref="FigureTooltipExtensions.Tooltips"/>): a short text shown next to the
    /// mouse when it rests on an element (<see cref="Set(FigureElement, string)"/>) or on anything a provider recognizes
    /// (<see cref="Providers"/>, such as the point of a plot under the mouse). It appears after <see cref="Delay"/>
    /// and goes away when the mouse moves on or a button is pressed.
    /// </summary>
    public class Tooltips : FigureElement, ISkiaRenderable, IPointerWatcher, IBackdropBlur, IPopup
    {
        private readonly Dictionary<FigureElement, Func<string>> texts = new Dictionary<FigureElement, Func<string>>();
        private string text, pending;
        private Pixel at;
        private IFrameUpdate waiting;
        private double waitStart = double.NaN;

        internal Tooltips()
        {
            Placement = PopupPlacement.Instance;   // a tip may show over a ribbon too
            IsExported = false;
        }

        /// <summary>The look.</summary>
        public TooltipStyle Style { get { return style; } set { SetProperty(ref style, value); SetByHand("Style"); } }
        private TooltipStyle style = TooltipStyle.Light();

        /// <summary>Seconds the mouse rests before a tooltip shows (0: at once).</summary>
        public double Delay { get { return delayValue; } set { SetProperty(ref delayValue, value); } }
        private double delayValue = 0.5;

        /// <summary>
        /// Functions asked for a text at the mouse when no element with a tooltip is there (null: none), in order:
        /// for the plottables, a point, a region of the plot.
        /// </summary>
        public List<Func<Pixel, string>> Providers { get; } = new List<Func<Pixel, string>>();

        /// <summary>The text shown now (null: none).</summary>
        public string ShownText { get { return text; } }

        /// <inheritdoc/>
        public override bool IsHitTestVisible { get { return false; } }

        /// <inheritdoc/>
        protected override int DefaultZIndex { get { return 5000; } }   // above dialogs and their popups

        /// <summary>Shows <paramref name="tooltip"/> when the mouse rests on <paramref name="element"/> (null: none).</summary>
        public void Set(FigureElement element, string tooltip)
        {
            if (tooltip == null) texts.Remove(element);
            else texts[element] = () => tooltip;
        }

        /// <summary>Shows the text <paramref name="tooltip"/> gives at that moment (a value) when the mouse rests on <paramref name="element"/>.</summary>
        public void Set(FigureElement element, Func<string> tooltip)
        {
            if (tooltip == null) texts.Remove(element);
            else texts[element] = tooltip;
        }

        private string TextAt(Pixel p)
        {
            foreach (FigureElement e in Figure.ElementsAt(p))
            {
                Func<string> f;
                if (texts.TryGetValue(e, out f)) return f();
                var control = e as Control;
                if (control != null && !string.IsNullOrEmpty(control.ToolTip)) return control.ToolTip;
                if (e is ContextMenu) return null;   // nothing under an open menu
            }
            foreach (Func<Pixel, string> provider in Providers)
            {
                string s = provider(p);
                if (!string.IsNullOrEmpty(s)) return s;
            }
            return null;
        }

        bool IPointerWatcher.Watch(UserInputProcessor input, IUserAction action)
        {
            // the tooltips alone change, unless a delay starts: its frames draw everything
            if (action is MouseLeave || action is IMouseButtonAction || action is MouseWheelUp || action is MouseWheelDown)
            {
                if (Hide()) Invalidate();
                return false;
            }
            var move = action as MouseMove;
            if (move == null) return false;
            string now = TextAt(move.Pixel);
            if (now == text && text != null)
            {
                // follows the mouse
                if (move.Pixel.X != at.X || move.Pixel.Y != at.Y) Invalidate();
                at = move.Pixel;
                return false;
            }
            if (Hide()) Invalidate();
            if (now == null) return false;
            at = move.Pixel;
            if (Delay <= 0 || Figure == null) { text = now; Invalidate(); return false; }
            pending = now;
            waitStart = double.NaN;
            if (waiting == null)
            {
                waiting = new FrameUpdate(time =>
                {
                    if (double.IsNaN(waitStart)) waitStart = time;
                    if (time - waitStart < Delay) return true;
                    text = pending;
                    pending = null;
                    if (Figure != null) Figure.FrameUpdates.Remove(waiting);
                    waiting = null;
                    return false;
                });
                Figure.FrameUpdates.Add(waiting);
            }
            return true;   // a frame, so the control keeps drawing frames until the delay is over
        }

        private bool Hide()
        {
            bool shown = text != null;
            text = null;
            pending = null;
            if (waiting != null && Figure != null) Figure.FrameUpdates.Remove(waiting);
            waiting = null;
            return shown;
        }

        /// <summary>Shows <paramref name="tooltip"/> at <paramref name="pixel"/> now, until the mouse moves on: for tests and recipes.</summary>
        public void Show(string tooltip, Pixel pixel)
        {
            Hide();
            text = tooltip;
            at = pixel;
        }

        private List<string> Lines(SKPaint paint)
        {
            var lines = new List<string>();
            foreach (string paragraph in text.Split('\n'))
            {
                string line = "";
                foreach (string word in paragraph.Split(' '))
                {
                    string next = line.Length == 0 ? word : line + " " + word;
                    if (line.Length > 0 && paint.MeasureText(next) > Style.MaxWidth - 2 * Style.Padding) { lines.Add(line); line = word; }
                    else line = next;
                }
                lines.Add(line);
            }
            return lines;
        }

        bool IPopup.IsPopup { get { return true; } }

        Pixel IPopup.PopupAnchor { get { return at; } }

        SKRect IPopup.PopupBounds
        {
            get
            {
                if (text == null) return SKRect.Empty;
                List<string> lines;
                float lineHeight;
                SKRect b = Bubble(out lines, out lineHeight);
                return PopupPlacement.Bounds(new PixelRect(b.Left, b.Right, b.Bottom, b.Top), ControlPainter.ShadowRoom(Style.ShadowColor, 8, 2));
            }
        }

        void IPopup.Close() { if (Hide()) Invalidate(); }

        private SKRect Bubble(out List<string> lines, out float lineHeight)
        {
            PixelRect area = Figure != null && Figure.PopupArea != null ? Figure.PopupArea(at) : LastRect;
            using (SKPaint paint = ControlPainter.Text(Style.FontName, Style.FontSize, false, Style.TextColor))
            {
                lines = Lines(paint);
                lineHeight = Style.FontSize * 1.35f;
                float w = lines.Max(l => paint.MeasureText(l)) + 2 * Style.Padding;
                float h = lines.Count * lineHeight + 2 * Style.Padding - (lineHeight - Style.FontSize) + 2;
                float x = at.X + 12, y = at.Y + 20;   // below and to the right of the cursor
                if (x + w > area.Right - 2) x = at.X - 12 - w;
                if (y + h > area.Bottom - 2) y = at.Y - 10 - h;
                x = Math.Max(area.Left + 2, x);
                y = Math.Max(area.Top + 2, y);
                return SKRect.Create((float)Math.Round(x), (float)Math.Round(y), (float)Math.Ceiling(w), (float)Math.Ceiling(h));
            }
        }

        float IBackdropBlur.BackdropBlur { get { return text == null ? 0 : Style.BackdropBlur; } }

        IEnumerable<SKRoundRect> IBackdropBlur.BackdropShapes
        {
            get
            {
                if (text == null) yield break;
                List<string> lines;
                float lh;
                yield return new SKRoundRect(Bubble(out lines, out lh), Style.CornerRadius);
            }
        }

        /// <inheritdoc/>
        public void Render(SKCanvas canvas, PixelRect rect, SkiaRenderOptions options)
        {
            if (text == null) return;
            TooltipStyle s = Style;
            List<string> lines;
            float lineHeight;
            SKRect bubble = Bubble(out lines, out lineHeight);
            using (var shape = new SKRoundRect(bubble, s.CornerRadius))
            {
                ControlPainter.DrawShadow(canvas, shape, s.ShadowColor, 8, 2);
                using (SKPaint fill = ControlPainter.Fill(s.FillColor)) canvas.DrawRoundRect(shape, fill);
                if (s.BorderColor.A > 0)
                    using (SKPaint border = ControlPainter.Stroke(s.BorderColor, 1)) canvas.DrawRoundRect(shape, border);
            }
            using (SKPaint paint = ControlPainter.Text(s.FontName, s.FontSize, false, s.TextColor))
                for (int i = 0; i < lines.Count; i++)
                    ControlPainter.DrawTextMiddle(canvas, lines[i], bubble.Left + s.Padding, bubble.Top + s.Padding + 1 + s.FontSize / 2 + i * lineHeight, paint);
        }
    }

    /// <summary>Tooltips for a figure.</summary>
    public static class FigureTooltipExtensions
    {
        /// <summary>The tooltips of <paramref name="figure"/> (made the first time it is asked for).</summary>
        public static Tooltips Tooltips(this Figure figure)
        {
            Tooltips tips = figure.Elements.OfType<Tooltips>().FirstOrDefault();
            if (tips == null)
            {
                tips = new Tooltips();
                figure.Add(tips, PopupPlacement.Instance);
            }
            return tips;
        }
    }
}
