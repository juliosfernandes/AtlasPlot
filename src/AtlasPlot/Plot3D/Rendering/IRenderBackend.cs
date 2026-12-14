using System;
using System.Numerics;
using Color = ScottPlot.Color;
using Pixel = ScottPlot.Pixel;
using PixelSize = ScottPlot.PixelSize;
using Alignment = ScottPlot.Alignment;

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
        /// <summary>The backend's name, for messages.</summary>
        string Name { get; }

        /// <summary>True for backends that keep compiled geometry between frames (GPU), false for one-shot exporters.</summary>
        bool IsInteractive { get; }

        /// <summary>Starts a frame of <paramref name="size"/> pixels.</summary>
        void BeginFrame(PixelSize size);

        /// <summary>Fills the frame with <paramref name="background"/>.</summary>
        void Clear(Color background);

        /// <summary>Ends the frame.</summary>
        void EndFrame();

        /// <summary>Restricts drawing to a rectangle given in pixels (origin top-left).</summary>
        void SetViewport(int x, int y, int width, int height);

        /// <summary>Draws on the whole frame again (after drawing in a sub-viewport).</summary>
        void ResetViewport();

        /// <summary>Draws a mesh.</summary>
        /// <param name="mesh">Geometry in the space that <paramref name="toClip"/> starts from (usually data units).</param>
        /// <param name="kind">How vertices/indices are assembled.</param>
        /// <param name="toClip">Row-vector matrix (System.Numerics convention, v * M) to clip space, e.g. <c>Axes.DataToClip</c>.</param>
        /// <param name="style">Color, widths, lighting and depth mode.</param>
        void Draw(MeshData mesh, PrimitiveKind kind, Matrix4x4 toClip, DrawStyle style);

        /// <summary>
        /// Z-order of the scene geometry drawn from now on (0 at the start of a frame): geometry of a higher z-order is
        /// drawn over all geometry of lower z-orders, whatever its depth; within one z-order depth decides. A GPU
        /// backend draws the z-orders in increasing order and clears the depth buffer between them.
        /// </summary>
        int ZOrder { get; set; }

        /// <summary>Screen-space text, always on top. <paramref name="anchor"/> is in pixels (origin top-left).</summary>
        void DrawText(string text, Pixel anchor, float fontSizePx, Color color, Alignment alignment);

        /// <summary>The size of <paramref name="text"/> at <paramref name="fontSizePx"/>, in pixels.</summary>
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
        /// <summary>Where the text's em box starts, in pixels.</summary>
        public readonly Pixel Origin;
        /// <summary>One em to the right, as a pixel offset.</summary>
        public readonly Pixel EmRight;
        /// <summary>One em down, as a pixel offset.</summary>
        public readonly Pixel EmDown;
        /// <summary>NDC depth of the text, for ordering with the scene.</summary>
        public readonly double Depth;

        /// <summary>A frame for text from an origin, the em vectors and a depth.</summary>
        public TextFrame(Pixel origin, Pixel emRight, Pixel emDown, double depth)
        {
            Origin = origin; EmRight = emRight; EmDown = emDown; Depth = depth;
        }

        /// <summary>Upright text of the given pixel size at a screen position (a billboard).</summary>
        public static TextFrame ScreenAligned(Pixel origin, float fontSizePx, double depth)
        {
            return new TextFrame(origin, new Pixel(fontSizePx, 0), new Pixel(0, fontSizePx), depth);
        }

        /// <summary>The pixel of the point (<paramref name="emX"/>, <paramref name="emY"/>) in em units.</summary>
        public Pixel Map(float emX, float emY)
        {
            return new Pixel(Origin.X + EmRight.X * emX + EmDown.X * emY, Origin.Y + EmRight.Y * emX + EmDown.Y * emY);
        }
    }
}
