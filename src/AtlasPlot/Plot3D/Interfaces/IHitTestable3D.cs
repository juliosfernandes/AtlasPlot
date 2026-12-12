namespace AtlasPlot.Plot3D
{
    /// <summary>Plottables that can tell which of their elements is under a given pixel.</summary>
    public interface IHitTestable3D
    {
        /// <summary>
        /// Returns the element closest to <paramref name="pixel"/> within <paramref name="tolerancePx"/>,
        /// or null. Uses the plottable's <see cref="IPlottable3D.Axes"/> (and its last <see cref="IAxes3D.Scene"/>).
        /// </summary>
        HitTestResult HitTest(Pixel pixel, float tolerancePx);
    }
}
