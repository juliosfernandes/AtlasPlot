namespace AtlasPlot.Native
{
    /// <summary>How a <see cref="FigureForm"/> draws its figure.</summary>
    public enum NativeRendering
    {
        /// <summary>OpenGL when the machine has OpenGL 3.3, otherwise Skia (the default).</summary>
        Auto,

        /// <summary>
        /// 3D axes on the GPU, everything else drawn by Skia and composited as textures. Falls back to Skia, with
        /// <see cref="FigureForm.FallbackReason"/> telling why, if OpenGL 3.3 is not available.
        /// </summary>
        OpenGL,

        /// <summary>Everything with Skia on the CPU, the same drawing as the image files. Works everywhere.</summary>
        Skia,
    }
}
