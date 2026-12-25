// AxesToolbar and Input.DragMode: what a mouse drag and a finger do in each mode, and the buttons turning modes off.
using System;
using System.Linq;
using AtlasPlot.Controls;
using AtlasPlot.Cookbook;
using AtlasPlot.Interactivity;
using AtlasPlot.Interactivity.UserActions;
using AtlasPlot.Plottables;
using Pixel = ScottPlot.Pixel;

namespace AtlasPlot.Benchmark
{
    internal static class AxesToolbarTests
    {
        private static int failed;

        public static int Run()
        {
            Test("zoom mode: a drag zooms", ZoomMode);
            Test("pan mode: a left drag pans", PanMode);
            Test("select mode: a drag selects", SelectMode);
            Test("a second press turns the mode off", Toggle);
            Test("a tap on a button", Tap);
            Test("a finger in zoom mode zooms, without a mode it pans", Finger);
            Console.WriteLine(failed == 0 ? "axes toolbar: all passed" : "axes toolbar: " + failed + " failed");
            return failed;
        }

        private static void Test(string name, Action test)
        {
            try { test(); Console.WriteLine("ok    " + name); }
            catch (Exception ex) { failed++; Console.WriteLine("FAIL  " + name + ": " + ex.Message); }
        }

        private static void Check(bool ok, string what) { if (!ok) throw new Exception(what); }

        private static Axes2D Make(out Figure figure, out AxesToolbar toolbar, out Scatter2D points)
        {
            figure = new Figure();
            figure.Input.SetSize(800, 600);
            Axes2D axes = figure.AddAxes2D();
            points = axes.Plot.Add.Scatter2D(SampleData.Linspace(0, 10, 50), SampleData.Linspace(0, 10, 50));
            axes.Plot.Axes.SetLimits(0, 10, 0, 10);
            toolbar = AxesToolbar.AddTo(axes);
            figure.Input.Process(new MouseMove(new Pixel(1, 1)));
            return axes;
        }

        private static void Drag(Figure figure, Pixel a, Pixel b)
        {
            figure.Input.Process(new MouseMove(a));
            figure.Input.Process(new LeftMouseDown(a));
            figure.Input.Process(new MouseMove(new Pixel((a.X + b.X) / 2, (a.Y + b.Y) / 2)));
            figure.Input.Process(new MouseMove(b));
            figure.Input.Process(new LeftMouseUp(b));
        }

        private static void ZoomMode()
        {
            Figure f; AxesToolbar t; Scatter2D p;
            Axes2D axes = Make(out f, out t, out p);
            t.Press(AxesToolbarButtons.Zoom);
            Check(f.Input.DragMode == FigureIntent.ZoomToRectangle, "the mode is on");
            Drag(f, axes.GetPixel(2, 8), axes.GetPixel(4, 6));
            var x = axes.Plot.Axes.GetLimits();
            Check(Math.Abs(x.Left - 2) < 0.3 && Math.Abs(x.Right - 4) < 0.3, "zoomed to 2..4: " + x.Left + ".." + x.Right);
        }

        private static void PanMode()
        {
            Figure f; AxesToolbar t; Scatter2D p;
            Axes2D axes = Make(out f, out t, out p);
            t.Press(AxesToolbarButtons.Pan);
            Pixel a = axes.GetPixel(5, 5), b = axes.GetPixel(3, 5);
            Drag(f, a, b);
            var x = axes.Plot.Axes.GetLimits();
            Check(Math.Abs(x.Left - 2) < 0.3 && Math.Abs(x.Right - 12) < 0.3, "moved by 2: " + x.Left + ".." + x.Right);
        }

        private static void SelectMode()
        {
            Figure f; AxesToolbar t; Scatter2D p;
            Axes2D axes = Make(out f, out t, out p);
            t.Press(AxesToolbarButtons.Select);
            Drag(f, axes.GetPixel(1, 4), axes.GetPixel(4, 1));
            Check(p.SelectedIndices.Count > 5, "points selected: " + p.SelectedIndices.Count);
            var x = axes.Plot.Axes.GetLimits();
            Check(Math.Abs(x.Left) < 0.01 && Math.Abs(x.Right - 10) < 0.01, "the view did not change");
        }

        private static void Toggle()
        {
            Figure f; AxesToolbar t; Scatter2D p;
            Make(out f, out t, out p);
            t.Press(AxesToolbarButtons.Pan);
            t.Press(AxesToolbarButtons.Pan);
            Check(f.Input.DragMode == null, "off again");
            t.Press(AxesToolbarButtons.Zoom);
            t.Press(AxesToolbarButtons.Select);
            Check(f.Input.DragMode == FigureIntent.SelectRegion, "one mode at a time");
        }

        private static void Tap()
        {
            Figure f; AxesToolbar t; Scatter2D p;
            Make(out f, out t, out p);
            // the second button (pan), by a click at its middle
            float size = t.ButtonSize;
            var at = new Pixel(t.LastRect.Left + 3 + size * 1.5f, t.LastRect.Top + 3 + size / 2);
            f.Input.Process(new MouseMove(at));
            f.Input.Process(new LeftMouseDown(at));
            f.Input.Process(new LeftMouseUp(at));
            Check(f.Input.DragMode == FigureIntent.Pan, "pan by a click: " + f.Input.DragMode);
        }

        private static void Finger()
        {
            Figure f; AxesToolbar t; Scatter2D p;
            Axes2D axes = Make(out f, out t, out p);
            var host = new FigureHost(f);
            host.SetSize(800, 600);
            var touch = new TouchGestures(host) { Inertia = false };
            Action<Pixel, Pixel> swipe = (a, b) =>
            {
                touch.Down(1, a);
                touch.Move(1, new Pixel((a.X + b.X) / 2, (a.Y + b.Y) / 2));
                touch.Move(1, b);
                touch.Up(1, b);
            };
            swipe(axes.GetPixel(5, 5), axes.GetPixel(3, 5));
            var x = axes.Plot.Axes.GetLimits();
            Check(Math.Abs(x.Left - 2) < 0.3 && Math.Abs(x.Right - 12) < 0.3, "without a mode the finger pans: " + x.Left + ".." + x.Right);
            axes.Plot.Axes.SetLimits(0, 10, 0, 10);
            f.Input.Process(new MouseMove(new Pixel(1, 1)));
            t.Press(AxesToolbarButtons.Zoom);
            swipe(axes.GetPixel(2, 8), axes.GetPixel(4, 6));
            x = axes.Plot.Axes.GetLimits();
            Check(Math.Abs(x.Left - 2) < 0.3 && Math.Abs(x.Right - 4) < 0.3, "in zoom mode the finger zooms: " + x.Left + ".." + x.Right);
        }
    }
}
