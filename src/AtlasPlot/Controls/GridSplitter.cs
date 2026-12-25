using System;
using AtlasPlot.Interactivity;
using AtlasPlot.Interactivity.UserActions;
using AtlasPlot.Skia;
using SkiaSharp;
using Color = ScottPlot.Color;
using Pixel = ScottPlot.Pixel;
using PixelRect = ScottPlot.PixelRect;
using PixelSize = ScottPlot.PixelSize;

namespace AtlasPlot.Controls
{
    /// <summary>A displacement, in pixels.</summary>
    public struct Vector
    {
        /// <summary>A displacement of <paramref name="x"/> to the right and <paramref name="y"/> down.</summary>
        public Vector(double x, double y) : this() { X = x; Y = y; }

        /// <summary>To the right.</summary>
        public double X { get; private set; }

        /// <summary>Down.</summary>
        public double Y { get; private set; }

        /// <inheritdoc/>
        public override string ToString() { return X + ", " + Y; }
    }

    /// <summary>The arguments of the drag events of a <see cref="Thumb"/>.</summary>
    public class VectorEventArgs : RoutedEventArgs
    {
        /// <summary>Arguments of <paramref name="routedEvent"/>, raised on <paramref name="source"/>.</summary>
        public VectorEventArgs(RoutedEvent routedEvent, FigureElement source, Vector vector) : base(routedEvent, source) { Vector = vector; }

        /// <summary>
        /// Where the pointer is from where the drag started (<see cref="Thumb.DragDelta"/>, <see cref="Thumb.DragCompleted"/>),
        /// or where in the thumb it started (<see cref="Thumb.DragStarted"/>).
        /// </summary>
        public Vector Vector { get; private set; }
    }

    /// <summary>
    /// A control the mouse drags, as Avalonia's Thumb: <see cref="DragStarted"/>, <see cref="DragDelta"/> on each move
    /// (from where the drag started) and <see cref="DragCompleted"/>. A control of your own derives from it to be dragged
    /// (a splitter, a resize grip); Esc stops the drag (<see cref="CancelDrag"/>).
    /// </summary>
    public class Thumb : Control, ISkiaRenderable, IInputElement, IHoverable, IDesiredSize
    {
        private Pixel start;

        /// <summary>The drag started.</summary>
        public static readonly RoutedEvent<VectorEventArgs> DragStartedEvent = new RoutedEvent<VectorEventArgs>("DragStarted", typeof(Thumb));

        /// <summary>The pointer moved during the drag.</summary>
        public static readonly RoutedEvent<VectorEventArgs> DragDeltaEvent = new RoutedEvent<VectorEventArgs>("DragDelta", typeof(Thumb));

        /// <summary>The drag ended.</summary>
        public static readonly RoutedEvent<VectorEventArgs> DragCompletedEvent = new RoutedEvent<VectorEventArgs>("DragCompleted", typeof(Thumb));

        /// <summary>The drag started.</summary>
        public event EventHandler<VectorEventArgs> DragStarted
        {
            add { AddHandler(DragStartedEvent, value); }
            remove { RemoveHandler(DragStartedEvent, value); }
        }

        /// <summary>The pointer moved during the drag: <see cref="VectorEventArgs.Vector"/> is where it is from where the drag started.</summary>
        public event EventHandler<VectorEventArgs> DragDelta
        {
            add { AddHandler(DragDeltaEvent, value); }
            remove { RemoveHandler(DragDeltaEvent, value); }
        }

        /// <summary>The drag ended (the button went up, or Esc).</summary>
        public event EventHandler<VectorEventArgs> DragCompleted
        {
            add { AddHandler(DragCompletedEvent, value); }
            remove { RemoveHandler(DragCompletedEvent, value); }
        }

        /// <summary>The color of the thumb.</summary>
        public virtual Color Background { get { return background; } set { SetProperty(ref background, value); } }
        private Color background = new Color(209, 209, 209);

        /// <summary>True while the mouse drags it.</summary>
        public bool IsDragging { get; private set; }

        /// <summary>True while the mouse is over it.</summary>
        public bool IsPointerOver { get; private set; }

        /// <summary>The size it wants: 6 × 6 pixels (or <see cref="FigureElement.Width"/> and <see cref="FigureElement.Height"/>).</summary>
        public virtual PixelSize DesiredSize { get { return new PixelSize(6, 6); } }

        /// <summary>The cursor over it (the default arrow).</summary>
        protected virtual FigureCursor Cursor { get { return FigureCursor.Default; } }

        /// <summary>The drag started: <paramref name="e"/>'s vector is where in the thumb.</summary>
        protected virtual void OnDragStarted(VectorEventArgs e) { }

        /// <summary>The pointer moved: <paramref name="e"/>'s vector is where it is from where the drag started.</summary>
        protected virtual void OnDragDelta(VectorEventArgs e) { }

        /// <summary>The drag ended.</summary>
        protected virtual void OnDragCompleted(VectorEventArgs e) { }

        /// <summary>The drag was stopped with Esc, before <see cref="OnDragCompleted"/>: undo what it did.</summary>
        protected virtual void OnDragCanceled() { }

        /// <summary>Stops the drag (as Esc does): <see cref="OnDragCanceled"/>, then <see cref="DragCompleted"/>.</summary>
        public void CancelDrag()
        {
            if (!IsDragging) return;
            IsDragging = false;
            OnDragCanceled();
            Raise(DragCompletedEvent, new Vector(0, 0), OnDragCompleted);
            Invalidate();
        }

        private void Raise(RoutedEvent<VectorEventArgs> kind, Vector vector, Action<VectorEventArgs> own)
        {
            var e = new VectorEventArgs(kind, this, vector);
            RaiseEvent(e);
            own(e);
        }

        InputResult IInputElement.Execute(UserInputProcessor input, IUserAction action)
        {
            if (!IsEnabled) return InputResult.None;
            var key = action as KeyDown;
            if (key != null && IsDragging && key.Key.Equals(Key.Escape)) { CancelDrag(); return InputResult.Done; }
            if (key != null) return KeyDown(key.Key) ? InputResult.Done : InputResult.None;
            var button = action as IMouseButtonAction;
            if (button != null && button.Button == MouseButton.Left)
            {
                if (button.IsPressed)
                {
                    start = button.Pixel;
                    IsDragging = true;
                    Raise(DragStartedEvent, new Vector(start.X - LastRect.Left, start.Y - LastRect.Top), OnDragStarted);
                    Invalidate();
                    return InputResult.Primary;
                }
                if (!IsDragging) return InputResult.None;
                IsDragging = false;
                Raise(DragCompletedEvent, new Vector(button.Pixel.X - start.X, button.Pixel.Y - start.Y), OnDragCompleted);
                Invalidate();
                return InputResult.Done;
            }
            var move = action as MouseMove;
            if (move != null)
            {
                if (Cursor != FigureCursor.Default) input.Cursor = Cursor;
                if (!IsDragging) return InputResult.Consumed;
                Raise(DragDeltaEvent, new Vector(move.Pixel.X - start.X, move.Pixel.Y - start.Y), OnDragDelta);
                return InputResult.Held;
            }
            return IsDragging ? InputResult.Held : InputResult.None;
        }

        /// <summary>A key went down while it has the keyboard; true if it used the key.</summary>
        protected virtual bool KeyDown(Key key) { return false; }

        void IHoverable.OnPointerEntered(ItemPointerEventArgs e) { IsPointerOver = true; }

        void IHoverable.OnPointerExited(ItemPointerEventArgs e)
        {
            IsPointerOver = false;
            if (Cursor != FigureCursor.Default && !IsDragging && Figure != null) Figure.Input.Cursor = FigureCursor.Default;
        }

        /// <summary>Draws the thumb: its <see cref="Background"/>, darker under the mouse and while dragged.</summary>
        public virtual void Render(SKCanvas canvas, PixelRect rect, SkiaRenderOptions options)
        {
            Color fill = Background;
            if (IsDragging) fill = Shade(fill, 0.75);
            else if (IsPointerOver) fill = Shade(fill, 0.87);
            using (SKPaint paint = ControlPainter.Fill(fill)) canvas.DrawRect(SKRect.Create(rect.Left, rect.Top, rect.Width, rect.Height), paint);
        }

        /// <summary>The color <paramref name="c"/> made darker by <paramref name="factor"/> (1: the same).</summary>
        protected static Color Shade(Color c, double factor)
        {
            return new Color((byte)(c.R * factor), (byte)(c.G * factor), (byte)(c.B * factor), c.A == 0 ? (byte)60 : c.A);
        }
    }

    /// <summary>What a <see cref="GridSplitter"/> resizes.</summary>
    public enum GridResizeDirection
    {
        /// <summary>By its alignment and its shape: columns when it is not stretched across them or is taller than wide.</summary>
        Auto,
        /// <summary>The columns beside it (it moves left and right).</summary>
        Columns,
        /// <summary>The rows above and below it (it moves up and down).</summary>
        Rows,
    }

    /// <summary>Which columns (or rows) a <see cref="GridSplitter"/> resizes, relative to its own.</summary>
    public enum GridResizeBehavior
    {
        /// <summary>By its alignment: left (or top) resizes the previous and its own, right (or bottom) its own and the next, else the previous and the next.</summary>
        BasedOnAlignment,
        /// <summary>Its own column and the next.</summary>
        CurrentAndNext,
        /// <summary>The previous column and its own.</summary>
        PreviousAndCurrent,
        /// <summary>The columns before and after its own (it has a column of its own).</summary>
        PreviousAndNext,
    }

    /// <summary>What a <see cref="GridSplitter"/> shows in its middle, to say that it can be dragged.</summary>
    public enum SplitterGrip
    {
        /// <summary>Nothing.</summary>
        None,
        /// <summary>Dots along the bar.</summary>
        Dots,
        /// <summary>Short lines across the bar.</summary>
        Lines,
        /// <summary>One line along the bar, as a handle.</summary>
        Bar,
    }

    /// <summary>
    /// The look of a <see cref="GridSplitter"/>: a line along a bar, with a grip in its middle. The mouse takes the whole bar,
    /// however thin the line is.
    /// </summary>
    public class SplitterStyle
    {
        /// <summary>The line.</summary>
        public Color LineColor { get; set; } = new Color(209, 209, 209);

        /// <summary>The line under the mouse; null: darker than <see cref="LineColor"/>.</summary>
        public Color? HoverLineColor { get; set; }

        /// <summary>The line while it is dragged; null: darker still.</summary>
        public Color? DragLineColor { get; set; }

        /// <summary>How thick the line is, in pixels; <see cref="float.NaN"/> (the default): the whole bar.</summary>
        public float LineThickness { get; set; } = float.NaN;

        /// <summary>How thick it is under the mouse and while it is dragged; <see cref="float.NaN"/> (the default): the same.</summary>
        public float HoverLineThickness { get; set; } = float.NaN;

        /// <summary>Solid, dashed, dotted…</summary>
        public ScottPlot.LinePattern LinePattern { get; set; } = ScottPlot.LinePattern.Solid;

        /// <summary>Space between the line and each end of the bar, in pixels.</summary>
        public float LineMargin { get; set; }

        /// <summary>How round the ends of a solid line are, in pixels.</summary>
        public float CornerRadius { get; set; }

        /// <summary>The bar behind the line (transparent: what is under it shows).</summary>
        public Color FillColor { get; set; } = new Color(0, 0, 0, 0);

        /// <summary>How thick the bar is in a column or a row whose size is Auto, in pixels; one of a fixed size has its own.</summary>
        public float Thickness { get; set; } = 6;

        /// <summary>What it shows in its middle.</summary>
        public SplitterGrip Grip { get; set; } = SplitterGrip.Dots;

        /// <summary>The grip; null: darker than the line.</summary>
        public Color? GripColor { get; set; }

        /// <summary>The thickness of the grip's dots or lines, in pixels.</summary>
        public float GripSize { get; set; } = 3;

        /// <summary>The length of the grip along the bar, in pixels.</summary>
        public float GripLength { get; set; } = 13;

        /// <summary>How many dots or lines the grip has.</summary>
        public int GripCount { get; set; } = 3;

        /// <summary>The line that shows where it goes, with <see cref="GridSplitter.ShowsPreview"/>.</summary>
        public Color PreviewColor { get; set; } = new Color(15, 108, 189, 150);

        /// <summary>A copy, to change without touching this one.</summary>
        public SplitterStyle Clone() { return (SplitterStyle)MemberwiseClone(); }

        /// <summary>A light gray bar with three dots.</summary>
        public static SplitterStyle Light() { return new SplitterStyle(); }

        /// <summary>A dark gray bar with three dots.</summary>
        public static SplitterStyle Dark()
        {
            return new SplitterStyle
            {
                LineColor = new Color(61, 61, 61),
                HoverLineColor = new Color(102, 102, 102),
                DragLineColor = new Color(92, 92, 92),
                GripColor = new Color(173, 173, 173),
                PreviewColor = new Color(71, 158, 245, 150),
            };
        }

        /// <summary>A line one pixel thick with no grip, that gets thicker and blue under the mouse.</summary>
        public static SplitterStyle Thin(Color? line = null, Color? hover = null)
        {
            Color over = hover ?? new Color(15, 108, 189);
            return new SplitterStyle
            {
                LineColor = line ?? new Color(209, 209, 209), HoverLineColor = over, DragLineColor = over,
                LineThickness = 1, HoverLineThickness = 3, Grip = SplitterGrip.None,
            };
        }
    }

    /// <summary>
    /// The bar between two columns (or rows) of a <see cref="Grid"/> that the mouse drags to resize them, as Avalonia's
    /// GridSplitter: put it in a column of its own (<c>ColumnDefinitions = "200,4,*"</c>) or at the edge of one. The two
    /// columns change size within their <see cref="ColumnDefinition.MinWidth"/> and <see cref="ColumnDefinition.MaxWidth"/>:
    /// two shares (*) stay shares, with other weights; a column in pixels gets its new width in pixels. The arrow keys move
    /// it when it has the keyboard, Esc undoes a drag, and with <see cref="ShowsPreview"/> a line shows where it goes until
    /// the button goes up.
    /// </summary>
    public class GridSplitter : Thumb
    {
        private Grid grid;
        private bool columns;
        private int first = -1, second = -1;
        private float startFirst, startSecond;
        private GridLength originalFirst, originalSecond;
        private float preview;      // with ShowsPreview: where the line is, from where it was
        private float previewInk;

        /// <summary>Columns, rows, or by its alignment and shape (the default).</summary>
        public GridResizeDirection ResizeDirection { get { return resizeDirection; } set { SetProperty(ref resizeDirection, value); } }
        private GridResizeDirection resizeDirection;

        /// <summary>Which columns (or rows) it resizes (by its alignment, by default).</summary>
        public GridResizeBehavior ResizeBehavior { get { return resizeBehavior; } set { SetProperty(ref resizeBehavior, value); } }
        private GridResizeBehavior resizeBehavior;

        /// <summary>True: a line shows where it goes during the drag, and the columns change when the button goes up.</summary>
        public bool ShowsPreview { get { return showsPreview; } set { SetProperty(ref showsPreview, value); } }
        private bool showsPreview;

        /// <summary>The steps it moves by when dragged, in pixels (1).</summary>
        public double DragIncrement { get { return dragIncrement; } set { SetProperty(ref dragIncrement, Math.Max(1, value)); } }
        private double dragIncrement = 1;

        /// <summary>How far an arrow key moves it, in pixels (10).</summary>
        public double KeyboardIncrement { get { return keyboardIncrement; } set { SetProperty(ref keyboardIncrement, value); } }
        private double keyboardIncrement = 10;

        /// <summary>The look: the line, its thickness, the grip. Set it, or change a <see cref="SplitterStyle.Clone"/> of a preset.</summary>
        public SplitterStyle Style
        {
            get { return style; }
            set { SetProperty(ref style, value ?? SplitterStyle.Light()); SetByHand("Style"); }
        }
        private SplitterStyle style = SplitterStyle.Light();

        /// <summary>The color of the line: <see cref="SplitterStyle.LineColor"/> of its <see cref="Style"/>.</summary>
        public override Color Background { get { return Style.LineColor; } set { SplitterStyle s = Style.Clone(); s.LineColor = value; Style = s; } }

        /// <summary>The color of the line shown with <see cref="ShowsPreview"/>: <see cref="SplitterStyle.PreviewColor"/> of its <see cref="Style"/>.</summary>
        public Color PreviewColor { get { return Style.PreviewColor; } set { SplitterStyle s = Style.Clone(); s.PreviewColor = value; Style = s; } }

        /// <summary>The size it wants: the <see cref="SplitterStyle.Thickness"/> of its <see cref="Style"/>, for a column or a row whose size is Auto.</summary>
        public override PixelSize DesiredSize { get { return new PixelSize(Style.Thickness, Style.Thickness); } }

        /// <inheritdoc/>
        protected override bool FocusableByDefault { get { return true; } }

        /// <summary>Columns or rows, once <see cref="GridResizeDirection.Auto"/> is decided.</summary>
        public GridResizeDirection ActualResizeDirection
        {
            get
            {
                if (ResizeDirection != GridResizeDirection.Auto) return ResizeDirection;
                if (HorizontalAlignment != HorizontalAlignment.Stretch) return GridResizeDirection.Columns;
                if (VerticalAlignment != VerticalAlignment.Stretch) return GridResizeDirection.Rows;
                return LastRect.Width <= LastRect.Height ? GridResizeDirection.Columns : GridResizeDirection.Rows;
            }
        }

        /// <summary>The columns (or rows) it resizes, once <see cref="GridResizeBehavior.BasedOnAlignment"/> is decided.</summary>
        public GridResizeBehavior ActualResizeBehavior
        {
            get
            {
                if (ResizeBehavior != GridResizeBehavior.BasedOnAlignment) return ResizeBehavior;
                bool byColumns = ActualResizeDirection == GridResizeDirection.Columns;
                int near = byColumns ? (int)HorizontalAlignment : (int)VerticalAlignment;
                if (near == (int)HorizontalAlignment.Left) return GridResizeBehavior.PreviousAndCurrent;   // Left and Top
                if (near == (int)HorizontalAlignment.Right) return GridResizeBehavior.CurrentAndNext;     // Right and Bottom
                return GridResizeBehavior.PreviousAndNext;
            }
        }

        /// <inheritdoc/>
        protected override FigureCursor Cursor
        {
            get { return ActualResizeDirection == GridResizeDirection.Columns ? FigureCursor.SizeWE : FigureCursor.SizeNS; }
        }

        /// <inheritdoc/>
        protected internal override float InkOverflow { get { return previewInk; } }

        // the two columns or rows it resizes, and their sizes now; false when it is not where it can resize anything
        private bool Begin()
        {
            grid = Parent as Grid;
            if (grid == null) return false;
            columns = ActualResizeDirection == GridResizeDirection.Columns;
            int own = columns ? Grid.GetColumn(this) : Grid.GetRow(this);
            switch (ActualResizeBehavior)
            {
                case GridResizeBehavior.CurrentAndNext: first = own; second = own + 1; break;
                case GridResizeBehavior.PreviousAndCurrent: first = own - 1; second = own; break;
                default: first = own - 1; second = own + 1; break;
            }
            int count = columns ? grid.ColumnDefinitions.Count : grid.RowDefinitions.Count;
            if (first < 0 || second >= count) { grid = null; return false; }
            float[] actual = grid.ActualLengths(!columns);
            startFirst = actual[first];
            startSecond = actual[second];
            originalFirst = Length(first);
            originalSecond = Length(second);
            preview = 0;
            return true;
        }

        private GridLength Length(int i) { return columns ? grid.ColumnDefinitions[i].Width : grid.RowDefinitions[i].Height; }

        private void SetLength(int i, GridLength length)
        {
            if (columns) grid.ColumnDefinitions[i].Width = length;
            else grid.RowDefinitions[i].Height = length;
        }

        private void Limits(int i, out float min, out float max)
        {
            if (columns) { min = (float)grid.ColumnDefinitions[i].MinWidth; max = (float)grid.ColumnDefinitions[i].MaxWidth; }
            else { min = (float)grid.RowDefinitions[i].MinHeight; max = (float)grid.RowDefinitions[i].MaxHeight; }
        }

        // how far it can move from where it started: both columns stay within their least and most sizes
        private float Clamp(float delta)
        {
            float min1, max1, min2, max2;
            Limits(first, out min1, out max1);
            Limits(second, out min2, out max2);
            float low = Math.Max(min1 - startFirst, startSecond - max2), high = Math.Min(max1 - startFirst, startSecond - min2);
            if (low > high) return 0;
            return Math.Max(low, Math.Min(high, delta));
        }

        // the columns as they are with the splitter moved by delta from where it started
        private void Apply(float delta)
        {
            float a = startFirst + delta, b = startSecond - delta;
            bool starA = originalFirst.GridUnitType == GridUnitType.Star, starB = originalSecond.GridUnitType == GridUnitType.Star;
            if (starA && starB)
            {
                // two shares stay shares: the same total weight, split as the new sizes
                double weight = originalFirst.Value + originalSecond.Value, total = Math.Max(1e-6, a + b);
                SetLength(first, new GridLength(weight * a / total, GridUnitType.Star));
                SetLength(second, new GridLength(weight * b / total, GridUnitType.Star));
            }
            else
            {
                // a share keeps its weight and takes what is left; a column in pixels (or Auto) gets its size in pixels
                SetLength(first, starA ? originalFirst : new GridLength(a));
                SetLength(second, starB ? originalSecond : new GridLength(b));
            }
            grid.Invalidate();
        }

        private float Step(double delta)
        {
            double step = DragIncrement;
            return (float)(Math.Round(delta / step) * step);
        }

        /// <inheritdoc/>
        protected override void OnDragStarted(VectorEventArgs e) { Begin(); }

        /// <inheritdoc/>
        protected override void OnDragDelta(VectorEventArgs e)
        {
            if (grid == null) return;
            float delta = Clamp(Step(columns ? e.Vector.X : e.Vector.Y));
            if (ShowsPreview)
            {
                preview = delta;
                previewInk = Math.Abs(delta) + 2;
                Invalidate();
            }
            else Apply(delta);
        }

        /// <inheritdoc/>
        protected override void OnDragCompleted(VectorEventArgs e)
        {
            // with the preview: where the button went up
            if (grid != null && ShowsPreview)
            {
                float delta = Clamp(Step(columns ? e.Vector.X : e.Vector.Y));
                if (delta != 0) Apply(delta);
            }
            preview = 0;
            previewInk = 0;
            grid = null;
            Invalidate();
        }

        /// <inheritdoc/>
        protected override void OnDragCanceled()
        {
            if (grid == null) return;
            SetLength(first, originalFirst);
            SetLength(second, originalSecond);
            grid.Invalidate();
            grid = null;
            preview = 0;
            previewInk = 0;
        }

        /// <inheritdoc/>
        protected override bool KeyDown(Key key)
        {
            bool byColumns = ActualResizeDirection == GridResizeDirection.Columns;
            int sign = byColumns ? (key.Equals(Key.Right) ? 1 : key.Equals(Key.Left) ? -1 : 0)
                                 : (key.Equals(Key.Down) ? 1 : key.Equals(Key.Up) ? -1 : 0);
            if (sign == 0 || IsDragging || !Begin()) return false;
            Apply(Clamp((float)(sign * KeyboardIncrement)));
            grid = null;
            return true;
        }

        /// <inheritdoc/>
        public override void Render(SKCanvas canvas, PixelRect rect, SkiaRenderOptions options)
        {
            SplitterStyle s = Style;
            bool vertical = ActualResizeDirection == GridResizeDirection.Columns;
            var bar = SKRect.Create(rect.Left, rect.Top, rect.Width, rect.Height);
            if (s.FillColor.A > 0)
                using (SKPaint fill = ControlPainter.Fill(s.FillColor)) canvas.DrawRect(bar, fill);

            bool over = IsPointerOver && !options.Vector, active = IsDragging || over;
            Color color = IsDragging ? s.DragLineColor ?? Shade(s.LineColor, 0.75) : over ? s.HoverLineColor ?? Shade(s.LineColor, 0.87) : s.LineColor;
            float across = vertical ? rect.Width : rect.Height;
            float thickness = active && !float.IsNaN(s.HoverLineThickness) ? s.HoverLineThickness : s.LineThickness;
            thickness = float.IsNaN(thickness) ? across : Math.Max(0, Math.Min(across, thickness));
            float inset = (across - thickness) / 2;
            // a thin line on whole pixels, so that it is sharp
            if (inset > 0) inset = (float)Math.Floor(inset);
            SKRect line = vertical ? SKRect.Create(rect.Left + inset, rect.Top + s.LineMargin, thickness, rect.Height - 2 * s.LineMargin)
                                   : SKRect.Create(rect.Left + s.LineMargin, rect.Top + inset, rect.Width - 2 * s.LineMargin, thickness);
            if (color.A > 0 && thickness > 0 && line.Width > 0 && line.Height > 0)
            {
                if (s.LinePattern.Equals(ScottPlot.LinePattern.Solid))
                    using (SKPaint paint = ControlPainter.Fill(color)) canvas.DrawRoundRect(line, s.CornerRadius, s.CornerRadius, paint);
                else
                    using (SKPaint paint = ControlPainter.Stroke(color, thickness))
                    using (SKPathEffect pattern = s.LinePattern.GetPathEffect())
                    {
                        paint.StrokeCap = SKStrokeCap.Butt;
                        paint.PathEffect = pattern;
                        if (vertical) canvas.DrawLine(line.MidX, line.Top, line.MidX, line.Bottom, paint);
                        else canvas.DrawLine(line.Left, line.MidY, line.Right, line.MidY, paint);
                    }
            }
            DrawGrip(canvas, bar, vertical, across);
            if (preview == 0) return;
            line = vertical ? SKRect.Create(rect.Left + preview, rect.Top, rect.Width, rect.Height)
                                   : SKRect.Create(rect.Left, rect.Top + preview, rect.Width, rect.Height);
            using (SKPaint paint = ControlPainter.Fill(PreviewColor)) canvas.DrawRect(line, paint);
        }

        // in the middle of the bar, along it
        private void DrawGrip(SKCanvas canvas, SKRect bar, bool vertical, float across)
        {
            SplitterStyle s = Style;
            if (s.Grip == SplitterGrip.None || s.GripSize <= 0) return;
            float size = Math.Min(s.GripSize, s.Grip == SplitterGrip.Lines ? s.GripSize : across * 2 / 3), length = Math.Max(size, s.GripLength);
            // a rectangle by where it is along the bar, and its lengths along and across it
            Func<float, float, float, SKRect> at = (along, l, w) => vertical
                ? SKRect.Create(bar.MidX - w / 2, bar.MidY + along - l / 2, w, l) : SKRect.Create(bar.MidX + along - l / 2, bar.MidY - w / 2, l, w);
            using (SKPaint ink = ControlPainter.Fill(s.GripColor ?? Shade(s.LineColor, 0.55)))
            {
                if (s.Grip == SplitterGrip.Bar) { canvas.DrawRoundRect(at(0, length, size), size / 2, size / 2, ink); return; }
                int n = Math.Max(1, s.GripCount);
                for (int k = 0; k < n; k++)
                {
                    float along = n == 1 ? 0 : (length - size) * ((float)k / (n - 1) - 0.5f);
                    if (s.Grip == SplitterGrip.Dots) canvas.DrawRoundRect(at(along, size, size), size / 2, size / 2, ink);
                    else canvas.DrawRect(at(along, size, Math.Max(1, across - 2)), ink);
                }
            }
        }
    }
}
