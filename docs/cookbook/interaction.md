[Home](../README.md) · [Getting started](../getting-started.md) · **[Cookbook](README.md)** · [Figures](../figures.md) · [Axes](../axes.md) · [Layout](../layout.md) · [Plottables](../plottables.md) · [Interaction](../interaction.md) · [Controls](../controls.md) · [Designer](../designer.md) · [Designer code](../writing-designer-code.md) · [Colors & themes](../colors-and-themes.md) · [Rendering & export](../rendering.md) · [Architecture](../architecture.md)

# Mouse and keyboard

One UserInputProcessor per figure turns mouse and keyboard actions into intents (pan, zoom, rotate, zoom to a rectangle, select, ...) for the axes under the mouse. Every step can be intercepted or replaced.

Recipes on this page:

- [Menus in another language](#interaction-translation)
- [Zoom rectangle](#interaction-zoom-rectangle)
- [Zoomed to the rectangle](#interaction-zoomed-in)
- [Reset rectangle](#interaction-reset-rectangle)
- [Selection rectangle](#interaction-selection-rectangle)
- [Zoom to a rectangle in 3D](#interaction-zoom-rectangle3-d)
- [Cancel an action](#interaction-cancel-action)
- [Replace what an intent does](#interaction-replace-default-action)
- [React after an action](#interaction-after-action)
- [A button in the figure](#interaction-button-in-figure)
- [A new intent: a button in the axes](#interaction-new-intent)
- [An intent that cancels others](#interaction-lock-view)
- [The gestures and their intents](#interaction-list-bindings)
- [Zoom, pan and select buttons, for a phone](#interaction-phone-toolbar)
- [Change which gesture does what](#interaction-rebind)
- [A drag intent of your own](#interaction-measure-intent)
- [Zoom one axis with the wheel](#interaction-zoom-one-axis)
- [Pan one axis](#interaction-pan-one-axis)
- [Autoscale one axis](#interaction-auto-scale-one-axis)
- [Zoom in one direction](#interaction-zoom-one-direction)
- [Turn gestures off in one axes](#interaction-disable-gestures)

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

Drag with the left button from left to right: a translucent green rectangle follows the mouse, and releasing zooms to it.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/interaction-zoom-rectangle.png" alt="Zoom rectangle">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/interaction-zoom-rectangle.png) · source: [`Interaction.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Interaction.cs) → `Interaction.ZoomRectangle`</sub>

```cs
Axes2D axes = figure.AddAxes2D();
axes.Plot.Add.Signal(SampleData.Sin(200, amplitude: 3));

var input = figure.Input;
input.Process(new LeftMouseDown(new Pixel(220, 120)));
input.Process(new MouseMove(new Pixel(430, 330)));   // still dragging: the rectangle is shown
```

<a id="interaction-zoomed-in"></a>

## Zoomed to the rectangle

Releasing the button ends the gesture: the rectangle disappears and the axes shows what was inside it.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/interaction-zoomed-in.png" alt="Zoomed to the rectangle">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/interaction-zoomed-in.png) · source: [`Interaction.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Interaction.cs) → `Interaction.ZoomedIn`</sub>

```cs
Axes2D axes = figure.AddAxes2D();
axes.Plot.Add.Signal(SampleData.Sin(200, amplitude: 3));

var input = figure.Input;
input.Process(new LeftMouseDown(new Pixel(220, 120)));
input.Process(new MouseMove(new Pixel(430, 330)));
input.Process(new LeftMouseUp(new Pixel(430, 330)));
```

<a id="interaction-reset-rectangle"></a>

## Reset rectangle

The same drag from right to left draws a red rectangle; releasing it resets the view (autoscale).

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/interaction-reset-rectangle.png" alt="Reset rectangle">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/interaction-reset-rectangle.png) · source: [`Interaction.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Interaction.cs) → `Interaction.ResetRectangle`</sub>

```cs
Axes2D axes = figure.AddAxes2D();
axes.Plot.Add.Signal(SampleData.Sin(200, amplitude: 3));

var input = figure.Input;
input.Process(new LeftMouseDown(new Pixel(430, 330)));
input.Process(new MouseMove(new Pixel(220, 120)));
```

<a id="interaction-selection-rectangle"></a>

## Selection rectangle

With Ctrl held the rectangle selects what is inside it (left to right, blue) or deselects it (right to left, gray), in axes whose items support it.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/interaction-selection-rectangle.png" alt="Selection rectangle">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/interaction-selection-rectangle.png) · source: [`Interaction.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Interaction.cs) → `Interaction.SelectionRectangle`</sub>

```cs
Axes2D axes = figure.AddAxes2D();
axes.Plot.Add.ScatterPoints(SampleData.RandomNormal(1, 300), SampleData.RandomNormal(2, 300));

var input = figure.Input;
input.Process(new KeyDown(Key.Control));
input.Process(new LeftMouseDown(new Pixel(250, 150)));
input.Process(new MouseMove(new Pixel(420, 320)));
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

<a id="interaction-button-in-figure"></a>

## A button in the figure

Everything in a figure is a FigureElement: axes, overlays and widgets. A Button is placed like an axes, drawn over it, and gets the clicks over it before any gesture.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/interaction-button-in-figure.png" alt="A button in the figure">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/interaction-button-in-figure.png) · source: [`Interaction.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Interaction.cs) → `Interaction.ButtonInFigure`</sub>

```cs
Axes2D axes = figure.AddAxes2D();
axes.Plot.Add.Signal(SampleData.Sin(200, amplitude: 3));
axes.Plot.Axes.SetLimits(40, 90, 0, 4);   // zoomed in

var reset = figure.Add(new Button("Reset view"), new FigureRect(0.8, 0.02, 0.17, 0.07));
reset.Click += (sender, e) =>
{
    axes.AutoScale();
    axes.Plot.Title("the button reset the view");
};

var input = figure.Input;
input.Process(new LeftMouseDown(new Pixel(570, 33)));   // on the button
input.Process(new LeftMouseUp(new Pixel(570, 33)));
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

<a id="interaction-phone-toolbar"></a>

## Zoom, pan and select buttons, for a phone

An AxesToolbar puts buttons in the corner of the axes, as MATLAB's axes toolbar: select, pan and zoom to a rectangle are modes, what a drag does with the mouse and with one finger (UserInputProcessor.DragMode), shown pressed while on and turned off by a second press; the house fits the view to the data. On a phone a finger alone cannot hold Ctrl or a second button, so the modes give it every drag; two fingers still pinch and pan. ButtonSize 44 makes the buttons as large as a fingertip. Here the select mode is on and a drag selected the points in its rectangle.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/interaction-phone-toolbar.png" alt="Zoom, pan and select buttons, for a phone">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/interaction-phone-toolbar.png) · source: [`Interaction.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Interaction.cs) → `Interaction.PhoneToolbar`</sub>

```cs
Axes2D axes = figure.AddAxes2D();
Scatter2D points = axes.Plot.Add.Scatter2D(SampleData.RandomNormal(1, 300), SampleData.RandomNormal(2, 300));
points.SelectionChanged += (s, e) => axes.Plot.Title(points.SelectedIndices.Count + " points selected");
AxesToolbar toolbar = AxesToolbar.AddTo(axes);
toolbar.ButtonSize = 44;

toolbar.Press(AxesToolbarButtons.Select);   // as a tap on the first button
Simulate.Drag(figure.Input, axes.GetPixel(-1.2, 1.5), axes.GetPixel(0.8, -0.5));   // a drag across the cloud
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

## Zoom one axis with the wheel

The wheel over the data area zooms both axes around the mouse; over an axis (its tick labels or its label) it zooms that axis only, as MATLAB and many plotting tools do, also a second Y axis on the right. PartAt tells which part of an axes is under a pixel: the data area, the tick labels or the label of an axis (and which axis), the title, or a margin. Here three notches over the left axis: only Y zoomed in.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/interaction-zoom-one-axis.png" alt="Zoom one axis with the wheel">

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
```

<a id="interaction-pan-one-axis"></a>

## Pan one axis

A pan (middle drag) begun over an axis, on its tick labels or its label, moves that axis only, along its own direction; begun in the data area it moves them all. Here a drag down and to the right from the left axis: only Y moved.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/interaction-pan-one-axis.png" alt="Pan one axis">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/interaction-pan-one-axis.png) · source: [`Interaction.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Interaction.cs) → `Interaction.PanOneAxis`</sub>

```cs
Axes2D axes = figure.AddAxes2D();
axes.Plot.Add.Signal(SampleData.Sin(200, amplitude: 3));
axes.Plot.Axes.Left.Label.Text = "amplitude";

var input = figure.Input;
Simulate.Move(input, new Pixel(1, 1));   // lays the figure out
Pixel from = new Pixel(axes.LastRect.Left + 32, axes.LastRect.Top + axes.LastRect.Height / 2);
input.Process(new MiddleMouseDown(from));
// down and to the right: only Y follows, the axis's own direction
for (int k = 1; k <= 10; k++) input.Process(new MouseMove(new Pixel(from.X + 15 * k, from.Y + 12 * k)));
input.Process(new MiddleMouseUp(new Pixel(from.X + 150, from.Y + 120)));
```

<a id="interaction-auto-scale-one-axis"></a>

## Autoscale one axis

A middle click (or the A key) over an axis, on its tick labels or its label, fits that axis only to the data; anywhere else it fits them all. Here both axes were zoomed in, then a middle click on the left axis: Y shows all the data again, X stays zoomed.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/interaction-auto-scale-one-axis.png" alt="Autoscale one axis">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/interaction-auto-scale-one-axis.png) · source: [`Interaction.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Interaction.cs) → `Interaction.AutoScaleOneAxis`</sub>

```cs
Axes2D axes = figure.AddAxes2D();
axes.Plot.Add.Signal(SampleData.Sin(200, amplitude: 3));
axes.Plot.Axes.Left.Label.Text = "amplitude";
axes.Plot.Axes.SetLimits(60, 110, 0.5, 2);

var input = figure.Input;
Simulate.Move(input, new Pixel(1, 1));   // lays the figure out
Pixel overLeftAxis = new Pixel(axes.LastRect.Left + 32, axes.LastRect.Top + axes.LastRect.Height / 2);
input.Process(new MiddleMouseDown(overLeftAxis));
input.Process(new MiddleMouseUp(overLeftAxis));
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

---

← [Polar axes](polar.md) · [Cookbook index](README.md) · [Selection and highlight](selection.md) →
