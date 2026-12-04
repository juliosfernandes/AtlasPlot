using System;
using System.Collections.Generic;
using SD = System.Drawing;

namespace Plot3D.Rendering
{
    /// <summary>Measures text with System.Drawing (used by backends that do not rasterize text themselves).</summary>
    public static class TextMeasurer
    {
        private static readonly Dictionary<string, PixelSize> cache = new Dictionary<string, PixelSize>();
        private static readonly object sync = new object();

        public static string DefaultFontFamily = "Segoe UI";

        public static PixelSize Measure(string text, float fontSizePx, string fontFamily = null)
        {
            if (string.IsNullOrEmpty(text)) return new PixelSize(0, 0);
            fontFamily = fontFamily ?? DefaultFontFamily;
            string key = fontFamily + "|" + fontSizePx.ToString("0.#") + "|" + text;

            lock (sync)
            {
                PixelSize size;
                if (cache.TryGetValue(key, out size)) return size;

                using (var font = new SD.Font(fontFamily, fontSizePx, SD.FontStyle.Regular, SD.GraphicsUnit.Pixel))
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
