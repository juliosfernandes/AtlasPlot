// The gestures a user makes over a figure, for the tests of partial frames (Skia here, OpenGL in AtlasPlot.GLTests):
// after each step the frame on screen must have the pixels of the whole figure drawn again.
using System;
using System.Linq;
using AtlasPlot.Interactivity;
using AtlasPlot.Interactivity.UserActions;
using Pixel = ScottPlot.Pixel;

namespace AtlasPlot.Benchmark
{
    internal static class GestureScript
    {
        /// <summary>Hover, wheel, pan, rotate and a zoom rectangle over each of the first axes; <paramref name="step"/> after each action.</summary>
        /// <remarks>
        /// <paramref name="twin"/> shows another figure of the same recipe and gets the same actions: it draws everything at
        /// each frame (<see cref="Figure.PartialRedraws"/> off), to compare with. Not the same figure drawn again: a 2D plot
        /// settles its margins over the two frames after a change, so drawing it once more would differ.
        /// </remarks>
        public static void Run(FigureHost host, FigureHost twin, Action<string> step)
        {
            int n = 0;
            foreach (Axes axes in host.Figure.Axes.Where(a => a.IsVisible).Take(4).ToList())
            {
                Pixel c = axes.LastRect.Center;
                string on = axes.GetType().Name + " " + n++ + ": ";
                Action<string, IUserAction> send = (name, action) => { host.Send(action); twin.Send(action); step(on + name); };
                send("move", new MouseMove(c));
                send("wheel", new MouseWheelUp(c));
                send("pan press", new MiddleMouseDown(c));
                send("pan", new MouseMove(new Pixel(c.X + 12, c.Y + 7)));
                send("pan more", new MouseMove(new Pixel(c.X + 20, c.Y - 5)));
                send("pan release", new MiddleMouseUp(new Pixel(c.X + 20, c.Y - 5)));
                send("rotate press", new RightMouseDown(c));
                send("rotate", new MouseMove(new Pixel(c.X + 15, c.Y + 9)));
                send("rotate release", new RightMouseUp(new Pixel(c.X + 15, c.Y + 9)));
                send("rectangle press", new LeftMouseDown(c));
                send("rectangle", new MouseMove(new Pixel(c.X + 25, c.Y + 20)));
                send("rectangle more", new MouseMove(new Pixel(c.X + 40, c.Y + 30)));
                send("rectangle back", new MouseMove(new Pixel(c.X - 20, c.Y + 12)));
                send("rectangle release", new LeftMouseUp(new Pixel(c.X - 20, c.Y + 12)));
            }
        }

        /// <summary>Two dense 2D plots and two 3D surfaces with controls: what a window with many axes in one figure costs.</summary>
        public static Figure HeavyFigure()
        {
            var figure = new Figure();
            GridSpec grid = figure.Grid(2, 2);
            var random = new Random(1);
            for (int k = 0; k < 2; k++)
            {
                double[] xs = new double[60000], ys = new double[60000];
                for (int i = 0; i < xs.Length; i++) { xs[i] = random.NextDouble() * 100; ys[i] = random.NextDouble() * 100; }
                figure.AddAxes2D(grid[0, k]).Plot.Add.ScatterPoints(xs, ys);
                figure.AddAxes3D(grid[1, k]).Plot.Add.Function((x, y) => Math.Sin(x) * Math.Cos(y), -3, 3, -3, 3, 200, 200);
            }
            figure.Add(new Controls.Button("Button"), new FigureRect(0.45, 0.47, 0.1, 0.05));
            return figure;
        }
    }
}
