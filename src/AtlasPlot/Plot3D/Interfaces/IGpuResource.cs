namespace AtlasPlot.Plot3D
{
    /// <summary>
    /// Objects that own OpenGL objects (buffers, textures...). <see cref="ReleaseGpuResources"/> is always called
    /// by the render thread with the context current; objects removed from the plot are released at the start
    /// of the next frame.
    /// </summary>
    public interface IGpuResource
    {
        /// <summary>Frees the GPU buffers; they are built again when needed.</summary>
        void ReleaseGpuResources();
    }
}
