using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AtlasPlot.Interactivity;
using AtlasPlot.Interactivity.UserActions;
using AtlasPlot.Skia;
using SkiaSharp;
using Color = ScottPlot.Color;
using Colors = ScottPlot.Colors;
using PixelRect = ScottPlot.PixelRect;
using Pixel = ScottPlot.Pixel;
using PixelSize = ScottPlot.PixelSize;

namespace AtlasPlot.Controls
{
    /// <summary>
    /// An element that only places its <see cref="ContainerElement.Children"/>: controls, axes and other panels. Each
    /// child gets a room, and sits in it by its <see cref="FigureElement.Margin"/>, its alignments and its size
    /// (<see cref="FigureElement.Width"/>, <see cref="FigureElement.Height"/>, or what it wants). Panels in panels make the
    /// tree of a user interface: give its root to <see cref="Figure.Content"/>. A panel of your own overrides
    /// <see cref="Measure"/> and <see cref="Arrange"/>.
    /// </summary>
    public abstract class Panel : ContainerElement, ISkiaRenderable, IInputElement, IDesiredSize
    {
        private Dictionary<FigureElement, PixelRect> rooms;
        private PixelRect roomsFor;
        private int roomsPass;

        /// <summary>The color behind the children (transparent by default: the mouse goes through to what is below).</summary>
        public Color Background { get { return background; } set { SetProperty(ref background, value); } }
        private Color background = Colors.Transparent;

        /// <inheritdoc/>
        protected override int DefaultZIndex { get { return 0; } }

        /// <inheritdoc/>
        public override bool IsHitTestVisible { get { return Background.A > 0; } }

        /// <summary>The children that take room.</summary>
        protected IEnumerable<FigureElement> VisibleChildren { get { return Children.Where(c => c.IsVisible); } }

        /// <summary>The size the panel wants, for what its children want (<see cref="SizeOf"/>).</summary>
        protected abstract PixelSize Measure();

        /// <summary>Gives each child its room in <paramref name="rect"/> with <paramref name="place"/>.</summary>
        protected abstract void Arrange(PixelRect rect, Action<FigureElement, PixelRect> place);

        /// <summary>The size <paramref name="child"/> wants, its margin included.</summary>
        protected static PixelSize SizeOf(FigureElement child) { return child.WantedSize(); }

        /// <summary>A rectangle from its top left corner and its size.</summary>
        protected static PixelRect Room(float left, float top, float width, float height)
        {
            return new PixelRect(left, left + Math.Max(0, width), top + Math.Max(0, height), top);
        }

        /// <inheritdoc/>
        public PixelSize DesiredSize { get { return Measure(); } }

        InputResult IInputElement.Execute(UserInputProcessor input, IUserAction action)
        {
            // a panel with a background keeps the mouse from what is below it; one in a panel that scrolls leaves it to that one
            if (Background.A == 0 || !(action is IMouseAction)) return InputResult.None;
            for (ContainerElement p = Parent; p != null; p = p.Parent) if (p is StackContainer) return InputResult.None;
            return InputResult.Consumed;
        }

        /// <inheritdoc/>
        protected internal override PixelRect ChildRect(FigureElement child, PixelRect rect)
        {
            int pass = Figure != null ? Figure.LayoutPass : 0;
            if (rooms == null || pass == 0 || pass != roomsPass || !ElementPictureCache.Same(rect, roomsFor))
            {
                var found = new Dictionary<FigureElement, PixelRect>();
                Arrange(rect, (c, r) => found[c] = r);
                rooms = found;
                roomsFor = rect;
                roomsPass = pass;
            }
            PixelRect room;
            return rooms.TryGetValue(child, out room) ? room : Room(rect.Left, rect.Top, 0, 0);
        }

        // the shadow of a child at the edge is not cut; what the panel is in still clips it
        /// <inheritdoc/>
        protected internal override PixelRect Viewport(PixelRect rect) { return new PixelRect(-1e7f, 1e7f, 1e7f, -1e7f); }

        /// <inheritdoc/>
        public virtual void Render(SKCanvas canvas, PixelRect rect, SkiaRenderOptions options)
        {
            if (Background.A == 0) return;
            using (SKPaint fill = ControlPainter.Fill(Background)) canvas.DrawRect(new SKRect(rect.Left, rect.Top, rect.Right, rect.Bottom), fill);
        }
    }

    /// <summary>Puts its children one after another, down (the default) or across, each at the size it wants that way and stretched the other.</summary>
    public class StackPanel : Panel
    {
        /// <summary>Vertical (the default) or horizontal.</summary>
        public Orientation Orientation { get { return orientation; } set { SetProperty(ref orientation, value); } }
        private Orientation orientation = Orientation.Vertical;

        /// <summary>Space between two children, in pixels.</summary>
        public float Spacing { get { return spacing; } set { SetProperty(ref spacing, value); } }
        private float spacing;

        /// <inheritdoc/>
        protected override PixelSize Measure()
        {
            float along = 0, across = 0;
            int n = 0;
            bool down = Orientation == Orientation.Vertical;
            foreach (FigureElement c in VisibleChildren)
            {
                PixelSize s = SizeOf(c);
                along += (down ? s.Height : s.Width) + (n++ > 0 ? Spacing : 0);
                across = Math.Max(across, down ? s.Width : s.Height);
            }
            return down ? new PixelSize(across, along) : new PixelSize(along, across);
        }

        /// <inheritdoc/>
        protected override void Arrange(PixelRect rect, Action<FigureElement, PixelRect> place)
        {
            float at = Orientation == Orientation.Vertical ? rect.Top : rect.Left;
            foreach (FigureElement c in VisibleChildren)
            {
                PixelSize s = SizeOf(c);
                if (Orientation == Orientation.Vertical) { place(c, Room(rect.Left, at, rect.Width, s.Height)); at += s.Height + Spacing; }
                else { place(c, Room(at, rect.Top, s.Width, rect.Height)); at += s.Width + Spacing; }
            }
        }
    }

    /// <summary>
    /// Puts its children one after another across (the default) or down, as Avalonia's WrapPanel, going on to a new line
    /// where the room ends, as words in a paragraph: a row of chips, of tiles, of buttons that wraps when the window is narrow.
    /// Each child is as large as it wants (or <see cref="ItemWidth"/> × <see cref="ItemHeight"/>), each line as tall as its
    /// tallest child. The height it wants is that of the lines it makes in the width it was given last (its
    /// <see cref="FigureElement.Width"/>, or <see cref="FigureElement.MaxWidth"/>, before it was ever laid out); when that
    /// width changes the figure lays itself out once more.
    /// </summary>
    public class WrapPanel : Panel
    {
        /// <summary>Horizontal (the default): lines of children across, one under the other. Vertical: columns, side by side.</summary>
        public Orientation Orientation { get { return orientation; } set { SetProperty(ref orientation, value); } }
        private Orientation orientation = Orientation.Horizontal;

        /// <summary>The width of every child (NaN, the default: each its own).</summary>
        public float ItemWidth { get { return itemWidth; } set { SetProperty(ref itemWidth, value); } }
        private float itemWidth = float.NaN;

        /// <summary>The height of every child (NaN, the default: each its own; a line is as tall as its tallest).</summary>
        public float ItemHeight { get { return itemHeight; } set { SetProperty(ref itemHeight, value); } }
        private float itemHeight = float.NaN;

        /// <summary>Space between two children of a line, in pixels.</summary>
        public float ItemSpacing { get { return itemSpacing; } set { SetProperty(ref itemSpacing, value); } }
        private float itemSpacing;

        /// <summary>Space between two lines, in pixels.</summary>
        public float LineSpacing { get { return lineSpacing; } set { SetProperty(ref lineSpacing, value); } }
        private float lineSpacing;

        // the room along its lines it was offered last, before its alignment (NaN: never laid out)
        private float lastRoom = float.NaN;

        // the line each child went on at the last layout
        private readonly Dictionary<FigureElement, int> lineOf = new Dictionary<FigureElement, int>();

        // the room it is offered along its lines: what its parent gave it, before its alignment shrank it to its measure
        private float Offered(PixelRect rect)
        {
            float offered = Across ? OfferedWidth : OfferedHeight, got = Across ? rect.Width : rect.Height;
            return float.IsNaN(offered) ? got : Math.Max(offered, got);
        }

        private bool Across { get { return Orientation == Orientation.Horizontal; } }

        // a child's size, along the lines (u) and across them (v)
        private void SizeOfItem(FigureElement c, out float u, out float v)
        {
            PixelSize s = SizeOf(c);
            float w = float.IsNaN(ItemWidth) ? s.Width : ItemWidth, h = float.IsNaN(ItemHeight) ? s.Height : ItemHeight;
            u = Across ? w : h;
            v = Across ? h : w;
        }

        // the lines the children make in a room of that length along them: each line's children, length and thickness
        private List<Tuple<List<FigureElement>, float, float>> Lines(float room)
        {
            var lines = new List<Tuple<List<FigureElement>, float, float>>();
            var line = new List<FigureElement>();
            float length = 0, thick = 0;
            foreach (FigureElement c in VisibleChildren)
            {
                float u, v;
                SizeOfItem(c, out u, out v);
                if (line.Count > 0 && length + ItemSpacing + u > room + 0.01f)
                {
                    lines.Add(Tuple.Create(line, length, thick));
                    line = new List<FigureElement>();
                    length = thick = 0;
                }
                length += (line.Count > 0 ? ItemSpacing : 0) + u;
                thick = Math.Max(thick, v);
                line.Add(c);
            }
            if (line.Count > 0) lines.Add(Tuple.Create(line, length, thick));
            return lines;
        }

        // the room along the lines to measure with: its own size, the room it had, its limit, or none
        private float MeasureRoom()
        {
            float own = Across ? Width : Height, max = Across ? MaxWidth : MaxHeight;
            if (!float.IsNaN(own)) return own;
            if (!float.IsNaN(lastRoom)) return Math.Min(lastRoom, max);
            return max;
        }

        /// <inheritdoc/>
        protected override PixelSize Measure()
        {
            List<Tuple<List<FigureElement>, float, float>> lines = Lines(MeasureRoom());
            float along = lines.Count == 0 ? 0 : lines.Max(l => l.Item2);
            float across = lines.Sum(l => l.Item3) + Math.Max(0, lines.Count - 1) * LineSpacing;
            return Across ? new PixelSize(along, across) : new PixelSize(across, along);
        }

        /// <inheritdoc/>
        protected override void Arrange(PixelRect rect, Action<FigureElement, PixelRect> place)
        {
            float room = Across ? rect.Width : rect.Height, offered = Offered(rect);
            if (float.IsNaN(lastRoom) || Math.Abs(offered - lastRoom) > 0.5f)
            {
                // measured for another room: the lines it wants may differ, so the figure is laid out once more (a panel
                // not stretched grows back when its parent has more room: it measures with the room offered, not its own)
                bool measuredOther = float.IsNaN(Across ? Width : Height) && !Measure().Equals(MeasureFor(offered));
                lastRoom = offered;
                if (measuredOther && Figure != null && Figure.LayoutPass != 0) Figure.LayoutAgain = true;
            }
            float at = Across ? rect.Top : rect.Left;
            lineOf.Clear();
            int number = 0;
            foreach (Tuple<List<FigureElement>, float, float> line in Lines(room))
            {
                foreach (FigureElement c in line.Item1) lineOf[c] = number;
                number++;
                float x = Across ? rect.Left : rect.Top;
                foreach (FigureElement c in line.Item1)
                {
                    float u, v;
                    SizeOfItem(c, out u, out v);
                    // no wider than the line: a WrapPanel in it wraps there
                    float given = Math.Min(u, room);
                    place(c, Across ? Room(x, at, given, line.Item3) : Room(at, x, line.Item3, given));
                    x += u + ItemSpacing;
                }
                at += line.Item3 + LineSpacing;
            }
        }

        // what Measure would say for a room of that length
        private PixelSize MeasureFor(float room)
        {
            float before = lastRoom;
            lastRoom = room;
            try { return Measure(); }
            finally { lastRoom = before; }
        }

        /// <summary>The line it put <paramref name="child"/> on at its last layout, from 0; -1 for one it did not place.</summary>
        internal int LineOf(FigureElement child)
        {
            int line;
            return lineOf.TryGetValue(child, out line) ? line : -1;
        }

        /// <summary>
        /// Where something dropped at <paramref name="pointer"/> goes among children of a WrapPanel: the index before which
        /// it goes (<c>rects.Count</c>: after the last), and the segment (<paramref name="from"/>, <paramref name="to"/>) that
        /// marks it, between two children or at the end of a line where it wraps. <paramref name="rects"/> are the children
        /// shown, in order, and <paramref name="lines"/> the line each is on (<see cref="LineOf"/>); <paramref name="room"/>
        /// is the panel's rectangle, for a panel with no children. The designer drops with it.
        /// </summary>
        internal static int DropIndex(IList<PixelRect> rects, IList<int> lines, bool across, Pixel pointer, PixelRect room, out Pixel from, out Pixel to)
        {
            if (rects.Count == 0)
            {
                float at = across ? room.Left + 2 : room.Top + 2;
                from = new Pixel(across ? at : room.Left, across ? room.Top : at);
                to = new Pixel(across ? at : room.Right, across ? room.Bottom : at);
                return 0;
            }
            // the lines as the panel made them: runs of the same line number
            var runs = new List<int[]>();   // first and last index of each line
            for (int i = 0; i < rects.Count; i++)
            {
                if (i == 0 || lines[i] != lines[i - 1]) runs.Add(new[] { i, i });
                else runs[runs.Count - 1][1] = i;
            }
            float q = across ? pointer.Y : pointer.X, u = across ? pointer.X : pointer.Y;
            for (int l = 0; l < runs.Count; l++)
            {
                int first = runs[l][0], last = runs[l][1];
                float start = float.MaxValue, end = float.MinValue;
                for (int i = first; i <= last; i++)
                {
                    start = Math.Min(start, across ? rects[i].Top : rects[i].Left);
                    end = Math.Max(end, across ? rects[i].Bottom : rects[i].Right);
                }
                if (l + 1 < runs.Count)
                {
                    int f = runs[l + 1][0], g = runs[l + 1][1];
                    float next = float.MaxValue;
                    for (int i = f; i <= g; i++) next = Math.Min(next, across ? rects[i].Top : rects[i].Left);
                    if (q >= (end + next) / 2) continue;   // nearer the next line
                }
                for (int i = first; i <= last; i++)
                {
                    PixelRect r = rects[i];
                    float lo = across ? r.Left : r.Top, hi = across ? r.Right : r.Bottom;
                    if (u < (lo + hi) / 2)
                    {
                        // halfway between it and the one before on the line, or just before the first
                        float edge = i > first ? ((across ? rects[i - 1].Right : rects[i - 1].Bottom) + lo) / 2 : lo - 1;
                        from = across ? new Pixel(edge, start) : new Pixel(start, edge);
                        to = across ? new Pixel(edge, end) : new Pixel(end, edge);
                        return i;
                    }
                }
                float after = (across ? rects[last].Right : rects[last].Bottom) + 1;
                from = across ? new Pixel(after, start) : new Pixel(start, after);
                to = across ? new Pixel(after, end) : new Pixel(end, after);
                return last + 1;
            }
            from = to = new Pixel(room.Left, room.Top);
            return rects.Count;   // not reached: the last line takes every pointer
        }
    }

    /// <summary>
    /// Puts each child along a side (<see cref="SetDock"/>; the left by default), in order, each taking its strip from
    /// what the others left; the last one gets the rest (<see cref="LastChildFill"/>), such as the plot of a window.
    /// </summary>
    public class DockPanel : Panel
    {
        /// <summary>True (the default): the last child fills what is left, whatever its side.</summary>
        public bool LastChildFill { get { return lastChildFill; } set { SetProperty(ref lastChildFill, value); } }
        private bool lastChildFill = true;

        /// <summary>Puts <paramref name="element"/> along <paramref name="dock"/> in its dock panel.</summary>
        public static void SetDock(FigureElement element, Dock dock)
        {
            element.PanelDock = dock;
            element.Invalidate();
        }

        /// <summary>The side of <paramref name="element"/> in its dock panel.</summary>
        public static Dock GetDock(FigureElement element) { return element.PanelDock; }

        private static bool Across(FigureElement c) { return c.PanelDock == Dock.Top || c.PanelDock == Dock.Bottom; }

        /// <inheritdoc/>
        protected override PixelSize Measure()
        {
            // from the last child out: a strip across adds its height, one at a side its width
            float width = 0, height = 0;
            foreach (FigureElement c in VisibleChildren.Reverse())
            {
                PixelSize s = SizeOf(c);
                if (Across(c)) { height += s.Height; width = Math.Max(width, s.Width); }
                else { width += s.Width; height = Math.Max(height, s.Height); }
            }
            return new PixelSize(width, height);
        }

        /// <inheritdoc/>
        protected override void Arrange(PixelRect rect, Action<FigureElement, PixelRect> place)
        {
            float left = rect.Left, top = rect.Top, right = rect.Right, bottom = rect.Bottom;
            List<FigureElement> all = VisibleChildren.ToList();
            for (int i = 0; i < all.Count; i++)
            {
                FigureElement c = all[i];
                if (LastChildFill && i == all.Count - 1) { place(c, Room(left, top, right - left, bottom - top)); return; }
                PixelSize s = SizeOf(c);
                float w = Math.Min(s.Width, right - left), h = Math.Min(s.Height, bottom - top);
                switch (c.PanelDock)
                {
                    case Dock.Top: place(c, Room(left, top, right - left, h)); top += h; break;
                    case Dock.Bottom: place(c, Room(left, bottom - h, right - left, h)); bottom -= h; break;
                    case Dock.Right: place(c, Room(right - w, top, w, bottom - top)); right -= w; break;
                    default: place(c, Room(left, top, w, bottom - top)); left += w; break;
                }
            }
        }
    }

    /// <summary>
    /// A panel that puts each child at distances from its edges, as Avalonia's Canvas: <see cref="SetLeft"/> and
    /// <see cref="SetTop"/> from the top left, <see cref="SetRight"/> and <see cref="SetBottom"/> from the other edges (a
    /// child held by its right edge stays there when the panel grows). A child takes its desired size (or its
    /// <see cref="FigureElement.Width"/> and <see cref="FigureElement.Height"/>); one held at both edges of a direction and
    /// with no size of its own stretches between them, as an anchor of Windows Forms (in Avalonia the left and top win).
    /// </summary>
    public class Canvas : Panel
    {
        /// <summary>The distance of <paramref name="element"/> from the left edge of its canvas (NaN: not held there).</summary>
        public static void SetLeft(FigureElement element, double value) { element.PanelLeft = value; element.Invalidate(); }

        /// <summary>The distance of <paramref name="element"/> from the left edge of its canvas, or NaN.</summary>
        public static double GetLeft(FigureElement element) { return element.PanelLeft; }

        /// <summary>The distance of <paramref name="element"/> from the top edge of its canvas (NaN: not held there).</summary>
        public static void SetTop(FigureElement element, double value) { element.PanelTop = value; element.Invalidate(); }

        /// <summary>The distance of <paramref name="element"/> from the top edge of its canvas, or NaN.</summary>
        public static double GetTop(FigureElement element) { return element.PanelTop; }

        /// <summary>The distance of <paramref name="element"/> from the right edge of its canvas (NaN: not held there).</summary>
        public static void SetRight(FigureElement element, double value) { element.PanelRight = value; element.Invalidate(); }

        /// <summary>The distance of <paramref name="element"/> from the right edge of its canvas, or NaN.</summary>
        public static double GetRight(FigureElement element) { return element.PanelRight; }

        /// <summary>The distance of <paramref name="element"/> from the bottom edge of its canvas (NaN: not held there).</summary>
        public static void SetBottom(FigureElement element, double value) { element.PanelBottom = value; element.Invalidate(); }

        /// <summary>The distance of <paramref name="element"/> from the bottom edge of its canvas, or NaN.</summary>
        public static double GetBottom(FigureElement element) { return element.PanelBottom; }

        /// <inheritdoc/>
        protected override PixelSize Measure()
        {
            // room for the children held by their left and top edges
            float width = 0, height = 0;
            foreach (FigureElement c in VisibleChildren)
            {
                PixelSize s = SizeOf(c);
                width = Math.Max(width, (float)(Offset(c.PanelLeft) + Offset(c.PanelRight)) + s.Width);
                height = Math.Max(height, (float)(Offset(c.PanelTop) + Offset(c.PanelBottom)) + s.Height);
            }
            return new PixelSize(width, height);
        }

        private static double Offset(double v) { return double.IsNaN(v) ? 0 : v; }

        /// <inheritdoc/>
        protected override void Arrange(PixelRect rect, Action<FigureElement, PixelRect> place)
        {
            foreach (FigureElement c in VisibleChildren)
            {
                PixelSize s = SizeOf(c);
                float x, w, y, h;
                Span(rect.Left, rect.Width, c.PanelLeft, c.PanelRight, s.Width, float.IsNaN(c.Width), out x, out w);
                Span(rect.Top, rect.Height, c.PanelTop, c.PanelBottom, s.Height, float.IsNaN(c.Height), out y, out h);
                place(c, Room(x, y, w, h));
            }
        }

        // one direction: held at the start, at the end, at both (stretched when free to), or at neither (at the start)
        private static void Span(float start, float length, double near, double far, float wanted, bool free, out float at, out float size)
        {
            bool n = !double.IsNaN(near), f = !double.IsNaN(far);
            size = wanted;
            if (n && f && free) size = Math.Max(0, length - (float)near - (float)far);
            if (n) at = start + (float)near;
            else if (f) at = start + length - (float)far - size;
            else at = start;
        }
    }

    /// <summary>How a <see cref="GridLength"/> is given.</summary>
    public enum GridUnitType
    {
        /// <summary>As large as what is in it wants.</summary>
        Auto,
        /// <summary>A number of pixels.</summary>
        Pixel,
        /// <summary>A share of what the others leave, by its weight.</summary>
        Star,
    }

    /// <summary>The size of a row or a column of a <see cref="Grid"/>: "Auto", pixels ("120") or a share of what is left ("*", "2*").</summary>
    public struct GridLength
    {
        /// <summary><paramref name="value"/> pixels, or a weight, as <paramref name="type"/> says.</summary>
        public GridLength(double value, GridUnitType type = GridUnitType.Pixel) : this() { Value = value; GridUnitType = type; }

        /// <summary>Pixels or a weight.</summary>
        public double Value { get; private set; }
        /// <summary>What <see cref="Value"/> counts.</summary>
        public GridUnitType GridUnitType { get; private set; }

        /// <summary>As large as what is in it wants.</summary>
        public static GridLength Auto { get { return new GridLength(0, GridUnitType.Auto); } }
        /// <summary>One share of what is left.</summary>
        public static GridLength Star { get { return new GridLength(1, GridUnitType.Star); } }

        /// <summary>Reads "Auto", "120", "*" or "2*".</summary>
        public static GridLength Parse(string s)
        {
            string t = (s ?? "").Trim();
            if (string.Equals(t, "auto", StringComparison.OrdinalIgnoreCase)) return Auto;
            if (t.EndsWith("*", StringComparison.Ordinal))
                return new GridLength(t.Length == 1 ? 1 : double.Parse(t.Substring(0, t.Length - 1), CultureInfo.InvariantCulture), GridUnitType.Star);
            return new GridLength(double.Parse(t, CultureInfo.InvariantCulture));
        }

        internal static IEnumerable<GridLength> ParseAll(string s)
        {
            return s.Split(new[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries).Select(Parse);
        }
    }

    /// <summary>A row of a <see cref="Grid"/>.</summary>
    public class RowDefinition
    {
        /// <summary>A row as high as <paramref name="height"/> says.</summary>
        public RowDefinition(GridLength height) { Height = height; }
        /// <summary>A row that takes one share of what is left.</summary>
        public RowDefinition() : this(GridLength.Star) { }
        /// <summary>Its height.</summary>
        public GridLength Height { get; set; }
        /// <summary>The least height it gets, in pixels.</summary>
        public double MinHeight { get; set; }
        /// <summary>The most height it gets, in pixels.</summary>
        public double MaxHeight { get; set; } = double.PositiveInfinity;
        /// <summary>The height it got at the last layout, in pixels.</summary>
        public double ActualHeight { get; internal set; }
    }

    /// <summary>A column of a <see cref="Grid"/>.</summary>
    public class ColumnDefinition
    {
        /// <summary>A column as wide as <paramref name="width"/> says.</summary>
        public ColumnDefinition(GridLength width) { Width = width; }
        /// <summary>A column that takes one share of what is left.</summary>
        public ColumnDefinition() : this(GridLength.Star) { }
        /// <summary>Its width.</summary>
        public GridLength Width { get; set; }
        /// <summary>The least width it gets, in pixels.</summary>
        public double MinWidth { get; set; }
        /// <summary>The most width it gets, in pixels.</summary>
        public double MaxWidth { get; set; } = double.PositiveInfinity;
        /// <summary>The width it got at the last layout, in pixels.</summary>
        public double ActualWidth { get; internal set; }
    }

    /// <summary>The rows of a <see cref="Grid"/>, top to bottom.</summary>
    public class RowDefinitions : List<RowDefinition>
    {
        /// <summary>No rows yet.</summary>
        public RowDefinitions() { }
        /// <summary>Rows written as text, such as "Auto,*,2*,120".</summary>
        public RowDefinitions(string s) { foreach (GridLength g in GridLength.ParseAll(s)) Add(new RowDefinition(g)); }
    }

    /// <summary>The columns of a <see cref="Grid"/>, left to right.</summary>
    public class ColumnDefinitions : List<ColumnDefinition>
    {
        /// <summary>No columns yet.</summary>
        public ColumnDefinitions() { }
        /// <summary>Columns written as text, such as "Auto,*,2*,120".</summary>
        public ColumnDefinitions(string s) { foreach (GridLength g in GridLength.ParseAll(s)) Add(new ColumnDefinition(g)); }
    }

    /// <summary>
    /// Rows and columns, each as large as its children want (Auto), a number of pixels, or a share of what is left (*).
    /// A child says where it goes with <see cref="SetRow"/>, <see cref="SetColumn"/>, <see cref="SetRowSpan"/> and
    /// <see cref="SetColumnSpan"/>; children in the same cell are drawn one over another. Without rows or columns there is one.
    /// </summary>
    public class Grid : Panel
    {
        /// <summary>The rows.</summary>
        public RowDefinitions RowDefinitions { get { return rows; } set { SetProperty(ref rows, value ?? new RowDefinitions()); } }
        private RowDefinitions rows = new RowDefinitions();

        /// <summary>The columns.</summary>
        public ColumnDefinitions ColumnDefinitions { get { return columns; } set { SetProperty(ref columns, value ?? new ColumnDefinitions()); } }
        private ColumnDefinitions columns = new ColumnDefinitions();

        /// <summary>Space between two rows, in pixels.</summary>
        public float RowSpacing { get { return rowSpacing; } set { SetProperty(ref rowSpacing, value); } }
        private float rowSpacing;

        /// <summary>Space between two columns, in pixels.</summary>
        public float ColumnSpacing { get { return columnSpacing; } set { SetProperty(ref columnSpacing, value); } }
        private float columnSpacing;

        /// <summary>Puts <paramref name="element"/> in row <paramref name="row"/>, from 0.</summary>
        public static void SetRow(FigureElement element, int row) { element.PanelRow = Math.Max(0, row); element.Invalidate(); }
        /// <summary>The row of <paramref name="element"/>.</summary>
        public static int GetRow(FigureElement element) { return element.PanelRow; }
        /// <summary>Puts <paramref name="element"/> in column <paramref name="column"/>, from 0.</summary>
        public static void SetColumn(FigureElement element, int column) { element.PanelColumn = Math.Max(0, column); element.Invalidate(); }
        /// <summary>The column of <paramref name="element"/>.</summary>
        public static int GetColumn(FigureElement element) { return element.PanelColumn; }
        /// <summary>Lets <paramref name="element"/> take <paramref name="span"/> rows.</summary>
        public static void SetRowSpan(FigureElement element, int span) { element.PanelRowSpan = Math.Max(1, span); element.Invalidate(); }
        /// <summary>How many rows <paramref name="element"/> takes.</summary>
        public static int GetRowSpan(FigureElement element) { return element.PanelRowSpan; }
        /// <summary>Lets <paramref name="element"/> take <paramref name="span"/> columns.</summary>
        public static void SetColumnSpan(FigureElement element, int span) { element.PanelColumnSpan = Math.Max(1, span); element.Invalidate(); }
        /// <summary>How many columns <paramref name="element"/> takes.</summary>
        public static int GetColumnSpan(FigureElement element) { return element.PanelColumnSpan; }

        private List<GridLength> Sizes(bool down)
        {
            List<GridLength> sizes = down ? RowDefinitions.Select(r => r.Height).ToList() : ColumnDefinitions.Select(c => c.Width).ToList();
            if (sizes.Count == 0) sizes.Add(GridLength.Star);
            return sizes;
        }

        // the least and the most size of row or column i
        private void Limits(bool down, int i, out float min, out float max)
        {
            min = 0;
            max = float.PositiveInfinity;
            if (down && i < RowDefinitions.Count) { min = (float)RowDefinitions[i].MinHeight; max = (float)RowDefinitions[i].MaxHeight; }
            else if (!down && i < ColumnDefinitions.Count) { min = (float)ColumnDefinitions[i].MinWidth; max = (float)ColumnDefinitions[i].MaxWidth; }
            if (max < min) max = min;
        }

        /// <summary>The sizes of the columns (or the rows) at the last layout (what a <see cref="GridSplitter"/> starts from).</summary>
        internal float[] ActualLengths(bool rows)
        {
            if (rows) return RowDefinitions.Count == 0 ? new[] { LastRect.Height } : RowDefinitions.Select(r => (float)r.ActualHeight).ToArray();
            return ColumnDefinitions.Count == 0 ? new[] { LastRect.Width } : ColumnDefinitions.Select(c => (float)c.ActualWidth).ToArray();
        }

        private static void SpanOf(FigureElement c, bool down, int count, out int first, out int span)
        {
            first = Math.Min(count - 1, down ? c.PanelRow : c.PanelColumn);
            span = Math.Min(count - first, down ? c.PanelRowSpan : c.PanelColumnSpan);
        }

        // the sizes of the rows or the columns; length NaN: as large as they want, the shares too
        private float[] Lengths(bool down, float length)
        {
            List<GridLength> sizes = Sizes(down);
            float spacing = down ? RowSpacing : ColumnSpacing;
            var result = new float[sizes.Count];
            for (int i = 0; i < result.Length; i++) if (sizes[i].GridUnitType == GridUnitType.Pixel) result[i] = (float)sizes[i].Value;
            Func<int, bool> grows = i => sizes[i].GridUnitType == GridUnitType.Auto || (float.IsNaN(length) && sizes[i].GridUnitType == GridUnitType.Star);
            // first what is in one row alone, then what spans several gives what it lacks to the last that can grow
            foreach (bool alone in new[] { true, false })
                foreach (FigureElement c in VisibleChildren)
                {
                    int first, span;
                    SpanOf(c, down, result.Length, out first, out span);
                    if (alone != (span == 1)) continue;
                    if (!float.IsNaN(length) && Enumerable.Range(first, span).Any(i => sizes[i].GridUnitType == GridUnitType.Star)) continue;
                    int last = Enumerable.Range(first, span).Where(grows).DefaultIfEmpty(-1).Last();
                    if (last < 0) continue;
                    PixelSize s = SizeOf(c);
                    float has = result.Skip(first).Take(span).Sum() + spacing * (span - 1), wants = down ? s.Height : s.Width;
                    if (wants > has) result[last] += wants - has;
                }
            // within their least and most sizes
            for (int i = 0; i < result.Length; i++)
            {
                if (sizes[i].GridUnitType == GridUnitType.Star && !float.IsNaN(length)) continue;
                float min, max;
                Limits(down, i, out min, out max);
                result[i] = Math.Max(min, Math.Min(max, result[i]));
            }
            if (float.IsNaN(length)) return result;
            // the shares of what is left; one held by its least or most size is set, and the others share the rest
            var free = Enumerable.Range(0, result.Length).Where(i => sizes[i].GridUnitType == GridUnitType.Star).ToList();
            float left = Math.Max(0, length - result.Where((r, i) => sizes[i].GridUnitType != GridUnitType.Star).Sum() - spacing * (result.Length - 1));
            while (free.Count > 0)
            {
                double weights = free.Sum(i => sizes[i].Value);
                bool held = false;
                foreach (int i in free.ToArray())
                {
                    float min, max, share = weights > 0 ? (float)(left * sizes[i].Value / weights) : 0;
                    Limits(down, i, out min, out max);
                    if (share >= min && share <= max) continue;
                    result[i] = share < min ? min : max;
                    left = Math.Max(0, left - result[i]);
                    free.Remove(i);
                    held = true;
                }
                if (held) continue;
                foreach (int i in free) result[i] = weights > 0 ? (float)(left * sizes[i].Value / weights) : 0;
                break;
            }
            return result;
        }

        /// <inheritdoc/>
        protected override PixelSize Measure()
        {
            float[] w = Lengths(false, float.NaN), h = Lengths(true, float.NaN);
            return new PixelSize(w.Sum() + ColumnSpacing * (w.Length - 1), h.Sum() + RowSpacing * (h.Length - 1));
        }

        /// <inheritdoc/>
        protected override void Arrange(PixelRect rect, Action<FigureElement, PixelRect> place)
        {
            float[] w = Lengths(false, rect.Width), h = Lengths(true, rect.Height);
            for (int i = 0; i < ColumnDefinitions.Count && i < w.Length; i++) ColumnDefinitions[i].ActualWidth = w[i];
            for (int i = 0; i < RowDefinitions.Count && i < h.Length; i++) RowDefinitions[i].ActualHeight = h[i];
            foreach (FigureElement c in VisibleChildren)
            {
                int column, columns, row, rows;
                SpanOf(c, false, w.Length, out column, out columns);
                SpanOf(c, true, h.Length, out row, out rows);
                place(c, Room(rect.Left + w.Take(column).Sum() + ColumnSpacing * column, rect.Top + h.Take(row).Sum() + RowSpacing * row,
                    w.Skip(column).Take(columns).Sum() + ColumnSpacing * (columns - 1), h.Skip(row).Take(rows).Sum() + RowSpacing * (rows - 1)));
            }
        }
    }

    /// <summary>A frame around one element (<see cref="Child"/>): a background, a border, rounded corners and room inside.</summary>
    public class Border : Panel
    {
        /// <summary>The element inside.</summary>
        public FigureElement Child
        {
            get { return Children.Count > 0 ? Children[0] : null; }
            set { Children.Clear(); if (value != null) Children.Add(value); }
        }

        /// <summary>Space between the border and the child.</summary>
        public Thickness Padding { get { return padding; } set { SetProperty(ref padding, value); } }
        private Thickness padding;

        /// <summary>The border's color.</summary>
        public Color BorderBrush { get { return borderBrush; } set { SetProperty(ref borderBrush, value); } }
        private Color borderBrush = Colors.Transparent;

        /// <summary>The border's width, in pixels.</summary>
        public float BorderThickness { get { return borderThickness; } set { SetProperty(ref borderThickness, value); } }
        private float borderThickness;

        /// <summary>How round the corners are, in pixels.</summary>
        public float CornerRadius { get { return cornerRadius; } set { SetProperty(ref cornerRadius, value); } }
        private float cornerRadius;

        /// <inheritdoc/>
        protected override PixelSize Measure()
        {
            float w = Padding.Left + Padding.Right + 2 * BorderThickness, h = Padding.Top + Padding.Bottom + 2 * BorderThickness;
            foreach (FigureElement c in VisibleChildren) { PixelSize s = SizeOf(c); return new PixelSize(w + s.Width, h + s.Height); }
            return new PixelSize(w, h);
        }

        /// <inheritdoc/>
        protected override void Arrange(PixelRect rect, Action<FigureElement, PixelRect> place)
        {
            float b = BorderThickness;
            foreach (FigureElement c in VisibleChildren)
                place(c, Room(rect.Left + b + Padding.Left, rect.Top + b + Padding.Top, rect.Width - 2 * b - Padding.Left - Padding.Right, rect.Height - 2 * b - Padding.Top - Padding.Bottom));
        }

        /// <inheritdoc/>
        public override void Render(SKCanvas canvas, PixelRect rect, SkiaRenderOptions options)
        {
            float i = BorderThickness / 2;
            var box = new SKRect(rect.Left + i, rect.Top + i, rect.Right - i, rect.Bottom - i);
            if (Background.A > 0) using (SKPaint fill = ControlPainter.Fill(Background)) canvas.DrawRoundRect(box, CornerRadius, CornerRadius, fill);
            if (BorderThickness > 0 && BorderBrush.A > 0)
                using (SKPaint line = ControlPainter.Stroke(BorderBrush, BorderThickness)) canvas.DrawRoundRect(box, CornerRadius, CornerRadius, line);
        }
    }
}
