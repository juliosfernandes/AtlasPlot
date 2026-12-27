using System;
using System.Collections.Generic;
using System.Linq;
using AtlasPlot.Interactivity;
using AtlasPlot.Interactivity.UserActions;
using AtlasPlot.Shapes;
using AtlasPlot.Skia;
using AtlasPlot.Icons;
using SkiaSharp;
using Color = ScottPlot.Color;
using Pixel = ScottPlot.Pixel;
using PixelRect = ScottPlot.PixelRect;

namespace AtlasPlot.Controls
{
    /// <summary>What a button of a <see cref="ShapeToolbar"/> does besides choosing a tool.</summary>
    public enum ShapeToolbarCommand
    {
        /// <summary>Undoes the last change of the shapes.</summary>
        Undo,

        /// <summary>Redoes it.</summary>
        Redo,

        /// <summary>Deletes the selected shapes.</summary>
        Delete,
    }

    /// <summary>How a <see cref="ShapeToolbar"/> looks.</summary>
    public class ShapeToolbarStyle
    {
        /// <summary>The panel.</summary>
        public Color Background { get; set; } = new Color(250, 250, 250, 245);

        /// <summary>The panel's outline.</summary>
        public Color BorderColor { get; set; } = new Color(210, 210, 210);

        /// <summary>A button under the mouse.</summary>
        public Color HoverFill { get; set; } = new Color(0, 0, 0, 18);

        /// <summary>The button of the tool in use (Office's light blue).</summary>
        public Color CheckedFill { get; set; } = new Color(205, 230, 247);

        /// <summary>The outline of the button of the tool in use.</summary>
        public Color CheckedBorder { get; set; } = new Color(146, 192, 224);

        /// <summary>The fill of the shapes drawn on the buttons.</summary>
        public Color IconFill { get; set; } = new Color(214, 226, 240);

        /// <summary>The lines of the icons.</summary>
        public Color IconLine { get; set; } = new Color(68, 84, 106);

        /// <summary>A disabled command (nothing to undo).</summary>
        public Color DisabledLine { get; set; } = new Color(190, 190, 190);

        /// <summary>Radius of the panel's corners.</summary>
        public float CornerRadius { get; set; } = 6;

        /// <summary>Shadow of the panel (transparent: none).</summary>
        public Color ShadowColor { get; set; } = new Color(0, 0, 0, 35);

        /// <summary>A copy.</summary>
        public ShapeToolbarStyle Clone() { return (ShapeToolbarStyle)MemberwiseClone(); }

        /// <summary>The light look (default).</summary>
        public static ShapeToolbarStyle Light() { return new ShapeToolbarStyle(); }

        /// <summary>For a dark figure.</summary>
        public static ShapeToolbarStyle Dark()
        {
            return new ShapeToolbarStyle
            {
                Background = new Color(45, 45, 48, 245), BorderColor = new Color(80, 80, 85), HoverFill = new Color(255, 255, 255, 25),
                CheckedFill = new Color(40, 80, 120), CheckedBorder = new Color(80, 140, 200), IconFill = new Color(70, 90, 120),
                IconLine = new Color(220, 225, 235), DisabledLine = new Color(100, 100, 100),
            };
        }
    }

    /// <summary>
    /// A panel of buttons, one per shape tool, as PowerPoint's shapes gallery: a click on a button starts drawing that
    /// shape in the axes (<see cref="ShapeLayer.Tool"/>); the button of the tool in use stays lit until the shape is
    /// drawn. A double click keeps the tool for several shapes (<see cref="ShapeLayer.KeepTool"/>), as Office's "Lock
    /// Drawing Mode"; a click on the lit button, or Esc, goes back to selecting. Undo, redo and delete buttons follow
    /// the tools. Each button tells its name when the mouse rests on it.
    /// </summary>
    public class ShapeToolbar : Control, ISkiaRenderable, IInputElement, IHoverable, IDesiredSize
    {
        private sealed class Item
        {
            public ShapeTool? Tool;
            public ShapeToolDefinition Own;   // with Tool = Custom
            public ShapeToolbarCommand? Command;
            public bool GroupStart;
        }

        private readonly List<Item> items = new List<Item>();
        private int hover = -1, pressed = -1;
        private DateTime lastClick;
        private int lastClickIndex = -1;

        /// <summary>Every tool, in PowerPoint's order: lines, rectangles, basic shapes, block arrows, callouts.</summary>
        public static readonly ShapeTool[] AllTools =
        {
            ShapeTool.Select,
            ShapeTool.Line, ShapeTool.Arrow, ShapeTool.DoubleArrow, ShapeTool.Elbow, ShapeTool.Curve, ShapeTool.Freeform, ShapeTool.Scribble,
            ShapeTool.Rectangle, ShapeTool.RoundedRectangle,
            ShapeTool.TextBox, ShapeTool.Ellipse, ShapeTool.Triangle, ShapeTool.RightTriangle, ShapeTool.Parallelogram, ShapeTool.Trapezoid,
            ShapeTool.Diamond, ShapeTool.Pentagon, ShapeTool.Hexagon, ShapeTool.Octagon, ShapeTool.Star, ShapeTool.Arc, ShapeTool.Pie,
            ShapeTool.BlockArrow, ShapeTool.Callout,
        };

        /// <summary>A panel for <paramref name="layer"/> with <paramref name="tools"/> (none given: <see cref="AllTools"/>, and those of <see cref="ShapeRegistry.Tools"/>).</summary>
        public ShapeToolbar(ShapeLayer layer, params ShapeTool[] tools)
        {
            Layer = layer ?? throw new ArgumentNullException(nameof(layer));
            foreach (ShapeTool t in tools == null || tools.Length == 0 ? AllTools : tools)
                items.Add(new Item { Tool = t, GroupStart = t == ShapeTool.Line || t == ShapeTool.Rectangle || t == ShapeTool.TextBox || t == ShapeTool.BlockArrow });
            if (tools == null || tools.Length == 0)
            {
                bool first = true;
                foreach (ShapeToolDefinition own in ShapeRegistry.Tools)
                {
                    items.Add(new Item { Tool = ShapeTool.Custom, Own = own, GroupStart = first || own.StartsGroup });
                    first = false;
                }
            }
            ShowCommands = true;
        }

        /// <summary>Adds the button of a tool of the application's own after the others.</summary>
        public void AddTool(ShapeToolDefinition tool)
        {
            if (tool == null) throw new ArgumentNullException(nameof(tool));
            int last = items.FindLastIndex(i => i.Tool.HasValue);
            items.Insert(last + 1, new Item { Tool = ShapeTool.Custom, Own = tool, GroupStart = tool.StartsGroup || last >= 0 && items[last].Own == null });
            Invalidate();
        }

        /// <summary>The tools of the application's own, in the order of their buttons.</summary>
        public IReadOnlyList<ShapeToolDefinition> CustomTools { get { return items.Where(i => i.Own != null).Select(i => i.Own).ToList(); } }

        /// <summary>
        /// Puts a panel of every tool in the top left corner of the data area of <paramref name="axes"/> (as a column of
        /// <paramref name="columns"/> buttons across) and returns it.
        /// </summary>
        public static ShapeToolbar AddTo(Axes2D axes, int columns = 3)
        {
            if (axes == null) throw new ArgumentNullException(nameof(axes));
            var toolbar = new ShapeToolbar(axes.Shapes) { Columns = columns };
            axes.AddHosted(toolbar, new DataAreaCorner(axes, 6));
            return toolbar;
        }

        /// <summary>The same with <paramref name="tools"/> only (none given: every tool).</summary>
        public static ShapeToolbar AddTo(Axes2D axes, int columns, params ShapeTool[] tools)
        {
            if (axes == null) throw new ArgumentNullException(nameof(axes));
            var toolbar = new ShapeToolbar(axes.Shapes, tools) { Columns = columns };
            axes.AddHosted(toolbar, new DataAreaCorner(axes, 6));
            return toolbar;
        }

        /// <summary>The shapes it draws in.</summary>
        public ShapeLayer Layer { get; private set; }

        /// <summary>The library's tools, in the order of the buttons (see <see cref="CustomTools"/> for the others).</summary>
        public IReadOnlyList<ShapeTool> Tools { get { return items.Where(i => i.Tool.HasValue && i.Own == null).Select(i => i.Tool.Value).ToList(); } }

        /// <summary>Shows the undo, redo and delete buttons after the tools (true by default).</summary>
        public bool ShowCommands
        {
            get { return showCommands; }
            set
            {
                showCommands = value;
                Invalidate();
                items.RemoveAll(i => i.Command.HasValue);
                if (!value) return;
                items.Add(new Item { Command = ShapeToolbarCommand.Undo, GroupStart = true });
                items.Add(new Item { Command = ShapeToolbarCommand.Redo });
                items.Add(new Item { Command = ShapeToolbarCommand.Delete });
            }
        }

        private bool showCommands;

        /// <summary>Vertical (default): <see cref="Columns"/> buttons across, as many rows as needed. Horizontal: <see cref="Columns"/> rows.</summary>
        public Orientation Orientation { get { return orientation; } set { SetProperty(ref orientation, value); } }
        private Orientation orientation = Orientation.Vertical;

        /// <summary>Buttons across a vertical panel (rows of a horizontal one); 3 by default.</summary>
        public int Columns { get { return columnsValue; } set { SetProperty(ref columnsValue, value); } }
        private int columnsValue = 3;

        /// <summary>Side of a button, in pixels.</summary>
        public float ButtonSize { get { return buttonSize; } set { SetProperty(ref buttonSize, value); } }
        private float buttonSize = 28;

        /// <summary>Space around the buttons, in pixels.</summary>
        public float Padding { get { return padding; } set { SetProperty(ref padding, value); } }
        private float padding = 5;

        /// <summary>How the panel looks.</summary>
        public ShapeToolbarStyle Style { get { return styleValue; } set { SetProperty(ref styleValue, value); } }
        private ShapeToolbarStyle styleValue = ShapeToolbarStyle.Light();

        /// <summary>The button of a tool was clicked: the tool in use (for one of the application's own <see cref="ShapeTool.Custom"/>, and <see cref="ShapeLayer.CustomTool"/> says which).</summary>
        public event EventHandler<ShapeTool> ToolChosen;

        #region layout

        // the cell of each item, a gap before each group but the first
        private List<SKRect> Cells(PixelRect r)
        {
            var cells = new List<SKRect>();
            int across = Math.Max(1, Columns);
            float gap = 4, s = ButtonSize;
            float along = 0;
            int slot = 0;
            for (int i = 0; i < items.Count; i++)
            {
                if (items[i].GroupStart && i > 0)
                {
                    // a group starts on a new line, after a gap
                    if (slot > 0) { along += s; slot = 0; }
                    along += gap;
                }
                float a = along, b = slot * s;
                cells.Add(Orientation == Orientation.Vertical
                    ? SKRect.Create(r.Left + Padding + b, r.Top + Padding + a, s, s)
                    : SKRect.Create(r.Left + Padding + a, r.Top + Padding + b, s, s));
                slot++;
                if (slot == across) { slot = 0; along += s; }
            }
            return cells;
        }

        /// <inheritdoc/>
        public ScottPlot.PixelSize DesiredSize
        {
            get
            {
                List<SKRect> cells = Cells(new PixelRect(0, 0, 0, 0));
                float right = cells.Count == 0 ? 0 : cells.Max(c => c.Right), bottom = cells.Count == 0 ? 0 : cells.Max(c => c.Bottom);
                return new ScottPlot.PixelSize(right + Padding, bottom + Padding);
            }
        }

        private readonly Dictionary<ShapeTool, IconSource> toolIcons = new Dictionary<ShapeTool, IconSource>();
        private readonly Dictionary<ShapeToolbarCommand, IconSource> commandIcons = new Dictionary<ShapeToolbarCommand, IconSource>();

        /// <summary>
        /// Shows <paramref name="icon"/> (an SVG, an image or a drawing; see <see cref="IconSource"/>) on the button of
        /// <paramref name="tool"/> instead of the drawn shape; null goes back to the drawn shape. The icon takes the
        /// style's <see cref="ShapeToolbarStyle.IconLine"/> color where its SVG says <c>currentColor</c>.
        /// </summary>
        public void SetIcon(ShapeTool tool, IconSource icon)
        {
            if (icon == null) toolIcons.Remove(tool); else toolIcons[tool] = icon;
        }

        /// <summary>Shows <paramref name="icon"/> on the button of <paramref name="command"/> (null: the drawn one).</summary>
        public void SetIcon(ShapeToolbarCommand command, IconSource icon)
        {
            if (icon == null) commandIcons.Remove(command); else commandIcons[command] = icon;
        }

        /// <summary>Where the button of <paramref name="tool"/> is, in figure pixels, as last laid out (empty if it has none).</summary>
        public PixelRect ButtonRect(ShapeTool tool)
        {
            List<SKRect> cells = Cells(LastRect);
            for (int i = 0; i < items.Count; i++)
                if (items[i].Tool == tool) return new PixelRect(cells[i].Left, cells[i].Right, cells[i].Bottom, cells[i].Top);
            return new PixelRect(0, 0, 0, 0);
        }

        /// <summary>Where the button of a tool of the application's own is, in figure pixels, as last laid out (empty if it has none).</summary>
        public PixelRect ButtonRect(ShapeToolDefinition tool)
        {
            List<SKRect> cells = Cells(LastRect);
            for (int i = 0; i < items.Count; i++)
                if (tool != null && items[i].Own == tool) return new PixelRect(cells[i].Left, cells[i].Right, cells[i].Bottom, cells[i].Top);
            return new PixelRect(0, 0, 0, 0);
        }

        // whether its tool is the one in use
        private bool InUse(Item item) { return item.Tool.HasValue && Layer.Tool == item.Tool.Value && (item.Own == null || item.Own == Layer.CustomTool); }

        private void Use(Item item)
        {
            if (item.Own != null) Layer.CustomTool = item.Own;
            else Layer.Tool = item.Tool.Value;
        }

        private int ItemAt(Pixel p)
        {
            List<SKRect> cells = Cells(LastRect);
            for (int i = 0; i < cells.Count; i++) if (cells[i].Contains(p.X, p.Y)) return i;
            return -1;
        }

        #endregion

        #region input

        InputResult IInputElement.Execute(UserInputProcessor input, IUserAction action)
        {
            if (!IsEnabled) return InputResult.None;
            var mouse = action as IMouseAction;
            var button = mouse as IMouseButtonAction;
            if (button != null && button.Button == MouseButton.Left)
            {
                if (button.IsPressed) { pressed = ItemAt(button.Pixel); return InputResult.Primary; }
                int at = ItemAt(button.Pixel);
                if (pressed >= 0 && at == pressed) Click(at);
                pressed = -1;
                return InputResult.Done;
            }
            if (pressed >= 0) return InputResult.Primary;
            if (mouse is MouseMove)
            {
                input.Cursor = FigureCursor.Default;
                int at = ItemAt(mouse.Pixel);
                if (at == hover) return InputResult.Consumed;
                hover = at;
                Invalidate();   // only its own look changed
                return InputResult.Consumed;
            }
            // a click elsewhere on the panel (or the wheel) does not reach the axes below it
            return mouse != null ? InputResult.Consumed : InputResult.None;
        }

        private void Click(int index)
        {
            Item item = items[index];
            bool twice = index == lastClickIndex && (DateTime.Now - lastClick).TotalMilliseconds < 500;
            lastClick = DateTime.Now;
            lastClickIndex = index;
            if (item.Command.HasValue)
            {
                switch (item.Command.Value)
                {
                    case ShapeToolbarCommand.Undo: Layer.Undo(); break;
                    case ShapeToolbarCommand.Redo: Layer.Redo(); break;
                    case ShapeToolbarCommand.Delete: Layer.DeleteSelection(); break;
                }
                return;
            }
            ShapeTool tool = item.Tool.Value;
            if (twice && tool != ShapeTool.Select)
            {
                // a double click locks the tool, for several shapes in a row
                Use(item);
                Layer.KeepTool = true;
            }
            else if (InUse(item) && tool != ShapeTool.Select)
            {
                Layer.Tool = ShapeTool.Select;
                Layer.KeepTool = false;
            }
            else
            {
                Use(item);
                Layer.KeepTool = false;
            }
            if (Layer.Mode != ShapeLayerMode.Edit) Layer.Mode = ShapeLayerMode.Edit;
            EventHandler<ShapeTool> handler = ToolChosen;
            if (handler != null) handler(this, Layer.Tool);
        }

        void IHoverable.OnPointerEntered(ItemPointerEventArgs e) { }

        void IHoverable.OnPointerExited(ItemPointerEventArgs e) { hover = -1; }

        /// <inheritdoc/>
        protected internal override void OnAdded()
        {
            base.OnAdded();
            Figure.Tooltips().Set(this, () => hover >= 0 && hover < items.Count ? NameOf(items[hover]) : null);
        }

        private string NameOf(Item item)
        {
            if (item.Command.HasValue)
            {
                switch (item.Command.Value)
                {
                    case ShapeToolbarCommand.Undo: return Localization.Get("Undo (Ctrl+Z)");
                    case ShapeToolbarCommand.Redo: return Localization.Get("Redo (Ctrl+Y)");
                    default: return Localization.Get("Delete");
                }
            }
            if (item.Own != null) return InUse(item) && Layer.KeepTool ? Localization.Format("{0} (locked)", item.Own.Name) : item.Own.Name;
            string name = item.Tool.Value.ToString();
            var words = new System.Text.StringBuilder();
            for (int i = 0; i < name.Length; i++)
            {
                if (i > 0 && char.IsUpper(name[i])) words.Append(' ').Append(char.ToLowerInvariant(name[i]));
                else words.Append(name[i]);
            }
            if (item.Tool.Value == ShapeTool.Select) return Localization.Get("Select");
            string shown = Localization.Get(words.ToString());
            return Layer.Tool == item.Tool && Layer.KeepTool ? Localization.Format("{0} (locked)", shown) : shown;
        }

        #endregion

        #region drawing

        /// <inheritdoc/>
        public void Render(SKCanvas canvas, PixelRect rect, SkiaRenderOptions options)
        {
            ShapeToolbarStyle st = Style;
            var panel = new SKRect(rect.Left, rect.Top, rect.Right, rect.Bottom);
            if (st.ShadowColor.A > 0)
                using (var shadow = new SKPaint { Color = Sk(st.ShadowColor), IsAntialias = true, MaskFilter = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, 3) })
                    canvas.DrawRoundRect(SKRect.Create(panel.Left, panel.Top + 1.5f, panel.Width, panel.Height), st.CornerRadius, st.CornerRadius, shadow);
            using (var fill = new SKPaint { Color = Sk(st.Background), IsAntialias = true })
                canvas.DrawRoundRect(panel, st.CornerRadius, st.CornerRadius, fill);
            using (var border = new SKPaint { Color = Sk(st.BorderColor), IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 1 })
                canvas.DrawRoundRect(panel, st.CornerRadius, st.CornerRadius, border);

            List<SKRect> cells = Cells(rect);
            for (int i = 0; i < items.Count; i++)
            {
                SKRect c = cells[i];
                Item item = items[i];
                bool on = InUse(item);
                var cell = SKRect.Create(c.Left + 1, c.Top + 1, c.Width - 2, c.Height - 2);
                if (on)
                {
                    using (var p = new SKPaint { Color = Sk(st.CheckedFill), IsAntialias = true }) canvas.DrawRoundRect(cell, 3, 3, p);
                    using (var p = new SKPaint { Color = Sk(st.CheckedBorder), IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = Layer.KeepTool ? 2 : 1 })
                        canvas.DrawRoundRect(cell, 3, 3, p);
                }
                else if ((i == hover || i == pressed) && IsEnabled && !options.Export)
                    using (var p = new SKPaint { Color = Sk(st.HoverFill), IsAntialias = true }) canvas.DrawRoundRect(cell, 3, 3, p);
                bool enabled = IsEnabled && (!item.Command.HasValue || CommandEnabled(item.Command.Value));
                var icon = SKRect.Inflate(c, -6, -6);
                IconSource custom;
                if (item.Own != null)
                {
                    if (item.Own.Icon != null) item.Own.Icon.Draw(canvas, icon, enabled ? st.IconLine : st.DisabledLine, enabled);
                    else DrawOwnIcon(canvas, item.Own, icon, st, enabled);
                    continue;
                }
                if (item.Tool.HasValue && toolIcons.TryGetValue(item.Tool.Value, out custom)
                    || item.Command.HasValue && commandIcons.TryGetValue(item.Command.Value, out custom))
                    custom.Draw(canvas, icon, enabled ? st.IconLine : st.DisabledLine, enabled);
                else if (item.Tool.HasValue) DrawToolIcon(canvas, item.Tool.Value, icon, st, enabled);
                else DrawCommandIcon(canvas, item.Command.Value, icon, enabled ? st.IconLine : st.DisabledLine);
            }
        }

        private bool CommandEnabled(ShapeToolbarCommand command)
        {
            switch (command)
            {
                case ShapeToolbarCommand.Undo: return Layer.CanUndo;
                case ShapeToolbarCommand.Redo: return Layer.CanRedo;
                default: return Layer.Selection.Count > 0;
            }
        }

        private static SKColor Sk(Color c) { return new SKColor(c.R, c.G, c.B, c.A); }

        private static SKPaint Line(Color c, float width = 1.3f)
        {
            return new SKPaint { Color = Sk(c), IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = width, StrokeJoin = SKStrokeJoin.Round, StrokeCap = SKStrokeCap.Round };
        }

        private static void DrawOwnIcon(SKCanvas canvas, ShapeToolDefinition tool, SKRect r, ShapeToolbarStyle st, bool enabled)
        {
            Shape2D shape = tool.CreateShape();
            using (SKPaint line = Line(enabled ? st.IconLine : st.DisabledLine))
            using (var fill = new SKPaint { Color = Sk(st.IconFill), IsAntialias = true })
            using (var path = new SKPath())
            {
                shape.AddOutline(path, r.Width / 2, r.Height / 2);
                path.Offset(r.MidX, r.MidY);
                if (shape is LineShape) path.Transform(SKMatrix.CreateRotationDegrees(-45, r.MidX, r.MidY));
                else if (shape.FillStyle.IsVisible) canvas.DrawPath(path, fill);
                canvas.DrawPath(path, line);
            }
        }

        // each tool's button shows the shape itself, drawn by its own geometry
        private static void DrawToolIcon(SKCanvas canvas, ShapeTool tool, SKRect r, ShapeToolbarStyle st, bool enabled)
        {
            Color ink = enabled ? st.IconLine : st.DisabledLine;
            using (SKPaint line = Line(ink))
            using (var fill = new SKPaint { Color = Sk(st.IconFill), IsAntialias = true })
            using (var path = new SKPath())
            {
                switch (tool)
                {
                    case ShapeTool.Select:
                        path.MoveTo(r.Left + 3, r.Top);
                        path.LineTo(r.Left + 3, r.Bottom - 2);
                        path.LineTo(r.Left + 7, r.Bottom - 6);
                        path.LineTo(r.Left + 10, r.Bottom);
                        path.LineTo(r.Left + 12.5f, r.Bottom - 1);
                        path.LineTo(r.Left + 9.5f, r.Bottom - 7);
                        path.LineTo(r.Left + 14, r.Bottom - 7);
                        path.Close();
                        using (var white = new SKPaint { Color = Sk(st.Background), IsAntialias = true }) canvas.DrawPath(path, white);
                        canvas.DrawPath(path, line);
                        return;
                    case ShapeTool.Line:
                    case ShapeTool.Arrow:
                    case ShapeTool.DoubleArrow:
                        canvas.DrawLine(r.Left + 1, r.Bottom - 1, r.Right - 1, r.Top + 1, line);
                        if (tool != ShapeTool.Line) Head(canvas, new SKPoint(r.Right - 1, r.Top + 1), new SKPoint(r.Left, r.Bottom), ink);
                        if (tool == ShapeTool.DoubleArrow) Head(canvas, new SKPoint(r.Left + 1, r.Bottom - 1), new SKPoint(r.Right, r.Top), ink);
                        return;
                    case ShapeTool.Elbow:
                        path.MoveTo(r.Left, r.Top + 2);
                        path.LineTo(r.MidX, r.Top + 2);
                        path.LineTo(r.MidX, r.Bottom - 2);
                        path.LineTo(r.Right - 1, r.Bottom - 2);
                        canvas.DrawPath(path, line);
                        Head(canvas, new SKPoint(r.Right, r.Bottom - 2), new SKPoint(r.MidX, r.Bottom - 2), ink);
                        return;
                    case ShapeTool.Curve:
                        path.MoveTo(r.Left, r.Bottom - 2);
                        path.CubicTo(r.Left + r.Width * 0.3f, r.Top - 4, r.Left + r.Width * 0.55f, r.Bottom + 4, r.Right, r.Top + 2);
                        canvas.DrawPath(path, line);
                        return;
                    case ShapeTool.Freeform:
                        path.MoveTo(r.Left + 2, r.Bottom);
                        path.LineTo(r.Left, r.Top + 5);
                        path.LineTo(r.MidX - 1, r.Top + 1);
                        path.LineTo(r.Right, r.Top + 6);
                        path.LineTo(r.Right - 3, r.Bottom - 3);
                        path.Close();
                        canvas.DrawPath(path, fill);
                        canvas.DrawPath(path, line);
                        return;
                    case ShapeTool.Scribble:
                        path.MoveTo(r.Left, r.MidY + 2);
                        path.CubicTo(r.Left + 3, r.Top - 2, r.Left + 7, r.Bottom + 2, r.MidX, r.MidY);
                        path.CubicTo(r.MidX + 3, r.Top - 3, r.Right, r.Top, r.Right - 2, r.Bottom - 1);
                        canvas.DrawPath(path, line);
                        return;
                    case ShapeTool.TextBox:
                        using (SKPaint dash = Line(ink, 1))
                        {
                            dash.PathEffect = SKPathEffect.CreateDash(new float[] { 2, 2 }, 0);
                            canvas.DrawRect(r, dash);
                        }
                        using (SKPaint text = ControlPainter.Text(null, r.Height * 0.8f, true, ink, SKTextAlign.Center))
                            ControlPainter.DrawTextMiddle(canvas, "A", r.MidX, r.MidY, text);
                        return;
                }
                if (tool == ShapeTool.Arc)
                {
                    path.AddArc(SKRect.Inflate(r, -1, -1), 160, 220);
                    canvas.DrawPath(path, line);
                    return;
                }
                // a shape of the gallery: its own outline, with its default adjustments
                Shape2D shape = ShapeLayer.NewShape(tool);
                float hw = r.Width / 2, hh = r.Height / 2;
                if (tool == ShapeTool.Rectangle || tool == ShapeTool.RoundedRectangle || tool == ShapeTool.BlockArrow || tool == ShapeTool.Callout || tool == ShapeTool.Parallelogram || tool == ShapeTool.Trapezoid)
                    hh *= 0.75f;   // these look like themselves wider than tall
                if (tool == ShapeTool.Callout) hh *= 0.85f;
                shape.AddOutline(path, hw, tool == ShapeTool.Callout ? hh * 0.8f : hh);
                path.Offset(r.MidX, tool == ShapeTool.Callout ? r.MidY - 2 : r.MidY);
                if (shape.FillStyle.IsVisible) canvas.DrawPath(path, fill);
                canvas.DrawPath(path, line);
            }
        }

        private static void Head(SKCanvas canvas, SKPoint tip, SKPoint from, Color color)
        {
            float dx = tip.X - from.X, dy = tip.Y - from.Y, d = (float)Math.Sqrt(dx * dx + dy * dy), size = 5;
            if (d < 1e-3f) return;
            float ux = dx / d, uy = dy / d;
            using (var path = new SKPath())
            using (var fill = new SKPaint { Color = Sk(color), IsAntialias = true })
            {
                path.MoveTo(tip);
                path.LineTo(tip.X - ux * size - uy * size * 0.55f, tip.Y - uy * size + ux * size * 0.55f);
                path.LineTo(tip.X - ux * size + uy * size * 0.55f, tip.Y - uy * size - ux * size * 0.55f);
                path.Close();
                canvas.DrawPath(path, fill);
            }
        }

        private static void DrawCommandIcon(SKCanvas canvas, ShapeToolbarCommand command, SKRect r, Color ink)
        {
            using (SKPaint line = Line(ink, 1.5f))
            using (var path = new SKPath())
            {
                if (command == ShapeToolbarCommand.Delete)
                {
                    float k = 3;
                    canvas.DrawLine(r.Left + k, r.Top + k, r.Right - k, r.Bottom - k, line);
                    canvas.DrawLine(r.Right - k, r.Top + k, r.Left + k, r.Bottom - k, line);
                    return;
                }
                bool undo = command == ShapeToolbarCommand.Undo;
                // a curved arrow, back (left) for undo and forward for redo
                var arc = SKRect.Create(r.Left + 2, r.Top + 3, r.Width - 4, r.Height - 2);
                path.AddArc(arc, undo ? 200 : -20, undo ? 140 : -140);
                canvas.DrawPath(path, line);
                double a = (undo ? 200 : -20) * Math.PI / 180;
                var tip = new SKPoint(arc.MidX + arc.Width / 2 * (float)Math.Cos(a), arc.MidY + arc.Height / 2 * (float)Math.Sin(a));
                Head(canvas, new SKPoint(tip.X + (undo ? -1 : 1), tip.Y + 2.5f), new SKPoint(tip.X + (undo ? 1 : -1), tip.Y - 3), ink);
            }
        }

        #endregion
    }

    /// <summary>The top left (or right) corner of an axes' data area, at the element's size, inside by a margin.</summary>
    internal sealed class DataAreaCorner : Placement
    {
        private readonly Axes2D axes;
        private readonly float margin;
        private readonly bool right;

        public DataAreaCorner(Axes2D axes, float margin, bool right = false) { this.axes = axes; this.margin = margin; this.right = right; }

        public override FigureElement Host { get { return axes; } }

        public override PixelRect Resolve(PixelRect area, Func<FigureElement, PixelRect> rectOf) { return ResolveFor(null, area, rectOf); }

        public override PixelRect ResolveFor(FigureElement element, PixelRect area, Func<FigureElement, PixelRect> rectOf)
        {
            PixelRect data = axes.DataAreaIn(rectOf != null ? rectOf(axes) : axes.LastRect);
            var sized = element as IDesiredSize;
            ScottPlot.PixelSize size = sized != null ? sized.DesiredSize : new ScottPlot.PixelSize(60, 200);
            float left = right ? data.Right - margin - size.Width : data.Left + margin, top = data.Top + margin;
            return new PixelRect(left, left + size.Width, top + size.Height, top);
        }
    }
}
