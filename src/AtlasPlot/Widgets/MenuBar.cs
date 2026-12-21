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
    /// <see cref="FigureMenuItem.Items"/> open beside it; a title without items runs its action. While a menu is open,
    /// moving over another title opens that one. The bar and its menus take their colors from <see cref="Style"/>.
    /// Docked on any side (<see cref="DockPlacement"/>) it follows it: along the bottom its menus open above it, on the
    /// left or right side its titles stand one below the other and their menus open toward the figure.
    /// </summary>
    public class MenuBar : Widget, ISkiaRenderable, IInputElement, IHoverable, IMenuOwner, IDesiredSize
    {
        private readonly List<SKRect> titles = new List<SKRect>();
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
        /// The size it would like: one menu item high across the figure, or as wide as its longest title on a side.
        /// Dock it (<c>figure.Add(bar, DockPlacement.Top)</c>) so the axes, the windows and the other controls stay beside it.
        /// </summary>
        public ScottPlot.PixelSize DesiredSize
        {
            get
            {
                if (!IsVertical) return new ScottPlot.PixelSize(400, Style.ItemHeight + 2);
                float width = 0;
                using (SKPaint text = ControlPainter.Text(Style.FontName, Style.FontSize, false, Style.TextColor))
                    foreach (FigureMenuItem item in Items)
                        if (item != null) width = Math.Max(width, text.MeasureText(item.Text));
                return new ScottPlot.PixelSize(width + 2 * TitlePadding + 8, 300);
            }
        }

        /// <summary>
        /// The side it is docked on, in the figure (<see cref="DockPlacement"/>) or in a panel
        /// (<see cref="ContainerElement.Add{T}(T, DockSide, float)"/>); <see cref="DockSide.Top"/> otherwise.
        /// </summary>
        public DockSide Side { get { return Placement.DockSide(); } }

        private bool IsVertical { get { return Side == DockSide.Left || Side == DockSide.Right; } }

        /// <summary>The look of the bar (its background, text and highlight) and of its menus.</summary>
        public MenuStyle Style { get { return style; } set { SetProperty(ref style, value); SetByHand("Style"); } }
        private MenuStyle style = MenuStyle.Light();

        /// <summary>Space on each side of a title, in pixels.</summary>
        public float TitlePadding { get { return titlePadding; } set { SetProperty(ref titlePadding, value); } }
        private float titlePadding = 10;

        /// <inheritdoc/>
        protected override int DefaultZOrder { get { return 100; } }

        // the titles left to right, or top to bottom on a side
        private void Arrange(PixelRect rect)
        {
            titles.Clear();
            bool vertical = IsVertical;
            float x = rect.Left + 4, y = rect.Top + 4;
            using (SKPaint text = ControlPainter.Text(Style.FontName, Style.FontSize, false, Style.TextColor))
                foreach (FigureMenuItem item in Items)
                {
                    if (vertical)
                    {
                        titles.Add(new SKRect(rect.Left + 3, y, rect.Right - 3, y + Style.ItemHeight));
                        y += Style.ItemHeight + 1;
                    }
                    else
                    {
                        float w = text.MeasureText(item == null ? "" : item.Text) + 2 * TitlePadding;
                        titles.Add(new SKRect(x, rect.Top + 3, x + w, rect.Bottom - 3));
                        x += w;
                    }
                }
        }

        private SKRect TitleRect(int i) { return titles[i]; }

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
            // from the bar's edge facing the figure, at the title
            PixelRect r = LastRect;
            DockSide side = Side;
            PixelRect from = side == DockSide.Left ? new PixelRect(title.Left, r.Right + 1, title.Bottom, title.Top)
                : side == DockSide.Right ? new PixelRect(r.Left - 1, title.Right, title.Bottom, title.Top)
                : side == DockSide.Bottom ? new PixelRect(title.Left, title.Right, r.Bottom, r.Top - 1)
                : new PixelRect(title.Left, title.Right, r.Bottom + 1, r.Top);
            open = new PopupMenu(item.Items, Style)
            {
                Anchor = new Pixel(title.Left, r.Bottom + 2),
                OpenedFrom = from,
                OpensToward = side == DockSide.Left ? DockSide.Right : side == DockSide.Right ? DockSide.Left
                    : side == DockSide.Bottom ? DockSide.Top : DockSide.Bottom,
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
            // the border on the edge facing the figure
            if (s.BorderWidth > 0)
                using (var line = new SKPaint { Color = ControlPainter.Sk(s.BorderColor), StrokeWidth = s.BorderWidth })
                {
                    float b = s.BorderWidth / 2;
                    switch (Side)
                    {
                        case DockSide.Bottom: canvas.DrawLine(bar.Left, bar.Top + b, bar.Right, bar.Top + b, line); break;
                        case DockSide.Left: canvas.DrawLine(bar.Right - b, bar.Top, bar.Right - b, bar.Bottom, line); break;
                        case DockSide.Right: canvas.DrawLine(bar.Left + b, bar.Top, bar.Left + b, bar.Bottom, line); break;
                        default: canvas.DrawLine(bar.Left, bar.Bottom - b, bar.Right, bar.Bottom - b, line); break;
                    }
                }
            bool vertical = IsVertical;
            using (SKPaint text = ControlPainter.Text(s.FontName, s.FontSize, false, s.TextColor, vertical ? SKTextAlign.Left : SKTextAlign.Center))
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
                    ControlPainter.DrawTextMiddle(canvas, item.Text, vertical ? title.Left + TitlePadding - 3 : title.MidX, title.MidY, text);
                }
            }
        }
    }
}
