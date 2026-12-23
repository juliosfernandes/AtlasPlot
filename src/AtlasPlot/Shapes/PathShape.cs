using System;
using System.Collections.Generic;
using System.Linq;
using SkiaSharp;
using Coordinates = ScottPlot.Coordinates;
using Pixel = ScottPlot.Pixel;

namespace AtlasPlot.Shapes
{
    /// <summary>How the two tangents of a <see cref="PathNode"/> are tied, as Office's point types.</summary>
    public enum PathNodeType
    {
        /// <summary>The tangents move on their own: the path can turn sharply at the node.</summary>
        Corner,

        /// <summary>The tangents stay on one line, each with its own length: the path goes smoothly through the node.</summary>
        Smooth,

        /// <summary>The tangents stay on one line with the same length (Office's "straight point").</summary>
        Symmetric,
    }

    /// <summary>
    /// A point of a <see cref="PathShape"/> and its two tangents (Bézier control points), in fractions of the shape's
    /// box: (−0.5, −0.5) is its top left corner and (0.5, 0.5) its bottom right, before rotation. A tangent at the point
    /// itself means a straight segment on that side.
    /// </summary>
    public sealed class PathNode
    {
        /// <summary>A node at (<paramref name="x"/>, <paramref name="y"/>) with no tangents (straight segments).</summary>
        public PathNode(double x, double y, PathNodeType type = PathNodeType.Corner)
        {
            X = InX = OutX = x;
            Y = InY = OutY = y;
            Type = type;
        }

        /// <summary>The point, across the box (−0.5 to 0.5).</summary>
        public double X { get; set; }

        /// <summary>The point, down the box (−0.5 to 0.5).</summary>
        public double Y { get; set; }

        /// <summary>The control point of the segment that arrives at the node.</summary>
        public double InX { get; set; }

        /// <summary>The control point of the segment that arrives at the node.</summary>
        public double InY { get; set; }

        /// <summary>The control point of the segment that leaves the node.</summary>
        public double OutX { get; set; }

        /// <summary>The control point of the segment that leaves the node.</summary>
        public double OutY { get; set; }

        /// <summary>How the tangents are tied.</summary>
        public PathNodeType Type { get; set; }

        /// <summary>True when the segment that arrives at the node is curved on this side.</summary>
        public bool HasIn { get { return InX != X || InY != Y; } }

        /// <summary>True when the segment that leaves the node is curved on this side.</summary>
        public bool HasOut { get { return OutX != X || OutY != Y; } }

        /// <summary>A copy.</summary>
        public PathNode Clone() { return (PathNode)MemberwiseClone(); }

        internal bool SameAs(PathNode o)
        {
            return o != null && X == o.X && Y == o.Y && InX == o.InX && InY == o.InY && OutX == o.OutX && OutY == o.OutY && Type == o.Type;
        }

        internal void Offset(double dx, double dy)
        {
            X += dx; Y += dy; InX += dx; InY += dy; OutX += dx; OutY += dy;
        }
    }

    /// <summary>
    /// A path of straight and Bézier segments through <see cref="Nodes"/>, open or closed: what the Curve and Freeform
    /// tools draw, and what any shape becomes with <see cref="ShapeLayer.ConvertToPath"/>. In the Edit Points mode
    /// (<see cref="ShapeLayer.EditPoints"/>) the user moves, adds and deletes its nodes and tangents, as in PowerPoint.
    /// </summary>
    public class PathShape : Shape2D
    {
        /// <summary>An empty path.</summary>
        public PathShape() { }

        /// <inheritdoc/>
        public override string Kind { get { return "Path"; } }

        /// <summary>The nodes, in fractions of the shape's box (see <see cref="PathNode"/>).</summary>
        public List<PathNode> Nodes { get; private set; } = new List<PathNode>();

        /// <summary>True when a segment joins the last node to the first.</summary>
        public bool IsClosed { get; set; }

        /// <inheritdoc/>
        public override bool HasText { get { return IsClosed; } }

        /// <summary>
        /// A path through <paramref name="points"/> (in <paramref name="units"/>): straight segments, or a smooth curve
        /// through them (Catmull-Rom, as PowerPoint's Curve tool).
        /// </summary>
        public static PathShape Through(IList<Coordinates> points, bool closed, bool smooth, ShapeUnits units = ShapeUnits.Data)
        {
            var path = new PathShape { Units = units, IsClosed = closed };
            if (points == null || points.Count == 0) return path;
            double left = points.Min(p => p.X), right = points.Max(p => p.X), bottom = points.Min(p => p.Y), top = points.Max(p => p.Y);
            double w = Math.Max(right - left, 1e-9), h = Math.Max(top - bottom, 1e-9);
            path.Center = new Coordinates((left + right) / 2, (bottom + top) / 2);
            path.Width = w;
            path.Height = h;
            // in data units y goes up, in the box down
            double sign = units == ShapeUnits.Data ? -1 : 1;
            foreach (Coordinates p in points)
                path.Nodes.Add(new PathNode((p.X - path.Center.X) / w, sign * (p.Y - path.Center.Y) / h, smooth ? PathNodeType.Smooth : PathNodeType.Corner));
            if (smooth) path.SmoothTangents();
            return path;
        }

        /// <summary>Sets every node's tangents for a smooth curve through the nodes (Catmull-Rom).</summary>
        public void SmoothTangents()
        {
            int n = Nodes.Count;
            for (int i = 0; i < n; i++)
            {
                PathNode node = Nodes[i];
                bool first = i == 0 && !IsClosed, last = i == n - 1 && !IsClosed;
                PathNode prev = Nodes[(i - 1 + n) % n], next = Nodes[(i + 1) % n];
                if (first) prev = node;
                if (last) next = node;
                double tx = (next.X - prev.X) / 6, ty = (next.Y - prev.Y) / 6;
                node.InX = node.X - tx; node.InY = node.Y - ty;
                node.OutX = node.X + tx; node.OutY = node.Y + ty;
                node.Type = PathNodeType.Smooth;
            }
        }

        /// <inheritdoc/>
        protected internal override void AddOutline(SKPath path, float hw, float hh)
        {
            int n = Nodes.Count;
            if (n == 0) return;
            float sx = 2 * hw, sy = 2 * hh;
            Func<double, double, SKPoint> at = (x, y) => new SKPoint((float)(x * sx), (float)(y * sy));
            path.MoveTo(at(Nodes[0].X, Nodes[0].Y));
            int segments = IsClosed ? n : n - 1;
            for (int i = 0; i < segments; i++)
            {
                PathNode a = Nodes[i], b = Nodes[(i + 1) % n];
                if (!a.HasOut && !b.HasIn) path.LineTo(at(b.X, b.Y));
                else path.CubicTo(at(a.OutX, a.OutY), at(b.InX, b.InY), at(b.X, b.Y));
            }
            if (IsClosed) path.Close();
        }

        /// <inheritdoc/>
        protected internal override void SetPoints(IReadOnlyList<Pixel> points, bool closed, ShapeMap map) { ShapeLayer.SetPath(this, points, closed, false, map); }

        /// <inheritdoc/>
        protected internal override SKRect GetTextRect(float hw, float hh)
        {
            float p = TextPadding;
            return new SKRect(-hw + p, -hh + p, hw - p, hh - p);
        }

        /// <inheritdoc/>
        public override ShapeState GetState()
        {
            ShapeState s = base.GetState();
            s.Nodes = Nodes.Select(x => x.Clone()).ToArray();
            s.IsClosed = IsClosed;
            return s;
        }

        /// <inheritdoc/>
        public override void SetState(ShapeState state)
        {
            base.SetState(state);
            if (state.Nodes != null) Nodes = state.Nodes.Select(x => x.Clone()).ToList();
            IsClosed = state.IsClosed;
        }

        /// <summary>A node's point in local pixels (centered on the box, before rotation and flips).</summary>
        internal static Pixel Local(double x, double y, ShapeFrame f) { return new Pixel((float)(x * f.Width), (float)(y * f.Height)); }

        /// <summary>
        /// After its nodes moved: the box becomes the bounds of the path again, the nodes keep their place on screen.
        /// </summary>
        internal void FitBox(ShapeMap map)
        {
            ShapeFrame f = GetFrame(map);
            if (Nodes.Count == 0 || f.Width <= 0 || f.Height <= 0) return;
            SKRect b;
            using (var path = new SKPath())
            {
                AddOutline(path, f.Width / 2, f.Height / 2);
                b = path.TightBounds;
            }
            float w = Math.Max(1, b.Width), h = Math.Max(1, b.Height);
            // the bounds' center, in the box's own (flipped) axes, then on screen
            var mid = new Pixel(b.MidX * (f.FlipH ? -1 : 1), b.MidY * (f.FlipV ? -1 : 1));
            double scaleX = f.Width / w, scaleY = f.Height / h;
            foreach (PathNode node in Nodes)
            {
                node.X = (node.X - b.MidX / f.Width) * scaleX; node.Y = (node.Y - b.MidY / f.Height) * scaleY;
                node.InX = (node.InX - b.MidX / f.Width) * scaleX; node.InY = (node.InY - b.MidY / f.Height) * scaleY;
                node.OutX = (node.OutX - b.MidX / f.Width) * scaleX; node.OutY = (node.OutY - b.MidY / f.Height) * scaleY;
            }
            f.Center = f.ToWorld(mid);
            f.Width = w;
            f.Height = h;
            SetFrame(f, map);
        }
    }
}
