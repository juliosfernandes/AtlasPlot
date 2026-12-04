using System;

namespace Plot3D
{
    /// <summary>Result of a successful hit test against an <see cref="IHitTestable"/>.</summary>
    public sealed class HitTestResult
    {
        public HitTestResult(IPlottable3D plottable, int index, Coordinates3D coordinates, float distancePx)
        {
            Plottable = plottable;
            Index = index;
            Coordinates = coordinates;
            DistancePx = distancePx;
        }

        /// <summary>The plottable that was hit.</summary>
        public IPlottable3D Plottable { get; private set; }

        /// <summary>Index of the element that was hit (point, vertex...). Meaning depends on the plottable.</summary>
        public int Index { get; private set; }

        /// <summary>Position of the hit element in data units.</summary>
        public Coordinates3D Coordinates { get; private set; }

        /// <summary>Distance in pixels between the cursor and the projected element.</summary>
        public float DistancePx { get; private set; }

        public override string ToString()
        {
            return Plottable.GetType().Name + " #" + Index + " " + Coordinates;
        }
    }

    public sealed class SelectionChangedEventArgs : EventArgs
    {
        public SelectionChangedEventArgs(HitTestResult hit) { Hit = hit; }

        /// <summary>The hit that caused the change, or null if the selection was cleared.</summary>
        public HitTestResult Hit { get; private set; }
    }
}
