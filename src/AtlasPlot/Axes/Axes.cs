using Pixel = ScottPlot.Pixel;
using PixelRect = ScottPlot.PixelRect;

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

        /// <summary>A plottable that can be pressed and clicked (<see cref="IClickable"/>).</summary>
        Click,

        /// <summary>A plottable told when the pointer comes over it and leaves (<see cref="IHoverable"/>).</summary>
        Hover,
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

        /// <summary>
        /// A number that changes with the view (the limits of the axis, the camera), so that a partial frame finds the axes
        /// that moved with another. The data is not in it: after a change of the data, call <see cref="FigureElement.Invalidate"/>.
        /// </summary>
        internal virtual long ViewStamp { get { return 0; } }

        /// <summary>Adds <paramref name="value"/> to a <see cref="ViewStamp"/>.</summary>
        internal static long Stamp(long stamp, double value)
        {
            unchecked
            {
                ulong h = ((ulong)stamp ^ (ulong)System.BitConverter.DoubleToInt64Bits(value)) * 0x9E3779B97F4A7C15UL;
                return (long)(h ^ (h >> 32));
            }
        }

        private readonly System.Collections.Generic.Dictionary<string, ScottPlot.Color> themed = new System.Collections.Generic.Dictionary<string, ScottPlot.Color>();

        /// <summary>Gives this axes the colors of <paramref name="theme"/>, except those changed by hand.</summary>
        internal virtual void ApplyTheme(Theme theme) { }

        /// <summary>
        /// Sets a color to <paramref name="value"/> while it is still the one it was made with
        /// (<paramref name="initial"/>) or the one the last theme gave it; <paramref name="name"/> tells it from the others.
        /// </summary>
        internal void Tint(string name, ScottPlot.Color now, ScottPlot.Color initial, ScottPlot.Color value, System.Action<ScottPlot.Color> set)
        {
            ScottPlot.Color last;
            if (!now.Equals(initial) && !(themed.TryGetValue(name, out last) && now.Equals(last))) return;
            themed[name] = value;
            if (!now.Equals(value)) set(value);
        }

        private readonly System.Collections.Generic.HashSet<Interactivity.FigureIntent> disabled =
            new System.Collections.Generic.HashSet<Interactivity.FigureIntent>();

        /// <summary>
        /// Turns off what the user can do in this axes, as MATLAB's <c>disableDefaultInteractivity</c> or matplotlib's
        /// <c>set_navigate(False)</c>: the gestures bound to these intents (<c>FigureIntent.Pan</c>, <c>Zoom</c>,
        /// <c>Rotate</c>, <c>SelectRegion</c>...) do nothing here. Code can still change the axes.
        /// </summary>
        public void Disable(params Interactivity.FigureIntent[] intents)
        {
            foreach (Interactivity.FigureIntent intent in intents) if (intent != null) disabled.Add(intent);
        }

        /// <summary>Turns back on intents turned off with <see cref="Disable"/> (none given: all of them).</summary>
        public void Enable(params Interactivity.FigureIntent[] intents)
        {
            if (intents == null || intents.Length == 0) disabled.Clear();
            else foreach (Interactivity.FigureIntent intent in intents) disabled.Remove(intent);
        }

        /// <summary>Whether the user can do <paramref name="intent"/> in this axes (not turned off with <see cref="Disable"/>).</summary>
        public bool IsEnabled(Interactivity.FigureIntent intent) { return intent == null || !disabled.Contains(intent); }

        /// <summary>False to turn off every gesture in this axes (pan, zoom, rotate, selection, dragging); default true.</summary>
        public bool IsInteractive { get { return isInteractive; } set { SetProperty(ref isInteractive, value); } }
        private bool isInteractive = true;

        /// <summary>
        /// The part of this axes under <paramref name="pixel"/> (figure pixels): the data area, the tick labels or the
        /// label of an axis (and which axis), the title, or a margin. A 3D axes tells only its view (the data area).
        /// </summary>
        public virtual AxesPartHit PartAt(Pixel pixel)
        {
            return new AxesPartHit(this, LastRect.Contains(pixel) ? AxesPart.DataArea : AxesPart.None);
        }

        /// <inheritdoc/>
        public override string ToString()
        {
            return GetType().Name + " (" + CoordinateSystem + ", z " + ZIndex + ")";
        }

        /// <summary>
        /// The best hit among this axes' plottables at <paramref name="pixel"/> (figure pixels), or null: the nearest,
        /// the topmost on a tie. <paramref name="purpose"/> says which plottables take part (those that can be
        /// selected, dragged, highlighted, or any). This asks the axes, which asks its plottables through
        /// <see cref="IHitTestable.HitTest"/> with its <c>HitTolerance</c>; a plottable answers only for itself.
        /// </summary>
        public virtual HitTestResult HitTest(Pixel pixel, HitTestPurpose purpose = HitTestPurpose.Any)
        {
            return null;
        }

        // What the axes does with its plottables when the user selects, hovers or drags. The default does nothing;
        // each kind of axes passes the action on to the plottables that can take it (ISelectable, ISelectableRegion,
        // IHighlightable, IDraggable).

        /// <summary>
        /// Selects what <paramref name="hit"/> found; <paramref name="add"/> keeps the current selection (Ctrl),
        /// otherwise it is replaced. A null hit (a click on nothing) clears the selection unless <paramref name="add"/>.
        /// </summary>
        public virtual void Select(HitTestResult hit, bool add)
        {
        }

        /// <summary>Deselects everything in this axes.</summary>
        public virtual void ClearSelection()
        {
        }

        /// <summary>Selects (or, with <paramref name="deselect"/>, deselects) the items inside <paramref name="rectangle"/> (figure pixels).</summary>
        public virtual void SelectRegion(PixelRect rectangle, bool deselect)
        {
        }

        /// <summary>
        /// Shows what <see cref="SelectRegion"/> would select (or deselect) in <paramref name="rectangle"/>, without
        /// selecting it: the plottables that can (<see cref="ISelectionPreview"/>) show it while the rectangle is dragged.
        /// </summary>
        public virtual void PreviewSelectRegion(PixelRect rectangle, bool deselect)
        {
        }

        /// <summary>Ends <see cref="PreviewSelectRegion"/>: the plottables show their selection as it is.</summary>
        public virtual void EndSelectionPreview()
        {
        }

        /// <summary>Highlights what <paramref name="hit"/> found, or nothing when it is null. Returns true if something changed.</summary>
        public virtual bool Hover(HitTestResult hit)
        {
            return false;
        }

        /// <summary>Starts dragging what <paramref name="hit"/> found; false if it cannot be dragged (or the hit is null).</summary>
        public virtual bool BeginDrag(HitTestResult hit)
        {
            return false;
        }

        /// <summary>Moves what is being dragged so that it follows the mouse, now at <paramref name="pixel"/> (figure pixels).</summary>
        public virtual void DragTo(Pixel pixel)
        {
        }

        /// <summary>Ends the drag.</summary>
        public virtual void EndDrag()
        {
        }
    }
}
