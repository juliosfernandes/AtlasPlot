namespace Plot3D
{
    /// <summary>Plottables that can tell which of their elements is under a given pixel.</summary>
    public interface IHitTestable
    {
        /// <summary>
        /// Returns the element closest to <paramref name="pixel"/> within <paramref name="tolerancePx"/>,
        /// or null if nothing is close enough.
        /// </summary>
        HitTestResult HitTest(PlotTransform transform, Pixel pixel, float tolerancePx);
    }
}
