using System;
using OpenTK;

namespace Plot3D.Rendering
{
    /// <summary>
    /// A drawing engine (the role SkiaSharp's canvas plays in ScottPlot). Renderables never call a graphics
    /// API directly: they hand <see cref="MeshData"/> and text to the backend of the current
    /// <see cref="RenderPack"/>. Implementations: <c>OpenGlBackend</c> (interactive, GPU), <c>SvgBackend</c>
    /// (vector export) and, in Plot3D.Skia, <c>SkiaBackend</c> (PNG/JPEG/PDF/SVG).
    /// </summary>
    public interface IRenderBackend : IDisposable
    {
        string Name { get; }

        /// <summary>True for backends that keep compiled geometry between frames (GPU), false for one-shot exporters.</summary>
        bool IsInteractive { get; }

        void BeginFrame(PixelSize size);

        void Clear(Color background);

        void EndFrame();

        /// <summary>Restricts drawing to a rectangle given in pixels (origin top-left).</summary>
        void SetViewport(int x, int y, int width, int height);

        void ResetViewport();

        /// <param name="mesh">Geometry in the space that <paramref name="toClip"/> starts from (usually data units).</param>
        /// <param name="kind">How vertices/indices are assembled.</param>
        /// <param name="toClip">Row-vector matrix (OpenTK convention) to clip space, e.g. <c>Axes.DataToClip</c>.</param>
        void Draw(MeshData mesh, PrimitiveKind kind, Matrix4 toClip, DrawStyle style);

        /// <summary>Screen-space text, always on top. <paramref name="anchor"/> is in pixels (origin top-left).</summary>
        void DrawText(string text, Pixel anchor, float fontSizePx, Color color, Alignment alignment);

        PixelSize MeasureText(string text, float fontSizePx);
    }
}
