namespace AtlasPlot.Plot3D
{
    /// <summary>Plottables whose elements can be selected (and drawn highlighted).</summary>
    public interface ISelectable3D
    {
        bool IsSelected { get; }

        /// <summary>
        /// Selects the element described by <paramref name="hit"/>. If <paramref name="additive"/> is true the
        /// element is toggled and the existing selection kept; otherwise it replaces the selection.
        /// </summary>
        void Select(HitTestResult hit, bool additive);

        void ClearSelection();
    }
}
