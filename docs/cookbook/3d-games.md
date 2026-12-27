[Home](../README.md) · [Getting started](../getting-started.md) · **[Cookbook](README.md)** · [Figures](../figures.md) · [Axes](../axes.md) · [Layout](../layout.md) · [Plottables](../plottables.md) · [Interaction](../interaction.md) · [Controls](../controls.md) · [Designer](../designer.md) · [Designer code](../writing-designer-code.md) · [Colors & themes](../colors-and-themes.md) · [Rendering & export](../rendering.md) · [Architecture](../architecture.md)

# 3D: Games

Small games made of plottables: a response for the mouse and touch, and a frame update (figure.FrameUpdates) for what moves between frames.

Recipes on this page:

- [Golf on a surface](#3d-games-golf)

Every recipe starts from `var figure = new Figure();` and runs the code below. The figures on this page are rendered from exactly this code.

<a id="3d-games-golf"></a>

## Golf on a surface

Press on the ball, pull back and let go: the ball rolls on the peaks surface, pulled by its slopes and slowed by friction, until it drops in the hole. Three holes. SurfaceGolf (in the cookbook's examples) is both the response that aims and the frame update that moves the ball. Left or one-finger drags elsewhere turn the view.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-games-golf.png" alt="Golf on a surface">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/3d-games-golf.png) · source: [`Games.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/Games.cs) → `Games.Golf`</sub>

```cs
Axes3D axes = figure.AddAxes3D();
var golf = new SurfaceGolf(axes, SampleData.Peaks);   // the course, the ball, the hole and the rules

var input = figure.Input;
input.Bindings.Unbind(Gesture.Drag(MouseButton.Left));                  // the left button aims at the ball...
input.Bindings.BindFirst(Gesture.Drag(MouseButton.Left), FigureIntent.Rotate);   // ...and turns the view elsewhere
input.Responses.Insert(0, golf);
figure.FrameUpdates.Add(golf);                         // the ball rolls between frames
```

---

← [3D: Typed functions](3d-expression.md) · [Cookbook index](README.md) · [Shapes](shapes.md) →
