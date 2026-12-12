[Home](README.md) · [Getting started](getting-started.md) · [Cookbook](cookbook/README.md) · [Figures](figures.md) · [Axes](axes.md) · [Layout](layout.md) · [Plottables](plottables.md) · **Interaction** · [Colors & themes](colors-and-themes.md) · [Rendering & export](rendering.md) · [Architecture](architecture.md)

# Interaction

One `UserInputProcessor` per figure (namespace `AtlasPlot.Interactivity`) turns mouse and keyboard actions into
*intents* for the topmost axes under the mouse. The gestures are the same in every figure, 2D or 3D; a gesture whose
capability the axes lacks (rotating a 2D axes) does nothing.

| Intent | Default gesture | What does it |
|---|---|---|
| `Pan` | middle drag | `IPannable` |
| `Zoom` | wheel, at the cursor | `IZoomable` |
| `Rotate` | right drag (3D) | `IRotatable` |
| `ZoomToRectangle` | left drag, left to right (green rectangle) | `IZoomToRectangle` |
| `AutoScale` | left drag right to left (red rectangle), middle click, the A key | `IAutoScalable` |
| `SelectRegion` / `DeselectRegion` | Ctrl + left drag, left to right (blue) / right to left (gray) | `axes.SelectRegion`, passed to `ISelectableRegion` plottables |
| `SelectItem` | left click (Ctrl adds) | `axes.Select`, passed to the `ISelectable` plottable hit |
| `ContextMenu` | right click | the `ContextMenuRequested` event |
| `Hover` | moving the mouse | `axes.Hover`, passed to `IHighlightable` plottables |
| `DragItem` | left drag that starts on a draggable item (Begin, Move, End) | `axes.BeginDrag`, `DragTo`, `EndDrag`, passed to the `IDraggable` plottable hit |
| `Delete` | the Delete key | nothing: the application decides what it deletes |
| `ClearSelection` | Escape | `axes.ClearSelection` on every axes |
| `SetView` | the keys 0 (isometric), 1 (XY), 2 (XZ), 3 (YZ), over a 3D axes | `Axes3D.SetView` |

Moving the view (pan, zoom, rotate, autoscale) uses the axes' capabilities: an axes without one ignores the
intent, as a 2D axes ignores Rotate. Selection, hover and dragging are methods of every axes, which passes them on to
its plottables.

In 3D, zooming to a rectangle centers the view on it and fits its larger side to the view. The rectangles are drawn
while dragging, as figure overlays; their look is set by `RectangleStyle` on the `MouseDragRectangle` response.
A left drag that starts on a draggable item moves it instead of drawing a rectangle; the axes pass hover, selection
and dragging on to the plottables that can take them ([Plottables](plottables.md#capabilities)).

## Changing what an action does

Every action goes through five steps, and each can be changed:

1. **Gesture**: the control passes mouse and keyboard actions to `input.Process(...)`.
2. **Intent map**: `input.Responses`, the gestures, tried in order. Remove, replace or insert responses to change
   which gesture does what.
3. **Before**: `input.ActionStarting` can set `Cancel`, change `Target`, change `Intent` or its values.
4. **Default action**: `input.DefaultActions[intent]` does it through the target's capability. Replace an entry to
   change what an intent does.
5. **After**: `input.ActionCompleted` reports what was done.

Recipes: [Mouse and keyboard](cookbook/interaction.md).

## Interactions with any plottable

Capabilities are one way for a plottable to react to the mouse, not the only one. Any plottable, ScottPlot's
included, can be changed by an interaction the application adds:

- **Intercept an intent**: `ActionStarting` sees every action before it runs. Act on any object and set `Cancel` to
  skip the default.
- **Wrap a default action**: keep the old action from `input.DefaultActions[intent]` and register one that handles its
  own case and passes the rest on (recipe: [Drag a ScottPlot object](cookbook/dragging.md)).
- **Add an intent**: `new FigureIntent("Name")` (optionally with a `HitTestPurpose`, to get `e.Hit` filled in),
  register its action in `input.DefaultActions` and map a gesture to it, such as
  `input.Responses.Insert(0, new MouseClick(StandardMouseButtons.Left, myIntent))`. A click whose action changes
  nothing goes on to the next response, so the built-in selection still gets the other clicks (recipe:
  [A new intent: a button in the axes](cookbook/interaction.md)).
- **Add a gesture**: implement `IFigureResponse` and insert it in `input.Responses`. It receives every mouse and
  keyboard action, finds the axes with `input.AxesAt(pixel)`, and converts pixels with `Axes2D.GetCoordinates` and
  `GetPixel`.

