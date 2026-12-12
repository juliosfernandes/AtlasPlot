[Home](../README.md) · [Getting started](../getting-started.md) · **[Cookbook](README.md)** · [Figures](../figures.md) · [Axes](../axes.md) · [Layout](../layout.md) · [Plottables](../plottables.md) · [Interaction](../interaction.md) · [Colors & themes](../colors-and-themes.md) · [Rendering & export](../rendering.md) · [Architecture](../architecture.md)

# 3D: Moving and rotating

Transform places a plottable on the axes without touching its data: rotation, translation, scale and a pivot. Only a matrix changes, so large meshes can be moved every frame; parents make parts move with a body.

Recipes on this page:

- [Roll, pitch and yaw](#3d-transform-roll-pitch-yaw)
- [Parts that move with the body](#3d-transform-parts)
- [Poses along a trajectory](#3d-transform-trajectory)
- [Exaggerated height, true-shaped aircraft](#3d-transform-exaggerated-height)
- [Animation player](#3d-transform-player)
- [Player settings menu](#3d-transform-player-menu)

Every recipe starts from `var figure = new Figure();` and runs the code below. The figures on this page are rendered from exactly this code.

<a id="3d-transform-roll-pitch-yaw"></a>

## Roll, pitch and yaw

The same aircraft twice: in gray as its data is, in color with one Transform shared by every part (roll 30°, pitch −15°, yaw 35° about its center of gravity). The data is never rebuilt.

<img src="../images/cookbook/3d-transform-roll-pitch-yaw.png" alt="Roll, pitch and yaw">

<sub>[PNG](../images/cookbook/3d-transform-roll-pitch-yaw.png) · source: [`Transforms.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/Transforms.cs) → `Transforms.RollPitchYaw`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
AddAircraft(plot, new Transform3D(), Colors.Gray, 0.25f);

var attitude = new Transform3D { Pivot = new Coordinates3D(0, 0, 0) };   // center of gravity
attitude.SetRotation(30, -15, 35);   // degrees about X, Y, Z (positive pitch lowers the nose)
AddAircraft(plot, attitude, new Color(31, 119, 180), 1f);

Frame(plot, 2.6);
```

<a id="3d-transform-parts"></a>

## Parts that move with the body

The elevator has its own Transform, a rotation about its hinge, whose Parent is the aircraft's: turning the aircraft carries the deflected elevator along.

<img src="../images/cookbook/3d-transform-parts.png" alt="Parts that move with the body">

<sub>[PNG](../images/cookbook/3d-transform-parts.png) · source: [`Transforms.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/Transforms.cs) → `Transforms.Parts`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
var body = new Transform3D();
body.SetRotation(20, -10, 30);
List<ParametricSurface3D> parts = AddAircraft(plot, body, new Color(31, 119, 180), 1f);

ParametricSurface3D elevator = parts[parts.Count - 1];
elevator.SolidColor = new Color(255, 127, 14);
elevator.Transform = new Transform3D
{
    Parent = body,
    Pivot = new Coordinates3D(-1.45, 0, 0),   // hinge line, along Y
};
elevator.Transform.SetRotation(0, 25, 0);   // trailing edge (towards −X) up

Frame(plot, 2.6);
```

<a id="3d-transform-trajectory"></a>

## Poses along a trajectory

Six copies of the aircraft along a climbing turn: each Transform sets the position (Translation), the heading, the bank and the climb angle. In an animation, change one Transform and call Refresh on every frame.

<img src="../images/cookbook/3d-transform-trajectory.png" alt="Poses along a trajectory">

<sub>[PNG](../images/cookbook/3d-transform-trajectory.png) · source: [`Transforms.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/Transforms.cs) → `Transforms.Trajectory`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
ClimbingTurn(plot, false);
plot.Axes.SetLimits(-7, 7, -1.5, 12.5, -2, 6);
```

<a id="3d-transform-exaggerated-height"></a>

## Exaggerated height, true-shaped aircraft

AxisScale (1, 1, 3) stretches Z three times to show a gentle climb; with IgnoreAxisScale the aircraft keep their real proportions, whatever their attitude.

<img src="../images/cookbook/3d-transform-exaggerated-height.png" alt="Exaggerated height, true-shaped aircraft">

<sub>[PNG](../images/cookbook/3d-transform-exaggerated-height.png) · source: [`Transforms.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/Transforms.cs) → `Transforms.ExaggeratedHeight`</sub>

```cs
Plot plot = figure.AddAxes3D().Plot;
ClimbingTurn(plot, true);
plot.Axes.AxisScale = new Vector3(1, 1, 3);   // one unit of Z is three times as long
plot.Axes.SetLimits(-7, 7, -1.5, 12.5, -0.5, 4.5);
```

<a id="3d-transform-player"></a>

## Animation player

Animation keyframes for the aircraft and the camera, played by AnimationPlayer on the figure with a YouTube-like control bar (PlayerOverlay, a figure element). Pan, rotate and zoom keep working while it plays.

<img src="../images/cookbook/3d-transform-player.png" alt="Animation player">

<sub>[PNG](../images/cookbook/3d-transform-player.png) · source: [`Transforms.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/Transforms.cs) → `Transforms.Player`</sub>

```cs
Axes3D axes = figure.AddAxes3D();
Animations.Animation animation = SampleAnimations.AircraftFlight(axes);
var player = new Animations.AnimationPlayer(figure, animation);
figure.Add(new Animations.PlayerOverlay(player));   // over the whole figure
player.Seek(9);   // paused at 0:09: the bar stays visible
```

<a id="3d-transform-player-menu"></a>

## Player settings menu

ShowSettings adds a gear to the control bar; SettingsMenu lists its rows: choices (pages of options, like a combo box), on/off switches, buttons, submenus and separators, each of which can be disabled or hidden. Here speed and loop moved from the bar into the menu.

<img src="../images/cookbook/3d-transform-player-menu.png" alt="Player settings menu">

<sub>[PNG](../images/cookbook/3d-transform-player-menu.png) · source: [`Transforms.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook3D/Transforms.cs) → `Transforms.PlayerMenu`</sub>

```cs
Axes3D axes = figure.AddAxes3D();
Animations.Animation animation = SampleAnimations.AircraftFlight(axes);
var player = new Animations.AnimationPlayer(figure, animation);
var overlay = new Animations.PlayerOverlay(player)
{
    ShowSettings = true,   // the gear
    ShowSpeed = false,     // speed and loop are in the menu instead
    ShowLoop = false,
};
AtlasPlot.Plot3D.Plottables.Scatter3D path = axes.Plot.GetPlottables<AtlasPlot.Plot3D.Plottables.Scatter3D>().First();

overlay.SettingsMenu.Add(Animations.PlayerMenuItems.Speed(overlay, new double[] { 0.5, 1, 2, 4, 8, 16 }));
overlay.SettingsMenu.Add(Animations.PlayerMenuItems.Loop(player));
overlay.SettingsMenu.Add(new Animations.MenuToggle("Show trajectory", () => path.IsVisible, v => path.IsVisible = v));
overlay.SettingsMenu.Add(new Animations.MenuChoice("Camera", new[] { "Animation", "Free" }, 0, i => { }));
overlay.SettingsMenu.Add(new Animations.MenuSeparator());
overlay.SettingsMenu.Add(Animations.PlayerMenuItems.Export(overlay, "Export video…"));
overlay.SettingsMenu.Add(new Animations.MenuAction("Reset view", player.ResetCameraOffset) { IsEnabled = false });

figure.Add(overlay);
player.Seek(9);
overlay.OpenSettings();   // shown open for the picture; normally the gear opens it
```

---

← [3D: CFD and geometry](3d-cfd.md) · [Cookbook index](README.md) · [3D: Typed functions](3d-expression.md) →
