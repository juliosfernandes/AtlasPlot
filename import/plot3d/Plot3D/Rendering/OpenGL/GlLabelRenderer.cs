using System;
using System.Collections.Generic;
using OpenTK;
using OpenTK.Graphics.OpenGL4;
using SD = System.Drawing;
using SDI = System.Drawing.Imaging;
using SDT = System.Drawing.Text;

namespace Plot3D.Rendering.OpenGL
{
    /// <summary>
    /// Draws screen-space text for <see cref="OpenGlBackend"/>. Each distinct (text, size) is rasterized once
    /// with System.Drawing into a texture and cached.
    /// </summary>
    internal sealed class GlLabelRenderer : IDisposable
    {
        private sealed class LabelTexture
        {
            public int Handle;
            public int Width;
            public int Height;
        }

        private readonly Dictionary<string, LabelTexture> cache = new Dictionary<string, LabelTexture>();
        private readonly GpuMesh quad = new GpuMesh(2, 2);
        private readonly float[] quadVertices = new float[6 * 4];

        private readonly GdiTextMeasurer measurer = new GdiTextMeasurer();

        public string FontFamily
        {
            get { return measurer.FontFamily; }
            set { measurer.FontFamily = value; }
        }

        /// <summary>Box of a label as this renderer rasterizes it.</summary>
        public PixelSize Measure(string text, float fontSizePx) { return measurer.Measure(text, fontSizePx); }
        public int MaxCachedLabels { get; set; } = 2000;

        public void DrawText(ShaderProgram shader, PixelSize canvas, string text, Pixel anchor, float fontSizePx, Color color, Alignment alignment)
        {
            if (string.IsNullOrEmpty(text) || float.IsNaN(anchor.X) || float.IsNaN(anchor.Y)) return;

            LabelTexture tex = GetTexture(text, fontSizePx);

            float x = anchor.X, y = anchor.Y;
            switch (alignment)
            {
                case Alignment.UpperCenter: case Alignment.MiddleCenter: case Alignment.LowerCenter: x -= tex.Width / 2f; break;
                case Alignment.UpperRight: case Alignment.MiddleRight: case Alignment.LowerRight: x -= tex.Width; break;
            }
            switch (alignment)
            {
                case Alignment.MiddleLeft: case Alignment.MiddleCenter: case Alignment.MiddleRight: y -= tex.Height / 2f; break;
                case Alignment.LowerLeft: case Alignment.LowerCenter: case Alignment.LowerRight: y -= tex.Height; break;
            }

            // snap to whole pixels for crisp text
            x = (float)Math.Round(x);
            y = (float)Math.Round(y);
            float x1 = x + tex.Width, y1 = y + tex.Height;

            float[] v = quadVertices;
            int i = 0;
            Put(v, ref i, x, y, 0, 0); Put(v, ref i, x1, y, 1, 0); Put(v, ref i, x1, y1, 1, 1);
            Put(v, ref i, x, y, 0, 0); Put(v, ref i, x1, y1, 1, 1); Put(v, ref i, x, y1, 0, 1);
            quad.SetVertices(v);

            shader.Use();
            shader.Set("uProjection", Matrix4.CreateOrthographicOffCenter(0, canvas.Width, canvas.Height, 0, -1, 1));
            shader.Set("uColor", color);
            shader.Set("uTexture", 0);
            shader.Set("uDepth", -1f);
            GL.ActiveTexture(TextureUnit.Texture0);
            GL.BindTexture(TextureTarget.Texture2D, tex.Handle);
            quad.Draw(PrimitiveType.Triangles);
            GL.BindTexture(TextureTarget.Texture2D, 0);
        }

        /// <summary>Size at which glyphs are rasterized for text drawn in a frame (then scaled by the GPU with mipmaps).</summary>
        public const float FrameReferenceSize = 64f;

        /// <summary>Text mapped by an affine frame (text in a 3D plane, or a billboard with depth).</summary>
        public void DrawTextInFrame(ShaderProgram shader, PixelSize canvas, string text, TextFrame frame, Color color, Alignment alignment)
        {
            if (string.IsNullOrEmpty(text) || float.IsNaN(frame.Origin.X) || float.IsNaN(frame.Origin.Y)) return;

            LabelTexture tex = GetTexture(text, FrameReferenceSize);
            float w = tex.Width / FrameReferenceSize, h = tex.Height / FrameReferenceSize; // em units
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

            Pixel a = frame.Map(x0, y0), b = frame.Map(x0 + w, y0), c = frame.Map(x0 + w, y0 + h), d = frame.Map(x0, y0 + h);
            float[] v = quadVertices;
            int i = 0;
            Put(v, ref i, a.X, a.Y, 0, 0); Put(v, ref i, b.X, b.Y, 1, 0); Put(v, ref i, c.X, c.Y, 1, 1);
            Put(v, ref i, a.X, a.Y, 0, 0); Put(v, ref i, c.X, c.Y, 1, 1); Put(v, ref i, d.X, d.Y, 0, 1);
            quad.SetVertices(v);

            shader.Use();
            shader.Set("uProjection", Matrix4.CreateOrthographicOffCenter(0, canvas.Width, canvas.Height, 0, -1, 1));
            shader.Set("uColor", color);
            shader.Set("uTexture", 0);
            shader.Set("uDepth", (float)frame.Depth);
            GL.ActiveTexture(TextureUnit.Texture0);
            GL.BindTexture(TextureTarget.Texture2D, tex.Handle);
            quad.Draw(PrimitiveType.Triangles);
            GL.BindTexture(TextureTarget.Texture2D, 0);
        }

        public PixelSize Measure(string text, float fontSizePx)
        {
            if (string.IsNullOrEmpty(text)) return new PixelSize(0, 0);
            var tex = GetTexture(text, fontSizePx);
            return new PixelSize(tex.Width, tex.Height);
        }

        private static void Put(float[] v, ref int i, float x, float y, float u, float t)
        {
            v[i++] = x; v[i++] = y; v[i++] = u; v[i++] = t;
        }

        private LabelTexture GetTexture(string text, float fontSizePx)
        {
            string key = fontSizePx.ToString("0.#") + "|" + text;
            LabelTexture tex;
            if (cache.TryGetValue(key, out tex)) return tex;

            if (cache.Count >= MaxCachedLabels) ClearCache();

            tex = Rasterize(text, fontSizePx);
            cache[key] = tex;
            return tex;
        }

        private LabelTexture Rasterize(string text, float fontSizePx)
        {
            PixelSize size = measurer.Measure(text, fontSizePx);
            int w = Math.Max(1, size.Width), h = Math.Max(1, size.Height);

            using (var font = new SD.Font(FontFamily, fontSizePx, SD.FontStyle.Regular, SD.GraphicsUnit.Pixel))
            using (var bmp = new SD.Bitmap(w, h, SDI.PixelFormat.Format32bppArgb))
            {
                using (var g = SD.Graphics.FromImage(bmp))
                {
                    g.Clear(SD.Color.Black);
                    g.TextRenderingHint = SDT.TextRenderingHint.AntiAliasGridFit;
                    g.DrawString(text, font, SD.Brushes.White, 1, 1, SD.StringFormat.GenericTypographic);
                }

                var data = bmp.LockBits(new SD.Rectangle(0, 0, w, h), SDI.ImageLockMode.ReadOnly, SDI.PixelFormat.Format32bppArgb);
                int handle = GL.GenTexture();
                GL.BindTexture(TextureTarget.Texture2D, handle);
                GL.PixelStore(PixelStoreParameter.UnpackAlignment, 4);
                GL.TexImage2D(TextureTarget.Texture2D, 0, PixelInternalFormat.Rgba, w, h, 0,
                    OpenTK.Graphics.OpenGL4.PixelFormat.Bgra, PixelType.UnsignedByte, data.Scan0);
                bmp.UnlockBits(data);

                // mipmaps keep text smooth when it is drawn smaller than rasterized (text in frames)
                GL.GenerateMipmap(GenerateMipmapTarget.Texture2D);
                GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.LinearMipmapLinear);
                GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);
                GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)TextureWrapMode.ClampToEdge);
                GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)TextureWrapMode.ClampToEdge);
                GL.BindTexture(TextureTarget.Texture2D, 0);

                return new LabelTexture { Handle = handle, Width = w, Height = h };
            }
        }

        public void ClearCache()
        {
            foreach (var t in cache.Values) GL.DeleteTexture(t.Handle);
            cache.Clear();
        }

        public void Dispose()
        {
            ClearCache();
            quad.Dispose();
        }
    }
}
