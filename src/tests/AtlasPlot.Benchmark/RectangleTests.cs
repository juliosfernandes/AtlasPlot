// The rectangle dragged with the mouse (zoom, select, deselect): however its gesture ends, the control is asked for a
// frame without it. A small axes that draws nothing records the regions, so what is checked is what is asked for.
using System;
using System.Linq;
using AtlasPlot.Interactivity;
using AtlasPlot.Interactivity.UserActions;
using AtlasPlot.Overlays;
using Pixel = ScottPlot.Pixel;
using PixelRect = ScottPlot.PixelRect;

namespace AtlasPlot.Benchmark
{
    internal static class RectangleTests
    {
        private static int failed;

        public static int Run()
        {
            Test("select: the rectangle goes at the release", () => Release(new Pixel(300, 300), false));
            Test("deselect: the rectangle goes at the release", () => Release(new Pixel(100, 100), true));
            Test("a handler of the selection sees a frame asked for without the rectangle", DuringTheHandler);
            Test("a handler of the selection that fails leaves no rectangle", FailingHandler);
            Test("the focus lost during the drag", LostFocus);
            Test("a release handled by the application", HandledRelease);
            Console.WriteLine(failed == 0 ? "rectangles: all passed" : "rectangles: " + failed + " failed");
            return failed;
        }

        private static void Test(string name, Action test)
        {
            try { test(); Console.WriteLine("ok    " + name); }
            catch (Exception ex) { failed++; Console.WriteLine("FAIL  " + name + ": " + ex.Message); }
        }

        private static void Check(bool ok, string what) { if (!ok) throw new Exception(what); }

        private sealed class Region : Axes
        {
            public override CoordinateSystem CoordinateSystem { get { return CoordinateSystem.Cartesian2D; } }
            public int Selected, Deselected;
            public Action Handler;

            public override void SelectRegion(PixelRect rectangle, bool deselect)
            {
                if (deselect) Deselected++; else Selected++;
                if (Handler != null) Handler();
            }
        }

        // a figure in a control: OnScreen is whether the last frame asked for has the rectangle
        private sealed class View
        {
            public readonly Figure Figure = new Figure();
            public readonly Region Axes = new Region();
            public readonly FigureHost Host;
            public bool OnScreen;

            public View()
            {
                Figure.Add(Axes);
                Host = new FigureHost(Figure);
                Host.SetSize(400, 400);
                Host.RedrawRequested += (s, e) => { OnScreen = Figure.Elements.OfType<RectangleOverlay>().Any(); Figure.TakeDamage(); };
            }

            public void Send(IUserAction action) { Host.Send(action, false, true, false); }

            public void Drag(Pixel to)
            {
                Send(new LeftMouseDown(new Pixel(200, 200)));
                Send(new MouseMove(new Pixel((200 + to.X) / 2, (200 + to.Y) / 2)));
                Send(new MouseMove(to));
                Check(OnScreen, "no rectangle while dragging");
            }
        }

        private static void Release(Pixel to, bool deselect)
        {
            var view = new View();
            view.Drag(to);
            view.Send(new LeftMouseUp(to));
            Check(!view.OnScreen, "the rectangle is still shown");
            Check(view.Axes.Selected == (deselect ? 0 : 1) && view.Axes.Deselected == (deselect ? 1 : 0), "the region was not applied once");
        }

        // a dialog opened by the handler paints the control before the input is done
        private static void DuringTheHandler()
        {
            var view = new View();
            bool? shown = null;
            view.Axes.Handler = () => shown = view.OnScreen;
            view.Drag(new Pixel(300, 300));
            view.Send(new LeftMouseUp(new Pixel(300, 300)));
            Check(shown == false, "the rectangle is shown while the handler runs");
        }

        private static void FailingHandler()
        {
            var view = new View();
            view.Drag(new Pixel(300, 300));
            view.Axes.Handler = () => { throw new InvalidOperationException("of the application"); };
            bool thrown = false;
            try { view.Send(new LeftMouseUp(new Pixel(300, 300))); }
            catch (InvalidOperationException) { thrown = true; }
            Check(thrown, "the exception was hidden");
            Check(!view.OnScreen, "the rectangle is still shown");
        }

        private static void LostFocus()
        {
            var view = new View();
            view.Drag(new Pixel(300, 300));
            view.Host.Input.Reset();   // what the controls do when they lose the focus
            Check(!view.OnScreen, "the rectangle is still shown");
        }

        private static void HandledRelease()
        {
            var view = new View();
            view.Axes.PointerReleased += (s, e) => e.Handled = true;
            view.Drag(new Pixel(300, 300));
            view.Send(new LeftMouseUp(new Pixel(300, 300)));
            Check(!view.OnScreen, "the rectangle is still shown");
            view.Send(new MouseMove(new Pixel(320, 320)));
            Check(!view.OnScreen, "the rectangle follows the mouse with no button down");
            Check(view.Axes.Selected == 0, "the release was handled: nothing is selected");
        }
    }
}
