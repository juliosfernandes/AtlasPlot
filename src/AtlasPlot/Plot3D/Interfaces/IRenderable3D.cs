namespace AtlasPlot.Plot3D
{
    /// <summary>
    /// Something drawn inside the axes, in data units. Called by render actions with the GL context current,
    /// depth testing enabled and <see cref="IPlottable3D.Axes"/> already holding this frame's scene.
    /// The axes themselves are not renderables: they are drawn by dedicated render actions.
    /// </summary>
    public interface IRenderable3D
    {
        /// <summary>Draws with the backend and scene in <paramref name="rp"/>.</summary>
        void Render(RenderPack rp);
    }
}
