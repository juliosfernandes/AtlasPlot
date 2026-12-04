namespace Plot3D
{
    /// <summary>
    /// Anything that can draw itself into the 3D scene. Called with the OpenGL context current,
    /// depth testing enabled and the matrices of <see cref="RenderPack"/> already computed.
    /// </summary>
    public interface IRenderable3D
    {
        void Render(RenderPack rp);
    }
}
