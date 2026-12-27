[Home](../README.md) · [Getting started](../getting-started.md) · **[Cookbook](README.md)** · [Figures](../figures.md) · [Axes](../axes.md) · [Layout](../layout.md) · [Plottables](../plottables.md) · [Interaction](../interaction.md) · [Controls](../controls.md) · [Designer](../designer.md) · [Designer code](../writing-designer-code.md) · [Colors & themes](../colors-and-themes.md) · [Rendering & export](../rendering.md) · [Architecture](../architecture.md)

# 3D: Mouse and keyboard

The figure's mouse bindings are only a starting list: remap buttons, lock rotation, or write your own gestures for a 3D axes (Axes3DResponse), such as dragging data. Each recipe sets up the figure's UserInputProcessor.

Recipes on this page:

- [Rotate with the left button](#3d-interaction-left-button-rotates)
- [Click to select](#3d-interaction-click-to-select)
- [Lock the rotation](#3d-interaction-lock-rotation)
- [Probe the surface from the XY plane](#3d-interaction-xyprobe)
- [Your own response: click to mark a point](#3d-interaction-click-to-mark)
- [Drag a vertex up and down](#3d-interaction-vertex-z)
- [Move objects](#3d-interaction-move-objects)

Every recipe starts from `var figure = new Figure();` and runs the code below. The figures on this page are rendered from exactly this code.

<a id="3d-interaction-left-button-rotates"></a>

## Rotate with the left button

Bind Rotate to the left drag, first among the left drag's bindings (it takes the drag before the zoom rectangle), and unbind it from the right drag.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-interaction-left-button-rotates.png" alt="Rotate with the left button">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-interaction-left-button-rotates.png) · source: [`MouseAndKeyboard.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/MouseAndKeyboard.cs) → `MouseAndKeyboard.LeftButtonRotates`</sub>

```cs
Axes3D axes = figure.AddAxes3D();
var surface = axes.Plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 49, 49);
surface.ShowEdges = true;

var input = figure.Input;
input.Bindings.Unbind(FigureIntent.Rotate);                                  // the right drag no longer rotates
input.Bindings.BindFirst(Gesture.Drag(MouseButton.Left), FigureIntent.Rotate);   // before the zoom rectangle
Simulate.Drag(input, new Pixel(260, 240), new Pixel(380, 240));
```

<a id="3d-interaction-click-to-select"></a>

## Click to select

The left click selects in 3D as in 2D (Ctrl adds, Escape clears) the items of plottables with IsSelectionEnabled (off by default, so surfaces shown for their shape do not light up when clicked); the point under the mouse is highlighted.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-interaction-click-to-select.png" alt="Click to select">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-interaction-click-to-select.png) · source: [`MouseAndKeyboard.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/MouseAndKeyboard.cs) → `MouseAndKeyboard.ClickToSelect`</sub>

```cs
Axes3D axes = figure.AddAxes3D();
var rand = new Random(3);
Scatter3D cloud = null;
for (int k = 0; k < 3; k++)
{
    double[] xs = new double[40], ys = new double[40], zs = new double[40];
    for (int i = 0; i < 40; i++) { xs[i] = 2 * k + rand.NextDouble(); ys[i] = rand.NextDouble() * 3; zs[i] = rand.NextDouble() * 2; }
    cloud = axes.Plot.Add.ScatterPoints(xs, ys, zs);
    cloud.MarkerSize = 9;
    cloud.LegendText = "group " + (k + 1);
    cloud.IsSelectionEnabled = true;   // a click selects its points
}
axes.Plot.Legend.IsVisible = true;

var input = figure.Input;
Simulate.Click(input, axes.GetPixel(new Coordinates3D(cloud.Xs[0], cloud.Ys[0], cloud.Zs[0])));
```

<a id="3d-interaction-lock-rotation"></a>

## Lock the rotation

For a map seen from above, unbind Rotate and bind Pan to the left drag: pan and zoom still work, and the view never tilts.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-interaction-lock-rotation.png" alt="Lock the rotation">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-interaction-lock-rotation.png) · source: [`MouseAndKeyboard.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/MouseAndKeyboard.cs) → `MouseAndKeyboard.LockRotation`</sub>

```cs
Axes3D axes = figure.AddAxes3D();
var surface = axes.Plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 80, 80);
surface.IsLit = false;
axes.Plot.Add.Colorbar(surface, "z");
axes.SetView(ViewPreset.XY);

var input = figure.Input;
input.Bindings.Unbind(FigureIntent.Rotate);
input.Bindings.BindFirst(Gesture.Drag(MouseButton.Left), FigureIntent.Pan);
```

<a id="3d-interaction-xyprobe"></a>

## Probe the surface from the XY plane

Over the XY panel, a cross follows the mouse on that plane, a dashed line rises to the surface and the cross is projected onto the surface as two profiles. Over the surface, the same lines start from the point under the cursor (projected down to the plane) and a box shows its coordinates. Elsewhere, nothing is drawn.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-interaction-xyprobe.png" alt="Probe the surface from the XY plane">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-interaction-xyprobe.png) · source: [`MouseAndKeyboard.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/MouseAndKeyboard.cs) → `MouseAndKeyboard.XYProbe`</sub>

```cs
Axes3D axes = figure.AddAxes3D();
Func<double, double, double> f = SampleData.Peaks;
var surface = axes.Plot.Add.Function(f, -3, 3, -3, 3, 49, 49);
surface.Opacity = 0.75f;                          // the vertical line and the cross show through the surface

var probe = new XYProbe(axes, surface, f);        // adds its (hidden) lines and label to the plot
axes.Plot.Axes.SetLimits(-3, 3, -3, 3, -8, 9);    // after adding everything: fixed limits, never rescaled
probe.MoveTo(axes.Plot, 0.6, -1.2, true);         // initial position (for this figure); the mouse moves it

var input = figure.Input;
input.Responses.Insert(0, probe);
```

<a id="3d-interaction-click-to-mark"></a>

## Your own response: click to mark a point

An Axes3DResponse is one class with Execute, in the axes' viewport pixels: here a left click on the surface adds a marker and its coordinates at the nearest node.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-interaction-click-to-mark.png" alt="Your own response: click to mark a point">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-interaction-click-to-mark.png) · source: [`MouseAndKeyboard.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/MouseAndKeyboard.cs) → `MouseAndKeyboard.ClickToMark`</sub>

```cs
Axes3D axes = figure.AddAxes3D();
var surface = axes.Plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 31, 31);
axes.Plot.Add.Annotation("Left-click the surface to mark points", Alignment.UpperLeft);

var input = figure.Input;
input.Responses.Insert(0, new ClickToMarkPoint(axes, surface));
Simulate.Click(input, axes.GetPixel(new Coordinates3D(0, 1.6, SampleData.Peaks(0, 1.6))));
```

<a id="3d-interaction-vertex-z"></a>

## Drag a vertex up and down

Press on a node with the left button and drag: its z follows the mouse, so the vertex stays under the cursor (along the screen direction of the Z axis). The right button still rotates.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-interaction-vertex-z.png" alt="Drag a vertex up and down">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-interaction-vertex-z.png) · source: [`MouseAndKeyboard.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/MouseAndKeyboard.cs) → `MouseAndKeyboard.VertexZ`</sub>

```cs
Axes3D axes = figure.AddAxes3D();
var surface = axes.Plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 21, 21);
surface.ShowMarkers(MarkerShape.FilledCircle, 5);    // show the nodes you can grab
surface.ColormapRange = new CoordinateRange(-8, 8);  // colors do not shift while editing
axes.Plot.Axes.SetLimitsZ(-10, 10);                  // fixed limits: the view does not rescale mid-drag
axes.Plot.Add.Colorbar(surface, "z");

var input = figure.Input;
input.Responses.Insert(0, new DragVertexZ(axes, surface));
```

<a id="3d-interaction-move-objects"></a>

## Move objects

Press on the cube, the pyramid or the sphere with the left button and drag it across the floor: the point you grabbed stays under the cursor. Hold Shift to lift or lower it instead.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-interaction-move-objects.png" alt="Move objects">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-interaction-move-objects.png) · source: [`MouseAndKeyboard.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/MouseAndKeyboard.cs) → `MouseAndKeyboard.MoveObjects`</sub>

```cs
Axes3D axes = figure.AddAxes3D();
Plot plot = axes.Plot;
var cube = Shapes3D.Box(plot, new Coordinates3D(-2.2, -1.5, 0), new Coordinates3D(-0.8, -0.1, 1.4), new Color(31, 119, 180));
var pyramid = Shapes3D.Pyramid(plot, new Coordinates3D(1.6, -1.2, 0), 1.6, 1.8, new Color(255, 127, 14));
var sphere = plot.Add.Sphere(new Coordinates3D(0.2, 1.8, 0.9), 0.9, 32, 20);
sphere.SolidColor = new Color(44, 160, 44);
sphere.ShowEdges = false;
plot.Axes.SetLimits(-4, 4, -4, 4, 0, 3);
plot.Axes.EqualScale = true;                       // a cube looks like a cube

var input = figure.Input;
input.Responses.Insert(0, new DragObjects(axes, cube, pyramid, new[] { sphere }));
```

---

← [3D: Custom plottables](3d-custom.md) · [Cookbook index](README.md) · [3D: Geometry](3d-geometry.md) →
