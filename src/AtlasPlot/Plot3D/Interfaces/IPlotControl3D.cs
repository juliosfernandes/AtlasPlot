using AtlasPlot.Plot3D.Interactivity;

namespace AtlasPlot.Plot3D
{
    /// <summary>Implemented by UI controls that host a <see cref="Plot"/> (WinForms, WPF...).</summary>
    public interface IPlotControl3D
    {
        Plot Plot { get; }
        Plot3DInputProcessor Plot3DInputProcessor { get; }

        /// <summary>Requests a redraw (asynchronously is fine).</summary>
        void Refresh();
    }
}
