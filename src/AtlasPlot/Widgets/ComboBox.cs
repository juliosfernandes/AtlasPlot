using System;
using System.Collections.Generic;
using AtlasPlot.Interactivity;
using AtlasPlot.Skia;
using SkiaSharp;
using Color = ScottPlot.Color;
using PixelRect = ScottPlot.PixelRect;

namespace AtlasPlot.Widgets
{
    /// <summary>
    /// A drop-down choice drawn in the figure: a box showing the chosen option, which opens a menu of
    /// <see cref="Options"/> below it (the chosen one checked). <see cref="SelectionChanged"/> tells when the choice
    /// changes. The box looks the way <see cref="Button.Style"/> says, the menu the way <see cref="MenuButton.MenuStyle"/> says.
    /// </summary>
    public class ComboBox : MenuButton
    {
        private int selected = -1;

        /// <summary>A box of <paramref name="options"/>, the first one chosen (none when there are none).</summary>
        public ComboBox(params string[] options) : base("")
        {
            Options = new List<string>(options);
            selected = Options.Count > 0 ? 0 : -1;
            MenuMatchesWidth = true;
        }

        /// <summary>The options, in order.</summary>
        public List<string> Options { get; private set; }

        /// <summary>Shown when nothing is chosen.</summary>
        public string Placeholder { get { return placeholder; } set { SetProperty(ref placeholder, value); } }
        private string placeholder = "Choose…";

        /// <summary>Raised when the choice changes (from the menu or from code).</summary>
        public event EventHandler SelectionChanged;

        /// <summary>The index of the chosen option (-1: none).</summary>
        public int SelectedIndex
        {
            get { return selected; }
            set
            {
                int v = value < -1 || value >= Options.Count ? -1 : value;
                if (v == selected) return;
                selected = v;
                RaiseChanged(SelectionChanged);
            }
        }

        /// <summary>The chosen option (null: none); setting it chooses that option.</summary>
        public string SelectedOption
        {
            get { return selected >= 0 && selected < Options.Count ? Options[selected] : null; }
            set { SelectedIndex = value == null ? -1 : Options.IndexOf(value); }
        }

        /// <inheritdoc/>
        public override ScottPlot.PixelSize DesiredSize
        {
            get
            {
                // the longest option, so the box does not change size with the choice
                float widest = 0;
                foreach (string o in Options) widest = Math.Max(widest, ControlPainter.Measure(o, Style).Width);
                widest = Math.Max(widest, ControlPainter.Measure(Placeholder, Style).Width);
                return new ScottPlot.PixelSize((float)Math.Ceiling(widest + 16), (float)Math.Ceiling(ControlPainter.Measure("Ag", Style).Height));
            }
        }

        /// <summary>Room before the text in the box, for a picture a subclass draws there.</summary>
        protected virtual float TextIndent { get { return 0; } }

        /// <inheritdoc/>
        protected override InputResult OnKey(Key key)
        {
            if (IsOpen || Options.Count == 0 || !(key.Equals(Key.Up) || key.Equals(Key.Down))) return base.OnKey(key);
            SelectedIndex = Math.Max(0, Math.Min(Options.Count - 1, selected + (key.Equals(Key.Down) ? 1 : -1)));
            return InputResult.Done;
        }

        /// <inheritdoc/>
        protected override void OnOpening()
        {
            Items.Clear();
            for (int i = 0; i < Options.Count; i++)
            {
                int index = i;
                Items.Add(new FigureMenuItem(Options[i], () => SelectedIndex = index) { IsChecked = i == selected });
            }
        }

        /// <inheritdoc/>
        public override void Render(SKCanvas canvas, PixelRect rect, SkiaRenderOptions options)
        {
            ControlState state = ControlPainter.StateOf(IsEnabled, IsPressed || IsOpen, IsPointerOver && !options.Vector);
            ControlPainter.Draw(canvas, rect, Style, state, null);
            string text = SelectedOption ?? Placeholder;
            Color color = !IsEnabled || SelectedOption == null ? Style.DisabledTextColor : Style.TextColor;
            float midY = (rect.Top + rect.Bottom) / 2 + (state == ControlState.Pressed ? 0.5f : 0);
            using (SKPaint paint = ControlPainter.Text(Style.FontName, Style.FontSize, Style.Bold, color))
            {
                canvas.Save();
                canvas.ClipRect(new SKRect(rect.Left, rect.Top, rect.Right - Style.PaddingX - 12, rect.Bottom));
                ControlPainter.DrawTextMiddle(canvas, text, rect.Left + Style.PaddingX + TextIndent, midY, paint);
                canvas.Restore();
            }
            float cx = rect.Right - Style.PaddingX + 2;
            using (SKPaint paint = ControlPainter.Stroke(IsEnabled ? Style.TextColor : Style.DisabledTextColor, 1.6f))
            using (var path = new SKPath())
            {
                bool up = IsOpen;
                path.MoveTo(cx - 4, up ? midY + 2 : midY - 2);
                path.LineTo(cx, up ? midY - 2 : midY + 2);
                path.LineTo(cx + 4, up ? midY + 2 : midY - 2);
                canvas.DrawPath(path, paint);
            }
        }
    }
}
