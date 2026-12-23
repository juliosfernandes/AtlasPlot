using System;
using System.Collections.Generic;
using System.Linq;
using AtlasPlot.Icons;
using AtlasPlot.Interactivity;
using SkiaSharp;
using Coordinates = ScottPlot.Coordinates;
using Pixel = ScottPlot.Pixel;

namespace AtlasPlot.Shapes
{
    /// <summary>
    /// The kinds of shapes of the application's own, and the tools that draw them. A kind registered here is read from JSON;
    /// a tool registered here has its button in the toolbars (<see cref="Controls.ShapeToolbar"/>) made after it. Register them once, when the
    /// application starts.
    /// </summary>
    public static class ShapeRegistry
    {
        private static readonly object gate = new object();
        private static readonly Dictionary<string, Func<Shape2D>> kinds = new Dictionary<string, Func<Shape2D>>();
        private static readonly List<ShapeToolDefinition> tools = new List<ShapeToolDefinition>();

        /// <summary>The kinds registered (not the library's own).</summary>
        public static IReadOnlyList<string> Kinds { get { lock (gate) return kinds.Keys.ToList(); } }

        /// <summary>The tools registered, in the order of their buttons.</summary>
        public static IReadOnlyList<ShapeToolDefinition> Tools { get { lock (gate) return tools.ToList(); } }

        /// <summary>Registers a class of shapes by its <see cref="Shape2D.Kind"/>. Registering a kind again replaces it.</summary>
        public static void Register<T>() where T : Shape2D, new() { Register(new T().Kind, () => new T()); }

        /// <summary>Registers <paramref name="kind"/>, made by <paramref name="create"/>.</summary>
        public static void Register(string kind, Func<Shape2D> create)
        {
            if (string.IsNullOrEmpty(kind)) throw new ArgumentException("a shape's kind needs a name", nameof(kind));
            if (create == null) throw new ArgumentNullException(nameof(create));
            if (ShapeJson.CreateBuiltIn(kind) != null) throw new ArgumentException("\"" + kind + "\" is a kind of shape of AtlasPlot", nameof(kind));
            lock (gate) kinds[kind] = create;
        }

        /// <summary>
        /// Registers a kind of shape that is only an outline, with no class of its own: <paramref name="outline"/> adds it to
        /// a path in a box from (−hw, −hh) to (hw, hh), y down, given the values of its yellow handles.
        /// </summary>
        /// <param name="kind">The name of the kind.</param>
        /// <param name="outline">Adds the outline: the path, half the width, half the height, the values of the yellow handles.</param>
        /// <param name="adjustments">The first values of its yellow handles, from 0 to 1 (null: none).</param>
        /// <param name="handles">Where the yellow handles are: half the width, half the height, the values.</param>
        /// <param name="adjust">Sets the values from the mouse: the handle's index, where the mouse is, half the width, half the height, the values.</param>
        public static void RegisterOutline(string kind, Action<SKPath, float, float, double[]> outline, double[] adjustments = null,
                                           Func<float, float, double[], Pixel[]> handles = null, Action<int, Pixel, float, float, double[]> adjust = null)
        {
            if (outline == null) throw new ArgumentNullException(nameof(outline));
            double[] first = adjustments == null ? new double[0] : (double[])adjustments.Clone();
            Register(kind, () => new OutlineShape(kind, outline, first, handles, adjust));
        }

        /// <summary>
        /// Registers a kind of shape whose outline is the <paramref name="pathData"/> of an SVG path (its <c>d</c>), stretched to
        /// the shape's box.
        /// </summary>
        public static void RegisterSvgPath(string kind, string pathData)
        {
            SKPath source = SKPath.ParseSvgPathData(pathData);
            if (source == null || source.IsEmpty) throw new FormatException("not the data of an SVG path");
            SKRect b = source.TightBounds;
            RegisterOutline(kind, (path, hw, hh, a) =>
            {
                SKMatrix toBox = SKMatrix.Concat(SKMatrix.CreateScale(2 * hw / Math.Max(b.Width, 1e-6f), 2 * hh / Math.Max(b.Height, 1e-6f)),
                                                 SKMatrix.CreateTranslation(-b.MidX, -b.MidY));
                using (var fitted = new SKPath(source))
                {
                    fitted.Transform(toBox);
                    path.FillType = fitted.FillType;
                    path.AddPath(fitted);
                }
            });
        }

        /// <summary>Forgets a kind: true if it was registered.</summary>
        public static bool Unregister(string kind) { lock (gate) return kinds.Remove(kind); }

        /// <summary>A new shape of <paramref name="kind"/>, one of AtlasPlot's or one registered; null for an unknown one.</summary>
        public static Shape2D Create(string kind)
        {
            Shape2D own = ShapeJson.CreateBuiltIn(kind);
            if (own != null || kind == null) return own;
            Func<Shape2D> create;
            lock (gate) if (!kinds.TryGetValue(kind, out create)) return null;
            return create();
        }

        /// <summary>Registers a tool, after the others; returns it.</summary>
        public static T RegisterTool<T>(T tool) where T : ShapeToolDefinition
        {
            if (tool == null) throw new ArgumentNullException(nameof(tool));
            lock (gate)
            {
                // the same name again: in its place
                int at = tools.FindIndex(t => t.Name == tool.Name);
                if (at >= 0) tools[at] = tool; else tools.Add(tool);
            }
            return tool;
        }

        /// <summary>Registers a tool that draws shapes of <paramref name="kind"/>, named and with an icon (null: the shape's outline); returns it.</summary>
        public static ShapeToolDefinition RegisterTool(string name, string kind, IconSource icon = null)
        {
            return RegisterTool(new ShapeToolDefinition(name, () => Create(kind)) { Icon = icon });
        }

        /// <summary>Forgets a tool: true if it was registered.</summary>
        public static bool UnregisterTool(ShapeToolDefinition tool) { lock (gate) return tools.Remove(tool); }
    }

    /// <summary>How the mouse draws the shape of a <see cref="ShapeToolDefinition"/>.</summary>
    public enum ShapeToolGesture
    {
        /// <summary>A drag from corner to corner (from end to end for a line); a click draws it in its default size.</summary>
        Box,
        /// <summary>A click for each point: a double click, Enter or <see cref="ShapeToolDefinition.MaxPoints"/> ends it, Backspace takes one back, Escape gives up.</summary>
        Points,
        /// <summary>By hand while the button is held.</summary>
        Freehand,
    }

    /// <summary>
    /// A tool that draws a shape of the application's own, as <see cref="ShapeTool"/> are the library's: used with
    /// <see cref="ShapeLayer.CustomTool"/> or its button in a <see cref="Controls.ShapeToolbar"/>. The keys work as in the others: Shift
    /// keeps a square or steps of 15°, Ctrl draws from the center, Alt leaves the grid.
    /// </summary>
    public class ShapeToolDefinition
    {
        private readonly Func<Shape2D> create;

        /// <summary>A tool named <paramref name="name"/> that draws what <paramref name="create"/> makes.</summary>
        public ShapeToolDefinition(string name, Func<Shape2D> create)
        {
            Name = name ?? throw new ArgumentNullException(nameof(name));
            this.create = create ?? throw new ArgumentNullException(nameof(create));
        }

        /// <summary>Its name, shown when the mouse rests on its button.</summary>
        public string Name { get; private set; }

        /// <summary>The picture of its button (null: the outline of the shape).</summary>
        public IconSource Icon { get; set; }

        /// <summary>How the mouse draws it.</summary>
        public ShapeToolGesture Gesture { get; set; }

        /// <summary>The fewest points of a shape drawn with <see cref="ShapeToolGesture.Points"/>.</summary>
        public int MinPoints { get; set; } = 2;

        /// <summary>The point that ends the shape without a double click (0: none does).</summary>
        public int MaxPoints { get; set; }

        /// <summary>The size of a shape drawn with a click, in pixels (null: <see cref="ShapeLayer.DefaultSize"/>).</summary>
        public ScottPlot.PixelSize? DefaultSize { get; set; }

        /// <summary>Starts typing in the shape once it is drawn.</summary>
        public bool StartsTyping { get; set; }

        /// <summary>The cursor over the axes.</summary>
        public FigureCursor Cursor { get; set; } = FigureCursor.Cross;

        /// <summary>Whether its button starts a group in a toolbar, after a gap.</summary>
        public bool StartsGroup { get; set; }

        /// <summary>A new shape.</summary>
        public virtual Shape2D CreateShape()
        {
            Shape2D shape = create();
            if (shape == null) throw new InvalidOperationException("the tool \"" + Name + "\" made no shape: is its kind registered?");
            return shape;
        }

        /// <summary>
        /// Places <paramref name="shape"/> while the mouse is dragged from <paramref name="start"/> to <paramref name="end"/> (figure
        /// pixels), at every step. By default its box goes from one to the other, or its ends if it is a line.
        /// </summary>
        protected internal virtual void Place(Shape2D shape, Pixel start, Pixel end, Modifiers modifiers, ShapeMap map)
        {
            ShapeLayer.PlaceByDrag(shape, start, end, (modifiers & Modifiers.Shift) != 0, (modifiers & Modifiers.Control) != 0, map);
        }
    }

    /// <summary>A shape registered by its outline (<see cref="ShapeRegistry.RegisterOutline"/>).</summary>
    public sealed class OutlineShape : Shape2D
    {
        private readonly string kind;
        private readonly Action<SKPath, float, float, double[]> outline;
        private readonly double[] first;
        private readonly Func<float, float, double[], Pixel[]> handles;
        private readonly Action<int, Pixel, float, float, double[]> adjust;

        internal OutlineShape(string kind, Action<SKPath, float, float, double[]> outline, double[] first,
                              Func<float, float, double[], Pixel[]> handles, Action<int, Pixel, float, float, double[]> adjust) : base(first.Length)
        {
            this.kind = kind; this.outline = outline; this.first = first; this.handles = handles; this.adjust = adjust;
            first.CopyTo(Adjustments, 0);
        }

        /// <inheritdoc/>
        public override string Kind { get { return kind; } }

        /// <inheritdoc/>
        protected internal override Shape2D CreateNew() { return new OutlineShape(kind, outline, first, handles, adjust); }

        /// <inheritdoc/>
        protected internal override void AddOutline(SKPath path, float hw, float hh) { outline(path, hw, hh, Adjustments); }

        /// <inheritdoc/>
        protected internal override Pixel[] GetAdjustHandles(float hw, float hh)
        {
            return handles != null ? handles(hw, hh, Adjustments) : new Pixel[0];
        }

        /// <inheritdoc/>
        protected internal override void SetAdjustment(int index, Pixel local, float hw, float hh)
        {
            if (adjust == null) return;
            adjust(index, local, hw, hh, Adjustments);
            for (int i = 0; i < Adjustments.Length; i++) Adjustments[i] = Math.Max(0, Math.Min(1, Adjustments[i]));
        }
    }
}
