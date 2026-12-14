using System;
using System.Collections.Generic;
using AtlasPlot.Plot3D;
using AtlasPlot.Plot3D.Rendering;
using Color = ScottPlot.Color;
using Pixel = ScottPlot.Pixel;
using PixelSize = ScottPlot.PixelSize;
using Alignment = ScottPlot.Alignment;

namespace AtlasPlot.OpenGL
{
    /// <summary>
    /// Draws text for <see cref="GlBackend3D"/> from the signed distance field atlas (<see cref="FontAtlas"/>,
    /// Liberation Sans): one quad per glyph, no System.Drawing and no installed font. Layout uses the built-in
    /// metrics (<see cref="BuiltInTextMeasurer"/>), the same as SVG and Skia, so boxes and alignment match.
    /// </summary>
    internal sealed class GlLabelRenderer : IDisposable
    {
        private readonly GpuMesh quads = new GpuMesh(2, 2);
        private readonly BuiltInTextMeasurer measurer = new BuiltInTextMeasurer();
        private readonly List<float> vertices = new List<float>();
        private FontAtlas atlas;

        /// <summary>Pixels the glyph outlines are moved out by (thin SDF text looks lighter than hinted text).</summary>
        public float Embolden { get; set; } = 0.25f;

        private FontAtlas Atlas { get { return atlas ?? (atlas = new FontAtlas()); } }

        /// <summary>Box of a label as this renderer lays it out.</summary>
        public PixelSize Measure(string text, float fontSizePx) { return measurer.Measure(text, fontSizePx); }

        public void DrawText(ShaderProgram shader, PixelSize canvas, string text, Pixel anchor, float fontSizePx, Color color, Alignment alignment)
        {
            if (string.IsNullOrEmpty(text) || float.IsNaN(anchor.X) || float.IsNaN(anchor.Y)) return;

            PixelSize box = Measure(text, fontSizePx);
            float x = anchor.X, y = anchor.Y;
            switch (alignment)
            {
                case Alignment.UpperCenter: case Alignment.MiddleCenter: case Alignment.LowerCenter: x -= box.Width / 2f; break;
                case Alignment.UpperRight: case Alignment.MiddleRight: case Alignment.LowerRight: x -= box.Width; break;
            }
            switch (alignment)
            {
                case Alignment.MiddleLeft: case Alignment.MiddleCenter: case Alignment.MiddleRight: y -= box.Height / 2f; break;
                case Alignment.LowerLeft: case Alignment.LowerCenter: case Alignment.LowerRight: y -= box.Height; break;
            }
            // snap the box to whole pixels, as the software backends do
            float ox = (float)Math.Round(x), oy = (float)Math.Round(y);

            vertices.Clear();
            Layout(text, fontSizePx, (px, py) => new Pixel(ox + px, oy + py));
            Draw(shader, canvas, color, -1f, false);
        }

        /// <summary>Size at which text in a frame is laid out (box rounding as for screen text of this size).</summary>
        public const float FrameReferenceSize = 64f;

        /// <summary>Text mapped by an affine frame (text in a 3D plane, or a billboard with depth).</summary>
        public void DrawTextInFrame(ShaderProgram shader, PixelSize canvas, string text, TextFrame frame, Color color, Alignment alignment)
        {
            if (string.IsNullOrEmpty(text) || float.IsNaN(frame.Origin.X) || float.IsNaN(frame.Origin.Y)) return;

            PixelSize box = Measure(text, FrameReferenceSize);
            float w = box.Width / FrameReferenceSize, h = box.Height / FrameReferenceSize; // em units
            float x0 = 0, y0 = 0;
            switch (alignment)
            {
                case Alignment.UpperCenter: case Alignment.MiddleCenter: case Alignment.LowerCenter: x0 = -w / 2; break;
                case Alignment.UpperRight: case Alignment.MiddleRight: case Alignment.LowerRight: x0 = -w; break;
            }
            switch (alignment)
            {
                case Alignment.MiddleLeft: case Alignment.MiddleCenter: case Alignment.MiddleRight: y0 = -h / 2; break;
                case Alignment.LowerLeft: case Alignment.LowerCenter: case Alignment.LowerRight: y0 = -h; break;
            }

            vertices.Clear();
            Layout(text, FrameReferenceSize, (px, py) => frame.Map(x0 + px / FrameReferenceSize, y0 + py / FrameReferenceSize));
            Draw(shader, canvas, color, (float)frame.Depth, true);
        }

        /// <summary>Glyph quads of a text laid out at a size, from the top-left corner of its box (y down).</summary>
        private void Layout(string text, float fontSizePx, Func<float, float, Pixel> map)
        {
            FontAtlas font = Atlas;
            float unit = fontSizePx / BuiltInTextMetrics.UnitsPerEm;
            float pen = 1;
            float baseline = BuiltInTextMeasurer.BaselineOffset(fontSizePx);
            for (int i = 0; i < text.Length; i++)
            {
                int cp = text[i];
                if (char.IsHighSurrogate(text[i]) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]))
                {
                    cp = char.ConvertToUtf32(text[i], text[i + 1]);
                    i++;
                }
                FontAtlas.Glyph g;
                if (font.TryGet(cp, out g) || font.TryGet('?', out g) && cp > ' ')
                {
                    float left = pen + g.Left * fontSizePx, top = baseline - g.Top * fontSizePx;
                    float right = left + g.Width * fontSizePx, bottom = top + g.Height * fontSizePx;
                    Pixel a = map(left, top), b = map(right, top), c = map(right, bottom), d = map(left, bottom);
                    Put(a, g.U0, g.V0); Put(b, g.U1, g.V0); Put(c, g.U1, g.V1);
                    Put(a, g.U0, g.V0); Put(c, g.U1, g.V1); Put(d, g.U0, g.V1);
                }
                pen += BuiltInTextMeasurer.AdvanceUnits(cp) * unit;
            }
        }

        private void Put(Pixel p, float u, float v)
        {
            vertices.Add(p.X); vertices.Add(p.Y); vertices.Add(u); vertices.Add(v);
        }

        private void Draw(ShaderProgram shader, PixelSize canvas, Color color, float depth, bool mipmapped)
        {
            if (vertices.Count == 0) return;
            quads.SetVertices(vertices.ToArray());
            shader.Use();
            shader.Set("uProjection", MathUtil.OrthographicOffCenter(0, canvas.Width, canvas.Height, 0, -1, 1));
            shader.Set("uColor", color);
            shader.Set("uTexture", 0);
            shader.Set("uDepth", depth);
            shader.Set("uEmbolden", Embolden);
            GL.ActiveTexture(TextureUnit.Texture0);
            GL.BindTexture(TextureTarget.Texture2D, Atlas.Texture);
            // Screen text (ticks, titles, labels) is minified about 2-4x from the 40 px/em atlas, which a distance
            // field handles with plain linear filtering. Mipmaps there blurred thin strokes into holes and jagged
            // edges on some drivers, so they are used only for text in 3D planes, which can shrink much further.
            GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter,
                (int)(mipmapped ? TextureMinFilter.LinearMipmapLinear : TextureMinFilter.Linear));
            quads.Draw(PrimitiveType.Triangles);
            GL.BindTexture(TextureTarget.Texture2D, 0);
        }

        public void ClearCache() { }

        public void Dispose()
        {
            if (atlas != null) atlas.Dispose();
            atlas = null;
            quads.Dispose();
        }
    }
}
