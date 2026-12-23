// SVG icons: colors, gradients, use and symbol, clip paths, dashes, embedded images. Each icon is drawn 100 × 100 and
// pixels are read where the drawing says what they must be.
using System;
using AtlasPlot.Icons;
using SkiaSharp;

namespace AtlasPlot.Benchmark
{
    internal static class SvgIconTests
    {
        private static int failed;

        public static int Run()
        {
            Test("colors: #rgb, #rrggbbaa, rgb(%), hsl(), CSS names", Colors);
            Test("a linear gradient (objectBoundingBox)", Linear);
            Test("a gradient in user space, with its stops in another gradient (href)", UserSpaceAndHref);
            Test("a radial gradient, with stop-opacity", Radial);
            Test("url(#missing) falls back to the color after it", Fallback);
            Test("use of a shape and of a symbol", UseAndSymbol);
            Test("clip-path", Clip);
            Test("stroke-dasharray leaves gaps", Dashes);
            Test("an embedded PNG (data: URL)", EmbeddedImage);
            Test("a monochrome icon keeps its alpha and takes the color", Monochrome);
            Console.WriteLine(failed == 0 ? "svg icons: all passed" : "svg icons: " + failed + " failed");
            return failed;
        }

        private static void Test(string name, Action test)
        {
            try { test(); Console.WriteLine("ok    " + name); }
            catch (Exception ex) { failed++; Console.WriteLine("FAIL  " + name + ": " + ex.Message); }
        }

        private static SKBitmap Draw(string svg, bool monochrome = false)
        {
            var icon = new SvgIcon("<svg xmlns='http://www.w3.org/2000/svg' xmlns:xlink='http://www.w3.org/1999/xlink' viewBox='0 0 100 100'>" + svg + "</svg>") { Monochrome = monochrome };
            var bitmap = new SKBitmap(new SKImageInfo(100, 100, SKColorType.Rgba8888, SKAlphaType.Unpremul));
            using (var canvas = new SKCanvas(bitmap))
            {
                canvas.Clear(SKColors.Transparent);
                icon.Draw(canvas, SKRect.Create(0, 0, 100, 100), new ScottPlot.Color(255, 0, 255));
            }
            return bitmap;
        }

        private static void Near(SKBitmap b, int x, int y, SKColor expected, string what, int tolerance = 12)
        {
            SKColor c = b.GetPixel(x, y);
            bool ok = Math.Abs(c.Red - expected.Red) <= tolerance && Math.Abs(c.Green - expected.Green) <= tolerance
                      && Math.Abs(c.Blue - expected.Blue) <= tolerance && Math.Abs(c.Alpha - expected.Alpha) <= tolerance;
            if (!ok) throw new Exception(what + " at (" + x + ", " + y + "): " + c + ", expected " + expected);
        }

        private static void Colors()
        {
            SKBitmap b = Draw("<rect x='0' y='0' width='20' height='100' fill='#f00'/>"
                + "<rect x='20' y='0' width='20' height='100' fill='#0000ff80'/>"
                + "<rect x='40' y='0' width='20' height='100' fill='rgb(0%, 100%, 0%)'/>"
                + "<rect x='60' y='0' width='20' height='100' fill='hsl(240, 100%, 50%)'/>"
                + "<rect x='80' y='0' width='20' height='100' fill='cornflowerblue'/>");
            Near(b, 10, 50, new SKColor(255, 0, 0), "#f00");
            Near(b, 30, 50, new SKColor(0, 0, 255, 128), "#0000ff80 (alpha last)");
            Near(b, 50, 50, new SKColor(0, 255, 0), "rgb(%)");
            Near(b, 70, 50, new SKColor(0, 0, 255), "hsl()");
            Near(b, 90, 50, new SKColor(100, 149, 237), "cornflowerblue");
        }

        private static void Linear()
        {
            SKBitmap b = Draw("<defs><linearGradient id='g'><stop offset='0' stop-color='#ff0000'/><stop offset='1' stop-color='#0000ff'/></linearGradient></defs>"
                + "<rect x='0' y='0' width='100' height='100' fill='url(#g)'/>");
            Near(b, 1, 50, new SKColor(255, 0, 0), "left end", 20);
            Near(b, 98, 50, new SKColor(0, 0, 255), "right end", 20);
            SKColor middle = b.GetPixel(50, 50);
            if (middle.Red < 90 || middle.Blue < 90) throw new Exception("not a gradient in the middle: " + middle);
        }

        private static void UserSpaceAndHref()
        {
            SKBitmap b = Draw("<defs><linearGradient id='stops'><stop offset='0' style='stop-color: #00ff00'/><stop offset='100%' style='stop-color: #000000'/></linearGradient>"
                + "<linearGradient id='g' href='#stops' gradientUnits='userSpaceOnUse' x1='0' y1='0' x2='0' y2='100'/></defs>"
                + "<rect x='0' y='0' width='100' height='100' fill='url(#g)'/>");
            Near(b, 50, 1, new SKColor(0, 255, 0), "top (stops from the other gradient)", 20);
            Near(b, 50, 98, new SKColor(0, 0, 0), "bottom", 20);
        }

        private static void Radial()
        {
            SKBitmap b = Draw("<defs><radialGradient id='r'><stop offset='0' stop-color='#ffffff'/><stop offset='1' stop-color='#ff0000' stop-opacity='0.5'/></radialGradient></defs>"
                + "<circle cx='50' cy='50' r='50' fill='url(#r)'/>");
            Near(b, 50, 50, new SKColor(255, 255, 255), "center", 20);
            SKColor edge = b.GetPixel(50, 3);
            if (edge.Alpha > 170 || edge.Red < 200 || edge.Green > 90) throw new Exception("edge not half transparent red: " + edge);
        }

        private static void Fallback()
        {
            SKBitmap b = Draw("<rect x='0' y='0' width='100' height='100' fill='url(#missing) #00ff00'/>");
            Near(b, 50, 50, new SKColor(0, 255, 0), "fallback");
        }

        private static void UseAndSymbol()
        {
            SKBitmap b = Draw("<defs><rect id='box' width='20' height='20' fill='#ff0000'/>"
                + "<symbol id='dot' viewBox='0 0 10 10'><circle cx='5' cy='5' r='5' fill='#0000ff'/></symbol></defs>"
                + "<use xlink:href='#box' x='10' y='10'/>"
                + "<use href='#dot' x='50' y='50' width='40' height='40'/>");
            Near(b, 20, 20, new SKColor(255, 0, 0), "use of a rect");
            Near(b, 5, 5, new SKColor(0, 0, 0, 0), "nothing at the rect's own place");
            Near(b, 70, 70, new SKColor(0, 0, 255), "use of a symbol, scaled");
        }

        private static void Clip()
        {
            SKBitmap b = Draw("<defs><clipPath id='c'><rect x='0' y='0' width='50' height='100'/></clipPath></defs>"
                + "<g clip-path='url(#c)'><rect x='0' y='0' width='100' height='100' fill='#ff0000'/></g>");
            Near(b, 25, 50, new SKColor(255, 0, 0), "inside the clip");
            Near(b, 75, 50, new SKColor(0, 0, 0, 0), "outside the clip");
        }

        private static void Dashes()
        {
            SKBitmap b = Draw("<line x1='0' y1='50' x2='100' y2='50' stroke='#000000' stroke-width='10' stroke-dasharray='20 20'/>");
            Near(b, 10, 50, new SKColor(0, 0, 0), "a dash");
            Near(b, 30, 50, new SKColor(0, 0, 0, 0), "a gap");
        }

        private static void EmbeddedImage()
        {
            // a 2 × 2 red PNG
            string png;
            using (var red = new SKBitmap(2, 2))
            {
                red.Erase(SKColors.Red);
                using (SKImage image = SKImage.FromBitmap(red))
                using (SKData data = image.Encode(SKEncodedImageFormat.Png, 100))
                    png = Convert.ToBase64String(data.ToArray());
            }
            SKBitmap b = Draw("<image x='25' y='25' width='50' height='50' href='data:image/png;base64," + png + "'/>");
            Near(b, 50, 50, new SKColor(255, 0, 0), "the image");
            Near(b, 10, 10, new SKColor(0, 0, 0, 0), "around it");
        }

        private static void Monochrome()
        {
            SKBitmap b = Draw("<rect x='0' y='0' width='50' height='100' fill='#00ff00'/><rect x='50' y='0' width='50' height='100' fill='#00ff00' fill-opacity='0.5'/>", true);
            Near(b, 25, 50, new SKColor(255, 0, 255), "the color");
            Near(b, 75, 50, new SKColor(255, 0, 255, 128), "with the alpha");
        }
    }
}
