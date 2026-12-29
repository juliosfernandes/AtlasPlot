using System;
using System.Collections.Generic;
using System.Linq;
using AtlasPlot.Controls;
using AtlasPlot.Designer.Code;
using AtlasPlot.Interactivity;
using AtlasPlot.Skia;
using SkiaSharp;
using Color = ScottPlot.Color;
using Pixel = ScottPlot.Pixel;
using PixelRect = ScottPlot.PixelRect;
using PixelSize = ScottPlot.PixelSize;

namespace AtlasPlot.Designer.Ui
{
    /// <summary>Where a drop on the canvas goes: a panel, the place among its children, the cell of a grid.</summary>
    public sealed class DropTarget
    {
        /// <summary>The node that takes it.</summary>
        public DesignNode Parent;

        /// <summary>The index among its children (-1: at the end).</summary>
        public int Index = -1;

        /// <summary>The row and the column of a grid (-1: none).</summary>
        public int Row = -1, Column = -1;

        /// <summary>What to draw, in the canvas's pixels: a line between children or the room it goes in.</summary>
        public PixelRect Mark;

        /// <summary>In a Canvas: where it goes, from the left and top edges of the canvas, in pixels of the view (NaN: not a canvas).</summary>
        public double CanvasLeft = double.NaN, CanvasTop = double.NaN;

        /// <summary>In a DockPanel: the edge it is docked to ("Top", "Bottom", "Left", "Right"), before the control that fills the rest; null: none.</summary>
        public string Dock;
    }

    /// <summary>
    /// The page of the designer: the view live in a figure of its own (a <see cref="FigurePresenter"/> at the zoom), and
    /// over it a layer that takes the mouse: a click selects, a drag moves, a drop from the toolbox adds, a double click
    /// goes to the handler of the main event. The controls of the view are never clicked themselves.
    /// </summary>
    public sealed class DesignCanvas : Panel
    {
        /// <summary>The data of a control of the view dragged on the canvas.</summary>
        public const string NodeFormat = "AtlasPlot.Designer.Node";

        private readonly DesignSession session;
        private readonly Layer layer;
        private SKImage picture;           // the page the preview drew
        private PreviewResult pictureOf;   // the result it comes from
        private SKImage otherPicture;      // the page in the other theme, beside it (BothThemes)
        private PreviewResult otherOf;
        private PixelRect otherPage;       // where it is drawn (empty: not shown)
        private PixelRect page;            // where the page is, in the canvas's pixels

        /// <summary>A canvas of the views of <paramref name="session"/>.</summary>
        public DesignCanvas(DesignSession session)
        {
            this.session = session;
            layer = new Layer(this);
            Background = new Color(245, 245, 245);
            Children.Add(layer);
            DragDrop.SetAllowDrop(layer, true);
            editor.ZIndex = 1000;
            editor.IsVisible = false;
            editor.Submitted += (s, e) => FinishTextEdit(true);
            editor.LostFocus += (s, e) => FinishTextEdit(true);
            Children.Add(editor);
        }

        /// <summary>
        /// A control of the toolbox chosen to be placed: the next click on the page puts it where a drop would (with Ctrl
        /// held, the tool stays chosen for more). Null: a click selects.
        /// </summary>
        public ToolboxEntry ArmedTool
        {
            get { return armed; }
            set
            {
                if (armed == value) return;
                armed = value;
                layer.Invalidate();
                if (ArmedToolChanged != null) ArmedToolChanged(this, EventArgs.Empty);
            }
        }
        private ToolboxEntry armed;

        /// <summary>
        /// True while the turn of each control when Tab moves through the view is shown: a click on a control gives it the
        /// next turn (<see cref="NextTabIndex"/>), from 0 when it is turned on.
        /// </summary>
        public bool ShowsTabOrder
        {
            get { return tabOrder; }
            set { if (tabOrder == value) return; tabOrder = value; NextTabIndex = 0; TurnsGiven.Clear(); layer.Invalidate(); }
        }
        private bool tabOrder;

        /// <summary>The controls given a turn since <see cref="ShowsTabOrder"/> was turned on (their badge is green).</summary>
        public HashSet<string> TurnsGiven { get; } = new HashSet<string>();

        /// <summary>
        /// What is under the mouse, for the status bar: the control there, its size and place in the view; while a control
        /// is dragged or a tool is chosen, where it would go. Null: nothing.
        /// </summary>
        public string PointerInfo { get { return pointerInfo; } }
        private string pointerInfo;

        /// <summary>Raised when <see cref="PointerInfo"/> changes.</summary>
        public event EventHandler PointerInfoChanged;

        internal void SetPointerInfo(string text)
        {
            if (text == pointerInfo) return;
            pointerInfo = text;
            if (PointerInfoChanged != null) PointerInfoChanged(this, EventArgs.Empty);
        }

        /// <summary>A control in words: its name and type, its size and where it is in the view, in pixels of the view.</summary>
        public string Describe(DesignNode n)
        {
            NodeInfo i = n != null ? n.Info : null;
            if (i == null || !i.Shown) return null;
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            return string.Format(inv, "{0} ({1})   {2:0} × {3:0}   at {4:0}, {5:0}", n == session.Doc.View ? "the view" : n.Field, i.TypeName, i.Right - i.Left, i.Bottom - i.Top, i.Left, i.Top);
        }

        /// <summary>Where a drop goes, in words: a cell of a grid, a place in a canvas, before a control of a panel.</summary>
        public string Describe(DropTarget t)
        {
            if (t == null || t.Parent == null) return null;
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            string panel = t.Parent == session.Doc.View ? "the view" : t.Parent.Field;
            if (t.Row >= 0)
            {
                string where = string.Format(inv, "into {0}: row {1}, column {2}", panel, t.Row, t.Column);
                DesignNode there = t.Parent.Children.FirstOrDefault(c => CellOf(c, "Row") == t.Row && CellOf(c, "Column") == t.Column);
                return there == null ? where : where + ", over " + there.Field + ": one will cover the other";
            }
            if (!double.IsNaN(t.CanvasLeft)) return string.Format(inv, "into {0} at {1:0}, {2:0}", panel, t.CanvasLeft, t.CanvasTop);
            if (t.Dock != null) return "into " + panel + ", docked " + t.Dock.ToLowerInvariant();
            if (t.Index >= 0 && t.Index < t.Parent.Children.Count) return "into " + panel + ", before " + t.Parent.Children[t.Index].Field;
            return "into " + panel + ", at the end";
        }

        // the row or the column of a grid a child is in (0 when it says none)
        private static int CellOf(DesignNode n, string which)
        {
            int v;
            string code = n.GetAttached(which);
            return code != null && int.TryParse(code, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out v) ? v : 0;
        }

        /// <summary>The turn the next control clicked gets while <see cref="ShowsTabOrder"/>.</summary>
        public int NextTabIndex { get; set; }

        /// <summary>True (the default) to snap a control moved in a canvas or sized to the edges and middles of the others, with guides; Alt held turns it off for a drag.</summary>
        public bool Snaps { get; set; } = true;

        /// <summary>Raised when <see cref="ArmedTool"/> changes (a control placed, Esc).</summary>
        public event EventHandler ArmedToolChanged;

        // the text of a control typed on the page
        private readonly TextBox editor = new TextBox();
        private DesignNode edited;
        private string editedProperty, editedText;
        private Action<string> editedWrite;

        /// <summary>The control whose text is typed on the page, or null.</summary>
        public DesignNode TextEditNode { get { return edited; } }

        /// <summary>The box the text is typed in, over the control.</summary>
        public TextBox TextEditor { get { return editor; } }

        /// <summary>
        /// Starts typing the text of a control on the page, in a box over it (Enter or leaving it writes it, Esc gives it
        /// up). False when the control shows no text (<see cref="DesignSession.CaptionOf"/>) or is not drawn.
        /// </summary>
        public bool BeginTextEdit(DesignNode n)
        {
            string property = session.CaptionOf(n);
            if (property == null || RectOf(n).Width <= 0) return false;
            PropertyDescription p = session.Describe(n, property);
            return BeginTextEdit(n, n.Field + "." + property, p != null && p.ValueText != null ? p.ValueText : "", text => session.SetValue(n, property, text));
        }

        /// <summary>Starts typing a text over a control, written by <paramref name="write"/> on Enter (the title of axes, say).</summary>
        public bool BeginTextEdit(DesignNode n, string what, string text, Action<string> write)
        {
            if (n == null || RectOf(n).Width <= 0) return false;
            FinishTextEdit(true);
            edited = n;
            editedProperty = what;
            editedWrite = write;
            editedText = text ?? "";
            editor.Text = editedText;
            editor.IsVisible = true;
            editor.ToolTip = what + ": Enter writes it, Esc gives it up";
            if (Figure != null) Figure.Invalidate();
            editor.Focus();
            editor.SelectAll();
            return true;
        }

        /// <summary>Ends the typing of a text on the page: written when <paramref name="keep"/> and changed.</summary>
        public void FinishTextEdit(bool keep)
        {
            if (edited == null) return;
            DesignNode n = edited;
            string text = editor.Text ?? "";
            Action<string> write = editedWrite;
            edited = null;
            editor.IsVisible = false;
            if (Figure != null) Figure.Invalidate();
            if (Figure != null && Figure.Input.KeyboardFocus == editor) Figure.Input.KeyboardFocus = null;
            if (keep && text != editedText && write != null) Run(() => write(text));
        }

        /// <summary>The zoom: 0 to fit the page in the canvas (at most 100%), else pixels of the canvas per pixel of the view.</summary>
        public float Zoom { get { return zoom; } set { SetProperty(ref zoom, Math.Max(0, Math.Min(4, value))); } }
        private float zoom;

        /// <summary>True to draw the divisions of the panels as dashed lines: their bounds, the rows and columns of a grid.</summary>
        public bool ShowsLayoutLines { get { return showsLayoutLines; } set { showsLayoutLines = value; layer.Invalidate(); } }
        private bool showsLayoutLines = true;

        /// <summary>The scale the page is drawn at now.</summary>
        public float Scale { get; private set; } = 1;

        /// <summary>A double click on a control: go to its main event.</summary>
        public event EventHandler<DesignNodeEventArgs> NodeActivated;

        /// <summary>A right click on a control (selected by it): the menu of what can be done with it.</summary>
        public event EventHandler<NodeMenuEventArgs> MenuRequested;

        /// <summary>A click on the ruler of a grid: a row or a column (or the + that adds one) and where to open its menu.</summary>
        public event EventHandler<GridRulerHit> RulerClicked;

        /// <summary>A click on the small arrow beside the control selected: the menu of its tasks.</summary>
        public event EventHandler<NodeMenuEventArgs> TasksRequested;

        /// <summary>Files dropped on a control (images: its icon).</summary>
        public event EventHandler<FilesDroppedEventArgs> FilesDropped;

        /// <summary>Something that went wrong, for the status bar.</summary>
        public event EventHandler<string> Problem;

        // the pixels of a preview as an image
        private static SKImage ImageOf(PreviewResult r)
        {
            if (r == null || r.Pixels == null || r.PixelWidth <= 0) return null;
            var info = new SKImageInfo(r.PixelWidth, r.PixelHeight, SKColorType.Bgra8888, SKAlphaType.Premul);
            System.Runtime.InteropServices.GCHandle pin = System.Runtime.InteropServices.GCHandle.Alloc(r.Pixels, System.Runtime.InteropServices.GCHandleType.Pinned);
            try { return SKImage.FromPixelCopy(info, pin.AddrOfPinnedObject(), info.RowBytes); }
            finally { pin.Free(); }
        }

        /// <summary>Lays the canvas out again (the pages moved: one more beside, or one less).</summary>
        public void InvalidateLayout()
        {
            Figure figure = Figure;
            if (figure != null) figure.Invalidate();   // a frame that draws everything lays it out again
        }

        /// <summary>Where the page in the other theme is drawn, beside the page edited (empty when it is not shown).</summary>
        public PixelRect OtherPage { get { return otherPage; } }

        /// <summary>Shows the page the preview drew last.</summary>
        public void Refresh()
        {
            if (!ReferenceEquals(session.OtherTheme, otherOf))
            {
                otherOf = session.OtherTheme;
                SKImage was = otherPicture;
                otherPicture = ImageOf(otherOf);
                if (was != null) was.Dispose();
                InvalidateLayout();
            }
            PreviewResult last = session.Last;
            if (!ReferenceEquals(last, pictureOf))
            {
                pictureOf = last;
                SKImage old = picture;
                picture = null;
                if (last != null && last.Pixels != null && last.PixelWidth > 0)
                {
                    var info = new SKImageInfo(last.PixelWidth, last.PixelHeight, SKColorType.Bgra8888, SKAlphaType.Premul);
                    System.Runtime.InteropServices.GCHandle pin = System.Runtime.InteropServices.GCHandle.Alloc(last.Pixels, System.Runtime.InteropServices.GCHandleType.Pinned);
                    try { picture = SKImage.FromPixelCopy(info, pin.AddrOfPinnedObject(), info.RowBytes); }
                    finally { pin.Free(); }
                }
                if (old != null) old.Dispose();
            }
            Invalidate();
            layer.Invalidate();
        }

        /// <summary>The drawing of the preview the page shows (for the tests).</summary>
        internal PreviewResult ShownPreview { get { return pictureOf; } }

        /// <summary>The theme of the page (the preview draws it again).</summary>
        public void SetTheme(bool dark)
        {
            if (session.DarkPage == dark) return;
            session.DarkPage = dark;
            if (session.Doc != null) session.Rebuild();
        }

        /// <summary>The nodes the preview drew last.</summary>
        private NodeInfo InfoOf(DesignNode n) { return n == null || session.Last == null ? null : session.Last.Node(n.Field); }

        /// <inheritdoc/>
        protected override PixelSize Measure() { return new PixelSize(400, 300); }

        /// <inheritdoc/>
        protected override void Arrange(PixelRect rect, Action<FigureElement, PixelRect> place)
        {
            float w = session.PageWidth, h = session.PageHeight;
            const float Gap = 24;
            bool both = session.BothThemes && session.OtherTheme != null;
            float across = both ? 2 * w + Gap : w;   // the two pages side by side
            float fit = Math.Min(1, Math.Min((rect.Width - 2 * Gap) / across, (rect.Height - 2 * Gap) / h));
            Scale = Zoom > 0 ? Zoom : Math.Max(0.1f, fit);
            float pw = w * Scale, ph = h * Scale;
            float left = rect.Left + Math.Max(Gap, (rect.Width - (both ? 2 * pw + Gap * Scale : pw)) / 2), top = rect.Top + Math.Max(Gap, (rect.Height - ph) / 2);
            page = Room((float)Math.Round(left), (float)Math.Round(top), pw, ph);
            otherPage = both ? new PixelRect(page.Right + Gap * Scale, page.Right + Gap * Scale + pw, page.Bottom, page.Top) : default(PixelRect);
            place(layer, rect);
            if (edited != null)
            {
                PixelRect r = RectOf(edited);
                float ew = Math.Max(r.Width, 90), eh = Math.Max(r.Height, 26), cy = (r.Top + r.Bottom) / 2;
                place(editor, new PixelRect(r.Left, r.Left + ew, Math.Max(cy + eh / 2, r.Top + 26), Math.Min(cy - eh / 2, r.Top)));
            }
            else place(editor, new PixelRect(rect.Left, rect.Left, rect.Top, rect.Top));
            // the picture is drawn again at the new scale, once this frame is done
            if (session.Doc != null && Math.Abs(session.Scale - Scale) > 0.005f) wantedScale = Scale;
        }

        #region Mapping

        private float wantedScale;

        /// <summary>The scale the page should be drawn at, once (0: none); taken by whoever draws it again.</summary>
        public float TakeWantedScale()
        {
            float s = wantedScale;
            wantedScale = 0;
            return s;
        }

        /// <summary>A pixel of the canvas as a pixel of the view.</summary>
        public Pixel ToView(Pixel p)
        {
            return new Pixel((p.X - page.Left) / Scale, (p.Y - page.Top) / Scale);
        }

        /// <summary>A rectangle of the view in the canvas's pixels.</summary>
        public PixelRect ToCanvas(PixelRect r)
        {
            return new PixelRect(page.Left + r.Left * Scale, page.Left + r.Right * Scale, page.Top + r.Bottom * Scale, page.Top + r.Top * Scale);
        }

        /// <summary>The page in the canvas's pixels.</summary>
        public PixelRect Page { get { return page; } }

        // where a node is in the view, if the preview drew it
        private static bool Shown(NodeInfo i) { return i != null && i.Shown; }

        private static PixelRect RectInView(NodeInfo i) { return new PixelRect(i.Left, i.Right, i.Bottom, i.Top); }

        /// <summary>The rectangle of a node in the canvas's pixels (empty if it is not shown).</summary>
        public PixelRect RectOf(DesignNode n)
        {
            NodeInfo i = InfoOf(n);
            return Shown(i) ? ToCanvas(RectInView(i)) : default(PixelRect);
        }

        /// <summary>The deepest control of the view under a pixel of the canvas, or null.</summary>
        public DesignNode NodeAt(Pixel canvas)
        {
            if (session.Doc == null) return null;
            Pixel p = ToView(canvas);
            PixelRect pageRect = Page;
            bool onPage = canvas.X >= pageRect.Left && canvas.X <= pageRect.Right && canvas.Y >= pageRect.Top && canvas.Y <= pageRect.Bottom;
            if (session.Doc.Root == null) return onPage ? session.Doc.View : null;
            DesignNode best = null;
            int bestDepth = -1;
            float bestArea = float.MaxValue;
            foreach (DesignNode n in session.Doc.Root.SelfAndDescendants())
            {
                NodeInfo i = InfoOf(n);
                if (!Shown(i)) continue;
                PixelRect r = RectInView(i);
                if (p.X < r.Left || p.X > r.Right || p.Y < r.Top || p.Y > r.Bottom) continue;
                int depth = 0;
                for (DesignNode up = n.Parent; up != null; up = up.Parent) depth++;
                float area = r.Width * r.Height;
                if (depth > bestDepth || (depth == bestDepth && area < bestArea))
                {
                    best = n;
                    bestDepth = depth;
                    bestArea = area;
                }
            }
            // on the page but in no control (its padding): the view itself
            return best ?? (onPage ? session.Doc.View : null);
        }

        /// <summary>
        /// Where a control dropped at a pixel of the canvas goes: into the deepest panel there that can take it (a cell of a
        /// grid, a place among the children of a stack), else beside the control there, in its panel.
        /// </summary>
        public DropTarget DropAt(Pixel canvas, DesignNode moving = null, string kind = null)
        {
            kind = kind ?? (moving != null ? DesignTypes.KindOf(moving) : "Element");
            DesignNode n = NodeAt(canvas);
            if (n == null) return null;
            DropTarget docked = DockAt(canvas, n, moving, kind);
            if (docked != null)
            {
                // only where the drop would go into the control that fills the rest itself, not into a panel inside it
                DesignNode into = n;
                while (into != null && !DesignTypes.Accepts(into, kind, into.Children.Count(c => c != moving))) into = into.Parent;
                DesignNode fill = docked.Parent.Children.Where(c => c != moving).ElementAtOrDefault(docked.Index);
                if (into == null || into == fill || into == docked.Parent) return docked;
            }
            // not into itself
            if (moving != null) for (DesignNode up = n; up != null; up = up.Parent) if (up == moving) { n = moving.Parent; break; }
            while (n != null && !DesignTypes.Accepts(n, kind, n.Children.Count(c => c != moving))) n = n.Parent;
            if (n == null) return null;
            NodeInfo e = InfoOf(n);
            var target = new DropTarget { Parent = n, Mark = Shown(e) ? ToCanvas(RectInView(e)) : default(PixelRect) };
            Pixel p = ToView(canvas);
            if (e != null && e.WrapOrientation >= 0 && Shown(e))
            {
                List<DesignNode> kids = n.Children.Where(c => c != moving).ToList();
                int index = WrapIndex(e, kids, p, out target.Mark);
                target.Index = moving != null && moving.Parent == n ? IndexWith(n, kids, index, moving) : index;
            }
            else if (e != null && e.StackOrientation >= 0 && Shown(e))
            {
                bool across = e.StackOrientation == 1;
                List<DesignNode> kids = n.Children.Where(c => c != moving).ToList();
                int index = kids.Count;
                for (int i = 0; i < kids.Count; i++)
                {
                    NodeInfo k = InfoOf(kids[i]);
                    if (!Shown(k)) continue;
                    float mid = across ? (k.Left + k.Right) / 2 : (k.Top + k.Bottom) / 2;
                    if ((across ? p.X : p.Y) < mid) { index = i; break; }
                }
                target.Index = moving != null && moving.Parent == n ? IndexWith(n, kids, index, moving) : index;
                // a line where it goes
                PixelRect r = RectInView(e);
                // a tab holds groups drawn under its title: the line goes along them
                foreach (DesignNode k in kids)
                {
                    NodeInfo ki = InfoOf(k);
                    if (!Shown(ki)) continue;
                    r = new PixelRect(Math.Min(r.Left, ki.Left), Math.Max(r.Right, ki.Right), Math.Max(r.Bottom, ki.Bottom), Math.Min(r.Top, ki.Top));
                }
                float at;
                if (kids.Count == 0) at = across ? r.Left + 2 : r.Top + 2;
                else if (index < kids.Count && Shown(InfoOf(kids[index]))) at = across ? InfoOf(kids[index]).Left - 1 : InfoOf(kids[index]).Top - 1;
                else { NodeInfo last = InfoOf(kids[kids.Count - 1]); at = !Shown(last) ? (across ? r.Left : r.Top) : across ? last.Right + 1 : last.Bottom + 1; }
                target.Mark = ToCanvas(across ? new PixelRect(at - 1.5f, at + 1.5f, r.Bottom, r.Top) : new PixelRect(r.Left, r.Right, at + 1.5f, at - 1.5f));
            }
            else if (e != null && Shown(e) && DesignSession.CanvasName(n) != null)
            {
                // a canvas: where the mouse is, the top left corner of what is dropped
                target.CanvasLeft = Math.Round(Math.Max(0, p.X - e.Left));
                target.CanvasTop = Math.Round(Math.Max(0, p.Y - e.Top));
                PixelRect at = ToCanvas(new PixelRect(p.X, p.X + 40, p.Y + 24, p.Y));
                target.Mark = at;
            }
            else if (e != null && e.GridColumns != null && e.GridRows != null)
            {
                float[] cols = e.GridColumns, rows = e.GridRows;
                target.Column = Cell(cols, p.X);
                target.Row = Cell(rows, p.Y);
                target.Mark = ToCanvas(new PixelRect(cols[target.Column * 2], cols[target.Column * 2 + 1], rows[target.Row * 2 + 1], rows[target.Row * 2]));
            }
            return target;
        }

        // where a drop at p goes among the children of a WrapPanel: in the line under p (the last below them), before the first
        // child whose middle is past p, else at the end of that line, where it wraps; the mark is a line at that place
        private int WrapIndex(NodeInfo panel, List<DesignNode> kids, Pixel p, out PixelRect mark)
        {
            bool across = panel.WrapOrientation == 1;
            PixelRect room = RectInView(panel);
            // the lines: children shown in order, a new line where one starts before the one before it
            var lines = new List<List<int>>();
            NodeInfo before = null;
            for (int i = 0; i < kids.Count; i++)
            {
                NodeInfo k = InfoOf(kids[i]);
                if (!Shown(k)) continue;
                if (before == null || (across ? k.Left < before.Left : k.Top < before.Top)) lines.Add(new List<int>());
                lines[lines.Count - 1].Add(i);
                before = k;
            }
            if (lines.Count == 0)
            {
                float at = across ? room.Left + 2 : room.Top + 2;
                mark = ToCanvas(across ? new PixelRect(at - 1.5f, at + 1.5f, room.Bottom, room.Top) : new PixelRect(room.Left, room.Right, at + 1.5f, at - 1.5f));
                return kids.Count;
            }
            float q = across ? p.Y : p.X, u = across ? p.X : p.Y;
            for (int l = 0; l < lines.Count; l++)
            {
                List<int> line = lines[l];
                float start = line.Min(i => across ? InfoOf(kids[i]).Top : InfoOf(kids[i]).Left);
                float end = line.Max(i => across ? InfoOf(kids[i]).Bottom : InfoOf(kids[i]).Right);
                float next = l + 1 < lines.Count ? lines[l + 1].Min(i => across ? InfoOf(kids[i]).Top : InfoOf(kids[i]).Left) : float.MaxValue;
                if (q >= (end + next) / 2 && l + 1 < lines.Count) continue;
                foreach (int i in line)
                {
                    NodeInfo k = InfoOf(kids[i]);
                    float middle = across ? (k.Left + k.Right) / 2 : (k.Top + k.Bottom) / 2;
                    if (u < middle)
                    {
                        float edge = (across ? k.Left : k.Top) - 1;
                        mark = ToCanvas(across ? new PixelRect(edge - 1.5f, edge + 1.5f, end, start) : new PixelRect(start, end, edge + 1.5f, edge - 1.5f));
                        return i;
                    }
                }
                NodeInfo last = InfoOf(kids[line[line.Count - 1]]);
                float after = (across ? last.Right : last.Bottom) + 1;
                mark = ToCanvas(across ? new PixelRect(after - 1.5f, after + 1.5f, end, start) : new PixelRect(start, end, after + 1.5f, after - 1.5f));
                return line[line.Count - 1] + 1;
            }
            mark = default(PixelRect);
            return kids.Count;
        }

        // pixels of the canvas along the edges of the control that fills a DockPanel where a drop docks into the panel
        private const float DockEdge = 10;

        // near an edge of the control that fills the rest of a DockPanel (its last child), or anywhere in a DockPanel that
        // takes the drop itself: into the DockPanel, docked to the nearest edge, before that last child, so it does not fill
        private DropTarget DockAt(Pixel canvas, DesignNode under, DesignNode moving, string kind)
        {
            if (kind != "Element") return null;
            for (DesignNode n = under; n != null; n = n.Parent)
            {
                DesignNode panel = n.Parent;
                if (panel == null || !IsDockPanel(panel) || panel.Children.Count == 0) continue;
                DesignNode fill = panel.Children[panel.Children.Count - 1];
                if (fill != n || fill == moving) return null;
                NodeInfo fi = InfoOf(fill);
                if (!Shown(fi)) return null;
                PixelRect r = ToCanvas(RectInView(fi));
                float top = canvas.Y - r.Top, bottom = r.Bottom - canvas.Y, left = canvas.X - r.Left, right = r.Right - canvas.X;
                float near = Math.Min(Math.Min(top, bottom), Math.Min(left, right));
                if (near > DockEdge || near < 0) return null;
                if (!DesignTypes.Accepts(panel, kind, panel.Children.Count(c => c != moving))) return null;
                string side = near == top ? "Top" : near == bottom ? "Bottom" : near == left ? "Left" : "Right";
                var kids = panel.Children.Where(c => c != moving).ToList();
                int index = kids.IndexOf(fill);
                var t = new DropTarget { Parent = panel, Dock = side, Index = moving != null && moving.Parent == panel ? IndexWith(panel, kids, index, moving) : index };
                t.Mark = side == "Top" ? new PixelRect(r.Left, r.Right, r.Top + 3, r.Top - 1) : side == "Bottom" ? new PixelRect(r.Left, r.Right, r.Bottom + 1, r.Bottom - 3)
                    : side == "Left" ? new PixelRect(r.Left - 1, r.Left + 3, r.Bottom, r.Top) : new PixelRect(r.Right - 3, r.Right + 1, r.Bottom, r.Top);
                return t;
            }
            return null;
        }

        private static bool IsDockPanel(DesignNode n)
        {
            return n.Type == typeof(DockPanel) || n.TypeName == "DockPanel" || (n.TypeName ?? "").EndsWith(".DockPanel", StringComparison.Ordinal);
        }

        // the index among all children for an index among those without the one moving
        private static int IndexWith(DesignNode parent, List<DesignNode> without, int index, DesignNode moving)
        {
            if (index >= without.Count) return parent.Children.Count;
            return parent.Children.IndexOf(without[index]);
        }

        // the start and end of each row or column: [start0, end0, start1, end1...]
        private static float[] Bounds(float start, float size, float[] actual, float spacing)
        {
            if (actual.Length == 0 || actual.Sum() <= 0) return new[] { start, start + size };
            var b = new float[actual.Length * 2];
            float at = start;
            for (int i = 0; i < actual.Length; i++)
            {
                b[2 * i] = at;
                b[2 * i + 1] = at + actual[i];
                at += actual[i] + spacing;
            }
            return b;
        }

        /// <summary>A handle of a rectangle, clockwise from the top left: 0 top left, 1 top, 2 top right, 3 right, 4 bottom right, 5 bottom, 6 bottom left, 7 left.</summary>
        public static Pixel HandlePoint(PixelRect r, int handle)
        {
            float l = r.Left - 1, t = r.Top - 1, rt = r.Right + 1, b = r.Bottom + 1, mx = (l + rt) / 2, my = (t + b) / 2;
            switch (handle)
            {
                case 0: return new Pixel(l, t);
                case 1: return new Pixel(mx, t);
                case 2: return new Pixel(rt, t);
                case 3: return new Pixel(rt, my);
                case 4: return new Pixel(rt, b);
                case 5: return new Pixel(mx, b);
                case 6: return new Pixel(l, b);
                default: return new Pixel(l, my);
            }
        }

        /// <summary>True when the handles of a node resize it: a control of the view (not its root), or the page itself.</summary>
        public bool CanResize(DesignNode n)
        {
            return n != null && session.Doc != null && n != session.Doc.Root && !session.IsLocked(n) && (n == session.Doc.View ? session.PreviewSize == null : RectOf(n).Width > 0);
        }

        /// <summary>Why a control <paramref name="what"/> cannot be put at <paramref name="p"/>: the control there, and what holds one.</summary>
        internal string WhyNot(string what, Pixel p)
        {
            DesignNode under = NodeAt(p);
            if (under == null) return "A " + what + " cannot go there: click inside the view";
            string type = under.Type != null ? under.Type.Name : (under.TypeName ?? "").Split('.').Last();
            return "A " + what + " cannot go into " + under.Field + " (a " + type + " holds no " + what + "): click a panel, or the edge of one";
        }

        /// <summary>
        /// The small arrow beside the control selected (at its top right, as in Visual Studio) that opens its tasks; empty
        /// when there is none (no control selected, several, the view itself, not drawn).
        /// </summary>
        public PixelRect TaskArrowRect()
        {
            DesignNode n = session.Selected;
            if (n == null || session.Doc == null || n == session.Doc.View || session.Selection.Count > 1) return default(PixelRect);
            PixelRect r = RectOf(n);
            if (r.Width <= 0) return default(PixelRect);
            float left = r.Right + 3 + 15 <= page.Right + 20 ? r.Right + 3 : r.Right - 17;
            return new PixelRect(left, left + 15, r.Top + 15, r.Top);
        }

        // the grid whose ruler is shown: the grid selected, or the grid the control selected is in
        private DesignNode RulerGrid()
        {
            DesignNode n = session.Selected;
            if (n == null || session.Selection.Count > 1 || session.Doc == null || n == session.Doc.View) return null;
            foreach (DesignNode g in new[] { n, n.Parent })
            {
                NodeInfo i = g != null ? g.Info : null;
                if (i != null && i.Shown && i.GridRows != null && i.GridColumns != null && i.GridRowLengths != null && i.GridColumnLengths != null) return g;
            }
            return null;
        }

        /// <summary>
        /// The parts of the ruler of the grid shown (see <see cref="RulerGrid"/>): a box over each column and beside each row
        /// with its length (Auto, *, 120), then a + for one more. Empty when no grid is shown.
        /// </summary>
        public List<GridRulerHit> RulerParts()
        {
            var parts = new List<GridRulerHit>();
            DesignNode g = RulerGrid();
            if (g == null) return parts;
            NodeInfo i = g.Info;
            PixelRect r = ToCanvas(new PixelRect(i.Left, i.Right, i.Bottom, i.Top));
            const float band = 14, gap = 3;
            float top = r.Top - gap - band >= 0 ? r.Top - gap - band : r.Top;
            float left = r.Left - gap - band >= 0 ? r.Left - gap - band : r.Left;
            string[] cols = i.GridColumnLengths.Length > 0 ? i.GridColumnLengths : new[] { "*" };
            string[] rows = i.GridRowLengths.Length > 0 ? i.GridRowLengths : new[] { "*" };
            for (int k = 0; k < cols.Length && k * 2 + 1 < i.GridColumns.Length; k++)
                parts.Add(new GridRulerHit { Grid = g, Row = false, Index = k, Text = cols[k], Size = i.GridColumns[k * 2 + 1] - i.GridColumns[k * 2],
                    Rect = new PixelRect(page.Left + i.GridColumns[k * 2] * Scale, page.Left + i.GridColumns[k * 2 + 1] * Scale, top + band, top) });
            for (int k = 0; k < rows.Length && k * 2 + 1 < i.GridRows.Length; k++)
                parts.Add(new GridRulerHit { Grid = g, Row = true, Index = k, Text = rows[k], Size = i.GridRows[k * 2 + 1] - i.GridRows[k * 2],
                    Rect = new PixelRect(left, left + band, page.Top + i.GridRows[k * 2 + 1] * Scale, page.Top + i.GridRows[k * 2] * Scale) });
            parts.Add(new GridRulerHit { Grid = g, Row = false, Index = -1, Text = "+", Rect = new PixelRect(r.Right + gap, r.Right + gap + band, top + band, top) });
            parts.Add(new GridRulerHit { Grid = g, Row = true, Index = -1, Text = "+", Rect = new PixelRect(left, left + band, r.Bottom + gap + band, r.Bottom + gap) });
            return parts;
        }

        /// <summary>The part of the ruler of the grid under a pixel of the canvas, or null.</summary>
        public GridRulerHit RulerAt(Pixel p)
        {
            return RulerParts().FirstOrDefault(h => p.X >= h.Rect.Left && p.X <= h.Rect.Right && p.Y >= h.Rect.Top && p.Y <= h.Rect.Bottom);
        }

        /// <summary>
        /// The discreet "+" after the last tab of a ribbon, which adds a tab: drawn while the ribbon or a part of it is
        /// selected. Empty when the ribbon draws none.
        /// </summary>
        public PixelRect AddTabRect(DesignNode ribbon)
        {
            if (ribbon == null || ribbon.Info == null || ribbon.Info.Accepts != "RibbonTab") return default(PixelRect);
            PixelRect r = RectOf(ribbon);
            if (r.Width <= 0) return default(PixelRect);
            PixelRect last = default(PixelRect);
            foreach (DesignNode tab in ribbon.Children)
            {
                PixelRect t = RectOf(tab);
                if (t.Width > 0 && t.Top < r.Top + (r.Bottom - r.Top) / 2 && t.Right > last.Right) last = t;
            }
            if (last.Width <= 0) return new PixelRect(r.Left + 4, r.Left + 26, r.Top + 24, r.Top + 2);
            return new PixelRect(last.Right + 4, last.Right + 26, last.Bottom, last.Top);
        }

        // the ribbon selected, or the ribbon of the part selected: the one that shows its "+"
        private IEnumerable<DesignNode> Ribbons()
        {
            for (DesignNode n = session.Selected; n != null; n = n.Parent)
                if (n.Info != null && n.Info.Accepts == "RibbonTab") return new[] { n };
            return new DesignNode[0];
        }

        /// <summary>The ribbon whose "+" tab is under a pixel of the canvas, or null.</summary>
        public DesignNode AddTabAt(Pixel p)
        {
            foreach (DesignNode ribbon in Ribbons())
            {
                PixelRect r = AddTabRect(ribbon);
                if (r.Width > 0 && p.X >= r.Left && p.X <= r.Right && p.Y >= r.Top && p.Y <= r.Bottom) return ribbon;
            }
            return null;
        }

        /// <summary>
        /// The divider of a grid under a pixel of the canvas: of the grid selected, or of the grid the control selected is in.
        /// Null when there is none (a single row or column, or not near a line between two).
        /// </summary>
        public GridDivider DividerAt(Pixel p)
        {
            DesignNode n = session.Selected;
            if (n == null || session.Selection.Count > 1 || session.Doc == null) return null;
            GridDivider column = ColumnLineAt(n, p);
            if (column != null) return column;
            foreach (DesignNode grid in new[] { n, n.Parent })
            {
                NodeInfo i = grid != null ? grid.Info : null;
                if (i == null || !i.Shown || i.GridRows == null || i.GridColumns == null || i.GridRowLengths == null || i.GridColumnLengths == null) continue;
                PixelRect r = ToCanvas(new PixelRect(i.Left, i.Right, i.Bottom, i.Top));
                if (p.X < r.Left - 3 || p.X > r.Right + 3 || p.Y < r.Top - 3 || p.Y > r.Bottom + 3) continue;
                for (int k = 0; k + 1 < i.GridRowLengths.Length && k * 2 + 1 < i.GridRows.Length; k++)
                    if (Math.Abs(page.Top + i.GridRows[k * 2 + 1] * Scale - p.Y) <= 3) return new GridDivider { Grid = grid, Row = true, Index = k, Start = i.GridRows[k * 2] };
                for (int k = 0; k + 1 < i.GridColumnLengths.Length && k * 2 + 1 < i.GridColumns.Length; k++)
                    if (Math.Abs(page.Left + i.GridColumns[k * 2 + 1] * Scale - p.X) <= 3) return new GridDivider { Grid = grid, Row = false, Index = k, Start = i.GridColumns[k * 2] };
            }
            return null;
        }

        // the line at the right of a column's header in the list selected (its columns written as the designer reads them)
        private GridDivider ColumnLineAt(DesignNode n, Pixel p)
        {
            NodeInfo i = n.Info;
            if (i == null || !i.Shown || i.ColumnHeaders == null || !DesignSession.HasColumns(n)) return null;
            if (p.Y < page.Top + i.HeaderTop * Scale - 2 || p.Y > page.Top + i.HeaderBottom * Scale + 2) return null;
            if (!session.ColumnsAreSimple(n) || session.ColumnsOf(n).Count * 2 != i.ColumnHeaders.Length) return null;
            for (int k = 0; k * 2 + 1 < i.ColumnHeaders.Length; k++)
            {
                float right = i.ColumnHeaders[k * 2 + 1];
                if (float.IsNaN(right) || right >= i.Right - 2) continue;   // hidden, or the end of the list
                if (Math.Abs(page.Left + right * Scale - p.X) <= 3) return new GridDivider { Grid = n, Row = false, Index = k, Start = i.ColumnHeaders[k * 2], ListColumn = true };
            }
            return null;
        }

        /// <summary>
        /// Where the line of a column dragged to <paramref name="x"/> (a pixel of the canvas) snaps: to the lines of the
        /// columns of the other lists, of the grids and to the edges of the controls, within a few pixels; the guides drawn
        /// go into <paramref name="guides"/>.
        /// </summary>
        public float SnapColumnLine(GridDivider d, float x, List<SKRect> guides)
        {
            var lines = new List<float>();
            foreach (DesignNode n in session.Doc.Nodes)
            {
                NodeInfo i = n.Info;
                if (i == null || !i.Shown || n == d.Grid) continue;
                lines.Add(page.Left + i.Left * Scale);
                lines.Add(page.Left + i.Right * Scale);
                if (i.ColumnHeaders != null) foreach (float c in i.ColumnHeaders) if (!float.IsNaN(c)) lines.Add(page.Left + c * Scale);
                if (i.GridColumns != null) foreach (float c in i.GridColumns) lines.Add(page.Left + c * Scale);
            }
            float best = float.NaN;
            foreach (float l in lines) if (Math.Abs(l - x) <= 5 && (float.IsNaN(best) || Math.Abs(l - x) < Math.Abs(best - x))) best = l;
            if (float.IsNaN(best)) return x;
            guides.Add(new SKRect(best, page.Top, best, page.Bottom));
            return best;
        }

        /// <summary>The length a divider dragged to <paramref name="p"/> (a pixel of the canvas) gives its row or column, in pixels of the view.</summary>
        public float LengthAt(GridDivider d, Pixel p)
        {
            Pixel v = ToView(p);
            return (float)Math.Max(0, Math.Round((d.Row ? v.Y : v.X) - d.Start));
        }

        /// <summary>The handle of the node selected under a pixel of the canvas (see <see cref="HandlePoint"/>), or -1.</summary>
        public int HandleAt(Pixel p)
        {
            DesignNode n = session.Selected;
            if (!CanResize(n) || session.Selection.Count > 1) return -1;
            PixelRect r = n == session.Doc.View ? Page : RectOf(n);
            for (int i = 0; i < 8; i++)
            {
                if (n == session.Doc.View && i != 3 && i != 4 && i != 5) continue;
                Pixel h = HandlePoint(r, i);
                if (Math.Abs(p.X - h.X) <= 5 && Math.Abs(p.Y - h.Y) <= 5) return i;
            }
            return -1;
        }

        /// <summary>
        /// What a handle dragged from <paramref name="from"/> to <paramref name="to"/> (in the canvas's pixels) changes: the
        /// size in pixels of the view, or in a grid, when an edge goes into another cell, the cell and the span.
        /// </summary>
        public ResizeChange ChangeOf(DesignNode n, int handle, PixelRect from, PixelRect to)
        {
            var c = new ResizeChange();
            // a corner sets only what it changed
            bool across = handle != 1 && handle != 5 && Math.Abs(to.Width - from.Width) >= 2;
            bool down = handle != 3 && handle != 7 && Math.Abs(to.Height - from.Height) >= 2;
            float w = to.Width / Scale, h = to.Height / Scale;
            if (n == session.Doc.View)
            {
                c.Width = across ? (float?)Math.Round(w) : null;
                c.Height = down ? (float?)Math.Round(h) : null;
                c.Text = Math.Round(across ? w : session.Doc.DesignWidth) + " x " + Math.Round(down ? h : session.Doc.DesignHeight);
                return c;
            }
            NodeInfo grid = n.Parent != null ? n.Parent.Info : null;
            var words = new List<string>();
            if (grid != null && grid.GridColumns != null && grid.GridRows != null)
            {
                c.Grid = grid.ChildAttachedOwners.FirstOrDefault(o => o == "Grid" || o.EndsWith(".Grid", StringComparison.Ordinal)) ?? "Grid";
                Pixel a = ToView(new Pixel(to.Left, to.Top)), b = ToView(new Pixel(to.Right, to.Bottom));
                if (across) Span(n, handle == 0 || handle == 6 || handle == 7, grid.GridColumns, grid.GridColumnLengths, a.X, b.X, "Column", c, words);
                if (down) Span(n, handle == 0 || handle == 1 || handle == 2, grid.GridRows, grid.GridRowLengths, a.Y, b.Y, "Row", c, words);
            }
            // in a canvas: the edges it is held by follow the new rectangle; held by both, it stretches and has no size
            string canvasName = DesignSession.CanvasName(n.Parent);
            bool stretchX = false, stretchY = false;
            if (canvasName != null)
            {
                c.Canvas = canvasName;
                CanvasEdges edges = EdgesFor(n, ToViewRect(to), 0, 0, across, down);
                c.CanvasLeft = edges.Left; c.CanvasTop = edges.Top; c.CanvasRight = edges.Right; c.CanvasBottom = edges.Bottom;
                stretchX = n.GetAttached("Left") != null && n.GetAttached("Right") != null && n.Get("Width") == null;
                stretchY = n.GetAttached("Top") != null && n.GetAttached("Bottom") != null && n.Get("Height") == null;
            }
            if (across && !stretchX && c.Column == null && c.ColumnSpan == null) { c.Width = (float)Math.Round(w); words.Insert(0, "width " + c.Width); }
            if (down && !stretchY && c.Row == null && c.RowSpan == null) { c.Height = (float)Math.Round(h); words.Add("height " + c.Height); }
            if (stretchX || stretchY) words.Add("stretched");
            if (c.Width.HasValue && c.Height.HasValue) words = new List<string> { c.Width + " x " + c.Height };
            c.Text = string.Join(", ", words);
            return c;
        }

        // an edge in another cell of the grid: the cell and span of the node change (and its size there is let go). An
        // edge of an Auto row or column has no cell to go into: the row follows the control, which gets the size
        private void Span(DesignNode n, bool start, float[] bounds, string[] lengths, float from, float to, string what, ResizeChange c, List<string> words)
        {
            int first = AttachedInt(n, what, 0), span = Math.Max(1, AttachedInt(n, what + "Span", 1)), last = first + span - 1;
            int count = bounds.Length / 2;
            Func<int, bool> auto = i => lengths != null && i >= 0 && i < lengths.Length && string.Equals(lengths[i], "Auto", StringComparison.OrdinalIgnoreCase);
            if (auto(start ? first : last)) return;
            if (start)
            {
                int at = Math.Min(Cell(bounds, from + 1), last);
                if (at == first) return;
                if (what == "Column") { c.Column = at; c.ColumnSpan = last - at + 1; c.Width = float.NaN; }
                else { c.Row = at; c.RowSpan = last - at + 1; c.Height = float.NaN; }
                words.Add((what == "Column" ? "columns " : "rows ") + at + " to " + last);
            }
            else
            {
                int end = Math.Max(Cell(bounds, to - 1), first);
                if (end == last || end >= count) return;
                if (what == "Column") { c.ColumnSpan = end - first + 1; c.Width = float.NaN; }
                else { c.RowSpan = end - first + 1; c.Height = float.NaN; }
                words.Add((what == "Column" ? "columns " : "rows ") + first + " to " + end);
            }
        }

        private static int AttachedInt(DesignNode n, string name, int none)
        {
            int v;
            string code = n.GetAttached(name);
            return code != null && int.TryParse(code, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out v) ? v : none;
        }

        /// <summary>A rectangle of the canvas's pixels in pixels of the view.</summary>
        public PixelRect ToViewRect(PixelRect r)
        {
            Pixel a = ToView(new Pixel(r.Left, r.Top)), b = ToView(new Pixel(r.Right, r.Bottom));
            return new PixelRect(a.X, b.X, b.Y, a.Y);
        }

        /// <summary>
        /// The distances to the edges of its canvas a control gets when its rectangle in the view (<paramref name="rect"/>)
        /// moves by <paramref name="dx"/>, <paramref name="dy"/> (and, when <paramref name="sized"/>, is the new one): every
        /// edge it is held by follows it; held by none in a direction, the left or the top. Null for an edge not changed.
        /// </summary>
        public CanvasEdges EdgesFor(DesignNode node, PixelRect rect, float dx, float dy, bool sizedX, bool sizedY)
        {
            var c = new CanvasEdges();
            NodeInfo panel = InfoOf(node.Parent);
            if (panel == null) return c;
            float left = rect.Left + dx - panel.Left, top = rect.Top + dy - panel.Top;
            float right = panel.Right - (rect.Right + dx), bottom = panel.Bottom - (rect.Bottom + dy);
            bool hasL = node.GetAttached("Left") != null, hasR = node.GetAttached("Right") != null;
            bool hasT = node.GetAttached("Top") != null, hasB = node.GetAttached("Bottom") != null;
            if (dx != 0 || sizedX)
            {
                if (hasL || !hasR) c.Left = Math.Round(left);
                if (hasR) c.Right = Math.Round(right);
            }
            if (dy != 0 || sizedY)
            {
                if (hasT || !hasB) c.Top = Math.Round(top);
                if (hasB) c.Bottom = Math.Round(bottom);
            }
            return c;
        }

        /// <summary>Puts an entry of the toolbox where a drop goes: a control made there, or a group of controls saved, pasted there.</summary>
        public void Place(ToolboxEntry entry, DropTarget where, Pixel? at = null)
        {
            if (entry.Snippet != null) { session.Paste(entry.Snippet, where.Parent, where.Index); return; }
            // made for an axes: the one it was dropped on (or beside), else the one selected
            string arguments = entry.LinkedTo != null ? session.LinkArguments(entry, (at.HasValue ? NodeAt(at.Value) : null) ?? session.Selected) : null;
            session.Insert(entry, where.Parent, where.Index, where.Row, where.Column, where.CanvasLeft, where.CanvasTop, null, where.Dock, arguments);
        }

        // a message for the status bar
        internal void Report(string message) { if (Problem != null) Problem(this, message); }

        // a change asked by the mouse: an error goes to Problem, not up through the figure
        private void Run(Action change)
        {
            try { change(); }
            catch (Exception e) { if (Problem != null) Problem(this, LiveTree.Message(e)); }
        }

        private static int Cell(float[] bounds, float v)
        {
            int n = bounds.Length / 2;
            for (int i = 0; i < n; i++) if (v < bounds[2 * i + 1] + (i + 1 < n ? (bounds[2 * i + 2] - bounds[2 * i + 1]) / 2 : 1e9f)) return i;
            return n - 1;
        }

        #endregion

        /// <inheritdoc/>
        public override void Render(SKCanvas canvas, PixelRect rect, SkiaRenderOptions options)
        {
            base.Render(canvas, rect, options);
            // the page's shadow, and the page the preview drew (scaled until it is drawn again at this scale)
            using (var shadow = new SKPaint { Color = new SKColor(0, 0, 0, 40), MaskFilter = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, 6), IsAntialias = true })
                canvas.DrawRect(new SKRect(page.Left, page.Top + 2, page.Right, page.Bottom + 3), shadow);
            if (otherPicture != null && otherPage.Width > 0)
            {
                // the page in the other theme: to be seen, not edited
                var o = new SKRect(otherPage.Left, otherPage.Top, otherPage.Right, otherPage.Bottom);
                using (var shadow = new SKPaint { Color = new SKColor(0, 0, 0, 40), MaskFilter = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, 6), IsAntialias = true })
                    canvas.DrawRect(new SKRect(o.Left, o.Top + 2, o.Right, o.Bottom + 3), shadow);
                using (var paint = new SKPaint { FilterQuality = SKFilterQuality.Medium }) canvas.DrawImage(otherPicture, o, paint);
                using (var font = new SKPaint { TextSize = 11, IsAntialias = true, Color = new SKColor(150, 150, 150) })
                {
                    canvas.DrawText(session.DarkPage ? "Light" : "Dark", o.Left, o.Top - 6, font);
                    canvas.DrawText(session.DarkPage ? "Dark" : "Light", page.Left, page.Top - 6, font);
                }
            }
            var dest = new SKRect(page.Left, page.Top, page.Right, page.Bottom);
            if (picture != null)
                using (var paint = new SKPaint { FilterQuality = Math.Abs(pictureOf.Scale - Scale) < 0.005f ? SKFilterQuality.None : SKFilterQuality.Medium })
                    canvas.DrawImage(picture, dest, paint);
            else
                using (var white = new SKPaint { Color = SKColors.White })
                    canvas.DrawRect(dest, white);
        }

        /// <summary>The layer over the page: it draws the selection and takes the mouse.</summary>
        private sealed class Layer : Control, ISkiaRenderable
        {
            private readonly DesignCanvas owner;
            private DesignNode hover, pressedNode;
            private Pixel pressedAt;
            private bool dragging;
            private DropTarget drop;
            // a resize by a handle: which, the node, its rectangle when pressed, where the mouse is
            private int resizing = -1;
            private DesignNode resized;
            private PixelRect resizeFrom;
            private Pixel resizeTo;
            // a control of a canvas moved in it: the node, where the mouse is
            private DesignNode placing;
            private Pixel placeTo;
            private bool pressedWithShift, leftDown;
            // the guides of alignment while a control is moved in a canvas or sized: lines where an edge or the middle meets
            // another's (Alt held: none), and the offset of the move once snapped to them
            private readonly List<SKRect> guides = new List<SKRect>();
            private bool noSnap;
            private float placeDX, placeDY;
            // a divider of a grid dragged: which, where the mouse is
            private GridDivider divider;
            private Pixel dividerTo;

            public Layer(DesignCanvas owner)
            {
                this.owner = owner;
                PointerPressed += OnPressed;
                PointerMoved += OnMoved;
                PointerReleased += (s, e) =>
                {
                    e.Handled = true;
                    // a click with no drag on one of several selected: it alone
                    if (pressedNode != null && !dragging && Session.Selection.Count > 1 && Session.Selection.Contains(pressedNode)) Session.Selected = pressedNode;
                    pressedNode = null;
                    leftDown = false;
                    if (resizing >= 0) FinishResize();
                    if (placing != null) FinishPlacing();
                    if (divider != null) FinishDivider();
                };
                AddHandler(DragDrop.DragOverEvent, OnDragOver);
                AddHandler(DragDrop.DropEvent, OnDrop);
                AddHandler(DragDrop.DragLeaveEvent, (s, e) => { drop = null; Invalidate(); });
            }

            protected override int DefaultZIndex { get { return 10; } }

            private DesignSession Session { get { return owner.session; } }

            private void OnPressed(object sender, PointerPressedEventArgs e)
            {
                e.Handled = true;   // the controls of the view are not clicked
                Pixel p = e.GetPosition(null);
                // a right click: the control selected (or the several, when it is one of them) and its menu
                if (e.GetCurrentPoint(this).Properties.IsRightButtonPressed)
                {
                    DesignNode at = owner.NodeAt(p);
                    if (at == null) return;
                    if (!Session.Selection.Contains(at)) Session.Selected = at;
                    Invalidate();
                    if (owner.MenuRequested != null) owner.MenuRequested(owner, new NodeMenuEventArgs(at, p));
                    return;
                }
                PixelRect arrow = owner.TaskArrowRect();
                if (arrow.Width > 0 && p.X >= arrow.Left && p.X <= arrow.Right && p.Y >= arrow.Top && p.Y <= arrow.Bottom)
                {
                    if (owner.TasksRequested != null) owner.TasksRequested(owner, new NodeMenuEventArgs(Session.Selected, new Pixel(arrow.Left, arrow.Bottom + 2)));
                    return;
                }
                // the order of Tab: a click gives the control the next turn
                if (owner.ShowsTabOrder)
                {
                    DesignNode at = owner.NodeAt(p);
                    while (at != null && !(at.Info != null && at.Info.TabStop)) at = at.Parent;
                    if (at == null) return;
                    int turn = owner.NextTabIndex++;
                    owner.TurnsGiven.Add(at.Field);
                    owner.Run(() => Session.SetValue(at, "TabIndex", turn));
                    return;
                }
                // a tool of the toolbox chosen: the click places it (Ctrl: and keeps it chosen)
                ToolboxEntry tool = owner.ArmedTool;
                if (tool != null)
                {
                    DropTarget where = owner.DropAt(p, null, tool.Kind);
                    if (where == null) { owner.Report(owner.WhyNot(tool.Name, p)); return; }
                    drop = null;
                    owner.Run(() => owner.Place(tool, where, p));
                    if ((e.KeyModifiers & AtlasPlot.Interactivity.KeyModifiers.Control) == 0) owner.ArmedTool = null;
                    return;
                }
                GridRulerHit ruler = owner.RulerAt(p);
                if (ruler != null)
                {
                    ruler.At = new Pixel(ruler.Rect.Left, ruler.Rect.Bottom + 2);
                    if (owner.RulerClicked != null) owner.RulerClicked(owner, ruler);
                    return;
                }
                DesignNode ribbonOfPlus = owner.AddTabAt(p);
                if (ribbonOfPlus != null)
                {
                    owner.Run(() => Session.Insert(typeof(RibbonTab), ribbonOfPlus));
                    return;
                }
                int handle = owner.HandleAt(p);
                if (handle >= 0)
                {
                    DesignNode node = Session.Selected;
                    // a double click on a handle: back to the size of its content
                    if (e.ClickCount == 2 && node != Session.Doc.View)
                    {
                        bool across = handle != 1 && handle != 5, down = handle != 3 && handle != 7;
                        owner.Run(() => Session.Resize(node, across ? float.NaN : (float?)null, down ? float.NaN : (float?)null));
                        return;
                    }
                    resizing = handle;
                    resized = node;
                    resizeFrom = node == Session.Doc.View ? owner.Page : owner.RectOf(node);
                    resizeTo = p;
                    Invalidate();
                    return;
                }
                GridDivider line = owner.DividerAt(p);
                if (line != null)
                {
                    divider = line;
                    dividerTo = p;
                    Invalidate();
                    return;
                }
                DesignNode n = owner.NodeAt(p);
                pressedNode = n;
                pressedAt = p;
                pressedWithShift = (e.KeyModifiers & AtlasPlot.Interactivity.KeyModifiers.Shift) != 0;
                leftDown = true;
                if (n == null) return;
                // Ctrl or Shift: one more control selected, or one less
                if ((e.KeyModifiers & (AtlasPlot.Interactivity.KeyModifiers.Control | AtlasPlot.Interactivity.KeyModifiers.Shift)) != 0) { Session.ToggleSelected(n); pressedNode = null; Invalidate(); return; }
                // a click on one of several selected keeps them (a drag moves them all)
                if (!Session.Selection.Contains(n) || Session.Selection.Count == 1) Session.Selected = n;
                Invalidate();
                if (e.ClickCount == 2 && owner.NodeActivated != null) owner.NodeActivated(owner, new DesignNodeEventArgs(n));
            }

            private bool overTag;   // the pointer is on the small arrow of the tasks: it takes the accent

            private async void OnMoved(object sender, PointerEventArgs e)
            {
                e.Handled = true;
                Pixel p = e.GetPosition(null);
                PixelRect tagNow = owner.TaskArrowRect();
                bool onTag = tagNow.Width > 0 && p.X >= tagNow.Left && p.X <= tagNow.Right && p.Y >= tagNow.Top && p.Y <= tagNow.Bottom;
                if (onTag != overTag) { overTag = onTag; Invalidate(); }
                if (resizing >= 0)
                {
                    resizeTo = p;
                    noSnap = !owner.Snaps || (e.KeyModifiers & AtlasPlot.Interactivity.KeyModifiers.Alt) != 0;
                    Invalidate();
                    return;
                }
                if (placing != null)
                {
                    placeTo = p;
                    noSnap = !owner.Snaps || (e.KeyModifiers & AtlasPlot.Interactivity.KeyModifiers.Alt) != 0;
                    PixelRect r0 = owner.RectOf(placing);
                    float mx = p.X - pressedAt.X, my = p.Y - pressedAt.Y;
                    var moved = new PixelRect(r0.Left + mx, r0.Right + mx, r0.Bottom + my, r0.Top + my);
                    float sx, sy;
                    SnapMove(placing, moved, out sx, out sy);
                    placeDX = mx + sx;
                    placeDY = my + sy;
                    Invalidate();
                    return;
                }
                if (divider != null)
                {
                    dividerTo = p;
                    guides.Clear();
                    if (divider.ListColumn && owner.Snaps && (e.KeyModifiers & AtlasPlot.Interactivity.KeyModifiers.Alt) == 0)
                        dividerTo = new Pixel(owner.SnapColumnLine(divider, p.X, guides), p.Y);
                    Invalidate();
                    return;
                }
                if (owner.ArmedTool != null && !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
                {
                    // where the tool chosen would go, marked as a drop is
                    drop = owner.DropAt(p, null, owner.ArmedTool.Kind);
                    owner.SetPointerInfo(drop != null ? "A " + owner.ArmedTool.Name + " " + owner.Describe(drop) : "A " + owner.ArmedTool.Name + " cannot go here");
                    if (Figure != null) Figure.Input.Cursor = drop != null ? AtlasPlot.Interactivity.FigureCursor.Cross : AtlasPlot.Interactivity.FigureCursor.No;
                    Invalidate();
                    return;
                }
                if (!leftDown && !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
                {
                    int handle = owner.HandleAt(p);
                    GridDivider line = handle < 0 ? owner.DividerAt(p) : null;
                    if (Figure != null)
                        Figure.Input.Cursor = handle >= 0 ? HandleCursors[handle]
                            : line != null ? (line.Row ? AtlasPlot.Interactivity.FigureCursor.SizeNS : AtlasPlot.Interactivity.FigureCursor.SizeWE)
                            : AtlasPlot.Interactivity.FigureCursor.Default;
                    DesignNode h = owner.NodeAt(p);
                    if (h != hover) { hover = h; Invalidate(); }
                    owner.SetPointerInfo(owner.Describe(h));
                    return;
                }
                // a drag of a control of the view, past a few pixels, not of the root
                if (dragging || pressedNode == null || pressedNode == Session.Doc.Root || pressedNode == Session.Doc.View) return;
                if (Session.IsLocked(pressedNode)) { owner.SetPointerInfo(pressedNode.Field + " is locked: unlock it to move it"); return; }
                if (Math.Abs(p.X - pressedAt.X) + Math.Abs(p.Y - pressedAt.Y) < 6) return;
                // in a canvas the control moves where it is let go (with Shift: into another panel, as anywhere)
                if (!pressedWithShift && DesignSession.CanvasName(pressedNode.Parent) != null && Session.Selection.Count <= 1)
                {
                    placing = pressedNode;
                    placeTo = p;
                    placeDX = p.X - pressedAt.X;
                    placeDY = p.Y - pressedAt.Y;
                    Invalidate();
                    return;
                }
                dragging = true;
                var data = new DataObject();
                data.Set(NodeFormat, pressedNode);
                data.Set(DataFormats.Text, pressedNode.Field);
                try { await DragDrop.DoDragDrop(e, data, DragDropEffects.Move); }
                finally
                {
                    dragging = false;
                    leftDown = false;
                    pressedNode = null;
                    drop = null;
                    Invalidate();
                }
            }

            // the cursors of the handles, clockwise from the top left
            private static readonly AtlasPlot.Interactivity.FigureCursor[] HandleCursors =
            {
                AtlasPlot.Interactivity.FigureCursor.SizeNWSE, AtlasPlot.Interactivity.FigureCursor.SizeNS, AtlasPlot.Interactivity.FigureCursor.SizeNESW, AtlasPlot.Interactivity.FigureCursor.SizeWE,
                AtlasPlot.Interactivity.FigureCursor.SizeNWSE, AtlasPlot.Interactivity.FigureCursor.SizeNS, AtlasPlot.Interactivity.FigureCursor.SizeNESW, AtlasPlot.Interactivity.FigureCursor.SizeWE,
            };

            // the rectangle the handle makes, in the canvas's pixels
            private PixelRect ResizedRect()
            {
                float dx = resizeTo.X - resizeFrom.Left, dy = resizeTo.Y - resizeFrom.Top;
                PixelRect r = resizeFrom;
                float left = r.Left, right = r.Right, top = r.Top, bottom = r.Bottom;
                bool w = resizing == 0 || resizing == 6 || resizing == 7, e = resizing == 2 || resizing == 3 || resizing == 4;
                bool n = resizing == 0 || resizing == 1 || resizing == 2, s = resizing == 4 || resizing == 5 || resizing == 6;
                // the page grows only to the right and down
                if (resized == Session.Doc.View) { w = false; n = false; }
                if (w) left = Math.Min(resizeTo.X, right - 4);
                if (e) right = Math.Max(resizeTo.X, left + 4);
                if (n) top = Math.Min(resizeTo.Y, bottom - 4);
                if (s) bottom = Math.Max(resizeTo.Y, top + 4);
                // the edges moved meet those of the others: they snap, and a guide shows it
                guides.Clear();
                if (resized != Session.Doc.View && !noSnap)
                {
                    List<PixelRect> others = Others(resized);
                    float d;
                    if (w && Near(left, others.SelectMany(o => new[] { o.Left, o.Right }), out d)) { left += d; Guide(true, left, top, bottom, others); }
                    if (e && Near(right, others.SelectMany(o => new[] { o.Left, o.Right }), out d)) { right += d; Guide(true, right, top, bottom, others); }
                    if (n && Near(top, others.SelectMany(o => new[] { o.Top, o.Bottom }), out d)) { top += d; Guide(false, top, left, right, others); }
                    if (s && Near(bottom, others.SelectMany(o => new[] { o.Top, o.Bottom }), out d)) { bottom += d; Guide(false, bottom, left, right, others); }
                }
                return new PixelRect(left, right, bottom, top);
            }

            // the rectangles a control lines up with: the others of its panel, and the panel itself
            private List<PixelRect> Others(DesignNode node)
            {
                var list = new List<PixelRect>();
                if (node == null || node.Parent == null) return list;
                foreach (DesignNode sibling in node.Parent.Children)
                {
                    if (sibling == node) continue;
                    PixelRect r = owner.RectOf(sibling);
                    if (r.Width > 0) list.Add(r);
                }
                PixelRect panel = owner.RectOf(node.Parent);
                if (panel.Width > 0) list.Add(panel);
                return list;
            }

            // the nearest of the values within 5 pixels: how far to move to meet it
            private static bool Near(float at, IEnumerable<float> values, out float by)
            {
                by = 0;
                float best = 5.01f;
                foreach (float v in values)
                    if (Math.Abs(v - at) < best) { best = Math.Abs(v - at); by = v - at; }
                return best <= 5;
            }

            // a guide along x = at (vertical) or y = at, from the moved rectangle over the ones it meets
            private void Guide(bool vertical, float at, float from, float to, List<PixelRect> others)
            {
                foreach (PixelRect o in others)
                {
                    bool meets = vertical ? Math.Abs(o.Left - at) < 0.6f || Math.Abs(o.Right - at) < 0.6f || Math.Abs((o.Left + o.Right) / 2 - at) < 0.6f
                                          : Math.Abs(o.Top - at) < 0.6f || Math.Abs(o.Bottom - at) < 0.6f || Math.Abs((o.Top + o.Bottom) / 2 - at) < 0.6f;
                    if (!meets) continue;
                    from = Math.Min(from, vertical ? o.Top : o.Left);
                    to = Math.Max(to, vertical ? o.Bottom : o.Right);
                }
                guides.Add(vertical ? new SKRect(at, from, at, to) : new SKRect(from, at, to, at));
            }

            // a control moved in its canvas: its edges and middle meet the others', the offset that makes them meet
            private void SnapMove(DesignNode node, PixelRect moved, out float sx, out float sy)
            {
                sx = 0; sy = 0;
                guides.Clear();
                if (noSnap) return;
                List<PixelRect> others = Others(node);
                float bestX = 5.01f, bestY = 5.01f;
                float[] xs = { moved.Left, (moved.Left + moved.Right) / 2, moved.Right }, ys = { moved.Top, (moved.Top + moved.Bottom) / 2, moved.Bottom };
                foreach (PixelRect o in others)
                {
                    foreach (float x in xs)
                        foreach (float v in new[] { o.Left, (o.Left + o.Right) / 2, o.Right })
                            if (Math.Abs(v - x) < bestX) { bestX = Math.Abs(v - x); sx = v - x; }
                    foreach (float y in ys)
                        foreach (float v in new[] { o.Top, (o.Top + o.Bottom) / 2, o.Bottom })
                            if (Math.Abs(v - y) < bestY) { bestY = Math.Abs(v - y); sy = v - y; }
                }
                if (bestX > 5) sx = 0;
                if (bestY > 5) sy = 0;
                var r = new PixelRect(moved.Left + sx, moved.Right + sx, moved.Bottom + sy, moved.Top + sy);
                if (bestX <= 5)
                    foreach (float x in new[] { r.Left, (r.Left + r.Right) / 2, r.Right })
                        if (others.Any(o => Math.Abs(o.Left - x) < 0.6f || Math.Abs(o.Right - x) < 0.6f || Math.Abs((o.Left + o.Right) / 2 - x) < 0.6f)) Guide(true, x, r.Top, r.Bottom, others);
                if (bestY <= 5)
                    foreach (float y in new[] { r.Top, (r.Top + r.Bottom) / 2, r.Bottom })
                        if (others.Any(o => Math.Abs(o.Top - y) < 0.6f || Math.Abs(o.Bottom - y) < 0.6f || Math.Abs((o.Top + o.Bottom) / 2 - y) < 0.6f)) Guide(false, y, r.Left, r.Right, others);
            }

            /// <summary>What the resize going on will do, in words ("120 x 32", "columns 1 to 2"), or null.</summary>
            public string ResizeText
            {
                get
                {
                    if (resizing < 0) return null;
                    ResizeChange c = owner.ChangeOf(resized, resizing, resizeFrom, ResizedRect());
                    return c.Text;
                }
            }

            // the control let go in its canvas: every edge it is held by follows it (the left and top when none)
            private void FinishPlacing()
            {
                DesignNode node = placing;
                placing = null;
                Invalidate();
                guides.Clear();
                float dx = placeDX / owner.Scale, dy = placeDY / owner.Scale;
                if (Math.Abs(dx) < 1 && Math.Abs(dy) < 1) return;
                PixelRect from = owner.RectOf(node);
                owner.Run(() =>
                {
                    CanvasEdges c = owner.EdgesFor(node, owner.ToViewRect(from), dx, dy, false, false);
                    Session.PlaceInCanvas(node, c.Left, c.Top, c.Right, c.Bottom);
                });
            }

            // the divider let go: its row or column gets the length up to it
            private void FinishDivider()
            {
                GridDivider d = divider;
                divider = null;
                guides.Clear();
                Invalidate();
                float length = owner.LengthAt(d, dividerTo);
                if (d.ListColumn) owner.Run(() => Session.SetColumnWidth(d.Grid, d.Index, length));
                else owner.Run(() => Session.SetGridLength(d.Grid, d.Row, d.Index, length));
            }

            private void FinishResize()
            {
                int handle = resizing;
                DesignNode node = resized;
                PixelRect to = ResizedRect();
                guides.Clear();
                resizing = -1;
                resized = null;
                Invalidate();
                if (node == null || (Math.Abs(to.Width - resizeFrom.Width) < 2 && Math.Abs(to.Height - resizeFrom.Height) < 2)) return;
                ResizeChange c = owner.ChangeOf(node, handle, resizeFrom, to);
                owner.Run(() =>
                {
                    if (node == Session.Doc.View) Session.SetDesignSize((int)Math.Round(c.Width ?? Session.Doc.DesignWidth), (int)Math.Round(c.Height ?? Session.Doc.DesignHeight));
                    else Session.Resize(node, c.Width, c.Height, c.Column, c.Row, c.ColumnSpan, c.RowSpan, c.Grid, c.CanvasLeft, c.CanvasTop, c.CanvasRight, c.CanvasBottom, c.Canvas);
                });
            }

            private void OnDragOver(object sender, DragEventArgs e)
            {
                Pixel p = e.GetPosition(null);
                var moving = e.Data.Get(NodeFormat) as DesignNode;
                drop = null;
                e.DragEffects = DragDropEffects.None;
                if (moving != null || ToolTypes(e.Data).Count > 0)
                {
                    List<ToolboxEntry> dragged = ToolTypes(e.Data);
                    drop = owner.DropAt(p, moving, moving == null && dragged.Count > 0 ? dragged[0].Kind : null);
                    if (drop != null) e.DragEffects = moving != null ? DragDropEffects.Move : DragDropEffects.Copy;
                    string what = moving != null ? moving.Field : dragged.Count > 0 ? "a " + dragged[0].Name : "it";
                    owner.SetPointerInfo(drop != null ? what + " goes " + owner.Describe(drop) : what + " cannot go here");
                }
                else if (ImageFiles(e.Data).Length > 0)
                {
                    DesignNode n = owner.NodeAt(p);
                    if (n != null && n.Info != null && n.Info.TypeFound)
                    {
                        drop = new DropTarget { Parent = n, Mark = owner.RectOf(n) };
                        e.DragEffects = DragDropEffects.Copy;
                    }
                }
                e.Handled = true;
                Invalidate();
            }

            private void OnDrop(object sender, DragEventArgs e)
            {
                DropTarget target = drop;
                drop = null;
                Invalidate();
                e.Handled = true;
                if (target == null) return;
                try
                {
                    var moving = e.Data.Get(NodeFormat) as DesignNode;
                    if (moving != null)
                    {
                        // the controls selected go together when the one dragged is one of them
                        IList<DesignNode> all = Session.Selection;
                        if (all.Count > 1 && all.Contains(moving)) { Session.Move(all, target.Parent, target.Index); e.DragEffects = DragDropEffects.Move; return; }
                        Session.Move(moving, target.Parent, target.Index, target.Dock);
                        if (target.Row >= 0) SetCell(moving, target);
                        if (!double.IsNaN(target.CanvasLeft)) Session.PlaceInCanvas(moving, target.CanvasLeft, target.CanvasTop, double.NaN, double.NaN);
                        e.DragEffects = DragDropEffects.Move;
                        return;
                    }
                    List<ToolboxEntry> types = ToolTypes(e.Data);
                    if (types.Count > 0)
                    {
                        foreach (ToolboxEntry t in types) owner.Place(t, target, e.GetPosition(null));
                        owner.ArmedTool = null;
                        e.DragEffects = DragDropEffects.Copy;
                        return;
                    }
                    string[] files = ImageFiles(e.Data);
                    if (files.Length > 0 && owner.FilesDropped != null) owner.FilesDropped(owner, new FilesDroppedEventArgs(target.Parent, files));
                }
                catch (Exception ex)
                {
                    if (owner.Problem != null) owner.Problem(owner, LiveTree.Message(ex));
                }
            }

            private void SetCell(DesignNode node, DropTarget target)
            {
                string grid = target.Parent.Info != null ? target.Parent.Info.ChildAttachedOwners.FirstOrDefault(o => o == "Grid" || o.EndsWith(".Grid", StringComparison.Ordinal)) ?? "Grid" : "Grid";
                Session.SetAttached(node, grid, "Row", target.Row.ToString(System.Globalization.CultureInfo.InvariantCulture));
                Session.SetAttached(node, grid, "Column", target.Column.ToString(System.Globalization.CultureInfo.InvariantCulture));
            }

            // images dropped: files of Windows Explorer, or images of the tree of the project
            private static string[] ImageFiles(IDataObject data)
            {
                var items = data.Get(ItemsControl.DraggedItemsFormat) as DraggedItems;
                if (items != null) return items.Items.Select(i => i.Tag as ProjectNode).Where(n => n != null && n.Kind == ProjectNodeKind.Image).Select(n => n.FullPath).ToArray();
                return data.GetFileNames().Where(ProjectInfo.IsImage).ToArray();
            }

            // the types of the toolbox dragged: rows of a list whose tags are types
            private static List<ToolboxEntry> ToolTypes(IDataObject data)
            {
                var items = data.Get(ItemsControl.DraggedItemsFormat) as DraggedItems;
                return items == null ? new List<ToolboxEntry>() : items.Items.Select(i => i.Tag as ToolboxEntry).Where(t => t != null).ToList();
            }

            public void Render(SKCanvas canvas, PixelRect rect, SkiaRenderOptions options)
            {
                var accent = new SKColor(15, 108, 189);
                if (owner.ShowsLayoutLines) LayoutLines(canvas);
                if (hover != null && hover != Session.Selected) Outline(canvas, owner.RectOf(hover), new SKColor(15, 108, 189, 110), 1, false);
                DesignNode sel = Session.Selected;
                IList<DesignNode> selection = Session.Selection;
                foreach (DesignNode other in selection) if (other != sel) Outline(canvas, owner.RectOf(other), accent, 1.5f, false);
                // the handles when one control is selected
                if (sel != null && resizing < 0) Outline(canvas, sel == Session.Doc.View ? owner.Page : owner.RectOf(sel), accent, 2, selection.Count == 1 && owner.CanResize(sel), sel == Session.Doc.View);
                if (placing != null)
                {
                    PixelRect r0 = owner.RectOf(placing);
                    float mx = placeDX, my = placeDY;
                    using (var dash = SKPathEffect.CreateDash(new[] { 4f, 3f }, 0))
                    using (var pen = new SKPaint { Color = accent, Style = SKPaintStyle.Stroke, StrokeWidth = 1.5f, PathEffect = dash, IsAntialias = true })
                        canvas.DrawRect(new SKRect(r0.Left + mx, r0.Top + my, r0.Right + mx, r0.Bottom + my), pen);
                }
                if (resizing >= 0)
                {
                    PixelRect g = ResizedRect();
                    using (var dash = SKPathEffect.CreateDash(new[] { 4f, 3f }, 0))
                    using (var pen = new SKPaint { Color = accent, Style = SKPaintStyle.Stroke, StrokeWidth = 1.5f, PathEffect = dash, IsAntialias = true })
                        canvas.DrawRect(new SKRect(g.Left, g.Top, g.Right, g.Bottom), pen);
                    string text = ResizeText;
                    if (text != null)
                        using (var font = new SKPaint { TextSize = 12, IsAntialias = true, Color = SKColors.White })
                        using (var back = new SKPaint { Color = accent, IsAntialias = true })
                        {
                            float tw = font.MeasureText(text) + 12;
                            var box = SKRect.Create(g.Right - tw, g.Bottom + 6, tw, 20);
                            canvas.DrawRoundRect(box, 4, 4, back);
                            canvas.DrawText(text, box.Left + 6, box.Top + 14, font);
                        }
                }
                // a padlock on the controls locked
                if (Session.Doc != null && Session.Doc.Locked.Count > 0)
                    using (var pen = new SKPaint { Color = new SKColor(128, 128, 128, 220), Style = SKPaintStyle.Stroke, StrokeWidth = 1.4f, IsAntialias = true })
                    using (var body = new SKPaint { Color = new SKColor(128, 128, 128, 220), IsAntialias = true })
                        foreach (DesignNode n in Session.Doc.Nodes)
                        {
                            if (!Session.IsLocked(n)) continue;
                            PixelRect r = owner.RectOf(n);
                            if (r.Width <= 0) continue;
                            float x = r.Left + 3, y = r.Top + 3;
                            canvas.DrawRoundRect(SKRect.Create(x, y + 4.5f, 9, 6.5f), 1, 1, body);
                            canvas.DrawArc(SKRect.Create(x + 1.5f, y, 6, 8), 180, 180, false, pen);
                        }
                // the order of Tab: the turn of each control that takes the keyboard, in a badge at its top left
                if (owner.ShowsTabOrder && Session.Doc != null)
                    using (var back = new SKPaint { Color = accent, IsAntialias = true })
                    using (var done = new SKPaint { Color = new SKColor(16, 124, 16), IsAntialias = true })
                    using (var font = new SKPaint { TextSize = 11, IsAntialias = true, Color = SKColors.White, TextAlign = SKTextAlign.Center, FakeBoldText = true })
                        foreach (DesignNode n in Session.Doc.Nodes)
                        {
                            if (n.Info == null || !n.Info.TabStop) continue;
                            PixelRect r = owner.RectOf(n);
                            if (r.Width <= 0) continue;
                            string text = n.Info.TabIndex.ToString(System.Globalization.CultureInfo.InvariantCulture);
                            float w = Math.Max(18, font.MeasureText(text) + 8);
                            var box = SKRect.Create(r.Left, r.Top, w, 16);
                            canvas.DrawRoundRect(box, 3, 3, owner.TurnsGiven.Contains(n.Field) ? done : back);
                            canvas.DrawText(text, box.MidX, box.Bottom - 4, font);
                        }
                // the "+" after the tabs of each ribbon, and the arrow of the tasks of the control selected
                foreach (DesignNode ribbon in owner.Ribbons())
                {
                    PixelRect plus = owner.AddTabRect(ribbon);
                    if (plus.Width <= 0) continue;
                    using (var pen = new SKPaint { Color = new SKColor(128, 128, 128, 170), Style = SKPaintStyle.Stroke, StrokeWidth = 1.5f, IsAntialias = true })
                    {
                        float cx = (plus.Left + plus.Right) / 2, cy = (plus.Top + plus.Bottom) / 2;
                        canvas.DrawLine(cx - 5, cy, cx + 5, cy, pen);
                        canvas.DrawLine(cx, cy - 5, cx, cy + 5, pen);
                    }
                }
                // the ruler of the grid: the length of each column and row, a + for one more
                List<GridRulerHit> rulerParts = owner.RulerParts();
                if (rulerParts.Count > 0)
                    using (var fill = new SKPaint { Color = new SKColor(40, 130, 220, 45), IsAntialias = true })
                    using (var edge = new SKPaint { Color = new SKColor(60, 150, 235, 160), Style = SKPaintStyle.Stroke, StrokeWidth = 1, IsAntialias = true })
                    using (var font = new SKPaint { TextSize = 10, IsAntialias = true, Color = new SKColor(90, 170, 245), TextAlign = SKTextAlign.Center, FakeBoldText = true })
                        foreach (GridRulerHit part in rulerParts)
                        {
                            var box = new SKRect(part.Rect.Left + 0.5f, part.Rect.Top + 0.5f, part.Rect.Right - 0.5f, part.Rect.Bottom - 0.5f);
                            canvas.DrawRect(box, fill);
                            canvas.DrawRect(box, edge);
                            float cx = box.MidX, cy = box.MidY;
                            if (part.Row && part.Index >= 0)
                            {
                                canvas.Save();
                                canvas.RotateDegrees(-90, cx, cy);
                                canvas.DrawText(part.Text, cx, cy + 3, font);
                                canvas.Restore();
                            }
                            else canvas.DrawText(part.Text, cx, cy + 3, font);
                        }
                PixelRect tag = owner.TaskArrowRect();
                if (tag.Width > 0 && resizing < 0 && placing == null)
                {
                    // discreet, as Visual Studio's smart tag: a small square with a thin gray border and a small arrow; the
                    // accent when the pointer is on it
                    float cx = (tag.Left + tag.Right) / 2, cy = (tag.Top + tag.Bottom) / 2;
                    var box = new SKRect(cx - 5.5f, cy - 5.5f, cx + 5.5f, cy + 5.5f);
                    using (var back = new SKPaint { Color = overTag ? accent : new SKColor(250, 250, 250, 235), IsAntialias = true })
                    using (var border = new SKPaint { Color = overTag ? accent : new SKColor(140, 140, 140), IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 1 })
                    using (var ink = new SKPaint { Color = overTag ? SKColors.White : new SKColor(70, 70, 70), IsAntialias = true })
                    using (var path = new SKPath())
                    {
                        canvas.DrawRect(box, back);
                        canvas.DrawRect(box, border);
                        path.MoveTo(cx - 1.5f, cy - 3);
                        path.LineTo(cx + 2f, cy);
                        path.LineTo(cx - 1.5f, cy + 3);
                        path.Close();
                        canvas.DrawPath(path, ink);
                    }
                }
                if (divider != null && divider.Grid.Info != null)
                {
                    NodeInfo gi = divider.Grid.Info;
                    PixelRect gr = owner.ToCanvas(new PixelRect(gi.Left, gi.Right, gi.Bottom, gi.Top));
                    string text = (divider.ListColumn ? "width " : divider.Row ? "row " + divider.Index + ": " : "column " + divider.Index + ": ") + owner.LengthAt(divider, dividerTo);
                    using (var pen = new SKPaint { Color = accent, Style = SKPaintStyle.Stroke, StrokeWidth = 2, IsAntialias = true })
                    using (var font = new SKPaint { TextSize = 12, IsAntialias = true, Color = SKColors.White })
                    using (var back = new SKPaint { Color = accent, IsAntialias = true })
                    {
                        if (divider.Row) canvas.DrawLine(gr.Left, dividerTo.Y, gr.Right, dividerTo.Y, pen);
                        else canvas.DrawLine(dividerTo.X, gr.Top, dividerTo.X, gr.Bottom, pen);
                        float tw = font.MeasureText(text) + 12;
                        var box = SKRect.Create(dividerTo.X + 8, dividerTo.Y + 8, tw, 20);
                        canvas.DrawRoundRect(box, 4, 4, back);
                        canvas.DrawText(text, box.Left + 6, box.Top + 14, font);
                    }
                }
                if ((placing != null || resizing >= 0 || divider != null) && guides.Count > 0)
                    using (var pen = new SKPaint { Color = new SKColor(255, 0, 144, 220), Style = SKPaintStyle.Stroke, StrokeWidth = 1, IsAntialias = false })
                        foreach (SKRect g in guides) canvas.DrawLine(g.Left, g.Top, g.Right, g.Bottom, pen);
                if (drop != null && drop.Mark.Width > 0)
                {
                    PixelRect m = drop.Mark;
                    using (var fill = new SKPaint { Color = new SKColor(15, 108, 189, 60), IsAntialias = true })
                        canvas.DrawRect(new SKRect(m.Left, m.Top, m.Right, m.Bottom), fill);
                    Outline(canvas, m, accent, 1.5f, false);
                }
            }

            // the panels of the view in dashes: their bounds, and the rows and columns of each grid
            private void LayoutLines(SKCanvas canvas)
            {
                if (Session.Doc == null || Session.Doc.Root == null) return;
                PixelRect pageRect = owner.Page;
                canvas.Save();
                canvas.ClipRect(new SKRect(pageRect.Left, pageRect.Top, pageRect.Right, pageRect.Bottom));
                using (var dash = SKPathEffect.CreateDash(new[] { 4f, 3f }, 0))
                using (var pen = new SKPaint { Color = new SKColor(255, 0, 144, 150), Style = SKPaintStyle.Stroke, StrokeWidth = 1, PathEffect = dash, IsAntialias = false })
                using (var cells = new SKPaint { Color = new SKColor(255, 0, 144, 90), Style = SKPaintStyle.Stroke, StrokeWidth = 1, PathEffect = dash, IsAntialias = false })
                    foreach (DesignNode n in Session.Doc.Root.SelfAndDescendants())
                    {
                        NodeInfo i = owner.InfoOf(n);
                        if (!Shown(i) || i.Slot == null) continue;
                        PixelRect r = owner.RectOf(n);
                        canvas.DrawRect(new SKRect(r.Left + 0.5f, r.Top + 0.5f, r.Right - 0.5f, r.Bottom - 0.5f), pen);
                        if (i.GridColumns == null || i.GridRows == null) continue;
                        float[] cols = i.GridColumns, rows = i.GridRows;
                        // a line in the middle of each gap between two rows or columns
                        for (int k = 1; k < cols.Length / 2; k++)
                        {
                            float x = owner.ToCanvas(new PixelRect((cols[2 * k - 1] + cols[2 * k]) / 2, (cols[2 * k - 1] + cols[2 * k]) / 2, i.Bottom, i.Top)).Left;
                            canvas.DrawLine((float)Math.Round(x) + 0.5f, r.Top, (float)Math.Round(x) + 0.5f, r.Bottom, cells);
                        }
                        for (int k = 1; k < rows.Length / 2; k++)
                        {
                            float y = owner.ToCanvas(new PixelRect(i.Left, i.Right, (rows[2 * k - 1] + rows[2 * k]) / 2, (rows[2 * k - 1] + rows[2 * k]) / 2)).Top;
                            canvas.DrawLine(r.Left, (float)Math.Round(y) + 0.5f, r.Right, (float)Math.Round(y) + 0.5f, cells);
                        }
                    }
                canvas.Restore();
            }

            private static void Outline(SKCanvas canvas, PixelRect r, SKColor color, float width, bool handles, bool pageOnly = false)
            {
                if (r.Width <= 0 && r.Height <= 0) return;
                using (var pen = new SKPaint { Color = color, Style = SKPaintStyle.Stroke, StrokeWidth = width, IsAntialias = true })
                    canvas.DrawRect(new SKRect(r.Left - 1, r.Top - 1, r.Right + 1, r.Bottom + 1), pen);
                if (!handles) return;
                using (var fill = new SKPaint { Color = SKColors.White, IsAntialias = true })
                using (var pen = new SKPaint { Color = color, Style = SKPaintStyle.Stroke, StrokeWidth = 1.2f, IsAntialias = true })
                    for (int i = 0; i < 8; i++)
                    {
                        if (pageOnly && i != 3 && i != 4 && i != 5) continue;   // the page grows to the right and down
                        Pixel h = HandlePoint(r, i);
                        var c = new SKPoint(h.X, h.Y);
                        var box = new SKRect(c.X - 3, c.Y - 3, c.X + 3, c.Y + 3);
                        canvas.DrawRect(box, fill);
                        canvas.DrawRect(box, pen);
                    }
            }
        }
    }

    /// <summary>A node of the view, for an event.</summary>
    public sealed class DesignNodeEventArgs : EventArgs
    {
        /// <summary>For <paramref name="node"/>.</summary>
        public DesignNodeEventArgs(DesignNode node) { Node = node; }

        /// <summary>The node.</summary>
        public DesignNode Node { get; private set; }
    }

    /// <summary>Files dropped on a control of the view.</summary>
    public sealed class FilesDroppedEventArgs : EventArgs
    {
        /// <summary>Files dropped on <paramref name="node"/>.</summary>
        public FilesDroppedEventArgs(DesignNode node, string[] files) { Node = node; Files = files; }

        /// <summary>The control.</summary>
        public DesignNode Node { get; private set; }

        /// <summary>The files, full paths.</summary>
        public string[] Files { get; private set; }
    }
}

namespace AtlasPlot.Designer.Ui
{
    /// <summary>A part of the ruler of a grid on the page: a row or a column, or the + that adds one.</summary>
    public sealed class GridRulerHit : EventArgs
    {
        /// <summary>The grid.</summary>
        public DesignNode Grid { get; set; }

        /// <summary>True for a row, false for a column.</summary>
        public bool Row { get; set; }

        /// <summary>The row or column (-1: the + after the last).</summary>
        public int Index { get; set; }

        /// <summary>Its length as written (Auto, *, 120), or "+".</summary>
        public string Text { get; set; }

        /// <summary>Its size as drawn, in pixels of the view.</summary>
        public float Size { get; set; }

        /// <summary>The box of the ruler, in the canvas's pixels.</summary>
        public PixelRect Rect { get; set; }

        /// <summary>Where a menu for it opens.</summary>
        public Pixel At { get; set; }
    }

    /// <summary>A control of the page and where to open a menu for it.</summary>
    public sealed class NodeMenuEventArgs : EventArgs
    {
        /// <summary>For <paramref name="node"/>, opened at <paramref name="at"/> (a pixel of the canvas).</summary>
        public NodeMenuEventArgs(DesignNode node, Pixel at) { Node = node; At = at; }

        /// <summary>The node.</summary>
        public DesignNode Node { get; private set; }

        /// <summary>Where the menu opens.</summary>
        public Pixel At { get; private set; }
    }

    /// <summary>A line between two rows or two columns of a grid on the page, which a drag sizes.</summary>
    public sealed class GridDivider
    {
        /// <summary>The grid.</summary>
        public DesignNode Grid { get; set; }

        /// <summary>True between rows, false between columns.</summary>
        public bool Row { get; set; }

        /// <summary>The row or column before the line: the one it sizes.</summary>
        public int Index { get; set; }

        /// <summary>Where that row or column starts, in pixels of the view.</summary>
        public float Start { get; set; }

        /// <summary>True for the line between two headers of a list, a tree or a grid: it sets the column's Width.</summary>
        public bool ListColumn { get; set; }
    }

    /// <summary>What a handle of the page changes on a control: its size, or in a grid its cell and spans (null: not changed).</summary>
    public sealed class ResizeChange
    {
        /// <summary>The width in pixels of the view (NaN: let go).</summary>
        public float? Width { get; set; }

        /// <summary>The height in pixels of the view (NaN: let go).</summary>
        public float? Height { get; set; }

        /// <summary>The first column in the grid.</summary>
        public int? Column { get; set; }

        /// <summary>The first row in the grid.</summary>
        public int? Row { get; set; }

        /// <summary>The columns it spans.</summary>
        public int? ColumnSpan { get; set; }

        /// <summary>The rows it spans.</summary>
        public int? RowSpan { get; set; }

        /// <summary>How the grid is named in the file.</summary>
        public string Grid { get; set; } = "Grid";

        /// <summary>In a canvas: its distances to the left, top, right and bottom edges (null: not changed).</summary>
        public double? CanvasLeft { get; set; }

        /// <summary>See <see cref="CanvasLeft"/>.</summary>
        public double? CanvasTop { get; set; }

        /// <summary>See <see cref="CanvasLeft"/>.</summary>
        public double? CanvasRight { get; set; }

        /// <summary>See <see cref="CanvasLeft"/>.</summary>
        public double? CanvasBottom { get; set; }

        /// <summary>How the canvas is named in the file.</summary>
        public string Canvas { get; set; } = "Canvas";

        /// <summary>The change in words, shown beside the mouse.</summary>
        public string Text { get; set; }
    }
}

namespace AtlasPlot.Designer.Ui
{
    /// <summary>The distances to the edges of its canvas a control gets (null: not changed).</summary>
    public sealed class CanvasEdges
    {
        /// <summary>From the left edge.</summary>
        public double? Left { get; set; }

        /// <summary>From the top edge.</summary>
        public double? Top { get; set; }

        /// <summary>From the right edge.</summary>
        public double? Right { get; set; }

        /// <summary>From the bottom edge.</summary>
        public double? Bottom { get; set; }
    }
}
