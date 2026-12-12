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

    /// <summary>
    /// One coordinate system in a <see cref="Figure"/>, after matplotlib's Axes: where it sits in the figure
    /// (<see cref="Placement"/>), whether it is drawn over others (<see cref="ZOrder"/>), and its plottables.
    /// Concrete axes (2D, 3D, ...) derive from this class; a figure can hold any number of them.
    /// </summary>
    public abstract class Axes
    {
        private int? zOrder;

        /// <summary>The figure this axes belongs to, or null before it is added to one.</summary>
        public Figure Figure { get; internal set; }

        /// <summary>Where the axes sits in its figure: a grid cell, a rectangle in the figure, or an inset in another axes.</summary>
        public Placement Placement { get; set; } = FigureRect.Full;

        /// <summary>
        /// Drawing order: an axes with a higher z-order is drawn over the ones below it and receives the mouse first.
        /// Unless set, an inset is one above the axes it sits in, and everything else is 0.
        /// </summary>
        public int ZOrder
        {
            get
            {
                if (zOrder.HasValue) return zOrder.Value;
                var inset = Placement as InsetRect;
                return inset != null && inset.Parent != null && inset.Parent != this ? inset.Parent.ZOrder + 1 : 0;
            }
            set { zOrder = value; }
        }

        /// <summary>Hidden axes are neither drawn nor hit by the mouse.</summary>
        public bool IsVisible { get; set; } = true;

        /// <summary>The coordinate system of this axes.</summary>
        public abstract CoordinateSystem CoordinateSystem { get; }

        /// <summary>The rectangle this axes occupied at the last layout of its figure, in figure pixels.</summary>
        public PixelRect LastRect { get; internal set; }

        public override string ToString()
        {
            return GetType().Name + " (" + CoordinateSystem + ", z " + ZOrder + ")";
        }
    }
}
