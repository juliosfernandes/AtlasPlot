namespace AtlasPlot.Plot3D
{
    public interface IColormap
    {
        string Name { get; }

        /// <summary>Color for a normalized value in [0, 1] (values outside are clamped).</summary>
        Color GetColor(double fraction);
    }
}
