using System;
using System.Linq;
using AtlasPlot.Interactivity.UserActions;
using AtlasPlot.Controls;
using Color = ScottPlot.Color;
using Pixel = ScottPlot.Pixel;

namespace AtlasPlot.Cookbook.Pages
{
    public static partial class Controls
    {
        [Recipe("A view cube", "ViewCube.AddTo(axes) puts the navigation cube of CAD programs in the top right corner of a 3D axes. It turns with the view; a click on a face looks straight at it, on an edge or a corner between its faces, and the house goes back to the default view, with the axes centered and fitted again (GoHome does it from code). The camera turns there smoothly (AnimationSeconds). The mouse is on the top front right corner.", Page = "plot-controls")]
        public static void ViewCubeRecipe(Figure figure)
        {
            Axes3D axes = figure.AddAxes3D();
            axes.Plot.Add.Function((x, y) => Math.Sin(x) * Math.Cos(y), -3, 3, -3, 3);
            ViewCube cube = ViewCube.AddTo(axes);
            var input = figure.Input;
            Simulate.Move(input, new Pixel(1, 1));   // lays the figure out
            ScottPlot.PixelRect r = cube.LastRect;
            Simulate.Move(input, new Pixel(r.Left + r.Width * 0.6f, r.Top + r.Height * 0.36f));
        }

        [Recipe("A navigation pad", "NavigationPad.AddTo(axes) puts on-screen navigation in a corner of an axes, for a touch screen: the joystick turns a 3D view (pans a 2D one) while it is held, faster the farther it is pushed; the arrows pan; + and − zoom while pressed; the house resets the view. It works with any axes through IRotatable, IPannable, IZoomable and IAutoScalable.", Page = "plot-controls")]
        public static void NavigationPadRecipe(Figure figure)
        {
            Axes3D space = figure.AddAxes3D(new FigureRect(0, 0, 0.55, 1));
            space.Plot.Add.Function((x, y) => Math.Exp(-(x * x + y * y) / 4) * Math.Cos(x * 2), -4, 4, -4, 4);
            NavigationPad.AddTo(space);
            Axes2D plane = figure.AddAxes2D(new FigureRect(0.57, 0, 0.43, 1));
            plane.Plot.Add.Signal(SampleData.Sin(200, amplitude: 3));
            NavigationPad.AddTo(plane);
        }

        [Recipe("An overview navigator", "OverviewNavigator.AddTo(main, overview) draws a window over a small overview plot of the whole data that shows and sets the X range of the main plot, as the range selectors of signal and financial charts do: drag the window, drag its edges, or click beside it. Panning or zooming the main plot moves the window.", Page = "plot-controls")]
        public static void OverviewNavigatorRecipe(Figure figure)
        {
            var random = new Random(4);
            double[] ys = new double[5000];
            double y = 0;
            for (int i = 0; i < ys.Length; i++) { y += random.NextDouble() - 0.5; ys[i] = y + 3 * Math.Sin(i / 300.0); }
            Axes2D main = figure.AddAxes2D(new FigureRect(0, 0, 1, 0.74));
            main.Plot.Add.Signal(ys);
            Axes2D overview = figure.AddAxes2D(new FigureRect(0, 0.76, 1, 0.24));
            overview.Plot.Add.Signal(ys);
            overview.Plot.Axes.Margins(0, 0.1);
            main.Plot.Axes.SetLimitsX(1800, 2600);
            OverviewNavigator.AddTo(main, overview);
        }

        [Recipe("A status bar", "StatusBar.AddTo(figure) puts a bar along the bottom of the figure: at the left what is under the mouse (the coordinates in a 2D axes, the point hit in a 3D axes; PointerText to say it your way), at the right the texts of Items, which the application keeps up to date. The mouse is over the plot.", Page = "menus")]
        public static void StatusBarRecipe(Figure figure)
        {
            Axes2D axes = figure.AddAxes2D(AnchorPlacement.Fill(0));
            ((AnchorPlacement)axes.Placement).MarginBottom = 30;
            axes.Plot.Add.Signal(SampleData.Sin(200, amplitude: 3));
            StatusBar status = StatusBar.AddTo(figure);
            status.Items.Add("Tool: Pan");
            status.Items.Add("200 points");
            status.Items.Add("Zoom 100%");
            Simulate.Move(figure.Input, new Pixel(1, 1));
            Simulate.Move(figure.Input, new Pixel(260, 180));
        }

        [Recipe("Color range and colormaps", "ColorRangeBar is an interactive colorbar: drag its handles to set the range the colors spread over (the colors hold beyond it), drag between them to move it, double click to reset; RangeChanged tells when, here to set the heatmap's ManualRange. ColormapPicker is a combo box of colormaps shown with their gradients.", Page = "plot-controls")]
        public static void ColorRange(Figure figure)
        {
            var data = new double[60, 80];
            for (int r = 0; r < 60; r++)
                for (int c = 0; c < 80; c++)
                    data[r, c] = Math.Sin(c / 9.0) * Math.Cos(r / 7.0) * 10 + r * 0.1;
            Axes2D axes = figure.AddAxes2D(AnchorPlacement.Fill(0));
            ((AnchorPlacement)axes.Placement).MarginRight = 110;
            ((AnchorPlacement)axes.Placement).MarginTop = 46;
            var heatmap = axes.Plot.Add.Heatmap(data);
            axes.Plot.Axes.Margins(0, 0);

            var picker = new ColormapPicker();
            figure.Add(picker, AnchorPlacement.TopLeft(margin: 6));
            heatmap.Colormap = picker.Colormap;
            var bar = new ColorRangeBar(picker.Colormap, -10, 16) { Label = "value" };
            figure.Add(bar, new AnchorPlacement(AnchorEdges.Top | AnchorEdges.Right | AnchorEdges.Bottom, 96) { MarginTop = 46, MarginRight = 6, MarginBottom = 10 });
            picker.SelectionChanged += (sender, e) => { heatmap.Colormap = picker.Colormap; bar.Colormap = picker.Colormap; };
            bar.RangeChanged += (sender, e) => heatmap.ManualRange = new ScottPlot.Range(bar.LowerValue, bar.UpperValue);
            bar.SetRange(-4, 9);
        }

        [Recipe("A legend view", "LegendView is a legend as a list control for a 2D or 3D axes: a row for each plottable with a legend text, its color, and a check box that shows and hides it; it follows the axes as plottables come and go. PlottableHovered tells which one the mouse is on: here it is drawn thicker. The second series was unchecked; the mouse is on the third. A ListBox of your own does the same with the IsChecked and the Swatch of its items, ItemChecked and ItemHovered.", Page = "plot-controls")]
        public static void LegendViewRecipe(Figure figure)
        {
            Axes2D axes = figure.AddAxes2D();
            for (int k = 0; k < 4; k++)
            {
                var signal = axes.Plot.Add.Signal(SampleData.Sin(200, amplitude: 1 + k * 0.6, phase: k * 0.7));
                signal.LegendText = "Sensor " + (k + 1);
                signal.LineWidth = 1.5f;
            }
            var legend = new LegendView(axes);
            legend.PlottableHovered += (sender, e) =>
            {
                foreach (var s in axes.Plot.GetPlottables().OfType<ScottPlot.Plottables.Signal>()) s.LineWidth = s == e.Plottable ? 4 : 1.5f;
            };
            figure.Add(legend, new AnchorPlacement(AnchorEdges.Top | AnchorEdges.Right) { Parent = axes }.WithMargin(10));

            var input = figure.Input;
            Simulate.Move(input, new Pixel(1, 1));
            ScottPlot.PixelRect second = legend.ItemRect(legend.Items[1]);
            Simulate.Click(input, new Pixel(second.Left + 16, (second.Top + second.Bottom) / 2));
            Simulate.Move(input, new Pixel(second.Left + 80, (second.Top + second.Bottom) / 2 + 28));
        }
    }
}
