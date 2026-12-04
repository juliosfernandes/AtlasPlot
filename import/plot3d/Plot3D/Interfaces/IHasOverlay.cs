namespace Plot3D
{
    /// <summary>
    /// Objects that draw 2D content (text, markers) in screen space on top of the 3D scene,
    /// with depth testing disabled. Use <see cref="RenderPack.Transform"/> to project data points to pixels.
    /// </summary>
    public interface IHasOverlay
    {
        void RenderOverlay(RenderPack rp);
    }
}
