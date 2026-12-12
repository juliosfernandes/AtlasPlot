[Home](../README.md) · [Getting started](../getting-started.md) · **[Cookbook](README.md)** · [Figures](../figures.md) · [Axes](../axes.md) · [Layout](../layout.md) · [Plottables](../plottables.md) · [Interaction](../interaction.md) · [Colors & themes](../colors-and-themes.md) · [Rendering & export](../rendering.md) · [Architecture](../architecture.md)

# Animations

An Animation is a timeline for a whole figure: the camera of any 3D axes, the limits of 2D axes, transforms, any value and code per frame. AnimationPlayer plays it on the figure, PlayerOverlay is its control bar over the figure, and Export writes the figure as a video.

Recipes on this page:

- [Animate a whole figure](#animations-whole-figure)
- [Export the figure as a video](#animations-export-video)

Every recipe starts from `var figure = new Figure();` and runs the code below. The figures on this page are rendered from exactly this code.

<a id="animations-whole-figure"></a>

## Animate a whole figure

One animation moves several axes together: the 3D camera turns, the 2D axes zoom in and a marker sweeps the profile. The player bar sits over the whole figure; here the player is paused at 6 s.

<img src="../images/cookbook/animations-whole-figure.png" alt="Animate a whole figure">

<sub>[PNG](../images/cookbook/animations-whole-figure.png) · source: [`Animations.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Animations.cs) → `AnimationRecipes.WholeFigure`</sub>

```cs
GridSpec grid = figure.Grid(1, 2);
Axes3D surface = figure.AddAxes3D(grid[0, 0]);
surface.Plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 40, 40);
Axes2D profile = figure.AddAxes2D(grid[0, 1]);
double[] xs = SampleData.Linspace(-3, 3, 121);
profile.Plot.Add.ScatterLine(xs, xs.Select(x => SampleData.Peaks(x, 0)).ToArray());
var marker = profile.Plot.Add.VerticalLine(-3);

var animation = new Animation();
animation.Camera(surface).Add(0, new CameraPose(-60, 30)).Add(10, new CameraPose(120, 20));
animation.Limits(profile).Add(0, new ScottPlot.AxisLimits(-3, 3, -7, 9)).Add(10, new ScottPlot.AxisLimits(-1.5, 1.5, -4, 9));
animation.Value(x => marker.X = x).Add(0, -3).Add(10, 3, Easing.Linear);

var player = new AnimationPlayer(figure, animation);
figure.Add(new PlayerOverlay(player));
player.Seek(6);
```

<a id="animations-export-video"></a>

## Export the figure as a video

Export draws the whole figure at every frame (the player bar hidden) and writes an MP4 or, as here, a GIF, by the file extension. The image is the last frame.

<img src="../images/cookbook/animations-export-video.png" alt="Export the figure as a video">

<sub>[PNG](../images/cookbook/animations-export-video.png) · source: [`Animations.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Animations.cs) → `AnimationRecipes.ExportVideo`</sub>

```cs
Axes3D axes = figure.AddAxes3D();
axes.Plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 30, 30);

var animation = new Animation();
animation.Camera(axes).Add(0, new CameraPose(-60, 30)).Add(2, new CameraPose(30, 30));

var player = new AnimationPlayer(figure, animation) { FrameRate = 10 };
player.Export(Path.Combine(Path.GetTempPath(), "turn.gif"), 320, 240);
player.Seek(2);
```

---

← [Hit tests](hit-tests.md) · [Cookbook index](README.md) · [3D: Quickstart](3d-quickstart.md) →
