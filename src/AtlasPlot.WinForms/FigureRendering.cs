namespace AtlasPlot.WinForms
{
    /// <summary>How a <see cref="FigureControl"/> or a <see cref="Native.FigureForm"/> draws its figure.</summary>
    public enum FigureRendering
    {
        /// <summary>OpenGL when the machine has OpenGL 3.3, otherwise Skia (the default).</summary>
        Auto,

        /// <summary>
        /// 3D axes on the GPU, everything else drawn by Skia and composited as textures. Falls back to Skia, with
        /// <see cref="FigureControl.LastRenderError"/> telling why, if OpenGL 3.3 is not available.
        /// </summary>
        OpenGL,

        /// <summary>Everything with Skia on the CPU, the same drawing as the image files. Works everywhere.</summary>
        Skia,
    }
}
