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
        private readonly FigurePresenter presenter;
        private readonly Layer layer;

        /// <summary>A canvas of the views of <paramref name="session"/>.</summary>
        public DesignCanvas(DesignSession session)
        {
            this.session = session;
            Preview = new Figure { Padding = 0 };
            Preview.Input.ContextMenuRequested += (s, e) => e.Handled = true;
            presenter = new FigurePresenter(Preview);
            layer = new Layer(this);
            Background = new Color(224, 224, 224);
            Children.Add(presenter);
            Children.Add(layer);
            DragDrop.SetAllowDrop(layer, true);
        }

        /// <summary>The figure the view is shown in.</summary>
        public Figure Preview { get; private set; }

        /// <summary>The zoom: 0 to fit the page in the canvas (at most 100%), else pixels of the canvas per pixel of the view.</summary>
        public float Zoom { get { return zoom; } set { SetProperty(ref zoom, Math.Max(0, Math.Min(4, value))); } }
        private float zoom;

        /// <summary>The scale the page is drawn at now.</summary>
        public float Scale { get; private set; } = 1;

        /// <summary>A double click on a control: go to its main event.</summary>
        public event EventHandler<DesignNodeEventArgs> NodeActivated;

        /// <summary>Files dropped on a control (images: its icon).</summary>
        public event EventHandler<FilesDroppedEventArgs> FilesDropped;

        /// <summary>Something that went wrong, for the status bar.</summary>
        public event EventHandler<string> Problem;

        /// <summary>Shows the live controls of the session again.</summary>
        public void Refresh()
        {
            DesignNode root = session.Doc != null ? session.Doc.Root : null;
            var rootElement = root != null ? root.Live as FigureElement : null;
            Preview.Content = rootElement != null ? new UserControl { Content = rootElement } : null;
            // the components (menus, popups) are not shown in the page
            Invalidate();
            layer.Invalidate();
        }

        /// <summary>The theme of the page.</summary>
        public void SetTheme(bool dark) { Preview.Theme = dark ? Theme.Dark() : Theme.Light(); Preview.Invalidate(); }

        /// <inheritdoc/>
        protected override PixelSize Measure() { return new PixelSize(400, 300); }

        /// <inheritdoc/>
        protected override void Arrange(PixelRect rect, Action<FigureElement, PixelRect> place)
        {
            float w = session.Doc != null ? session.Doc.DesignWidth : 800, h = session.Doc != null ? session.Doc.DesignHeight : 600;
            const float Gap = 24;
            float fit = Math.Min(1, Math.Min((rect.Width - 2 * Gap) / w, (rect.Height - 2 * Gap) / h));
            Scale = Zoom > 0 ? Zoom : Math.Max(0.1f, fit);
            presenter.DpiScale = Scale;
            float pw = w * Scale, ph = h * Scale;
            float left = rect.Left + Math.Max(Gap, (rect.Width - pw) / 2), top = rect.Top + Math.Max(Gap, (rect.Height - ph) / 2);
            place(presenter, Room((float)Math.Round(left), (float)Math.Round(top), pw, ph));
            place(layer, rect);
        }

        #region Mapping

        /// <summary>A pixel of the canvas as a pixel of the view.</summary>
        public Pixel ToView(Pixel p)
        {
            PixelRect page = presenter.LastRect;
            return new Pixel((p.X - page.Left) / Scale, (p.Y - page.Top) / Scale);
        }

        /// <summary>A rectangle of the view in the canvas's pixels.</summary>
        public PixelRect ToCanvas(PixelRect r)
        {
            PixelRect page = presenter.LastRect;
            return new PixelRect(page.Left + r.Left * Scale, page.Left + r.Right * Scale, page.Top + r.Bottom * Scale, page.Top + r.Top * Scale);
        }

        /// <summary>The page in the canvas's pixels.</summary>
        public PixelRect Page { get { return presenter.LastRect; } }

        // the element of a node, if it is shown
        private FigureElement Shown(DesignNode n)
        {
            var e = n != null ? n.Live as FigureElement : null;
            if (e == null || e.Figure != Preview) return null;
            for (FigureElement up = e; up != null; up = up.Parent) if (!up.IsVisible) return null;
            return e.LastRect.Width > 0 || e.LastRect.Height > 0 ? e : null;
        }

        /// <summary>The rectangle of a node in the canvas's pixels (empty if it is not shown).</summary>
        public PixelRect RectOf(DesignNode n)
        {
            FigureElement e = Shown(n);
            return e != null ? ToCanvas(e.LastRect) : default(PixelRect);
        }

        /// <summary>The deepest control of the view under a pixel of the canvas, or null.</summary>
        public DesignNode NodeAt(Pixel canvas)
        {
            if (session.Doc == null || session.Doc.Root == null) return null;
            Pixel p = ToView(canvas);
            DesignNode best = null;
            int bestDepth = -1;
            float bestArea = float.MaxValue;
            foreach (DesignNode n in session.Doc.Root.SelfAndDescendants())
            {
                FigureElement e = Shown(n);
                if (e == null) continue;
                PixelRect r = e.LastRect;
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
            return best;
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
            while (n != null && !DesignTypes.CanTake(n.Type, n.Children.Count(c => c != moving))) n = n.Parent;
            if (n == null) return null;
            FigureElement e = Shown(n);
            var target = new DropTarget { Parent = n, Mark = e != null ? ToCanvas(e.LastRect) : default(PixelRect) };
            Pixel p = ToView(canvas);
            if (e is StackPanel)
            {
                bool across = ((StackPanel)e).Orientation == Orientation.Horizontal;
                List<DesignNode> kids = n.Children.Where(c => c != moving).ToList();
                int index = kids.Count;
                for (int i = 0; i < kids.Count; i++)
                {
                    FigureElement k = Shown(kids[i]);
                    if (k == null) continue;
                    float mid = across ? (k.LastRect.Left + k.LastRect.Right) / 2 : (k.LastRect.Top + k.LastRect.Bottom) / 2;
                    if ((across ? p.X : p.Y) < mid) { index = i; break; }
                }
                target.Index = moving != null && moving.Parent == n ? IndexWith(n, kids, index, moving) : index;
                // a line where it goes
                PixelRect r = e.LastRect;
                float at;
                if (kids.Count == 0) at = across ? r.Left + 2 : r.Top + 2;
                else if (index < kids.Count && Shown(kids[index]) != null) at = across ? Shown(kids[index]).LastRect.Left - 1 : Shown(kids[index]).LastRect.Top - 1;
                else { FigureElement last = Shown(kids[kids.Count - 1]); at = last == null ? (across ? r.Left : r.Top) : across ? last.LastRect.Right + 1 : last.LastRect.Bottom + 1; }
                target.Mark = ToCanvas(across ? new PixelRect(at - 1.5f, at + 1.5f, r.Bottom, r.Top) : new PixelRect(r.Left, r.Right, at + 1.5f, at - 1.5f));
            }
            else if (e is Grid)
            {
                var grid = (Grid)e;
                PixelRect r = grid.LastRect;
                float[] cols = Bounds(r.Left, r.Width, grid.ColumnDefinitions.Select(c => (float)c.ActualWidth).ToArray(), grid.ColumnSpacing);
                float[] rows = Bounds(r.Top, r.Height, grid.RowDefinitions.Select(c => (float)c.ActualHeight).ToArray(), grid.RowSpacing);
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
            // the page's shadow
            PixelRect page = presenter.LastRect;
            using (var shadow = new SKPaint { Color = new SKColor(0, 0, 0, 40), MaskFilter = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, 6), IsAntialias = true })
                canvas.DrawRect(new SKRect(page.Left, page.Top + 2, page.Right, page.Bottom + 3), shadow);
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
                if (dragging || pressedNode == null || pressedNode == Session.Doc.Root) return;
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
                else if (e.Data.GetFileNames().Any(ProjectInfo.IsImage))
                {
                    DesignNode n = owner.NodeAt(p);
                    if (n != null && n.Type != null && n.Type.GetProperty("Icon") != null)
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
                    List<Type> types = ToolTypes(e.Data);
                    if (types.Count > 0)
                    {
                        foreach (Type t in types) Session.Insert(t, target.Parent, target.Index, target.Row, target.Column);
                        e.DragEffects = DragDropEffects.Copy;
                        return;
                    }
                    string[] files = e.Data.GetFileNames().Where(ProjectInfo.IsImage).ToArray();
                    if (files.Length > 0 && owner.FilesDropped != null) owner.FilesDropped(owner, new FilesDroppedEventArgs(target.Parent, files));
                }
                catch (Exception ex)
                {
                    if (owner.Problem != null) owner.Problem(owner, LiveTree.Message(ex));
                }
            }

            private void SetCell(DesignNode node, DropTarget target)
            {
                List<AttachedInfo> grid = DesignTypes.AttachedOf(typeof(Grid));
                Session.SetAttached(node, grid.First(a => a.Name == "Row"), target.Row);
                Session.SetAttached(node, grid.First(a => a.Name == "Column"), target.Column);
            }

            // the types of the toolbox dragged: rows of a list whose tags are types
            private static List<Type> ToolTypes(IDataObject data)
            {
                var items = data.Get(ItemsControl.DraggedItemsFormat) as DraggedItems;
                return items == null ? new List<Type>() : items.Items.Select(i => i.Tag as Type).Where(t => t != null).ToList();
            }

            public void Render(SKCanvas canvas, PixelRect rect, SkiaRenderOptions options)
            {
                var accent = new SKColor(15, 108, 189);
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
