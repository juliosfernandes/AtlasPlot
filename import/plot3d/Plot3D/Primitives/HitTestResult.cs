using System;
using OpenTK;

namespace Plot3D
{
    /// <summary>Result of a successful hit test against an <see cref="IHitTestable"/>.</summary>
    public sealed class HitTestResult
    {
        public HitTestResult(IPlottable3D plottable, int index, Vector3d dataPoint, float distancePx)
        {
            Plottable = plottable;
            Index = index;
            DataPoint = dataPoint;
            DistancePx = distancePx;
        }

        /// <summary>The plottable that was hit.</summary>
        public IPlottable3D Plottable { get; private set; }

        /// <summary>Index of the element that was hit (point, vertex...). Meaning depends on the plottable.</summary>
        public int Index { get; private set; }

        /// <summary>Position of the hit element in data coordinates.</summary>
        public Vector3d DataPoint { get; private set; }

        /// <summary>Distance in pixels between the cursor and the projected element.</summary>
        public float DistancePx { get; private set; }

        public override string ToString()
        {
            return string.Format("{0} #{1} ({2:G5}, {3:G5}, {4:G5})",
                Plottable.GetType().Name, Index, DataPoint.X, DataPoint.Y, DataPoint.Z);
        }
    }

    public sealed class SelectionChangedEventArgs : EventArgs
    {
        public SelectionChangedEventArgs(HitTestResult hit) { Hit = hit; }

        /// <summary>The hit that caused the change, or null if the selection was cleared.</summary>
        public HitTestResult Hit { get; private set; }
    }
}
