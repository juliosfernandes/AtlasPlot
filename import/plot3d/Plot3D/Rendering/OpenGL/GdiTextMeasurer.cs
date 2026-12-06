using System;
using System.Collections.Generic;
using SD = System.Drawing;

namespace Plot3D.Rendering.OpenGL
{
    /// <summary>
    /// Measures text with System.Drawing, the same engine <see cref="GlLabelRenderer"/> rasterizes labels with, so
    /// textures and layout agree. Windows/.NET Framework only (moves with the OpenGL backend; replaced by a font
    /// atlas in roadmap phase 2).
    /// </summary>
    public sealed class GdiTextMeasurer : ITextMeasurer
    {
        private readonly Dictionary<string, PixelSize> cache = new Dictionary<string, PixelSize>();
        private readonly object sync = new object();

        public GdiTextMeasurer(string fontFamily = DefaultFontFamily)
        {
            FontFamily = fontFamily;
        }

        public const string DefaultFontFamily = "Segoe UI";

        public string FontFamily { get; set; }

        public PixelSize Measure(string text, float fontSizePx)
        {
            if (string.IsNullOrEmpty(text)) return new PixelSize(0, 0);
            string key = FontFamily + "|" + fontSizePx.ToString("0.#") + "|" + text;

            lock (sync)
            {
                PixelSize size;
                if (cache.TryGetValue(key, out size)) return size;

                using (var font = new SD.Font(FontFamily, fontSizePx, SD.FontStyle.Regular, SD.GraphicsUnit.Pixel))
                using (var bmp = new SD.Bitmap(1, 1))
                using (var g = SD.Graphics.FromImage(bmp))
                {
                    SD.SizeF s = g.MeasureString(text, font, SD.PointF.Empty, SD.StringFormat.GenericTypographic);
                    size = new PixelSize((int)Math.Ceiling(s.Width) + 2, (int)Math.Ceiling(s.Height) + 2);
                }

                if (cache.Count > 5000) cache.Clear();
                cache[key] = size;
                return size;
            }
        }
    }
}
