using AtlasPlot.Interactivity;
using AtlasPlot.Interactivity.UserActions;
using AtlasPlot.Plottables;
using Pixel = ScottPlot.Pixel;

namespace AtlasPlot.Cookbook.Pages
{
    [CookbookCategory(6, "selection", "Selection and highlight", "Plottables that implement ISelectable, ISelectableRegion and IHighlightable can be selected with a click or a rectangle and highlight the point under the mouse; each one draws its selection its own way. Scatter2D is such a plottable; ScottPlot's own plottables are not selectable.")]
    public static class Selection
    {
        [Recipe("Select points with a rectangle", "Ctrl + left drag from left to right selects the points inside the rectangle. Scatter2D rings the selected points and raises SelectionChanged.", Svg = true)]
        public static void SelectRegion(Figure figure)
        {
            Axes2D axes = figure.AddAxes2D();
            Scatter2D points = axes.Plot.Add.Scatter2D(SampleData.RandomNormal(1, 300), SampleData.RandomNormal(2, 300));
            points.SelectionChanged += (sender, e) => axes.Plot.Title(points.SelectedIndices.Count + " points selected");

            var input = figure.Input;
            input.Process(new KeyDown(Key.Control));
            input.Process(new LeftMouseDown(new Pixel(250, 150)));
            input.Process(new MouseMove(new Pixel(420, 320)));
            input.Process(new LeftMouseUp(new Pixel(420, 320)));
        }

        [Recipe("Deselect with a rectangle", "Ctrl + left drag from right to left deselects the points inside the rectangle (gray while dragging).")]
        public static void DeselectRegion(Figure figure)
        {
            Axes2D axes = figure.AddAxes2D();
            Scatter2D points = axes.Plot.Add.Scatter2D(SampleData.RandomNormal(1, 300), SampleData.RandomNormal(2, 300));

            var input = figure.Input;
            input.Process(new KeyDown(Key.Control));
            input.Process(new LeftMouseDown(new Pixel(150, 100)));   // select a large region...
            input.Process(new MouseMove(new Pixel(500, 380)));
            input.Process(new LeftMouseUp(new Pixel(500, 380)));
            input.Process(new LeftMouseDown(new Pixel(380, 300)));   // ...then deselect a part of it
            input.Process(new MouseMove(new Pixel(260, 180)));
            input.Process(new LeftMouseUp(new Pixel(260, 180)));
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

        [Recipe("Select points in 3D with a rectangle", "The same Ctrl + drag selects the points of a 3D scatter whose projection falls inside the rectangle, once its IsSelectionEnabled is true.")]
        public static void SelectRegion3D(Figure figure)
        {
            Axes3D axes = figure.AddAxes3D();
            var cloud = axes.Plot.Add.ScatterPoints(SampleData.RandomNormal(1, 400), SampleData.RandomNormal(2, 400), SampleData.RandomNormal(3, 400));
            cloud.IsSelectionEnabled = true;   // 3D plottables select only when asked to

            var input = figure.Input;
            input.Process(new KeyDown(Key.Control));
            input.Process(new LeftMouseDown(new Pixel(260, 170)));
            input.Process(new MouseMove(new Pixel(390, 300)));
            input.Process(new LeftMouseUp(new Pixel(390, 300)));
        }

        [Recipe("Highlight in 3D", "The point of a 3D scatter under the mouse is highlighted the same way as in 2D once IsHighlightEnabled is set (3D plottables do not highlight by default). Axes3D.GetPixel gives the figure pixel of a data point.")]
        public static void Hover3D(Figure figure)
        {
            Axes3D axes = figure.AddAxes3D();
            double[] xs = SampleData.RandomNormal(1, 60), ys = SampleData.RandomNormal(2, 60), zs = SampleData.RandomNormal(3, 60);
            axes.Plot.Add.ScatterPoints(xs, ys, zs).IsHighlightEnabled = true;

            var input = figure.Input;
            input.Process(new MouseMove(axes.GetPixel(new Coordinates3D(xs[7], ys[7], zs[7]))));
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

        [Recipe("A preview while dragging", "While the selection rectangle is dragged, the points it would select already look selected (and, dragged from right to left, the points it would deselect already look deselected): Scatter2D and the 3D scatter show the preview (ISelectionPreview), and nothing is selected until the button is released. Here the button is still down.")]
        public static void SelectionPreview(Figure figure)
        {
            Axes2D axes = figure.AddAxes2D();
            Scatter2D points = axes.Plot.Add.Scatter2D(SampleData.RandomNormal(1, 300), SampleData.RandomNormal(2, 300));
            axes.Plot.Title("dragging: " + points.SelectedIndices.Count + " selected so far");

            var input = figure.Input;
            input.Process(new KeyDown(Key.Control));
            input.Process(new LeftMouseDown(new Pixel(250, 150)));
            input.Process(new MouseMove(new Pixel(330, 230)));
            input.Process(new MouseMove(new Pixel(430, 330)));   // still held: the preview shows
        }
    }
}
