# AtlasPlot

Scientific figures for .NET with any number of axes: 2D, 3D, polar and more, side by side, in grids, or drawn over one
another, in a single control, together with the buttons, panels and menus of your application.

In mathematics an *atlas* is a set of charts, the coordinate systems that together cover a space. An AtlasPlot figure is
the same idea: one figure, as many coordinate systems as you need.

**[Try it in your browser](https://juliosfernandes.github.io/AtlasPlot/)**: every cookbook recipe, interactive,
drawn by Skia in WebAssembly (the Blazor demo, published by the CI on every push to main).

## The model

AtlasPlot follows matplotlib's structure:

- A **Figure** is what a control shows. It owns the layout, the theme, mouse and keyboard input and the commands
  (autoscale, save image, context menu).
- A figure holds any number of **Axes**. Each has its own rectangle in the figure and z-order, its coordinate system
  (Cartesian 2D, polar, Cartesian 3D, ...), axis scales, limits or camera, and decorations.
- Each axes holds **plottables**: lines, scatters, surfaces, meshes, colorbars.

There is no separate 2D or 3D control: a 2D inset over a 3D view, or a 3D view inside a 2D plot, is just another axes
with a higher z-order.

## A GUI framework where the plot is a control

A figure can hold more than axes. Buttons, sliders, lists, grids, menus, a ribbon, panels and dialogs are elements of
the figure too, so one figure can be the whole window of an application.

<a href="docs/cookbook/applications.md#applications-whole-application"><img src="docs/images/cookbook/applications-whole-application.png" width="480" alt="A tool with a ribbon, a panel of settings, a plot and a status bar, all in one figure"></a>

<sub>[The code of this figure](docs/cookbook/applications.md#applications-whole-application)</sub>

Plots and controls that share one canvas do things that are hard to get from a plot control inside another toolkit:

- **They mix freely**: a slider over a 3D view, axes in a dialog or a scroll panel, a frosted glass panel over a plot.
- **One look**: `figure.Theme` gives the background, the axes and every control their colors and font.
- **One input**: every gesture and key, of a plot or a control, can be intercepted, cancelled or bound to something else in
  one place, and Tab goes from control to control.
- **The same everywhere**: the same code runs in Windows Forms, in a native window without it, in Avalonia and in the
  browser, and is saved to PNG, SVG and PDF, or to a video.

| For | There is |
|---|---|
| the shell of an application | ribbon, menu bar, title bar, status bar, floating windows, dialogs, toasts, tooltips |
| input | buttons, switches, radio buttons, combo boxes, sliders, knobs, numbers, text of one or many lines, dates, colors |
| data | lists, trees and grids that draw only the rows seen, progress bars, gauges |
| layout | a tree of panels (grid, dock, stack), docking, anchors, tables, insets, scrolling and folding panels |
| the code behind | commands shared by buttons, menus and shortcuts; data binding; themes; icons from SVG |

It is made for scientific and technical tools: measurement and data viewers, instrument panels, front ends of
simulations, laboratory software, also on .NET Framework 4.6.1. It is not the right choice for business forms or
document editors, nor for an application that must work with screen readers: they do not see the controls of a figure.

The controls that Avalonia has too are called as there, with the same properties and events, so a user interface can
move between the two ([Moving to Avalonia](docs/controls.md#moving-to-avalonia)).

Start with the [Applications](docs/cookbook/applications.md) recipes and the [Controls](docs/controls.md) guide.

## Projects

| Project | Contents | Depends on |
|---|---|---|
| `AtlasPlot` | figures, axes, 2D (ScottPlot) and 3D plotting, the controls, the Skia renderer (screen, PNG, SVG) | SkiaSharp, ScottPlot (`libs/`) |
| `AtlasPlot.OpenGL` | OpenGL drawing: 3D axes on the GPU, whole figures composited with Skia layers | |
| `AtlasPlot.WinForms` | the Windows Forms control | OpenTK.GLControl |
| `AtlasPlot.Native` | a window made with the Win32 API alone (no Windows Forms) | |
| `AtlasPlot.Avalonia` | the Avalonia control (Windows, Linux, macOS) | Avalonia 11 |
| `AtlasPlot.Blazor` | the Blazor component (WebAssembly, Skia in the browser) | SkiaSharp.Views.Blazor |
| `tests/AtlasPlot.Demo`, `tests/AtlasPlot.Avalonia.Demo`, `tests/AtlasPlot.Blazor.Demo` | demo applications: every recipe, interactive | |
| `tests/AtlasPlot.Cookbook` | the cookbook recipes (the code shown in the docs) | |
| `tests/AtlasPlot.RenderTests` | renders every recipe for the docs | SkiaSharp |
| `examples/*` | complete example programs shown in the docs | |

## Documentation

Start with the [documentation](docs/README.md): [Getting started](docs/getting-started.md), the
[Cookbook](docs/cookbook/README.md) (every recipe with its figure and code) and the guides.

<!-- cookbook:begin -->
253 recipes in 33 categories. Click a figure to see its code.

**[Quickstart](docs/cookbook/quickstart.md)**

<table>
<tr><td align="center" valign="top"><a href="docs/cookbook/quickstart.md#quickstart-empty-figure"><img src="docs/images/cookbook/quickstart-empty-figure.png" width="200" alt="An empty figure"><br><sub>An empty figure</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/quickstart.md#quickstart-one-axes"><img src="docs/images/cookbook/quickstart-one-axes.png" width="200" alt="One 2D axes"><br><sub>One 2D axes</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/quickstart.md#quickstart-save-to-file"><img src="docs/images/cookbook/quickstart-save-to-file.png" width="200" alt="Save to a file"><br><sub>Save to a file</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/quickstart.md#quickstart-save-one-axes"><img src="docs/images/cookbook/quickstart-save-one-axes.png" width="200" alt="Save one axes"><br><sub>Save one axes</sub></a></td></tr>
<tr><td align="center" valign="top"><a href="docs/cookbook/quickstart.md#quickstart-leave-elements-out"><img src="docs/images/cookbook/quickstart-leave-elements-out.png" width="200" alt="Leave elements out of the file"><br><sub>Leave elements out of the file</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/quickstart.md#quickstart-svg-text-as-paths"><img src="docs/images/cookbook/quickstart-svg-text-as-paths.png" width="200" alt="SVG text as outlines"><br><sub>SVG text as outlines</sub></a></td></tr>
</table>

**[Layout](docs/cookbook/layout.md)**

<table>
<tr><td align="center" valign="top"><a href="docs/cookbook/layout.md#layout-subplots"><img src="docs/images/cookbook/layout-subplots.png" width="200" alt="A grid of subplots"><br><sub>A grid of subplots</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/layout.md#layout-spans"><img src="docs/images/cookbook/layout-spans.png" width="200" alt="Cells that span rows or columns"><br><sub>Cells that span rows or columns</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/layout.md#layout-inset"><img src="docs/images/cookbook/layout-inset.png" width="200" alt="An inset"><br><sub>An inset</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/layout.md#layout-mixed3-d2-d"><img src="docs/images/cookbook/layout-mixed3-d2-d.png" width="200" alt="3D and 2D in one figure"><br><sub>3D and 2D in one figure</sub></a></td></tr>
<tr><td align="center" valign="top"><a href="docs/cookbook/layout.md#layout-insets-both-ways"><img src="docs/images/cookbook/layout-insets-both-ways.png" width="200" alt="Subplots and insets of every kind"><br><sub>Subplots and insets of every kind</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/layout.md#layout-shared-x"><img src="docs/images/cookbook/layout-shared-x.png" width="200" alt="Shared X axes"><br><sub>Shared X axes</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/layout.md#layout-shared-view"><img src="docs/images/cookbook/layout-shared-view.png" width="200" alt="Shared 3D view"><br><sub>Shared 3D view</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/layout.md#layout-free-rectangles"><img src="docs/images/cookbook/layout-free-rectangles.png" width="200" alt="Axes anywhere, in z-order"><br><sub>Axes anywhere, in z-order</sub></a></td></tr>
<tr><td align="center" valign="top"><a href="docs/cookbook/layout.md#layout-anchored-controls"><img src="docs/images/cookbook/layout-anchored-controls.png" width="200" alt="Anchored controls"><br><sub>Anchored controls</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/layout.md#layout-table-form"><img src="docs/images/cookbook/layout-table-form.png" width="200" alt="A table layout"><br><sub>A table layout</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/layout.md#layout-tree-of-panels"><img src="docs/images/cookbook/layout-tree-of-panels.png" width="200" alt="A tree of panels"><br><sub>A tree of panels</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/layout.md#layout-splitters"><img src="docs/images/cookbook/layout-splitters.png" width="200" alt="Panes resized with a GridSplitter"><br><sub>Panes resized with a GridSplitter</sub></a></td></tr>
<tr><td align="center" valign="top"><a href="docs/cookbook/layout.md#layout-docked"><img src="docs/images/cookbook/layout-docked.png" width="200" alt="Docked elements"><br><sub>Docked elements</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/layout.md#layout-two-yaxes"><img src="docs/images/cookbook/layout-two-yaxes.png" width="200" alt="Two Y axes with aligned grids"><br><sub>Two Y axes with aligned grids</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/layout.md#layout-two-yaxes-zoomed"><img src="docs/images/cookbook/layout-two-yaxes-zoomed.png" width="200" alt="Two Y axes after a zoom"><br><sub>Two Y axes after a zoom</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/layout.md#layout-two-yaxes-wheel"><img src="docs/images/cookbook/layout-two-yaxes-wheel.png" width="200" alt="Two Y axes after the wheel"><br><sub>Two Y axes after the wheel</sub></a></td></tr>
</table>

**[Polar axes](docs/cookbook/polar.md)**

<table>
<tr><td align="center" valign="top"><a href="docs/cookbook/polar.md#polar-rose"><img src="docs/images/cookbook/polar-rose.png" width="200" alt="A polar curve"><br><sub>A polar curve</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/polar.md#polar-side-by-side"><img src="docs/images/cookbook/polar-side-by-side.png" width="200" alt="Polar and Cartesian side by side"><br><sub>Polar and Cartesian side by side</sub></a></td></tr>
</table>

**[Mouse and keyboard](docs/cookbook/interaction.md)**

<table>
<tr><td align="center" valign="top"><a href="docs/cookbook/interaction.md#interaction-zoom-rectangle"><img src="docs/images/cookbook/interaction-zoom-rectangle.png" width="200" alt="Zoom rectangle"><br><sub>Zoom rectangle</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/interaction.md#interaction-zoomed-in"><img src="docs/images/cookbook/interaction-zoomed-in.png" width="200" alt="Zoomed to the rectangle"><br><sub>Zoomed to the rectangle</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/interaction.md#interaction-reset-rectangle"><img src="docs/images/cookbook/interaction-reset-rectangle.png" width="200" alt="Reset rectangle"><br><sub>Reset rectangle</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/interaction.md#interaction-selection-rectangle"><img src="docs/images/cookbook/interaction-selection-rectangle.png" width="200" alt="Selection rectangle"><br><sub>Selection rectangle</sub></a></td></tr>
<tr><td align="center" valign="top"><a href="docs/cookbook/interaction.md#interaction-zoom-rectangle3-d"><img src="docs/images/cookbook/interaction-zoom-rectangle3-d.png" width="200" alt="Zoom to a rectangle in 3D"><br><sub>Zoom to a rectangle in 3D</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/interaction.md#interaction-cancel-action"><img src="docs/images/cookbook/interaction-cancel-action.png" width="200" alt="Cancel an action"><br><sub>Cancel an action</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/interaction.md#interaction-replace-default-action"><img src="docs/images/cookbook/interaction-replace-default-action.png" width="200" alt="Replace what an intent does"><br><sub>Replace what an intent does</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/interaction.md#interaction-after-action"><img src="docs/images/cookbook/interaction-after-action.png" width="200" alt="React after an action"><br><sub>React after an action</sub></a></td></tr>
<tr><td align="center" valign="top"><a href="docs/cookbook/interaction.md#interaction-button-in-figure"><img src="docs/images/cookbook/interaction-button-in-figure.png" width="200" alt="A button in the figure"><br><sub>A button in the figure</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/interaction.md#interaction-new-intent"><img src="docs/images/cookbook/interaction-new-intent.png" width="200" alt="A new intent: a button in the axes"><br><sub>A new intent: a button in the axes</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/interaction.md#interaction-lock-view"><img src="docs/images/cookbook/interaction-lock-view.png" width="200" alt="An intent that cancels others"><br><sub>An intent that cancels others</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/interaction.md#interaction-list-bindings"><img src="docs/images/cookbook/interaction-list-bindings.png" width="200" alt="The gestures and their intents"><br><sub>The gestures and their intents</sub></a></td></tr>
<tr><td align="center" valign="top"><a href="docs/cookbook/interaction.md#interaction-phone-toolbar"><img src="docs/images/cookbook/interaction-phone-toolbar.png" width="200" alt="Zoom, pan and select buttons, for a phone"><br><sub>Zoom, pan and select buttons, for a phone</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/interaction.md#interaction-rebind"><img src="docs/images/cookbook/interaction-rebind.png" width="200" alt="Change which gesture does what"><br><sub>Change which gesture does what</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/interaction.md#interaction-measure-intent"><img src="docs/images/cookbook/interaction-measure-intent.png" width="200" alt="A drag intent of your own"><br><sub>A drag intent of your own</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/interaction.md#interaction-zoom-one-axis"><img src="docs/images/cookbook/interaction-zoom-one-axis.png" width="200" alt="Zoom one axis with the wheel"><br><sub>Zoom one axis with the wheel</sub></a></td></tr>
<tr><td align="center" valign="top"><a href="docs/cookbook/interaction.md#interaction-pan-one-axis"><img src="docs/images/cookbook/interaction-pan-one-axis.png" width="200" alt="Pan one axis"><br><sub>Pan one axis</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/interaction.md#interaction-auto-scale-one-axis"><img src="docs/images/cookbook/interaction-auto-scale-one-axis.png" width="200" alt="Autoscale one axis"><br><sub>Autoscale one axis</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/interaction.md#interaction-zoom-one-direction"><img src="docs/images/cookbook/interaction-zoom-one-direction.png" width="200" alt="Zoom in one direction"><br><sub>Zoom in one direction</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/interaction.md#interaction-disable-gestures"><img src="docs/images/cookbook/interaction-disable-gestures.png" width="200" alt="Turn gestures off in one axes"><br><sub>Turn gestures off in one axes</sub></a></td></tr>
</table>

**[Selection and highlight](docs/cookbook/selection.md)**

<table>
<tr><td align="center" valign="top"><a href="docs/cookbook/selection.md#selection-select-region"><img src="docs/images/cookbook/selection-select-region.png" width="200" alt="Select points with a rectangle"><br><sub>Select points with a rectangle</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/selection.md#selection-deselect-region"><img src="docs/images/cookbook/selection-deselect-region.png" width="200" alt="Deselect with a rectangle"><br><sub>Deselect with a rectangle</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/selection.md#selection-click-select"><img src="docs/images/cookbook/selection-click-select.png" width="200" alt="Click to select a point"><br><sub>Click to select a point</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/selection.md#selection-hover"><img src="docs/images/cookbook/selection-hover.png" width="200" alt="Highlight under the mouse"><br><sub>Highlight under the mouse</sub></a></td></tr>
<tr><td align="center" valign="top"><a href="docs/cookbook/selection.md#selection-only-capable-plottables"><img src="docs/images/cookbook/selection-only-capable-plottables.png" width="200" alt="ScottPlot plottables are not selectable"><br><sub>ScottPlot plottables are not selectable</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/selection.md#selection-select-region3-d"><img src="docs/images/cookbook/selection-select-region3-d.png" width="200" alt="Select points in 3D with a rectangle"><br><sub>Select points in 3D with a rectangle</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/selection.md#selection-hover3-d"><img src="docs/images/cookbook/selection-hover3-d.png" width="200" alt="Highlight in 3D"><br><sub>Highlight in 3D</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/selection.md#selection-delete-selected"><img src="docs/images/cookbook/selection-delete-selected.png" width="200" alt="Delete the selected points"><br><sub>Delete the selected points</sub></a></td></tr>
<tr><td align="center" valign="top"><a href="docs/cookbook/selection.md#selection-selection-preview"><img src="docs/images/cookbook/selection-selection-preview.png" width="200" alt="A preview while dragging"><br><sub>A preview while dragging</sub></a></td></tr>
</table>

**[Dragging](docs/cookbook/dragging.md)**

<table>
<tr><td align="center" valign="top"><a href="docs/cookbook/dragging.md#dragging-drag-point"><img src="docs/images/cookbook/dragging-drag-point.png" width="200" alt="Drag a point"><br><sub>Drag a point</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/dragging.md#dragging-drag-plottable"><img src="docs/images/cookbook/dragging-drag-plottable.png" width="200" alt="Drag the whole plottable"><br><sub>Drag the whole plottable</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/dragging.md#dragging-vertical-only"><img src="docs/images/cookbook/dragging-vertical-only.png" width="200" alt="Constrain a drag"><br><sub>Constrain a drag</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/dragging.md#dragging-constrain-with-keys"><img src="docs/images/cookbook/dragging-constrain-with-keys.png" width="200" alt="Drag the selection, Ctrl: vertical, Alt: horizontal"><br><sub>Drag the selection, Ctrl: vertical, Alt: horizontal</sub></a></td></tr>
<tr><td align="center" valign="top"><a href="docs/cookbook/dragging.md#dragging-drag-scott-plot-line"><img src="docs/images/cookbook/dragging-drag-scott-plot-line.png" width="200" alt="Drag a ScottPlot object"><br><sub>Drag a ScottPlot object</sub></a></td></tr>
</table>

**[Hit tests](docs/cookbook/hit-tests.md)**

<table>
<tr><td align="center" valign="top"><a href="docs/cookbook/hit-tests.md#hit-tests-plottable-parts"><img src="docs/images/cookbook/hit-tests-plottable-parts.png" width="200" alt="Drag the parts of a plottable"><br><sub>Drag the parts of a plottable</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/hit-tests.md#hit-tests-context-menu-for-item"><img src="docs/images/cookbook/hit-tests-context-menu-for-item.png" width="200" alt="A context menu for the item under the mouse"><br><sub>A context menu for the item under the mouse</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/hit-tests.md#hit-tests-click-hit"><img src="docs/images/cookbook/hit-tests-click-hit.png" width="200" alt="What a click hit, in 2D and 3D"><br><sub>What a click hit, in 2D and 3D</sub></a></td></tr>
</table>

**[Animations](docs/cookbook/animations.md)**

<table>
<tr><td align="center" valign="top"><a href="docs/cookbook/animations.md#animations-whole-figure"><img src="docs/images/cookbook/animations-whole-figure.png" width="200" alt="Animate a whole figure"><br><sub>Animate a whole figure</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/animations.md#animations-interlagos"><img src="docs/images/cookbook/animations-interlagos.gif" width="200" alt="Two laps of Interlagos"><br><sub>Two laps of Interlagos</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/animations.md#animations-export-video"><img src="docs/images/cookbook/animations-export-video.png" width="200" alt="Export the figure as a video"><br><sub>Export the figure as a video</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/animations.md#animations-every-frame"><img src="docs/images/cookbook/animations-every-frame.png" width="200" alt="Code before every frame, without a player"><br><sub>Code before every frame, without a player</sub></a></td></tr>
<tr><td align="center" valign="top"><a href="docs/cookbook/animations.md#animations-part-of-the-data"><img src="docs/images/cookbook/animations-part-of-the-data.gif" width="200" alt="Draw a part of the data"><br><sub>Draw a part of the data</sub></a></td></tr>
</table>

**[Controls and clickable plottables](docs/cookbook/controls.md)**

<table>
<tr><td align="center" valign="top"><a href="docs/cookbook/controls.md#controls-button-styles"><img src="docs/images/cookbook/controls-button-styles.png" width="200" alt="Button styles"><br><sub>Button styles</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/controls.md#controls-button-on-data"><img src="docs/images/cookbook/controls-button-on-data.png" width="200" alt="A button on the data"><br><sub>A button on the data</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/controls.md#controls-clickable3-d"><img src="docs/images/cookbook/controls-clickable3-d.png" width="200" alt="Clickable 3D objects"><br><sub>Clickable 3D objects</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/controls.md#controls-push-button-and-switch"><img src="docs/images/cookbook/controls-push-button-and-switch.png" width="200" alt="A 3D push button and switch"><br><sub>A 3D push button and switch</sub></a></td></tr>
<tr><td align="center" valign="top"><a href="docs/cookbook/controls.md#controls-toggle-styles"><img src="docs/images/cookbook/controls-toggle-styles.png" width="200" alt="Toggle styles"><br><sub>Toggle styles</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/controls.md#controls-check-boxes-and-radio-buttons"><img src="docs/images/cookbook/controls-check-boxes-and-radio-buttons.png" width="200" alt="Check boxes and radio buttons"><br><sub>Check boxes and radio buttons</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/controls.md#controls-sliders"><img src="docs/images/cookbook/controls-sliders.png" width="200" alt="Sliders"><br><sub>Sliders</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/controls.md#controls-drawn-context-menu"><img src="docs/images/cookbook/controls-drawn-context-menu.png" width="200" alt="A drawn context menu"><br><sub>A drawn context menu</sub></a></td></tr>
<tr><td align="center" valign="top"><a href="docs/cookbook/controls.md#controls-menu-bar-and-dropdown"><img src="docs/images/cookbook/controls-menu-bar-and-dropdown.png" width="200" alt="A menu bar and a dropdown"><br><sub>A menu bar and a dropdown</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/controls.md#controls-menu-bars-on-sides"><img src="docs/images/cookbook/controls-menu-bars-on-sides.png" width="200" alt="Menu bars on any side"><br><sub>Menu bars on any side</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/controls.md#controls-settings-panel"><img src="docs/images/cookbook/controls-settings-panel.png" width="200" alt="A settings panel on hover"><br><sub>A settings panel on hover</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/controls.md#controls-panel-styles"><img src="docs/images/cookbook/controls-panel-styles.png" width="200" alt="Panel styles"><br><sub>Panel styles</sub></a></td></tr>
<tr><td align="center" valign="top"><a href="docs/cookbook/controls.md#controls-frosted-glass"><img src="docs/images/cookbook/controls-frosted-glass.png" width="200" alt="Frosted glass"><br><sub>Frosted glass</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/controls.md#controls-interactive-legend"><img src="docs/images/cookbook/controls-interactive-legend.png" width="200" alt="An interactive legend"><br><sub>An interactive legend</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/controls.md#controls-long-list"><img src="docs/images/cookbook/controls-long-list.png" width="200" alt="A long list"><br><sub>A long list</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/controls.md#controls-figure-tree"><img src="docs/images/cookbook/controls-figure-tree.png" width="200" alt="The figure as a tree"><br><sub>The figure as a tree</sub></a></td></tr>
<tr><td align="center" valign="top"><a href="docs/cookbook/controls.md#controls-file-explorer"><img src="docs/images/cookbook/controls-file-explorer.png" width="200" alt="A file explorer"><br><sub>A file explorer</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/controls.md#controls-resize-columns"><img src="docs/images/cookbook/controls-resize-columns.png" width="200" alt="Resize the columns"><br><sub>Resize the columns</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/controls.md#controls-choices"><img src="docs/images/cookbook/controls-choices.png" width="200" alt="Choices: segmented, combo box, radio"><br><sub>Choices: segmented, combo box, radio</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/controls.md#controls-tooltips-range-number"><img src="docs/images/cookbook/controls-tooltips-range-number.png" width="200" alt="Tooltips, a range and a number"><br><sub>Tooltips, a range and a number</sub></a></td></tr>
<tr><td align="center" valign="top"><a href="docs/cookbook/controls.md#controls-panel-tabs"><img src="docs/images/cookbook/controls-panel-tabs.png" width="200" alt="Tabs in a panel"><br><sub>Tabs in a panel</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/controls.md#controls-color-picker-recipe"><img src="docs/images/cookbook/controls-color-picker-recipe.png" width="200" alt="A color picker"><br><sub>A color picker</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/controls.md#controls-text-fields"><img src="docs/images/cookbook/controls-text-fields.png" width="200" alt="Text fields"><br><sub>Text fields</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/controls.md#controls-progress"><img src="docs/images/cookbook/controls-progress.png" width="200" alt="Progress"><br><sub>Progress</sub></a></td></tr>
<tr><td align="center" valign="top"><a href="docs/cookbook/controls.md#controls-color-panel-recipe"><img src="docs/images/cookbook/controls-color-panel-recipe.png" width="200" alt="A color panel"><br><sub>A color panel</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/controls.md#controls-dark-theme"><img src="docs/images/cookbook/controls-dark-theme.png" width="200" alt="A dark theme and tooltips"><br><sub>A dark theme and tooltips</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/controls.md#controls-title-bar-recipe"><img src="docs/images/cookbook/controls-title-bar-recipe.png" width="200" alt="A title bar"><br><sub>A title bar</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/controls.md#controls-own-control"><img src="docs/images/cookbook/controls-own-control.png" width="200" alt="A control of your own"><br><sub>A control of your own</sub></a></td></tr>
<tr><td align="center" valign="top"><a href="docs/cookbook/controls.md#controls-knobs-and-gauges"><img src="docs/images/cookbook/controls-knobs-and-gauges.png" width="200" alt="Knobs and gauges"><br><sub>Knobs and gauges</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/controls.md#controls-search-box-recipe"><img src="docs/images/cookbook/controls-search-box-recipe.png" width="200" alt="A search box"><br><sub>A search box</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/controls.md#controls-chips-recipe"><img src="docs/images/cookbook/controls-chips-recipe.png" width="200" alt="Chips"><br><sub>Chips</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/controls.md#controls-date-picker-recipe"><img src="docs/images/cookbook/controls-date-picker-recipe.png" width="200" alt="A date picker"><br><sub>A date picker</sub></a></td></tr>
<tr><td align="center" valign="top"><a href="docs/cookbook/controls.md#controls-data-grid-recipe"><img src="docs/images/cookbook/controls-data-grid-recipe.png" width="200" alt="An editable grid"><br><sub>An editable grid</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/controls.md#controls-view-cube-recipe"><img src="docs/images/cookbook/controls-view-cube-recipe.png" width="200" alt="A view cube"><br><sub>A view cube</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/controls.md#controls-navigation-pad-recipe"><img src="docs/images/cookbook/controls-navigation-pad-recipe.png" width="200" alt="A navigation pad"><br><sub>A navigation pad</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/controls.md#controls-overview-navigator-recipe"><img src="docs/images/cookbook/controls-overview-navigator-recipe.png" width="200" alt="An overview navigator"><br><sub>An overview navigator</sub></a></td></tr>
<tr><td align="center" valign="top"><a href="docs/cookbook/controls.md#controls-status-bar-recipe"><img src="docs/images/cookbook/controls-status-bar-recipe.png" width="200" alt="A status bar"><br><sub>A status bar</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/controls.md#controls-color-range"><img src="docs/images/cookbook/controls-color-range.png" width="200" alt="Color range and colormaps"><br><sub>Color range and colormaps</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/controls.md#controls-legend-view-recipe"><img src="docs/images/cookbook/controls-legend-view-recipe.png" width="200" alt="A legend view"><br><sub>A legend view</sub></a></td></tr>
</table>

**[Containers](docs/cookbook/containers.md)**

<table>
<tr><td align="center" valign="top"><a href="docs/cookbook/containers.md#containers-scroll-panel-recipe"><img src="docs/images/cookbook/containers-scroll-panel-recipe.png" width="200" alt="A scroll panel"><br><sub>A scroll panel</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/containers.md#containers-expanders"><img src="docs/images/cookbook/containers-expanders.png" width="200" alt="Group boxes and expanders"><br><sub>Group boxes and expanders</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/containers.md#containers-floating-windows"><img src="docs/images/cookbook/containers-floating-windows.png" width="200" alt="Floating windows"><br><sub>Floating windows</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/containers.md#containers-dialog-recipe"><img src="docs/images/cookbook/containers-dialog-recipe.png" width="200" alt="A dialog"><br><sub>A dialog</sub></a></td></tr>
<tr><td align="center" valign="top"><a href="docs/cookbook/containers.md#containers-dropdowns-in-dialog"><img src="docs/images/cookbook/containers-dropdowns-in-dialog.png" width="200" alt="Dropdowns in a dialog"><br><sub>Dropdowns in a dialog</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/containers.md#containers-axes-in-dialog"><img src="docs/images/cookbook/containers-axes-in-dialog.png" width="200" alt="Axes in a dialog"><br><sub>Axes in a dialog</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/containers.md#containers-axes-in-scroll-panel"><img src="docs/images/cookbook/containers-axes-in-scroll-panel.png" width="200" alt="Axes in a scroll panel"><br><sub>Axes in a scroll panel</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/containers.md#containers-toasts-recipe"><img src="docs/images/cookbook/containers-toasts-recipe.png" width="200" alt="Toasts"><br><sub>Toasts</sub></a></td></tr>
</table>

**[3D: Quickstart](docs/cookbook/3d-quickstart.md)**

<table>
<tr><td align="center" valign="top"><a href="docs/cookbook/3d-quickstart.md#3d-quickstart-surface-from-function"><img src="docs/images/cookbook/3d-quickstart-surface-from-function.png" width="200" alt="Surface from a function"><br><sub>Surface from a function</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/3d-quickstart.md#3d-quickstart-line"><img src="docs/images/cookbook/3d-quickstart-line.png" width="200" alt="3D line"><br><sub>3D line</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/3d-quickstart.md#3d-quickstart-point-cloud"><img src="docs/images/cookbook/3d-quickstart-point-cloud.png" width="200" alt="Point cloud"><br><sub>Point cloud</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/3d-quickstart.md#3d-quickstart-combined"><img src="docs/images/cookbook/3d-quickstart-combined.png" width="200" alt="Several plottables, labels and a legend"><br><sub>Several plottables, labels and a legend</sub></a></td></tr>
</table>

**[3D: Surfaces z = f(x, y)](docs/cookbook/3d-surfaces.md)**

<table>
<tr><td align="center" valign="top"><a href="docs/cookbook/3d-surfaces.md#3d-surfaces-colormap"><img src="docs/images/cookbook/3d-surfaces-colormap.png" width="200" alt="Colormap"><br><sub>Colormap</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/3d-surfaces.md#3d-surfaces-jet-with-edges"><img src="docs/images/cookbook/3d-surfaces-jet-with-edges.png" width="200" alt="Jet with edges"><br><sub>Jet with edges</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/3d-surfaces.md#3d-surfaces-solid-color"><img src="docs/images/cookbook/3d-surfaces-solid-color.png" width="200" alt="Solid color"><br><sub>Solid color</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/3d-surfaces.md#3d-surfaces-explicit-grid"><img src="docs/images/cookbook/3d-surfaces-explicit-grid.png" width="200" alt="Explicit grid"><br><sub>Explicit grid</sub></a></td></tr>
<tr><td align="center" valign="top"><a href="docs/cookbook/3d-surfaces.md#3d-surfaces-markers"><img src="docs/images/cookbook/3d-surfaces-markers.png" width="200" alt="Markers on the nodes"><br><sub>Markers on the nodes</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/3d-surfaces.md#3d-surfaces-transparency"><img src="docs/images/cookbook/3d-surfaces-transparency.png" width="200" alt="Transparency"><br><sub>Transparency</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/3d-surfaces.md#3d-surfaces-colormap-range"><img src="docs/images/cookbook/3d-surfaces-colormap-range.png" width="200" alt="Fixed colormap range"><br><sub>Fixed colormap range</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/3d-surfaces.md#3d-surfaces-holes"><img src="docs/images/cookbook/3d-surfaces-holes.png" width="200" alt="Holes with NaN"><br><sub>Holes with NaN</sub></a></td></tr>
</table>

**[3D: Parametric surfaces](docs/cookbook/3d-parametric.md)**

<table>
<tr><td align="center" valign="top"><a href="docs/cookbook/3d-parametric.md#3d-parametric-sphere"><img src="docs/images/cookbook/3d-parametric-sphere.png" width="200" alt="Sphere"><br><sub>Sphere</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/3d-parametric.md#3d-parametric-torus"><img src="docs/images/cookbook/3d-parametric-torus.png" width="200" alt="Torus"><br><sub>Torus</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/3d-parametric.md#3d-parametric-mobius"><img src="docs/images/cookbook/3d-parametric-mobius.png" width="200" alt="Möbius strip"><br><sub>Möbius strip</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/3d-parametric.md#3d-parametric-color-values"><img src="docs/images/cookbook/3d-parametric-color-values.png" width="200" alt="Color by a scalar"><br><sub>Color by a scalar</sub></a></td></tr>
<tr><td align="center" valign="top"><a href="docs/cookbook/3d-parametric.md#3d-parametric-teapot"><img src="docs/images/cookbook/3d-parametric-teapot.png" width="200" alt="Utah teapot"><br><sub>Utah teapot</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/3d-parametric.md#3d-parametric-vase"><img src="docs/images/cookbook/3d-parametric-vase.png" width="200" alt="Vase (surface of revolution with Shapes.Revolve)"><br><sub>Vase (surface of revolution with Shapes.Revolve)</sub></a></td></tr>
</table>

**[3D: Triangle meshes](docs/cookbook/3d-trisurface.md)**

<table>
<tr><td align="center" valign="top"><a href="docs/cookbook/3d-trisurface.md#3d-trisurface-scattered-measurements"><img src="docs/images/cookbook/3d-trisurface-scattered-measurements.png" width="200" alt="Scattered measurements + Delaunay"><br><sub>Scattered measurements + Delaunay</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/3d-trisurface.md#3d-trisurface-explicit-triangles"><img src="docs/images/cookbook/3d-trisurface-explicit-triangles.png" width="200" alt="Explicit triangles"><br><sub>Explicit triangles</sub></a></td></tr>
</table>

**[3D: Points and lines](docs/cookbook/3d-scatter.md)**

<table>
<tr><td align="center" valign="top"><a href="docs/cookbook/3d-scatter.md#3d-scatter-marker-shapes"><img src="docs/images/cookbook/3d-scatter-marker-shapes.png" width="200" alt="Marker shapes"><br><sub>Marker shapes</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/3d-scatter.md#3d-scatter-lorenz"><img src="docs/images/cookbook/3d-scatter-lorenz.png" width="200" alt="Line colored by time: the Lorenz attractor"><br><sub>Line colored by time: the Lorenz attractor</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/3d-scatter.md#3d-scatter-two-clusters"><img src="docs/images/cookbook/3d-scatter-two-clusters.png" width="200" alt="Two clouds with a legend"><br><sub>Two clouds with a legend</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/3d-scatter.md#3d-scatter-markers-on-top"><img src="docs/images/cookbook/3d-scatter-markers-on-top.png" width="200" alt="Markers always visible: ZOrder"><br><sub>Markers always visible: ZOrder</sub></a></td></tr>
</table>

**[3D: Points: grid, Delaunay or line](docs/cookbook/3d-auto.md)**

<table>
<tr><td align="center" valign="top"><a href="docs/cookbook/3d-auto.md#3d-auto-grid"><img src="docs/images/cookbook/3d-auto-grid.png" width="200" alt="Points that form a grid"><br><sub>Points that form a grid</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/3d-auto.md#3d-auto-scattered"><img src="docs/images/cookbook/3d-auto-scattered.png" width="200" alt="Scattered measurements"><br><sub>Scattered measurements</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/3d-auto.md#3d-auto-incomplete-grid"><img src="docs/images/cookbook/3d-auto-incomplete-grid.png" width="200" alt="A grid with missing points"><br><sub>A grid with missing points</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/3d-auto.md#3d-auto-trajectory"><img src="docs/images/cookbook/3d-auto-trajectory.png" width="200" alt="A trajectory"><br><sub>A trajectory</sub></a></td></tr>
</table>

**[3D: Axes, ticks and grids](docs/cookbook/3d-axes.md)**

<table>
<tr><td align="center" valign="top"><a href="docs/cookbook/3d-axes.md#3d-axes-matlab-style"><img src="docs/images/cookbook/3d-axes-matlab-style.png" width="200" alt="MATLAB style"><br><sub>MATLAB style</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/3d-axes.md#3d-axes-matplotlib-style"><img src="docs/images/cookbook/3d-axes-matplotlib-style.png" width="200" alt="matplotlib style"><br><sub>matplotlib style</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/3d-axes.md#3d-axes-minor-ticks-and-grid"><img src="docs/images/cookbook/3d-axes-minor-ticks-and-grid.png" width="200" alt="Minor ticks and minor grid"><br><sub>Minor ticks and minor grid</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/3d-axes.md#3d-axes-ticks-in-dashed-grid"><img src="docs/images/cookbook/3d-axes-ticks-in-dashed-grid.png" width="200" alt="Long inward ticks, dashed grid"><br><sub>Long inward ticks, dashed grid</sub></a></td></tr>
<tr><td align="center" valign="top"><a href="docs/cookbook/3d-axes.md#3d-axes-full-box"><img src="docs/images/cookbook/3d-axes-full-box.png" width="200" alt="Full box, ticks on both sides"><br><sub>Full box, ticks on both sides</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/3d-axes.md#3d-axes-selective-grid"><img src="docs/images/cookbook/3d-axes-selective-grid.png" width="200" alt="Grid on some axes only"><br><sub>Grid on some axes only</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/3d-axes.md#3d-axes-limits-and-labels"><img src="docs/images/cookbook/3d-axes-limits-and-labels.png" width="200" alt="Limits and labels"><br><sub>Limits and labels</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/3d-axes.md#3d-axes-equal-scale"><img src="docs/images/cookbook/3d-axes-equal-scale.png" width="200" alt="Equal scale"><br><sub>Equal scale</sub></a></td></tr>
<tr><td align="center" valign="top"><a href="docs/cookbook/3d-axes.md#3d-axes-frameless"><img src="docs/images/cookbook/3d-axes-frameless.png" width="200" alt="No axes"><br><sub>No axes</sub></a></td></tr>
</table>

**[3D: Camera and views](docs/cookbook/3d-camera.md)**

<table>
<tr><td align="center" valign="top"><a href="docs/cookbook/3d-camera.md#3d-camera-top-view"><img src="docs/images/cookbook/3d-camera-top-view.png" width="200" alt="Top view (XY)"><br><sub>Top view (XY)</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/3d-camera.md#3d-camera-side-view"><img src="docs/images/cookbook/3d-camera-side-view.png" width="200" alt="Side view (XZ)"><br><sub>Side view (XZ)</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/3d-camera.md#3d-camera-from-below"><img src="docs/images/cookbook/3d-camera-from-below.png" width="200" alt="Octant (azimuth and elevation)"><br><sub>Octant (azimuth and elevation)</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/3d-camera.md#3d-camera-perspective"><img src="docs/images/cookbook/3d-camera-perspective.png" width="200" alt="Perspective"><br><sub>Perspective</sub></a></td></tr>
<tr><td align="center" valign="top"><a href="docs/cookbook/3d-camera.md#3d-camera-snap-rotation"><img src="docs/images/cookbook/3d-camera-snap-rotation.png" width="200" alt="Snap the rotation to 15° steps"><br><sub>Snap the rotation to 15° steps</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/3d-camera.md#3d-camera-cube-box"><img src="docs/images/cookbook/3d-camera-cube-box.png" width="200" alt="Cubic box"><br><sub>Cubic box</sub></a></td></tr>
</table>

**[3D: Lighting](docs/cookbook/3d-lighting.md)**

<table>
<tr><td align="center" valign="top"><a href="docs/cookbook/3d-lighting.md#3d-lighting-default"><img src="docs/images/cookbook/3d-lighting-default.png" width="200" alt="Default light (camlight right)"><br><sub>Default light (camlight right)</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/3d-lighting.md#3d-lighting-headlight"><img src="docs/images/cookbook/3d-lighting-headlight.png" width="200" alt="Headlight"><br><sub>Headlight</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/3d-lighting.md#3d-lighting-grazing"><img src="docs/images/cookbook/3d-lighting-grazing.png" width="200" alt="Grazing light"><br><sub>Grazing light</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/3d-lighting.md#3d-lighting-fixed-in-scene"><img src="docs/images/cookbook/3d-lighting-fixed-in-scene.png" width="200" alt="Light fixed in the scene"><br><sub>Light fixed in the scene</sub></a></td></tr>
<tr><td align="center" valign="top"><a href="docs/cookbook/3d-lighting.md#3d-lighting-ambient"><img src="docs/images/cookbook/3d-lighting-ambient.png" width="200" alt="Ambient light"><br><sub>Ambient light</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/3d-lighting.md#3d-lighting-unlit"><img src="docs/images/cookbook/3d-lighting-unlit.png" width="200" alt="Unlit"><br><sub>Unlit</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/3d-lighting.md#3d-lighting-colormap-lit-vs-unlit"><img src="docs/images/cookbook/3d-lighting-colormap-lit-vs-unlit.png" width="200" alt="Colormap with and without light"><br><sub>Colormap with and without light</sub></a></td></tr>
</table>

**[3D: Text](docs/cookbook/3d-text.md)**

<table>
<tr><td align="center" valign="top"><a href="docs/cookbook/3d-text.md#3d-text-annotations"><img src="docs/images/cookbook/3d-text-annotations.png" width="200" alt="Title and corner annotations"><br><sub>Title and corner annotations</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/3d-text.md#3d-text-point-labels"><img src="docs/images/cookbook/3d-text-point-labels.png" width="200" alt="Labels on 3D points"><br><sub>Labels on 3D points</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/3d-text.md#3d-text-plane-text"><img src="docs/images/cookbook/3d-text-plane-text.png" width="200" alt="Text on 3D planes"><br><sub>Text on 3D planes</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/3d-text.md#3d-text-multi-line"><img src="docs/images/cookbook/3d-text-multi-line.png" width="200" alt="Multi-line text"><br><sub>Multi-line text</sub></a></td></tr>
</table>

**[3D: Legend and colorbar](docs/cookbook/3d-legend-colorbar.md)**

<table>
<tr><td align="center" valign="top"><a href="docs/cookbook/3d-legend-colorbar.md#3d-legend-colorbar-legend"><img src="docs/images/cookbook/3d-legend-colorbar-legend.png" width="200" alt="Legend"><br><sub>Legend</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/3d-legend-colorbar.md#3d-legend-colorbar-colorbar"><img src="docs/images/cookbook/3d-legend-colorbar-colorbar.png" width="200" alt="Colorbar with a title"><br><sub>Colorbar with a title</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/3d-legend-colorbar.md#3d-legend-colorbar-colorbar-for-line"><img src="docs/images/cookbook/3d-legend-colorbar-colorbar-for-line.png" width="200" alt="Colorbar for a line"><br><sub>Colorbar for a line</sub></a></td></tr>
</table>

**[3D: Colormaps and palettes](docs/cookbook/3d-colors.md)**

<table>
<tr><td align="center" valign="top"><a href="docs/cookbook/3d-colors.md#3d-colors-sequential"><img src="docs/images/cookbook/3d-colors-sequential.png" width="200" alt="Sequential colormaps"><br><sub>Sequential colormaps</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/3d-colors.md#3d-colors-diverging-and-others"><img src="docs/images/cookbook/3d-colors-diverging-and-others.png" width="200" alt="Diverging, cyclic and rainbow colormaps"><br><sub>Diverging, cyclic and rainbow colormaps</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/3d-colors.md#3d-colors-diverging"><img src="docs/images/cookbook/3d-colors-diverging.png" width="200" alt="Diverging colormap with a centered range"><br><sub>Diverging colormap with a centered range</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/3d-colors.md#3d-colors-reversed-colormap"><img src="docs/images/cookbook/3d-colors-reversed-colormap.png" width="200" alt="Reversed colormap"><br><sub>Reversed colormap</sub></a></td></tr>
<tr><td align="center" valign="top"><a href="docs/cookbook/3d-colors.md#3d-colors-custom-stepped"><img src="docs/images/cookbook/3d-colors-custom-stepped.png" width="200" alt="Custom colormap with hard steps"><br><sub>Custom colormap with hard steps</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/3d-colors.md#3d-colors-all-palettes"><img src="docs/images/cookbook/3d-colors-all-palettes.png" width="200" alt="Palettes"><br><sub>Palettes</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/3d-colors.md#3d-colors-using-apalette"><img src="docs/images/cookbook/3d-colors-using-apalette.png" width="200" alt="Choosing the palette of new plottables"><br><sub>Choosing the palette of new plottables</sub></a></td></tr>
</table>

**[3D: Custom plottables](docs/cookbook/3d-custom.md)**

<table>
<tr><td align="center" valign="top"><a href="docs/cookbook/3d-custom.md#3d-custom-wire-field"><img src="docs/images/cookbook/3d-custom-wire-field.png" width="200" alt="Quiver3D: magnetic field of a wire"><br><sub>Quiver3D: magnetic field of a wire</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/3d-custom.md#3d-custom-field-pixels"><img src="docs/images/cookbook/3d-custom-field-pixels.png" width="200" alt="Field of a wire: arrows in pixels"><br><sub>Field of a wire: arrows in pixels</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/3d-custom.md#3d-custom-field-data"><img src="docs/images/cookbook/3d-custom-field-data.png" width="200" alt="Field of a wire: arrows in model units"><br><sub>Field of a wire: arrows in model units</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/3d-custom.md#3d-custom-bubbles"><img src="docs/images/cookbook/3d-custom-bubbles.png" width="200" alt="5D bubbles: x, y, z, color and size"><br><sub>5D bubbles: x, y, z, color and size</sub></a></td></tr>
<tr><td align="center" valign="top"><a href="docs/cookbook/3d-custom.md#3d-custom-field-pixels-by-magnitude"><img src="docs/images/cookbook/3d-custom-field-pixels-by-magnitude.png" width="200" alt="Field of a wire: pixels proportional to |B|"><br><sub>Field of a wire: pixels proportional to |B|</sub></a></td></tr>
</table>

**[3D: Mouse and keyboard](docs/cookbook/3d-interaction.md)**

<table>
<tr><td align="center" valign="top"><a href="docs/cookbook/3d-interaction.md#3d-interaction-left-button-rotates"><img src="docs/images/cookbook/3d-interaction-left-button-rotates.png" width="200" alt="Rotate with the left button"><br><sub>Rotate with the left button</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/3d-interaction.md#3d-interaction-click-to-select"><img src="docs/images/cookbook/3d-interaction-click-to-select.png" width="200" alt="Click to select"><br><sub>Click to select</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/3d-interaction.md#3d-interaction-lock-rotation"><img src="docs/images/cookbook/3d-interaction-lock-rotation.png" width="200" alt="Lock the rotation"><br><sub>Lock the rotation</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/3d-interaction.md#3d-interaction-xyprobe"><img src="docs/images/cookbook/3d-interaction-xyprobe.png" width="200" alt="Probe the surface from the XY plane"><br><sub>Probe the surface from the XY plane</sub></a></td></tr>
<tr><td align="center" valign="top"><a href="docs/cookbook/3d-interaction.md#3d-interaction-click-to-mark"><img src="docs/images/cookbook/3d-interaction-click-to-mark.png" width="200" alt="Your own response: click to mark a point"><br><sub>Your own response: click to mark a point</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/3d-interaction.md#3d-interaction-vertex-z"><img src="docs/images/cookbook/3d-interaction-vertex-z.png" width="200" alt="Drag a vertex up and down"><br><sub>Drag a vertex up and down</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/3d-interaction.md#3d-interaction-move-objects"><img src="docs/images/cookbook/3d-interaction-move-objects.png" width="200" alt="Move objects"><br><sub>Move objects</sub></a></td></tr>
</table>

**[3D: Geometry](docs/cookbook/3d-geometry.md)**

<table>
<tr><td align="center" valign="top"><a href="docs/cookbook/3d-geometry.md#3d-geometry-stl-model"><img src="docs/images/cookbook/3d-geometry-stl-model.png" width="200" alt="Models from STL files"><br><sub>Models from STL files</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/3d-geometry.md#3d-geometry-slope-colors"><img src="docs/images/cookbook/3d-geometry-slope-colors.png" width="200" alt="Ground colored by its slope"><br><sub>Ground colored by its slope</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/3d-geometry.md#3d-geometry-mesh-body"><img src="docs/images/cookbook/3d-geometry-mesh-body.png" width="200" alt="Body with its mesh"><br><sub>Body with its mesh</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/3d-geometry.md#3d-geometry-transparent-layers"><img src="docs/images/cookbook/3d-geometry-transparent-layers.png" width="200" alt="Transparent layers"><br><sub>Transparent layers</sub></a></td></tr>
</table>

**[3D: Moving and rotating](docs/cookbook/3d-transform.md)**

<table>
<tr><td align="center" valign="top"><a href="docs/cookbook/3d-transform.md#3d-transform-roll-pitch-yaw"><img src="docs/images/cookbook/3d-transform-roll-pitch-yaw.png" width="200" alt="Roll, pitch and yaw"><br><sub>Roll, pitch and yaw</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/3d-transform.md#3d-transform-parts"><img src="docs/images/cookbook/3d-transform-parts.png" width="200" alt="Parts that move with the body"><br><sub>Parts that move with the body</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/3d-transform.md#3d-transform-trajectory"><img src="docs/images/cookbook/3d-transform-trajectory.png" width="200" alt="Poses along a track"><br><sub>Poses along a track</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/3d-transform.md#3d-transform-exaggerated-height"><img src="docs/images/cookbook/3d-transform-exaggerated-height.png" width="200" alt="Exaggerated height, true-shaped cars"><br><sub>Exaggerated height, true-shaped cars</sub></a></td></tr>
<tr><td align="center" valign="top"><a href="docs/cookbook/3d-transform.md#3d-transform-player"><img src="docs/images/cookbook/3d-transform-player.png" width="200" alt="Animation player"><br><sub>Animation player</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/3d-transform.md#3d-transform-player-menu"><img src="docs/images/cookbook/3d-transform-player-menu.png" width="200" alt="Player settings menu"><br><sub>Player settings menu</sub></a></td></tr>
</table>

**[3D: Typed functions](docs/cookbook/3d-expression.md)**

<table>
<tr><td align="center" valign="top"><a href="docs/cookbook/3d-expression.md#3d-expression-sombrero"><img src="docs/images/cookbook/3d-expression-sombrero.png" width="200" alt="Sombrero"><br><sub>Sombrero</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/3d-expression.md#3d-expression-interference"><img src="docs/images/cookbook/3d-expression-interference.png" width="200" alt="Two-source interference"><br><sub>Two-source interference</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/3d-expression.md#3d-expression-spiral"><img src="docs/images/cookbook/3d-expression-spiral.png" width="200" alt="Three-armed spiral"><br><sub>Three-armed spiral</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/3d-expression.md#3d-expression-ackley"><img src="docs/images/cookbook/3d-expression-ackley.png" width="200" alt="Ackley function"><br><sub>Ackley function</sub></a></td></tr>
<tr><td align="center" valign="top"><a href="docs/cookbook/3d-expression.md#3d-expression-rastrigin"><img src="docs/images/cookbook/3d-expression-rastrigin.png" width="200" alt="Rastrigin function"><br><sub>Rastrigin function</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/3d-expression.md#3d-expression-himmelblau"><img src="docs/images/cookbook/3d-expression-himmelblau.png" width="200" alt="Himmelblau function"><br><sub>Himmelblau function</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/3d-expression.md#3d-expression-monkey-saddle"><img src="docs/images/cookbook/3d-expression-monkey-saddle.png" width="200" alt="Monkey saddle"><br><sub>Monkey saddle</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/3d-expression.md#3d-expression-rose"><img src="docs/images/cookbook/3d-expression-rose.png" width="200" alt="Polar rose"><br><sub>Polar rose</sub></a></td></tr>
<tr><td align="center" valign="top"><a href="docs/cookbook/3d-expression.md#3d-expression-dunes"><img src="docs/images/cookbook/3d-expression-dunes.png" width="200" alt="Dunes (creases with abs)"><br><sub>Dunes (creases with abs)</sub></a></td></tr>
</table>

**[3D: Games](docs/cookbook/3d-games.md)**

<table>
<tr><td align="center" valign="top"><a href="docs/cookbook/3d-games.md#3d-games-golf"><img src="docs/images/cookbook/3d-games-golf.png" width="200" alt="Golf on a surface"><br><sub>Golf on a surface</sub></a></td></tr>
</table>

**[Shapes](docs/cookbook/shapes.md)**

<table>
<tr><td align="center" valign="top"><a href="docs/cookbook/shapes.md#shapes-shapes-in-axes"><img src="docs/images/cookbook/shapes-shapes-in-axes.png" width="200" alt="Shapes in an axes"><br><sub>Shapes in an axes</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/shapes.md#shapes-toolbar"><img src="docs/images/cookbook/shapes-toolbar.png" width="200" alt="A toolbar of shapes"><br><sub>A toolbar of shapes</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/shapes.md#shapes-draw-with-tool"><img src="docs/images/cookbook/shapes-draw-with-tool.png" width="200" alt="Draw with a tool"><br><sub>Draw with a tool</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/shapes.md#shapes-move-resize-turn"><img src="docs/images/cookbook/shapes-move-resize-turn.png" width="200" alt="Move, resize and turn"><br><sub>Move, resize and turn</sub></a></td></tr>
<tr><td align="center" valign="top"><a href="docs/cookbook/shapes.md#shapes-yellow-handle"><img src="docs/images/cookbook/shapes-yellow-handle.png" width="200" alt="The yellow handle"><br><sub>The yellow handle</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/shapes.md#shapes-changing-and-changed"><img src="docs/images/cookbook/shapes-changing-and-changed.png" width="200" alt="Changing and Changed"><br><sub>Changing and Changed</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/shapes.md#shapes-undo-redo"><img src="docs/images/cookbook/shapes-undo-redo.png" width="200" alt="Undo and redo"><br><sub>Undo and redo</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/shapes.md#shapes-type-in-shape"><img src="docs/images/cookbook/shapes-type-in-shape.png" width="200" alt="Type in a shape"><br><sub>Type in a shape</sub></a></td></tr>
<tr><td align="center" valign="top"><a href="docs/cookbook/shapes.md#shapes-select-with-rectangle"><img src="docs/images/cookbook/shapes-select-with-rectangle.png" width="200" alt="Select with a rectangle"><br><sub>Select with a rectangle</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/shapes.md#shapes-view-mode-and-json"><img src="docs/images/cookbook/shapes-view-mode-and-json.png" width="200" alt="View mode, JSON and locked shapes"><br><sub>View mode, JSON and locked shapes</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/shapes.md#shapes-draw-curve"><img src="docs/images/cookbook/shapes-draw-curve.png" width="200" alt="Draw a curve"><br><sub>Draw a curve</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/shapes.md#shapes-draw-freeform"><img src="docs/images/cookbook/shapes-draw-freeform.png" width="200" alt="Draw a freeform"><br><sub>Draw a freeform</sub></a></td></tr>
<tr><td align="center" valign="top"><a href="docs/cookbook/shapes.md#shapes-elbow-connectors"><img src="docs/images/cookbook/shapes-elbow-connectors.png" width="200" alt="Elbow connectors"><br><sub>Elbow connectors</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/shapes.md#shapes-edit-points-recipe"><img src="docs/images/cookbook/shapes-edit-points-recipe.png" width="200" alt="Edit points"><br><sub>Edit points</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/shapes.md#shapes-points-context-menu"><img src="docs/images/cookbook/shapes-points-context-menu.png" width="200" alt="The points' context menu"><br><sub>The points' context menu</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/shapes.md#shapes-gallery"><img src="docs/images/cookbook/shapes-gallery.png" width="200" alt="The shape gallery"><br><sub>The shape gallery</sub></a></td></tr>
<tr><td align="center" valign="top"><a href="docs/cookbook/shapes.md#shapes-scribble"><img src="docs/images/cookbook/shapes-scribble.png" width="200" alt="Scribble"><br><sub>Scribble</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/shapes.md#shapes-pictures"><img src="docs/images/cookbook/shapes-pictures.png" width="200" alt="Pictures"><br><sub>Pictures</sub></a></td></tr>
</table>

**[Icons](docs/cookbook/icons.md)**

<table>
<tr><td align="center" valign="top"><a href="docs/cookbook/icons.md#icons-icons-on-buttons"><img src="docs/images/cookbook/icons-icons-on-buttons.png" width="200" alt="Icons on buttons"><br><sub>Icons on buttons</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/icons.md#icons-icons-from-svg-text"><img src="docs/images/cookbook/icons-icons-from-svg-text.png" width="200" alt="Icons from SVG text, on the data and as shapes"><br><sub>Icons from SVG text, on the data and as shapes</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/icons.md#icons-svg-style-sheets"><img src="docs/images/cookbook/icons-svg-style-sheets.png" width="200" alt="SVG icons with a style sheet"><br><sub>SVG icons with a style sheet</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/icons.md#icons-icons-in-toolbar-and-menus"><img src="docs/images/cookbook/icons-icons-in-toolbar-and-menus.png" width="200" alt="Icons in a toolbar and in menus"><br><sub>Icons in a toolbar and in menus</sub></a></td></tr>
</table>

**[Ribbon](docs/cookbook/ribbon.md)**

<table>
<tr><td align="center" valign="top"><a href="docs/cookbook/ribbon.md#ribbon-ribbon-recipe"><img src="docs/images/cookbook/ribbon-ribbon-recipe.png" width="200" alt="A ribbon"><br><sub>A ribbon</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/ribbon.md#ribbon-commands"><img src="docs/images/cookbook/ribbon-commands.png" width="200" alt="Commands everywhere"><br><sub>Commands everywhere</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/ribbon.md#ribbon-narrow-ribbon"><img src="docs/images/cookbook/ribbon-narrow-ribbon.png" width="200" alt="A narrow ribbon"><br><sub>A narrow ribbon</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/ribbon.md#ribbon-groups-with-no-room"><img src="docs/images/cookbook/ribbon-groups-with-no-room.png" width="200" alt="Groups with no room"><br><sub>Groups with no room</sub></a></td></tr>
<tr><td align="center" valign="top"><a href="docs/cookbook/ribbon.md#ribbon-galleries"><img src="docs/images/cookbook/ribbon-galleries.png" width="200" alt="Galleries"><br><sub>Galleries</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/ribbon.md#ribbon-contextual-and-key-tips"><img src="docs/images/cookbook/ribbon-contextual-and-key-tips.png" width="200" alt="Contextual tabs, key tips and a dark ribbon"><br><sub>Contextual tabs, key tips and a dark ribbon</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/ribbon.md#ribbon-bottom-ribbon"><img src="docs/images/cookbook/ribbon-bottom-ribbon.png" width="200" alt="A ribbon at the bottom"><br><sub>A ribbon at the bottom</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/ribbon.md#ribbon-side-ribbon"><img src="docs/images/cookbook/ribbon-side-ribbon.png" width="200" alt="A ribbon on the side"><br><sub>A ribbon on the side</sub></a></td></tr>
<tr><td align="center" valign="top"><a href="docs/cookbook/ribbon.md#ribbon-minimized-side-ribbon"><img src="docs/images/cookbook/ribbon-minimized-side-ribbon.png" width="200" alt="A minimized ribbon on the right"><br><sub>A minimized ribbon on the right</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/ribbon.md#ribbon-ribbon-in-window"><img src="docs/images/cookbook/ribbon-ribbon-in-window.png" width="200" alt="A ribbon and a menu bar in a window"><br><sub>A ribbon and a menu bar in a window</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/ribbon.md#ribbon-gallery-orientation"><img src="docs/images/cookbook/ribbon-gallery-orientation.png" width="200" alt="Gallery orientation"><br><sub>Gallery orientation</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/ribbon.md#ribbon-minimized-ribbon"><img src="docs/images/cookbook/ribbon-minimized-ribbon.png" width="200" alt="A minimized ribbon"><br><sub>A minimized ribbon</sub></a></td></tr>
</table>

**[Applications](docs/cookbook/applications.md)**

<table>
<tr><td align="center" valign="top"><a href="docs/cookbook/applications.md#applications-whole-application"><img src="docs/images/cookbook/applications-whole-application.png" width="200" alt="A whole application"><br><sub>A whole application</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/applications.md#applications-keyboard-focus"><img src="docs/images/cookbook/applications-keyboard-focus.png" width="200" alt="The keyboard in a form"><br><sub>The keyboard in a form</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/applications.md#applications-property-inspector"><img src="docs/images/cookbook/applications-property-inspector.png" width="200" alt="A property inspector"><br><sub>A property inspector</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/applications.md#applications-whole-theme"><img src="docs/images/cookbook/applications-whole-theme.png" width="200" alt="One theme for the whole figure"><br><sub>One theme for the whole figure</sub></a></td></tr>
<tr><td align="center" valign="top"><a href="docs/cookbook/applications.md#applications-data-binding"><img src="docs/images/cookbook/applications-data-binding.png" width="200" alt="Data binding"><br><sub>Data binding</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/applications.md#applications-text-area-recipe"><img src="docs/images/cookbook/applications-text-area-recipe.png" width="200" alt="Text of many lines"><br><sub>Text of many lines</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/applications.md#applications-log"><img src="docs/images/cookbook/applications-log.png" width="200" alt="A log"><br><sub>A log</sub></a></td></tr>
</table>

**[Drag and drop](docs/cookbook/drag-and-drop.md)**

<table>
<tr><td align="center" valign="top"><a href="docs/cookbook/drag-and-drop.md#drag-and-drop-reorder-list"><img src="docs/images/cookbook/drag-and-drop-reorder-list.png" width="200" alt="Reorder a list"><br><sub>Reorder a list</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/drag-and-drop.md#drag-and-drop-list-to-tree"><img src="docs/images/cookbook/drag-and-drop-list-to-tree.png" width="200" alt="From a list to a tree"><br><sub>From a list to a tree</sub></a></td><td align="center" valign="top"><a href="docs/cookbook/drag-and-drop.md#drag-and-drop-own-drag"><img src="docs/images/cookbook/drag-and-drop-own-drag.png" width="200" alt="A drag of your own, a drop on a plot"><br><sub>A drag of your own, a drop on a plot</sub></a></td></tr>
</table>

<!-- cookbook:end -->

## Building

- **Visual Studio 2017 or later:** open `src/AtlasPlot.sln`. The projects target .NET Framework 4.6.1 with C# 7.3, so
  Visual Studio 2017 (Express included) builds them. NuGet packages are restored on the first build.
- **dotnet SDK:** the core also builds as netstandard2.0 (without the 2D axes for now):
  `dotnet build src/AtlasPlot/AtlasPlot.Standard.csproj`.

`libs/ScottPlot` holds ScottPlot 5 compiled for .NET Framework 4.6.1 against SkiaSharp 2.88.9 (ScottPlot is written
in C# 12, which Visual Studio 2017 cannot compile). The `scottplot` workflow rebuilds it from unchanged upstream
sources; see `libs/ScottPlot/README.md`.

The old-style project files list every source file. After adding or removing a `.cs` file, run
`python tools/gen_csproj.py` to regenerate them and the solution.

## Contributing

See [CONTRIBUTING.md](CONTRIBUTING.md), including the rules for documentation and recipes.

## Credits

AtlasPlot grows out of [Plot3D](https://github.com/juliosfernandes/Plot3D), and its design follows
[ScottPlot](https://scottplot.net) 5 and [matplotlib](https://matplotlib.org).

## License

[MIT](LICENSE).
