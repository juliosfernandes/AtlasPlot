[Home](../README.md) · [Getting started](../getting-started.md) · **Cookbook** · [Figures](../figures.md) · [Axes](../axes.md) · [Layout](../layout.md) · [Plottables](../plottables.md) · [Interaction](../interaction.md) · [Controls](../controls.md) · [Colors & themes](../colors-and-themes.md) · [Rendering & export](../rendering.md) · [Architecture](../architecture.md)

# Cookbook

191 recipes in 30 categories. Every figure is rendered by the exact code shown on its page: the render tests run every recipe on each commit and `tools/make_docs.py` builds these pages, so code and pictures never drift apart.

- [Quickstart](quickstart.md) — The smallest figures: what every AtlasPlot program starts with.
- [Layout](layout.md) — Several axes in one figure: grids of subplots, cells that span rows or columns, axes in any rectangle, and insets drawn over other axes.
- [Polar axes](polar.md) — Data given as radius and angle: AddPolar adds an axes with circles and spokes and equal scales, so circles stay round.
- [Mouse and keyboard](interaction.md) — One UserInputProcessor per figure turns mouse and keyboard actions into intents (pan, zoom, rotate, zoom to a rectangle, select, ...) for the axes under the mouse. Every step can be intercepted or replaced.
- [Selection and highlight](selection.md) — Plottables that implement ISelectable, ISelectableRegion and IHighlightable can be selected with a click or a rectangle and highlight the point under the mouse; each one draws its selection its own way. Scatter2D is such a plottable; ScottPlot's own plottables are not selectable.
- [Dragging](dragging.md) — Plottables that implement IDraggable can be moved with a left drag that starts on them; elsewhere the left drag still zooms. Each plottable decides what a drag moves; Scatter2D moves a point or all of its points, as DragMode says.
- [Hit tests](hit-tests.md) — A hit test says what is under the mouse: a HitTestResult with the plottable, the item, the distance and a Tag where the plottable keeps anything else, such as which part was hit. It is the same in 2D and 3D, reaches the plottable when it is selected, dragged or highlighted, and reaches your code in the interaction events (e.Hit, menu.Hit).
- [Animations](animations.md) — An Animation is a timeline for a whole figure: the camera of any 3D axes, the limits of 2D axes, transforms, any value and code per frame. AnimationPlayer plays it on the figure, PlayerOverlay is its control bar over the figure, and Export writes the figure as a video.
- [Containers](containers.md) — Elements that hold other elements: their children are placed by them, clipped to them, and hidden with them. Scroll panels, group boxes and expanders, floating windows, dialogs, and toasts.
- [3D: Quickstart](3d-quickstart.md) — The simplest plots: a surface, a line, a point cloud, and several things together.
- [3D: Surfaces z = f(x, y)](3d-surfaces.md) — Surface3D: a regular grid in X and Y, with a colormap or a solid color, edges, markers, transparency and holes.
- [3D: Parametric surfaces](3d-parametric.md) — ParametricSurface3D: a (u, v) grid mapped to (x, y, z) that can fold and close. Spheres, tori, surfaces of revolution, and real-world objects.
- [3D: Triangle meshes](3d-trisurface.md) — TriSurface3D: scattered points triangulated by Delaunay, or explicit triangles.
- [3D: Points and lines](3d-scatter.md) — Scatter3D: screen-pixel markers (ScottPlot shapes), lines, and colormap colors.
- [3D: Points: grid, Delaunay or line](3d-auto.md) — AutoPlot3D takes plain (x, y, z) points and decides how to draw them: a grid surface, a Delaunay surface or a line. Kind says which, Reason says why.
- [3D: Axes, ticks and grids](3d-axes.md) — MATLAB and matplotlib styles, tick direction and length, minor ticks, major and minor grids, box, limits, equal scale, and hidden axes.
- [3D: Camera and views](3d-camera.md) — Preset views, octants, orthographic (default) or perspective projection, fill the window or a cubic box.
- [3D: Lighting](3d-lighting.md) — One directional light (plot.Lighting) attached to the camera or fixed in the scene, per-surface ambient light, and unlit surfaces.
- [3D: Text](3d-text.md) — A title, annotations in screen coordinates, labels pinned to 3D points, and text lying on planes.
- [3D: Legend and colorbar](3d-legend-colorbar.md) — A legend of the plottables that have a LegendText; a MATLAB-style colorbar for any IHasColorAxis.
- [3D: Colormaps and palettes](3d-colors.md) — The 32 colormaps and 25 palettes of ScottPlot 5, reversed and custom colormaps, and choosing the colors new plottables get.
- [3D: Custom plottables](3d-custom.md) — How to create a new plottable by deriving from Plottable3DBase. The full Quiver3D source is in src/tests/AtlasPlot.Cookbook/Examples3D/Quiver3D.cs.
- [3D: Mouse and keyboard](3d-interaction.md) — The figure's mouse bindings are only a starting list: remap buttons, lock rotation, or write your own gestures for a 3D axes (Axes3DResponse), such as dragging data. Each recipe sets up the figure's UserInputProcessor.
- [3D: Geometry](3d-geometry.md) — Geometry with preserved scale (EqualScale + Cube), without axes: models read from STL files, meshes, and surfaces colored by a scalar field.
- [3D: Moving and rotating](3d-transform.md) — Transform places a plottable on the axes without touching its data: rotation, translation, scale and a pivot. Only a matrix changes, so large meshes can be moved every frame; parents make parts move with a body.
- [3D: Typed functions](3d-expression.md) — ExpressionSurface3D: z = f(x, y) written as text ('sinc(sqrt(x^2 + y^2))') and compiled by AlgebraicParser; the expression, domain and resolution stay editable.
- [3D: Games](3d-games.md) — Small games made of plottables: a response for the mouse and touch, and a frame update (figure.FrameUpdates) for what moves between frames.
- [Shapes](shapes.md) — Lines, rectangles, ellipses, diamonds and text boxes that the user draws and edits with the mouse, as in PowerPoint: axes.Shapes holds them, selects them, draws the handles and raises Changing and Changed. The shapes pan and zoom with the axes; the handles are never exported.
- [Icons](icons.md) — An IconSource is a picture for a button, a menu item, a toolbar or a shape: an SVG drawing (SVG text, a file, or a resource embedded in the assembly), an image, or code that draws. It is fitted into its place keeping its proportions, and takes the control's text color where the SVG says currentColor, so one icon follows every style and state.
- [Ribbon](ribbon.md) — Office's ribbon drawn in the figure: tabs of groups of buttons, galleries and controls, docked along the top so the axes take the rest. Commands (FigureCommand) describe once what a button, a menu item, a quick access button and a shortcut do. The ribbon shrinks its groups when the figure is narrow, minimizes to its tabs, and shows key tips with Alt.

## [Quickstart](quickstart.md)

<table>
<tr><td align="center" valign="top"><a href="quickstart.md#quickstart-empty-figure"><img src="../images/cookbook/quickstart-empty-figure.png" width="250" alt="An empty figure"><br><sub>An empty figure</sub></a></td><td align="center" valign="top"><a href="quickstart.md#quickstart-one-axes"><img src="../images/cookbook/quickstart-one-axes.png" width="250" alt="One 2D axes"><br><sub>One 2D axes</sub></a></td><td align="center" valign="top"><a href="quickstart.md#quickstart-save-to-file"><img src="../images/cookbook/quickstart-save-to-file.png" width="250" alt="Save to a file"><br><sub>Save to a file</sub></a></td></tr>
<tr><td align="center" valign="top"><a href="quickstart.md#quickstart-save-one-axes"><img src="../images/cookbook/quickstart-save-one-axes.png" width="250" alt="Save one axes"><br><sub>Save one axes</sub></a></td><td align="center" valign="top"><a href="quickstart.md#quickstart-leave-elements-out"><img src="../images/cookbook/quickstart-leave-elements-out.png" width="250" alt="Leave elements out of the file"><br><sub>Leave elements out of the file</sub></a></td><td align="center" valign="top"><a href="quickstart.md#quickstart-svg-text-as-paths"><img src="../images/cookbook/quickstart-svg-text-as-paths.png" width="250" alt="SVG text as outlines"><br><sub>SVG text as outlines</sub></a></td></tr>
</table>

## [Layout](layout.md)

<table>
<tr><td align="center" valign="top"><a href="layout.md#layout-subplots"><img src="../images/cookbook/layout-subplots.png" width="250" alt="A grid of subplots"><br><sub>A grid of subplots</sub></a></td><td align="center" valign="top"><a href="layout.md#layout-spans"><img src="../images/cookbook/layout-spans.png" width="250" alt="Cells that span rows or columns"><br><sub>Cells that span rows or columns</sub></a></td><td align="center" valign="top"><a href="layout.md#layout-inset"><img src="../images/cookbook/layout-inset.png" width="250" alt="An inset"><br><sub>An inset</sub></a></td></tr>
<tr><td align="center" valign="top"><a href="layout.md#layout-mixed3-d2-d"><img src="../images/cookbook/layout-mixed3-d2-d.png" width="250" alt="3D and 2D in one figure"><br><sub>3D and 2D in one figure</sub></a></td><td align="center" valign="top"><a href="layout.md#layout-insets-both-ways"><img src="../images/cookbook/layout-insets-both-ways.png" width="250" alt="Subplots and insets of every kind"><br><sub>Subplots and insets of every kind</sub></a></td><td align="center" valign="top"><a href="layout.md#layout-shared-x"><img src="../images/cookbook/layout-shared-x.png" width="250" alt="Shared X axes"><br><sub>Shared X axes</sub></a></td></tr>
<tr><td align="center" valign="top"><a href="layout.md#layout-shared-view"><img src="../images/cookbook/layout-shared-view.png" width="250" alt="Shared 3D view"><br><sub>Shared 3D view</sub></a></td><td align="center" valign="top"><a href="layout.md#layout-free-rectangles"><img src="../images/cookbook/layout-free-rectangles.png" width="250" alt="Axes anywhere, in z-order"><br><sub>Axes anywhere, in z-order</sub></a></td><td align="center" valign="top"><a href="layout.md#layout-anchored-controls"><img src="../images/cookbook/layout-anchored-controls.png" width="250" alt="Anchored controls"><br><sub>Anchored controls</sub></a></td></tr>
<tr><td align="center" valign="top"><a href="layout.md#layout-table-form"><img src="../images/cookbook/layout-table-form.png" width="250" alt="A table layout"><br><sub>A table layout</sub></a></td><td align="center" valign="top"><a href="layout.md#layout-docked"><img src="../images/cookbook/layout-docked.png" width="250" alt="Docked elements"><br><sub>Docked elements</sub></a></td><td align="center" valign="top"><a href="layout.md#layout-two-yaxes"><img src="../images/cookbook/layout-two-yaxes.png" width="250" alt="Two Y axes with aligned grids"><br><sub>Two Y axes with aligned grids</sub></a></td></tr>
<tr><td align="center" valign="top"><a href="layout.md#layout-two-yaxes-zoomed"><img src="../images/cookbook/layout-two-yaxes-zoomed.png" width="250" alt="Two Y axes after a zoom"><br><sub>Two Y axes after a zoom</sub></a></td></tr>
</table>

## [Polar axes](polar.md)

<table>
<tr><td align="center" valign="top"><a href="polar.md#polar-rose"><img src="../images/cookbook/polar-rose.png" width="250" alt="A polar curve"><br><sub>A polar curve</sub></a></td><td align="center" valign="top"><a href="polar.md#polar-side-by-side"><img src="../images/cookbook/polar-side-by-side.png" width="250" alt="Polar and Cartesian side by side"><br><sub>Polar and Cartesian side by side</sub></a></td></tr>
</table>

## [Mouse and keyboard](interaction.md)

<table>
<tr><td align="center" valign="top"><a href="interaction.md#interaction-zoom-rectangle"><img src="../images/cookbook/interaction-zoom-rectangle.png" width="250" alt="Zoom rectangle"><br><sub>Zoom rectangle</sub></a></td><td align="center" valign="top"><a href="interaction.md#interaction-zoomed-in"><img src="../images/cookbook/interaction-zoomed-in.png" width="250" alt="Zoomed to the rectangle"><br><sub>Zoomed to the rectangle</sub></a></td><td align="center" valign="top"><a href="interaction.md#interaction-reset-rectangle"><img src="../images/cookbook/interaction-reset-rectangle.png" width="250" alt="Reset rectangle"><br><sub>Reset rectangle</sub></a></td></tr>
<tr><td align="center" valign="top"><a href="interaction.md#interaction-selection-rectangle"><img src="../images/cookbook/interaction-selection-rectangle.png" width="250" alt="Selection rectangle"><br><sub>Selection rectangle</sub></a></td><td align="center" valign="top"><a href="interaction.md#interaction-zoom-rectangle3-d"><img src="../images/cookbook/interaction-zoom-rectangle3-d.png" width="250" alt="Zoom to a rectangle in 3D"><br><sub>Zoom to a rectangle in 3D</sub></a></td><td align="center" valign="top"><a href="interaction.md#interaction-cancel-action"><img src="../images/cookbook/interaction-cancel-action.png" width="250" alt="Cancel an action"><br><sub>Cancel an action</sub></a></td></tr>
<tr><td align="center" valign="top"><a href="interaction.md#interaction-replace-default-action"><img src="../images/cookbook/interaction-replace-default-action.png" width="250" alt="Replace what an intent does"><br><sub>Replace what an intent does</sub></a></td><td align="center" valign="top"><a href="interaction.md#interaction-after-action"><img src="../images/cookbook/interaction-after-action.png" width="250" alt="React after an action"><br><sub>React after an action</sub></a></td><td align="center" valign="top"><a href="interaction.md#interaction-button-in-figure"><img src="../images/cookbook/interaction-button-in-figure.png" width="250" alt="A button in the figure"><br><sub>A button in the figure</sub></a></td></tr>
<tr><td align="center" valign="top"><a href="interaction.md#interaction-new-intent"><img src="../images/cookbook/interaction-new-intent.png" width="250" alt="A new intent: a button in the axes"><br><sub>A new intent: a button in the axes</sub></a></td><td align="center" valign="top"><a href="interaction.md#interaction-lock-view"><img src="../images/cookbook/interaction-lock-view.png" width="250" alt="An intent that cancels others"><br><sub>An intent that cancels others</sub></a></td><td align="center" valign="top"><a href="interaction.md#interaction-list-bindings"><img src="../images/cookbook/interaction-list-bindings.png" width="250" alt="The gestures and their intents"><br><sub>The gestures and their intents</sub></a></td></tr>
<tr><td align="center" valign="top"><a href="interaction.md#interaction-rebind"><img src="../images/cookbook/interaction-rebind.png" width="250" alt="Change which gesture does what"><br><sub>Change which gesture does what</sub></a></td><td align="center" valign="top"><a href="interaction.md#interaction-measure-intent"><img src="../images/cookbook/interaction-measure-intent.png" width="250" alt="A drag intent of your own"><br><sub>A drag intent of your own</sub></a></td><td align="center" valign="top"><a href="interaction.md#interaction-zoom-one-axis"><img src="../images/cookbook/interaction-zoom-one-axis.png" width="250" alt="Zoom one axis with the wheel"><br><sub>Zoom one axis with the wheel</sub></a></td></tr>
<tr><td align="center" valign="top"><a href="interaction.md#interaction-disable-gestures"><img src="../images/cookbook/interaction-disable-gestures.png" width="250" alt="Turn gestures off in one axes"><br><sub>Turn gestures off in one axes</sub></a></td></tr>
</table>

## [Selection and highlight](selection.md)

<table>
<tr><td align="center" valign="top"><a href="selection.md#selection-select-region"><img src="../images/cookbook/selection-select-region.png" width="250" alt="Select points with a rectangle"><br><sub>Select points with a rectangle</sub></a></td><td align="center" valign="top"><a href="selection.md#selection-deselect-region"><img src="../images/cookbook/selection-deselect-region.png" width="250" alt="Deselect with a rectangle"><br><sub>Deselect with a rectangle</sub></a></td><td align="center" valign="top"><a href="selection.md#selection-click-select"><img src="../images/cookbook/selection-click-select.png" width="250" alt="Click to select a point"><br><sub>Click to select a point</sub></a></td></tr>
<tr><td align="center" valign="top"><a href="selection.md#selection-hover"><img src="../images/cookbook/selection-hover.png" width="250" alt="Highlight under the mouse"><br><sub>Highlight under the mouse</sub></a></td><td align="center" valign="top"><a href="selection.md#selection-only-capable-plottables"><img src="../images/cookbook/selection-only-capable-plottables.png" width="250" alt="ScottPlot plottables are not selectable"><br><sub>ScottPlot plottables are not selectable</sub></a></td><td align="center" valign="top"><a href="selection.md#selection-select-region3-d"><img src="../images/cookbook/selection-select-region3-d.png" width="250" alt="Select points in 3D with a rectangle"><br><sub>Select points in 3D with a rectangle</sub></a></td></tr>
<tr><td align="center" valign="top"><a href="selection.md#selection-hover3-d"><img src="../images/cookbook/selection-hover3-d.png" width="250" alt="Highlight in 3D"><br><sub>Highlight in 3D</sub></a></td><td align="center" valign="top"><a href="selection.md#selection-delete-selected"><img src="../images/cookbook/selection-delete-selected.png" width="250" alt="Delete the selected points"><br><sub>Delete the selected points</sub></a></td><td align="center" valign="top"><a href="selection.md#selection-selection-preview"><img src="../images/cookbook/selection-selection-preview.png" width="250" alt="A preview while dragging"><br><sub>A preview while dragging</sub></a></td></tr>
</table>

## [Dragging](dragging.md)

<table>
<tr><td align="center" valign="top"><a href="dragging.md#dragging-drag-point"><img src="../images/cookbook/dragging-drag-point.png" width="250" alt="Drag a point"><br><sub>Drag a point</sub></a></td><td align="center" valign="top"><a href="dragging.md#dragging-drag-plottable"><img src="../images/cookbook/dragging-drag-plottable.png" width="250" alt="Drag the whole plottable"><br><sub>Drag the whole plottable</sub></a></td><td align="center" valign="top"><a href="dragging.md#dragging-vertical-only"><img src="../images/cookbook/dragging-vertical-only.png" width="250" alt="Constrain a drag"><br><sub>Constrain a drag</sub></a></td></tr>
<tr><td align="center" valign="top"><a href="dragging.md#dragging-constrain-with-keys"><img src="../images/cookbook/dragging-constrain-with-keys.png" width="250" alt="Drag the selection, Ctrl: vertical, Alt: horizontal"><br><sub>Drag the selection, Ctrl: vertical, Alt: horizontal</sub></a></td><td align="center" valign="top"><a href="dragging.md#dragging-drag-scott-plot-line"><img src="../images/cookbook/dragging-drag-scott-plot-line.png" width="250" alt="Drag a ScottPlot object"><br><sub>Drag a ScottPlot object</sub></a></td></tr>
</table>

## [Hit tests](hit-tests.md)

<table>
<tr><td align="center" valign="top"><a href="hit-tests.md#hit-tests-plottable-parts"><img src="../images/cookbook/hit-tests-plottable-parts.png" width="250" alt="Drag the parts of a plottable"><br><sub>Drag the parts of a plottable</sub></a></td><td align="center" valign="top"><a href="hit-tests.md#hit-tests-context-menu-for-item"><img src="../images/cookbook/hit-tests-context-menu-for-item.png" width="250" alt="A context menu for the item under the mouse"><br><sub>A context menu for the item under the mouse</sub></a></td><td align="center" valign="top"><a href="hit-tests.md#hit-tests-click-hit"><img src="../images/cookbook/hit-tests-click-hit.png" width="250" alt="What a click hit, in 2D and 3D"><br><sub>What a click hit, in 2D and 3D</sub></a></td></tr>
</table>

## [Animations](animations.md)

<table>
<tr><td align="center" valign="top"><a href="animations.md#animations-whole-figure"><img src="../images/cookbook/animations-whole-figure.png" width="250" alt="Animate a whole figure"><br><sub>Animate a whole figure</sub></a></td><td align="center" valign="top"><a href="animations.md#animations-interlagos"><img src="../images/cookbook/animations-interlagos.gif" width="250" alt="Two laps of Interlagos"><br><sub>Two laps of Interlagos</sub></a></td><td align="center" valign="top"><a href="animations.md#animations-export-video"><img src="../images/cookbook/animations-export-video.png" width="250" alt="Export the figure as a video"><br><sub>Export the figure as a video</sub></a></td></tr>
<tr><td align="center" valign="top"><a href="animations.md#animations-every-frame"><img src="../images/cookbook/animations-every-frame.png" width="250" alt="Code before every frame, without a player"><br><sub>Code before every frame, without a player</sub></a></td><td align="center" valign="top"><a href="animations.md#animations-part-of-the-data"><img src="../images/cookbook/animations-part-of-the-data.gif" width="250" alt="Draw a part of the data"><br><sub>Draw a part of the data</sub></a></td></tr>
</table>

## [Containers](containers.md)

<table>
<tr><td align="center" valign="top"><a href="containers.md#containers-scroll-panel-recipe"><img src="../images/cookbook/containers-scroll-panel-recipe.png" width="250" alt="A scroll panel"><br><sub>A scroll panel</sub></a></td><td align="center" valign="top"><a href="containers.md#containers-expanders"><img src="../images/cookbook/containers-expanders.png" width="250" alt="Group boxes and expanders"><br><sub>Group boxes and expanders</sub></a></td><td align="center" valign="top"><a href="containers.md#containers-floating-windows"><img src="../images/cookbook/containers-floating-windows.png" width="250" alt="Floating windows"><br><sub>Floating windows</sub></a></td></tr>
<tr><td align="center" valign="top"><a href="containers.md#containers-dialog-recipe"><img src="../images/cookbook/containers-dialog-recipe.png" width="250" alt="A dialog"><br><sub>A dialog</sub></a></td><td align="center" valign="top"><a href="containers.md#containers-dropdowns-in-dialog"><img src="../images/cookbook/containers-dropdowns-in-dialog.png" width="250" alt="Dropdowns in a dialog"><br><sub>Dropdowns in a dialog</sub></a></td><td align="center" valign="top"><a href="containers.md#containers-axes-in-dialog"><img src="../images/cookbook/containers-axes-in-dialog.png" width="250" alt="Axes in a dialog"><br><sub>Axes in a dialog</sub></a></td></tr>
<tr><td align="center" valign="top"><a href="containers.md#containers-axes-in-scroll-panel"><img src="../images/cookbook/containers-axes-in-scroll-panel.png" width="250" alt="Axes in a scroll panel"><br><sub>Axes in a scroll panel</sub></a></td><td align="center" valign="top"><a href="containers.md#containers-toasts-recipe"><img src="../images/cookbook/containers-toasts-recipe.png" width="250" alt="Toasts"><br><sub>Toasts</sub></a></td></tr>
</table>

## [3D: Quickstart](3d-quickstart.md)

<table>
<tr><td align="center" valign="top"><a href="3d-quickstart.md#3d-quickstart-surface-from-function"><img src="../images/cookbook/3d-quickstart-surface-from-function.png" width="250" alt="Surface from a function"><br><sub>Surface from a function</sub></a></td><td align="center" valign="top"><a href="3d-quickstart.md#3d-quickstart-line"><img src="../images/cookbook/3d-quickstart-line.png" width="250" alt="3D line"><br><sub>3D line</sub></a></td><td align="center" valign="top"><a href="3d-quickstart.md#3d-quickstart-point-cloud"><img src="../images/cookbook/3d-quickstart-point-cloud.png" width="250" alt="Point cloud"><br><sub>Point cloud</sub></a></td></tr>
<tr><td align="center" valign="top"><a href="3d-quickstart.md#3d-quickstart-combined"><img src="../images/cookbook/3d-quickstart-combined.png" width="250" alt="Several plottables, labels and a legend"><br><sub>Several plottables, labels and a legend</sub></a></td></tr>
</table>

## [3D: Surfaces z = f(x, y)](3d-surfaces.md)

<table>
<tr><td align="center" valign="top"><a href="3d-surfaces.md#3d-surfaces-colormap"><img src="../images/cookbook/3d-surfaces-colormap.png" width="250" alt="Colormap"><br><sub>Colormap</sub></a></td><td align="center" valign="top"><a href="3d-surfaces.md#3d-surfaces-jet-with-edges"><img src="../images/cookbook/3d-surfaces-jet-with-edges.png" width="250" alt="Jet with edges"><br><sub>Jet with edges</sub></a></td><td align="center" valign="top"><a href="3d-surfaces.md#3d-surfaces-solid-color"><img src="../images/cookbook/3d-surfaces-solid-color.png" width="250" alt="Solid color"><br><sub>Solid color</sub></a></td></tr>
<tr><td align="center" valign="top"><a href="3d-surfaces.md#3d-surfaces-explicit-grid"><img src="../images/cookbook/3d-surfaces-explicit-grid.png" width="250" alt="Explicit grid"><br><sub>Explicit grid</sub></a></td><td align="center" valign="top"><a href="3d-surfaces.md#3d-surfaces-markers"><img src="../images/cookbook/3d-surfaces-markers.png" width="250" alt="Markers on the nodes"><br><sub>Markers on the nodes</sub></a></td><td align="center" valign="top"><a href="3d-surfaces.md#3d-surfaces-transparency"><img src="../images/cookbook/3d-surfaces-transparency.png" width="250" alt="Transparency"><br><sub>Transparency</sub></a></td></tr>
<tr><td align="center" valign="top"><a href="3d-surfaces.md#3d-surfaces-colormap-range"><img src="../images/cookbook/3d-surfaces-colormap-range.png" width="250" alt="Fixed colormap range"><br><sub>Fixed colormap range</sub></a></td><td align="center" valign="top"><a href="3d-surfaces.md#3d-surfaces-holes"><img src="../images/cookbook/3d-surfaces-holes.png" width="250" alt="Holes with NaN"><br><sub>Holes with NaN</sub></a></td></tr>
</table>

## [3D: Parametric surfaces](3d-parametric.md)

<table>
<tr><td align="center" valign="top"><a href="3d-parametric.md#3d-parametric-sphere"><img src="../images/cookbook/3d-parametric-sphere.png" width="250" alt="Sphere"><br><sub>Sphere</sub></a></td><td align="center" valign="top"><a href="3d-parametric.md#3d-parametric-torus"><img src="../images/cookbook/3d-parametric-torus.png" width="250" alt="Torus"><br><sub>Torus</sub></a></td><td align="center" valign="top"><a href="3d-parametric.md#3d-parametric-mobius"><img src="../images/cookbook/3d-parametric-mobius.png" width="250" alt="Möbius strip"><br><sub>Möbius strip</sub></a></td></tr>
<tr><td align="center" valign="top"><a href="3d-parametric.md#3d-parametric-color-values"><img src="../images/cookbook/3d-parametric-color-values.png" width="250" alt="Color by a scalar"><br><sub>Color by a scalar</sub></a></td><td align="center" valign="top"><a href="3d-parametric.md#3d-parametric-teapot"><img src="../images/cookbook/3d-parametric-teapot.png" width="250" alt="Utah teapot"><br><sub>Utah teapot</sub></a></td><td align="center" valign="top"><a href="3d-parametric.md#3d-parametric-vase"><img src="../images/cookbook/3d-parametric-vase.png" width="250" alt="Vase (surface of revolution with Shapes.Revolve)"><br><sub>Vase (surface of revolution with Shapes.Revolve)</sub></a></td></tr>
</table>

## [3D: Triangle meshes](3d-trisurface.md)

<table>
<tr><td align="center" valign="top"><a href="3d-trisurface.md#3d-trisurface-scattered-measurements"><img src="../images/cookbook/3d-trisurface-scattered-measurements.png" width="250" alt="Scattered measurements + Delaunay"><br><sub>Scattered measurements + Delaunay</sub></a></td><td align="center" valign="top"><a href="3d-trisurface.md#3d-trisurface-explicit-triangles"><img src="../images/cookbook/3d-trisurface-explicit-triangles.png" width="250" alt="Explicit triangles"><br><sub>Explicit triangles</sub></a></td></tr>
</table>

## [3D: Points and lines](3d-scatter.md)

<table>
<tr><td align="center" valign="top"><a href="3d-scatter.md#3d-scatter-marker-shapes"><img src="../images/cookbook/3d-scatter-marker-shapes.png" width="250" alt="Marker shapes"><br><sub>Marker shapes</sub></a></td><td align="center" valign="top"><a href="3d-scatter.md#3d-scatter-lorenz"><img src="../images/cookbook/3d-scatter-lorenz.png" width="250" alt="Line colored by time: the Lorenz attractor"><br><sub>Line colored by time: the Lorenz attractor</sub></a></td><td align="center" valign="top"><a href="3d-scatter.md#3d-scatter-two-clusters"><img src="../images/cookbook/3d-scatter-two-clusters.png" width="250" alt="Two clouds with a legend"><br><sub>Two clouds with a legend</sub></a></td></tr>
<tr><td align="center" valign="top"><a href="3d-scatter.md#3d-scatter-markers-on-top"><img src="../images/cookbook/3d-scatter-markers-on-top.png" width="250" alt="Markers always visible: ZOrder"><br><sub>Markers always visible: ZOrder</sub></a></td></tr>
</table>

## [3D: Points: grid, Delaunay or line](3d-auto.md)

<table>
<tr><td align="center" valign="top"><a href="3d-auto.md#3d-auto-grid"><img src="../images/cookbook/3d-auto-grid.png" width="250" alt="Points that form a grid"><br><sub>Points that form a grid</sub></a></td><td align="center" valign="top"><a href="3d-auto.md#3d-auto-scattered"><img src="../images/cookbook/3d-auto-scattered.png" width="250" alt="Scattered measurements"><br><sub>Scattered measurements</sub></a></td><td align="center" valign="top"><a href="3d-auto.md#3d-auto-incomplete-grid"><img src="../images/cookbook/3d-auto-incomplete-grid.png" width="250" alt="A grid with missing points"><br><sub>A grid with missing points</sub></a></td></tr>
<tr><td align="center" valign="top"><a href="3d-auto.md#3d-auto-trajectory"><img src="../images/cookbook/3d-auto-trajectory.png" width="250" alt="A trajectory"><br><sub>A trajectory</sub></a></td></tr>
</table>

## [3D: Axes, ticks and grids](3d-axes.md)

<table>
<tr><td align="center" valign="top"><a href="3d-axes.md#3d-axes-matlab-style"><img src="../images/cookbook/3d-axes-matlab-style.png" width="250" alt="MATLAB style"><br><sub>MATLAB style</sub></a></td><td align="center" valign="top"><a href="3d-axes.md#3d-axes-matplotlib-style"><img src="../images/cookbook/3d-axes-matplotlib-style.png" width="250" alt="matplotlib style"><br><sub>matplotlib style</sub></a></td><td align="center" valign="top"><a href="3d-axes.md#3d-axes-minor-ticks-and-grid"><img src="../images/cookbook/3d-axes-minor-ticks-and-grid.png" width="250" alt="Minor ticks and minor grid"><br><sub>Minor ticks and minor grid</sub></a></td></tr>
<tr><td align="center" valign="top"><a href="3d-axes.md#3d-axes-ticks-in-dashed-grid"><img src="../images/cookbook/3d-axes-ticks-in-dashed-grid.png" width="250" alt="Long inward ticks, dashed grid"><br><sub>Long inward ticks, dashed grid</sub></a></td><td align="center" valign="top"><a href="3d-axes.md#3d-axes-full-box"><img src="../images/cookbook/3d-axes-full-box.png" width="250" alt="Full box, ticks on both sides"><br><sub>Full box, ticks on both sides</sub></a></td><td align="center" valign="top"><a href="3d-axes.md#3d-axes-selective-grid"><img src="../images/cookbook/3d-axes-selective-grid.png" width="250" alt="Grid on some axes only"><br><sub>Grid on some axes only</sub></a></td></tr>
<tr><td align="center" valign="top"><a href="3d-axes.md#3d-axes-limits-and-labels"><img src="../images/cookbook/3d-axes-limits-and-labels.png" width="250" alt="Limits and labels"><br><sub>Limits and labels</sub></a></td><td align="center" valign="top"><a href="3d-axes.md#3d-axes-equal-scale"><img src="../images/cookbook/3d-axes-equal-scale.png" width="250" alt="Equal scale"><br><sub>Equal scale</sub></a></td><td align="center" valign="top"><a href="3d-axes.md#3d-axes-frameless"><img src="../images/cookbook/3d-axes-frameless.png" width="250" alt="No axes"><br><sub>No axes</sub></a></td></tr>
</table>

## [3D: Camera and views](3d-camera.md)

<table>
<tr><td align="center" valign="top"><a href="3d-camera.md#3d-camera-top-view"><img src="../images/cookbook/3d-camera-top-view.png" width="250" alt="Top view (XY)"><br><sub>Top view (XY)</sub></a></td><td align="center" valign="top"><a href="3d-camera.md#3d-camera-side-view"><img src="../images/cookbook/3d-camera-side-view.png" width="250" alt="Side view (XZ)"><br><sub>Side view (XZ)</sub></a></td><td align="center" valign="top"><a href="3d-camera.md#3d-camera-from-below"><img src="../images/cookbook/3d-camera-from-below.png" width="250" alt="Octant (azimuth and elevation)"><br><sub>Octant (azimuth and elevation)</sub></a></td></tr>
<tr><td align="center" valign="top"><a href="3d-camera.md#3d-camera-perspective"><img src="../images/cookbook/3d-camera-perspective.png" width="250" alt="Perspective"><br><sub>Perspective</sub></a></td><td align="center" valign="top"><a href="3d-camera.md#3d-camera-snap-rotation"><img src="../images/cookbook/3d-camera-snap-rotation.png" width="250" alt="Snap the rotation to 15° steps"><br><sub>Snap the rotation to 15° steps</sub></a></td><td align="center" valign="top"><a href="3d-camera.md#3d-camera-cube-box"><img src="../images/cookbook/3d-camera-cube-box.png" width="250" alt="Cubic box"><br><sub>Cubic box</sub></a></td></tr>
</table>

## [3D: Lighting](3d-lighting.md)

<table>
<tr><td align="center" valign="top"><a href="3d-lighting.md#3d-lighting-default"><img src="../images/cookbook/3d-lighting-default.png" width="250" alt="Default light (camlight right)"><br><sub>Default light (camlight right)</sub></a></td><td align="center" valign="top"><a href="3d-lighting.md#3d-lighting-headlight"><img src="../images/cookbook/3d-lighting-headlight.png" width="250" alt="Headlight"><br><sub>Headlight</sub></a></td><td align="center" valign="top"><a href="3d-lighting.md#3d-lighting-grazing"><img src="../images/cookbook/3d-lighting-grazing.png" width="250" alt="Grazing light"><br><sub>Grazing light</sub></a></td></tr>
<tr><td align="center" valign="top"><a href="3d-lighting.md#3d-lighting-fixed-in-scene"><img src="../images/cookbook/3d-lighting-fixed-in-scene.png" width="250" alt="Light fixed in the scene"><br><sub>Light fixed in the scene</sub></a></td><td align="center" valign="top"><a href="3d-lighting.md#3d-lighting-ambient"><img src="../images/cookbook/3d-lighting-ambient.png" width="250" alt="Ambient light"><br><sub>Ambient light</sub></a></td><td align="center" valign="top"><a href="3d-lighting.md#3d-lighting-unlit"><img src="../images/cookbook/3d-lighting-unlit.png" width="250" alt="Unlit"><br><sub>Unlit</sub></a></td></tr>
<tr><td align="center" valign="top"><a href="3d-lighting.md#3d-lighting-colormap-lit-vs-unlit"><img src="../images/cookbook/3d-lighting-colormap-lit-vs-unlit.png" width="250" alt="Colormap with and without light"><br><sub>Colormap with and without light</sub></a></td></tr>
</table>

## [3D: Text](3d-text.md)

<table>
<tr><td align="center" valign="top"><a href="3d-text.md#3d-text-annotations"><img src="../images/cookbook/3d-text-annotations.png" width="250" alt="Title and corner annotations"><br><sub>Title and corner annotations</sub></a></td><td align="center" valign="top"><a href="3d-text.md#3d-text-point-labels"><img src="../images/cookbook/3d-text-point-labels.png" width="250" alt="Labels on 3D points"><br><sub>Labels on 3D points</sub></a></td><td align="center" valign="top"><a href="3d-text.md#3d-text-plane-text"><img src="../images/cookbook/3d-text-plane-text.png" width="250" alt="Text on 3D planes"><br><sub>Text on 3D planes</sub></a></td></tr>
<tr><td align="center" valign="top"><a href="3d-text.md#3d-text-multi-line"><img src="../images/cookbook/3d-text-multi-line.png" width="250" alt="Multi-line text"><br><sub>Multi-line text</sub></a></td></tr>
</table>

## [3D: Legend and colorbar](3d-legend-colorbar.md)

<table>
<tr><td align="center" valign="top"><a href="3d-legend-colorbar.md#3d-legend-colorbar-legend"><img src="../images/cookbook/3d-legend-colorbar-legend.png" width="250" alt="Legend"><br><sub>Legend</sub></a></td><td align="center" valign="top"><a href="3d-legend-colorbar.md#3d-legend-colorbar-colorbar"><img src="../images/cookbook/3d-legend-colorbar-colorbar.png" width="250" alt="Colorbar with a title"><br><sub>Colorbar with a title</sub></a></td><td align="center" valign="top"><a href="3d-legend-colorbar.md#3d-legend-colorbar-colorbar-for-line"><img src="../images/cookbook/3d-legend-colorbar-colorbar-for-line.png" width="250" alt="Colorbar for a line"><br><sub>Colorbar for a line</sub></a></td></tr>
</table>

## [3D: Colormaps and palettes](3d-colors.md)

<table>
<tr><td align="center" valign="top"><a href="3d-colors.md#3d-colors-sequential"><img src="../images/cookbook/3d-colors-sequential.png" width="250" alt="Sequential colormaps"><br><sub>Sequential colormaps</sub></a></td><td align="center" valign="top"><a href="3d-colors.md#3d-colors-diverging-and-others"><img src="../images/cookbook/3d-colors-diverging-and-others.png" width="250" alt="Diverging, cyclic and rainbow colormaps"><br><sub>Diverging, cyclic and rainbow colormaps</sub></a></td><td align="center" valign="top"><a href="3d-colors.md#3d-colors-diverging"><img src="../images/cookbook/3d-colors-diverging.png" width="250" alt="Diverging colormap with a centered range"><br><sub>Diverging colormap with a centered range</sub></a></td></tr>
<tr><td align="center" valign="top"><a href="3d-colors.md#3d-colors-reversed-colormap"><img src="../images/cookbook/3d-colors-reversed-colormap.png" width="250" alt="Reversed colormap"><br><sub>Reversed colormap</sub></a></td><td align="center" valign="top"><a href="3d-colors.md#3d-colors-custom-stepped"><img src="../images/cookbook/3d-colors-custom-stepped.png" width="250" alt="Custom colormap with hard steps"><br><sub>Custom colormap with hard steps</sub></a></td><td align="center" valign="top"><a href="3d-colors.md#3d-colors-all-palettes"><img src="../images/cookbook/3d-colors-all-palettes.png" width="250" alt="Palettes"><br><sub>Palettes</sub></a></td></tr>
<tr><td align="center" valign="top"><a href="3d-colors.md#3d-colors-using-apalette"><img src="../images/cookbook/3d-colors-using-apalette.png" width="250" alt="Choosing the palette of new plottables"><br><sub>Choosing the palette of new plottables</sub></a></td></tr>
</table>

## [3D: Custom plottables](3d-custom.md)

<table>
<tr><td align="center" valign="top"><a href="3d-custom.md#3d-custom-wire-field"><img src="../images/cookbook/3d-custom-wire-field.png" width="250" alt="Quiver3D: magnetic field of a wire"><br><sub>Quiver3D: magnetic field of a wire</sub></a></td><td align="center" valign="top"><a href="3d-custom.md#3d-custom-field-pixels"><img src="../images/cookbook/3d-custom-field-pixels.png" width="250" alt="Field of a wire: arrows in pixels"><br><sub>Field of a wire: arrows in pixels</sub></a></td><td align="center" valign="top"><a href="3d-custom.md#3d-custom-field-data"><img src="../images/cookbook/3d-custom-field-data.png" width="250" alt="Field of a wire: arrows in model units"><br><sub>Field of a wire: arrows in model units</sub></a></td></tr>
<tr><td align="center" valign="top"><a href="3d-custom.md#3d-custom-bubbles"><img src="../images/cookbook/3d-custom-bubbles.png" width="250" alt="5D bubbles: x, y, z, color and size"><br><sub>5D bubbles: x, y, z, color and size</sub></a></td><td align="center" valign="top"><a href="3d-custom.md#3d-custom-field-pixels-by-magnitude"><img src="../images/cookbook/3d-custom-field-pixels-by-magnitude.png" width="250" alt="Field of a wire: pixels proportional to |B|"><br><sub>Field of a wire: pixels proportional to |B|</sub></a></td></tr>
</table>

## [3D: Mouse and keyboard](3d-interaction.md)

<table>
<tr><td align="center" valign="top"><a href="3d-interaction.md#3d-interaction-left-button-rotates"><img src="../images/cookbook/3d-interaction-left-button-rotates.png" width="250" alt="Rotate with the left button"><br><sub>Rotate with the left button</sub></a></td><td align="center" valign="top"><a href="3d-interaction.md#3d-interaction-click-to-select"><img src="../images/cookbook/3d-interaction-click-to-select.png" width="250" alt="Click to select"><br><sub>Click to select</sub></a></td><td align="center" valign="top"><a href="3d-interaction.md#3d-interaction-lock-rotation"><img src="../images/cookbook/3d-interaction-lock-rotation.png" width="250" alt="Lock the rotation"><br><sub>Lock the rotation</sub></a></td></tr>
<tr><td align="center" valign="top"><a href="3d-interaction.md#3d-interaction-xyprobe"><img src="../images/cookbook/3d-interaction-xyprobe.png" width="250" alt="Probe the surface from the XY plane"><br><sub>Probe the surface from the XY plane</sub></a></td><td align="center" valign="top"><a href="3d-interaction.md#3d-interaction-click-to-mark"><img src="../images/cookbook/3d-interaction-click-to-mark.png" width="250" alt="Your own response: click to mark a point"><br><sub>Your own response: click to mark a point</sub></a></td><td align="center" valign="top"><a href="3d-interaction.md#3d-interaction-vertex-z"><img src="../images/cookbook/3d-interaction-vertex-z.png" width="250" alt="Drag a vertex up and down"><br><sub>Drag a vertex up and down</sub></a></td></tr>
<tr><td align="center" valign="top"><a href="3d-interaction.md#3d-interaction-move-objects"><img src="../images/cookbook/3d-interaction-move-objects.png" width="250" alt="Move objects"><br><sub>Move objects</sub></a></td></tr>
</table>

## [3D: Geometry](3d-geometry.md)

<table>
<tr><td align="center" valign="top"><a href="3d-geometry.md#3d-geometry-stl-model"><img src="../images/cookbook/3d-geometry-stl-model.png" width="250" alt="Models from STL files"><br><sub>Models from STL files</sub></a></td><td align="center" valign="top"><a href="3d-geometry.md#3d-geometry-slope-colors"><img src="../images/cookbook/3d-geometry-slope-colors.png" width="250" alt="Ground colored by its slope"><br><sub>Ground colored by its slope</sub></a></td><td align="center" valign="top"><a href="3d-geometry.md#3d-geometry-mesh-body"><img src="../images/cookbook/3d-geometry-mesh-body.png" width="250" alt="Body with its mesh"><br><sub>Body with its mesh</sub></a></td></tr>
<tr><td align="center" valign="top"><a href="3d-geometry.md#3d-geometry-transparent-layers"><img src="../images/cookbook/3d-geometry-transparent-layers.png" width="250" alt="Transparent layers"><br><sub>Transparent layers</sub></a></td></tr>
</table>

## [3D: Moving and rotating](3d-transform.md)

<table>
<tr><td align="center" valign="top"><a href="3d-transform.md#3d-transform-roll-pitch-yaw"><img src="../images/cookbook/3d-transform-roll-pitch-yaw.png" width="250" alt="Roll, pitch and yaw"><br><sub>Roll, pitch and yaw</sub></a></td><td align="center" valign="top"><a href="3d-transform.md#3d-transform-parts"><img src="../images/cookbook/3d-transform-parts.png" width="250" alt="Parts that move with the body"><br><sub>Parts that move with the body</sub></a></td><td align="center" valign="top"><a href="3d-transform.md#3d-transform-trajectory"><img src="../images/cookbook/3d-transform-trajectory.png" width="250" alt="Poses along a track"><br><sub>Poses along a track</sub></a></td></tr>
<tr><td align="center" valign="top"><a href="3d-transform.md#3d-transform-exaggerated-height"><img src="../images/cookbook/3d-transform-exaggerated-height.png" width="250" alt="Exaggerated height, true-shaped cars"><br><sub>Exaggerated height, true-shaped cars</sub></a></td><td align="center" valign="top"><a href="3d-transform.md#3d-transform-player"><img src="../images/cookbook/3d-transform-player.png" width="250" alt="Animation player"><br><sub>Animation player</sub></a></td><td align="center" valign="top"><a href="3d-transform.md#3d-transform-player-menu"><img src="../images/cookbook/3d-transform-player-menu.png" width="250" alt="Player settings menu"><br><sub>Player settings menu</sub></a></td></tr>
</table>

## [3D: Typed functions](3d-expression.md)

<table>
<tr><td align="center" valign="top"><a href="3d-expression.md#3d-expression-sombrero"><img src="../images/cookbook/3d-expression-sombrero.png" width="250" alt="Sombrero"><br><sub>Sombrero</sub></a></td><td align="center" valign="top"><a href="3d-expression.md#3d-expression-interference"><img src="../images/cookbook/3d-expression-interference.png" width="250" alt="Two-source interference"><br><sub>Two-source interference</sub></a></td><td align="center" valign="top"><a href="3d-expression.md#3d-expression-spiral"><img src="../images/cookbook/3d-expression-spiral.png" width="250" alt="Three-armed spiral"><br><sub>Three-armed spiral</sub></a></td></tr>
<tr><td align="center" valign="top"><a href="3d-expression.md#3d-expression-ackley"><img src="../images/cookbook/3d-expression-ackley.png" width="250" alt="Ackley function"><br><sub>Ackley function</sub></a></td><td align="center" valign="top"><a href="3d-expression.md#3d-expression-rastrigin"><img src="../images/cookbook/3d-expression-rastrigin.png" width="250" alt="Rastrigin function"><br><sub>Rastrigin function</sub></a></td><td align="center" valign="top"><a href="3d-expression.md#3d-expression-himmelblau"><img src="../images/cookbook/3d-expression-himmelblau.png" width="250" alt="Himmelblau function"><br><sub>Himmelblau function</sub></a></td></tr>
<tr><td align="center" valign="top"><a href="3d-expression.md#3d-expression-monkey-saddle"><img src="../images/cookbook/3d-expression-monkey-saddle.png" width="250" alt="Monkey saddle"><br><sub>Monkey saddle</sub></a></td><td align="center" valign="top"><a href="3d-expression.md#3d-expression-rose"><img src="../images/cookbook/3d-expression-rose.png" width="250" alt="Polar rose"><br><sub>Polar rose</sub></a></td><td align="center" valign="top"><a href="3d-expression.md#3d-expression-dunes"><img src="../images/cookbook/3d-expression-dunes.png" width="250" alt="Dunes (creases with abs)"><br><sub>Dunes (creases with abs)</sub></a></td></tr>
</table>

## [3D: Games](3d-games.md)

<table>
<tr><td align="center" valign="top"><a href="3d-games.md#3d-games-golf"><img src="../images/cookbook/3d-games-golf.png" width="250" alt="Golf on a surface"><br><sub>Golf on a surface</sub></a></td></tr>
</table>

## [Shapes](shapes.md)

<table>
<tr><td align="center" valign="top"><a href="shapes.md#shapes-shapes-in-axes"><img src="../images/cookbook/shapes-shapes-in-axes.png" width="250" alt="Shapes in an axes"><br><sub>Shapes in an axes</sub></a></td><td align="center" valign="top"><a href="shapes.md#shapes-toolbar"><img src="../images/cookbook/shapes-toolbar.png" width="250" alt="A toolbar of shapes"><br><sub>A toolbar of shapes</sub></a></td><td align="center" valign="top"><a href="shapes.md#shapes-draw-with-tool"><img src="../images/cookbook/shapes-draw-with-tool.png" width="250" alt="Draw with a tool"><br><sub>Draw with a tool</sub></a></td></tr>
<tr><td align="center" valign="top"><a href="shapes.md#shapes-move-resize-turn"><img src="../images/cookbook/shapes-move-resize-turn.png" width="250" alt="Move, resize and turn"><br><sub>Move, resize and turn</sub></a></td><td align="center" valign="top"><a href="shapes.md#shapes-yellow-handle"><img src="../images/cookbook/shapes-yellow-handle.png" width="250" alt="The yellow handle"><br><sub>The yellow handle</sub></a></td><td align="center" valign="top"><a href="shapes.md#shapes-changing-and-changed"><img src="../images/cookbook/shapes-changing-and-changed.png" width="250" alt="Changing and Changed"><br><sub>Changing and Changed</sub></a></td></tr>
<tr><td align="center" valign="top"><a href="shapes.md#shapes-undo-redo"><img src="../images/cookbook/shapes-undo-redo.png" width="250" alt="Undo and redo"><br><sub>Undo and redo</sub></a></td><td align="center" valign="top"><a href="shapes.md#shapes-type-in-shape"><img src="../images/cookbook/shapes-type-in-shape.png" width="250" alt="Type in a shape"><br><sub>Type in a shape</sub></a></td><td align="center" valign="top"><a href="shapes.md#shapes-select-with-rectangle"><img src="../images/cookbook/shapes-select-with-rectangle.png" width="250" alt="Select with a rectangle"><br><sub>Select with a rectangle</sub></a></td></tr>
<tr><td align="center" valign="top"><a href="shapes.md#shapes-view-mode-and-json"><img src="../images/cookbook/shapes-view-mode-and-json.png" width="250" alt="View mode, JSON and locked shapes"><br><sub>View mode, JSON and locked shapes</sub></a></td><td align="center" valign="top"><a href="shapes.md#shapes-draw-curve"><img src="../images/cookbook/shapes-draw-curve.png" width="250" alt="Draw a curve"><br><sub>Draw a curve</sub></a></td><td align="center" valign="top"><a href="shapes.md#shapes-draw-freeform"><img src="../images/cookbook/shapes-draw-freeform.png" width="250" alt="Draw a freeform"><br><sub>Draw a freeform</sub></a></td></tr>
<tr><td align="center" valign="top"><a href="shapes.md#shapes-elbow-connectors"><img src="../images/cookbook/shapes-elbow-connectors.png" width="250" alt="Elbow connectors"><br><sub>Elbow connectors</sub></a></td><td align="center" valign="top"><a href="shapes.md#shapes-edit-points-recipe"><img src="../images/cookbook/shapes-edit-points-recipe.png" width="250" alt="Edit points"><br><sub>Edit points</sub></a></td><td align="center" valign="top"><a href="shapes.md#shapes-points-context-menu"><img src="../images/cookbook/shapes-points-context-menu.png" width="250" alt="The points' context menu"><br><sub>The points' context menu</sub></a></td></tr>
<tr><td align="center" valign="top"><a href="shapes.md#shapes-gallery"><img src="../images/cookbook/shapes-gallery.png" width="250" alt="The shape gallery"><br><sub>The shape gallery</sub></a></td><td align="center" valign="top"><a href="shapes.md#shapes-scribble"><img src="../images/cookbook/shapes-scribble.png" width="250" alt="Scribble"><br><sub>Scribble</sub></a></td><td align="center" valign="top"><a href="shapes.md#shapes-pictures"><img src="../images/cookbook/shapes-pictures.png" width="250" alt="Pictures"><br><sub>Pictures</sub></a></td></tr>
</table>

## [Icons](icons.md)

<table>
<tr><td align="center" valign="top"><a href="icons.md#icons-icons-on-buttons"><img src="../images/cookbook/icons-icons-on-buttons.png" width="250" alt="Icons on buttons"><br><sub>Icons on buttons</sub></a></td><td align="center" valign="top"><a href="icons.md#icons-icons-from-svg-text"><img src="../images/cookbook/icons-icons-from-svg-text.png" width="250" alt="Icons from SVG text, on the data and as shapes"><br><sub>Icons from SVG text, on the data and as shapes</sub></a></td><td align="center" valign="top"><a href="icons.md#icons-icons-in-toolbar-and-menus"><img src="../images/cookbook/icons-icons-in-toolbar-and-menus.png" width="250" alt="Icons in a toolbar and in menus"><br><sub>Icons in a toolbar and in menus</sub></a></td></tr>
</table>

## [Ribbon](ribbon.md)

<table>
<tr><td align="center" valign="top"><a href="ribbon.md#ribbon-ribbon-recipe"><img src="../images/cookbook/ribbon-ribbon-recipe.png" width="250" alt="A ribbon"><br><sub>A ribbon</sub></a></td><td align="center" valign="top"><a href="ribbon.md#ribbon-commands"><img src="../images/cookbook/ribbon-commands.png" width="250" alt="Commands everywhere"><br><sub>Commands everywhere</sub></a></td><td align="center" valign="top"><a href="ribbon.md#ribbon-narrow-ribbon"><img src="../images/cookbook/ribbon-narrow-ribbon.png" width="250" alt="A narrow ribbon"><br><sub>A narrow ribbon</sub></a></td></tr>
<tr><td align="center" valign="top"><a href="ribbon.md#ribbon-groups-with-no-room"><img src="../images/cookbook/ribbon-groups-with-no-room.png" width="250" alt="Groups with no room"><br><sub>Groups with no room</sub></a></td><td align="center" valign="top"><a href="ribbon.md#ribbon-galleries"><img src="../images/cookbook/ribbon-galleries.png" width="250" alt="Galleries"><br><sub>Galleries</sub></a></td><td align="center" valign="top"><a href="ribbon.md#ribbon-contextual-and-key-tips"><img src="../images/cookbook/ribbon-contextual-and-key-tips.png" width="250" alt="Contextual tabs, key tips and a dark ribbon"><br><sub>Contextual tabs, key tips and a dark ribbon</sub></a></td></tr>
<tr><td align="center" valign="top"><a href="ribbon.md#ribbon-minimized-ribbon"><img src="../images/cookbook/ribbon-minimized-ribbon.png" width="250" alt="A minimized ribbon"><br><sub>A minimized ribbon</sub></a></td></tr>
</table>
