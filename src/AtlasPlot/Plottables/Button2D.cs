using System;
using System.Collections.Generic;
using AtlasPlot.Icons;
using AtlasPlot.Controls;
using SkiaSharp;
using Pixel = ScottPlot.Pixel;
using PixelRect = ScottPlot.PixelRect;

namespace AtlasPlot.Plottables
{
    /// <summary>
    /// A button on a 2D plot, tied to a point of the data: it moves with pan and zoom and stays the same size on
    /// screen. It lights up under the mouse, can be pressed and clicked (<see cref="Clicked"/>), and looks the way
    /// its <see cref="Style"/> says. Add it with <c>axes.Plot.Add.Plottable(button)</c>.
    /// </summary>
    public class Button2D : ScottPlot.IPlottable, IHitTestable, IClickable, IHoverable
    {
        private PixelRect drawn = new PixelRect(float.NaN, float.NaN, float.NaN, float.NaN);

        /// <summary>A button showing <paramref name="text"/> at (<paramref name="x"/>, <paramref name="y"/>).</summary>
        public Button2D(string text, double x, double y)
        {
            Text = text;
            Position = new ScottPlot.Coordinates(x, y);
        }

        /// <summary>A button showing <paramref name="icon"/> (and <paramref name="text"/>, if given) at (<paramref name="x"/>, <paramref name="y"/>).</summary>
        public Button2D(IconSource icon, double x, double y, string text = "")
            : this(text, x, y)
        {
            Icon = icon;
        }

        /// <summary>The text on the button.</summary>
        public string Text { get; set; }

        /// <summary>A picture on the button, beside or instead of its text (an SVG, an image or a drawing; see <see cref="IconSource"/>).</summary>
        public IconSource Icon { get; set; }

        /// <summary>Height of the <see cref="Icon"/>, in pixels (16 by default).</summary>
        public float IconSize { get; set; } = 16;

        /// <summary>Where the <see cref="Icon"/> goes, next to the text.</summary>
        public IconPlacement IconPlacement { get; set; } = IconPlacement.Left;

        /// <summary>The point of the data the button is tied to.</summary>
        public ScottPlot.Coordinates Position { get; set; }

        /// <summary>Which part of the button sits on <see cref="Position"/> (MiddleCenter: its center; LowerCenter: above the point).</summary>
        public ScottPlot.Alignment Alignment { get; set; } = ScottPlot.Alignment.MiddleCenter;

        /// <summary>Shift from <see cref="Position"/>, in pixels (right, down).</summary>
        public float OffsetX { get; set; }

        /// <summary>Shift from <see cref="Position"/>, in pixels (down).</summary>
        public float OffsetY { get; set; }

        /// <summary>Width in pixels (0: from the text and the style's padding).</summary>
        public float Width { get; set; }

        /// <summary>Height in pixels (0: from the font and the style's padding).</summary>
        public float Height { get; set; }

        /// <summary>The look: corners, colors of each state, border, shadow, font.</summary>
        public ControlStyle Style { get; set; } = ControlStyle.Light();

        /// <summary>False to show the button grayed out and ignore the pointer.</summary>
        public bool IsEnabled { get; set; } = true;

        /// <summary>True while it is pressed.</summary>
        public bool IsPressed { get; private set; }

        /// <summary>True while the mouse is over it.</summary>
        public bool IsPointerOver { get; private set; }

        /// <summary>Pressed and released over the button.</summary>
        public event EventHandler<ItemPointerEventArgs> Clicked;

        /// <summary>The left button (or a finger) went down on the button.</summary>
        public event EventHandler<ItemPointerEventArgs> Pressed;

        /// <summary>The press ended, over the button or not.</summary>
        public event EventHandler<ItemPointerEventArgs> Released;

        /// <summary>The mouse came over the button.</summary>
        public event EventHandler<ItemPointerEventArgs> PointerEntered;

        /// <summary>The mouse left the button.</summary>
        public event EventHandler<ItemPointerEventArgs> PointerExited;

        /// <summary>Clicks the button from code.</summary>
        public void PerformClick()
        {
            if (!IsEnabled) return;
            EventHandler<ItemPointerEventArgs> handler = Clicked;
            if (handler != null) handler(this, new ItemPointerEventArgs(drawn.Center, null, Interactivity.Modifiers.None, true));
        }

        /// <summary>Where the button was drawn last, in figure pixels.</summary>
        public PixelRect LastRect { get { return drawn; } }

        #region ScottPlot.IPlottable

        /// <inheritdoc/>
        public bool IsVisible { get; set; } = true;

        /// <inheritdoc/>
        public ScottPlot.IAxes Axes { get; set; } = new ScottPlot.Axes();

        /// <inheritdoc/>
        public IEnumerable<ScottPlot.LegendItem> LegendItems { get { return ScottPlot.LegendItem.None; } }

        /// <inheritdoc/>
        public ScottPlot.AxisLimits GetAxisLimits() { return ScottPlot.AxisLimits.NoLimits; }   // it does not widen the view

        /// <inheritdoc/>
        public void Render(ScottPlot.RenderPack rp)
        {
            drawn = Place();
            ControlPainter.Draw(rp.Canvas, drawn, Style, ControlPainter.StateOf(IsEnabled, IsPressed, IsPointerOver), Text,
                Icon, IconSize, IconPlacement);
        }

        /// <summary>Where the button is with the axes' current view, in figure pixels.</summary>
        public PixelRect Place()
        {
            SKSize size = ControlPainter.Measure(Text, Style, Icon, IconSize, IconPlacement);
            float w = Width > 0 ? Width : size.Width, h = Height > 0 ? Height : size.Height;
            ScottPlot.Pixel p = Axes.GetPixel(Position);
            float x = p.X + OffsetX, y = p.Y + OffsetY;
            string a = Alignment.ToString();
            float left = a.EndsWith("Left") ? x : a.EndsWith("Right") ? x - w : x - w / 2;
            float top = a.StartsWith("Upper") ? y : a.StartsWith("Lower") ? y - h : y - h / 2;
            // whole pixels: crisp edges
            return new PixelRect((float)Math.Round(left), (float)Math.Round(left + w), (float)Math.Round(top + h), (float)Math.Round(top));
        }

        #endregion

        #region AtlasPlot capabilities

        /// <inheritdoc/>
        public HitTestResult HitTest(Pixel pixel, float tolerance)
        {
            if (!IsVisible || !IsEnabled || float.IsNaN(drawn.Left)) return null;   // not drawn yet: the axes draws first
            PixelRect r = Place();   // the view may have moved since it was drawn
            if (!r.Contains(pixel)) return null;
            return new HitTestResult(this, 0, new Coordinates3D(Position.X, Position.Y, 0), 0);
        }

        void IClickable.OnPressed(ItemPointerEventArgs e)
        {
            IsPressed = true;
            Raise(Pressed, e);
        }

        void IClickable.OnReleased(ItemPointerEventArgs e)
        {
            IsPressed = false;
            Raise(Released, e);
            if (e.IsClick && IsEnabled) Raise(Clicked, e);
        }

        void IHoverable.OnPointerEntered(ItemPointerEventArgs e)
        {
            IsPointerOver = true;
            Raise(PointerEntered, e);
        }

        void IHoverable.OnPointerExited(ItemPointerEventArgs e)
        {
            IsPointerOver = false;
            Raise(PointerExited, e);
        }

        private void Raise(EventHandler<ItemPointerEventArgs> handler, ItemPointerEventArgs e)
        {
            if (handler != null) handler(this, e);
        }

        #endregion
    }
}
