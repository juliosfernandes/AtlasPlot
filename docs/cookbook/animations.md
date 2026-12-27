[Home](../README.md) · [Getting started](../getting-started.md) · **[Cookbook](README.md)** · [Figures](../figures.md) · [Axes](../axes.md) · [Layout](../layout.md) · [Plottables](../plottables.md) · [Interaction](../interaction.md) · [Controls](../controls.md) · [Designer](../designer.md) · [Designer code](../writing-designer-code.md) · [Colors & themes](../colors-and-themes.md) · [Rendering & export](../rendering.md) · [Architecture](../architecture.md)

# Animations

An Animation is a timeline for a whole figure: the camera of any 3D axes, the limits of 2D axes, transforms, any value and code per frame. AnimationPlayer plays it on the figure, PlayerOverlay is its control bar over the figure, and Export writes the figure as a video.

Recipes on this page:

- [Animate a whole figure](#animations-whole-figure)
- [Two laps of Interlagos](#animations-interlagos)
- [Export the figure as a video](#animations-export-video)
- [Code before every frame, without a player](#animations-every-frame)
- [Draw a part of the data](#animations-part-of-the-data)

Every recipe starts from `var figure = new Figure();` and runs the code below. The figures on this page are rendered from exactly this code.

<a id="animations-whole-figure"></a>

## Animate a whole figure

One animation moves several axes together: the 3D camera turns, the 2D axes zoom in and a marker sweeps the profile. The player bar sits over the whole figure; here the player is paused at 6 s.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/animations-whole-figure.png" alt="Animate a whole figure">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/animations-whole-figure.png) · source: [`Animations.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Animations.cs) → `AnimationRecipes.WholeFigure`</sub>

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

<a id="animations-interlagos"></a>

## Two laps of Interlagos

A race car laps Interlagos while a 2D chart plots its speed live: one animation moves the car (OnFrame), the 3D camera (fixed on the first lap; on the second it closes in, follows the car with a target and goes back) and the chart's data. It ends as it starts, so it loops seamlessly. The animation above is the player's Export with the player bar drawn.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/animations-interlagos.gif" alt="Two laps of Interlagos">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/animations-interlagos.png) · [GIF](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/animations-interlagos.gif) · source: [`Animations.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Animations.cs) → `AnimationRecipes.Interlagos`</sub>

```cs
RaceCircuit circuit = RaceCircuit.Interlagos();
Axes2D chart = figure.AddAxes2D(new FigureRect(0, 0, 1, 0.3));
Axes3D track = figure.AddAxes3D(new FigureRect(0, 0.3, 1, 0.7));
Animation animation = SampleAnimations.InterlagosLaps(track, circuit);

// the speed over the last 30 s of the lap, rewritten every frame (the chart keeps the arrays)
double[] seconds = SampleData.Linspace(-30, 0, 151), speeds = new double[seconds.Length];
var line = chart.Plot.Add.ScatterLine(seconds, speeds);
line.LineWidth = 2;
var now = chart.Plot.Add.Marker(0, 0);
var label = chart.Plot.Add.Text("", -29, 345);
chart.Plot.Axes.SetLimits(-30, 0, 0, 380);
chart.Plot.XLabel("Time (s)");
chart.Plot.YLabel("km/h");

animation.OnFrame(t =>
{
    double lapTime = SampleAnimations.LapTime(circuit, t);
    for (int i = 0; i < seconds.Length; i++) speeds[i] = circuit.At(lapTime + seconds[i]).Speed;
    now.Y = speeds[speeds.Length - 1];
    label.LabelText = string.Format("Interlagos, lap {0}: {1:0} km/h", t < SampleAnimations.LapSeconds ? 1 : 2, now.Y);
});

var player = new AnimationPlayer(figure, animation) { FrameRate = 20, Loop = true };
figure.Add(new PlayerOverlay(player));
player.Seek(26);
```

<a id="animations-export-video"></a>

## Export the figure as a video

Export draws the whole figure at every frame and writes an MP4 or, as here, a GIF, by the file extension. The player bar is hidden unless includePlayerBar is true, as here: then every frame shows it playing, at that frame's time. The image is the last frame.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/animations-export-video.png" alt="Export the figure as a video">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/animations-export-video.png) · source: [`Animations.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Animations.cs) → `AnimationRecipes.ExportVideo`</sub>

```cs
Axes3D axes = figure.AddAxes3D();
axes.Plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 30, 30);

var animation = new Animation();
animation.Camera(axes).Add(0, new CameraPose(-60, 30)).Add(2, new CameraPose(30, 30));

var player = new AnimationPlayer(figure, animation) { FrameRate = 10 };
figure.Add(new PlayerOverlay(player));
player.ExportAsync(Path.Combine(Path.GetTempPath(), "turn.gif"), 320, 240, includePlayerBar: true).Wait();
player.Seek(2);
```

<a id="animations-every-frame"></a>

## Code before every frame, without a player

figure.OnEachFrame runs a function right before each frame a control draws, with the time in seconds; while it returns true the control keeps drawing. Here the view turns slowly, like a turntable, as long as the figure is shown. The image is the first frame (files are drawn without it).

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/animations-every-frame.png" alt="Code before every frame, without a player">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/animations-every-frame.png) · source: [`Animations.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Animations.cs) → `AnimationRecipes.EveryFrame`</sub>

```cs
Axes3D axes = figure.AddAxes3D();
axes.Plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 40, 40);

double start = double.NaN;
figure.OnEachFrame(time =>
{
    if (double.IsNaN(start)) start = time;
    axes.Plot.Camera.Azimuth = (float)(-60 + 20 * (time - start));   // 20 degrees a second
    return true;                                                     // keep the frames coming
});
```

<a id="animations-part-of-the-data"></a>

## Draw a part of the data

MinRenderIndex and MaxRenderIndex draw only some points of a 3D line or scatter, and MinRenderRow, MaxRenderRow, MinRenderColumn and MaxRenderColumn only a part of a surface's grid, without changing the data, as ScottPlot's signal plots do. A path grows up to where it is (a spiral up to its moving tip), a surface fills in row by row; the parts left out are not hit or selected, and the axes keep the limits of all the data, so they do not move.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/animations-part-of-the-data.gif" alt="Draw a part of the data">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/animations-part-of-the-data.png) · [GIF](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/animations-part-of-the-data.gif) · source: [`Animations.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Animations.cs) → `AnimationRecipes.PartOfTheData`</sub>

```cs
Axes3D axes = figure.AddAxes3D();
int n = 400;
double[] xs = new double[n], ys = new double[n], zs = new double[n];
for (int i = 0; i < n; i++)
{
    double t = i * 6 * Math.PI / (n - 1);
    xs[i] = Math.Cos(t) * (1 + t / 10);
    ys[i] = Math.Sin(t) * (1 + t / 10);
    zs[i] = t / 6;
}
var path = axes.Plot.Add.ScatterLine(xs, ys, zs);
path.LineWidth = 3;
var surface = axes.Plot.Add.Function((x, y) => -0.6 + 0.15 * Math.Sin(x * 2) * Math.Cos(y * 2), -3, 3, -3, 3, 40, 40);

var animation = new Animation { Duration = 4 };
animation.OnFrame(t =>
{
    double f = Math.Min(1, t / animation.Duration);
    path.MaxRenderIndex = (int)(f * (n - 1));   // the path up to where it is now
    surface.MaxRenderRow = (int)(f * 39);         // the surface filled in row by row
});
var player = new AnimationPlayer(figure, animation) { FrameRate = 15, Loop = true };
figure.Add(new PlayerOverlay(player));
player.Seek(2.6);
```

---

← [Hit tests](hit-tests.md) · [Cookbook index](README.md) · [Controls and clickable plottables](controls.md) →
