using AtlasPlot.Interactivity;
using AtlasPlot.Interactivity.UserActions;
using AtlasPlot.Plottables;
using Pixel = ScottPlot.Pixel;

namespace AtlasPlot.Cookbook.Pages
{
    [CookbookCategory(82, "selection", "Selection, dragging and hit tests", "Plottables that implement ISelectable, ISelectableRegion and IHighlightable can be selected with a click or a rectangle and highlight the point under the mouse; those that implement IDraggable can be moved with a left drag that starts on them. Each one draws its selection and decides what a drag moves. Scatter2D is such a plottable; ScottPlot's own plottables are not. A hit test says what is under the mouse: a HitTestResult with the plottable, the item, the distance and a Tag, the same in 2D and 3D, also in the interaction events (e.Hit, menu.Hit).", Section = "Interaction")]
    public static class Selection
    {
        [Recipe("Select and deselect with a rectangle", "Ctrl + left drag from left to right selects the points inside the rectangle (blue), and from right to left deselects them (gray). Scatter2D rings the selected points and raises SelectionChanged. While the rectangle is dragged the points already look as they will be (ISelectionPreview), and SelectionChanged comes when the button is released: here many were selected, and a second drag, still held, is about to deselect some.", Svg = true)]
        public static void SelectRegion(Figure figure)
        {
            Axes2D axes = figure.AddAxes2D();
            Scatter2D points = axes.Plot.Add.Scatter2D(SampleData.RandomNormal(1, 300), SampleData.RandomNormal(2, 300));
            points.SelectionChanged += (sender, e) => axes.Plot.Title(points.SelectedIndices.Count + " points selected");

            var input = figure.Input;
            input.Process(new KeyDown(Key.Control));
            input.Process(new LeftMouseDown(new Pixel(150, 100)));
            input.Process(new MouseMove(new Pixel(500, 380)));
            input.Process(new LeftMouseUp(new Pixel(500, 380)));     // selected

            input.Process(new LeftMouseDown(new Pixel(380, 300)));
            input.Process(new MouseMove(new Pixel(260, 180)));       // from right to left, still held: a preview
        }

        [Recipe("Click to select a point", "A left click selects the point under the mouse; Ctrl + click adds another (or removes one already selected). A click on nothing clears the selection.")]
        public static void ClickSelect(Figure figure)
        {
            Axes2D axes = figure.AddAxes2D();
            double[] xs = SampleData.Linspace(0, 10, 21);
            Scatter2D points = axes.Plot.Add.Scatter2D(xs, SampleData.Sin(21, amplitude: 2));
            points.LineWidth = 1;

            var input = figure.Input;
            Pixel first = axes.GetPixel(points.Xs[5], points.Ys[5]);
            Pixel second = axes.GetPixel(points.Xs[14], points.Ys[14]);
            input.Process(new LeftMouseDown(first));
            input.Process(new LeftMouseUp(first));
            input.Process(new KeyDown(Key.Control));
            input.Process(new LeftMouseDown(second));
            input.Process(new LeftMouseUp(second));
        }

        [Recipe("Highlight under the mouse", "Moving the mouse highlights the point under it (the Hover intent): Scatter2D draws it larger, in HighlightColor.")]
        public static void Hover(Figure figure)
        {
            Axes2D axes = figure.AddAxes2D();
            double[] xs = SampleData.Linspace(0, 10, 21);
            Scatter2D points = axes.Plot.Add.Scatter2D(xs, SampleData.Sin(21, amplitude: 2));

            var input = figure.Input;
            input.Process(new MouseMove(axes.GetPixel(points.Xs[8], points.Ys[8])));
        }

        [Recipe("ScottPlot plottables are not selectable", "Any ScottPlot plottable can go in an Axes2D, but only plottables with the selection capabilities react: the rectangle selects the Scatter2D points (blue) and leaves the ScottPlot scatter (gray) alone.")]
        public static void OnlyCapablePlottables(Figure figure)
        {
            Axes2D axes = figure.AddAxes2D();
            axes.Plot.Add.ScatterPoints(SampleData.RandomNormal(3, 200), SampleData.RandomNormal(4, 200), ScottPlot.Colors.Gray);
            axes.Plot.Add.Scatter2D(SampleData.RandomNormal(1, 200), SampleData.RandomNormal(2, 200));

            var input = figure.Input;
            input.Process(new KeyDown(Key.Control));
            input.Process(new LeftMouseDown(new Pixel(200, 120)));
            input.Process(new MouseMove(new Pixel(450, 360)));
            input.Process(new LeftMouseUp(new Pixel(450, 360)));
        }

        [Recipe("Select and highlight in 3D", "The points of a 3D scatter are selected as in 2D, with a click or with Ctrl + drag (those whose projection falls inside the rectangle), and the one under the mouse is highlighted, once IsSelectionEnabled and IsHighlightEnabled are set: 3D plottables do neither by default, so surfaces shown for their shape do not light up. Axes3D.GetPixel gives the figure pixel of a data point.")]
        public static void SelectRegion3D(Figure figure)
        {
            Axes3D axes = figure.AddAxes3D();
            double[] xs = SampleData.RandomNormal(1, 400), ys = SampleData.RandomNormal(2, 400), zs = SampleData.RandomNormal(3, 400);
            var cloud = axes.Plot.Add.ScatterPoints(xs, ys, zs);
            cloud.IsSelectionEnabled = true;
            cloud.IsHighlightEnabled = true;

            var input = figure.Input;
            Simulate.Drag(input, new Pixel(260, 170), new Pixel(390, 300), Key.Control);
            Simulate.Move(input, axes.GetPixel(new Coordinates3D(xs[7], ys[7], zs[7])));
        }

        [Recipe("Delete the selected points", "The Delete key performs the Delete intent, whose default action does nothing: the application says what it deletes. Here ActionStarting removes the selected points.")]
        public static void DeleteSelected(Figure figure)
        {
            Axes2D axes = figure.AddAxes2D();
            Scatter2D points = axes.Plot.Add.Scatter2D(SampleData.RandomNormal(1, 300), SampleData.RandomNormal(2, 300));

            var input = figure.Input;
            input.ActionStarting += (sender, e) =>
            {
                if (e.Intent == FigureIntent.Delete) e.Changed = points.RemoveSelected() > 0;
            };

            Simulate.Drag(input, new Pixel(250, 150), new Pixel(420, 320), Key.Control);   // select
            Simulate.Key(input, Key.Delete, new Pixel(320, 240));                          // delete
        }
    }
}
