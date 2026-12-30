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
    /// A container that stacks its children top to bottom, each as wide as it and as high as asked (or as it wants),
    /// on a panel in the look of a <see cref="PanelStyle"/> (its Padding and Spacing are the spacing). Children added
    /// docked (<see cref="ContainerElement.Add{T}(T, Dock, float)"/>: a ribbon, a menu bar) first take strips along
    /// its edges, between the header and the footer, in the order they were added; the others stack in what is left. Subclasses add a
    /// header (a title, a title bar), a footer, collapsing, and scrolling when the children do not fit.
    /// </summary>
    public abstract class StackContainer : ContainerElement, ISkiaRenderable, IInputElement, IHoverable, IDesiredSize, IBackdropBlur
    {
        private float offset;
        private bool thumbDrag, bodyDrag, pressed;
        private Pixel pressPixel;
        private float pressOffset;

        /// <summary>The look of the panel.</summary>
        public PanelStyle Style { get { return style; } set { SetProperty(ref style, value); SetByHand("Style"); } }
        private PanelStyle style = PanelStyle.Light();
        /// <inheritdoc/>
        protected internal override float InkOverflow { get { return DrawsPanel ? ControlPainter.ShadowRoom(Style.ShadowColor, Style.ShadowBlur, Style.ShadowOffsetY) : 0; } }

        /// <summary>Width it wants when placed by its desired size, in pixels.</summary>
        public float PreferredWidth { get { return preferredWidth; } set { SetProperty(ref preferredWidth, value); } }
        private float preferredWidth = 260;

        /// <summary>The most height it wants when placed by its desired size (its children scroll beyond, if it scrolls).</summary>
        public float MaxPreferredHeight { get { return maxPreferredHeight; } set { SetProperty(ref maxPreferredHeight, value); } }
        private float maxPreferredHeight = float.PositiveInfinity;

        /// <summary>
        /// The one element inside, usually a panel: it fills what the panel has, or scrolls when it wants more. Setting it
        /// takes out what was there; several children stacked are <see cref="ContainerElement.Children"/>.
        /// </summary>
        public FigureElement Content
        {
            get { return content != null && content.Parent == this ? content : null; }
            set
            {
                if (value != null && value == Content) return;
                Children.Clear();
                content = value;
                if (value != null) Children.Add(value);
            }
        }
        private FigureElement content;

        /// <summary>How far the children are scrolled, in pixels.</summary>
        public float ScrollOffset { get { return offset; } set { offset = value; Clamp(); Invalidate(); } }

        /// <inheritdoc/>
        protected override int DefaultZIndex { get { return 100; } }

        /// <summary>Height of the header (title) at the top, in pixels.</summary>
        protected virtual float HeaderHeight { get { return 0; } }

        /// <summary>Height of the footer (buttons) at the bottom, in pixels.</summary>
        protected virtual float FooterHeight { get { return 0; } }

        /// <summary>True when the children scroll if they do not fit.</summary>
        protected virtual bool CanScroll { get { return false; } }

        /// <summary>True to draw the panel's background (false: the children float on what is below).</summary>
        protected virtual bool DrawsPanel { get { return true; } }

        /// <summary>Height of an axes added with no height (240 pixels by default).</summary>
        public float AxesHeight { get { return axesHeight; } set { SetProperty(ref axesHeight, value); } }
        private float axesHeight = 240;

        private float HeightOf(FigureElement child)
        {
            float fixedHeight = FixedHeight(child);
            if (fixedHeight > 0) return fixedHeight;
            return child is Axes && float.IsNaN(child.Height) ? AxesHeight + child.Margin.Top + child.Margin.Bottom : child.WantedSize().Height;
        }

        private IEnumerable<FigureElement> Stacked { get { return Children.Where(c => c.IsVisible && !DockOf(c).HasValue); } }

        // the strips of the docked children, from the area between the header and the footer; returns what they leave
        private SKRect ArrangeDocked(PixelRect rect, Dictionary<FigureElement, SKRect> docked)
        {
            var area = new SKRect(rect.Left + 1, rect.Top + HeaderHeight, rect.Right - 1, Math.Max(rect.Top + HeaderHeight, rect.Bottom - FooterHeight));
            foreach (FigureElement c in Children)
            {
                Dock? side = DockOf(c);
                if (!side.HasValue || !c.IsVisible) continue;
                bool across = side == Dock.Top || side == Dock.Bottom;
                float size = DockThickness(c, across);
                switch (side.Value)
                {
                    case Dock.Top: size = Math.Min(size, area.Height); if (docked != null) docked[c] = new SKRect(area.Left, area.Top, area.Right, area.Top + size); area.Top += size; break;
                    case Dock.Bottom: size = Math.Min(size, area.Height); if (docked != null) docked[c] = new SKRect(area.Left, area.Bottom - size, area.Right, area.Bottom); area.Bottom -= size; break;
                    case Dock.Left: size = Math.Min(size, area.Width); if (docked != null) docked[c] = new SKRect(area.Left, area.Top, area.Left + size, area.Bottom); area.Left += size; break;
                    default: size = Math.Min(size, area.Width); if (docked != null) docked[c] = new SKRect(area.Right - size, area.Top, area.Right, area.Bottom); area.Right -= size; break;
                }
            }
            return area;
        }

        private float DockThickness(FigureElement c, bool across)
        {
            float size = FixedHeight(c);
            if (size <= 0 && c.HasWantedSize) size = across ? c.WantedSize().Height : c.WantedSize().Width;
            return size > 0 ? size : 32;
        }

        /// <summary>Height of all the children with the gaps between them.</summary>
        protected float ContentHeight
        {
            get
            {
                var list = Stacked.ToList();
                return list.Sum(HeightOf) + Style.Spacing * Math.Max(0, list.Count - 1);
            }
        }

        /// <summary>Where the stacked children go: inside the padding, between the header, the footer and the docked children.</summary>
        protected SKRect ContentRect(PixelRect rect)
        {
            SKRect area = ArrangeDocked(rect, null);
            bool docked = Children.Any(c => DockOf(c).HasValue && c.IsVisible);
            float left = docked ? area.Left - 1 : rect.Left, right = docked ? area.Right + 1 : rect.Right;
            float top = area.Top + Style.Padding, bottom = area.Bottom - Style.Padding;
            var content = new SKRect(left + Style.Padding, top, Math.Max(left + Style.Padding, right - Style.Padding), Math.Max(top, bottom));
            if (CanScroll && ContentHeight > content.Height) content.Right -= 8;   // room for the scroll bar
            return content;
        }

        private void Clamp()
        {
            SKRect content = ContentRect(LastRect);
            offset = CanScroll ? Math.Max(0, Math.Min(Math.Max(0, ContentHeight - content.Height), offset)) : 0;
        }

        /// <inheritdoc/>
        protected internal override PixelRect ChildRect(FigureElement child, PixelRect rect)
        {
            if (DockOf(child).HasValue)
            {
                var docked = new Dictionary<FigureElement, SKRect>();
                ArrangeDocked(rect, docked);
                SKRect d;
                if (!docked.TryGetValue(child, out d)) return new PixelRect(rect.Left, rect.Left, rect.Top, rect.Top);
                return new PixelRect(d.Left, d.Right, d.Bottom, d.Top);
            }
            SKRect content = ContentRect(rect);
            float y = content.Top - offset;
            foreach (FigureElement c in Stacked)
            {
                float h = HeightOf(c);
                if (c == Content && Stacked.Count() == 1) h = Math.Max(h, content.Height);   // the content fills the panel, or scrolls
                if (c == child) return new PixelRect(content.Left, content.Right, (float)Math.Round(y + h), (float)Math.Round(y));
                y += h + Style.Spacing;
            }
            return new PixelRect(content.Left, content.Right, y, y);   // hidden: no room
        }

        /// <inheritdoc/>
        protected internal override PixelRect Viewport(PixelRect rect)
        {
            // the children are seen inside the panel, between its header and footer (the padding too, for focus rings)
            return new PixelRect(rect.Left + 1, rect.Right - 1, rect.Bottom - FooterHeight - 1, rect.Top + HeaderHeight);
        }

        /// <inheritdoc/>
        public virtual ScottPlot.PixelSize DesiredSize
        {
            get
            {
                float body = ShowsChildren ? 2 * Style.Padding + ContentHeight : 0;
                float width = PreferredWidth;
                if (ShowsChildren)
                    foreach (FigureElement c in Children)
                    {
                        Dock? side = DockOf(c);
                        if (!side.HasValue || !c.IsVisible) continue;
                        // a strip across adds its height; one on a side adds its width
                        if (side == Dock.Top || side == Dock.Bottom) body += DockThickness(c, true);
                        else width += DockThickness(c, false);
                    }
                return new ScottPlot.PixelSize(width, Math.Min(MaxPreferredHeight, HeaderHeight + FooterHeight + body));
            }
        }

        /// <summary>Scrolls so that <paramref name="child"/> (a rectangle of the figure) is seen, for the control Tab went to.</summary>
        internal void BringIntoView(PixelRect child)
        {
            if (!CanScroll) return;
            SKRect content = ContentRect(LastRect);
            if (child.Bottom + 4 > content.Bottom) offset += child.Bottom + 4 - content.Bottom;
            float top = child.Top - 4 - (child.Bottom + 4 > content.Bottom ? child.Bottom + 4 - content.Bottom : 0);
            if (top < content.Top) offset += top - content.Top;
            Clamp();
        }

        private SKRect Thumb(PixelRect rect)
        {
            if (!CanScroll) return SKRect.Empty;
            SKRect content = ContentRect(rect);
            float total = ContentHeight;
            if (total <= content.Height || content.Height <= 0) return SKRect.Empty;
            float h = Math.Max(24, content.Height * content.Height / total);
            float top = content.Top + (content.Height - h) * offset / (total - content.Height);
            float x = rect.Right - Style.Padding / 2 - 5;
            return new SKRect(x, top, x + 5, top + h);
        }

        /// <summary>A press in the header (a subclass's title bar, a collapse arrow). Return what happened.</summary>
        protected virtual InputResult OnHeaderInput(UserInputProcessor input, IUserAction action, Pixel pixel) { return InputResult.Consumed; }

        /// <summary>A press in the footer (a subclass's buttons). Return what happened.</summary>
        protected virtual InputResult OnFooterInput(UserInputProcessor input, IUserAction action, Pixel pixel) { return InputResult.Consumed; }

        /// <summary>The mouse moved over the panel (null pixel: it left): return true when something must be redrawn.</summary>
        protected virtual bool OnHover(Pixel? pixel) { return false; }

        /// <summary>A key while the mouse is over it (or it has the keyboard). Return what happened.</summary>
        protected virtual InputResult OnKey(UserInputProcessor input, Key key) { return InputResult.None; }

        /// <summary>The panel is being held by its header (a window being moved): the moves go there.</summary>
        protected bool HeaderHeld { get; set; }

        InputResult IInputElement.Execute(UserInputProcessor input, IUserAction action) { return Execute(input, action); }

        /// <summary>Handles the mouse and the keys: the header, the footer, scrolling; a subclass may add more.</summary>
        protected virtual InputResult Execute(UserInputProcessor input, IUserAction action)
        {
            PixelRect r = LastRect;
            var key = action as KeyDown;
            if (key != null) return OnKey(input, key.Key);
            var mouse = action as IMouseAction;
            if (mouse == null) return InputResult.None;
            Pixel p = mouse.Pixel;
            if (HeaderHeld) return OnHeaderInput(input, action, p);

            if (action is MouseWheelUp || action is MouseWheelDown)
            {
                if (CanScroll) { offset += action is MouseWheelUp ? -60 : 60; Clamp(); }
                return InputResult.Done;   // nothing below zooms
            }
            var button = mouse as IMouseButtonAction;
            if (button != null && button.Button == MouseButton.Left)
            {
                if (button.IsPressed)
                {
                    if (p.Y < r.Top + HeaderHeight) return OnHeaderInput(input, action, p);
                    if (p.Y > r.Bottom - FooterHeight) return OnFooterInput(input, action, p);
                    SKRect thumb = Thumb(r);
                    pressed = true;
                    pressPixel = p;
                    pressOffset = offset;
                    thumbDrag = !thumb.IsEmpty && p.X >= thumb.Left - 4;
                    bodyDrag = false;
                    return InputResult.Primary;
                }
                if (p.Y > r.Bottom - FooterHeight && !pressed) return OnFooterInput(input, action, p);
                if (!pressed) return InputResult.Consumed;
                pressed = thumbDrag = bodyDrag = false;
                return InputResult.Done;
            }
            if (pressed && mouse is MouseMove)
            {
                float dy = p.Y - pressPixel.Y;
                SKRect content = ContentRect(r);
                if (thumbDrag) offset = pressOffset + dy * ContentHeight / Math.Max(1, content.Height);
                else if (CanScroll && (bodyDrag || Math.Abs(dy) > 6)) { bodyDrag = true; offset = pressOffset - dy; }   // a finger drags the content
                Clamp();
                return InputResult.Primary;
            }
            if (pressed) return InputResult.Primary;
            if (mouse is MouseMove && OnHover(p)) return InputResult.Done;
            return InputResult.Consumed;   // the plot below gets nothing from over the panel
        }

        void IHoverable.OnPointerEntered(ItemPointerEventArgs e) { }

        void IHoverable.OnPointerExited(ItemPointerEventArgs e) { OnHover(null); }

        float IBackdropBlur.BackdropBlur { get { return DrawsPanel ? Style.BackdropBlur : 0; } }

        IEnumerable<SKRoundRect> IBackdropBlur.BackdropShapes { get { yield return new SKRoundRect(Box(LastRect), Style.CornerRadius); } }

        /// <summary>The panel's rectangle (half a pixel in, for crisp borders).</summary>
        protected static SKRect Box(PixelRect r) { return new SKRect(r.Left + 0.5f, r.Top + 0.5f, r.Right - 0.5f, r.Bottom - 0.5f); }

        /// <inheritdoc/>
        public void Render(SKCanvas canvas, PixelRect rect, SkiaRenderOptions options)
        {
            Clamp();
            PanelStyle s = Style;
            SKRect box = Box(rect);
            if (DrawsPanel)
                using (var shape = new SKRoundRect(box, s.CornerRadius))
                {
                    ControlPainter.DrawShadow(canvas, shape, s.ShadowColor, s.ShadowBlur, s.ShadowOffsetY);
                    using (SKPaint fill = ControlPainter.Fill(s.FillColor)) canvas.DrawRoundRect(shape, fill);
                }
            DrawHeader(canvas, rect, options);
            DrawFooter(canvas, rect, options);
            SKRect thumb = Thumb(rect);
            if (!thumb.IsEmpty)
                using (SKPaint bar = ControlPainter.Fill(new Color(s.TitleColor.R, s.TitleColor.G, s.TitleColor.B, 70)))
                    canvas.DrawRoundRect(thumb, 2.5f, 2.5f, bar);
            if (DrawsPanel && s.BorderColor.A > 0 && s.BorderWidth > 0)
                using (var shape = new SKRoundRect(box, s.CornerRadius))
                using (SKPaint border = ControlPainter.Stroke(s.BorderColor, s.BorderWidth))
                    canvas.DrawRoundRect(shape, border);
        }

        /// <summary>Draws the header (nothing by default).</summary>
        protected virtual void DrawHeader(SKCanvas canvas, PixelRect rect, SkiaRenderOptions options) { }

        /// <summary>Draws the footer (nothing by default).</summary>
        protected virtual void DrawFooter(SKCanvas canvas, PixelRect rect, SkiaRenderOptions options) { }

        /// <summary>Draws a title in the header band.</summary>
        protected void DrawTitle(SKCanvas canvas, string title, float left, float midY, float right)
        {
            if (string.IsNullOrEmpty(title)) return;
            using (SKPaint text = ControlPainter.Text(Style.FontName, Style.TitleFontSize, true, Style.TitleColor))
            {
                canvas.Save();
                canvas.ClipRect(new SKRect(left, midY - 40, right, midY + 40));
                ControlPainter.DrawTextMiddle(canvas, title, left, midY, text);
                canvas.Restore();
            }
        }
    }

    /// <summary>
    /// A panel that stacks controls (or any elements) and scrolls them when they do not fit: the wheel, a drag on
    /// the panel (a finger) or its scroll bar. Put it anywhere (an anchor, a table cell, a hover panel).
    /// </summary>
    public class ScrollViewer : StackContainer
    {
        /// <inheritdoc/>
        protected override bool CanScroll { get { return true; } }
    }

    /// <summary>A card with a title over the controls it stacks (it grows with them; it does not scroll).</summary>
    public class GroupBox : StackContainer
    {
        /// <summary>A group titled <paramref name="title"/>.</summary>
        public GroupBox(string title = null) { Header = title; }

        /// <summary>The title.</summary>
        public string Header { get { return titleValue; } set { SetProperty(ref titleValue, value); } }
        private string titleValue;

        /// <inheritdoc/>
        protected override float HeaderHeight { get { return string.IsNullOrEmpty(Header) ? 0 : Style.TitleFontSize + 18; } }

        /// <inheritdoc/>
        protected override void DrawHeader(SKCanvas canvas, PixelRect rect, SkiaRenderOptions options)
        {
            DrawTitle(canvas, Header, rect.Left + Style.Padding, rect.Top + HeaderHeight / 2 + 3, rect.Right - Style.Padding);
        }
    }

    /// <summary>
    /// A group whose controls fold away: a click on its header (title and arrow) opens or closes it. Expanders with
    /// the same <see cref="Group"/> in the same container form an accordion: opening one closes the others. Placed
    /// by its desired size (an anchor without a height, a stack, an Auto row) it shrinks to its header when closed.
    /// </summary>
    public class Expander : GroupBox
    {
        private bool expanded;
        private bool hoverHeader;

        /// <summary>An expander titled <paramref name="title"/>, open or not.</summary>
        public Expander(string title = null, bool isExpanded = false) : base(title) { expanded = isExpanded; }

        /// <summary>An accordion name: of the expanders with the same group in the same container, one is open.</summary>
        public string Group { get { return groupValue; } set { SetProperty(ref groupValue, value); } }
        private string groupValue;

        /// <summary>Raised when it opens.</summary>
        public event EventHandler Expanded;

        /// <summary>Raised when it closes.</summary>
        public event EventHandler Collapsed;

        /// <summary>True when open.</summary>
        public bool IsExpanded
        {
            get { return expanded; }
            set
            {
                if (value == expanded) return;
                expanded = value;
                if (expanded && Group != null)
                {
                    var slot = Placement as ContainerSlot;
                    IEnumerable<FigureElement> siblings = slot != null ? slot.Container.Children : Figure != null ? Figure.Elements : Enumerable.Empty<FigureElement>();
                    foreach (Expander other in siblings.OfType<Expander>().ToList())
                        if (other != this && other.Group == Group) other.IsExpanded = false;
                }
                RaiseChanged(expanded ? Expanded : Collapsed);
            }
        }

        /// <inheritdoc/>
        protected override bool FocusableByDefault { get { return true; } }

        internal override PixelRect FocusRing(PixelRect rect) { return new PixelRect(rect.Left + 3, rect.Right - 3, rect.Top + HeaderHeight - 3, rect.Top + 3); }

        /// <inheritdoc/>
        protected internal override bool ShowsChildren { get { return expanded; } }

        internal override void Reveal(FigureElement child) { IsExpanded = true; }

        /// <inheritdoc/>
        protected override float HeaderHeight { get { return Style.TitleFontSize + 22; } }

        /// <inheritdoc/>
        protected override InputResult OnHeaderInput(UserInputProcessor input, IUserAction action, Pixel pixel)
        {
            var button = action as IMouseButtonAction;
            if (button != null && button.IsPressed && button.Button == MouseButton.Left) { IsExpanded = !IsExpanded; return InputResult.Done; }
            return InputResult.Consumed;
        }

        /// <inheritdoc/>
        protected override bool OnHover(Pixel? pixel)
        {
            bool now = pixel.HasValue && pixel.Value.Y < LastRect.Top + HeaderHeight;
            if (now == hoverHeader) return false;
            hoverHeader = now;
            return true;
        }

        /// <inheritdoc/>
        protected override InputResult OnKey(UserInputProcessor input, Key key)
        {
            if (key.Equals(Key.Enter) || key.Equals(Key.Space)) { IsExpanded = !IsExpanded; return InputResult.Done; }
            return InputResult.None;
        }

        /// <inheritdoc/>
        protected override void DrawHeader(SKCanvas canvas, PixelRect rect, SkiaRenderOptions options)
        {
            PanelStyle s = Style;
            float h = HeaderHeight, mid = rect.Top + h / 2;
            if (hoverHeader && !options.Vector)
                using (SKPaint fill = ControlPainter.Fill(new Color(s.TitleColor.R, s.TitleColor.G, s.TitleColor.B, 14)))
                    canvas.DrawRoundRect(new SKRect(rect.Left + 3, rect.Top + 3, rect.Right - 3, rect.Top + h - 3), s.CornerRadius - 2, s.CornerRadius - 2, fill);
            // the arrow: right when closed, down when open
            float cx = rect.Left + s.Padding + 5;
            using (SKPaint arrow = ControlPainter.Stroke(s.TitleColor, 1.8f))
            using (var path = new SKPath())
            {
                if (expanded) { path.MoveTo(cx - 4.5f, mid - 2); path.LineTo(cx, mid + 2.5f); path.LineTo(cx + 4.5f, mid - 2); }
                else { path.MoveTo(cx - 2, mid - 4.5f); path.LineTo(cx + 2.5f, mid); path.LineTo(cx - 2, mid + 4.5f); }
                canvas.DrawPath(path, arrow);
            }
            DrawTitle(canvas, Header, cx + 14, mid, rect.Right - s.Padding);
            if (expanded && Children.Count > 0)
                using (var line = new SKPaint { Color = ControlPainter.Sk(s.TabLineColor), StrokeWidth = 1 })
                    canvas.DrawLine(rect.Left + s.Padding, (float)Math.Round(rect.Top + h) - 0.5f, rect.Right - s.Padding, (float)Math.Round(rect.Top + h) - 0.5f, line);
        }
    }
}
