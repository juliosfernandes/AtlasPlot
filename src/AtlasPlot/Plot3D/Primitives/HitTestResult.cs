using System;

namespace AtlasPlot.Plot3D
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
    }

    /// <summary>Result of a successful hit test against an <see cref="IHitTestable3D"/>.</summary>
    public sealed class HitTestResult
    {
        public HitTestResult(IPlottable3D plottable, int index, Coordinates3D coordinates, float distancePx)
            : this(plottable, index, coordinates, distancePx, 0.0, HitElementKind.Point)
        {
        }

        public HitTestResult(IPlottable3D plottable, int index, Coordinates3D coordinates, float distancePx,
                             double depth, HitElementKind kind)
        {
            Plottable = plottable;
            Index = index;
            Coordinates = coordinates;
            DistancePx = distancePx;
            Depth = depth;
            Kind = kind;
        }

        /// <summary>The plottable that was hit.</summary>
        public IPlottable3D Plottable { get; private set; }

        /// <summary>Index of the element that was hit (point, vertex, face...). Meaning depends on the plottable.</summary>
        public int Index { get; private set; }

        /// <summary>Position of the hit in data units (for faces, the point under the pixel).</summary>
        public Coordinates3D Coordinates { get; private set; }

        /// <summary>Distance in pixels between the cursor and the element (0 when the pixel is inside a face).</summary>
        public float DistancePx { get; private set; }

        /// <summary>Normalized device depth of the hit (smaller = closer to the camera). Breaks ties between hits.</summary>
        public double Depth { get; private set; }

        public HitElementKind Kind { get; private set; }

        /// <summary>
        /// Free slot for the renderable that produced the hit: it can store any internal detail it needs later
        /// (when selecting, highlighting or rendering), e.g. grid indices, the triangle hit, barycentric weights.
        /// </summary>
        public object Tag { get; set; }

        /// <summary>True if <paramref name="other"/> is a better hit: closer in pixels, or as close and nearer the camera.</summary>
        public bool IsBetterThan(HitTestResult other)
        {
            if (other == null) return true;
            if (Math.Abs(DistancePx - other.DistancePx) > 1e-3f) return DistancePx < other.DistancePx;
            return Depth < other.Depth;
        }

        public override string ToString()
        {
            return Plottable.GetType().Name + " " + Kind + " #" + Index + " " + Coordinates;
        }
    }

    public sealed class HoverChangedEventArgs : EventArgs
    {
        public HoverChangedEventArgs(HitTestResult current, HitTestResult previous)
        {
            Current = current;
            Previous = previous;
        }

        /// <summary>The element/plottable now under the cursor, or null.</summary>
        public HitTestResult Current { get; private set; }

        public HitTestResult Previous { get; private set; }
    }

    public sealed class SelectionChangedEventArgs : EventArgs
    {
        public SelectionChangedEventArgs(HitTestResult hit) { Hit = hit; }

        /// <summary>The hit that caused the change, or null if the selection was cleared.</summary>
        public HitTestResult Hit { get; private set; }
    }
}
