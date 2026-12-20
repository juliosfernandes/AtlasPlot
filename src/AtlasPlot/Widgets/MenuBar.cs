using System;
using System.Collections.Generic;
using AtlasPlot.Interactivity;
using AtlasPlot.Interactivity.UserActions;
using AtlasPlot.Skia;
using SkiaSharp;
using Pixel = ScottPlot.Pixel;
using PixelRect = ScottPlot.PixelRect;

namespace AtlasPlot.Widgets
{
    /// <summary>
    /// A menu bar drawn in the figure (File, Edit, View...): each item of <see cref="Items"/> is a title whose
    /// <see cref="FigureMenuItem.Items"/> open below it; a title without items runs its action. While a menu is open,
    /// moving over another title opens that one. The bar and its menus take their colors from <see cref="Style"/>.
    /// </summary>
    public class MenuBar : Widget, ISkiaRenderable, IInputElement, IHoverable, IMenuOwner, IDesiredSize
    {
        private readonly List<float> lefts = new List<float>();
        private int hover = -1, opened = -1;
        private PopupMenu open;

        /// <summary>A bar with the titles <paramref name="items"/> (use <see cref="FigureMenuItem.Submenu"/>).</summary>
        public MenuBar(params FigureMenuItem[] items)
        {
            Items = new List<FigureMenuItem>(items);
        }

        /// <summary>The titles, each with the items of its menu.</summary>
        public List<FigureMenuItem> Items { get; private set; }

        /// <summary>
        /// The size it would like: as wide as the figure, one menu item high. Dock it along the top
        /// (<c>figure.Add(bar, DockPlacement.Top)</c>) so the axes, the windows and the other controls stay below it.
        /// </summary>
        public ScottPlot.PixelSize DesiredSize { get { return new ScottPlot.PixelSize(400, Style.ItemHeight + 2); } }

        /// <summary>The look of the bar (its background, text and highlight) and of its menus.</summary>
        public MenuStyle Style { get; set; } = MenuStyle.Light();

        /// <summary>Space on each side of a title, in pixels.</summary>
        public float TitlePadding { get; set; } = 10;

        /// <inheritdoc/>
        protected override int DefaultZOrder { get { return 100; } }

        private void Arrange(PixelRect rect)
        {
            lefts.Clear();
            float x = rect.Left + 4;
            using (SKPaint text = ControlPainter.Text(Style.FontName, Style.FontSize, false, Style.TextColor))
                foreach (FigureMenuItem item in Items)
                {
                    lefts.Add(x);
                    x += text.MeasureText(item == null ? "" : item.Text) + 2 * TitlePadding;
                }
            lefts.Add(x);
        }

        private SKRect TitleRect(int i)
        {
            PixelRect r = LastRect;
            return new SKRect(lefts[i], r.Top + 3, lefts[i + 1], r.Bottom - 3);
        }

        private int TitleAt(Pixel pixel)
        {
            if (!LastRect.Contains(pixel)) return -1;
            Arrange(LastRect);
            for (int i = 0; i < Items.Count; i++)
                if (TitleRect(i).Contains(pixel.X, pixel.Y)) return i;
            return -1;
        }

        /// <summary>Opens the menu of title <paramref name="index"/> (a title with no items runs its action instead).</summary>
        public PopupMenu OpenMenu(int index)
        {
            if (open != null) open.Close();
            open = null;
            opened = -1;
            if (Figure == null || index < 0 || index >= Items.Count || Items[index] == null || !Items[index].IsEnabled) return null;
            FigureMenuItem item = Items[index];
            if (item.Items == null) { if (item.Action != null) Figure.Input.RunMenuAction(item.Action); return null; }
            Arrange(LastRect);
            SKRect title = TitleRect(index);
            opened = index;
            open = new PopupMenu(item.Items, Style)
            {
                Anchor = new Pixel(title.Left, LastRect.Bottom + 2),
                FlipTop = LastRect.Top - 2,
                Owner = this,
                Opener = this,
            };
            open.Closed += (sender, e) => { if (sender == open) { open = null; opened = -1; } };
            open.Show(Figure);
            return open;
        }

        InputResult IInputElement.Execute(UserInputProcessor input, IUserAction action)
        {
            var mouse = action as IMouseAction;
            if (mouse == null) return InputResult.None;
            int at = TitleAt(mouse.Pixel);
            var button = mouse as IMouseButtonAction;
            if (button == null)
            {
                if (at == hover) return InputResult.None;
                hover = at;
                return InputResult.Redraw;
            }
            if (button.IsPressed && button.Button == MouseButton.Left && at >= 0)
            {
                OpenMenu(at);
                return InputResult.Done;
            }
            return at >= 0 ? InputResult.Consumed : InputResult.None;
        }

        bool IMenuOwner.OnPointerOutside(PopupMenu menu, IMouseAction action)
        {
            int at = TitleAt(action.Pixel);
            if (at < 0) return false;
            var button = action as IMouseButtonAction;
            if (button == null)
            {
                // moving along the bar with a menu open switches to that title's menu
                if (action is MouseMove && at != opened && Items[at] != null && Items[at].Items != null) OpenMenu(at);
                hover = at;
                return true;
            }
            if (!button.IsPressed) return true;
            if (at == opened) { menu.Close(); hover = at; }
            else OpenMenu(at);
            return true;
        }

        void IHoverable.OnPointerEntered(ItemPointerEventArgs e) { }

        void IHoverable.OnPointerExited(ItemPointerEventArgs e) { hover = -1; }

        /// <inheritdoc/>
        public void Render(SKCanvas canvas, PixelRect rect, SkiaRenderOptions options)
        {
            MenuStyle s = Style;
            Arrange(rect);
            var bar = new SKRect(rect.Left, rect.Top, rect.Right, rect.Bottom);
            using (SKPaint fill = ControlPainter.Fill(s.FillColor))
                canvas.DrawRect(bar, fill);
            if (s.BorderWidth > 0)
                using (var line = new SKPaint { Color = ControlPainter.Sk(s.BorderColor), StrokeWidth = s.BorderWidth })
                    canvas.DrawLine(bar.Left, bar.Bottom - s.BorderWidth / 2, bar.Right, bar.Bottom - s.BorderWidth / 2, line);
            using (SKPaint text = ControlPainter.Text(s.FontName, s.FontSize, false, s.TextColor, SKTextAlign.Center))
            {
                for (int i = 0; i < Items.Count; i++)
                {
                    FigureMenuItem item = Items[i];
                    if (item == null) continue;
                    SKRect title = TitleRect(i);
                    bool hot = item.IsEnabled && (i == opened || (i == hover && !options.Vector));
                    if (hot)
                        using (SKPaint highlight = ControlPainter.Fill(s.HoverFillColor))
                            canvas.DrawRoundRect(title, s.ItemCornerRadius, s.ItemCornerRadius, highlight);
                    text.Color = ControlPainter.Sk(!item.IsEnabled ? s.DisabledTextColor : hot ? s.HoverTextColor : s.TextColor);
                    ControlPainter.DrawTextMiddle(canvas, item.Text, title.MidX, title.MidY, text);
                }
            }
        }
    }
}
