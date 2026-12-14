using System;
using Pixel = ScottPlot.Pixel;

namespace AtlasPlot
{
    /// <summary>What kind of element a hit test found.</summary>
    public enum HitElementKind
    {
        /// <summary>A data point (scatter marker).</summary>
        Point,

        /// <summary>A mesh vertex / grid node.</summary>
        Vertex,

        /// <summary>A mesh face (quad or triangle) that contains the pixel.</summary>
        Face,

        /// <summary>A line or segment.</summary>
        Line,

        /// <summary>A part only the plottable knows (a handle, a label...): see <see cref="HitTestResult.Tag"/>.</summary>
        Part,
    }

    /// <summary>
    /// What a hit test found: which plottable, which of its items, how far from the mouse, and anything else the
    /// plottable wants to remember in <see cref="Tag"/>. The same in 2D and 3D. The axes passes it on to
    /// <see cref="ISelectable.Select"/>, <see cref="IDraggable.BeginDrag"/> and <see cref="IHighlightable.Highlight"/>,
    /// and the interaction events carry it (<see cref="Interactivity.FigureActionEventArgs.Hit"/>).
    /// </summary>
    public sealed class HitTestResult
    {
        /// <summary>A hit on item <paramref name="index"/> of <paramref name="plottable"/>, at <paramref name="coordinates"/>, <paramref name="distance"/> pixels from the mouse.</summary>
        public HitTestResult(object plottable, int index, Coordinates3D coordinates, float distance)
            : this(plottable, index, coordinates, distance, 0.0, HitElementKind.Point)
        {
        }

        /// <summary>A hit with a depth (3D: smaller is closer to the camera) and a kind of item.</summary>
        public HitTestResult(object plottable, int index, Coordinates3D coordinates, float distance,
                             double depth, HitElementKind kind)
        {
            Plottable = plottable;
            Index = index;
            Coordinates = coordinates;
            Distance = distance;
            Depth = depth;
            Kind = kind;
            Pixel = new Pixel(float.NaN, float.NaN);
        }

        /// <summary>The plottable that was hit (a ScottPlot.IPlottable in 2D, a 3D plottable in 3D).</summary>
        public object Plottable { get; private set; }

        /// <summary>Index of the element that was hit (point, vertex, face...). Meaning depends on the plottable.</summary>
        public int Index { get; private set; }

        /// <summary>Position of the hit in data units (for faces, the point under the pixel); Z is 0 in 2D.</summary>
        public Coordinates3D Coordinates { get; private set; }

        /// <summary>Distance in pixels between the cursor and the element (0 when the pixel is inside a face).</summary>
        public float Distance { get; private set; }

        /// <summary>Normalized device depth of the hit (smaller = closer to the camera; 0 in 2D). Breaks ties between hits.</summary>
        public double Depth { get; private set; }

        /// <summary>What kind of item was hit: a point, a vertex, a face, a line or a part.</summary>
        public HitElementKind Kind { get; private set; }

        /// <summary>
        /// The pixel that was tested (the mouse), in the plottable's drawing pixels: figure pixels in 2D, the axes'
        /// viewport pixels in 3D. Set by the axes after the plottable's hit test.
        /// </summary>
        public Pixel Pixel { get; internal set; }

        /// <summary>
        /// Free slot for the plottable that produced the hit: any detail it needs later (when selecting, dragging,
        /// highlighting or rendering), such as which handle was grabbed, grid indices or the triangle hit.
        /// </summary>
        public object Tag { get; set; }

        /// <summary>True if <paramref name="other"/> is a better hit: closer in pixels, or as close and nearer the camera.</summary>
        public bool IsBetterThan(HitTestResult other)
        {
            if (other == null) return true;
            if (Math.Abs(Distance - other.Distance) > 1e-3f) return Distance < other.Distance;
            return Depth < other.Depth;
        }

        /// <inheritdoc/>
        public override string ToString()
        {
            return (Plottable == null ? "?" : Plottable.GetType().Name) + " " + Kind + " #" + Index + " " + Coordinates;
        }
    }
}
