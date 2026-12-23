using System;
using System.Collections.Generic;
using AtlasPlot.Interactivity;
using AtlasPlot.Skia;
using SkiaSharp;
using Color = ScottPlot.Color;
using PixelRect = ScottPlot.PixelRect;
using AtlasPlot.Xml;

namespace AtlasPlot.Controls
{
    /// <summary>
    /// A drop-down choice drawn in the figure: a box showing the chosen option, which opens a menu of
    /// <see cref="Items"/> below it (the chosen one checked). <see cref="SelectionChanged"/> tells when the choice
    /// changes. The box looks the way <see cref="Button.Style"/> says, the menu the way <see cref="DropDownButton.MenuStyle"/> says.
    /// </summary>
    public class ComboBox : DropDownButton
    {
        private int selected = -1;

        /// <summary>A box of <paramref name="options"/>, the first one chosen (none when there are none).</summary>
        public ComboBox(params string[] options) : base("")
        {
            Items = new List<string>(options);
            selected = Items.Count > 0 ? 0 : -1;
            MenuMatchesWidth = true;
        }

        /// <summary>The options, in order.</summary>
        [Content]
        public List<string> Items { get; private set; }

        /// <summary>Shown when nothing is chosen.</summary>
        public string PlaceholderText { get { return placeholder; } set { SetProperty(ref placeholder, value); } }
        private string placeholder = "Choose…";

        /// <summary>Raised when the choice changes (from the menu or from code).</summary>
        public event EventHandler SelectionChanged;

        /// <summary>The index of the chosen option (-1: none).</summary>
        public int SelectedIndex
        {
            get { return selected; }
            set
            {
                int v = value < -1 || value >= Items.Count ? -1 : value;
                if (v == selected) return;
                selected = v;
                RaiseChanged(SelectionChanged);
            }
        }

        /// <summary>The chosen option (null: none); setting it chooses that option.</summary>
        public string SelectedItem
        {
            get { return selected >= 0 && selected < Items.Count ? Items[selected] : null; }
            set { SelectedIndex = value == null ? -1 : Items.IndexOf(value); }
        }

        /// <inheritdoc/>
        public override ScottPlot.PixelSize DesiredSize
        {
            get
            {
                // the longest option, so the box does not change size with the choice
                float widest = 0;
                foreach (string o in Items) widest = Math.Max(widest, ControlPainter.Measure(o, Style).Width);
                widest = Math.Max(widest, ControlPainter.Measure(PlaceholderText, Style).Width);
                return new ScottPlot.PixelSize((float)Math.Ceiling(widest + 16), (float)Math.Ceiling(ControlPainter.Measure("Ag", Style).Height));
            }
        }

        /// <summary>Room before the text in the box, for a picture a subclass draws there.</summary>
        protected virtual float TextIndent { get { return 0; } }

        /// <inheritdoc/>
        protected override InputResult OnKey(Key key)
        {
            if (IsDropDownOpen || Items.Count == 0 || !(key.Equals(Key.Up) || key.Equals(Key.Down))) return base.OnKey(key);
            SelectedIndex = Math.Max(0, Math.Min(Items.Count - 1, selected + (key.Equals(Key.Down) ? 1 : -1)));
            return InputResult.Done;
        }

        /// <inheritdoc/>
        protected override void OnOpening()
        {
            MenuItems.Clear();
            for (int i = 0; i < Items.Count; i++)
            {
                int index = i;
                MenuItems.Add(new MenuItem(Items[i], () => SelectedIndex = index) { IsChecked = i == selected });
            }
        }

        /// <inheritdoc/>
        public override void Render(SKCanvas canvas, PixelRect rect, SkiaRenderOptions options)
        {
            ControlState state = ControlPainter.StateOf(IsEnabled, IsPressed || IsDropDownOpen, IsPointerOver && !options.Vector);
            ControlPainter.Draw(canvas, rect, Style, state, null);
            string text = SelectedItem ?? PlaceholderText;
            Color color = !IsEnabled || SelectedItem == null ? Style.DisabledTextColor : Style.TextColor;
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
                bool up = IsDropDownOpen;
                path.MoveTo(cx - 4, up ? midY + 2 : midY - 2);
                path.LineTo(cx, up ? midY - 2 : midY + 2);
                path.LineTo(cx + 4, up ? midY + 2 : midY - 2);
                canvas.DrawPath(path, paint);
            }
        }
    }
}
