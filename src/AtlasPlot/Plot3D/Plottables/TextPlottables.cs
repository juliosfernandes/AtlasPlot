using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AtlasPlot.Plot3D.Rendering;
using Color = ScottPlot.Color;
using Colors = ScottPlot.Colors;
using Pixel = ScottPlot.Pixel;
using PixelSize = ScottPlot.PixelSize;
using Alignment = ScottPlot.Alignment;
using LineStyle = ScottPlot.LineStyle;
using MarkerStyle = ScottPlot.MarkerStyle;
using MarkerShape = ScottPlot.MarkerShape;
using LegendItem = ScottPlot.LegendItem;
using LabelStyle = ScottPlot.LabelStyle;
using AtlasPlot.Plot3D.Extensibility;

namespace AtlasPlot.Plot3D.Plottables
{
    /// <summary>
    /// Text in screen coordinates (like ScottPlot's Annotation): anchored to a corner/edge of the canvas, or to an
    /// explicit pixel, with optional background box. Not affected by the camera.
    /// </summary>
    public class Annotation : IPlottable3D, IRenderLast, IReservesPlotArea
    {
        /// <summary>A text box showing <paramref name="text"/> at a corner or edge of the plot.</summary>
        public Annotation(string text, Alignment alignment = Alignment.UpperLeft)
        {
            Text = text;
            Alignment = alignment;
        }

        /// <inheritdoc/>
        public bool IsVisible { get; set; } = true;
        /// <inheritdoc/>
        public IAxes3D Axes { get; set; } = new PlotAxes3D();
        /// <inheritdoc/>
        public IEnumerable<LegendItem> LegendItems { get { return Enumerable.Empty<LegendItem>(); } }
        /// <inheritdoc/>
        public AxisLimits3D GetAxisLimits() { return AxisLimits3D.NoLimits; }

        /// <summary>The text.</summary>
        public string Text { get; set; }

        /// <summary>Where on the canvas the text is anchored (and how it is aligned to that point).</summary>
        public Alignment Alignment { get; set; }

        /// <summary>If set, the text is anchored at this pixel instead of a canvas corner/edge.</summary>
        public Pixel? Position { get; set; }

        /// <summary>Distance in pixels from the canvas edges when anchored to them.</summary>
        public float Margin { get; set; } = 10f;

        /// <summary>
        /// The text's style (ScottPlot's, as for axis labels): <c>ForeColor</c> and <c>FontSize</c> are used, other
        /// properties are ignored by 3D text. <see cref="FontColor"/> and <see cref="FontSize"/> are shortcuts.
        /// </summary>
        public LabelStyle LabelStyle { get; } = new LabelStyle { ForeColor = new Color(30, 30, 30), FontSize = 14f };

        /// <summary>Text size, in pixels (<see cref="LabelStyle"/>).</summary>
        public float FontSize { get { return LabelStyle.FontSize; } set { LabelStyle.FontSize = value; } }
        /// <summary>Text color (<see cref="LabelStyle"/>).</summary>
        public Color FontColor { get { return LabelStyle.ForeColor; } set { LabelStyle.ForeColor = value; } }
        /// <summary>Background color.</summary>
        public Color FillColor { get; set; } = new Color(255, 255, 255, 220);
        /// <summary>Style of the border.</summary>
        public LineStyle BorderStyle { get; } = new LineStyle { Color = new Color(0, 0, 0, 100), Width = 1f };
        /// <summary>Space between the border and the text, in pixels.</summary>
        public float Padding { get; set; } = 5f;

        /// <summary>
        /// Moves the axes away from the text instead of drawing over them, like the colorbar does: an annotation at
        /// the top or bottom edge pushes the plot area down or up, one at the middle of the left or right edge pushes
        /// it sideways. The default margins already fit a single-line title; only what is taller (more lines, a larger
        /// font) is reserved. The plot title has it on. Ignored when <see cref="Position"/> is set.
        /// </summary>
        public bool ReservesSpace { get; set; }

        /// <summary>Room this annotation takes from the plot area (see <see cref="ReservesSpace"/>).</summary>
        public Plot3D.Padding RequiredPadding
        {
            get
            {
                if (!ReservesSpace || Position.HasValue || string.IsNullOrEmpty(Text)) return new Plot3D.Padding();
                PixelSize size = TextMeasurer.Measure(Text, FontSize);
                // what the default plot-area margins were sized for: one line of a 15 px title
                float fits = TextMeasurer.Measure("X", 15f).Height;
                float extraHeight = System.Math.Max(0f, size.Height - fits);
                float width = size.Width + 2 * Padding + Margin;
                switch (Alignment)
                {
                    case Alignment.UpperLeft: case Alignment.UpperCenter: case Alignment.UpperRight: return new Plot3D.Padding(0, 0, extraHeight, 0);
                    case Alignment.LowerLeft: case Alignment.LowerCenter: case Alignment.LowerRight: return new Plot3D.Padding(0, 0, 0, extraHeight);
                    case Alignment.MiddleLeft: return new Plot3D.Padding(width, 0, 0, 0);
                    case Alignment.MiddleRight: return new Plot3D.Padding(0, width, 0, 0);
                    default: return new Plot3D.Padding();
                }
            }
        }

        /// <inheritdoc/>
        public void Render(RenderPack rp) { }

        /// <inheritdoc/>
        public void RenderLast(RenderPack rp)
        {
            if (string.IsNullOrEmpty(Text)) return;
            Pixel anchor = Position ?? CanvasAnchor(rp.Size);
            PixelSize size = rp.Graphics.MeasureText(Text, FontSize);
            TextBox3D.Draw(rp, Text, anchor, Alignment, size, FontSize, FontColor, FillColor, BorderStyle, Padding);
        }

        private Pixel CanvasAnchor(PixelSize canvas)
        {
            float x, y;
            switch (Alignment)
            {
                case Alignment.UpperLeft: case Alignment.MiddleLeft: case Alignment.LowerLeft: x = Margin + Padding; break;
                case Alignment.UpperRight: case Alignment.MiddleRight: case Alignment.LowerRight: x = canvas.Width - Margin - Padding; break;
                default: x = canvas.Width / 2f; break;
            }
            switch (Alignment)
            {
                case Alignment.UpperLeft: case Alignment.UpperCenter: case Alignment.UpperRight: y = Margin + Padding; break;
                case Alignment.LowerLeft: case Alignment.LowerCenter: case Alignment.LowerRight: y = canvas.Height - Margin - Padding; break;
                default: y = canvas.Height / 2f; break;
            }
            return new Pixel(x, y);
        }
    }

    /// <summary>
    /// Text attached to a point in data coordinates that always faces the screen (a billboard), sized in pixels
    /// (like ScottPlot's Text). By default it is drawn on top; with <see cref="IsOccludable"/> nearer surfaces hide it.
    /// </summary>
    public class Text3D : IPlottable3D, IRenderLast
    {
        private readonly MeshData point = new MeshData();

        /// <summary>A text showing <paramref name="text"/> at <paramref name="location"/>, facing the screen.</summary>
        public Text3D(string text, Coordinates3D location)
        {
            Text = text;
            Location = location;
        }

        /// <inheritdoc/>
        public bool IsVisible { get; set; } = true;
        /// <inheritdoc/>
        public IAxes3D Axes { get; set; } = new PlotAxes3D();
        /// <inheritdoc/>
        public IEnumerable<LegendItem> LegendItems { get { return Enumerable.Empty<LegendItem>(); } }

        /// <inheritdoc/>
        public AxisLimits3D GetAxisLimits()
        {
            return AxisLimits3D.NoLimits.Expanded(Location.X, Location.Y, Location.Z);
        }

        /// <summary>The text.</summary>
        public string Text { get; set; }
        /// <summary>Where the text is, in data units.</summary>
        public Coordinates3D Location { get; set; }
        /// <summary>
        /// The text's style (ScottPlot's, as for axis labels): <c>ForeColor</c> and <c>FontSize</c> are used, other
        /// properties are ignored by 3D text. <see cref="FontColor"/> and <see cref="FontSize"/> are shortcuts.
        /// </summary>
        public LabelStyle LabelStyle { get; } = new LabelStyle { ForeColor = new Color(30, 30, 30), FontSize = 14f };

        /// <summary>Text size, in pixels (<see cref="LabelStyle"/>).</summary>
        public float FontSize { get { return LabelStyle.FontSize; } set { LabelStyle.FontSize = value; } }
        /// <summary>Text color (<see cref="LabelStyle"/>).</summary>
        public Color FontColor { get { return LabelStyle.ForeColor; } set { LabelStyle.ForeColor = value; } }
        /// <summary>Which point of the text is at <see cref="Location"/>.</summary>
        public Alignment Alignment { get; set; } = Alignment.LowerLeft;

        /// <summary>Offset in pixels from the projected location (x right, y down).</summary>
        public Pixel Offset { get; set; } = new Pixel(6, -6);

        /// <summary>Background box (only when drawn on top). Transparent = none.</summary>
        public Color FillColor { get; set; } = Colors.Transparent;
        /// <summary>Style of the border (hidden by default).</summary>
        public LineStyle BorderStyle { get; } = new LineStyle { IsVisible = false, Color = new Color(0, 0, 0, 100), Width = 1f };

        /// <summary>Marker at the anchor point (screen pixels).</summary>
        public MarkerStyle MarkerStyle { get; } = new MarkerStyle { Shape = MarkerShape.FilledCircle, Size = 6f, LineWidth = 1.5f, MarkerColor = new Color(30, 30, 30) };

        /// <summary>If true the text and its marker are hidden by nearer geometry; otherwise they are drawn on top.</summary>
        public bool IsOccludable { get; set; }

        /// <inheritdoc/>
        public void Render(RenderPack rp)
        {
            if (IsOccludable) Draw(rp, DepthMode.ReadOnly);
        }

        /// <inheritdoc/>
        public void RenderLast(RenderPack rp)
        {
            if (!IsOccludable) Draw(rp, DepthMode.Disabled);
        }

        private void Draw(RenderPack rp, DepthMode depth)
        {
            if (string.IsNullOrEmpty(Text) || Axes == null || Axes.Scene == null) return;

            Matrix4x4 toClip = Axes.MeshToClip;
            Coordinates3D at = Axes.ToMesh(Location);
            if (!at.AreReal) return;
            Vector4 clip = MathUtil.Transform(new Vector4((float)at.X, (float)at.Y, (float)at.Z, 1f), toClip);
            Pixel anchor;
            if (clip.W <= 1e-6f || !Axes.Scene.Project(toClip, at.X, at.Y, at.Z, out anchor)) return;
            double ndcDepth = clip.Z / clip.W;

            if (MarkerStyle.CanBeRendered())
            {
                point.Set(new[] { (float)at.X, (float)at.Y, (float)at.Z });
                rp.Graphics.Draw(point, PrimitiveKind.Points, toClip, new DrawStyle
                {
                    Color = MarkerStyle.GetColor(), PointSize = MarkerStyle.Size, PointShape = MarkerStyle.Shape,
                    PointLineWidth = MarkerStyle.LineWidth, Depth = depth,
                });
            }

            Pixel textAnchor = anchor + Offset;
            if (depth == DepthMode.Disabled && (FillColor.A > 0 || BorderStyle.CanBeRendered))
            {
                PixelSize size = rp.Graphics.MeasureText(Text, FontSize);
                TextBox3D.Draw(rp, Text, textAnchor, Alignment, size, FontSize, FontColor, FillColor, BorderStyle, 3f);
                return;
            }

            rp.Graphics.DrawTextInFrame(Text, TextFrame.ScreenAligned(textAnchor, FontSize, ndcDepth - 1e-6), FontColor, Alignment, depth);
        }
    }

    /// <summary>
    /// Text lying in a 3D plane: it starts at <see cref="Origin"/>, runs along <see cref="Right"/>, its glyphs point
    /// along <see cref="Up"/> and its em height is <see cref="Height"/> data units (measured along Up). It rotates and
    /// foreshortens with the camera and is hidden by nearer geometry, like text printed on a surface.
    /// </summary>
    public class PlaneText3D : IPlottable3D
    {
        /// <summary>A text lying on the plane through <paramref name="origin"/> spanned by <paramref name="right"/> and <paramref name="up"/>, <paramref name="height"/> data units tall.</summary>
        public PlaneText3D(string text, Coordinates3D origin, Vector3d right, Vector3d up, double height)
        {
            Text = text;
            Origin = origin;
            Right = right;
            Up = up;
            Height = height;
        }

        /// <inheritdoc/>
        public bool IsVisible { get; set; } = true;
        /// <inheritdoc/>
        public IAxes3D Axes { get; set; } = new PlotAxes3D();
        /// <inheritdoc/>
        public IEnumerable<LegendItem> LegendItems { get { return Enumerable.Empty<LegendItem>(); } }

        /// <summary>The text.</summary>
        public string Text { get; set; }
        /// <summary>Where the text starts, in data units.</summary>
        public Coordinates3D Origin { get; set; }

        /// <summary>Reading direction (data space; only the direction matters).</summary>
        public Vector3d Right { get; set; }

        /// <summary>Direction the glyphs point to (data space; only the direction matters).</summary>
        public Vector3d Up { get; set; }

        /// <summary>Em height in data units along <see cref="Up"/>.</summary>
        public double Height { get; set; }

        /// <summary>
        /// The text's style (ScottPlot's, as for axis labels): <c>ForeColor</c> is used; the size is <see cref="Height"/>,
        /// in data units. <see cref="FontColor"/> is a shortcut.
        /// </summary>
        public LabelStyle LabelStyle { get; } = new LabelStyle { ForeColor = new Color(30, 30, 30) };

        /// <summary>Text color (<see cref="LabelStyle"/>).</summary>
        public Color FontColor { get { return LabelStyle.ForeColor; } set { LabelStyle.ForeColor = value; } }
        /// <summary>Which point of the text is at <see cref="Origin"/>.</summary>
        public Alignment Alignment { get; set; } = Alignment.LowerLeft;

        /// <summary>If false, the text is drawn on top of everything instead of being occluded.</summary>
        public bool IsOccludable { get; set; } = true;

        /// <inheritdoc/>
        public AxisLimits3D GetAxisLimits()
        {
            Vector3d up = Up.LengthSquared > 0 ? Up.Normalized() * Height : Vector3d.Zero;
            return AxisLimits3D.NoLimits
                .Expanded(Origin.X, Origin.Y, Origin.Z)
                .Expanded(Origin.X + up.X, Origin.Y + up.Y, Origin.Z + up.Z);
        }

        /// <inheritdoc/>
        public void Render(RenderPack rp)
        {
            if (string.IsNullOrEmpty(Text) || Axes == null || Axes.Scene == null) return;
            if (Up.LengthSquared == 0 || Right.LengthSquared == 0) return;

            // Keep glyph proportions in world space (axes may scale X, Y, Z differently): the em is Height data units
            // along Up; Right gets the same world length.
            Vector3 scale = Axes.DataScale;
            var s = new Vector3d(scale.X, scale.Y, scale.Z);
            Vector3d upData = Up.Normalized() * Height;
            double emWorld = Mul(upData, s).Length;
            Vector3d rightWorldDir = Mul(Right, s).Normalized();
            Vector3d rightData = Div(rightWorldDir * emWorld, s);

            Matrix4x4 toClip = Axes.MeshToClip;
            Pixel o, r, u;
            Coordinates3D at = Axes.ToMesh(Origin);
            if (!at.AreReal) return;
            var origin = new Vector3d(at.X, at.Y, at.Z);
            if (!Project(toClip, origin, out o) || !Project(toClip, origin + rightData, out r) || !Project(toClip, origin + upData, out u)) return;

            Vector4 clip = MathUtil.Transform(new Vector4((float)origin.X, (float)origin.Y, (float)origin.Z, 1f), toClip);
            var frame = new TextFrame(o, r - o, o - u, clip.Z / clip.W - 1e-6); // em down = opposite of up
            rp.Graphics.DrawTextInFrame(Text, frame, FontColor, Alignment, IsOccludable ? DepthMode.ReadOnly : DepthMode.Disabled);
        }

        private bool Project(Matrix4x4 toClip, Vector3d p, out Pixel pixel)
        {
            return Axes.Scene.Project(toClip, p.X, p.Y, p.Z, out pixel);
        }

        private static Vector3d Mul(Vector3d a, Vector3d b) { return new Vector3d(a.X * b.X, a.Y * b.Y, a.Z * b.Z); }
        private static Vector3d Div(Vector3d a, Vector3d b) { return new Vector3d(a.X / b.X, a.Y / b.Y, a.Z / b.Z); }
    }

    /// <summary>Screen-space text with an optional background box and border.</summary>
    internal static class TextBox3D
    {
        public static void Draw(RenderPack rp, string text, Pixel anchor, Alignment alignment, PixelSize size, float fontSize,
                                Color fontColor, Color background, LineStyle border, float padding)
        {
            float left = anchor.X, top = anchor.Y;
            switch (alignment)
            {
                case Alignment.UpperCenter: case Alignment.MiddleCenter: case Alignment.LowerCenter: left -= size.Width / 2f; break;
                case Alignment.UpperRight: case Alignment.MiddleRight: case Alignment.LowerRight: left -= size.Width; break;
            }
            switch (alignment)
            {
                case Alignment.MiddleLeft: case Alignment.MiddleCenter: case Alignment.MiddleRight: top -= size.Height / 2f; break;
                case Alignment.LowerLeft: case Alignment.LowerCenter: case Alignment.LowerRight: top -= size.Height; break;
            }
            float x0 = left - padding, y0 = top - padding, x1 = left + size.Width + padding, y1 = top + size.Height + padding;
            var mvp = PrimitiveRenderer.PixelProjection(rp.Size);

            if (background.A > 0)
            {
                rp.Primitives.Rect(x0, y0, x1, y1);
                rp.Primitives.DrawTriangles(rp, mvp, background, DepthMode.Disabled);
            }
            if (border != null && border.CanBeRendered)
            {
                rp.Primitives.Line(x0, y0, 0, x1, y0, 0);
                rp.Primitives.Line(x1, y0, 0, x1, y1, 0);
                rp.Primitives.Line(x1, y1, 0, x0, y1, 0);
                rp.Primitives.Line(x0, y1, 0, x0, y0, 0);
                rp.Primitives.DrawLines(rp, mvp, border, DepthMode.Disabled);
            }
            rp.DrawText(text, anchor, fontSize, fontColor, alignment);
        }
    }
}
