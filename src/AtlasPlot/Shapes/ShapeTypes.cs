using System;
using System.Linq;
using Coordinates = ScottPlot.Coordinates;

namespace AtlasPlot.Shapes
{
    /// <summary>What a shape's position and size are measured in.</summary>
    public enum ShapeUnits
    {
        /// <summary>Data coordinates of the axes: the shape follows pan and zoom.</summary>
        Data,

        /// <summary>Pixels from the top left corner of the data area: the shape stays where it is on screen.</summary>
        Pixels,
    }

    /// <summary>What the next left press in a <see cref="ShapeLayer"/> does.</summary>
    public enum ShapeTool
    {
        /// <summary>Selects, moves and edits shapes.</summary>
        Select,

        /// <summary>Draws a <see cref="LineShape"/>.</summary>
        Line,

        /// <summary>Draws a <see cref="LineShape"/> with an arrowhead at its end.</summary>
        Arrow,

        /// <summary>Draws a <see cref="LineShape"/> with an arrowhead at each end.</summary>
        DoubleArrow,

        /// <summary>Draws a <see cref="RectangleShape"/>.</summary>
        Rectangle,

        /// <summary>Draws a <see cref="RectangleShape"/> with rounded corners.</summary>
        RoundedRectangle,

        /// <summary>Draws an <see cref="EllipseShape"/>.</summary>
        Ellipse,

        /// <summary>Draws a <see cref="DiamondShape"/>.</summary>
        Diamond,

        /// <summary>Draws a <see cref="TextBoxShape"/> and starts typing in it.</summary>
        TextBox,

        /// <summary>Draws an <see cref="ElbowLineShape"/>.</summary>
        Elbow,

        /// <summary>
        /// Draws a smooth <see cref="PathShape"/> through the points clicked; a double click or Enter ends it, a click on
        /// the first point closes it.
        /// </summary>
        Curve,

        /// <summary>
        /// Draws a <see cref="PathShape"/> of straight segments between the points clicked, and by hand while the
        /// button is held; a double click or Enter ends it, a click on the first point closes it.
        /// </summary>
        Freeform,

        /// <summary>Draws a <see cref="PathShape"/> by hand while the button is held (closed when it ends where it began).</summary>
        Scribble,

        /// <summary>Draws an isosceles <see cref="TriangleShape"/>.</summary>
        Triangle,

        /// <summary>Draws a right <see cref="TriangleShape"/>.</summary>
        RightTriangle,

        /// <summary>Draws a <see cref="ParallelogramShape"/>.</summary>
        Parallelogram,

        /// <summary>Draws a <see cref="TrapezoidShape"/>.</summary>
        Trapezoid,

        /// <summary>Draws a pentagon (<see cref="RegularPolygonShape"/>).</summary>
        Pentagon,

        /// <summary>Draws a hexagon (<see cref="RegularPolygonShape"/>).</summary>
        Hexagon,

        /// <summary>Draws an octagon (<see cref="RegularPolygonShape"/>).</summary>
        Octagon,

        /// <summary>Draws a five-pointed <see cref="StarShape"/>.</summary>
        Star,

        /// <summary>Draws an <see cref="ArcShape"/>.</summary>
        Arc,

        /// <summary>Draws a <see cref="PieShape"/>.</summary>
        Pie,

        /// <summary>Draws a <see cref="BlockArrowShape"/>.</summary>
        BlockArrow,

        /// <summary>Draws a <see cref="CalloutShape"/> and starts typing in it.</summary>
        Callout,

        /// <summary>Draws the shape of a tool of the application's own, <see cref="ShapeLayer.CustomTool"/>.</summary>
        Custom,
    }

    /// <summary>Whether the user edits the shapes of a <see cref="ShapeLayer"/>.</summary>
    public enum ShapeLayerMode
    {
        /// <summary>
        /// The shapes are drawn and the mouse edits them: a left press selects, moves, draws with the tool or starts a
        /// selection rectangle. Other buttons and the wheel still pan and zoom.
        /// </summary>
        Edit,

        /// <summary>The shapes are only drawn; the axes pan and zoom as usual.</summary>
        View,
    }

    /// <summary>The end of a <see cref="LineShape"/>.</summary>
    public enum LineCap
    {
        /// <summary>A plain end.</summary>
        None,

        /// <summary>A filled arrowhead.</summary>
        Arrow,

        /// <summary>A filled circle.</summary>
        Oval,
    }

    /// <summary>What changed in a shape (<see cref="ShapeChangingEventArgs"/>, <see cref="ShapeChangedEventArgs"/>).</summary>
    public enum ShapeChange
    {
        /// <summary>The shape was drawn or added.</summary>
        Create,

        /// <summary>The shape was deleted.</summary>
        Delete,

        /// <summary>Moved (dragged, or the arrow keys).</summary>
        Move,

        /// <summary>Resized with a handle (or a line's end moved).</summary>
        Resize,

        /// <summary>Turned with the rotation handle.</summary>
        Rotate,

        /// <summary>A yellow adjustment handle changed its geometry (a corner radius).</summary>
        Adjust,

        /// <summary>Its text was edited.</summary>
        Text,

        /// <summary>Its points or tangents were edited (Edit Points), or it became a path.</summary>
        Points,

        /// <summary>What a shape keeps of its own changed, by a handle, a gesture or a key of its own.</summary>
        Data,

        /// <summary>Several properties changed at once (undo, redo, <see cref="ShapeLayer.Edit"/>).</summary>
        Other,
    }

    /// <summary>
    /// The geometry and text of a shape at one moment: what <see cref="ShapeLayer.Changing"/> proposes, what
    /// <see cref="ShapeLayer.Changed"/> reports before and after, and what undo restores.
    /// </summary>
    public sealed class ShapeState
    {
        /// <summary>The center (data units or pixels, as the shape's <see cref="Shape2D.Units"/>).</summary>
        public Coordinates Center { get; set; }

        /// <summary>The width, in the shape's units.</summary>
        public double Width { get; set; }

        /// <summary>The height, in the shape's units.</summary>
        public double Height { get; set; }

        /// <summary>Degrees, clockwise on screen.</summary>
        public double Rotation { get; set; }

        /// <summary>Mirrored left to right.</summary>
        public bool FlipH { get; set; }

        /// <summary>Mirrored top to bottom.</summary>
        public bool FlipV { get; set; }

        /// <summary>The values of the yellow handles (a copy).</summary>
        public double[] Adjustments { get; set; } = new double[0];

        /// <summary>A line's first end (lines only).</summary>
        public Coordinates Start { get; set; }

        /// <summary>A line's second end (lines only).</summary>
        public Coordinates End { get; set; }

        /// <summary>The text inside the shape.</summary>
        public string Text { get; set; } = "";

        /// <summary>A path's nodes (paths only; copies).</summary>
        public PathNode[] Nodes { get; set; }

        /// <summary>A path's last node joins its first (paths only).</summary>
        public bool IsClosed { get; set; }

        /// <summary>What a shape of the application's own keeps besides (<see cref="Shape2D.WriteData"/>; a copy), or null.</summary>
        public ShapeData Data { get; set; }

        /// <summary>A copy.</summary>
        public ShapeState Clone()
        {
            var copy = (ShapeState)MemberwiseClone();
            copy.Adjustments = (double[])Adjustments.Clone();
            if (Data != null) copy.Data = Data.Clone();
            if (Nodes != null) copy.Nodes = Nodes.Select(n => n.Clone()).ToArray();
            return copy;
        }

        internal bool SameAs(ShapeState o)
        {
            if (o == null) return false;
            if (!Center.Equals(o.Center) || Width != o.Width || Height != o.Height || Rotation != o.Rotation) return false;
            if (FlipH != o.FlipH || FlipV != o.FlipV || !Start.Equals(o.Start) || !End.Equals(o.End) || Text != o.Text) return false;
            if (Adjustments.Length != o.Adjustments.Length) return false;
            for (int i = 0; i < Adjustments.Length; i++) if (Adjustments[i] != o.Adjustments[i]) return false;
            if ((Data == null) != (o.Data == null) || (Data != null && !Data.SameAs(o.Data))) return false;
            if (IsClosed != o.IsClosed || (Nodes == null) != (o.Nodes == null)) return false;
            if (Nodes != null)
            {
                if (Nodes.Length != o.Nodes.Length) return false;
                for (int i = 0; i < Nodes.Length; i++) if (!Nodes[i].SameAs(o.Nodes[i])) return false;
            }
            return true;
        }
    }

    /// <summary>
    /// A shape is about to change while the user drags or types (<see cref="ShapeLayer.Changing"/>), at every step of
    /// the gesture. Change <see cref="Proposed"/> to constrain it (snap, keep it inside an area) or set
    /// <see cref="Cancel"/> to keep the shape as it is for this step.
    /// </summary>
    public sealed class ShapeChangingEventArgs : EventArgs
    {
        internal ShapeChangingEventArgs(Shape2D shape, ShapeChange kind, ShapeState before, ShapeState proposed)
        {
            Shape = shape; Kind = kind; Before = before; Proposed = proposed;
        }

        /// <summary>The shape.</summary>
        public Shape2D Shape { get; private set; }

        /// <summary>What the gesture changes.</summary>
        public ShapeChange Kind { get; private set; }

        /// <summary>The shape when the gesture started.</summary>
        public ShapeState Before { get; private set; }

        /// <summary>What the shape becomes at this step: change it to constrain the gesture.</summary>
        public ShapeState Proposed { get; private set; }

        /// <summary>True: the shape stays as it is for this step.</summary>
        public bool Cancel { get; set; }
    }

    /// <summary>A shape changed (<see cref="ShapeLayer.Changed"/>, <see cref="Shape2D.Changed"/>): once per gesture, undo or edit.</summary>
    public sealed class ShapeChangedEventArgs : EventArgs
    {
        internal ShapeChangedEventArgs(Shape2D shape, ShapeChange kind, ShapeState before, ShapeState after, bool isUser)
        {
            Shape = shape; Kind = kind; Before = before; After = after; IsUser = isUser;
        }

        /// <summary>The shape.</summary>
        public Shape2D Shape { get; private set; }

        /// <summary>What changed.</summary>
        public ShapeChange Kind { get; private set; }

        /// <summary>The shape before (null when it was created).</summary>
        public ShapeState Before { get; private set; }

        /// <summary>The shape after (null when it was deleted).</summary>
        public ShapeState After { get; private set; }

        /// <summary>True when the user changed it with the mouse or the keyboard; false for code, undo and redo.</summary>
        public bool IsUser { get; private set; }
    }
}
