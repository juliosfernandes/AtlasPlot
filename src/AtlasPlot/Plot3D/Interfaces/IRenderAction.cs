namespace AtlasPlot.Plot3D
{
    /// <summary>
    /// One step of the render pipeline. <see cref="RenderManager.RenderActions"/> holds the ordered list,
    /// which users may reorder, remove from or extend.
    /// </summary>
    public interface IRenderAction
    {
        /// <summary>Does this step of the render.</summary>
        void Render(RenderPack rp);
    }
}
