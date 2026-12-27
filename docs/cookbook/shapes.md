[Home](../README.md) · [Getting started](../getting-started.md) · **[Cookbook](README.md)** · [Figures](../figures.md) · [Axes](../axes.md) · [Layout](../layout.md) · [Plottables](../plottables.md) · [Interaction](../interaction.md) · [Controls](../controls.md) · [Designer](../designer.md) · [Designer code](../writing-designer-code.md) · [Colors & themes](../colors-and-themes.md) · [Rendering & export](../rendering.md) · [Architecture](../architecture.md)

# Shapes

Lines, rectangles, ellipses, diamonds and text boxes that the user draws and edits with the mouse, as in PowerPoint: axes.Shapes holds them, selects them, draws the handles and raises Changing and Changed. The shapes pan and zoom with the axes; the handles are never exported.

Recipes on this page:

- [Shapes in an axes](#shapes-shapes-in-axes)
- [A toolbar of shapes](#shapes-toolbar)
- [Draw with a tool](#shapes-draw-with-tool)
- [Move, resize and turn](#shapes-move-resize-turn)
- [The yellow handle](#shapes-yellow-handle)
- [Changing and Changed](#shapes-changing-and-changed)
- [Undo and redo](#shapes-undo-redo)
- [Type in a shape](#shapes-type-in-shape)
- [Select with a rectangle](#shapes-select-with-rectangle)
- [View mode, JSON and locked shapes](#shapes-view-mode-and-json)
- [Draw a curve](#shapes-draw-curve)
- [Draw a freeform](#shapes-draw-freeform)
- [Elbow connectors](#shapes-elbow-connectors)
- [Edit points](#shapes-edit-points-recipe)
- [The points' context menu](#shapes-points-context-menu)
- [The shape gallery](#shapes-gallery)
- [Scribble](#shapes-scribble)
- [Pictures](#shapes-pictures)
- [A shape of your own](#shapes-own-shape)
- [A shape from an outline](#shapes-outline-shapes)
- [A tool of your own](#shapes-own-tool)

Every recipe starts from `var figure = new Figure();` and runs the code below. The figures on this page are rendered from exactly this code.

<a id="shapes-shapes-in-axes"></a>

## Shapes in an axes

axes.Shapes adds shapes in data units: lines and arrows, rectangles (square or rounded), ellipses, diamonds and text boxes. A selected shape shows PowerPoint's handles: eight to resize, the round arrow to turn it, a yellow one for the corner radius.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/shapes-shapes-in-axes.png" alt="Shapes in an axes">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/shapes-shapes-in-axes.png) · source: [`Shapes.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Shapes.cs) → `ShapesPage.ShapesInAxes`</sub>

```cs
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
```

<a id="shapes-toolbar"></a>

## A toolbar of shapes

ShapeToolbar.AddTo(axes) puts PowerPoint's shapes gallery in a corner of the axes: a click on a button starts drawing that shape, a double click keeps the tool for several shapes, and undo, redo and delete follow. Here the star was chosen and drawn.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/shapes-toolbar.png" alt="A toolbar of shapes">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/shapes-toolbar.png) · source: [`Shapes.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Shapes.cs) → `ShapesPage.Toolbar`</sub>

```cs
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
```

<a id="shapes-draw-with-tool"></a>

## Draw with a tool

shapes.Tool says what the next left drag draws; Shift keeps a square (or a line at steps of 15°) and Ctrl draws from the center. The new shape is selected and the tool goes back to Select (KeepTool keeps it). A click draws the default size.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/shapes-draw-with-tool.png" alt="Draw with a tool">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/shapes-draw-with-tool.png) · source: [`Shapes.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Shapes.cs) → `ShapesPage.DrawWithTool`</sub>

```cs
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
```

<a id="shapes-move-resize-turn"></a>

## Move, resize and turn

Drag a shape to move it (Shift: straight, Ctrl: a copy), a white handle to resize it (Shift: same proportions, Ctrl: around the center) and the round arrow to turn it (Shift: steps of 15°). The arrow keys nudge the selection.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/shapes-move-resize-turn.png" alt="Move, resize and turn">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/shapes-move-resize-turn.png) · source: [`Shapes.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Shapes.cs) → `ShapesPage.MoveResizeTurn`</sub>

```cs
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
```

<a id="shapes-yellow-handle"></a>

## The yellow handle

Some shapes change their geometry with a yellow handle: the rounded rectangle's sets the radius of its corners (Adjustments[0], CornerRadius).

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/shapes-yellow-handle.png" alt="The yellow handle">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/shapes-yellow-handle.png) · source: [`Shapes.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Shapes.cs) → `ShapesPage.YellowHandle`</sub>

```cs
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
```

<a id="shapes-changing-and-changed"></a>

## Changing and Changed

Changing comes at every step of a gesture with the proposed state, which the application may change (here the shape snaps to whole units); Changed comes once at the end, with the state before and after, to save or to react.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/shapes-changing-and-changed.png" alt="Changing and Changed">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/shapes-changing-and-changed.png) · source: [`Shapes.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Shapes.cs) → `ShapesPage.ChangingAndChanged`</sub>

```cs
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
```

<a id="shapes-undo-redo"></a>

## Undo and redo

Every gesture is one step of undo: Ctrl+Z and Ctrl+Y, or Undo() and Redo(). Changes made by code go into the history inside shapes.Edit(...). Here a shape was moved twice and the last move undone.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/shapes-undo-redo.png" alt="Undo and redo">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/shapes-undo-redo.png) · source: [`Shapes.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Shapes.cs) → `ShapesPage.UndoRedo`</sub>

```cs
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
```

<a id="shapes-type-in-shape"></a>

## Type in a shape

A double click on a shape, or typing with one shape selected, types its text: Enter breaks the line, Esc stops. A text box drawn with its tool starts typing at once, and its height follows the text.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/shapes-type-in-shape.png" alt="Type in a shape">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/shapes-type-in-shape.png) · source: [`Shapes.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Shapes.cs) → `ShapesPage.TypeInShape`</sub>

```cs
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
```

<a id="shapes-select-with-rectangle"></a>

## Select with a rectangle

Shift + left drag on an empty part of the axes draws a lasso that selects the shapes entirely inside it (a plain left drag stays the zoom rectangle; LassoOnEmptyDrag = true makes it the lasso, as in PowerPoint). Shift or Ctrl + click adds a shape to the selection or takes it out. Ctrl+A selects all, Delete deletes, Ctrl+D duplicates.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/shapes-select-with-rectangle.png" alt="Select with a rectangle">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/shapes-select-with-rectangle.png) · source: [`Shapes.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Shapes.cs) → `ShapesPage.SelectWithRectangle`</sub>

```cs
Axes2D axes = figure.AddAxes2D();
axes.Plot.Axes.SetLimits(0, 10, 0, 6);
ShapeLayer shapes = axes.Shapes;
for (int i = 0; i < 4; i++) shapes.AddEllipse(new Coordinates(1.5 + 2.3 * i, 3), 1.4, 1.4).Text = (i + 1).ToString();
UserInputProcessor input = figure.Input;
Simulate.Move(input, new Pixel(1, 1));

Simulate.Drag(input, axes.GetPixel(0.3, 5), axes.GetPixel(5.5, 1), Key.Shift);
Simulate.Click(input, axes.GetPixel(8.4, 3), Key.Shift);
```

<a id="shapes-view-mode-and-json"></a>

## View mode, JSON and locked shapes

Mode = View draws the shapes without editing them: the axes pan and zoom as usual. ToJson and LoadJson save and load the shapes (geometry, style and text); a locked shape can be selected but not changed. Here the shapes were saved, cleared and loaded back, in view mode.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/shapes-view-mode-and-json.png" alt="View mode, JSON and locked shapes">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/shapes-view-mode-and-json.png) · source: [`Shapes.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Shapes.cs) → `ShapesPage.ViewModeAndJson`</sub>

```cs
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
```

<a id="shapes-draw-curve"></a>

## Draw a curve

The Curve tool draws a smooth path through the points clicked, as PowerPoint's: a double click or Enter ends it open, a click on the first point closes it, Backspace takes back the last point and Esc cancels.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/shapes-draw-curve.png" alt="Draw a curve">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/shapes-draw-curve.png) · source: [`Shapes.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Shapes.cs) → `ShapesPage.DrawCurve`</sub>

```cs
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
```

<a id="shapes-draw-freeform"></a>

## Draw a freeform

The Freeform tool draws straight segments between clicks and by hand while the button is held; here three clicks, a stroke by hand, and a click on the first point to close it.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/shapes-draw-freeform.png" alt="Draw a freeform">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/shapes-draw-freeform.png) · source: [`Shapes.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Shapes.cs) → `ShapesPage.DrawFreeform`</sub>

```cs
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
```

<a id="shapes-elbow-connectors"></a>

## Elbow connectors

An elbow connector goes across, up or down and across; its yellow handle moves the middle segment. Draw it with ShapeTool.Elbow or add it with AddElbow.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/shapes-elbow-connectors.png" alt="Elbow connectors">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/shapes-elbow-connectors.png) · source: [`Shapes.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Shapes.cs) → `ShapesPage.ElbowConnectors`</sub>

```cs
Axes2D axes = figure.AddAxes2D();
axes.Plot.Axes.SetLimits(0, 10, 0, 6);
ShapeLayer shapes = axes.Shapes;
shapes.AddRectangle(new Coordinates(2, 4.5), 2.4, 1.2).Text = "Start";
shapes.AddEllipse(new Coordinates(8, 1.5), 2.4, 1.4).Text = "End";
ElbowLineShape link = shapes.AddElbow(new Coordinates(3.2, 4.5), new Coordinates(6.8, 1.5));
link.Bend = 0.3;
shapes.Select(link);
```

<a id="shapes-edit-points-recipe"></a>

## Edit points

EditPoints (or Edit Points in the context menu, or a double click on an open path) shows the nodes of a shape, which becomes a path: drag a node; drag a segment to add a node there and move it; Ctrl + click a node deletes it. The selected node shows its tangents.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/shapes-edit-points-recipe.png" alt="Edit points">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/shapes-edit-points-recipe.png) · source: [`Shapes.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Shapes.cs) → `ShapesPage.EditPointsRecipe`</sub>

```cs
Axes2D axes = figure.AddAxes2D();
axes.Plot.Axes.SetLimits(0, 10, 0, 6);
ShapeLayer shapes = axes.Shapes;
RectangleShape box = shapes.AddRectangle(new Coordinates(5, 3), 5, 3);
UserInputProcessor input = figure.Input;
Simulate.Move(input, new Pixel(1, 1));

shapes.EditPoints(box);
Simulate.Drag(input, axes.GetPixel(7.5, 4.5), axes.GetPixel(8.8, 5.6));   // the top right node
Simulate.Drag(input, axes.GetPixel(5, 1.5), axes.GetPixel(5, 0.6));       // the bottom segment: a new node
```

<a id="shapes-points-context-menu"></a>

## The points' context menu

In the Edit Points mode a right click on a node offers Smooth, Straight and Corner points and Delete Point; on a segment, Add Point, Straight or Curved Segment and Open Path. Here the ellipse became a path, its right node was dragged, and a right click on it opened the menu.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/shapes-points-context-menu.png" alt="The points' context menu">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/shapes-points-context-menu.png) · source: [`Shapes.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Shapes.cs) → `ShapesPage.PointsContextMenu`</sub>

```cs
Axes2D axes = figure.AddAxes2D();
axes.Plot.Axes.SetLimits(0, 10, 0, 6);
ShapeLayer shapes = axes.Shapes;
EllipseShape ellipse = shapes.AddEllipse(new Coordinates(4, 3), 4, 3);
UserInputProcessor input = figure.Input;
Simulate.Move(input, new Pixel(1, 1));

PathShape path = shapes.EditPoints(ellipse);
Simulate.Drag(input, axes.GetPixel(6, 3), axes.GetPixel(7.5, 3.4));   // the right node
Simulate.RightClick(input, axes.GetPixel(7.5, 3.4));
```

<a id="shapes-gallery"></a>

## The shape gallery

Besides rectangles, ellipses and diamonds: triangles (isosceles and right), parallelogram, trapezoid, pentagon, hexagon, octagon, star, arc, pie, block arrow and callout, each with its tool. The yellow handles change their geometry: here every shape is selected to show them.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/shapes-gallery.png" alt="The shape gallery">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/shapes-gallery.png) · source: [`Shapes.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Shapes.cs) → `ShapesPage.Gallery`</sub>

```cs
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
```

<a id="shapes-scribble"></a>

## Scribble

The Scribble tool draws by hand while the button is held, as a path simplified to the fewest points that keep the stroke; a scribble that ends where it began is closed.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/shapes-scribble.png" alt="Scribble">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/shapes-scribble.png) · source: [`Shapes.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Shapes.cs) → `ShapesPage.Scribble`</sub>

```cs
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
```

<a id="shapes-pictures"></a>

## Pictures

ImageShape shows an image (an SKImage, or ImageShape.FromFile) stretched to its box; its corner handles keep its proportions (Shift does not), as pictures in PowerPoint. It turns, flips and saves to JSON (as a PNG) like any shape.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/shapes-pictures.png" alt="Pictures">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/shapes-pictures.png) · source: [`Shapes.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Shapes.cs) → `ShapesPage.Pictures`</sub>

```cs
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
```

<a id="shapes-own-shape"></a>

## A shape of your own

Derive from Shape2D (or LineShape, PathShape) to make a kind of shape that is drawn, selected, moved, resized, turned, copied, undone and saved as the others: AddOutline is its geometry, DrawDetails what it has besides, GetHandles its handles, OnHandleDragged, OnPressed, OnDoubleClick and OnKey its gestures, WriteData and ReadData what it keeps. DialShape and MeasureShape are the cookbook's, their code in Interaction, Shapes of your own. ShapeRegistry.Register makes JSON read them. Here the needle of the left dial was dragged by its diamond handle, and the shapes were saved and loaded back.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/shapes-own-shape.png" alt="A shape of your own">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/shapes-own-shape.png) · source: [`ShapesOwn.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/ShapesOwn.cs) → `ShapesPage.OwnShape`</sub>

```cs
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
```

<a id="shapes-outline-shapes"></a>

## A shape from an outline

A kind of shape that is only an outline needs no class: ShapeRegistry.RegisterOutline takes the code that adds it to a path, in a box centered on (0, 0), with yellow handles if it has any, and RegisterSvgPath takes the data of an SVG path. Create makes one. They have a fill, a line and text, and are edited, undone and saved as the others. Here a cross, the width of its arms set by its yellow handle, and a heart.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/shapes-outline-shapes.png" alt="A shape from an outline">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/shapes-outline-shapes.png) · source: [`ShapesOwn.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/ShapesOwn.cs) → `ShapesPage.OutlineShapes`</sub>

```cs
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
```

<a id="shapes-own-tool"></a>

## A tool of your own

A ShapeToolDefinition draws a shape of your own as the library's tools draw theirs: set it as shapes.CustomTool, or give it a button with toolbar.AddTool. ShapeRegistry.RegisterTool puts it in every toolbar made afterwards. Its Gesture says how the mouse draws: Box (a drag), Points (a click for each point, MaxPoints ending it) or Freehand. Here the toolbar has a dial, drawn with a drag, and a measure, drawn with two clicks.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/shapes-own-tool.png" alt="A tool of your own">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/shapes-own-tool.png) · source: [`ShapesOwn.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/ShapesOwn.cs) → `ShapesPage.OwnTool`</sub>

```cs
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
```

---

← [3D: Games](3d-games.md) · [Cookbook index](README.md) · [Icons](icons.md) →
