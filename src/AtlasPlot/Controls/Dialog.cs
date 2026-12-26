using System;
using System.Collections.Generic;
using System.Linq;
using AtlasPlot.Interactivity;
using AtlasPlot.Interactivity.UserActions;
using AtlasPlot.Skia;
using SkiaSharp;
using Color = ScottPlot.Color;
using Pixel = ScottPlot.Pixel;
using PixelRect = ScottPlot.PixelRect;

namespace AtlasPlot.Controls
{
    /// <summary>
    /// A modal dialog drawn in the figure: the figure is dimmed and takes no input while it is open; a card in the
    /// middle shows a title, a message, any controls added to it, and a row of buttons. Enter presses the first button
    /// (the default, drawn in the accent color), Escape closes it with no result. <see cref="Closed"/> tells which
    /// button closed it (<see cref="Result"/>).
    /// </summary>
    public class Dialog : StackContainer
    {
        private const float ButtonHeight = 32;
        private readonly Backdrop backdrop;
        private int hover = -1, pressed = -1;
        private int focusPart = -1;           // the button Tab is at (-1: none yet)
        private IInputElement returnFocus;   // what had the keyboard before it opened

        /// <summary>A dialog with no title yet, for a page.</summary>
        public Dialog() : this("") { }

        /// <summary>A dialog titled <paramref name="title"/> with <paramref name="message"/> and <paramref name="buttons"/> (default: OK).</summary>
        public Dialog(string title, string message = null, params string[] buttons)
        {
            Title = title;
            Message = message;
            Buttons = new List<string>(buttons != null && buttons.Length > 0 ? buttons : new[] { "OK" });
            backdrop = new Backdrop(this);
            PreferredWidth = 360;
            Placement = new AnchorPlacement(AnchorEdges.None);   // centered, at its desired size
            Style = PanelStyle.Light();
            Style.ShadowBlur = 30;
            Style.ShadowColor = new Color(0, 0, 0, 70);
            Style.CornerRadius = 8;
            LooksDefault();
        }

        /// <summary>The title.</summary>
        public string Title { get { return titleValue; } set { SetProperty(ref titleValue, value); } }
        private string titleValue;
        /// <summary>The message under the title (wrapped; null: none).</summary>
        public string Message { get { return messageValue; } set { SetProperty(ref messageValue, value); } }
        private string messageValue;
        /// <summary>The buttons, left to right in reading order; the first is the default (Enter).</summary>
        public List<string> Buttons { get; private set; }
        /// <summary>The button that closed it, or null (Escape).</summary>
        public string Result { get; private set; }
        /// <summary>How dark the figure gets behind it.</summary>
        public Color BackdropColor { get { return backdropColor; } set { SetProperty(ref backdropColor, value); } }
        private Color backdropColor = new Color(0, 0, 0, 102);
        /// <summary>The look of the default button.</summary>
        public ControlStyle DefaultButtonStyle { get { return defaultButtonStyle; } set { SetProperty(ref defaultButtonStyle, value); SetByHand("DefaultButtonStyle"); } }
        private ControlStyle defaultButtonStyle = ControlStyle.Accent();
        /// <summary>The look of the other buttons.</summary>
        public ControlStyle ButtonStyle { get { return buttonStyle; } set { SetProperty(ref buttonStyle, value); SetByHand("ButtonStyle"); } }
        private ControlStyle buttonStyle = ControlStyle.Light();

        /// <summary>Raised when it closes; <see cref="Result"/> says how.</summary>
        public event EventHandler Closed;

        /// <inheritdoc/>
        protected override int DefaultZIndex { get { return 3000; } }

        /// <inheritdoc/>
        protected override bool FocusableByDefault { get { return true; } }

        internal override bool TakesAllKeys { get { return true; } }

        internal override int FocusParts { get { return Buttons.Count; } }

        internal override int FocusPart { get { return focusPart; } set { focusPart = value; } }

        internal override PixelRect FocusRing(PixelRect rect)
        {
            if (focusPart < 0 || focusPart >= Buttons.Count) return default(PixelRect);
            SKRect b = ButtonRect(rect, focusPart);
            return new PixelRect(b.Left, b.Right, b.Bottom, b.Top);
        }

        /// <summary>True while it is shown.</summary>
        public bool IsOpen { get { return Figure != null; } }

        /// <summary>Shows a dialog in <paramref name="figure"/> and returns it.</summary>
        public static Dialog Show(Figure figure, string title, string message = null, params string[] buttons)
        {
            var dialog = new Dialog(title, message, buttons);
            dialog.Show(figure);
            return dialog;
        }

        /// <summary>Shows this dialog in <paramref name="figure"/>: it takes the keyboard and all the input.</summary>
        public void Show(Figure figure)
        {
            if (figure == null) throw new ArgumentNullException(nameof(figure));
            Result = null;
            figure.Add(backdrop, new PixelPlacement(new PixelRect(-100000, 100000, 100000, -100000)));   // all of the figure
            figure.Add(this, Placement);
            returnFocus = figure.Input.KeyboardFocus;
            focusPart = -1;
            figure.Input.KeyboardFocus = this;
            figure.Layout(figure.Input.Width, figure.Input.Height);
        }

        /// <summary>Closes it with <paramref name="result"/> (a button's text, or null).</summary>
        public void Close(string result = null)
        {
            Figure figure = Figure;
            if (figure == null) return;
            Result = result;
            figure.Remove(this);
            figure.Remove(backdrop);
            // the keyboard goes back to where it was
            var before = returnFocus as FigureElement;
            figure.Input.KeyboardFocus = before != null && before.Figure == figure ? returnFocus : null;
            returnFocus = null;
            RaiseChanged(Closed);
        }

        // PreferredWidth, or narrower in a narrow figure (a phone), with a margin on each side
        private float CardWidth
        {
            get
            {
                float wanted = Width > 0 ? Width : PreferredWidth;
                float figure = Figure != null ? Figure.LastWidth : 0;
                return figure > 0 ? Math.Max(120, Math.Min(wanted, figure - 24)) : wanted;
            }
        }

        /// <inheritdoc/>
        protected internal override PixelRect Viewport(PixelRect rect)
        {
            // the children are seen down to the buttons: the last one's border and focus ring are not cut
            PixelRect r = base.Viewport(rect);
            return new PixelRect(r.Left, r.Right, Math.Min(rect.Bottom, rect.Bottom - FooterHeight + Style.Padding), r.Top);
        }

        private float MessageHeight
        {
            get { return string.IsNullOrEmpty(Message) ? 0 : Lines().Count * Style.TitleFontSize * 1.4f + 6; }
        }

        private List<string> Lines()
        {
            var lines = new List<string>();
            float max = CardWidth - 2 * Style.Padding - 8;
            using (SKPaint p = ControlPainter.Text(Style.FontName, Style.TitleFontSize - 1, false, Style.TitleColor))
                foreach (string paragraph in (Message ?? "").Split('\n'))
                {
                    string line = "";
                    foreach (string word in paragraph.Split(' '))
                    {
                        string next = line.Length == 0 ? word : line + " " + word;
                        if (line.Length > 0 && p.MeasureText(next) > max) { lines.Add(line); line = word; }
                        else line = next;
                    }
                    lines.Add(line);
                }
            return lines;
        }

        /// <inheritdoc/>
        protected override float HeaderHeight
        {
            // no title and no message: no band for them (a box of its own, as a palette of commands)
            get { return string.IsNullOrEmpty(Title) && MessageHeight == 0 ? Style.Padding : Style.Padding + Style.TitleFontSize + 14 + MessageHeight; }
        }

        /// <inheritdoc/>
        protected override float FooterHeight { get { return Buttons.Count == 0 ? Style.Padding : ButtonHeight + 2 * Style.Padding; } }

        /// <inheritdoc/>
        public override ScottPlot.PixelSize DesiredSize
        {
            get
            {
                float body = Children.Any(c => c.IsVisible) ? ContentHeight + Style.Padding : 0;
                return new ScottPlot.PixelSize(CardWidth, HeaderHeight + body + FooterHeight);
            }
        }

        private SKRect ButtonRect(PixelRect r, int i)
        {
            // right-aligned, the default one last (at the right, where the eye ends)
            float x = r.Right - Style.Padding, y = r.Bottom - Style.Padding - ButtonHeight;
            for (int k = 0; k < Buttons.Count; k++)
            {
                ControlStyle st = k == 0 ? DefaultButtonStyle : ButtonStyle;
                float w = Math.Max(80, ControlPainter.Measure(Buttons[k], st).Width);
                if (k == i) return new SKRect(x - w, y, x, y + ButtonHeight);
                x -= w + 8;
            }
            return SKRect.Empty;
        }

        private int ButtonAt(Pixel p)
        {
            for (int i = 0; i < Buttons.Count; i++) if (ButtonRect(LastRect, i).Contains(p.X, p.Y)) return i;
            return -1;
        }

        /// <inheritdoc/>
        protected override InputResult OnFooterInput(UserInputProcessor input, IUserAction action, Pixel pixel)
        {
            var button = action as IMouseButtonAction;
            if (button == null || button.Button != MouseButton.Left) return InputResult.Consumed;
            int at = ButtonAt(pixel);
            if (button.IsPressed) { pressed = at; return InputResult.Done; }
            int was = pressed;
            pressed = -1;
            if (was >= 0 && was == at) Close(Buttons[at]);
            return InputResult.Done;
        }

        /// <inheritdoc/>
        protected override bool OnHover(Pixel? pixel)
        {
            int now = pixel.HasValue ? ButtonAt(pixel.Value) : -1;
            if (now == hover) return false;
            hover = now;
            return true;
        }

        /// <inheritdoc/>
        protected override InputResult OnKey(UserInputProcessor input, Key key)
        {
            // the button Tab is at, otherwise the default one
            bool onButton = IsFocused && focusPart >= 0 && focusPart < Buttons.Count;
            if ((key.Equals(Key.Enter) || (onButton && key.Equals(Key.Space))) && Buttons.Count > 0) { Close(Buttons[onButton ? focusPart : 0]); return InputResult.Done; }
            if (key.Equals(Key.Escape)) { Close(null); return InputResult.Done; }
            return InputResult.Consumed;
        }

        /// <inheritdoc/>
        protected override InputResult Execute(UserInputProcessor input, IUserAction action)
        {
            if (action is IKeyboardAction && !(action is KeyDown)) return InputResult.Consumed;
            InputResult r = base.Execute(input, action);
            // a controller of the dialog (a text field) may take the keyboard; when it lets it go, the dialog takes it back
            if (Figure != null && input.KeyboardFocus == null) input.KeyboardFocus = this;
            return r.Handled ? r : InputResult.Consumed;
        }

        /// <inheritdoc/>
        protected override void DrawHeader(SKCanvas canvas, PixelRect rect, SkiaRenderOptions options)
        {
            PanelStyle s = Style;
            float top = rect.Top + s.Padding;
            DrawTitle(canvas, Title, rect.Left + s.Padding, top + (s.TitleFontSize + 10) / 2, rect.Right - s.Padding);
            if (string.IsNullOrEmpty(Message)) return;
            float y = top + s.TitleFontSize + 14 + s.TitleFontSize * 0.7f;
            using (SKPaint text = ControlPainter.Text(s.FontName, s.TitleFontSize - 1, false, s.TitleColor.WithAlpha(200)))
                foreach (string line in Lines())
                {
                    ControlPainter.DrawTextMiddle(canvas, line, rect.Left + s.Padding, y, text);
                    y += s.TitleFontSize * 1.4f;
                }
        }

        /// <inheritdoc/>
        protected override void DrawFooter(SKCanvas canvas, PixelRect rect, SkiaRenderOptions options)
        {
            for (int i = 0; i < Buttons.Count; i++)
            {
                SKRect b = ButtonRect(rect, i);
                ControlState state = pressed == i ? ControlState.Pressed : hover == i && !options.Vector ? ControlState.Hover : ControlState.Normal;
                ControlPainter.Draw(canvas, new PixelRect(b.Left, b.Right, b.Bottom, b.Top), i == 0 ? DefaultButtonStyle : ButtonStyle, state, Buttons[i]);
            }
        }

        /// <summary>The dimmed figure behind a dialog: it takes every click, so nothing below reacts.</summary>
        private sealed class Backdrop : FigureElement, ISkiaRenderable, IInputElement, IHoverable
        {
            private readonly Dialog dialog;
            public Backdrop(Dialog dialog) { this.dialog = dialog; }
            protected override int DefaultZIndex { get { return dialog.ZIndex - 1; } }
            public void Render(SKCanvas canvas, PixelRect rect, SkiaRenderOptions options)
            {
                using (SKPaint fill = ControlPainter.Fill(dialog.BackdropColor))
                    canvas.DrawRect(new SKRect(rect.Left, rect.Top, rect.Right, rect.Bottom), fill);
            }
            InputResult IInputElement.Execute(UserInputProcessor input, IUserAction action) { return InputResult.Consumed; }
            void IHoverable.OnPointerEntered(ItemPointerEventArgs e) { }
            void IHoverable.OnPointerExited(ItemPointerEventArgs e) { }
        }
    }
}
