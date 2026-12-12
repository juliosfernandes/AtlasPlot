namespace AtlasPlot
{
    /// <summary>The coordinate system of an axes: how data coordinates map onto the 2D canvas or the 3D scene.</summary>
    public enum CoordinateSystem
    {
        /// <summary>(x, y) on a plane.</summary>
        Cartesian2D,

        /// <summary>(r, θ) on a plane.</summary>
        Polar,

        /// <summary>(x, y, z) in space.</summary>
        Cartesian3D,

        /// <summary>(r, θ, z) in space.</summary>
        Cylindrical,

        /// <summary>(r, θ, φ) in space.</summary>
        Spherical,
    }

    /// <summary>Which plottables a hit test considers.</summary>
    public enum HitTestPurpose
    {
        /// <summary>Every hit-testable plottable.</summary>
        Any,

        /// <summary>Plottables that can be selected (<see cref="ISelectable"/>).</summary>
        Select,

        /// <summary>Plottables that can be dragged (<see cref="IDraggable"/>).</summary>
        Drag,

        /// <summary>Plottables that highlight the item under the mouse.</summary>
        Highlight,
    }

    /// <summary>
    /// One coordinate system in a <see cref="Figure"/>, after matplotlib's Axes: a <see cref="FigureElement"/> that
    /// holds plottables and draws them in its rectangle. Concrete axes (2D, polar, 3D) derive from this class; a figure
    /// can hold any number of them.
    /// </summary>
    public abstract class Axes : FigureElement
    {
        /// <summary>The coordinate system of this axes.</summary>
        public abstract CoordinateSystem CoordinateSystem { get; }

        public override string ToString()
        {
            return GetType().Name + " (" + CoordinateSystem + ", z " + ZOrder + ")";
        }

        /// <summary>
        /// The best hit among this axes' plottables at <paramref name="pixel"/> (figure pixels), or null: the nearest,
        /// the topmost on a tie. <paramref name="purpose"/> says which plottables take part (those that can be
        /// selected, dragged, highlighted, or any).
        /// </summary>
        public virtual HitTestResult HitTest(Pixel pixel, HitTestPurpose purpose = HitTestPurpose.Any)
        {
            return null;
        }
    }
}
