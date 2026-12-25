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
        private PixelRect page;            // where the page is, in the canvas's pixels

        /// <summary>A canvas of the views of <paramref name="session"/>.</summary>
        public DesignCanvas(DesignSession session)
        {
            this.session = session;
            layer = new Layer(this);
            Background = new Color(245, 245, 245);
            Children.Add(layer);
            DragDrop.SetAllowDrop(layer, true);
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

        /// <summary>Files dropped on a control (images: its icon).</summary>
        public event EventHandler<FilesDroppedEventArgs> FilesDropped;

        /// <summary>Something that went wrong, for the status bar.</summary>
        public event EventHandler<string> Problem;

        /// <summary>Shows the page the preview drew last.</summary>
        public void Refresh()
        {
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
            float w = session.Doc != null ? session.Doc.DesignWidth : 800, h = session.Doc != null ? session.Doc.DesignHeight : 600;
            const float Gap = 24;
            float fit = Math.Min(1, Math.Min((rect.Width - 2 * Gap) / w, (rect.Height - 2 * Gap) / h));
            Scale = Zoom > 0 ? Zoom : Math.Max(0.1f, fit);
            float pw = w * Scale, ph = h * Scale;
            float left = rect.Left + Math.Max(Gap, (rect.Width - pw) / 2), top = rect.Top + Math.Max(Gap, (rect.Height - ph) / 2);
            page = Room((float)Math.Round(left), (float)Math.Round(top), pw, ph);
            place(layer, rect);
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
        public DropTarget DropAt(Pixel canvas, DesignNode moving = null)
        {
            DesignNode n = NodeAt(canvas);
            if (n == null) return null;
            // not into itself
            if (moving != null) for (DesignNode up = n; up != null; up = up.Parent) if (up == moving) { n = moving.Parent; break; }
            while (n != null && !DesignTypes.CanTake(n.Slot, n.Children.Count(c => c != moving))) n = n.Parent;
            if (n == null) return null;
            NodeInfo e = InfoOf(n);
            var target = new DropTarget { Parent = n, Mark = Shown(e) ? ToCanvas(RectInView(e)) : default(PixelRect) };
            Pixel p = ToView(canvas);
            if (e != null && e.StackOrientation >= 0 && Shown(e))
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
                float at;
                if (kids.Count == 0) at = across ? r.Left + 2 : r.Top + 2;
                else if (index < kids.Count && Shown(InfoOf(kids[index]))) at = across ? InfoOf(kids[index]).Left - 1 : InfoOf(kids[index]).Top - 1;
                else { NodeInfo last = InfoOf(kids[kids.Count - 1]); at = !Shown(last) ? (across ? r.Left : r.Top) : across ? last.Right + 1 : last.Bottom + 1; }
                target.Mark = ToCanvas(across ? new PixelRect(at - 1.5f, at + 1.5f, r.Bottom, r.Top) : new PixelRect(r.Left, r.Right, at + 1.5f, at - 1.5f));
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

            public Layer(DesignCanvas owner)
            {
                this.owner = owner;
                PointerPressed += OnPressed;
                PointerMoved += OnMoved;
                PointerReleased += (s, e) => { pressedNode = null; e.Handled = true; };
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
                DesignNode n = owner.NodeAt(p);
                pressedNode = n;
                pressedAt = p;
                if (n == null) return;
                Session.Selected = n;
                Invalidate();
                if (e.ClickCount == 2 && owner.NodeActivated != null) owner.NodeActivated(owner, new DesignNodeEventArgs(n));
            }

            private async void OnMoved(object sender, PointerEventArgs e)
            {
                e.Handled = true;
                Pixel p = e.GetPosition(null);
                if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
                {
                    DesignNode h = owner.NodeAt(p);
                    if (h != hover) { hover = h; Invalidate(); }
                    return;
                }
                // a drag of a control of the view, past a few pixels, not of the root
                if (dragging || pressedNode == null || pressedNode == Session.Doc.Root || pressedNode == Session.Doc.View) return;
                if (Math.Abs(p.X - pressedAt.X) + Math.Abs(p.Y - pressedAt.Y) < 6) return;
                dragging = true;
                var data = new DataObject();
                data.Set(NodeFormat, pressedNode);
                data.Set(DataFormats.Text, pressedNode.Field);
                try { await DragDrop.DoDragDrop(e, data, DragDropEffects.Move); }
                finally
                {
                    dragging = false;
                    pressedNode = null;
                    drop = null;
                    Invalidate();
                }
            }

            private void OnDragOver(object sender, DragEventArgs e)
            {
                Pixel p = e.GetPosition(null);
                var moving = e.Data.Get(NodeFormat) as DesignNode;
                drop = null;
                e.DragEffects = DragDropEffects.None;
                if (moving != null || ToolTypes(e.Data).Count > 0)
                {
                    drop = owner.DropAt(p, moving);
                    if (drop != null) e.DragEffects = moving != null ? DragDropEffects.Move : DragDropEffects.Copy;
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
                        Session.Move(moving, target.Parent, target.Index);
                        if (target.Row >= 0) SetCell(moving, target);
                        e.DragEffects = DragDropEffects.Move;
                        return;
                    }
                    List<ToolboxEntry> types = ToolTypes(e.Data);
                    if (types.Count > 0)
                    {
                        foreach (ToolboxEntry t in types) Session.Insert(t, target.Parent, target.Index, target.Row, target.Column);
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
                if (Session.Selected != null) Outline(canvas, owner.RectOf(Session.Selected), accent, 2, true);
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

            private static void Outline(SKCanvas canvas, PixelRect r, SKColor color, float width, bool handles)
            {
                if (r.Width <= 0 && r.Height <= 0) return;
                using (var pen = new SKPaint { Color = color, Style = SKPaintStyle.Stroke, StrokeWidth = width, IsAntialias = true })
                    canvas.DrawRect(new SKRect(r.Left - 1, r.Top - 1, r.Right + 1, r.Bottom + 1), pen);
                if (!handles) return;
                using (var fill = new SKPaint { Color = SKColors.White, IsAntialias = true })
                using (var pen = new SKPaint { Color = color, Style = SKPaintStyle.Stroke, StrokeWidth = 1.2f, IsAntialias = true })
                    foreach (var c in new[] { new SKPoint(r.Left - 1, r.Top - 1), new SKPoint(r.Right + 1, r.Top - 1), new SKPoint(r.Left - 1, r.Bottom + 1), new SKPoint(r.Right + 1, r.Bottom + 1) })
                    {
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
