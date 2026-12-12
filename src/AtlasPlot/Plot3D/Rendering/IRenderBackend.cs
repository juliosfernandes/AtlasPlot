using System;
using System.Numerics;

namespace AtlasPlot.Plot3D.Rendering
{
    /// <summary>
    /// A drawing engine (the role SkiaSharp's canvas plays in ScottPlot). Renderables never call a graphics
    /// API directly: they hand <see cref="MeshData"/> and text to the backend of the current
    /// <see cref="RenderPack"/>. Implementations: <c>OpenGlBackend</c> (interactive, GPU; set by the WinForms control), <c>SvgBackend</c>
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
        /// <param name="toClip">Row-vector matrix (System.Numerics convention, v * M) to clip space, e.g. <c>Axes.DataToClip</c>.</param>
        void Draw(MeshData mesh, PrimitiveKind kind, Matrix4x4 toClip, DrawStyle style);

        /// <summary>Screen-space text, always on top. <paramref name="anchor"/> is in pixels (origin top-left).</summary>
        void DrawText(string text, Pixel anchor, float fontSizePx, Color color, Alignment alignment);

        PixelSize MeasureText(string text, float fontSizePx);

        /// <summary>
        /// Text in an affine frame: the em box is mapped to the screen by <paramref name="frame"/>, so it can lie in a
        /// 3D plane (rotating and foreshortening with the camera) or be a billboard with a depth. With
        /// <see cref="DepthMode.Normal"/>/<see cref="DepthMode.ReadOnly"/> it is hidden behind nearer geometry.
        /// </summary>
        void DrawTextInFrame(string text, TextFrame frame, Color color, Alignment alignment, DepthMode depth);
    }

    /// <summary>
    /// Affine placement of text on the screen: the text's local point (x, y), measured in ems with y pointing down
    /// the glyphs, lands at <c>Origin + EmRight * x + EmDown * y</c> (pixels). <see cref="Depth"/> is the normalized
    /// device depth used for occlusion.
    /// </summary>
    public struct TextFrame
    {
        public Pixel Origin;
        public Pixel EmRight;
        public Pixel EmDown;
        public double Depth;

        public TextFrame(Pixel origin, Pixel emRight, Pixel emDown, double depth)
        {
            Origin = origin; EmRight = emRight; EmDown = emDown; Depth = depth;
        }

        /// <summary>Upright text of the given pixel size at a screen position (a billboard).</summary>
        public static TextFrame ScreenAligned(Pixel origin, float fontSizePx, double depth)
        {
            return new TextFrame(origin, new Pixel(fontSizePx, 0), new Pixel(0, fontSizePx), depth);
        }

        public Pixel Map(float emX, float emY)
        {
            return new Pixel(Origin.X + EmRight.X * emX + EmDown.X * emY, Origin.Y + EmRight.Y * emX + EmDown.Y * emY);
        }
    }
}
