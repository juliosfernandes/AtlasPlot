using System;
using System.Collections.Generic;
using System.Linq;
using AtlasPlot.Controls;
using AtlasPlot.Interactivity;
using SkiaSharp;
using Color = ScottPlot.Color;
using Coordinates = ScottPlot.Coordinates;
using Pixel = ScottPlot.Pixel;
using PixelRect = ScottPlot.PixelRect;

namespace AtlasPlot.Shapes
{
    /// <summary>
    /// A shape of a 2D axes, drawn and edited like the shapes of PowerPoint: a box (center, width, height, rotation)
    /// that the user moves, resizes and turns with handles, with optional yellow handles that change its geometry
    /// (<see cref="Adjustments"/>) and text inside. Shapes live in the axes' <see cref="ShapeLayer"/>
    /// (<c>axes.Shapes</c>), which selects and edits them and raises the events.
    /// </summary>
    public abstract class Shape2D : ScottPlot.IPlottable, IHitTestable
    {
        /// <summary>The blue of new shapes (Office's first accent color).</summary>
        public static readonly Color DefaultFillColor = new Color(68, 114, 196);

        /// <summary>The darker blue of the outline of new shapes.</summary>
        public static readonly Color DefaultLineColor = new Color(47, 82, 143);

        /// <summary>A shape with <paramref name="adjustments"/> yellow handles, in Office's default style.</summary>
        protected Shape2D(int adjustments = 0)
        {
            Adjustments = new double[adjustments];
            FillStyle = new ScottPlot.FillStyle { Color = DefaultFillColor };
            LineStyle = new ScottPlot.LineStyle { Width = 1.33f, Color = DefaultLineColor };
            LabelStyle = new ScottPlot.LabelStyle { ForeColor = ScottPlot.Colors.White, FontSize = 14 };
        }

        /// <summary>The name of the kind of shape ("Rectangle"), as saved in JSON.</summary>
        public abstract string Kind { get; }

        /// <summary>The center, in <see cref="Units"/>.</summary>
        public virtual Coordinates Center { get; set; }

        /// <summary>The width, in <see cref="Units"/> (pixels on screen for <see cref="ShapeUnits.Pixels"/>).</summary>
        public virtual double Width { get; set; } = 1;

        /// <summary>The height, in <see cref="Units"/>.</summary>
        public virtual double Height { get; set; } = 1;

        /// <summary>Degrees, clockwise on screen, around the center. The shape turns on screen and keeps its shape whatever the scales of X and Y.</summary>
        public double Rotation { get; set; }

        /// <summary>Mirrored left to right.</summary>
        public bool FlipH { get; set; }

        /// <summary>Mirrored top to bottom.</summary>
        public bool FlipV { get; set; }

        /// <summary>What <see cref="Center"/>, <see cref="Width"/> and <see cref="Height"/> are measured in.</summary>
        public ShapeUnits Units { get; set; }

        /// <summary>The values of the yellow handles, each between 0 and 1 (what they mean depends on the shape).</summary>
        public double[] Adjustments { get; private set; }

        /// <summary>The fill (ScottPlot's style); <c>FillStyle.IsVisible = false</c> for none.</summary>
        public ScottPlot.FillStyle FillStyle { get; private set; }

        /// <summary>The outline (ScottPlot's style, with its width in pixels and its dash pattern).</summary>
        public ScottPlot.LineStyle LineStyle { get; private set; }

        /// <summary>The text's font, size, color and weight (ScottPlot's style).</summary>
        public ScottPlot.LabelStyle LabelStyle { get; private set; }

        /// <summary>The text inside the shape; lines break at '\n' and wrap at the shape's width.</summary>
        public string Text { get; set; } = "";

        /// <summary>Where the text sits in the shape: centered by default.</summary>
        public ScottPlot.Alignment TextAlignment { get; set; } = ScottPlot.Alignment.MiddleCenter;

        /// <summary>Space between the shape's edge and its text, in pixels.</summary>
        public float TextPadding { get; set; } = 7;

        /// <summary>A locked shape can be selected but not moved, resized, turned or edited.</summary>
        public bool IsLocked { get; set; }

        /// <summary>Any name for the application.</summary>
        public string Name { get; set; }

        /// <summary>Anything the application keeps with the shape.</summary>
        public object Tag { get; set; }

        /// <inheritdoc/>
        public bool IsVisible { get; set; } = true;

        /// <inheritdoc/>
        public ScottPlot.IAxes Axes { get; set; } = new ScottPlot.Axes();

        /// <summary>The layer the shape is in, or null.</summary>
        public ShapeLayer Layer { get; internal set; }

        /// <summary>True when the shape is selected in its layer.</summary>
        public bool IsSelected { get { return Layer != null && Layer.IsSelected(this); } }

        /// <summary>The shape changed: once per gesture, undo, redo or <see cref="ShapeLayer.Edit"/> (also raised by the layer).</summary>
        public event EventHandler<ShapeChangedEventArgs> Changed;

        internal void RaiseChanged(ShapeChangedEventArgs e)
        {
            EventHandler<ShapeChangedEventArgs> handler = Changed;
            if (handler != null) handler(this, e);
        }

        /// <summary>False for shapes without text (lines).</summary>
        public virtual bool HasText { get { return true; } }

        /// <summary>True when a click inside the shape hits it even without a fill (a text box).</summary>
        protected virtual bool HitsInside { get { return false; } }

        /// <summary>False: the mouse and the arrow keys do not move it.</summary>
        public virtual bool CanMove { get { return true; } }

        /// <summary>False: it has no handles that resize it.</summary>
        public virtual bool CanResize { get { return true; } }

        /// <summary>False: it has no handle that turns it.</summary>
        public virtual bool CanRotate { get { return true; } }

        /// <summary>True: the corner handles keep its proportions, unless Shift is held (as a picture).</summary>
        public virtual bool KeepsProportions { get { return false; } }

        /// <summary>False: its context menu does not offer to edit its points, which would turn it into a <see cref="PathShape"/>.</summary>
        public virtual bool CanEditPoints { get { return true; } }

        #region a shape of your own: its handles, gestures and data

        /// <summary>
        /// Handles of its own, shown while it is selected, in local pixels (see <see cref="AddOutline"/>). They must be the same ones,
        /// in the same order, while one is dragged.
        /// </summary>
        protected internal virtual IReadOnlyList<ShapeHandle> GetHandles(float hw, float hh) { return new ShapeHandle[0]; }

        /// <summary>
        /// The mouse drags one of <see cref="GetHandles"/> (<see cref="ShapeGesture.Handle"/>). Each step starts from the shape as it
        /// was when the button was pressed: set its values from where the mouse is. The whole drag is one step of undo.
        /// </summary>
        protected internal virtual void OnHandleDragged(ShapeGesture g) { }

        /// <summary>
        /// The left button is pressed on the shape. True to take the drag, which then calls <see cref="OnDragged"/> and
        /// <see cref="OnReleased"/> instead of moving the shape. Only decide here: change the shape in those.
        /// </summary>
        protected internal virtual bool OnPressed(ShapeGesture g) { return false; }

        /// <summary>A step of a drag taken by <see cref="OnPressed"/>, from the shape as it was when the button was pressed.</summary>
        protected internal virtual void OnDragged(ShapeGesture g) { }

        /// <summary>The end of a gesture taken by <see cref="OnPressed"/>, after the last <see cref="OnDragged"/>; without a drag, a click.</summary>
        protected internal virtual void OnReleased(ShapeGesture g) { }

        /// <summary>A double click on the shape, or on one of its handles. True if it did something: a step of undo; false to type in the shape as usual.</summary>
        protected internal virtual bool OnDoubleClick(ShapeGesture g) { return false; }

        /// <summary>A key pressed while only this shape is selected. True if it did something: a step of undo.</summary>
        protected internal virtual bool OnKey(Key key, Modifiers modifiers) { return false; }

        /// <summary>The cursor over the shape, at local pixels, or null for the usual one.</summary>
        protected internal virtual FigureCursor? GetCursor(Pixel local, float hw, float hh) { return null; }

        /// <summary>Adds to its context menu. Changes go inside <see cref="ShapeLayer.Edit"/>, to be undone.</summary>
        protected internal virtual void AddMenuItems(IList<MenuItem> items, ShapeGesture g) { }

        /// <summary>
        /// Writes what the shape keeps of its own, for JSON, copies and undo: every value, each time. Not what
        /// <see cref="Shape2D"/> has (box, style, text, <see cref="Adjustments"/>).
        /// </summary>
        protected internal virtual void WriteData(ShapeData data) { }

        /// <summary>Reads what <see cref="WriteData"/> wrote, with a fallback for each value that may be missing.</summary>
        protected internal virtual void ReadData(ShapeData data) { }

        /// <summary>
        /// Another shape of the same class, for a copy; its values are set afterwards. By default from its constructor without
        /// parameters, or as registered (<see cref="ShapeRegistry"/>).
        /// </summary>
        protected internal virtual Shape2D CreateNew()
        {
            Shape2D made = ShapeRegistry.Create(Kind);
            if (made != null && made.GetType() == GetType()) return made;
            try { return (Shape2D)Activator.CreateInstance(GetType()); }
            catch (MissingMethodException)
            {
                throw new InvalidOperationException(GetType().Name + " cannot be copied: give it a constructor without parameters, register its kind, or override CreateNew");
            }
        }

        /// <summary>
        /// Places the shape through <paramref name="points"/> (figure pixels), for a tool that draws by points
        /// (<see cref="ShapeToolGesture.Points"/>). By default its box is their bounds.
        /// </summary>
        protected internal virtual void SetPoints(IReadOnlyList<Pixel> points, bool closed, ShapeMap map)
        {
            float left = points.Min(p => p.X), right = points.Max(p => p.X), top = points.Min(p => p.Y), bottom = points.Max(p => p.Y);
            SetFrame(new ShapeFrame(new Pixel((left + right) / 2, (top + bottom) / 2), Math.Max(1, right - left), Math.Max(1, bottom - top), 0, false, false), map);
        }

        #endregion

        #region geometry, in local pixels

        /// <summary>
        /// Adds the outline to <paramref name="path"/>, in local pixels: the shape's box is centered on (0, 0), from
        /// (−<paramref name="hw"/>, −<paramref name="hh"/>) to (<paramref name="hw"/>, <paramref name="hh"/>), y down,
        /// before rotation and flips.
        /// </summary>
        protected internal abstract void AddOutline(SKPath path, float hw, float hh);

        /// <summary>Where the yellow handles are, in local pixels (see <see cref="AddOutline"/>).</summary>
        protected internal virtual Pixel[] GetAdjustHandles(float hw, float hh) { return new Pixel[0]; }

        /// <summary>Sets the value of yellow handle <paramref name="index"/> from the mouse at <paramref name="local"/> (local pixels).</summary>
        protected internal virtual void SetAdjustment(int index, Pixel local, float hw, float hh) { }

        /// <summary>The rectangle the text wraps in, in local pixels.</summary>
        protected internal virtual SKRect GetTextRect(float hw, float hh)
        {
            float p = TextPadding;
            return new SKRect(-hw + p, -hh + p, hw - p, hh - p);
        }

        #endregion

        #region state

        /// <summary>The geometry and text now.</summary>
        public virtual ShapeState GetState()
        {
            return new ShapeState
            {
                Center = Center, Width = Width, Height = Height, Rotation = Rotation, FlipH = FlipH, FlipV = FlipV,
                Adjustments = (double[])Adjustments.Clone(), Text = Text, Data = OwnData(),
            };
        }

        /// <summary>Sets the geometry and text.</summary>
        public virtual void SetState(ShapeState state)
        {
            Center = state.Center; Width = state.Width; Height = state.Height; Rotation = state.Rotation;
            FlipH = state.FlipH; FlipV = state.FlipV; Text = state.Text ?? "";
            for (int i = 0; i < Adjustments.Length && i < state.Adjustments.Length; i++) Adjustments[i] = state.Adjustments[i];
            ReadData(state.Data != null ? state.Data.Clone() : new ShapeData());
        }

        // null when it has none
        internal ShapeData OwnData()
        {
            var data = new ShapeData();
            WriteData(data);
            return data.Count > 0 ? data.Clone() : null;
        }

        /// <summary>The box on screen now (needs a mapping).</summary>
        protected internal virtual ShapeFrame GetFrame(ShapeMap map)
        {
            return new ShapeFrame(map.ToPixel(Center, Units), (float)Math.Abs(Width * map.PixelsPerX(Units)),
                                  (float)Math.Abs(Height * map.PixelsPerY(Units)), (float)Rotation, FlipH, FlipV);
        }

        /// <summary>Sets the box from where it is on screen.</summary>
        protected internal virtual void SetFrame(ShapeFrame frame, ShapeMap map)
        {
            Center = map.ToUnits(frame.Center, Units);
            Width = frame.Width / Math.Abs(map.PixelsPerX(Units));
            Height = frame.Height / Math.Abs(map.PixelsPerY(Units));
            Rotation = frame.Rotation;
            FlipH = frame.FlipH;
            FlipV = frame.FlipV;
        }

        /// <summary>Moves the shape by <paramref name="delta"/> pixels on screen.</summary>
        protected internal virtual void MoveBy(Pixel delta, ShapeMap map)
        {
            ShapeFrame f = GetFrame(map);
            f.Center = new Pixel(f.Center.X + delta.X, f.Center.Y + delta.Y);
            SetFrame(f, map);
        }

        #endregion

        #region drawing and hit test

        private ShapeMap lastMap;

        internal ShapeMap LastMap { get { return lastMap; } }

        /// <summary>The outline in figure pixels, as the shape was last drawn (empty before it was drawn).</summary>
        public SKPath GetOutline()
        {
            return lastMap == null ? new SKPath() : OutlineOnScreen(lastMap);
        }

        /// <summary>The outline in figure pixels with <paramref name="map"/>.</summary>
        protected internal virtual SKPath OutlineOnScreen(ShapeMap map) { return Outline(GetFrame(map)); }

        /// <summary>The yellow handles in figure pixels.</summary>
        protected internal virtual Pixel[] AdjustHandlesOnScreen(ShapeMap map)
        {
            ShapeFrame f = GetFrame(map);
            Pixel[] local = GetAdjustHandles(f.Width / 2, f.Height / 2);
            return local.Select(l => f.ToWorld(new Pixel(f.FlipH ? -l.X : l.X, f.FlipV ? -l.Y : l.Y))).ToArray();
        }

        /// <summary>Moves yellow handle <paramref name="index"/> to <paramref name="pixel"/> (figure pixels).</summary>
        protected internal virtual void AdjustOnScreen(int index, Pixel pixel, ShapeMap map)
        {
            ShapeFrame f = GetFrame(map);
            Pixel l = f.ToLocal(pixel);
            SetAdjustment(index, new Pixel(f.FlipH ? -l.X : l.X, f.FlipV ? -l.Y : l.Y), f.Width / 2, f.Height / 2);
        }

        internal SKPath Outline(ShapeFrame frame)
        {
            var local = new SKPath();
            AddOutline(local, frame.Width / 2, frame.Height / 2);
            local.Transform(frame.LocalToWorld());
            return local;
        }

        /// <inheritdoc/>
        public void Render(ScottPlot.RenderPack rp)
        {
            var map = new ShapeMap(Axes, rp.DataRect);
            lastMap = map;
            Draw(rp.Canvas, map, true);
        }

        /// <summary>Draws the shape with <paramref name="map"/> (the axes' last render), with its text or not.</summary>
        protected internal virtual void Draw(SKCanvas canvas, ShapeMap map, bool text)
        {
            ShapeFrame frame = GetFrame(map);
            using (SKPath path = Outline(frame))
            {
                DrawBody(canvas, path);
            }
            DrawDetails(canvas, frame);
            if (text && HasText && !string.IsNullOrEmpty(Text)) DrawText(canvas, frame, Text);
        }

        /// <summary>Draws the fill and the line of <paramref name="outline"/> (figure pixels). Override it to paint the shape another way.</summary>
        protected virtual void DrawBody(SKCanvas canvas, SKPath outline)
        {
            if (FillStyle.IsVisible && FillStyle.Color.A > 0)
                using (var fill = new SKPaint { Color = Sk(FillStyle.Color), IsAntialias = true, Style = SKPaintStyle.Fill })
                    canvas.DrawPath(outline, fill);
            if (LineStyle.IsVisible && LineStyle.Width > 0 && LineStyle.Color.A > 0)
                using (var paint = ScottPlot.Paint.NewDisposablePaint())
                    LineStyle.Render(canvas, outline, paint);
        }

        /// <summary>
        /// Draws what the shape has besides its outline, over it and under its text: the canvas is in local pixels (see
        /// <see cref="AddOutline"/>), turned and flipped with the shape.
        /// </summary>
        protected virtual void DrawDetails(SKCanvas canvas, float hw, float hh) { }

        internal void DrawDetails(SKCanvas canvas, ShapeFrame frame)
        {
            int saved = canvas.Save();
            SKMatrix toWorld = frame.LocalToWorld();
            canvas.Concat(ref toWorld);
            DrawDetails(canvas, frame.Width / 2, frame.Height / 2);
            canvas.RestoreToCount(saved);
        }

        /// <summary>
        /// Whether <paramref name="local"/> (local pixels) is on the shape, or null for the usual test: inside its outline if it is
        /// filled, or within <paramref name="tolerance"/> pixels of its line.
        /// </summary>
        protected virtual bool? HitsShape(Pixel local, float hw, float hh, float tolerance) { return null; }

        internal static SKColor Sk(Color c) { return new SKColor(c.R, c.G, c.B, c.A); }

        internal SKPaint TextPaint()
        {
            return ControlPainter.Text(LabelStyle.FontName, LabelStyle.FontSize, LabelStyle.Bold, LabelStyle.ForeColor);
        }

        /// <summary>Lines of the text as laid out in the shape: local pixels, before rotation.</summary>
        internal List<TextLine> LayoutText(ShapeFrame frame, string text)
        {
            var lines = new List<TextLine>();
            SKRect box = GetTextRect(frame.Width / 2, frame.Height / 2);
            using (SKPaint paint = TextPaint())
            {
                float width = Math.Max(1, box.Width);
                int start = 0;
                foreach (string paragraph in (text ?? "").Split('\n'))
                {
                    Wrap(paragraph, start, width, paint, lines);
                    start += paragraph.Length + 1;
                }
                SKFontMetrics m = paint.FontMetrics;
                float lineHeight = paint.FontSpacing;
                float total = lineHeight * lines.Count;
                ScottPlot.Alignment a = TextAlignment;
                bool top = a == ScottPlot.Alignment.UpperLeft || a == ScottPlot.Alignment.UpperCenter || a == ScottPlot.Alignment.UpperRight;
                bool bottom = a == ScottPlot.Alignment.LowerLeft || a == ScottPlot.Alignment.LowerCenter || a == ScottPlot.Alignment.LowerRight;
                bool left = a == ScottPlot.Alignment.UpperLeft || a == ScottPlot.Alignment.MiddleLeft || a == ScottPlot.Alignment.LowerLeft;
                bool right = a == ScottPlot.Alignment.UpperRight || a == ScottPlot.Alignment.MiddleRight || a == ScottPlot.Alignment.LowerRight;
                float y0 = top ? box.Top : bottom ? box.Bottom - total : box.MidY - total / 2;
                for (int i = 0; i < lines.Count; i++)
                {
                    TextLine line = lines[i];
                    line.Width = paint.MeasureText(line.Text);
                    line.X = left ? box.Left : right ? box.Right - line.Width : box.MidX - line.Width / 2;
                    line.Top = y0 + i * lineHeight;
                    line.Baseline = line.Top - m.Ascent;
                    line.Height = lineHeight;
                    line.Advances = Advances(paint, line.Text);
                }
            }
            return lines;
        }

        private static float[] Advances(SKPaint paint, string text)
        {
            var result = new float[text.Length + 1];
            for (int i = 1; i <= text.Length; i++) result[i] = paint.MeasureText(text.Substring(0, i));
            return result;
        }

        // greedy word wrap; a word longer than the line is cut where it no longer fits
        private static void Wrap(string paragraph, int start, float width, SKPaint paint, List<TextLine> lines)
        {
            int i = 0;
            if (paragraph.Length == 0) { lines.Add(new TextLine { Start = start, Text = "" }); return; }
            while (i < paragraph.Length)
            {
                int end = i, lastBreak = -1;
                while (end < paragraph.Length)
                {
                    if (paint.MeasureText(paragraph.Substring(i, end - i + 1)) > width && end > i) break;
                    if (paragraph[end] == ' ') lastBreak = end;
                    end++;
                }
                if (end < paragraph.Length && lastBreak >= i) end = lastBreak + 1;
                lines.Add(new TextLine { Start = start + i, Text = paragraph.Substring(i, end - i) });
                i = end;
            }
        }

        /// <summary>Draws <paramref name="text"/> wrapped in the shape's text rectangle, in its <see cref="LabelStyle"/>.</summary>
        protected internal void DrawText(SKCanvas canvas, ShapeFrame frame, string text)
        {
            List<TextLine> lines = LayoutText(frame, text);
            canvas.Save();
            SKMatrix toWorld = frame.LocalToWorldUnflipped();
            canvas.Concat(ref toWorld);
            using (SKPaint paint = TextPaint())
                foreach (TextLine line in lines) canvas.DrawText(line.Text, line.X, line.Baseline, paint);
            canvas.Restore();
        }

        /// <inheritdoc/>
        public HitTestResult HitTest(Pixel pixel, float tolerance)
        {
            if (!IsVisible || lastMap == null) return null;
            ShapeFrame frame = GetFrame(lastMap);
            bool? own = HitsShape(frame.ToShape(pixel), frame.Width / 2, frame.Height / 2, tolerance);
            if (own.HasValue) return own.Value ? new HitTestResult(this, 0, map(frame.Center), 0) { Tag = "body" } : null;
            using (SKPath path = OutlineOnScreen(lastMap))
            {
                bool inside = (HitsInside || (FillStyle.IsVisible && FillStyle.Color.A > 0)) && path.Contains(pixel.X, pixel.Y);
                bool onLine = false;
                if (!inside)
                    using (var stroke = new SKPaint { Style = SKPaintStyle.Stroke, StrokeWidth = 2 * tolerance + LineStyle.Width })
                    using (SKPath band = stroke.GetFillPath(path))
                        onLine = band != null && band.Contains(pixel.X, pixel.Y);
                if (!inside && !onLine) return null;
                var center = map(frame.Center);
                return new HitTestResult(this, 0, center, inside ? 0 : tolerance / 2) { Tag = "body" };
            }
        }

        private Coordinates3D map(Pixel p)
        {
            Coordinates c = lastMap.ToUnits(p, ShapeUnits.Data);
            return new Coordinates3D(c.X, c.Y, 0);
        }

        /// <summary>Shapes do not change the axes' limits when they autoscale.</summary>
        public ScottPlot.AxisLimits GetAxisLimits() { return ScottPlot.AxisLimits.NoLimits; }

        /// <inheritdoc/>
        public IEnumerable<ScottPlot.LegendItem> LegendItems { get { return ScottPlot.LegendItem.None; } }

        #endregion

        /// <inheritdoc/>
        public override string ToString() { return Kind + (string.IsNullOrEmpty(Name) ? "" : " " + Name); }
    }

    /// <summary>A laid-out line of a shape's text.</summary>
    internal sealed class TextLine
    {
        public int Start;
        public string Text;
        public float X, Top, Baseline, Height, Width;
        public float[] Advances;
    }

    /// <summary>A shape's box on screen: center, size and rotation in figure pixels.</summary>
    public struct ShapeFrame
    {
        /// <summary>The center, in figure pixels.</summary>
        public Pixel Center { get; set; }

        /// <summary>The width, in pixels.</summary>
        public float Width { get; set; }

        /// <summary>The height, in pixels.</summary>
        public float Height { get; set; }

        /// <summary>Degrees, clockwise.</summary>
        public float Rotation { get; set; }

        /// <summary>Mirrored left to right.</summary>
        public bool FlipH { get; set; }

        /// <summary>Mirrored top to bottom.</summary>
        public bool FlipV { get; set; }

        /// <summary>A box.</summary>
        public ShapeFrame(Pixel center, float width, float height, float rotation, bool flipH, bool flipV) : this()
        {
            Center = center; Width = width; Height = height; Rotation = rotation; FlipH = flipH; FlipV = flipV;
        }

        /// <summary>Local pixels (centered, before rotation and flips) to figure pixels.</summary>
        public SKMatrix LocalToWorld()
        {
            SKMatrix m = LocalToWorldUnflipped();
            SKMatrix flip = SKMatrix.CreateScale(FlipH ? -1 : 1, FlipV ? -1 : 1);
            return SKMatrix.Concat(m, flip);
        }

        /// <summary>As <see cref="LocalToWorld"/>, without the flips (the text is never mirrored).</summary>
        public SKMatrix LocalToWorldUnflipped()
        {
            return SKMatrix.Concat(SKMatrix.CreateTranslation(Center.X, Center.Y), SKMatrix.CreateRotationDegrees(Rotation));
        }

        /// <summary>From local pixels, without the flips, to figure pixels.</summary>
        public Pixel ToWorld(Pixel local)
        {
            SKPoint p = LocalToWorldUnflipped().MapPoint(local.X, local.Y);
            return new Pixel(p.X, p.Y);
        }

        /// <summary>From figure pixels to those of <see cref="Shape2D.AddOutline"/>: before rotation and flips.</summary>
        public Pixel ToShape(Pixel world)
        {
            Pixel l = ToLocal(world);
            return new Pixel(FlipH ? -l.X : l.X, FlipV ? -l.Y : l.Y);
        }

        /// <summary>From the pixels of <see cref="Shape2D.AddOutline"/> to figure pixels.</summary>
        public Pixel FromShape(Pixel local) { return ToWorld(new Pixel(FlipH ? -local.X : local.X, FlipV ? -local.Y : local.Y)); }

        /// <summary>From figure pixels to local pixels, without the flips.</summary>
        public Pixel ToLocal(Pixel world)
        {
            double a = -Rotation * Math.PI / 180, dx = world.X - Center.X, dy = world.Y - Center.Y;
            return new Pixel((float)(dx * Math.Cos(a) - dy * Math.Sin(a)), (float)(dx * Math.Sin(a) + dy * Math.Cos(a)));
        }
    }

    /// <summary>Between a shape's units and figure pixels, with the axes' last render.</summary>
    public sealed class ShapeMap
    {
        private readonly ScottPlot.IAxes axes;
        private readonly PixelRect data;

        internal ShapeMap(ScottPlot.IAxes axes, PixelRect dataRect) { this.axes = axes; data = dataRect; }

        /// <summary>The data area of the axes, in figure pixels.</summary>
        public PixelRect DataRect { get { return data; } }

        /// <summary>A place in <paramref name="units"/>, in figure pixels.</summary>
        public Pixel ToPixel(Coordinates c, ShapeUnits units)
        {
            if (units == ShapeUnits.Pixels) return new Pixel((float)(data.Left + c.X), (float)(data.Top + c.Y));
            return axes.GetPixel(c);
        }

        /// <summary>A figure pixel, in <paramref name="units"/>.</summary>
        public Coordinates ToUnits(Pixel p, ShapeUnits units)
        {
            if (units == ShapeUnits.Pixels) return new Coordinates(p.X - data.Left, p.Y - data.Top);
            return axes.GetCoordinates(p);
        }

        /// <summary>Pixels in a unit of X (negative on an inverted axis).</summary>
        public double PixelsPerX(ShapeUnits units)
        {
            if (units == ShapeUnits.Pixels) return 1;
            double a = axes.XAxis.Min, b = axes.XAxis.Max;
            return b == a ? 1 : (axes.GetPixelX(b) - axes.GetPixelX(a)) / (b - a);
        }

        /// <summary>Pixels in a unit of Y, down the screen (negative on a usual axis).</summary>
        public double PixelsPerY(ShapeUnits units)
        {
            if (units == ShapeUnits.Pixels) return 1;
            double a = axes.YAxis.Min, b = axes.YAxis.Max;
            return b == a ? 1 : (axes.GetPixelY(b) - axes.GetPixelY(a)) / (b - a);
        }
    }
}
