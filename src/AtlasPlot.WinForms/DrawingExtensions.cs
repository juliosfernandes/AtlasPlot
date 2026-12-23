using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Linq;
using AtlasPlot.Icons;
using AtlasPlot.Skia;
using SkiaSharp;

namespace AtlasPlot.WinForms
{
    /// <summary>
    /// Conversions between the System.Drawing types of a Windows Forms application (colors, images, icons, fonts, points,
    /// sizes, rectangles) and the ScottPlot, Skia and AtlasPlot types a figure takes.
    /// <code>
    /// signal.Color = SystemColors.Highlight.ToScottPlotColor();
    /// button.Icon = Properties.Resources.Save.ToIconSource();
    /// toolStripButton.Image = icon.ToBitmap(16, 16);
    /// </code>
    /// </summary>
    /// <remarks>
    /// Images are copied: the original can be disposed after the conversion, and a bitmap returned here belongs to the
    /// caller. Convert an image once and keep the result, rather than at each frame.
    /// </remarks>
    public static class DrawingExtensions
    {
        // a conversion can be the first thing an application does with Skia, before any figure loads its native library
        static DrawingExtensions() { SkiaBackend.EnsureNativeLibraries(); }

        #region Colors

        /// <summary>The color as a ScottPlot color, with its alpha. System colors (<see cref="SystemColors"/>) give their value now; <see cref="Color.Empty"/> is transparent.</summary>
        public static ScottPlot.Color ToScottPlotColor(this Color color)
        {
            return new ScottPlot.Color(color.R, color.G, color.B, color.A);
        }

        /// <summary>The colors as ScottPlot colors, in the same order (for a palette or a colormap).</summary>
        public static ScottPlot.Color[] ToScottPlotColors(this IEnumerable<Color> colors)
        {
            if (colors == null) throw new ArgumentNullException(nameof(colors));
            return colors.Select(ToScottPlotColor).ToArray();
        }

        /// <summary>
        /// The ScottPlot color as a System.Drawing color, with its alpha. The BackColor of most Windows Forms controls
        /// must be opaque: give them <c>color.WithAlpha((byte)255).ToDrawingColor()</c>.
        /// </summary>
        public static Color ToDrawingColor(this ScottPlot.Color color)
        {
            return Color.FromArgb(color.A, color.R, color.G, color.B);
        }

        #endregion

        #region Images

        /// <summary>
        /// The image as an icon for a button, a menu item, a ribbon command or a title bar.
        /// </summary>
        /// <param name="image">A bitmap or a metafile (drawn at its size in pixels).</param>
        /// <param name="monochrome">True to draw it all in the color the control gives (<see cref="IconSource.Monochrome"/>); false (default) keeps its colors.</param>
        public static IconSource ToIconSource(this Image image, bool monochrome = false)
        {
            IconSource icon = IconSource.FromImage(image.ToSKImage());
            icon.Monochrome = monochrome;
            return icon;
        }

        /// <summary>The Windows icon as an icon for the controls of a figure. For another size held in the file, convert <c>new Icon(icon, size)</c>.</summary>
        public static IconSource ToIconSource(this Icon icon)
        {
            if (icon == null) throw new ArgumentNullException(nameof(icon));
            using (Bitmap bitmap = icon.ToBitmap()) return bitmap.ToIconSource();
        }

        /// <summary>A copy of the image as a Skia image (for an <see cref="Shapes.ImageShape"/>, or to draw on a canvas).</summary>
        public static SKImage ToSKImage(this Image image)
        {
            if (image == null) throw new ArgumentNullException(nameof(image));
            int w = image.Width, h = image.Height;
            // drawn, not locked: any pixel format (indexed, 24 bits, CMYK) and metafiles come out as Skia's premultiplied BGRA
            using (var copy = new Bitmap(w, h, PixelFormat.Format32bppPArgb))
            {
                using (Graphics g = Graphics.FromImage(copy))
                {
                    g.InterpolationMode = InterpolationMode.NearestNeighbor;   // pixel for pixel
                    g.PixelOffsetMode = PixelOffsetMode.Half;
                    // the size is given: DrawImage scales by the image's resolution without it
                    g.DrawImage(image, new Rectangle(0, 0, w, h), 0, 0, w, h, GraphicsUnit.Pixel);
                }
                BitmapData bits = copy.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
                try { return SKImage.FromPixelCopy(BitmapInfo(w, h), bits.Scan0, bits.Stride); }
                finally { copy.UnlockBits(bits); }
            }
        }

        /// <summary>A copy of the image as a ScottPlot image (for an image marker, or a plot's background image).</summary>
        public static ScottPlot.Image ToScottPlotImage(this Image image)
        {
            using (SKImage copy = image.ToSKImage())
                return new ScottPlot.Image(SKBitmap.FromImage(copy));
        }

        /// <summary>A copy of the Skia image as a bitmap. Dispose it when done.</summary>
        public static Bitmap ToBitmap(this SKImage image)
        {
            if (image == null) throw new ArgumentNullException(nameof(image));
            return MakeBitmap(image.Width, image.Height, canvas => canvas.DrawImage(image, 0, 0));
        }

        /// <summary>A copy of the ScottPlot image as a bitmap. Dispose it when done.</summary>
        public static Bitmap ToBitmap(this ScottPlot.Image image)
        {
            if (image == null) throw new ArgumentNullException(nameof(image));
            using (SKImage copy = SKImage.FromEncodedData(image.GetImageBytes(ScottPlot.ImageFormat.Png, 100)))
                return copy.ToBitmap();
        }

        /// <summary>
        /// The icon drawn into a transparent bitmap, fitted and centered: an icon of the figure (an SVG too) for a
        /// ToolStrip, an ImageList or a PictureBox. Dispose the bitmap when done.
        /// </summary>
        /// <param name="icon">The icon to draw.</param>
        /// <param name="width">The width of the bitmap, in pixels.</param>
        /// <param name="height">The height of the bitmap, in pixels.</param>
        /// <param name="color">The color of the icon (its <c>currentColor</c>, or all of it when it is monochrome); black if null.</param>
        public static Bitmap ToBitmap(this IconSource icon, int width, int height, Color? color = null)
        {
            if (icon == null) throw new ArgumentNullException(nameof(icon));
            ScottPlot.Color ink = (color ?? Color.Black).ToScottPlotColor();
            return MakeBitmap(width, height, canvas => icon.Draw(canvas, SKRect.Create(width, height), ink));
        }

        /// <summary>The figure drawn into a bitmap, as in its image files. Dispose it when done.</summary>
        /// <param name="figure">The figure to draw.</param>
        /// <param name="width">The width of the bitmap, in pixels.</param>
        /// <param name="height">The height of the bitmap, in pixels.</param>
        public static Bitmap ToBitmap(this Figure figure, int width, int height)
        {
            if (figure == null) throw new ArgumentNullException(nameof(figure));
            using (SKImage image = figure.GetImage(width, height)) return image.ToBitmap();
        }

        // Skia draws straight into the pixels of a new bitmap
        private static Bitmap MakeBitmap(int width, int height, Action<SKCanvas> draw)
        {
            if (width <= 0) throw new ArgumentOutOfRangeException(nameof(width));
            if (height <= 0) throw new ArgumentOutOfRangeException(nameof(height));
            var bitmap = new Bitmap(width, height, PixelFormat.Format32bppPArgb);
            try
            {
                BitmapData bits = bitmap.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.ReadWrite, PixelFormat.Format32bppPArgb);
                try
                {
                    using (SKSurface surface = SKSurface.Create(BitmapInfo(width, height), bits.Scan0, bits.Stride))
                    {
                        surface.Canvas.Clear(SKColors.Transparent);
                        draw(surface.Canvas);
                        surface.Canvas.Flush();
                    }
                }
                finally { bitmap.UnlockBits(bits); }
                return bitmap;
            }
            catch
            {
                bitmap.Dispose();
                throw;
            }
        }

        // the pixels of a Format32bppPArgb bitmap
        private static SKImageInfo BitmapInfo(int width, int height)
        {
            return new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Premul);
        }

        #endregion

        #region Fonts

        /// <summary>
        /// Gives the text style the family, size, bold and italic of a Windows Forms font. The size becomes pixels at
        /// 96 dpi, the unit of ScottPlot's font sizes: 9 points are 12.
        /// </summary>
        /// <param name="style">The style to change (a title's, an axis label's, a legend's).</param>
        /// <param name="font">The font to take.</param>
        public static void SetFont(this ScottPlot.LabelStyle style, Font font)
        {
            if (style == null) throw new ArgumentNullException(nameof(style));
            if (font == null) throw new ArgumentNullException(nameof(font));
            style.FontName = font.Name;
            style.FontSize = font.SizeInPoints * 96 / 72;
            style.Bold = font.Bold;
            style.Italic = font.Italic;
        }

        #endregion

        #region Points, sizes and rectangles

        /// <summary>The point as a pixel of the figure (the location of a mouse event, for a hit test).</summary>
        public static ScottPlot.Pixel ToPixel(this Point point) { return new ScottPlot.Pixel((float)point.X, (float)point.Y); }

        /// <summary>The point as a pixel of the figure.</summary>
        public static ScottPlot.Pixel ToPixel(this PointF point) { return new ScottPlot.Pixel(point.X, point.Y); }

        /// <summary>The pixel as a point; <see cref="Point.Round(PointF)"/> gives whole pixels, to place a control.</summary>
        public static PointF ToPointF(this ScottPlot.Pixel pixel) { return new PointF(pixel.X, pixel.Y); }

        /// <summary>The size as a size in pixels of the figure.</summary>
        public static ScottPlot.PixelSize ToPixelSize(this Size size) { return new ScottPlot.PixelSize((float)size.Width, (float)size.Height); }

        /// <summary>The size as a size in pixels of the figure.</summary>
        public static ScottPlot.PixelSize ToPixelSize(this SizeF size) { return new ScottPlot.PixelSize(size.Width, size.Height); }

        /// <summary>The size in pixels as a System.Drawing size.</summary>
        public static SizeF ToSizeF(this ScottPlot.PixelSize size) { return new SizeF(size.Width, size.Height); }

        /// <summary>The rectangle as a rectangle of the figure.</summary>
        public static ScottPlot.PixelRect ToPixelRect(this Rectangle rect) { return ((RectangleF)rect).ToPixelRect(); }

        /// <summary>The rectangle as a rectangle of the figure.</summary>
        public static ScottPlot.PixelRect ToPixelRect(this RectangleF rect)
        {
            return new ScottPlot.PixelRect(rect.Left, rect.Right, rect.Bottom, rect.Top);
        }

        /// <summary>The rectangle of the figure as a System.Drawing rectangle; <see cref="Rectangle.Round(RectangleF)"/> gives whole pixels, to place a control over it.</summary>
        public static RectangleF ToRectangleF(this ScottPlot.PixelRect rect)
        {
            return RectangleF.FromLTRB(rect.Left, rect.Top, rect.Right, rect.Bottom);
        }

        #endregion
    }
}
