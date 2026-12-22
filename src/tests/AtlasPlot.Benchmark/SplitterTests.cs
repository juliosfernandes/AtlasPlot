// GridSplitter: columns in pixels and in shares, least and most sizes, rows, the preview, Esc, the arrow keys and the
// Thumb's drag events. The exit code is the number of failures.
using System;
using AtlasPlot.Controls;
using AtlasPlot.Interactivity;
using AtlasPlot.Interactivity.UserActions;
using Pixel = ScottPlot.Pixel;

namespace AtlasPlot.Benchmark
{
    internal static class SplitterTests
    {
        private static int failed;

        public static int Run()
        {
            Test("a column in pixels and a share", PixelsAndShare);
            Test("two shares stay shares", TwoShares);
            Test("the least width holds", MinWidth);
            Test("rows", Rows);
            Test("the preview resizes on release", Preview);
            Test("Esc undoes the drag", Escape);
            Test("the arrow keys move it", Keys);
            Test("the drag events", Events);
            Console.WriteLine(failed == 0 ? "splitters: all passed" : "splitters: " + failed + " failed");
            return failed;
        }

        private static void Test(string name, Action test)
        {
            try { test(); Console.WriteLine("ok    " + name); }
            catch (Exception ex) { failed++; Console.WriteLine("FAIL  " + name + ": " + ex.Message); }
        }

        private static void Check(bool ok, string what) { if (!ok) throw new Exception(what); }

        private static bool Near(double a, double b) { return Math.Abs(a - b) < 1.5; }

        // a figure 800 × 600 whose content is a grid of three columns (or rows) with a splitter in the middle one
        private static Grid Make(Figure figure, string lengths, bool rows, out GridSplitter splitter)
        {
            figure.Input.SetSize(800, 600);
            var grid = rows ? new Grid { RowDefinitions = new RowDefinitions(lengths) } : new Grid { ColumnDefinitions = new ColumnDefinitions(lengths) };
            splitter = new GridSplitter();
            if (rows) Grid.SetRow(splitter, 1); else Grid.SetColumn(splitter, 1);
            grid.Children.Add(new TextBlock("a"));
            grid.Children.Add(splitter);
            var b = new TextBlock("b");
            if (rows) Grid.SetRow(b, 2); else Grid.SetColumn(b, 2);
            grid.Children.Add(b);
            figure.Content = grid;
            Layout(figure);
            return grid;
        }

        private static void Layout(Figure figure) { figure.Input.Process(new MouseMove(new Pixel(1, 1))); }

        private static void Drag(Figure figure, GridSplitter s, float dx, float dy, bool release = true)
        {
            Pixel c = s.LastRect.Center;
            figure.Input.Process(new MouseMove(c));
            figure.Input.Process(new LeftMouseDown(c));
            figure.Input.Process(new MouseMove(new Pixel(c.X + dx / 2, c.Y + dy / 2)));
            figure.Input.Process(new MouseMove(new Pixel(c.X + dx, c.Y + dy)));
            if (release) figure.Input.Process(new LeftMouseUp(new Pixel(c.X + dx, c.Y + dy)));
        }

        private static string Widths(Grid g) { return string.Join(",", Array.ConvertAll(g.ColumnDefinitions.ToArray(), c => Math.Round(c.ActualWidth).ToString())); }

        private static void PixelsAndShare()
        {
            var figure = new Figure();
            GridSplitter s;
            Grid g = Make(figure, "200,6,*", false, out s);
            Check(Near(g.ColumnDefinitions[0].ActualWidth, 200), "laid out: " + Widths(g));
            Drag(figure, s, 100, 0);
            Layout(figure);
            Check(g.ColumnDefinitions[0].Width.GridUnitType == GridUnitType.Pixel && Near(g.ColumnDefinitions[0].Width.Value, 300), "300 pixels: " + g.ColumnDefinitions[0].Width.Value);
            Check(g.ColumnDefinitions[2].Width.GridUnitType == GridUnitType.Star && Near(g.ColumnDefinitions[2].ActualWidth, 800 - 306), "the share takes the rest: " + Widths(g));
        }

        private static void TwoShares()
        {
            var figure = new Figure();
            GridSplitter s;
            Grid g = Make(figure, "*,6,*", false, out s);
            double a = g.ColumnDefinitions[0].ActualWidth;
            Drag(figure, s, 50, 0);
            Layout(figure);
            Check(g.ColumnDefinitions[0].Width.GridUnitType == GridUnitType.Star && g.ColumnDefinitions[2].Width.GridUnitType == GridUnitType.Star, "still shares");
            Check(Near(g.ColumnDefinitions[0].ActualWidth, a + 50) && Near(g.ColumnDefinitions[2].ActualWidth, 800 - 6 - a - 50), "50 pixels moved: " + Widths(g));
        }

        private static void MinWidth()
        {
            var figure = new Figure();
            GridSplitter s;
            Grid g = Make(figure, "200,6,*", false, out s);
            g.ColumnDefinitions[0].MinWidth = 150;
            Drag(figure, s, -200, 0);
            Layout(figure);
            Check(Near(g.ColumnDefinitions[0].ActualWidth, 150), "held at 150: " + Widths(g));
        }

        private static void Rows()
        {
            var figure = new Figure();
            GridSplitter s;
            Grid g = Make(figure, "*,6,100", true, out s);
            Check(s.ActualResizeDirection == GridResizeDirection.Rows, "wider than tall: rows");
            Drag(figure, s, 0, -40);
            Layout(figure);
            Check(Near(g.RowDefinitions[2].ActualHeight, 140), "the bottom row is 140: " + g.RowDefinitions[2].ActualHeight);
        }

        private static void Preview()
        {
            var figure = new Figure();
            GridSplitter s;
            Grid g = Make(figure, "200,6,*", false, out s);
            s.ShowsPreview = true;
            Drag(figure, s, 60, 0, release: false);
            Layout(figure);
            Check(Near(g.ColumnDefinitions[0].ActualWidth, 200), "unchanged while dragged: " + Widths(g));
            figure.Input.Process(new LeftMouseUp(new Pixel(s.LastRect.Center.X + 60, s.LastRect.Center.Y)));
            Layout(figure);
            Check(Near(g.ColumnDefinitions[0].ActualWidth, 260), "260 once released: " + Widths(g));
        }

        private static void Escape()
        {
            var figure = new Figure();
            GridSplitter s;
            Grid g = Make(figure, "200,6,*", false, out s);
            Drag(figure, s, 90, 0, release: false);
            figure.Input.Process(new KeyDown(Key.Escape));
            figure.Input.Process(new LeftMouseUp(new Pixel(s.LastRect.Center.X + 90, s.LastRect.Center.Y)));
            Layout(figure);
            Check(Near(g.ColumnDefinitions[0].ActualWidth, 200) && !s.IsDragging, "back to 200: " + Widths(g));
        }

        private static void Keys()
        {
            var figure = new Figure();
            GridSplitter s;
            Grid g = Make(figure, "200,6,*", false, out s);
            s.Focus();
            figure.Input.Process(new KeyDown(Key.Right));
            figure.Input.Process(new KeyUp(Key.Right));
            Layout(figure);
            Check(Near(g.ColumnDefinitions[0].ActualWidth, 210), "10 pixels to the right: " + Widths(g));
        }

        private static void Events()
        {
            var figure = new Figure();
            GridSplitter s;
            Make(figure, "200,6,*", false, out s);
            string seen = "";
            double last = 0;
            s.DragStarted += (o, e) => seen += "S";
            s.DragDelta += (o, e) => { seen += "D"; last = e.Vector.X; };
            s.DragCompleted += (o, e) => seen += "C";
            Drag(figure, s, 30, 0);
            Check(seen == "SDDC" && Near(last, 30), "started, two moves, completed: " + seen + " " + last);
        }
    }
}
