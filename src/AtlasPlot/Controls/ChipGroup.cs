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
using AtlasPlot.Xml;

namespace AtlasPlot.Controls
{
    /// <summary>A chip of a <see cref="ChipGroup"/>: a short text, selected or not, possibly removable.</summary>
    public class Chip
    {
        /// <summary>A chip showing <paramref name="text"/>.</summary>
        public Chip(string text, bool isSelected = false) { Text = text; IsSelected = isSelected; }
        /// <summary>The text.</summary>
        public string Text { get; set; }
        /// <summary>True when selected (a filter that is on).</summary>
        public bool IsSelected { get; set; }
        /// <summary>Shows a × that removes the chip.</summary>
        public bool CanRemove { get; set; }
        /// <summary>A dot of this color before the text (null: none).</summary>
        public Color? Swatch { get; set; }
        /// <summary>Anything of yours.</summary>
        public object Tag { get; set; }
        internal SKRect Rect, Close;
    }

    /// <summary>A chip, in an event.</summary>
    public class ChipEventArgs : EventArgs
    {
        /// <summary>For <paramref name="chip"/>.</summary>
        public ChipEventArgs(Chip chip) { Chip = chip; }
        /// <summary>The chip.</summary>
        public Chip Chip { get; private set; }
    }

    /// <summary>
    /// Chips (tags, filters) that flow in rows: a click selects or unselects one (<see cref="SelectionMode"/>), its ×
    /// removes it (<see cref="Chip.CanRemove"/>). <see cref="SelectionChanged"/> and <see cref="ChipRemoved"/> tell what
    /// happened. Its desired height is the rows its chips need at <see cref="PreferredWidth"/>.
    /// </summary>
    public class ChipGroup : Control, ISkiaRenderable, IInputElement, IHoverable, IDesiredSize
    {
        /// <inheritdoc/>
        protected override bool FocusableByDefault { get { return true; } }

        private int current;   // the chip the keys work on

        internal override PixelRect FocusRing(PixelRect rect)
        {
            if (Chips.Count == 0) return rect;
            Arrange(rect.Left, rect.Top, rect.Width);
            SKRect r = Chips[Math.Max(0, Math.Min(current, Chips.Count - 1))].Rect;
            return new PixelRect(r.Left, r.Right, r.Bottom, r.Top);
        }

        // the arrows go from chip to chip, Space selects, Delete removes
        private bool OnKey(Key key)
        {
            if (Chips.Count == 0) return false;
            current = Math.Max(0, Math.Min(current, Chips.Count - 1));
            if (key.Equals(Key.Right) || key.Equals(Key.Down)) current = Math.Min(Chips.Count - 1, current + 1);
            else if (key.Equals(Key.Left) || key.Equals(Key.Up)) current = Math.Max(0, current - 1);
            else if (key.Equals(Key.Space)) Click(Chips[current]);
            else if (key.Equals(Key.Delete) && Chips[current].CanRemove) RemoveAt(current);
            else return false;
            return true;
        }

        private int hover = -1;
        private bool hoverClose;

        /// <summary>A group of chips showing <paramref name="texts"/>.</summary>
        public ChipGroup(params string[] texts)
        {
            foreach (string t in texts) Chips.Add(new Chip(t));
        }

        /// <summary>The chips, in order.</summary>
        [Content]
        public List<Chip> Chips { get; } = new List<Chip>();
        /// <summary>None, Single or Multiple (the default) chips selected.</summary>
        public SelectionMode SelectionMode { get { return selectionMode; } set { SetProperty(ref selectionMode, value); } }
        private SelectionMode selectionMode = SelectionMode.Multiple;
        /// <summary>Width used to work out the desired height.</summary>
        public float PreferredWidth { get { return preferredWidth; } set { SetProperty(ref preferredWidth, value); } }
        private float preferredWidth = 320;
        /// <summary>Height of a chip.</summary>
        public float ChipHeight { get { return chipHeight; } set { SetProperty(ref chipHeight, value); } }
        private float chipHeight = 28;
        /// <summary>Space between chips.</summary>
        public float Spacing { get { return spacing; } set { SetProperty(ref spacing, value); } }
        private float spacing = 6;
        /// <summary>Text size, in pixels.</summary>
        public float FontSize { get { return fontSize; } set { SetProperty(ref fontSize, value); } }
        private float fontSize = 13;
        /// <summary>A chip.</summary>
        public Color FillColor { get { return fillColor; } set { SetProperty(ref fillColor, value); SetByHand("FillColor"); } }
        private Color fillColor = new Color(243, 244, 246);
        /// <summary>A selected chip.</summary>
        public Color SelectedFillColor { get { return selectedFillColor; } set { SetProperty(ref selectedFillColor, value); SetByHand("SelectedFillColor"); } }
        private Color selectedFillColor = new Color(219, 234, 254);
        /// <summary>Text of a chip.</summary>
        public Color TextColor { get { return textColor; } set { SetProperty(ref textColor, value); SetByHand("TextColor"); } }
        private Color textColor = new Color(55, 65, 81);
        /// <summary>Text of a selected chip.</summary>
        public Color SelectedTextColor { get { return selectedTextColor; } set { SetProperty(ref selectedTextColor, value); SetByHand("SelectedTextColor"); } }
        private Color selectedTextColor = new Color(30, 64, 175);
        /// <summary>Border of a chip.</summary>
        public Color BorderColor { get { return borderColor; } set { SetProperty(ref borderColor, value); SetByHand("BorderColor"); } }
        private Color borderColor = new Color(229, 231, 235);
        /// <summary>Border of a selected chip.</summary>
        public Color SelectedBorderColor { get { return selectedBorderColor; } set { SetProperty(ref selectedBorderColor, value); SetByHand("SelectedBorderColor"); } }
        private Color selectedBorderColor = new Color(147, 197, 253);

        /// <summary>Raised when chips are selected or unselected.</summary>
        public event EventHandler SelectionChanged;
        /// <summary>Raised when a chip's × removed it.</summary>
        public event EventHandler<ChipEventArgs> ChipRemoved;

        /// <inheritdoc/>
        protected override int DefaultZIndex { get { return 100; } }

        /// <summary>The selected chips.</summary>
        public IEnumerable<Chip> SelectedChips { get { return Chips.Where(c => c.IsSelected); } }

        /// <summary>Adds a chip showing <paramref name="text"/> and returns it.</summary>
        public Chip Add(string text, bool canRemove = false)
        {
            var chip = new Chip(text) { CanRemove = canRemove };
            Chips.Add(chip);
            return chip;
        }

        /// <inheritdoc/>
        public ScottPlot.PixelSize DesiredSize
        {
            get { float h = Arrange(0, 0, PreferredWidth); return new ScottPlot.PixelSize(PreferredWidth, h); }
        }

        /// <summary>Places the chips in rows from (<paramref name="left"/>, <paramref name="top"/>); returns the height used.</summary>
        private float Arrange(float left, float top, float width)
        {
            float x = left, y = top;
            using (SKPaint text = ControlPainter.Text(null, FontSize, false, TextColor))
                foreach (Chip chip in Chips)
                {
                    float w = text.MeasureText(chip.Text ?? "") + 24 + (chip.Swatch.HasValue ? 14 : 0) + (chip.CanRemove ? 18 : 0);
                    if (x > left && x + w > left + width) { x = left; y += ChipHeight + Spacing; }
                    chip.Rect = SKRect.Create(x, y, w, ChipHeight);
                    chip.Close = chip.CanRemove ? SKRect.Create(chip.Rect.Right - 24, y + (ChipHeight - 18) / 2, 18, 18) : SKRect.Empty;
                    x += w + Spacing;
                }
            return Chips.Count == 0 ? ChipHeight : y - top + ChipHeight;
        }

        private int ChipAt(Pixel p, out bool onClose)
        {
            Arrange(LastRect.Left, LastRect.Top, LastRect.Width);
            for (int i = 0; i < Chips.Count; i++)
                if (Chips[i].Rect.Contains(p.X, p.Y)) { onClose = !Chips[i].Close.IsEmpty && Chips[i].Close.Contains(p.X, p.Y); return i; }
            onClose = false;
            return -1;
        }

        InputResult IInputElement.Execute(UserInputProcessor input, IUserAction action)
        {
            if (!IsEnabled) return InputResult.None;
            var key = action as KeyDown;
            if (key != null) return IsFocused && OnKey(key.Key) ? InputResult.Done : InputResult.None;
            var mouse = action as IMouseAction;
            if (mouse == null) return InputResult.None;
            bool onClose;
            int at = ChipAt(mouse.Pixel, out onClose);
            var button = mouse as IMouseButtonAction;
            if (button != null && button.Button == MouseButton.Left)
            {
                if (button.IsPressed) return at >= 0 ? InputResult.Primary : InputResult.None;
                if (at < 0) return InputResult.Done;
                current = at;
                if (onClose) RemoveAt(at);
                else Click(Chips[at]);
                return InputResult.Done;
            }
            if (mouse is MouseMove)
            {
                if (at == hover && onClose == hoverClose) return at >= 0 ? InputResult.Consumed : InputResult.None;
                hover = at;
                hoverClose = onClose;
                Invalidate();   // only its own look changed
                return InputResult.Consumed;
            }
            return InputResult.None;
        }

        private void RemoveAt(int at)
        {
            Chip chip = Chips[at];
            Chips.RemoveAt(at);
            hover = -1;
            EventHandler<ChipEventArgs> removed = ChipRemoved;
            if (removed != null) removed(this, new ChipEventArgs(chip));
            if (chip.IsSelected) RaiseSelection();
        }

        private void Click(Chip chip)
        {
            if (SelectionMode == SelectionMode.None) return;
            if (SelectionMode == SelectionMode.Single) foreach (Chip other in Chips) if (other != chip) other.IsSelected = false;
            chip.IsSelected = SelectionMode == SelectionMode.Single || !chip.IsSelected;
            RaiseSelection();
        }

        private void RaiseSelection()
        {
            RaiseChanged(SelectionChanged);
        }

        void IHoverable.OnPointerEntered(ItemPointerEventArgs e) { }

        void IHoverable.OnPointerExited(ItemPointerEventArgs e) { hover = -1; }

        /// <inheritdoc/>
        public void Render(SKCanvas canvas, PixelRect rect, SkiaRenderOptions options)
        {
            Arrange(rect.Left, rect.Top, rect.Width);
            using (SKPaint text = ControlPainter.Text(null, FontSize, false, TextColor))
                for (int i = 0; i < Chips.Count; i++)
                {
                    Chip chip = Chips[i];
                    bool hot = i == hover && !options.Vector;
                    Color fill = chip.IsSelected ? SelectedFillColor : FillColor;
                    using (SKPaint f = ControlPainter.Fill(hot ? Darker(fill) : fill)) canvas.DrawRoundRect(chip.Rect, ChipHeight / 2, ChipHeight / 2, f);
                    using (SKPaint b = ControlPainter.Stroke(chip.IsSelected ? SelectedBorderColor : BorderColor, 1))
                    {
                        SKRect r = chip.Rect;
                        r.Inflate(-0.5f, -0.5f);
                        canvas.DrawRoundRect(r, ChipHeight / 2, ChipHeight / 2, b);
                    }
                    float x = chip.Rect.Left + 12;
                    if (chip.Swatch.HasValue)
                    {
                        using (SKPaint dot = ControlPainter.Fill(chip.Swatch.Value)) canvas.DrawCircle(x + 4, chip.Rect.MidY, 4.5f, dot);
                        x += 14;
                    }
                    text.Color = ControlPainter.Sk(chip.IsSelected ? SelectedTextColor : TextColor);
                    ControlPainter.DrawTextMiddle(canvas, chip.Text, x, chip.Rect.MidY, text);
                    if (!chip.Close.IsEmpty)
                    {
                        SKRect c = chip.Close;
                        if (hot && hoverClose) using (SKPaint h = ControlPainter.Fill(new Color(0, 0, 0, 25))) canvas.DrawCircle(c.MidX, c.MidY, 9, h);
                        using (SKPaint x2 = ControlPainter.Stroke(chip.IsSelected ? SelectedTextColor : TextColor, 1.4f))
                        {
                            canvas.DrawLine(c.MidX - 3.5f, c.MidY - 3.5f, c.MidX + 3.5f, c.MidY + 3.5f, x2);
                            canvas.DrawLine(c.MidX - 3.5f, c.MidY + 3.5f, c.MidX + 3.5f, c.MidY - 3.5f, x2);
                        }
                    }
                }
        }

        private static Color Darker(Color c) { return new Color((byte)(c.R * 0.94), (byte)(c.G * 0.94), (byte)(c.B * 0.94), c.A); }
    }
}
