using System.Collections.Generic;
using AtlasPlot.Interactivity;
using AtlasPlot.Skia;
using SkiaSharp;
using Color = ScottPlot.Color;
using Colors = ScottPlot.Colors;
using Pixel = ScottPlot.Pixel;
using PixelRect = ScottPlot.PixelRect;

namespace AtlasPlot.Widgets
{
    /// <summary>
    /// A button that opens a drawn menu below it (above when there is no room): a dropdown. The button looks the way
    /// its <see cref="Button.Style"/> says, with a chevron; the menu, the way <see cref="MenuStyle"/> says.
    /// </summary>
    public class MenuButton : Button, IMenuOwner
    {
        private PopupMenu open;

        /// <summary>A button showing <paramref name="text"/> that opens a menu of <paramref name="items"/>.</summary>
        public MenuButton(string text, params FigureMenuItem[] items) : base(text)
        {
            Items = new List<FigureMenuItem>(items);
            Clicked += (sender, e) => Open();
        }

        /// <summary>The items of the menu.</summary>
        public List<FigureMenuItem> Items { get; private set; }

        /// <summary>The look of the menu.</summary>
        public MenuStyle MenuStyle { get { return menuStyle; } set { SetProperty(ref menuStyle, value); SetByHand("MenuStyle"); } }
        private MenuStyle menuStyle = MenuStyle.Light();

        /// <inheritdoc/>
        public override ScottPlot.PixelSize DesiredSize
        {
            get { ScottPlot.PixelSize s = base.DesiredSize; return new ScottPlot.PixelSize(s.Width + 16, s.Height); }   // the chevron
        }

        /// <summary>True: the menu is at least as wide as the button (a combo box).</summary>
        public bool MenuMatchesWidth { get { return menuMatchesWidth; } set { SetProperty(ref menuMatchesWidth, value); } }
        private bool menuMatchesWidth;

        /// <summary>Called right before the menu opens: a subclass can fill <see cref="Items"/> then.</summary>
        protected virtual void OnOpening() { }

        /// <summary>True while its menu is open.</summary>
        public bool IsOpen { get { return open != null && open.IsOpen; } }

        /// <summary>Opens the menu (also what a click does).</summary>
        public PopupMenu Open()
        {
            if (Figure == null) return null;
            OnOpening();
            MenuStyle style = MenuStyle;
            if (MenuMatchesWidth)
            {
                style = style.Clone();
                style.MinWidth = LastRect.Width;
            }
            open = new PopupMenu(Items, style)
            {
                Anchor = new Pixel(LastRect.Left, LastRect.Bottom + 4),
                FlipTop = LastRect.Top - 4,
                Owner = this,
                Opener = this,
            };
            open.Show(Figure);
            if (Figure.Input.ShowsFocusRing) open.PointAtChecked();   // opened with the keyboard: the arrows start from the choice
            return open;
        }

        bool IMenuOwner.OnPointerOutside(PopupMenu menu, IMouseAction action)
        {
            // a press on the button while its menu is open closes the menu
            var button = action as IMouseButtonAction;
            if (button == null || !button.IsPressed || !LastRect.Contains(action.Pixel)) return false;
            menu.Close();
            return true;
        }

        /// <inheritdoc/>
        public override void Render(SKCanvas canvas, PixelRect rect, SkiaRenderOptions options)
        {
            // the text moves left to leave room for the chevron
            var textRect = new PixelRect(rect.Left, rect.Right - 14, rect.Bottom, rect.Top);
            ControlState state = ControlPainter.StateOf(IsEnabled, IsPressed || IsOpen, IsPointerOver && !options.Vector);
            ControlPainter.Draw(canvas, rect, Style, state, null);
            ControlStyle noBox = Style.Clone();
            noBox.FillColor = noBox.HoverFillColor = noBox.PressedFillColor = noBox.DisabledFillColor = Colors.Transparent;
            noBox.BorderWidth = 0;
            noBox.ShadowColor = Colors.Transparent;
            ControlPainter.Draw(canvas, textRect, noBox, state, Text);
            Color color = IsEnabled ? Style.TextColor : Style.DisabledTextColor;
            float cx = rect.Right - Style.PaddingX + 2, cy = (rect.Top + rect.Bottom) / 2 + (state == ControlState.Pressed ? 0.5f : 0);
            using (SKPaint paint = ControlPainter.Stroke(color, 1.6f))
            using (var path = new SKPath())
            {
                bool up = IsOpen;
                path.MoveTo(cx - 4, up ? cy + 2 : cy - 2);
                path.LineTo(cx, up ? cy - 2 : cy + 2);
                path.LineTo(cx + 4, up ? cy + 2 : cy - 2);
                canvas.DrawPath(path, paint);
            }
        }
    }
}
