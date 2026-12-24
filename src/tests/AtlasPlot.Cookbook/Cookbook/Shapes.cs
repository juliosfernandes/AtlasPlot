using System;
using AtlasPlot.Interactivity;
using AtlasPlot.Interactivity.UserActions;
using AtlasPlot.Shapes;
using Colors = ScottPlot.Colors;
using Coordinates = ScottPlot.Coordinates;
using Pixel = ScottPlot.Pixel;

namespace AtlasPlot.Cookbook.Pages
{
    [CookbookCategory(31, "shapes", "Shapes", "Lines, rectangles, ellipses, diamonds and text boxes that the user draws and edits with the mouse, as in PowerPoint: axes.Shapes holds them, selects them, draws the handles and raises Changing and Changed. The shapes pan and zoom with the axes; the handles are never exported.")]
    public static partial class ShapesPage
    {
        [Recipe("Shapes in an axes", "axes.Shapes adds shapes in data units: lines and arrows, rectangles (square or rounded), ellipses, diamonds and text boxes. A selected shape shows PowerPoint's handles: eight to resize, the round arrow to turn it, a yellow one for the corner radius.")]
        public static void ShapesInAxes(Figure figure)
        {
            Axes2D axes = figure.AddAxes2D();
            axes.Plot.Axes.SetLimits(0, 10, 0, 6);
            ShapeLayer shapes = axes.Shapes;
            shapes.AddRectangle(new Coordinates(2, 4.5), 2.4, 1.4).Text = "Rectangle";
            RectangleShape rounded = shapes.AddRoundedRectangle(new Coordinates(5.5, 4.5), 2.6, 1.4);
            rounded.Text = "Rounded";
            shapes.AddEllipse(new Coordinates(8.5, 4.5), 2, 1.4).Text = "Ellipse";
            shapes.AddDiamond(new Coordinates(2, 1.6), 3.2, 1.9).Text = "Diamond";
            shapes.AddArrow(new Coordinates(3.8, 1.6), new Coordinates(5.6, 1.6));
            shapes.AddTextBox(new Coordinates(7.8, 1.6), 3, 1.2, "A text box: no fill, no outline, the text wraps at its width.");
            shapes.Select(rounded);
        }

        [Recipe("A toolbar of shapes", "ShapeToolbar.AddTo(axes) puts PowerPoint's shapes gallery in a corner of the axes: a click on a button starts drawing that shape, a double click keeps the tool for several shapes, and undo, redo and delete follow. Here the star was chosen and drawn.")]
        public static void Toolbar(Figure figure)
        {
            Axes2D axes = figure.AddAxes2D();
            axes.Plot.Axes.SetLimits(0, 10, 0, 6);
            AtlasPlot.Controls.ShapeToolbar toolbar = AtlasPlot.Controls.ShapeToolbar.AddTo(axes);
            UserInputProcessor input = figure.Input;
            Simulate.Move(input, new Pixel(1, 1));   // lays the figure out

            ScottPlot.PixelRect star = toolbar.ButtonRect(ShapeTool.Star);
            Simulate.Click(input, new Pixel(star.HorizontalCenter, star.VerticalCenter));
            Simulate.Drag(input, axes.GetPixel(4, 5), axes.GetPixel(7, 2));
            ScottPlot.PixelRect hexagon = toolbar.ButtonRect(ShapeTool.Hexagon);
            Simulate.Move(input, new Pixel(hexagon.HorizontalCenter, hexagon.VerticalCenter));   // the next one, under the mouse
        }

        [Recipe("Draw with a tool", "shapes.Tool says what the next left drag draws; Shift keeps a square (or a line at steps of 15°) and Ctrl draws from the center. The new shape is selected and the tool goes back to Select (KeepTool keeps it). A click draws the default size.")]
        public static void DrawWithTool(Figure figure)
        {
            Axes2D axes = figure.AddAxes2D();
            axes.Plot.Axes.SetLimits(0, 10, 0, 6);
            ShapeLayer shapes = axes.Shapes;
            UserInputProcessor input = figure.Input;
            Simulate.Move(input, new Pixel(1, 1));   // lays the figure out

            shapes.Tool = ShapeTool.Ellipse;
            Simulate.Drag(input, axes.GetPixel(1, 5), axes.GetPixel(4, 3.5));
            shapes.Tool = ShapeTool.Rectangle;
            Simulate.Drag(input, axes.GetPixel(5, 5), axes.GetPixel(6.5, 4), Key.Shift);   // a square
            shapes.Tool = ShapeTool.Arrow;
            Simulate.Drag(input, axes.GetPixel(1.5, 1.5), axes.GetPixel(8, 1.9), Key.Shift);   // level: steps of 15°
        }

        [Recipe("Move, resize and turn", "Drag a shape to move it (Shift: straight, Ctrl: a copy), a white handle to resize it (Shift: same proportions, Ctrl: around the center) and the round arrow to turn it (Shift: steps of 15°). The arrow keys nudge the selection.")]
        public static void MoveResizeTurn(Figure figure)
        {
            Axes2D axes = figure.AddAxes2D();
            axes.Plot.Axes.SetLimits(0, 10, 0, 6);
            ShapeLayer shapes = axes.Shapes;
            RectangleShape box = shapes.AddRectangle(new Coordinates(3, 3), 3, 2);
            box.Text = "Drag me";
            UserInputProcessor input = figure.Input;
            Simulate.Move(input, new Pixel(1, 1));

            Simulate.Drag(input, axes.GetPixel(3, 3), axes.GetPixel(5, 3.2));       // move
            Simulate.Drag(input, axes.GetPixel(6.5, 2.2), axes.GetPixel(7.5, 1.4)); // the bottom right handle
            Pixel top = axes.GetPixel(box.Center.X, box.Center.Y + box.Height / 2);
            Simulate.Drag(input, new Pixel(top.X, top.Y - 20), axes.GetPixel(8.5, 5.5), Key.Shift);   // turn
        }

        [Recipe("The yellow handle", "Some shapes change their geometry with a yellow handle: the rounded rectangle's sets the radius of its corners (Adjustments[0], CornerRadius).")]
        public static void YellowHandle(Figure figure)
        {
            Axes2D axes = figure.AddAxes2D();
            axes.Plot.Axes.SetLimits(0, 10, 0, 6);
            ShapeLayer shapes = axes.Shapes;
            RectangleShape card = shapes.AddRoundedRectangle(new Coordinates(5, 3), 5, 3, cornerRadius: 0.1);
            card.Text = "Corner radius";
            shapes.Select(card);
            UserInputProcessor input = figure.Input;
            Simulate.Move(input, new Pixel(1, 1));

            Pixel topLeft = axes.GetPixel(2.5, 4.5), bottomRight = axes.GetPixel(7.5, 1.5);
            float side = Math.Min(bottomRight.X - topLeft.X, bottomRight.Y - topLeft.Y);
            var handle = new Pixel(topLeft.X + 0.1f * side, topLeft.Y);   // the radius is a fraction of the shorter side
            Simulate.Drag(input, handle, new Pixel(handle.X + 50, handle.Y));
        }

        [Recipe("Changing and Changed", "Changing comes at every step of a gesture with the proposed state, which the application may change (here the shape snaps to whole units); Changed comes once at the end, with the state before and after, to save or to react.")]
        public static void ChangingAndChanged(Figure figure)
        {
            Axes2D axes = figure.AddAxes2D();
            axes.Plot.Axes.SetLimits(0, 10, 0, 6);
            ShapeLayer shapes = axes.Shapes;
            EllipseShape dot = shapes.AddEllipse(new Coordinates(3, 3), 2, 2);
            shapes.Changing += (sender, e) =>
            {
                if (e.Kind == ShapeChange.Move) e.Proposed.Center = new Coordinates(Math.Round(e.Proposed.Center.X), Math.Round(e.Proposed.Center.Y));
            };
            shapes.Changed += (sender, e) =>
                axes.Plot.Title(string.Format("{0}: ({1}, {2}) to ({3}, {4})", e.Kind, e.Before.Center.X, e.Before.Center.Y, e.After.Center.X, e.After.Center.Y));
            UserInputProcessor input = figure.Input;
            Simulate.Move(input, new Pixel(1, 1));

            Simulate.Drag(input, axes.GetPixel(3, 3), axes.GetPixel(6.3, 3.6));
        }

        [Recipe("Undo and redo", "Every gesture is one step of undo: Ctrl+Z and Ctrl+Y, or Undo() and Redo(). Changes made by code go into the history inside shapes.Edit(...). Here a shape was moved twice and the last move undone.")]
        public static void UndoRedo(Figure figure)
        {
            Axes2D axes = figure.AddAxes2D();
            axes.Plot.Axes.SetLimits(0, 10, 0, 6);
            ShapeLayer shapes = axes.Shapes;
            DiamondShape diamond = shapes.AddDiamond(new Coordinates(2, 3), 2, 2);
            UserInputProcessor input = figure.Input;
            Simulate.Move(input, new Pixel(1, 1));

            Simulate.Drag(input, axes.GetPixel(2, 3), axes.GetPixel(5, 3));
            Simulate.Drag(input, axes.GetPixel(5, 3), axes.GetPixel(8, 3));
            shapes.Undo();
            shapes.Edit(() => diamond.Text = "Back at 5");
            axes.Plot.Title(string.Format("can undo: {0}, can redo: {1}", shapes.CanUndo, shapes.CanRedo));
        }

        [Recipe("Type in a shape", "A double click on a shape, or typing with one shape selected, types its text: Enter breaks the line, Esc stops. A text box drawn with its tool starts typing at once, and its height follows the text.")]
        public static void TypeInShape(Figure figure)
        {
            Axes2D axes = figure.AddAxes2D();
            axes.Plot.Axes.SetLimits(0, 10, 0, 6);
            ShapeLayer shapes = axes.Shapes;
            shapes.AddRoundedRectangle(new Coordinates(3, 3), 4, 2.4);
            UserInputProcessor input = figure.Input;
            Simulate.Move(input, new Pixel(1, 1));

            Simulate.Click(input, axes.GetPixel(3, 3));
            Simulate.Click(input, axes.GetPixel(3, 3));   // a double click
            input.Process(new TextInput("Typed"));
            input.Process(new KeyDown(Key.Enter));
            input.Process(new TextInput("in place"));

            shapes.Tool = ShapeTool.TextBox;
            Simulate.Click(input, axes.GetPixel(6, 4.5));
            input.Process(new TextInput("A text box grows as its text gets longer than one line."));
        }

        [Recipe("Select with a rectangle", "Shift + left drag on an empty part of the axes draws a lasso that selects the shapes entirely inside it (a plain left drag stays the zoom rectangle; LassoOnEmptyDrag = true makes it the lasso, as in PowerPoint). Shift or Ctrl + click adds a shape to the selection or takes it out. Ctrl+A selects all, Delete deletes, Ctrl+D duplicates.")]
        public static void SelectWithRectangle(Figure figure)
        {
            Axes2D axes = figure.AddAxes2D();
            axes.Plot.Axes.SetLimits(0, 10, 0, 6);
            ShapeLayer shapes = axes.Shapes;
            for (int i = 0; i < 4; i++) shapes.AddEllipse(new Coordinates(1.5 + 2.3 * i, 3), 1.4, 1.4).Text = (i + 1).ToString();
            UserInputProcessor input = figure.Input;
            Simulate.Move(input, new Pixel(1, 1));

            Simulate.Drag(input, axes.GetPixel(0.3, 5), axes.GetPixel(5.5, 1), Key.Shift);
            Simulate.Click(input, axes.GetPixel(8.4, 3), Key.Shift);
        }

        [Recipe("View mode, JSON and locked shapes", "Mode = View draws the shapes without editing them: the axes pan and zoom as usual. ToJson and LoadJson save and load the shapes (geometry, style and text); a locked shape can be selected but not changed. Here the shapes were saved, cleared and loaded back, in view mode.")]
        public static void ViewModeAndJson(Figure figure)
        {
            Axes2D axes = figure.AddAxes2D();
            axes.Plot.Axes.SetLimits(0, 10, 0, 6);
            ShapeLayer shapes = axes.Shapes;
            RectangleShape note = shapes.AddRoundedRectangle(new Coordinates(3, 3), 4, 2);
            note.Text = "Saved and loaded";
            note.FillStyle.Color = Colors.Orange;
            note.LineStyle.Color = Colors.DarkOrange;
            note.Rotation = -8;
            LineShape arrow = shapes.AddArrow(new Coordinates(5.2, 3), new Coordinates(8, 4.5));
            arrow.LineStyle.Width = 3;
            arrow.IsLocked = true;

            string json = shapes.ToJson();
            shapes.Clear();
            shapes.LoadJson(json);
            shapes.Mode = ShapeLayerMode.View;
        }

        [Recipe("Draw a curve", "The Curve tool draws a smooth path through the points clicked, as PowerPoint's: a double click or Enter ends it open, a click on the first point closes it, Backspace takes back the last point and Esc cancels.")]
        public static void DrawCurve(Figure figure)
        {
            Axes2D axes = figure.AddAxes2D();
            axes.Plot.Axes.SetLimits(0, 10, 0, 6);
            ShapeLayer shapes = axes.Shapes;
            UserInputProcessor input = figure.Input;
            Simulate.Move(input, new Pixel(1, 1));

            shapes.Tool = ShapeTool.Curve;
            foreach (Coordinates c in new[] { new Coordinates(1, 1), new Coordinates(3, 5), new Coordinates(5, 2), new Coordinates(7, 5) })
                Simulate.Click(input, axes.GetPixel(c.X, c.Y));
            Simulate.Click(input, axes.GetPixel(9, 1.5));
            Simulate.Click(input, axes.GetPixel(9, 1.5));   // a double click ends the curve
        }

        [Recipe("Draw a freeform", "The Freeform tool draws straight segments between clicks and by hand while the button is held; here three clicks, a stroke by hand, and a click on the first point to close it.")]
        public static void DrawFreeform(Figure figure)
        {
            Axes2D axes = figure.AddAxes2D();
            axes.Plot.Axes.SetLimits(0, 10, 0, 6);
            ShapeLayer shapes = axes.Shapes;
            UserInputProcessor input = figure.Input;
            Simulate.Move(input, new Pixel(1, 1));

            shapes.Tool = ShapeTool.Freeform;
            Simulate.Click(input, axes.GetPixel(2, 1));
            Simulate.Click(input, axes.GetPixel(2, 4.5));
            input.Process(new LeftMouseDown(axes.GetPixel(4, 5)));
            for (int i = 1; i <= 30; i++)   // by hand: a wave
                input.Process(new MouseMove(axes.GetPixel(4 + 4.0 * i / 30, 5 - 0.6 * Math.Sin(i / 30.0 * 2 * Math.PI))));
            input.Process(new LeftMouseUp(axes.GetPixel(8, 5)));
            Simulate.Click(input, axes.GetPixel(8, 1));
            Simulate.Click(input, axes.GetPixel(2, 1));   // on the first point: closed
        }

        [Recipe("Elbow connectors", "An elbow connector goes across, up or down and across; its yellow handle moves the middle segment. Draw it with ShapeTool.Elbow or add it with AddElbow.")]
        public static void ElbowConnectors(Figure figure)
        {
            Axes2D axes = figure.AddAxes2D();
            axes.Plot.Axes.SetLimits(0, 10, 0, 6);
            ShapeLayer shapes = axes.Shapes;
            shapes.AddRectangle(new Coordinates(2, 4.5), 2.4, 1.2).Text = "Start";
            shapes.AddEllipse(new Coordinates(8, 1.5), 2.4, 1.4).Text = "End";
            ElbowLineShape link = shapes.AddElbow(new Coordinates(3.2, 4.5), new Coordinates(6.8, 1.5));
            link.Bend = 0.3;
            shapes.Select(link);
        }

        [Recipe("Edit points", "EditPoints (or Edit Points in the context menu, or a double click on an open path) shows the nodes of a shape, which becomes a path: drag a node; drag a segment to add a node there and move it; Ctrl + click a node deletes it. The selected node shows its tangents.")]
        public static void EditPointsRecipe(Figure figure)
        {
            Axes2D axes = figure.AddAxes2D();
            axes.Plot.Axes.SetLimits(0, 10, 0, 6);
            ShapeLayer shapes = axes.Shapes;
            RectangleShape box = shapes.AddRectangle(new Coordinates(5, 3), 5, 3);
            UserInputProcessor input = figure.Input;
            Simulate.Move(input, new Pixel(1, 1));

            shapes.EditPoints(box);
            Simulate.Drag(input, axes.GetPixel(7.5, 4.5), axes.GetPixel(8.8, 5.6));   // the top right node
            Simulate.Drag(input, axes.GetPixel(5, 1.5), axes.GetPixel(5, 0.6));       // the bottom segment: a new node
        }

        [Recipe("The points' context menu", "In the Edit Points mode a right click on a node offers Smooth, Straight and Corner points and Delete Point; on a segment, Add Point, Straight or Curved Segment and Open Path. Here the ellipse became a path, its right node was dragged, and a right click on it opened the menu.")]
        public static void PointsContextMenu(Figure figure)
        {
            Axes2D axes = figure.AddAxes2D();
            axes.Plot.Axes.SetLimits(0, 10, 0, 6);
            ShapeLayer shapes = axes.Shapes;
            EllipseShape ellipse = shapes.AddEllipse(new Coordinates(4, 3), 4, 3);
            UserInputProcessor input = figure.Input;
            Simulate.Move(input, new Pixel(1, 1));

            PathShape path = shapes.EditPoints(ellipse);
            Simulate.Drag(input, axes.GetPixel(6, 3), axes.GetPixel(7.5, 3.4));   // the right node
            Simulate.RightClick(input, axes.GetPixel(7.5, 3.4));
        }

        [Recipe("The shape gallery", "Besides rectangles, ellipses and diamonds: triangles (isosceles and right), parallelogram, trapezoid, pentagon, hexagon, octagon, star, arc, pie, block arrow and callout, each with its tool. The yellow handles change their geometry: here every shape is selected to show them.")]
        public static void Gallery(Figure figure)
        {
            Axes2D axes = figure.AddAxes2D();
            axes.Plot.Axes.SetLimits(0, 12, 0, 8);
            ShapeLayer shapes = axes.Shapes;
            Func<double, double, Coordinates> at = (column, row) => new Coordinates(1.5 + 3 * column, 6.8 - 2.4 * row);
            shapes.Add(new TriangleShape(at(0, 0), 2, 1.6));
            shapes.Add(new TriangleShape(at(1, 0), 2, 1.6) { IsRight = true });
            shapes.Add(new ParallelogramShape(at(2, 0), 2.4, 1.4));
            shapes.Add(new TrapezoidShape(at(3, 0), 2.4, 1.4));
            shapes.Add(new RegularPolygonShape(at(0, 1), 2, 1.6, 5));
            shapes.Add(new RegularPolygonShape(at(1, 1), 2.2, 1.6, 6));
            shapes.Add(new RegularPolygonShape(at(2, 1), 2, 1.8, 8));
            shapes.Add(new StarShape(at(3, 1), 2, 1.9));
            shapes.Add(new ArcShape(at(0, 2), 2, 1.8));
            shapes.Add(new PieShape(at(1, 2), 2, 1.8));
            shapes.Add(new BlockArrowShape(at(2, 2), 2.4, 1.4));
            shapes.Add(new CalloutShape(at(3, 2) + new Coordinates(0, 0.3), 2.4, 1.2) { Text = "Hello" });
            shapes.SelectAll();
        }

        [Recipe("Scribble", "The Scribble tool draws by hand while the button is held, as a path simplified to the fewest points that keep the stroke; a scribble that ends where it began is closed.")]
        public static void Scribble(Figure figure)
        {
            Axes2D axes = figure.AddAxes2D();
            axes.Plot.Axes.SetLimits(0, 10, 0, 6);
            ShapeLayer shapes = axes.Shapes;
            UserInputProcessor input = figure.Input;
            Simulate.Move(input, new Pixel(1, 1));

            shapes.Tool = ShapeTool.Scribble;
            input.Process(new LeftMouseDown(axes.GetPixel(1, 3)));
            for (int i = 1; i <= 80; i++)   // a spiral drawn by hand
            {
                double t = i / 80.0 * 4 * Math.PI, r = 0.3 + 0.18 * t;
                input.Process(new MouseMove(axes.GetPixel(5 + r * Math.Cos(t) - 4 * (1 - i / 80.0), 3 + r * Math.Sin(t))));
            }
            input.Process(new LeftMouseUp(axes.GetPixel(7, 3)));
        }

        [Recipe("Pictures", "ImageShape shows an image (an SKImage, or ImageShape.FromFile) stretched to its box; its corner handles keep its proportions (Shift does not), as pictures in PowerPoint. It turns, flips and saves to JSON (as a PNG) like any shape.")]
        public static void Pictures(Figure figure)
        {
            Axes2D axes = figure.AddAxes2D();
            axes.Plot.Axes.SetLimits(0, 10, 0, 6);
            SkiaSharp.SKImage image;
            using (SkiaSharp.SKSurface surface = SkiaSharp.SKSurface.Create(new SkiaSharp.SKImageInfo(160, 100)))
            {
                using (var paint = new SkiaSharp.SKPaint())
                {
                    paint.Shader = SkiaSharp.SKShader.CreateLinearGradient(new SkiaSharp.SKPoint(0, 0), new SkiaSharp.SKPoint(160, 100),
                        new[] { new SkiaSharp.SKColor(255, 180, 60), new SkiaSharp.SKColor(200, 40, 120) }, SkiaSharp.SKShaderTileMode.Clamp);
                    surface.Canvas.DrawRect(0, 0, 160, 100, paint);
                }
                using (var sun = new SkiaSharp.SKPaint { Color = SkiaSharp.SKColors.White, IsAntialias = true })
                    surface.Canvas.DrawCircle(110, 40, 18, sun);
                image = surface.Snapshot();
            }
            ImageShape picture = axes.Shapes.Add(new ImageShape(new Coordinates(5, 3), 4, 2.5, image) { Rotation = -6 });
            axes.Shapes.Select(picture);
        }
    }
}
