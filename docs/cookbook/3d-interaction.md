[Home](../README.md) · [Getting started](../getting-started.md) · **[Cookbook](README.md)** · [Figures](../figures.md) · [Axes](../axes.md) · [Layout](../layout.md) · [Plottables](../plottables.md) · [Interaction](../interaction.md) · [Colors & themes](../colors-and-themes.md) · [Rendering & export](../rendering.md) · [Architecture](../architecture.md)

# 3D: Mouse and keyboard

The default mouse bindings are only a starting list: remap buttons, add selection, lock rotation, or write your own responses, such as dragging data. Each recipe shows the code to run on your control's Plot3DInputProcessor; try them in the demos.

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

Remap the defaults (right drag rotates, middle drag pans) to left drag rotates, right drag zooms and double-click autoscales, as in ScottPlot and MATLAB.

<img src="../images/cookbook/3d-interaction-left-button-rotates.png" alt="Rotate with the left button">

<sub>[PNG](../images/cookbook/3d-interaction-left-button-rotates.png) · source: [`MouseAndKeyboard.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/MouseAndKeyboard.cs) → `MouseAndKeyboard.LeftButtonRotates`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
var surface = plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 49, 49);
surface.ShowEdges = true;
plot.Axes.ApplyStyle(AxesStyle.Matlab);

// In an app: run the lambda's body on controlPlot.Plot3DInputProcessor (or AvaPlot3D / Plot3DView's)
RecipeInteractions.Configure(plot, input =>
{
    var responses = input.UserActionResponses;
    responses.RemoveAll(r => r is MouseDragRotate);
    responses.Add(new MouseDragRotate(StandardMouseButtons.Left));
    responses.Add(new MouseDragZoom(StandardMouseButtons.Right));
    responses.Add(new DoubleClickAutoScale(StandardMouseButtons.Left));
});
```

<a id="3d-interaction-click-to-select"></a>

## Click to select

SingleClickSelect puts selection on the left button (Ctrl adds to it, Esc clears it); hover highlights what a click would pick.

<img src="../images/cookbook/3d-interaction-click-to-select.png" alt="Click to select">

<sub>[PNG](../images/cookbook/3d-interaction-click-to-select.png) · source: [`MouseAndKeyboard.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/MouseAndKeyboard.cs) → `MouseAndKeyboard.ClickToSelect`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
var rand = new Random(3);
for (int k = 0; k < 3; k++)
{
    int n = 40;
    var xs = new double[n];
    var ys = new double[n];
    var zs = new double[n];
    for (int i = 0; i < n; i++)
    {
        xs[i] = 2 * k + rand.NextDouble();
        ys[i] = rand.NextDouble() * 3;
        zs[i] = rand.NextDouble() * 2;
    }
    var cloud = plot.Add.ScatterPoints(xs, ys, zs);
    cloud.MarkerSize = 9;
    cloud.IsHighlightEnabled = true;
    cloud.LegendText = "group " + (k + 1);
}
plot.Legend.IsVisible = true;

RecipeInteractions.Configure(plot, input =>
    input.UserActionResponses.Add(new SingleClickSelect(StandardMouseButtons.Left)));
```

<a id="3d-interaction-lock-rotation"></a>

## Lock the rotation

For a map seen from above, remove MouseDragRotate: pan and zoom still work, and the view never tilts.

<img src="../images/cookbook/3d-interaction-lock-rotation.png" alt="Lock the rotation">

<sub>[PNG](../images/cookbook/3d-interaction-lock-rotation.png) · source: [`MouseAndKeyboard.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/MouseAndKeyboard.cs) → `MouseAndKeyboard.LockRotation`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
var surface = plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 80, 80);
surface.IsLit = false;
plot.Add.Colorbar(surface, "z");
plot.SetView(ViewPreset.XY);

RecipeInteractions.Configure(plot, input =>
{
    input.UserActionResponses.RemoveAll(r => r is MouseDragRotate);
    input.UserActionResponses.Add(new MouseDragPan(StandardMouseButtons.Left));   // pan with either button
});
```

<a id="3d-interaction-xyprobe"></a>

## Probe the surface from the XY plane

Over the XY panel, a cross follows the mouse on that plane, a dashed line rises to the surface and the cross is projected onto the surface as two profiles. Over the surface, the same lines start from the point under the cursor (projected down to the plane) and a box shows its coordinates. Elsewhere, nothing is drawn.

<img src="../images/cookbook/3d-interaction-xyprobe.png" alt="Probe the surface from the XY plane">

<sub>[PNG](../images/cookbook/3d-interaction-xyprobe.png) · source: [`MouseAndKeyboard.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/MouseAndKeyboard.cs) → `MouseAndKeyboard.XYProbe`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
Func<double, double, double> f = SampleData.Peaks;
var surface = plot.Add.Function(f, -3, 3, -3, 3, 49, 49);
surface.Opacity = 0.75f;                    // the vertical line and the cross show through the surface

var probe = new XYProbe(plot, surface, f);  // adds its (hidden) lines and label to the plot
plot.Axes.SetLimits(-3, 3, -3, 3, -8, 9);   // after adding everything: fixed limits, never rescaled
probe.MoveTo(plot, 0.6, -1.2, true);        // initial position (for this figure); the mouse moves it

// In an app: controlPlot.Plot3DInputProcessor.UserActionResponses.Insert(0, probe);
RecipeInteractions.Add(plot, probe);
```

<a id="3d-interaction-click-to-mark"></a>

## Your own response: click to mark a point

A response is one class with Execute: here a left click on the surface adds a marker and its coordinates at the nearest node.

<img src="../images/cookbook/3d-interaction-click-to-mark.png" alt="Your own response: click to mark a point">

<sub>[PNG](../images/cookbook/3d-interaction-click-to-mark.png) · source: [`MouseAndKeyboard.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/MouseAndKeyboard.cs) → `MouseAndKeyboard.ClickToMark`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
var surface = plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 31, 31);
plot.Add.Annotation("Left-click the surface to mark points", Alignment.UpperLeft);

RecipeInteractions.Add(plot, new ClickToMarkPoint(surface));
```

<a id="3d-interaction-vertex-z"></a>

## Drag a vertex up and down

Press on a node with the left button and drag: its z follows the mouse, so the vertex stays under the cursor (along the screen direction of the Z axis). The right button still rotates.

<img src="../images/cookbook/3d-interaction-vertex-z.png" alt="Drag a vertex up and down">

<sub>[PNG](../images/cookbook/3d-interaction-vertex-z.png) · source: [`MouseAndKeyboard.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/MouseAndKeyboard.cs) → `MouseAndKeyboard.VertexZ`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
var surface = plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 21, 21);
surface.ShowMarkers(MarkerShape.FilledCircle, 5);    // show the nodes you can grab
surface.IsHighlightEnabled = true;                   // ring on the node under the mouse
surface.ColormapRange = new CoordinateRange(-8, 8);  // colors do not shift while editing
plot.Axes.SetLimitsZ(-10, 10);                       // fixed limits: the view does not rescale mid-drag
plot.Add.Colorbar(surface, "z");

// In an app: controlPlot.Plot3DInputProcessor.UserActionResponses.Insert(0, new DragVertexZ(surface));
RecipeInteractions.Add(plot, new DragVertexZ(surface));
```

<a id="3d-interaction-move-objects"></a>

## Move objects

Press on the cube, the pyramid or the sphere with the left button and drag it across the floor: the point you grabbed stays under the cursor. Hold Shift to lift or lower it instead.

<img src="../images/cookbook/3d-interaction-move-objects.png" alt="Move objects">

<sub>[PNG](../images/cookbook/3d-interaction-move-objects.png) · source: [`MouseAndKeyboard.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/MouseAndKeyboard.cs) → `MouseAndKeyboard.MoveObjects`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
var cube = Shapes3D.Box(plot, new Coordinates3D(-2.2, -1.5, 0), new Coordinates3D(-0.8, -0.1, 1.4), new Color(31, 119, 180));
var pyramid = Shapes3D.Pyramid(plot, new Coordinates3D(1.6, -1.2, 0), 1.6, 1.8, new Color(255, 127, 14));
var sphere = plot.Add.Sphere(new Coordinates3D(0.2, 1.8, 0.9), 0.9, 32, 20);
sphere.SolidColor = new Color(44, 160, 44);
sphere.ShowEdges = false;

plot.Axes.SetLimits(-4, 4, -4, 4, 0, 3);
plot.Axes.EqualScale = true;                       // a cube looks like a cube

// In an app: controlPlot.Plot3DInputProcessor.UserActionResponses.Insert(0, new DragObjects(cube, pyramid, new[] { sphere }));
RecipeInteractions.Add(plot, new DragObjects(cube, pyramid, new[] { sphere }));
```

---

← [3D: Custom plottables](3d-custom.md) · [Cookbook index](README.md) · [3D: CFD and geometry](3d-cfd.md) →
