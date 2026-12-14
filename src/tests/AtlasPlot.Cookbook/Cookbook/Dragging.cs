using System;
using System.Linq;
using AtlasPlot.Interactivity;
using AtlasPlot.Interactivity.Responses;
using AtlasPlot.Interactivity.UserActions;
using AtlasPlot.Plottables;
using Colors = ScottPlot.Colors;
using Pixel = ScottPlot.Pixel;

namespace AtlasPlot.Cookbook.Pages
{
    [CookbookCategory(6, "dragging", "Dragging", "Plottables that implement IDraggable can be moved with a left drag that starts on them; elsewhere the left drag still zooms. Each plottable decides what a drag moves; Scatter2D moves a point or all of its points, as DragMode says.")]
    public static class Dragging
    {
        [Recipe("Drag a point", "With DragMode.Item a left drag on a point moves that point (its values in Xs and Ys change). The Dragged event follows the drag.", Svg = true)]
        public static void DragPoint(Figure figure)
        {
            Axes2D axes = figure.AddAxes2D();
            Scatter2D points = axes.Add(new Scatter2D(SampleData.Linspace(0, 10, 11), SampleData.Sin(11, amplitude: 2)));
            points.LineWidth = 1;
            points.DragMode = DragMode.Item;
            points.Dragged += (sender, e) => axes.Plot.Title(string.Format("point {0}: y = {1:0.00}", points.DraggedIndex, points.Ys[points.DraggedIndex]));

            var input = new UserInputProcessor(figure);
            Pixel from = axes.GetPixel(points.Xs[5], points.Ys[5]);
            input.Process(new LeftMouseDown(from));
            input.Process(new MouseMove(new Pixel(from.X, from.Y - 120)));
            input.Process(new LeftMouseUp(new Pixel(from.X, from.Y - 120)));
        }

        [Recipe("Drag the whole plottable", "With DragMode.Plottable a drag on any point moves all the points of the plottable.")]
        public static void DragPlottable(Figure figure)
        {
            Axes2D axes = figure.AddAxes2D();
            Scatter2D fixedPoints = axes.Add(new Scatter2D(SampleData.RandomNormal(1, 40), SampleData.RandomNormal(2, 40)));
            Scatter2D moved = axes.Add(new Scatter2D(SampleData.RandomNormal(3, 40), SampleData.RandomNormal(4, 40)));
            moved.MarkerColor = Colors.Red;
            moved.DragMode = DragMode.Plottable;

            var input = new UserInputProcessor(figure);
            Pixel from = axes.GetPixel(moved.Xs[0], moved.Ys[0]);
            input.Process(new LeftMouseDown(from));
            input.Process(new MouseMove(new Pixel(from.X + 150, from.Y)));
            input.Process(new LeftMouseUp(new Pixel(from.X + 150, from.Y)));
        }

        [Recipe("Constrain a drag", "DragItem is an intent like the others: ActionStarting can change its pixel. Here the points only move vertically, however the mouse moves.")]
        public static void VerticalOnly(Figure figure)
        {
            Axes2D axes = figure.AddAxes2D();
            Scatter2D points = axes.Add(new Scatter2D(SampleData.Linspace(0, 10, 11), new double[11]));
            points.DragMode = DragMode.Item;

            var input = new UserInputProcessor(figure);
            input.ActionStarting += (sender, e) =>
            {
                if (e.Intent == FigureIntent.DragItem) e.Pixel = new Pixel(e.Start.X, e.Pixel.Y);
            };
            Pixel from = axes.GetPixel(points.Xs[3], points.Ys[3]);
            input.Process(new LeftMouseDown(from));
            input.Process(new MouseMove(new Pixel(from.X + 200, from.Y - 100)));
            input.Process(new LeftMouseUp(new Pixel(from.X + 200, from.Y - 100)));
        }

        [Recipe("Drag the selection, Ctrl: vertical, Alt: horizontal", "DragMode.Selection moves the selected points together. By default Ctrl + drag selects and Alt + drag does nothing; here both drag a point first (Ctrl + drag elsewhere still selects), and ActionStarting keeps the move vertical while Ctrl is held and horizontal while Alt is held.")]
        public static void ConstrainWithKeys(Figure figure)
        {
            Axes2D axes = figure.AddAxes2D();
            Scatter2D points = axes.Add(new Scatter2D(SampleData.Linspace(0, 10, 11), new double[11]));
            points.DragMode = DragMode.Selection;

            var input = new UserInputProcessor(figure);
            input.Bindings.BindFirst(Gesture.Drag(MouseButton.Left, Modifiers.Control), FigureIntent.DragItem);   // Ctrl + drag on a point drags it
            input.Bindings.Bind(Gesture.Drag(MouseButton.Left, Modifiers.Alt), FigureIntent.DragItem);
            input.ActionStarting += (sender, e) =>
            {
                if (e.Intent != FigureIntent.DragItem || e.Phase != DragPhase.Move) return;
                if (input.Keys.IsPressed(Key.Control)) e.Pixel = new Pixel(e.Start.X, e.Pixel.Y);
                else if (input.Keys.IsPressed(Key.Alt)) e.Pixel = new Pixel(e.Pixel.X, e.Start.Y);
            };

            Simulate.Drag(input, axes.GetPixel(2.5, 0.5), axes.GetPixel(6.5, -0.5), Key.Control);  // select 3 to 6
            Simulate.Drag(input, axes.GetPixel(4, 0), axes.GetPixel(7, 0.6), Key.Control);         // up only
        }

        [Recipe("Drag a ScottPlot object", "ScottPlot plottables have no AtlasPlot capabilities, but any action can be replaced. Here the DragItem default action is wrapped: a drag that starts on the vertical line moves it, any other drag does what it did before.")]
        public static void DragScottPlotLine(Figure figure)
        {
            Axes2D axes = figure.AddAxes2D();
            axes.Plot.Add.Signal(SampleData.Sin(100, amplitude: 2));
            var line = axes.Plot.Add.VerticalLine(30);

            var input = new UserInputProcessor(figure);
            Action<FigureActionEventArgs> defaultDrag = input.DefaultActions[FigureIntent.DragItem];
            bool onLine = false;
            input.DefaultActions[FigureIntent.DragItem] = e =>
            {
                if (e.Phase == DragPhase.Begin) onLine = Math.Abs(axes.GetPixel(line.X, 0).X - e.Pixel.X) < 6;
                if (!onLine) { defaultDrag(e); return; }
                if (e.Phase == DragPhase.Move) line.X = axes.GetCoordinates(e.Pixel).X;
                e.Changed = true;
            };

            Simulate.Drag(input, axes.GetPixel(30, 0), axes.GetPixel(70, 0));
        }
    }
}
