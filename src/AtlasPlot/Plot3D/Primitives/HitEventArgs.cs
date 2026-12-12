using System;

namespace AtlasPlot.Plot3D
{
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
