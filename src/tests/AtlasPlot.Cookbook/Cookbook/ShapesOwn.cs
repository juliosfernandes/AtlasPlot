using System;
using AtlasPlot.Controls;
using AtlasPlot.Interactivity;
using AtlasPlot.Shapes;
using SkiaSharp;
using Color = ScottPlot.Color;
using Coordinates = ScottPlot.Coordinates;
using Pixel = ScottPlot.Pixel;

namespace AtlasPlot.Cookbook.Pages
{
    public static partial class ShapesPage
    {
        [Recipe("A shape of your own", "Derive from Shape2D (or LineShape, PathShape) to make a kind of shape that is drawn, selected, moved, resized, turned, copied, undone and saved as the others: AddOutline is its geometry, DrawDetails what it has besides, GetHandles its handles, OnHandleDragged, OnPressed, OnDoubleClick and OnKey its gestures, WriteData and ReadData what it keeps. DialShape and MeasureShape are the cookbook's, their code in Interaction, Shapes of your own. ShapeRegistry.Register makes JSON read them. Here the needle of the left dial was dragged by its diamond handle, and the shapes were saved and loaded back.")]
        public static void OwnShape(Figure figure)
        {
            Axes2D axes = figure.AddAxes2D();
            axes.Plot.Axes.SetLimits(0, 10, 0, 6);
            ShapeLayer shapes = axes.Shapes;
            ShapeRegistry.Register<DialShape>();      // once, when the application starts
            ShapeRegistry.Register<MeasureShape>();

            shapes.Add(new DialShape(new Coordinates(2.5, 3.6), 3.4, 3.4, 20) { Text = "Flow" });
            shapes.Add(new DialShape(new Coordinates(7.5, 3.6), 3.4, 3.4, 45) { Text = "Level", NeedleColor = new Color(37, 99, 235) });
            shapes.Add(new MeasureShape { Start = new Coordinates(2.5, 1.2), End = new Coordinates(7.5, 1.2), Unit = "m" });

            string json = shapes.ToJson();
            shapes.Clear();
            shapes.LoadJson(json);

            var dial = (DialShape)shapes.Shapes[0];
            shapes.Select(dial);
            UserInputProcessor input = figure.Input;
            Simulate.Move(input, new Pixel(1, 1));   // lays the figure out
            // the handle is at 62% of the radius, 135° + 2.7° for each unit of the value, clockwise
            Func<double, Pixel> needle = value =>
            {
                double a = (135 + 2.7 * value) * Math.PI / 180;
                return axes.GetPixel(2.5 + 0.62 * 1.7 * Math.Cos(a), 3.6 - 0.62 * 1.7 * Math.Sin(a));
            };
            Simulate.Drag(input, needle(20), needle(70));
        }

        [Recipe("A shape from an outline", "A kind of shape that is only an outline needs no class: ShapeRegistry.RegisterOutline takes the code that adds it to a path, in a box centered on (0, 0), with yellow handles if it has any, and RegisterSvgPath takes the data of an SVG path. Create makes one. They have a fill, a line and text, and are edited, undone and saved as the others. Here a cross, the width of its arms set by its yellow handle, and a heart.")]
        public static void OutlineShapes(Figure figure)
        {
            ShapeRegistry.RegisterOutline("Cross", (path, hw, hh, a) =>
            {
                float x = (float)(hw * a[0]), y = (float)(hh * a[0]);
                path.AddPoly(new[]
                {
                    new SKPoint(-x, -hh), new SKPoint(x, -hh), new SKPoint(x, -y), new SKPoint(hw, -y), new SKPoint(hw, y), new SKPoint(x, y),
                    new SKPoint(x, hh), new SKPoint(-x, hh), new SKPoint(-x, y), new SKPoint(-hw, y), new SKPoint(-hw, -y), new SKPoint(-x, -y),
                });
            },
            adjustments: new[] { 0.35 },
            handles: (hw, hh, a) => new[] { new Pixel((float)(-hw * a[0]), -hh) },
            adjust: (index, mouse, hw, hh, a) => a[0] = Math.Max(0.1, -mouse.X / hw));
            ShapeRegistry.RegisterSvgPath("Heart", "M12 21C5 15 2 11.5 2 7.8 2 5 4.2 3 6.8 3 9 3 11 4.2 12 6.2 13 4.2 15 3 17.2 3 19.8 3 22 5 22 7.8 22 11.5 19 15 12 21Z");

            Axes2D axes = figure.AddAxes2D();
            axes.Plot.Axes.SetLimits(0, 10, 0, 6);
            Shape2D cross = axes.Shapes.Add(ShapeRegistry.Create("Cross"));
            cross.Center = new Coordinates(2.8, 3);
            cross.Width = cross.Height = 3;
            cross.Text = "Cross";
            Shape2D heart = axes.Shapes.Add(ShapeRegistry.Create("Heart"));
            heart.Center = new Coordinates(7.2, 3);
            heart.Width = 3.6;
            heart.Height = 3.2;
            heart.Rotation = 10;
            heart.Text = "Heart";
            heart.FillStyle.Color = new Color(225, 29, 72);
            heart.LineStyle.Color = new Color(159, 18, 57);
            axes.Shapes.Select(cross);
        }

        [Recipe("A tool of your own", "A ShapeToolDefinition draws a shape of your own as the library's tools draw theirs: set it as shapes.CustomTool, or give it a button with toolbar.AddTool. ShapeRegistry.RegisterTool puts it in every toolbar made afterwards. Its Gesture says how the mouse draws: Box (a drag), Points (a click for each point, MaxPoints ending it) or Freehand. Here the toolbar has a dial, drawn with a drag, and a measure, drawn with two clicks.")]
        public static void OwnTool(Figure figure)
        {
            Axes2D axes = figure.AddAxes2D();
            axes.Plot.Axes.SetLimits(0, 10, 0, 6);
            var dial = new ShapeToolDefinition("Dial", () => new DialShape { Value = 60 });
            var measure = new ShapeToolDefinition("Measure", () => new MeasureShape { Unit = "m" }) { Gesture = ShapeToolGesture.Points, MaxPoints = 2 };
            var toolbar = ShapeToolbar.AddTo(axes, 2, ShapeTool.Select, ShapeTool.Arrow, ShapeTool.Rectangle, ShapeTool.Ellipse);
            toolbar.AddTool(dial);
            toolbar.AddTool(measure);

            UserInputProcessor input = figure.Input;
            Simulate.Move(input, new Pixel(1, 1));   // lays the figure out
            Simulate.Click(input, toolbar.ButtonRect(dial).Center);
            Simulate.Drag(input, axes.GetPixel(4, 5.4), axes.GetPixel(7, 2.6));
            Simulate.Click(input, toolbar.ButtonRect(measure).Center);
            Simulate.Click(input, axes.GetPixel(3, 1));
            Simulate.Click(input, axes.GetPixel(8, 2));
        }
    }
}
