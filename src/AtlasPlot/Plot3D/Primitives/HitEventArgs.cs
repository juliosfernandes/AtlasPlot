using System;

namespace AtlasPlot.Plot3D
{
    /// <summary>The element under the mouse changed.</summary>
    public sealed class HoverChangedEventArgs : EventArgs
    {
        /// <summary>The hover moved from <paramref name="previous"/> to <paramref name="current"/> (either may be null).</summary>
        public HoverChangedEventArgs(HitTestResult current, HitTestResult previous)
        {
            Current = current;
            Previous = previous;
        }

        /// <summary>The element/plottable now under the cursor, or null.</summary>
        public HitTestResult Current { get; private set; }

        /// <summary>What was hovered before, or null.</summary>
        public HitTestResult Previous { get; private set; }
    }

    /// <summary>The selection changed.</summary>
    public sealed class SelectionChangedEventArgs : EventArgs
    {
        /// <summary>A change caused by <paramref name="hit"/> (null: cleared).</summary>
        public SelectionChangedEventArgs(HitTestResult hit) { Hit = hit; }

        /// <summary>The hit that caused the change, or null if the selection was cleared.</summary>
        public HitTestResult Hit { get; private set; }
    }
}
