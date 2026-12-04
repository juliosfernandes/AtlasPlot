using System;
using System.Collections.Generic;
using OpenTK;
using OpenTK.Graphics.OpenGL4;
using SD = System.Drawing;
using SDI = System.Drawing.Imaging;
using SDT = System.Drawing.Text;

namespace Plot3D.Rendering
{
    /// <summary>
    /// Draws screen-space text. Each distinct (text, size) is rasterized once with System.Drawing into a
    /// texture and cached. Must be called with depth testing disabled (overlay pass).
    /// </summary>
    public sealed class LabelRenderer : IDisposable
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

        public string FontFamily { get; set; } = "Segoe UI";

        /// <summary>Maximum number of cached label textures before the cache is flushed.</summary>
        public int MaxCachedLabels { get; set; } = 2000;

        public void DrawText(RenderPack rp, string text, Pixel anchor, float fontSizePx, Color color, Alignment alignment)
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

            var shader = rp.Shaders.Text;
            shader.Use();
            shader.Set("uProjection", Matrix4.CreateOrthographicOffCenter(0, rp.Size.Width, rp.Size.Height, 0, -1, 1));
            shader.Set("uColor", color);
            shader.Set("uTexture", 0);
            GL.ActiveTexture(TextureUnit.Texture0);
            GL.BindTexture(TextureTarget.Texture2D, tex.Handle);
            quad.Draw(PrimitiveType.Triangles);
            GL.BindTexture(TextureTarget.Texture2D, 0);
        }

        /// <summary>Size in pixels of the rendered text (rasterizes it if needed).</summary>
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
            using (var font = CreateFont(fontSizePx))
            {
                SD.SizeF size;
                using (var probe = new SD.Bitmap(1, 1))
                using (var g = SD.Graphics.FromImage(probe))
                {
                    size = g.MeasureString(text, font, SD.PointF.Empty, SD.StringFormat.GenericTypographic);
                }

                int w = Math.Max(1, (int)Math.Ceiling(size.Width) + 2);
                int h = Math.Max(1, (int)Math.Ceiling(size.Height) + 2);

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

                    GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Linear);
                    GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);
                    GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)TextureWrapMode.ClampToEdge);
                    GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)TextureWrapMode.ClampToEdge);
                    GL.BindTexture(TextureTarget.Texture2D, 0);

                    return new LabelTexture { Handle = handle, Width = w, Height = h };
                }
            }
        }

        private SD.Font CreateFont(float sizePx)
        {
            try
            {
                return new SD.Font(FontFamily, sizePx, SD.FontStyle.Regular, SD.GraphicsUnit.Pixel);
            }
            catch (ArgumentException)
            {
                return new SD.Font(SD.FontFamily.GenericSansSerif, sizePx, SD.FontStyle.Regular, SD.GraphicsUnit.Pixel);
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
