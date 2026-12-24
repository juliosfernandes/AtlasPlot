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
            Test("a disabled icon: grays, currentColor and alpha kept, the enabled one unchanged", DisabledColors);
            Test("a disabled image", DisabledImage);
            Test("a disabled icon stays in an exported SVG", DisabledInSvg);
            Test("a group's opacity is one layer", GroupOpacity);
            Test("a luminance mask and an alpha mask", Masks);
            Test("a pattern fill", PatternFill);
            Test("filters: blur, drop shadow, color matrix", Filters);
            Test("a marker at the end of a line, turned with it", Markers);
            Test("text, its anchor and a tspan", TextRuns);
            Test("visibility: a visible child of a hidden group", Visibility);
            Test("a mask and a clip in the box of a group", GroupBoxes);
            Test("a gradient over the box of a curve, not of its control points", CurveBox);
            Test("color sets currentColor, but not on the outer svg", ColorProperty);
            Test("!important wins over a style attribute; dark and print media are left out", Important);
            Test("WithColor: every spelling, gradients, sheets, black by default, not masks", WithColor);
            Test("WithStyle: rules added, the original unchanged, Svg kept", WithStyle);
            Test("WithOverlay: a corner, its size, disabled, monochrome", WithOverlay);
            Test("Stretch.None: a PNG at its own size, sharp at 100 %, in units at 200 %", StretchNone);
            Test("Stretch.Fill and Stretch.UniformToFill", StretchFillAndCover);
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

        private static SKBitmap DrawDisabled(IconSource icon, ScottPlot.Color text)
        {
            var bitmap = new SKBitmap(new SKImageInfo(100, 100, SKColorType.Rgba8888, SKAlphaType.Unpremul));
            using (var canvas = new SKCanvas(bitmap))
            {
                canvas.Clear(SKColors.Transparent);
                icon.Draw(canvas, SKRect.Create(0, 0, 100, 100), text, false);
            }
            return bitmap;
        }

        private static void Gray(SKBitmap b, int x, int y, int lightest, string what)
        {
            SKColor c = b.GetPixel(x, y);
            if (Math.Abs(c.Red - c.Green) > 1 || Math.Abs(c.Red - c.Blue) > 1 || c.Red < 60 || c.Red > lightest) throw new Exception(what + ": " + c);
        }

        private const string Colored = "<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 100 100'>"
            + "<defs><linearGradient id='g'><stop offset='0' stop-color='red'/><stop offset='1' stop-color='blue'/></linearGradient>"
            + "<mask id='m'><rect width='100' height='100' fill='white'/></mask></defs>"
            + "<rect width='20' height='100' fill='red'/><rect x='20' width='20' height='100' fill='url(#g)'/>"
            + "<rect x='40' width='20' height='100' fill='currentColor'/><rect x='60' width='20' height='100' fill='#0000ff80'/>"
            + "<rect x='80' width='20' height='100' fill='black' mask='url(#m)'/></svg>";

        private static void DisabledColors()
        {
            var icon = new SvgIcon(Colored);
            var text = new ScottPlot.Color(156, 163, 175);
            SKBitmap b = DrawDisabled(icon, text);
            Gray(b, 10, 50, 220, "red");
            Gray(b, 30, 50, 220, "a gradient");
            Near(b, 50, 50, new SKColor(156, 163, 175), "currentColor", 1);
            Gray(b, 70, 50, 220, "half transparent blue");
            if (Math.Abs(b.GetPixel(70, 50).Alpha - 128) > 2) throw new Exception("alpha lost: " + b.GetPixel(70, 50));
            Gray(b, 90, 50, 220, "black, masked");
            if (b.GetPixel(90, 50).Alpha < 250) throw new Exception("the mask was grayed: " + b.GetPixel(90, 50));
            // darker next to the darker disabled text of a dark style
            SKBitmap dark = DrawDisabled(icon, new ScottPlot.Color(107, 114, 128));
            if (dark.GetPixel(10, 50).Red >= b.GetPixel(10, 50).Red) throw new Exception("the same gray in a dark style");
            using (var canvas = new SKCanvas(b)) icon.Draw(canvas, SKRect.Create(0, 0, 100, 100), text);
            Near(b, 10, 50, SKColors.Red, "enabled again");
        }

        private static void DisabledImage()
        {
            using (var source = new SKBitmap(new SKImageInfo(10, 10, SKColorType.Rgba8888, SKAlphaType.Premul)))
            {
                source.Erase(SKColors.Red);
                source.SetPixel(9, 9, SKColors.Transparent);
                IconSource icon = IconSource.FromImage(SKImage.FromBitmap(source));
                SKBitmap b = DrawDisabled(icon, new ScottPlot.Color(156, 163, 175));
                Gray(b, 30, 30, 220, "red");
                if (b.GetPixel(98, 98).Alpha > 60) throw new Exception("transparency lost: " + b.GetPixel(98, 98));
            }
        }

        private static void DisabledInSvg()
        {
            var stream = new System.IO.MemoryStream();
            using (SKCanvas canvas = SKSvgCanvas.Create(SKRect.Create(100, 100), stream))
                new SvgIcon("<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 100 100'><circle cx='50' cy='50' r='40' fill='red'/></svg>")
                    .Draw(canvas, SKRect.Create(0, 0, 100, 100), new ScottPlot.Color(156, 163, 175), false);
            string svg = System.Text.Encoding.UTF8.GetString(stream.ToArray());
            if (!svg.Contains("<ellipse") && !svg.Contains("<path") && !svg.Contains("<circle")) throw new Exception("nothing drawn: " + svg);
            if (svg.Contains("red") || svg.Contains("#FF0000")) throw new Exception("still red: " + svg);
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

        private static void GroupOpacity()
        {
            SKBitmap b = Draw("<g opacity='0.5'><rect x='0' y='0' width='60' height='100' fill='#ff0000'/><rect x='40' y='0' width='60' height='100' fill='#ff0000'/></g>");
            Near(b, 20, 50, new SKColor(255, 0, 0, 128), "one rect");
            Near(b, 50, 50, new SKColor(255, 0, 0, 128), "the overlap is not darker");
        }

        private static void Masks()
        {
            SKBitmap b = Draw("<defs><mask id='m'><rect x='0' y='0' width='50' height='100' fill='white'/><rect x='50' y='0' width='50' height='100' fill='black'/></mask>"
                + "<mask id='a' style='mask-type: alpha'><rect x='0' y='0' width='100' height='50' fill='#000000' fill-opacity='0.5'/></mask></defs>"
                + "<rect x='0' y='0' width='100' height='50' fill='#0000ff' mask='url(#m)'/>"
                + "<rect x='0' y='50' width='100' height='50' fill='#00ff00' mask='url(#a)'/>");
            Near(b, 25, 25, new SKColor(0, 0, 255), "white keeps");
            Near(b, 75, 25, new SKColor(0, 0, 0, 0), "black hides");
            Near(b, 50, 75, new SKColor(0, 0, 0, 0), "an alpha mask outside its shapes hides");
            SKBitmap c = Draw("<defs><mask id='a' style='mask-type: alpha'><rect x='0' y='0' width='100' height='100' fill='#000000' fill-opacity='0.5'/></mask></defs>"
                + "<rect x='0' y='0' width='100' height='100' fill='#00ff00' mask='url(#a)'/>");
            Near(c, 50, 50, new SKColor(0, 255, 0, 128), "an alpha mask keeps by its alpha, not its color");
        }

        private static void PatternFill()
        {
            SKBitmap b = Draw("<defs><pattern id='p' patternUnits='userSpaceOnUse' width='20' height='20'><rect width='10' height='20' fill='#ff0000'/></pattern></defs>"
                + "<rect x='0' y='0' width='100' height='100' fill='url(#p)'/>");
            Near(b, 5, 50, new SKColor(255, 0, 0), "a stripe");
            Near(b, 15, 50, new SKColor(0, 0, 0, 0), "between stripes");
            Near(b, 45, 50, new SKColor(255, 0, 0), "a stripe again");
        }

        private static void Filters()
        {
            SKBitmap b = Draw("<defs><filter id='blur'><feGaussianBlur stdDeviation='4'/></filter>"
                + "<filter id='shadow'><feDropShadow dx='10' dy='0' stdDeviation='0.01' flood-color='#000000'/></filter>"
                + "<filter id='gray'><feColorMatrix type='saturate' values='0'/></filter></defs>"
                + "<rect x='10' y='10' width='20' height='20' fill='#ff0000' filter='url(#blur)'/>"
                + "<rect x='50' y='10' width='20' height='20' fill='#ff0000' filter='url(#shadow)'/>"
                + "<rect x='10' y='60' width='30' height='30' fill='#ff0000' filter='url(#gray)'/>");
            if (b.GetPixel(8, 20).Alpha < 20) throw new Exception("no blur outside the rect: " + b.GetPixel(8, 20));
            Near(b, 75, 20, new SKColor(0, 0, 0), "the shadow beside the rect", 30);
            SKColor gray = b.GetPixel(25, 75);
            if (Math.Abs(gray.Red - gray.Green) > 10 || Math.Abs(gray.Green - gray.Blue) > 10) throw new Exception("not gray: " + gray);
        }

        private static void Markers()
        {
            SKBitmap b = Draw("<defs><marker id='arrow' viewBox='0 0 10 10' refX='10' refY='5' markerWidth='10' markerHeight='10' orient='auto'>"
                + "<path d='M0 0L10 5L0 10z' fill='#ff0000'/></marker></defs>"
                + "<line x1='10' y1='10' x2='10' y2='90' stroke='#000000' stroke-width='2' marker-end='url(#arrow)'/>");
            Near(b, 10, 85, new SKColor(255, 0, 0), "the arrow head at the end, pointing down", 30);
            Near(b, 3, 85, new SKColor(0, 0, 0, 0), "not beside it");
        }

        private static void TextRuns()
        {
            SKBitmap b = Draw("<text x='50' y='40' font-size='30' fill='#0000ff' text-anchor='end'>HHH</text>"
                + "<text x='5' y='90' font-size='30' fill='#ff0000'>H<tspan fill='#00ff00'>HHH</tspan></text>");
            int left = 0, right = 0, green = 0;
            for (int y = 10; y < 45; y++)
                for (int x = 0; x < 100; x++)
                {
                    SKColor c = b.GetPixel(x, y);
                    if (c.Blue > 128 && c.Alpha > 128) { if (x < 50) left++; else right++; }
                }
            for (int y = 60; y < 95; y++)
                for (int x = 0; x < 100; x++)
                {
                    SKColor c = b.GetPixel(x, y);
                    if (c.Green > 128 && c.Red < 100 && c.Alpha > 128) green++;
                }
            if (left < 50 || right > 5) throw new Exception("text-anchor end: " + left + " pixels left of x, " + right + " right of it");
            if (green < 50) throw new Exception("the tspan's color: " + green + " green pixels");
        }

        private static void Visibility()
        {
            SKBitmap b = Draw("<g visibility='hidden'><rect width='50' height='100' fill='red'/><rect x='50' width='50' height='100' fill='blue' visibility='visible'/></g>");
            Near(b, 25, 50, new SKColor(0, 0, 0, 0), "the hidden one");
            Near(b, 75, 50, SKColors.Blue, "the visible one");
        }

        private static void GroupBoxes()
        {
            // the group covers x 20 to 80: half of it is 20 to 50
            const string shapes = "<rect x='20' y='0' width='30' height='100' fill='red'/><rect x='10' y='0' width='30' height='100' fill='red' transform='translate(40 0)'/>";
            SKBitmap b = Draw("<defs><mask id='m' maskContentUnits='objectBoundingBox'><rect width='0.5' height='1' fill='white'/></mask></defs><g mask='url(#m)'>" + shapes + "</g>");
            Near(b, 35, 50, SKColors.Red, "mask: the first half");
            Near(b, 65, 50, new SKColor(0, 0, 0, 0), "mask: the second half");
            b = Draw("<defs><clipPath id='c' clipPathUnits='objectBoundingBox'><rect width='0.5' height='1'/></clipPath></defs><g transform='scale(1 0.5)' clip-path='url(#c)'>" + shapes + "</g>");
            Near(b, 35, 25, SKColors.Red, "clip: the first half");
            Near(b, 65, 25, new SKColor(0, 0, 0, 0), "clip: the second half");
        }

        private static void CurveBox()
        {
            // the curve reaches y = 25 to 100, its control points y = 0: the gradient's hard stop is at 62.5, not 50
            SKBitmap b = Draw("<defs><linearGradient id='g' x2='0' y2='1'><stop offset='0.5' stop-color='red'/><stop offset='0.5' stop-color='blue'/></linearGradient></defs>"
                + "<path d='M0 100C0 0 100 0 100 100z' fill='url(#g)'/>");
            Near(b, 50, 56, SKColors.Red, "above the middle of the curve's box");
            Near(b, 50, 70, SKColors.Blue, "below it");
        }

        private static void ColorProperty()
        {
            SKBitmap b = Draw("<g color='#00ff00'><rect width='50' height='100' fill='currentColor'/></g><rect x='50' width='50' height='100' fill='currentColor'/>");
            Near(b, 25, 50, new SKColor(0, 255, 0), "the group's color");
            Near(b, 75, 50, new SKColor(255, 0, 255), "the control's color");
            var icon = new SvgIcon("<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 100 100' color='#000'><rect width='100' height='100' fill='currentColor'/></svg>");
            Near(DrawIcon(icon.WithStyle("svg { color: red }"), SKRect.Create(0, 0, 64, 64)), 32, 32, SKColors.Red, "the sheet's color");
            using (var canvas = new SKCanvas(b)) icon.Draw(canvas, SKRect.Create(0, 0, 100, 100), new ScottPlot.Color(0, 0, 255));
            Near(b, 50, 50, SKColors.Blue, "the outer svg's attribute does not count");
        }

        private static void Important()
        {
            SKBitmap b = Draw("<style>.a { fill: lime !important } @media (prefers-color-scheme: dark) { .b { fill: red } } @media print { .b { fill: red } } @media screen { .b { fill: blue } }</style>"
                + "<rect class='a' width='50' height='100' style='fill: red'/><rect class='b' x='50' width='50' height='100'/>");
            Near(b, 25, 50, new SKColor(0, 255, 0), "!important");
            Near(b, 75, 50, SKColors.Blue, "@media");
        }

        private static void WithColor()
        {
            var red = new ScottPlot.Color(255, 0, 0);
            var icon = new SvgIcon("<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 100 100'><style>.c { fill: #F00 }</style>"
                + "<defs><linearGradient id='g'><stop stop-color='red'/><stop offset='1' style='stop-color:rgb(255,0,0)'/></linearGradient>"
                + "<mask id='m'><rect width='100' height='100' fill='white'/></mask></defs>"
                + "<rect width='20' height='100' fill='red' fill-opacity='0.5'/><rect class='c' x='20' width='20' height='100'/><rect x='40' width='20' height='100' fill='url(#g)'/>"
                + "<rect x='60' width='20' height='100' mask='url(#m)'/><rect x='80' width='20' height='100' fill='white'/></svg>") { Stretch = Stretch.Fill };
            SvgIcon other = icon.WithColor(red, new ScottPlot.Color(0, 0, 255));
            if (other.Stretch != Stretch.Fill) throw new Exception("Stretch lost");
            SKRect all = SKRect.Create(0, 0, 64, 64);
            SKBitmap b = DrawIcon(other, all);
            Near(b, 6, 32, new SKColor(0, 0, 255, 128), "an attribute, half transparent");
            Near(b, 19, 32, SKColors.Blue, "a class");
            Near(b, 32, 32, SKColors.Blue, "a gradient");
            Near(b, 45, 32, SKColors.Black, "black stays");
            Near(DrawIcon(icon, all), 19, 32, SKColors.Red, "the original");
            Near(DrawIcon(new SvgIcon(other.Svg), all), 32, 32, SKColors.Blue, "read again from Svg");
            b = DrawIcon(icon.WithColor(new ScottPlot.Color(0, 0, 0), new ScottPlot.Color(0, 255, 0)), all);
            Near(b, 45, 32, new SKColor(0, 255, 0), "black by default");
            Near(b, 19, 32, SKColors.Red, "red stays");
            b = DrawIcon(icon.WithColor(new ScottPlot.Color(255, 255, 255), new ScottPlot.Color(0, 0, 0)), all);
            Near(b, 57, 32, SKColors.Black, "white");
            Near(b, 45, 32, SKColors.Black, "the mask still keeps all");
        }

        private static void WithStyle()
        {
            var icon = new SvgIcon("<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 100 100'><style>.a { fill: red }</style><g><rect class='a' width='50' height='100'/></g><rect id='b' x='50' width='50' height='100'/></svg>");
            SvgIcon other = icon.WithStyle("g > .a { fill: lime } #b { display: none }");
            SKRect all = SKRect.Create(0, 0, 64, 64);
            SKBitmap b = DrawIcon(new SvgIcon(other.Svg), all);
            Near(b, 16, 32, new SKColor(0, 255, 0), "the added rule");
            Near(b, 48, 32, new SKColor(0, 0, 0, 0), "hidden");
            Near(DrawIcon(icon, all), 48, 32, SKColors.Black, "the original");
        }

        private static void WithOverlay()
        {
            Func<string, IconSource> square = color => new SvgIcon("<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 10 10'><rect width='10' height='10' fill='" + color + "'/></svg>");
            SKRect all = SKRect.Create(0, 0, 100, 100);
            var text = new ScottPlot.Color(156, 163, 175);
            IconSource icon = square("red").WithOverlay(square("blue"), ScottPlot.Alignment.UpperRight, 0.25f);
            SKBitmap b = DrawIcon(icon, SKRect.Create(0, 0, 64, 64));
            Near(b, 56, 8, SKColors.Blue, "the badge");
            Near(b, 44, 8, SKColors.Red, "left of it");
            Near(b, 56, 20, SKColors.Red, "below it");
            b = DrawDisabled(icon, text);
            Gray(b, 90, 10, 220, "the badge, disabled");
            Gray(b, 50, 50, 220, "the icon, disabled");
            IconSource mono = square("red").WithOverlay(square("currentColor"));
            mono.Monochrome = true;
            using (var canvas = new SKCanvas(b)) mono.Draw(canvas, all, new ScottPlot.Color(0, 255, 0));
            Near(b, 20, 20, new SKColor(0, 255, 0), "monochrome");
            Near(b, 80, 80, new SKColor(0, 255, 0), "monochrome, the badge");
        }

        // a 16 × 16 image: red on the left half, blue on the right
        private static IconSource HalfAndHalf(Stretch stretch)
        {
            using (var bitmap = new SKBitmap(16, 16))
            {
                for (int y = 0; y < 16; y++)
                    for (int x = 0; x < 16; x++) bitmap.SetPixel(x, y, x < 8 ? SKColors.Red : SKColors.Blue);
                IconSource icon = IconSource.FromImage(SKImage.FromBitmap(bitmap));
                icon.Stretch = stretch;
                return icon;
            }
        }

        private static SKBitmap DrawIcon(IconSource icon, SKRect rect, float scale = 1)
        {
            var bitmap = new SKBitmap(new SKImageInfo(64, 64, SKColorType.Rgba8888, SKAlphaType.Unpremul));
            using (var canvas = new SKCanvas(bitmap))
            {
                canvas.Clear(SKColors.Transparent);
                canvas.Scale(scale);
                icon.Draw(canvas, rect, new ScottPlot.Color(0, 0, 0));
            }
            return bitmap;
        }

        private static void StretchNone()
        {
            // at 100 %: 16 pixels of the screen, copied exactly
            SKBitmap b = DrawIcon(HalfAndHalf(Stretch.None), SKRect.Create(0, 0, 64, 64));
            Near(b, 23, 32, new SKColor(0, 0, 0, 0), "left of the 16 pixels", 0);
            Near(b, 24, 32, new SKColor(255, 0, 0), "its first pixel", 0);
            Near(b, 31, 32, new SKColor(255, 0, 0), "the last red pixel, not blended", 0);
            Near(b, 32, 32, new SKColor(0, 0, 255), "the first blue pixel, not blended", 0);
            Near(b, 39, 32, new SKColor(0, 0, 255), "its last pixel", 0);
            Near(b, 40, 32, new SKColor(0, 0, 0, 0), "right of the 16 pixels", 0);
            // at 200 %, as Avalonia: 16 units, 32 pixels of the screen
            SKBitmap twice = DrawIcon(HalfAndHalf(Stretch.None), SKRect.Create(0, 0, 32, 32), 2);
            Near(twice, 15, 32, new SKColor(0, 0, 0, 0), "200 %: left of the 32 pixels", 0);
            Near(twice, 17, 32, new SKColor(255, 0, 0), "200 %: its first pixels", 8);
            Near(twice, 46, 32, new SKColor(0, 0, 255), "200 %: its last pixels", 8);
            Near(twice, 48, 32, new SKColor(0, 0, 0, 0), "200 %: right of the 32 pixels", 0);
            // larger than the rectangle: cut at it
            SKBitmap small = DrawIcon(HalfAndHalf(Stretch.None), SKRect.Create(28, 28, 8, 8));
            Near(small, 26, 32, new SKColor(0, 0, 0, 0), "cut at the rectangle", 0);
            Near(small, 29, 32, new SKColor(255, 0, 0), "inside the rectangle", 0);
        }

        private static void StretchFillAndCover()
        {
            SKBitmap fill = DrawIcon(HalfAndHalf(Stretch.Fill), SKRect.Create(0, 0, 64, 32));
            Near(fill, 2, 16, new SKColor(255, 0, 0), "Fill: the left end red", 20);
            Near(fill, 61, 16, new SKColor(0, 0, 255), "Fill: the right end blue", 20);
            Near(fill, 32, 40, new SKColor(0, 0, 0, 0), "Fill: nothing below", 0);
            SKBitmap cover = DrawIcon(HalfAndHalf(Stretch.UniformToFill), SKRect.Create(0, 16, 64, 32));
            Near(cover, 2, 32, new SKColor(255, 0, 0), "UniformToFill: covers the width", 20);
            Near(cover, 61, 32, new SKColor(0, 0, 255), "UniformToFill: to the right end", 20);
            Near(cover, 32, 10, new SKColor(0, 0, 0, 0), "UniformToFill: cut above the rectangle", 0);
            Near(cover, 32, 54, new SKColor(0, 0, 0, 0), "UniformToFill: cut below it", 0);
        }

        private static void Monochrome()
        {
            SKBitmap b = Draw("<rect x='0' y='0' width='50' height='100' fill='#00ff00'/><rect x='50' y='0' width='50' height='100' fill='#00ff00' fill-opacity='0.5'/>", true);
            Near(b, 25, 50, new SKColor(255, 0, 255), "the color");
            Near(b, 75, 50, new SKColor(255, 0, 255, 128), "with the alpha");
        }
    }
}
