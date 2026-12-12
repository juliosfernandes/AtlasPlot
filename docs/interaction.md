[Home](README.md) · [Getting started](getting-started.md) · [Cookbook](cookbook/README.md) · [Figures](figures.md) · [Axes](axes.md) · [Layout](layout.md) · [Plottables](plottables.md) · **Interaction** · [Colors & themes](colors-and-themes.md) · [Rendering & export](rendering.md) · [Architecture](architecture.md)

# Interaction

*Planned.* The same gestures in every figure, 2D or 3D. A gesture that needs a capability the axes lacks (rotating a 2D
axes) does nothing.

| Intent | Gesture |
|---|---|
| Pan | middle drag |
| Zoom | wheel, at the cursor |
| Rotate (3D) | right drag |
| Zoom to rectangle / reset | left drag: left to right zooms to the rectangle (green), right to left resets the scale (red) |
| Select / deselect in a rectangle | Ctrl + left drag: left to right selects, right to left deselects |
| Select an item | left click |
| Autoscale | middle click, or the A key |
| Context menu | right click |

In 3D, zooming to a rectangle centers the view on the rectangle and fits its larger side to the view. The rectangles
are drawn while dragging, in styles you can change.

## Changing what an action does

Every action goes through the same steps, and you can step in at each one:

1. **Gesture**: mouse or keyboard input.
2. **Intent map**: gesture → intent. Remap here to change the gesture.
3. **Before event** (for example `RegionSelecting`): see the intent, the target and the rectangle; cancel, change the
   target or change the intent.
4. **Default action**: the capability runs. Replace the response to change the action.
5. **After event** (for example `RegionSelected`): learn the result.
