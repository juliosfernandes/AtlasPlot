using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Text;
using System.Windows.Forms;
using AtlasPlot.Icons;
using AtlasPlot.WinForms;
using SkiaSharp;

namespace AtlasPlot.Examples.DrawingExtensions
{
    /// <summary>Checks the conversions, there and back; the CI runs it (--selftest report.txt).</summary>
    internal static class SelfTest
    {
        private static readonly StringBuilder Report = new StringBuilder();
        private static int failed;

        public static int Run(string output)
        {
            try
            {
                Colors();
                Images();
                Geometry();
                using (Form form = Program.MakeWindow()) Check(form.Controls.Count == 2, "the example's window is built");
            }
            catch (Exception ex)
            {
                Check(false, ex.ToString());
            }
            Report.AppendLine(failed == 0 ? "self test: all passed" : "self test: " + failed + " failed");
            File.WriteAllText(output, Report.ToString());
            return failed == 0 ? 0 : 1;
        }

        private static void Colors()
        {
            Color color = Color.FromArgb(40, 10, 20, 30);
            ScottPlot.Color converted = color.ToScottPlotColor();
            Check(converted.A == 40 && converted.R == 10 && converted.G == 20 && converted.B == 30, "color: " + converted);
            Check(converted.ToDrawingColor() == color, "color, back");
            Check(Color.Empty.ToScottPlotColor().A == 0, "Color.Empty is transparent");
            ScottPlot.Color[] list = new[] { Color.Red, Color.Blue }.ToScottPlotColors();
            Check(list.Length == 2 && list[0].R == 255 && list[1].B == 255, "a list of colors, in order");

            var style = new ScottPlot.LabelStyle();
            using (var font = new Font(FontFamily.GenericSansSerif, 9, FontStyle.Bold | FontStyle.Italic)) style.SetFont(font);
            Check(Math.Abs(style.FontSize - 12) < 0.01 && style.Bold && style.Italic, "a font of 9 points is 12 pixels: " + style.FontSize);
        }

        private static void Images()
        {
            foreach (PixelFormat format in new[] { PixelFormat.Format32bppArgb, PixelFormat.Format32bppPArgb, PixelFormat.Format24bppRgb })
                using (Bitmap source = Sample(format))
                {
                    source.SetResolution(300, 300);   // the resolution must not scale the picture
                    bool alpha = format != PixelFormat.Format24bppRgb;
                    using (SKImage image = source.ToSKImage())
                    using (Bitmap back = image.ToBitmap()) Same(source, back, alpha, format + " to Skia and back");
                    using (ScottPlot.Image image = source.ToScottPlotImage())
                    using (Bitmap back = image.ToBitmap()) Same(source, back, alpha, format + " to ScottPlot and back");
                    IconSource icon = source.ToIconSource();
                    Check(!icon.Monochrome && Math.Abs(icon.AspectRatio - 7f / 5) < 0.001, format + " as an icon");
                }

            // an indexed image, as a GIF: every pixel is the first color of its palette
            using (var indexed = new Bitmap(4, 4, PixelFormat.Format8bppIndexed))
            {
                ColorPalette palette = indexed.Palette;
                palette.Entries[0] = Color.FromArgb(255, 200, 100, 50);
                indexed.Palette = palette;
                using (SKImage image = indexed.ToSKImage())
                using (Bitmap back = image.ToBitmap()) Check(back.GetPixel(2, 2).ToArgb() == Color.FromArgb(200, 100, 50).ToArgb(), "an indexed image: " + back.GetPixel(2, 2));
            }

            // the original can go: the icon has its own copy
            IconSource kept;
            using (Bitmap source = Sample(PixelFormat.Format32bppArgb)) kept = source.ToIconSource(true);
            using (Bitmap tinted = kept.ToBitmap(70, 50, Color.Red))
            {
                Color c = tinted.GetPixel(35, 35);
                Check(kept.Monochrome && c.R > 250 && c.G < 5 && c.B < 5, "a monochrome icon takes the color, after its image is disposed: " + c);
            }
            IconSource square = IconSource.FromSvg("<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 10 10'><rect width='10' height='10' fill='currentColor'/></svg>");
            using (Bitmap drawn = square.ToBitmap(30, 10, Color.Blue))
                Check(drawn.GetPixel(15, 5).ToArgb() == Color.Blue.ToArgb() && drawn.GetPixel(2, 5).A == 0, "an SVG icon, fitted and centered");
            Check(SystemIcons.Information.ToIconSource().AspectRatio == 1, "a Windows icon");

            var figure = new Figure { Background = Color.Teal.ToScottPlotColor() };
            using (Bitmap picture = figure.ToBitmap(80, 60))
                Check(picture.Width == 80 && picture.Height == 60 && picture.GetPixel(40, 30).ToArgb() == Color.Teal.ToArgb(), "a figure");
        }

        private static void Geometry()
        {
            var rect = new Rectangle(10, 20, 30, 40);
            ScottPlot.PixelRect r = rect.ToPixelRect();
            Check(r.Left == 10 && r.Top == 20 && r.Right == 40 && r.Bottom == 60 && r.Width == 30 && r.Height == 40, "rectangle: " + r);
            Check(Rectangle.Round(r.ToRectangleF()) == rect, "rectangle, back");
            Check(Point.Round(new Point(3, 4).ToPixel().ToPointF()) == new Point(3, 4), "point, there and back");
            Check(Size.Round(new Size(5, 6).ToPixelSize().ToSizeF()) == new Size(5, 6), "size, there and back");
        }

        // opaque, half transparent and transparent pixels
        private static Bitmap Sample(PixelFormat format)
        {
            var bitmap = new Bitmap(7, 5, format);
            for (int y = 0; y < 5; y++)
                for (int x = 0; x < 7; x++)
                    bitmap.SetPixel(x, y, Color.FromArgb(y == 0 ? 0 : y == 1 ? 128 : 255, x * 40, y * 60, 255 - x * 30));
            return bitmap;
        }

        private static void Same(Bitmap a, Bitmap b, bool alpha, string what)
        {
            int worst = a.Size == b.Size ? 0 : 255;
            for (int y = 0; y < a.Height && worst < 255; y++)
                for (int x = 0; x < a.Width; x++)
                {
                    Color p = a.GetPixel(x, y), q = b.GetPixel(x, y);
                    worst = Math.Max(worst, Math.Abs((alpha ? p.A : 255) - q.A));
                    if (alpha && p.A == 0) continue;   // no color under full transparency
                    worst = Math.Max(worst, Math.Max(Math.Abs(p.R - q.R), Math.Max(Math.Abs(p.G - q.G), Math.Abs(p.B - q.B))));
                }
            Check(worst <= 2, what + ": largest difference " + worst);   // premultiplied alpha rounds
        }

        private static void Check(bool ok, string what)
        {
            Report.AppendLine((ok ? "ok    " : "FAIL  ") + what);
            if (!ok) failed++;
        }
    }
}
