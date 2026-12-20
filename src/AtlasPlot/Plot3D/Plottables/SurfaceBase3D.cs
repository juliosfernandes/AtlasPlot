using AtlasPlot.Plot3D.Rendering;
using Color = ScottPlot.Color;
using Colors = ScottPlot.Colors;
using Pixel = ScottPlot.Pixel;
using CoordinateRange = ScottPlot.CoordinateRange;
using IColormap = ScottPlot.IColormap;
using LineStyle = ScottPlot.LineStyle;
using MarkerStyle = ScottPlot.MarkerStyle;
using LegendItem = ScottPlot.LegendItem;
using MarkerShape = ScottPlot.MarkerShape;
using AtlasPlot.Plot3D.Extensibility;

namespace AtlasPlot.Plot3D.Plottables
{
    /// <summary>
    /// What every surface has, whatever its grid: <see cref="Surface3D"/> (z over a rectilinear grid),
    /// <see cref="ParametricSurface3D"/> (a grid of 3D points) and <see cref="TriSurface3D"/> (triangles between
    /// scattered points). Colors from a colormap or one solid color, lighting, opacity, edges and node markers.
    /// </summary>
    public abstract class SurfaceBase3D : Plottable3DBase, IHasMarker, IHasLegendText, IHasColormap, IHasColorAxis, ITransparent, IOccluder
    {
        private IColormap colormap = new ScottPlot.Colormaps.Viridis();
        private Color? solidColor;
        private CoordinateRange? colormapRange;

        /// <summary>The filled triangles, for <see cref="TryGetFrontDepth"/>.</summary>
        protected readonly MeshData fillMesh = new MeshData();

        /// <summary>Set by <see cref="Plottable3DBase.BuildGeometry"/> when a vertex color has alpha below 255.</summary>
        protected bool translucentColors;

        private int? minRow, maxRow, minColumn, maxColumn;

        /// <summary>
        /// The first row of the grid drawn (the first index of its Zs[row, column]), or null for the first one. With
        /// <see cref="MaxRenderRow"/>, <see cref="MinRenderColumn"/> and <see cref="MaxRenderColumn"/> it draws only a
        /// part of the surface without changing its data (a surface that grows in an animation); the parts left out
        /// are not hit or selected, and the axes keep the limits of all the data.
        /// </summary>
        public int? MinRenderRow { get { return minRow; } set { if (minRow != value) { minRow = value; Invalidate(); } } }

        /// <summary>The last row of the grid drawn, or null for the last one (see <see cref="MinRenderRow"/>).</summary>
        public int? MaxRenderRow { get { return maxRow; } set { if (maxRow != value) { maxRow = value; Invalidate(); } } }

        /// <summary>The first column of the grid drawn (the second index of Zs[row, column]), or null for the first one.</summary>
        public int? MinRenderColumn { get { return minColumn; } set { if (minColumn != value) { minColumn = value; Invalidate(); } } }

        /// <summary>The last column of the grid drawn, or null for the last one.</summary>
        public int? MaxRenderColumn { get { return maxColumn; } set { if (maxColumn != value) { maxColumn = value; Invalidate(); } } }

        /// <summary>True when only a part of the grid is drawn.</summary>
        protected bool HasRenderRange { get { return minRow.HasValue || maxRow.HasValue || minColumn.HasValue || maxColumn.HasValue; } }

        /// <summary>Whether the grid node (<paramref name="row"/>, <paramref name="column"/>) is in the part drawn.</summary>
        protected bool NodeInRange(int row, int column)
        {
            return (!minRow.HasValue || row >= minRow.Value) && (!maxRow.HasValue || row <= maxRow.Value)
                && (!minColumn.HasValue || column >= minColumn.Value) && (!maxColumn.HasValue || column <= maxColumn.Value);
        }

        /// <summary>Whether the cell from node (<paramref name="row"/>, <paramref name="column"/>) to the next row and column is drawn.</summary>
        protected bool CellInRange(int row, int column) { return NodeInRange(row, column) && NodeInRange(row + 1, column + 1); }

        /// <summary>A surface whose edges are shown (<paramref name="showEdges"/>) in black with alpha <paramref name="edgeAlpha"/>.</summary>
        protected SurfaceBase3D(bool showEdges, byte edgeAlpha)
        {
            EdgeLineStyle = new LineStyle { IsVisible = showEdges, Color = new Color(0, 0, 0, edgeAlpha), Width = 1f };
        }

        /// <summary>Maps values to colors (Viridis by default). Colors are baked into the vertices: setting it rebuilds the geometry once.</summary>
        public IColormap Colormap
        {
            get { return colormap; }
            set { colormap = value; Invalidate(); }
        }

        /// <summary>One color for the whole surface instead of the colormap (null: the colormap).</summary>
        public Color? SolidColor
        {
            get { return solidColor; }
            set { solidColor = value; Invalidate(); }
        }

        /// <summary>The range of values mapped onto the colormap (null: the range of the data).</summary>
        public CoordinateRange? ColormapRange
        {
            get { return colormapRange; }
            set { colormapRange = value; Invalidate(); }
        }

        /// <summary>Opacity, 0 (invisible) to 1 (opaque).</summary>
        public float Opacity { get; set; } = 1f;

        /// <summary>Fraction of light that does not depend on the face orientation (0 = dark shadows, 1 = no shading).</summary>
        public float Ambient { get; set; } = 0.35f;

        /// <summary>If false, colors are drawn as they are (no shading): best for reading values against a colorbar.</summary>
        public bool IsLit { get; set; } = true;

        /// <summary>
        /// True when <see cref="Opacity"/> is below 1 or any color has alpha below 255 (a translucent solid color,
        /// colormap or vertex color). Transparent surfaces are drawn after the opaque ones, back to front, without
        /// writing depth, so they look right from every side.
        /// </summary>
        public bool IsTransparent { get { return Opacity < 1f || translucentColors; } }

        /// <summary>Opaque surfaces hide elements behind them from hit tests.</summary>
        public bool TryGetFrontDepth(Pixel pixel, out double depth)
        {
            depth = double.MaxValue;
            if (!IsVisible || IsTransparent) return false;
            return TryGetFrontDepth(fillMesh, pixel, out depth);
        }

        /// <summary>The edges of the cells or triangles. Width in screen pixels.</summary>
        public LineStyle EdgeLineStyle { get; }

        /// <summary>Shows the edges (a shortcut to <see cref="EdgeLineStyle"/>).</summary>
        public bool ShowEdges { get { return EdgeLineStyle.IsVisible; } set { EdgeLineStyle.IsVisible = value; } }

        /// <summary>
        /// Markers at the nodes (hidden by default). Like scatter markers, their size and stroke are in screen pixels,
        /// so they keep their size while zooming or rotating.
        /// </summary>
        public MarkerStyle MarkerStyle { get; } = new MarkerStyle { IsVisible = false, Shape = MarkerShape.FilledCircle, Size = 5f, LineWidth = 1.5f, MarkerColor = Colors.Black };

        /// <inheritdoc/>
        public float MarkerSize { get { return MarkerStyle.Size; } set { MarkerStyle.Size = value; } }

        /// <inheritdoc/>
        public Color MarkerColor { get { return MarkerStyle.GetColor(); } set { MarkerStyle.MarkerColor = value; } }

        /// <summary>Marker shape at the nodes (a shortcut to <see cref="MarkerStyle"/>).</summary>
        public MarkerShape MarkerShape { get { return MarkerStyle.Shape; } set { MarkerStyle.Shape = value; } }

        /// <summary>If true (default) markers take the color of their node; otherwise <see cref="MarkerColor"/>.</summary>
        public bool MarkersUseColormap { get; set; } = true;

        /// <summary>Shows markers at the nodes, with the given shape and size.</summary>
        public void ShowMarkers(MarkerShape shape = MarkerShape.FilledCircle, float size = 5f)
        {
            MarkerStyle.Shape = shape;
            MarkerStyle.Size = size;
            MarkerStyle.IsVisible = true;
        }

        /// <inheritdoc/>
        public abstract CoordinateRange GetColorRange();

        /// <summary>The color of a value: the solid color, or the colormap over <paramref name="range"/>.</summary>
        protected Color ColorOf(double value, CoordinateRange range)
        {
            return solidColor ?? colormap.ColorAt(range.Normalize(value));
        }

        /// <inheritdoc/>
        protected override LegendItem CreateLegendItem()
        {
            return new LegendItem { LabelText = LegendText, FillColor = solidColor ?? colormap.ColorAt(0.5) };
        }
    }
}
