using System;
using System.Collections.Generic;
using System.Linq;
using AtlasPlot.Interactivity;
using AtlasPlot.Skia;
using SkiaSharp;
using Coordinates = ScottPlot.Coordinates;
using Pixel = ScottPlot.Pixel;
using PixelRect = ScottPlot.PixelRect;

namespace AtlasPlot.Shapes
{
    /// <summary>
    /// The shapes of a 2D axes (<c>axes.Shapes</c>) and their editing, as in PowerPoint: the selection, the tool the
    /// next drag draws with, the handles, undo and redo, and the <see cref="Changing"/> and <see cref="Changed"/>
    /// events. The shapes are plottables of the axes (they pan and zoom with it); the layer is an element over the
    /// axes that draws the handles, takes the left mouse button and the keys in <see cref="ShapeLayerMode.Edit"/> mode,
    /// and is never exported.
    /// </summary>
    public partial class ShapeLayer : FigureElement, ISkiaRenderable, IInputElement
    {
        internal override bool FollowsViews { get { return true; } }

        private readonly List<Shape2D> selection = new List<Shape2D>();
        private readonly List<HistoryEntry> undo = new List<HistoryEntry>(), redo = new List<HistoryEntry>();

        internal ShapeLayer(Axes2D axes)
        {
            Axes = axes;
            Placement = new InsetRect(axes, 0, 0, 1, 1);
            IsExported = false;
        }

        /// <summary>The axes the shapes are in.</summary>
        public Axes2D Axes { get; private set; }

        /// <summary>Edit (default): the mouse edits the shapes. View: the shapes are only drawn.</summary>
        public ShapeLayerMode Mode
        {
            get { return mode; }
            set
            {
                if (value == mode) return;
                if (value == ShapeLayerMode.View) { EndTextEditing(); CancelGesture(); ExitEditPoints(); CancelDrawing(); ClearSelection(); }
                mode = value;
                Invalidate();
            }
        }

        private ShapeLayerMode mode = ShapeLayerMode.Edit;

        /// <summary>What the next left drag does: select (default) or draw a shape. Drawing a shape goes back to Select, unless <see cref="KeepTool"/>.</summary>
        public ShapeTool Tool
        {
            get { return toolValue; }
            set
            {
                if (value != ShapeTool.Custom) customTool = null;
                else if (customTool == null) value = ShapeTool.Select;   // CustomTool says which
                SetProperty(ref toolValue, value);
            }
        }
        private ShapeTool toolValue;

        /// <summary>The tool of the application's own that the next drag draws with (<see cref="Tool"/> is then <see cref="ShapeTool.Custom"/>); null: one of the library's.</summary>
        public ShapeToolDefinition CustomTool
        {
            get { return customTool; }
            set
            {
                if (customTool == value) return;
                customTool = value;
                Tool = value == null ? ShapeTool.Select : ShapeTool.Custom;
                Invalidate();
            }
        }
        private ShapeToolDefinition customTool;

        /// <summary>True: the tool stays after a shape is drawn, to draw several in a row.</summary>
        public bool KeepTool { get { return keepTool; } set { SetProperty(ref keepTool, value); } }
        private bool keepTool;

        /// <summary>
        /// True: a left drag on an empty part of the axes draws a lasso that selects the shapes inside it, as in
        /// PowerPoint. False (default): that drag is the axes' own (the zoom rectangle), and Shift + drag draws the lasso.
        /// With no shapes there is no lasso: the drag is the axes' own either way.
        /// </summary>
        public bool LassoOnEmptyDrag { get { return lassoOnEmptyDrag; } set { SetProperty(ref lassoOnEmptyDrag, value); } }
        private bool lassoOnEmptyDrag;

        /// <summary>
        /// The grid that moved and drawn shapes snap to, in data units (0, the default: no grid). Alt held while
        /// dragging lets the shape move freely.
        /// </summary>
        public double GridSize { get { return gridSize; } set { SetProperty(ref gridSize, value); } }
        private double gridSize;

        /// <summary>How the selection is drawn; <see cref="ShapeHandleStyle.Office"/> by default.</summary>
        public ShapeHandleStyle HandleStyle { get { return handleStyle; } set { SetProperty(ref handleStyle, value); } }
        private ShapeHandleStyle handleStyle = ShapeHandleStyle.Office();

        /// <summary>The size of a shape drawn with a click instead of a drag, in pixels.</summary>
        public float DefaultSize { get { return defaultSize; } set { SetProperty(ref defaultSize, value); } }
        private float defaultSize = 96;

        /// <summary>The shapes, from the bottom to the top.</summary>
        public IReadOnlyList<Shape2D> Shapes
        {
            get { return Axes.Plot.PlottableList.OfType<Shape2D>().Where(s => s.Layer == this).ToList(); }
        }

        /// <summary>The selected shapes, in the order they were selected.</summary>
        public IReadOnlyList<Shape2D> Selection { get { return selection.ToList(); } }

        /// <summary>A shape is about to change while the user drags or types, at every step: change or cancel it there.</summary>
        public event EventHandler<ShapeChangingEventArgs> Changing;

        /// <summary>A shape changed: once per gesture, undo, redo or <see cref="Edit"/>.</summary>
        public event EventHandler<ShapeChangedEventArgs> Changed;

        /// <summary>A shape was added (drawn, pasted, duplicated, added by code, or back by undo).</summary>
        public event EventHandler<Shape2D> Added;

        /// <summary>A shape was removed.</summary>
        public event EventHandler<Shape2D> Removed;

        /// <summary>The selection changed.</summary>
        public event EventHandler SelectionChanged;

        /// <inheritdoc/>
        public override bool IsHitTestVisible { get { return mode == ShapeLayerMode.Edit; } }

        #region adding and removing

        /// <summary>Adds <paramref name="shape"/> on top of the others and returns it (not recorded for undo).</summary>
        public T Add<T>(T shape) where T : Shape2D
        {
            if (shape == null) throw new ArgumentNullException(nameof(shape));
            if (shape.Layer != null) throw new InvalidOperationException("the shape is already in a layer");
            Insert(shape, -1);
            return shape;
        }

        /// <summary>Adds a rectangle of <paramref name="width"/> × <paramref name="height"/> (data units) centered on <paramref name="center"/>.</summary>
        public RectangleShape AddRectangle(Coordinates center, double width, double height)
        {
            return Add(new RectangleShape(center, width, height));
        }

        /// <summary>Adds a rectangle with rounded corners.</summary>
        public RectangleShape AddRoundedRectangle(Coordinates center, double width, double height, double cornerRadius = 0.1667)
        {
            return Add(new RectangleShape(center, width, height) { IsRounded = true, CornerRadius = cornerRadius });
        }

        /// <summary>Adds an ellipse.</summary>
        public EllipseShape AddEllipse(Coordinates center, double width, double height)
        {
            return Add(new EllipseShape(center, width, height));
        }

        /// <summary>Adds a diamond.</summary>
        public DiamondShape AddDiamond(Coordinates center, double width, double height)
        {
            return Add(new DiamondShape(center, width, height));
        }

        /// <summary>Adds a line from <paramref name="start"/> to <paramref name="end"/>.</summary>
        public LineShape AddLine(Coordinates start, Coordinates end)
        {
            return Add(new LineShape(start, end));
        }

        /// <summary>Adds an arrow, its head at <paramref name="end"/>.</summary>
        public LineShape AddArrow(Coordinates start, Coordinates end)
        {
            return Add(new LineShape(start, end) { EndCap = LineCap.Arrow });
        }

        /// <summary>Adds an elbow connector from <paramref name="start"/> to <paramref name="end"/>, with an arrowhead at its end.</summary>
        public ElbowLineShape AddElbow(Coordinates start, Coordinates end)
        {
            return Add(new ElbowLineShape(start, end) { EndCap = LineCap.Arrow });
        }

        /// <summary>
        /// Adds a path through <paramref name="points"/> (data units): straight segments, or a smooth curve through them;
        /// closed or open (an open path has no fill).
        /// </summary>
        public PathShape AddPath(IList<Coordinates> points, bool closed, bool smooth)
        {
            PathShape path = PathShape.Through(points, closed, smooth);
            if (!closed)
            {
                path.FillStyle.IsVisible = false;
                path.LineStyle.Color = Shape2D.DefaultFillColor;
                path.LineStyle.Width = 1.5f;
            }
            return Add(path);
        }

        /// <summary>Adds a text box.</summary>
        public TextBoxShape AddTextBox(Coordinates center, double width, double height, string text)
        {
            return Add(new TextBoxShape(center, width, height, text));
        }

        /// <summary>
        /// Adds <paramref name="icon"/> (an SVG, an image or a drawing; see <see cref="Icons.IconSource"/>) as a shape
        /// <paramref name="width"/> wide, its height from the icon's proportions (null: the same).
        /// </summary>
        public IconShape AddIcon(Icons.IconSource icon, Coordinates center, double width, double? height = null)
        {
            double h = height ?? (icon != null && icon.AspectRatio > 0 ? width / icon.AspectRatio : width);
            return Add(new IconShape(center, width, h, icon));
        }

        /// <summary>Removes <paramref name="shape"/> (not recorded for undo).</summary>
        public void Remove(Shape2D shape)
        {
            if (shape == null || shape.Layer != this) return;
            if (editing == shape) EndTextEditing();
            if (pointsShape == shape) ExitEditPoints();
            Deselect(shape);
            Axes.Plot.Remove(shape);
            shape.Layer = null;
            EventHandler<Shape2D> handler = Removed;
            if (handler != null) handler(this, shape);
        }

        /// <summary>Removes every shape and forgets undo and redo.</summary>
        public void Clear()
        {
            foreach (Shape2D s in Shapes) Remove(s);
            ClearHistory();
        }

        // at index (among the axes' plottables), or on top for -1
        private void Insert(Shape2D shape, int index)
        {
            Axes.Plot.Add.Plottable(shape);
            if (index >= 0)
            {
                List<ScottPlot.IPlottable> list = Axes.Plot.PlottableList;
                list.Remove(shape);
                list.Insert(Math.Min(index, list.Count), shape);
            }
            shape.Layer = this;
            EventHandler<Shape2D> handler = Added;
            if (handler != null) handler(this, shape);
        }

        private int IndexOf(Shape2D shape) { return Axes.Plot.PlottableList.IndexOf(shape); }

        /// <summary>Puts the shapes on top of the others (as Office's Bring to Front), recorded for undo.</summary>
        public void BringToFront(params Shape2D[] shapes) { Reorder(shapes, true); }

        /// <summary>Puts the shapes under the others (Send to Back), recorded for undo.</summary>
        public void SendToBack(params Shape2D[] shapes) { Reorder(shapes, false); }

        private void Reorder(Shape2D[] shapes, bool front)
        {
            var entry = new OrderEntry();
            foreach (Shape2D s in shapes.Where(x => x != null && x.Layer == this))
            {
                entry.Moves.Add(Tuple.Create(s, IndexOf(s)));
                if (front) Axes.Plot.MoveToFront(s); else Axes.Plot.MoveToBack(s);
            }
            foreach (Tuple<Shape2D, int> m in entry.Moves) entry.After.Add(IndexOf(m.Item1));
            if (entry.Moves.Count > 0) Record(entry);
        }

        #endregion

        #region selection

        /// <summary>True when <paramref name="shape"/> is selected.</summary>
        public bool IsSelected(Shape2D shape) { return selection.Contains(shape); }

        /// <summary>Selects <paramref name="shape"/>: alone, or added to the selection.</summary>
        public void Select(Shape2D shape, bool add = false)
        {
            if (shape == null || shape.Layer != this) return;
            if (!add && selection.Count == 1 && selection[0] == shape) return;
            if (!add) selection.Clear();
            if (!selection.Contains(shape)) selection.Add(shape);
            OnSelectionChanged();
        }

        /// <summary>Selects every shape.</summary>
        public void SelectAll()
        {
            selection.Clear();
            selection.AddRange(Shapes);
            OnSelectionChanged();
        }

        /// <summary>Takes <paramref name="shape"/> out of the selection.</summary>
        public void Deselect(Shape2D shape)
        {
            if (selection.Remove(shape)) OnSelectionChanged();
        }

        /// <summary>Selects nothing.</summary>
        public void ClearSelection()
        {
            if (selection.Count == 0) return;
            selection.Clear();
            OnSelectionChanged();
        }

        private void OnSelectionChanged()
        {
            UpdateKeyboardFocus();
            RaiseChanged(SelectionChanged);
        }

        // the keys go to the layer while something is selected or typed, wherever the mouse is
        private void UpdateKeyboardFocus()
        {
            if (Figure == null) return;
            UserInputProcessor input = Figure.Input;
            bool want = selection.Count > 0 || editing != null || drawing != null || pointsShape != null;
            if (want) input.KeyboardFocus = this;
            else if (input.KeyboardFocus == this) input.KeyboardFocus = null;
        }

        #endregion

        #region events and history

        private bool RaiseChanging(ShapeChangingEventArgs e)
        {
            EventHandler<ShapeChangingEventArgs> handler = Changing;
            if (handler != null) handler(this, e);
            return !e.Cancel;
        }

        private void RaiseChanged(ShapeChangedEventArgs e)
        {
            EventHandler<ShapeChangedEventArgs> handler = Changed;
            if (handler != null) handler(this, e);
            e.Shape.RaiseChanged(e);
        }

        /// <summary>True when there is something to undo.</summary>
        public bool CanUndo { get { return undo.Count > 0; } }

        /// <summary>True when there is something to redo.</summary>
        public bool CanRedo { get { return redo.Count > 0; } }

        /// <summary>The most changes kept for undo (100 by default).</summary>
        public int MaxUndo { get { return maxUndo; } set { SetProperty(ref maxUndo, value); } }
        private int maxUndo = 100;

        /// <summary>Undoes the last change (Ctrl+Z).</summary>
        public bool Undo()
        {
            if (undo.Count == 0) return false;
            EndTextEditing();
            HistoryEntry e = undo[undo.Count - 1];
            undo.RemoveAt(undo.Count - 1);
            e.Undo(this);
            redo.Add(e);
            return true;
        }

        /// <summary>Redoes the last change undone (Ctrl+Y).</summary>
        public bool Redo()
        {
            if (redo.Count == 0) return false;
            EndTextEditing();
            HistoryEntry e = redo[redo.Count - 1];
            redo.RemoveAt(redo.Count - 1);
            e.Redo(this);
            undo.Add(e);
            return true;
        }

        /// <summary>Forgets undo and redo.</summary>
        public void ClearHistory() { undo.Clear(); redo.Clear(); }

        private void Record(HistoryEntry e)
        {
            undo.Add(e);
            redo.Clear();
            while (undo.Count > Math.Max(1, MaxUndo)) undo.RemoveAt(0);
        }

        /// <summary>
        /// Changes shapes by code as one step of undo: what <paramref name="change"/> does to the shapes' geometry and
        /// text, and the shapes it adds or removes with <see cref="Add"/> and <see cref="Remove"/>, are undone together, and
        /// <see cref="Changed"/> is raised for each shape that changed (with IsUser false).
        /// </summary>
        public void Edit(Action change)
        {
            List<Shape2D> before = Shapes.ToList();
            var states = before.ToDictionary(s => s, s => s.GetState());
            var indexes = before.ToDictionary(s => s, IndexOf);
            change();
            List<Shape2D> after = Shapes.ToList();
            var entry = new CompositeEntry();
            foreach (Shape2D s in before.Where(s => !after.Contains(s)))
            {
                entry.Parts.Add(new PresenceEntry(s, indexes[s], false));
                RaiseChanged(new ShapeChangedEventArgs(s, ShapeChange.Delete, states[s], null, false));
            }
            foreach (Shape2D s in after.Where(s => !before.Contains(s)))
            {
                entry.Parts.Add(new PresenceEntry(s, IndexOf(s), true));
                RaiseChanged(new ShapeChangedEventArgs(s, ShapeChange.Create, null, s.GetState(), false));
            }
            var moved = new StateEntry(ShapeChange.Other);
            foreach (Shape2D s in after.Where(before.Contains))
            {
                ShapeState now = s.GetState();
                if (now.SameAs(states[s])) continue;
                moved.Changes.Add(new StateChange(s, states[s], now));
                RaiseChanged(new ShapeChangedEventArgs(s, ShapeChange.Other, states[s], now, false));
            }
            if (moved.Changes.Count > 0) entry.Parts.Add(moved);
            if (entry.Parts.Count > 0) Record(entry);
        }

        private abstract class HistoryEntry
        {
            public abstract void Undo(ShapeLayer layer);
            public abstract void Redo(ShapeLayer layer);
        }

        private sealed class StateChange
        {
            public StateChange(Shape2D shape, ShapeState before, ShapeState after) { Shape = shape; Before = before; After = after; }
            public Shape2D Shape; public ShapeState Before, After;
        }

        private sealed class StateEntry : HistoryEntry
        {
            public StateEntry(ShapeChange kind) { Kind = kind; }
            public readonly ShapeChange Kind;
            public readonly List<StateChange> Changes = new List<StateChange>();

            public override void Undo(ShapeLayer layer) { Apply(layer, true); }
            public override void Redo(ShapeLayer layer) { Apply(layer, false); }

            private void Apply(ShapeLayer layer, bool back)
            {
                foreach (StateChange c in Changes)
                {
                    ShapeState from = back ? c.After : c.Before, to = back ? c.Before : c.After;
                    c.Shape.SetState(to.Clone());
                    layer.RaiseChanged(new ShapeChangedEventArgs(c.Shape, Kind, from, to, false));
                }
            }
        }

        // a shape added (present = true) or removed, at its index among the plottables
        private sealed class PresenceEntry : HistoryEntry
        {
            public PresenceEntry(Shape2D shape, int index, bool present) { Shape = shape; Index = index; Present = present; }
            private readonly Shape2D Shape;
            private readonly int Index;
            private readonly bool Present;

            public override void Undo(ShapeLayer layer) { Set(layer, !Present); }
            public override void Redo(ShapeLayer layer) { Set(layer, Present); }

            private void Set(ShapeLayer layer, bool present)
            {
                if (present && Shape.Layer == null)
                {
                    layer.Insert(Shape, Index);
                    layer.RaiseChanged(new ShapeChangedEventArgs(Shape, ShapeChange.Create, null, Shape.GetState(), false));
                }
                else if (!present && Shape.Layer == layer)
                {
                    ShapeState state = Shape.GetState();
                    layer.Remove(Shape);
                    layer.RaiseChanged(new ShapeChangedEventArgs(Shape, ShapeChange.Delete, state, null, false));
                }
            }
        }

        private sealed class OrderEntry : HistoryEntry
        {
            public readonly List<Tuple<Shape2D, int>> Moves = new List<Tuple<Shape2D, int>>();
            public readonly List<int> After = new List<int>();

            public override void Undo(ShapeLayer layer)
            {
                for (int i = Moves.Count - 1; i >= 0; i--) layer.MoveTo(Moves[i].Item1, Moves[i].Item2);
            }

            public override void Redo(ShapeLayer layer)
            {
                for (int i = 0; i < Moves.Count; i++) layer.MoveTo(Moves[i].Item1, After[i]);
            }
        }

        private void MoveTo(Shape2D shape, int index)
        {
            List<ScottPlot.IPlottable> list = Axes.Plot.PlottableList;
            if (!list.Remove(shape)) return;
            list.Insert(Math.Max(0, Math.Min(index, list.Count)), shape);
        }

        private sealed class CompositeEntry : HistoryEntry
        {
            public readonly List<HistoryEntry> Parts = new List<HistoryEntry>();

            public override void Undo(ShapeLayer layer) { for (int i = Parts.Count - 1; i >= 0; i--) Parts[i].Undo(layer); }
            public override void Redo(ShapeLayer layer) { foreach (HistoryEntry p in Parts) p.Redo(layer); }
        }

        #endregion

        #region JSON

        /// <summary>The shapes (geometry, style and text) as JSON, from the bottom to the top.</summary>
        public string ToJson() { return ShapeJson.Write(Shapes); }

        /// <summary>Adds the shapes of <paramref name="json"/> (written by <see cref="ToJson"/>) on top, and returns them (not recorded for undo).</summary>
        public IReadOnlyList<Shape2D> LoadJson(string json)
        {
            List<Shape2D> loaded = ShapeJson.Read(json);
            foreach (Shape2D s in loaded) Insert(s, -1);
            return loaded;
        }

        #endregion

        #region mapping

        // the axes laid out at their rectangle, and the mapping of their last layout
        internal ShapeMap Map()
        {
            Axes.EnsureLaidOut();
            var axes = new ScottPlot.Axes
            {
                XAxis = Axes.Plot.Axes.Bottom,
                YAxis = Axes.Plot.Axes.Left,
                DataRect = Axes.Plot.RenderManager.LastRender.DataRect,
            };
            return new ShapeMap(axes, axes.DataRect);
        }

        #endregion
    }
}
