// Popups with more room than the figure (Figure.PopupArea, what a control that shows them in windows of their own sets):
// where they open, the mouse in them, the frames without them. The exit code is the number of failures.
using System;
using System.Linq;
using AtlasPlot.Controls;
using AtlasPlot.Interactivity.UserActions;
using AtlasPlot.Skia;
using SkiaSharp;
using Pixel = ScottPlot.Pixel;
using PixelRect = ScottPlot.PixelRect;

namespace AtlasPlot.Benchmark
{
    internal static class PopupTests
    {
        private static int failed;

        public static int Run()
        {
            Test("in the figure without a popup area", Inside);
            Test("a list opens past the figure", Below);
            Test("above where the room ends below", Above);
            Test("a click past the figure chooses, one elsewhere closes", Clicks);
            Test("a submenu past the figure", Submenu);
            Test("a calendar past the figure", CalendarPopup);
            Test("a color panel past the figure, above it", ColorPopup);
            Test("a calendar placed in a figure is no popup", PlacedCalendar);
            Test("a tooltip past the figure", Tooltip);
            Test("frames leave the popup out, it is drawn alone", Drawing);
            Console.WriteLine(failed == 0 ? "popups: all passed" : "popups: " + failed + " failed");
            return failed;
        }

        private static void Test(string name, Action test)
        {
            try { test(); Console.WriteLine("ok    " + name); }
            catch (Exception ex) { failed++; Console.WriteLine("FAIL  " + name + ": " + ex.Message); }
        }

        private static void Check(bool ok, string what) { if (!ok) throw new Exception(what); }

        // a 300 x 120 figure with a combo box, 8 options, at its bottom; the screen reaches `below` pixels past it
        private static Figure NewFigure(out ComboBox box, float below)
        {
            var figure = new Figure();
            figure.Input.SetSize(300, 120);
            if (below > 0) figure.PopupArea = at => new PixelRect(-500, 1000, 120 + below, -600);
            box = figure.Add(new ComboBox(Enumerable.Range(1, 8).Select(i => "Option " + i).ToArray()), new PixelPlacement(new PixelRect(10, 120, 115, 87)));
            figure.Layout(300, 120);
            box.Open();
            return figure;
        }

        private static ContextMenu Menu(Figure figure) { return figure.Elements.OfType<ContextMenu>().FirstOrDefault(); }

        private static Pixel Center(PixelRect r) { return new Pixel((r.Left + r.Right) / 2, (r.Top + r.Bottom) / 2); }

        private static void Inside()
        {
            ComboBox box;
            Figure figure = NewFigure(out box, 0);
            SKRect b = ((IPopup)Menu(figure)).PopupBounds;
            Check(Menu(figure).LastRect.Bottom == 120 && Menu(figure).ItemRect("Option 1").Top >= 0, "not in the figure: " + b);
        }

        private static void Below()
        {
            ComboBox box;
            Figure figure = NewFigure(out box, 700);
            PixelRect first = Menu(figure).ItemRect("Option 1"), last = Menu(figure).ItemRect("Option 8");
            Check(first.Top > 115 && last.Bottom > 250, "first " + first + ", last " + last);
        }

        private static void Above()
        {
            ComboBox box;
            Figure figure = NewFigure(out box, 60);
            PixelRect first = Menu(figure).ItemRect("Option 1"), last = Menu(figure).ItemRect("Option 8");
            Check(first.Top < 0 && last.Bottom <= 87, "first " + first + ", last " + last);
        }

        private static void Clicks()
        {
            ComboBox box;
            Figure figure = NewFigure(out box, 700);
            Pixel p = Center(Menu(figure).ItemRect("Option 7"));
            figure.Input.Process(new MouseMove(p));
            figure.Input.Process(new LeftMouseDown(p));
            figure.Input.Process(new LeftMouseUp(p));
            Check(box.SelectedItem == "Option 7" && Menu(figure) == null, "chosen " + box.SelectedItem);
            box.Open();
            figure.Input.Process(new LeftMouseDown(new Pixel(-300, 400)));
            Check(Menu(figure) == null && box.SelectedItem == "Option 7", "not closed");
        }

        private static void Submenu()
        {
            var figure = new Figure { PopupArea = at => new PixelRect(-500, 1000, 800, -600) };
            figure.Input.SetSize(300, 120);
            ContextMenu menu = ContextMenu.Show(figure, new[] { MenuItem.Submenu("More", new MenuItem("One", null), new MenuItem("Two", null)) }, new Pixel(280, 100));
            menu.PointAt(Center(menu.ItemRect("More")));
            Check(menu.ItemRect("More").Left >= 280 && menu.ItemRect("Two").Left > menu.ItemRect("More").Right, "submenu at " + menu.ItemRect("Two"));
        }

        private static Figure Small(FigureElement element, float below)
        {
            var figure = new Figure { PopupArea = at => new PixelRect(-500, 1000, 40 + below, -600) };
            figure.Input.SetSize(160, 40);
            figure.Add(element, new PixelPlacement(new PixelRect(5, 155, 35, 5)));
            figure.Layout(160, 40);
            return figure;
        }

        private static void Press(Figure figure, Pixel p)
        {
            figure.Input.Process(new MouseMove(p));
            figure.Input.Process(new LeftMouseDown(p));
            figure.Input.Process(new LeftMouseUp(p));
        }

        private static void CalendarPopup()
        {
            var picker = new CalendarDatePicker(new DateTime(2026, 3, 14));
            Figure figure = Small(picker, 600);
            picker.Open();
            var calendar = (Calendar)figure.LastLayout.First(l => l.Element is Calendar).Element;
            PixelRect r = calendar.LastRect;
            Check(r.Top == 41 && r.Height == calendar.DesiredSize.Height && figure.ShowsOutside(calendar), "at " + r);
            Press(figure, Center(r));
            Check(!picker.IsDropDownOpen && picker.SelectedDate != new DateTime(2026, 3, 14), "no day chosen: " + picker.SelectedDate);
            picker.Open();
            figure.Input.Process(new LeftMouseDown(new Pixel(-200, 300)));
            Check(!picker.IsDropDownOpen, "not closed by a click elsewhere");
        }

        private static void ColorPopup()
        {
            var picker = new ColorPicker(null, new ScottPlot.Color(200, 40, 40));
            Figure figure = Small(picker, 60);
            picker.Open();
            PixelRect r = figure.LastLayout.First(l => l.Element is ColorView).Rect;
            Check(r.Bottom == -1 && r.Right == 155, "at " + r);
            Press(figure, new Pixel(r.Left + 100, r.Top + 60));
            Check(picker.IsDropDownOpen && picker.Color.ToHex() != "#C82828", "the click did not choose a color");
            ((IPopup)figure.Elements.OfType<ColorView>().First()).Close();
            Check(!picker.IsDropDownOpen, "not closed");
        }

        private static void PlacedCalendar()
        {
            var calendar = new Calendar();
            Figure figure = Small(calendar, 600);
            Check(!figure.ShowsOutside(calendar), "taken for a popup");
        }

        private static void Tooltip()
        {
            Figure figure = Small(new Button("Go") { ToolTip = "Goes there" }, 600);
            Tooltips tips = figure.Tooltips();
            tips.Delay = 0;
            Check(((IPopup)tips).PopupBounds.IsEmpty, "shown before the mouse is there");
            figure.Input.Process(new MouseMove(new Pixel(100, 30)));
            figure.Layout(160, 40);
            SKRect b = ((IPopup)tips).PopupBounds;
            Check(tips.ShownText != null && b.Bottom > 60 && b.Right > 160, "at " + b);
            figure.Input.Process(new MouseLeave());
            Check(((IPopup)tips).PopupBounds.IsEmpty, "still shown");
        }

        private static void Drawing()
        {
            ComboBox box;
            Figure figure = NewFigure(out box, 700);
            byte[] open = Pixels(300, 120, c => SkiaBackend.Render(figure, c, 300, 120));
            ElementLayout item = figure.LastLayout.First(l => l.Element is IPopup);
            SKRectI b = SKRectI.Ceiling(((IPopup)item.Element).PopupBounds, true);
            byte[] alone = Pixels(b.Width, b.Height, c => { c.Clear(SKColors.Transparent); c.Translate(-b.Left, -b.Top); SkiaBackend.RenderPopup(figure, c, item); });
            Check(alone[3] == 0, "its corner is not transparent");
            Check(alone[(b.Height / 2 * b.Width + b.Width / 2) * 4 + 3] == 255, "its middle is not drawn");
            int w = b.Width;
            Check(Enumerable.Range(0, b.Height).All(y => alone[y * w * 4 + 3] < 12), "its shadow is cut");
            // the same frame as with the popup out of the way (still open: the box shows it)
            Menu(figure).IsVisible = false;
            byte[] without = Pixels(300, 120, c => SkiaBackend.Render(figure, c, 300, 120));
            Check(open.SequenceEqual(without), "the figure's frame has the popup");
        }

        private static byte[] Pixels(int w, int h, Action<SKCanvas> draw)
        {
            using (SKSurface surface = SKSurface.Create(new SKImageInfo(w, h, SKColorType.Bgra8888, SKAlphaType.Premul)))
            {
                draw(surface.Canvas);
                using (SKImage image = surface.Snapshot())
                using (SKBitmap bitmap = SKBitmap.FromImage(image)) return bitmap.Bytes;
            }
        }
    }
}
