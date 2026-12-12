namespace AtlasPlot.OpenGL
{
    /// <summary>
    /// OpenGL backend: renders the 3D axes of a figure with OpenGL and composites the Skia-drawn 2D layers as textures.
    /// </summary>
    /// <remarks>Skeleton: the OpenGL renderer comes from Plot3D in a later step.</remarks>
    public static class OpenGLBackend
    {
        /// <summary>The OpenGL profiles the backend targets.</summary>
        public static readonly string[] Profiles = { "OpenGL 3.3 core", "OpenGL ES 3.0" };
    }
}
