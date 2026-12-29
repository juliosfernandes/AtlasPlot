[Home](../README.md) · [Getting started](../getting-started.md) · **[Cookbook](README.md)** · [Figures](../figures.md) · [Axes](../axes.md) · [Layout](../layout.md) · [Plottables](../plottables.md) · [Interaction](../interaction.md) · [Controls](../controls.md) · [Designer](../designer.md) · [Designer code](../writing-designer-code.md) · [Colors & themes](../colors-and-themes.md) · [Rendering & export](../rendering.md) · [Architecture](../architecture.md)

# Mouse and keyboard

One UserInputProcessor per figure turns mouse and keyboard actions into intents (pan, zoom, rotate, zoom to a rectangle, select, ...) for the axes under the mouse. Every step can be intercepted or replaced.

Recipes on this page:

- [Menus in another language](#interaction-translation)
- [Zoom rectangle](#interaction-zoom-rectangle)
- [Zoom to a rectangle in 3D](#interaction-zoom-rectangle3-d)
- [Cancel an action](#interaction-cancel-action)
- [Replace what an intent does](#interaction-replace-default-action)
- [React after an action](#interaction-after-action)
- [A new intent: a button in the axes](#interaction-new-intent)
- [An intent that cancels others](#interaction-lock-view)
- [The gestures and their intents](#interaction-list-bindings)
- [Change which gesture does what](#interaction-rebind)
- [A drag intent of your own](#interaction-measure-intent)
- [Zoom, pan and autoscale one axis](#interaction-zoom-one-axis)
- [Zoom in one direction](#interaction-zoom-one-direction)
- [Turn gestures off in one axes](#interaction-disable-gestures)
- [Rotate with the left button](#3d-interaction-left-button-rotates)
- [Lock the rotation](#3d-interaction-lock-rotation)
- [Probe the surface from the XY plane](#3d-interaction-xyprobe)
- [Your own response: click to mark a point](#3d-interaction-click-to-mark)
- [Drag a vertex up and down](#3d-interaction-vertex-z)
- [Move objects](#3d-interaction-move-objects)

Every recipe starts from `var figure = new Figure();` and runs the code below. The figures on this page are rendered from exactly this code.

<a id="interaction-translation"></a>

## Menus in another language

The library's own texts (the menus, the tips of its toolbars, the titles of its dialogs, what a screen reader says) are in the language of the program, CultureInfo.CurrentUICulture, or in Localization.Culture. Portuguese comes with it; Localization.Add brings the texts of another language, by their English ones (Localization.Texts lists them). What is not translated stays in English.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/interaction-translation.png" alt="Menus in another language">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/interaction-translation.png) · source: [`Interaction.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Interaction.cs) → `Interaction.Translation`</sub>

```cs
Localization.Add("fr", new Dictionary<string, string>
{
    { "Autoscale", "Mise à l'échelle" },
    { "Autoscale all axes", "Mettre tous les axes à l'échelle" },
});
Localization.Culture = new System.Globalization.CultureInfo("fr");

figure.AddAxes2D().Plot.Add.Signal(SampleData.Sin(200, amplitude: 3));
Simulate.RightClick(figure.Input, new Pixel(250, 150));

Localization.Culture = null;   // here only: the other recipes are in the language of the program
```

<a id="interaction-zoom-rectangle"></a>

## Zoom rectangle

Drag with the left button from left to right: a translucent green rectangle follows the mouse, and releasing zooms to it. The same drag from right to left draws it red, and releasing resets the view (autoscale).

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/interaction-zoom-rectangle.png" alt="Zoom rectangle">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/interaction-zoom-rectangle.png) · source: [`Interaction.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Interaction.cs) → `Interaction.ZoomRectangle`</sub>

```cs
Axes2D axes = figure.AddAxes2D();
axes.Plot.Add.Signal(SampleData.Sin(200, amplitude: 3));

var input = figure.Input;
input.Process(new LeftMouseDown(new Pixel(220, 120)));
input.Process(new MouseMove(new Pixel(430, 330)));   // still dragging: the rectangle is shown
```

<a id="interaction-zoom-rectangle3-d"></a>

## Zoom to a rectangle in 3D

In a 3D axes the rectangle zoom centers the view on the rectangle and fits its larger side to the view.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/interaction-zoom-rectangle3-d.png" alt="Zoom to a rectangle in 3D">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/interaction-zoom-rectangle3-d.png) · source: [`Interaction.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Interaction.cs) → `Interaction.ZoomRectangle3D`</sub>

```cs
Axes3D axes = figure.AddAxes3D();
axes.Plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 50, 50);

var input = figure.Input;
input.Process(new LeftMouseDown(new Pixel(280, 100)));
input.Process(new MouseMove(new Pixel(420, 230)));
input.Process(new LeftMouseUp(new Pixel(420, 230)));
```

<a id="interaction-cancel-action"></a>

## Cancel an action

ActionStarting runs before every action: setting Cancel stops it. Here the right drag that would rotate the 3D view does nothing.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/interaction-cancel-action.png" alt="Cancel an action">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/interaction-cancel-action.png) · source: [`Interaction.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Interaction.cs) → `Interaction.CancelAction`</sub>

```cs
Axes3D axes = figure.AddAxes3D();
axes.Plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 40, 40);

var input = figure.Input;
input.ActionStarting += (sender, e) =>
{
    if (e.Intent == FigureIntent.Rotate) e.Cancel = true;
};

input.Process(new RightMouseDown(new Pixel(300, 240)));
input.Process(new MouseMove(new Pixel(500, 240)));
input.Process(new RightMouseUp(new Pixel(500, 240)));
```

<a id="interaction-replace-default-action"></a>

## Replace what an intent does

DefaultActions maps each intent to the code that does it. Replacing AutoScale makes the middle click (and the reset rectangle) go to fixed limits instead.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/interaction-replace-default-action.png" alt="Replace what an intent does">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/interaction-replace-default-action.png) · source: [`Interaction.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Interaction.cs) → `Interaction.ReplaceDefaultAction`</sub>

```cs
Axes2D axes = figure.AddAxes2D();
axes.Plot.Add.Signal(SampleData.Sin(200, amplitude: 3));

var input = figure.Input;
input.SetDefaultAction(FigureIntent.AutoScale, e =>
{
    axes.Plot.Axes.SetLimits(0, 100, -5, 5);
    e.Changed = true;
});

input.Process(new MiddleMouseDown(new Pixel(320, 240)));
input.Process(new MiddleMouseUp(new Pixel(320, 240)));   // a middle click
```

<a id="interaction-after-action"></a>

## React after an action

ActionCompleted reports every action that was done: its intent, its axes and its values. Here it writes the zoom rectangle into the title.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/interaction-after-action.png" alt="React after an action">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/interaction-after-action.png) · source: [`Interaction.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Interaction.cs) → `Interaction.AfterAction`</sub>

```cs
Axes2D axes = figure.AddAxes2D();
axes.Plot.Add.Signal(SampleData.Sin(200, amplitude: 3));

var input = figure.Input;
input.ActionCompleted += (sender, e) =>
{
    if (e.Intent == FigureIntent.ZoomToRectangle)
        axes.Plot.Title(string.Format("zoomed to a {0:0} x {1:0} px rectangle", e.Rectangle.Width, e.Rectangle.Height));
};

input.Process(new LeftMouseDown(new Pixel(150, 150)));
input.Process(new MouseMove(new Pixel(400, 300)));
input.Process(new LeftMouseUp(new Pixel(400, 300)));
```

<a id="interaction-new-intent"></a>

## A new intent: a button in the axes

An application can add intents. Here PressButton is bound to the left click, before selection: its action hit-tests a rectangle drawn with ScottPlot and counts the clicks on it. A click elsewhere changes nothing, so it goes on to the next binding and selects as usual.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/interaction-new-intent.png" alt="A new intent: a button in the axes">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/interaction-new-intent.png) · source: [`Interaction.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Interaction.cs) → `Interaction.NewIntent`</sub>

```cs
Axes2D axes = figure.AddAxes2D();
axes.Plot.Add.Rectangle(2, 6, 2, 4);
var label = axes.Plot.Add.Text("clicked 0 times", 4, 3);
label.LabelAlignment = ScottPlot.Alignment.MiddleCenter;
axes.Plot.Axes.SetLimits(0, 8, 0, 6);

var pressButton = new FigureIntent("PressButton");
var input = figure.Input;
input.Bindings.BindFirst(Gesture.Click(MouseButton.Left), pressButton);   // before SelectItem
int clicks = 0;
input.SetDefaultAction(pressButton, e =>
{
    ScottPlot.Coordinates c = axes.GetCoordinates(e.Pixel);
    if (e.Target != axes || c.X < 2 || c.X > 6 || c.Y < 2 || c.Y > 4) return;   // not on the button
    label.LabelText = "clicked " + (++clicks) + " times";
    e.Changed = true;
});

for (int i = 0; i < 3; i++) Simulate.Click(input, axes.GetPixel(4, 3));
```

<a id="interaction-lock-view"></a>

## An intent that cancels others

A click on the lock (a new intent, ToggleLock) locks the view; while it is locked, ActionStarting cancels every intent that would move it. Here the wheel zoom after the click does nothing.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/interaction-lock-view.png" alt="An intent that cancels others">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/interaction-lock-view.png) · source: [`Interaction.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Interaction.cs) → `Interaction.LockView`</sub>

```cs
Axes2D axes = figure.AddAxes2D();
axes.Plot.Add.Signal(SampleData.Sin(100, amplitude: 2));
var lockText = axes.Plot.Add.Text("unlocked", 5, 1.6);
bool locked = false;

var toggleLock = new FigureIntent("ToggleLock");
var input = figure.Input;
input.Bindings.BindFirst(Gesture.Click(MouseButton.Left), toggleLock);
input.SetDefaultAction(toggleLock, e =>
{
    if (axes.GetPixel(5, 1.6).DistanceFrom(e.Pixel) > 30) return;   // not on the lock
    locked = !locked;
    lockText.LabelText = locked ? "locked" : "unlocked";
    e.Changed = true;
});
var moves = new[] { FigureIntent.Pan, FigureIntent.Zoom, FigureIntent.ZoomToRectangle, FigureIntent.AutoScale };
input.ActionStarting += (sender, e) =>
{
    if (!locked || !moves.Contains(e.Intent)) return;
    e.Cancel = true;
    axes.Plot.Title(e.Intent + " cancelled: the view is locked");
};

Simulate.Click(input, axes.GetPixel(5, 1.6));
input.Process(new MouseWheelUp(axes.GetPixel(50, 0)));   // cancelled: the view stays as it was
```

<a id="interaction-list-bindings"></a>

## The gestures and their intents

input.Bindings lists which gesture performs which intent; these are the defaults. Each line is a GestureBinding: a gesture (button or key, with Ctrl, Shift or Alt) and an intent.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/interaction-list-bindings.png" alt="The gestures and their intents">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/interaction-list-bindings.png) · source: [`Interaction.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Interaction.cs) → `Interaction.ListBindings`</sub>

```cs
Axes2D axes = figure.AddAxes2D();
var input = figure.Input;
axes.Plot.Add.Annotation(string.Join("\n", input.Bindings.Select(binding => binding.ToString())));
```

<a id="interaction-rebind"></a>

## Change which gesture does what

Bind any gesture to any intent: here Shift + left drag pans, a double click autoscales and so does the R key, while the left drag keeps its zoom rectangle. The image shows the view after a Shift + left drag.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/interaction-rebind.png" alt="Change which gesture does what">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/interaction-rebind.png) · source: [`Interaction.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Interaction.cs) → `Interaction.Rebind`</sub>

```cs
Axes2D axes = figure.AddAxes2D();
axes.Plot.Add.Signal(SampleData.Sin(100, amplitude: 2));

var input = figure.Input;
input.Bindings.Bind(Gesture.Drag(MouseButton.Left, Modifiers.Shift), FigureIntent.Pan);
input.Bindings.Bind(Gesture.DoubleClick(MouseButton.Left), FigureIntent.AutoScale);
input.Bindings.Bind(Gesture.KeyPress('R'), FigureIntent.AutoScale);

Simulate.Drag(input, new Pixel(420, 240), new Pixel(260, 240), Key.Shift);
```

<a id="interaction-measure-intent"></a>

## A drag intent of your own

An intent says what kind of drag it is: continuous (like Pan), a rectangle (like ZoomToRectangle) or an item (like DragItem). Measure is a rectangle intent on Shift + left drag, with its own rectangle style; its action writes the size of the rectangle in data units.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/interaction-measure-intent.png" alt="A drag intent of your own">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/interaction-measure-intent.png) · source: [`Interaction.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Interaction.cs) → `Interaction.MeasureIntent`</sub>

```cs
Axes2D axes = figure.AddAxes2D();
axes.Plot.Add.Signal(SampleData.Sin(100, amplitude: 2));

var measure = new FigureIntent("Measure", drag: DragKind.Rectangle);
var input = figure.Input;
input.Bindings.Bind(Gesture.Drag(MouseButton.Left, Modifiers.Shift), measure);
input.SetRectangleStyle(measure, new RectangleStyle(new Color(255, 140, 0, 40), new Color(255, 140, 0), 2));
input.SetDefaultAction(measure, e =>
{
    ScottPlot.Coordinates a = axes.GetCoordinates(new Pixel(e.Rectangle.Left, e.Rectangle.Bottom));
    ScottPlot.Coordinates b = axes.GetCoordinates(new Pixel(e.Rectangle.Right, e.Rectangle.Top));
    axes.Plot.Title(string.Format("width = {0:0.0}   height = {1:0.00}", b.X - a.X, b.Y - a.Y));
    e.Changed = true;
});

Simulate.Drag(input, axes.GetPixel(20, 0), axes.GetPixel(45, 1.5), Key.Shift);
```

<a id="interaction-zoom-one-axis"></a>

## Zoom, pan and autoscale one axis

Over an axis (its tick labels or its label) a gesture changes that axis only, as MATLAB and many plotting tools do, also a second Y axis on the right: the wheel zooms it, a middle drag pans it and a middle click fits it to the data. In the data area they change them all. PartAt tells which part of an axes is under a pixel: the data area, the tick labels or the label of an axis (and which axis), the title, or a margin. Here three notches of the wheel over the left axis, then a middle drag along the bottom one.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/interaction-zoom-one-axis.png" alt="Zoom, pan and autoscale one axis">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/interaction-zoom-one-axis.png) · source: [`Interaction.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Interaction.cs) → `Interaction.ZoomOneAxis`</sub>

```cs
Axes2D axes = figure.AddAxes2D();
axes.Plot.Add.Signal(SampleData.Sin(200, amplitude: 3));
axes.Plot.Axes.Left.Label.Text = "amplitude";

var input = figure.Input;
Simulate.Move(input, new Pixel(1, 1));   // lays the figure out
Pixel overLeftAxis = new Pixel(axes.LastRect.Left + 32, axes.LastRect.Top + axes.LastRect.Height / 2);
for (int i = 0; i < 3; i++) input.Process(new MouseWheelUp(overLeftAxis));
axes.Plot.Title("wheel over: " + axes.PartAt(overLeftAxis));

var overBottomAxis = new Pixel(axes.LastRect.Left + axes.LastRect.Width / 2, axes.LastRect.Bottom - 12);
input.Process(new MiddleMouseDown(overBottomAxis));
for (int k = 1; k <= 10; k++) input.Process(new MouseMove(new Pixel(overBottomAxis.X + 10 * k, overBottomAxis.Y - 10 * k)));   // only X follows
input.Process(new MiddleMouseUp(new Pixel(overBottomAxis.X + 100, overBottomAxis.Y - 100)));
```

<a id="interaction-zoom-one-direction"></a>

## Zoom in one direction

A zoom rectangle drawn almost straight up or down (the same x within a few pixels) takes the whole width of the data area and zooms Y only; drawn almost level, it takes the whole height and zooms X only.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/interaction-zoom-one-direction.png" alt="Zoom in one direction">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/interaction-zoom-one-direction.png) · source: [`Interaction.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Interaction.cs) → `Interaction.ZoomOneDirection`</sub>

```cs
Axes2D axes = figure.AddAxes2D();
axes.Plot.Add.Signal(SampleData.Sin(200, amplitude: 3));

var input = figure.Input;
Simulate.Move(input, new Pixel(1, 1));   // lays the figure out
input.Process(new LeftMouseDown(new Pixel(300, 110)));
input.Process(new MouseMove(new Pixel(303, 200)));
input.Process(new MouseMove(new Pixel(304, 260)));   // still dragging: the rectangle spans the whole width
```

<a id="interaction-disable-gestures"></a>

## Turn gestures off in one axes

Disable(intents) turns off what the user can do in one axes (FigureIntent.Pan, Zoom, Rotate, SelectRegion, DragItem...), as MATLAB's disableDefaultInteractivity; IsInteractive = false turns off every gesture but the context menu. Code can still change the axes. Here the same drag and wheel in both axes: the left one moved, the right one, with Pan and Zoom off, did not.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/interaction-disable-gestures.png" alt="Turn gestures off in one axes">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/interaction-disable-gestures.png) · source: [`Interaction.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Interaction.cs) → `Interaction.DisableGestures`</sub>

```cs
Axes2D[,] axes = figure.Subplots(1, 2, () => new Axes2D());
Axes2D free = axes[0, 0], locked = axes[0, 1];
free.Plot.Add.Signal(SampleData.Sin(100, amplitude: 3));
locked.Plot.Add.Signal(SampleData.Sin(100, amplitude: 3));
free.Plot.Title("pan and zoom");
locked.Plot.Title("Pan and Zoom disabled");
locked.Disable(FigureIntent.Pan, FigureIntent.Zoom);

var input = figure.Input;
Simulate.Move(input, new Pixel(1, 1));
foreach (Axes2D a in new[] { free, locked })
{
    Pixel mid = new Pixel(a.LastRect.Left + a.LastRect.Width / 2, a.LastRect.Top + a.LastRect.Height / 2);
    input.Process(new MiddleMouseDown(mid));   // the middle button pans
    input.Process(new MouseMove(new Pixel(mid.X + 30, mid.Y + 20)));
    input.Process(new MouseMove(new Pixel(mid.X + 60, mid.Y + 40)));
    input.Process(new MiddleMouseUp(new Pixel(mid.X + 60, mid.Y + 40)));
    for (int i = 0; i < 2; i++) input.Process(new MouseWheelUp(mid));
}
```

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

← [Ribbon](ribbon.md) · [Cookbook index](README.md) · [Selection, dragging and hit tests](selection.md) →
