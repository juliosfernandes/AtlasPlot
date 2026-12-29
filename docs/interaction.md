[Home](README.md) · [Getting started](getting-started.md) · [Cookbook](cookbook/README.md) · [Figures](figures.md) · [Axes](axes.md) · [Layout](layout.md) · [Plottables](plottables.md) · **Interaction** · [Controls](controls.md) · [Designer](designer.md) · [Designer code](writing-designer-code.md) · [Colors & themes](colors-and-themes.md) · [Rendering & export](rendering.md) · [Architecture](architecture.md)

# Interaction

One `UserInputProcessor` per figure, `figure.Input` (namespace `AtlasPlot.Interactivity`), turns mouse and keyboard actions into
*intents* for the topmost axes under the mouse. Which gesture performs which intent is a table, `input.Bindings`,
that you can change entirely; what each intent does is another, `input.DefaultActions`. Both start with the same
defaults in every figure, 2D or 3D.

## The default bindings

| Gesture | Intent | What it does |
|---|---|---|
| left drag | `DragItem`, else `ZoomToRectangle` | drags the item under the mouse; elsewhere draws a rectangle: left to right zooms to it (green), right to left autoscales (red) |
| Ctrl + left drag | `SelectRegion` | left to right selects what is inside (blue), right to left deselects (gray) |
| left click, Ctrl + left click | `SelectItem` | selects the item under the mouse; with Ctrl, adds it |
| right drag | `Rotate` | rotates a 3D axes |
| right click | `ContextMenu` | raises `ContextMenuRequested` with the menu items |
| middle drag | `Pan` | moves the view |
| middle click | `AutoScale` | fits the view to the content |
| wheel | `Zoom` | zooms at the cursor; over an axis of a 2D axes (its tick labels or label), that axis only |
| moving the mouse | `Hover` | highlights the item under the mouse |
| A, Delete, Escape | `AutoScale`, `Delete`, `ClearSelection` | Delete does nothing until the application says what it deletes |
| 0, 1, 2, 3 | `SetView` | shows a 3D axes isometric, from Z (XY), from Y (XZ), from X (YZ) |

Moving the view (pan, zoom, rotate, autoscale) uses the axes' capabilities: an axes without one ignores the intent,
as a 2D axes ignores Rotate. Selection, hover and dragging are methods of every axes, which passes them on to its
plottables ([Plottables](plottables.md#capabilities)). The built-in 3D plottables select only when
`IsSelectionEnabled` is true and highlight what is under the mouse only when `IsHighlightEnabled` is true (both off
by default: a click or a tap on a surface does not light up a node or a face). In 3D, zooming to a rectangle centers the view on it and fits
its larger side to the view. While a selection rectangle is dragged, the plottables that can (`ISelectionPreview`:
`Scatter2D` and the 3D scatter) show what it would select or deselect before the button is released. The recipe
[The gestures and their intents](cookbook/interaction.md) prints the table.

An axes can turn gestures off: `axes.Disable(FigureIntent.Pan, FigureIntent.Zoom)` (and `Enable`), or
`IsInteractive = false` for every gesture but the context menu, as MATLAB's `disableDefaultInteractivity`; code can
still change it. `axes.PartAt(pixel)` tells which part of an axes is under a pixel: the data area, the tick labels or
the label of an axis (and which axis), the title, or a margin.

## Touch (Blazor, Avalonia)

On a phone or a tablet, `FigureView` turns touches into the same mouse actions, so the bindings above decide what
they do. In the browser a pen counts as a finger; a mouse keeps its own gestures. `TouchGestures = false` turns this off.

| Touch | Sent as | What it does by default |
|---|---|---|
| tap | left click | selects the item; on a player bar or a button, presses it |
| drag on a player bar, slider or button | left drag | moves the time cursor, the slider |
| one-finger drag elsewhere | right drag on a 3D axes, middle drag on a 2D axes | rotates a 3D view, pans a 2D view |
| two fingers, pinching | wheel steps (`WheelZoomFactor`) | zooms at the middle of the fingers |
| two fingers, moving together | middle drag | pans |
| two-finger tap | middle click | autoscales |
| long press (half a second) | right click | opens the context menu |

The page does not scroll or zoom while a finger is on the figure; the context menu stays inside it.

## Drag modes

`figure.Input.DragMode` says what a left drag with no key, and a drag of one finger, do over an axes, as MATLAB's zoom,
pan and brush modes: `FigureIntent.Pan`, `ZoomToRectangle`, `SelectRegion` or an intent of your own (an item under
the pointer is still dragged first). Null, the default, leaves it to the bindings, and a finger moves the view. On a
phone, where a finger cannot hold Ctrl or another button, a mode is how it zooms to a rectangle or selects; two fingers
still pinch and pan. `AxesToolbar.AddTo(axes)` puts buttons for the modes in the corner of an axes
([Zoom, pan and select buttons, for a phone](cookbook/plot-controls.md#interaction-phone-toolbar)).

## Pointer events, routed events and drag and drop

As in Avalonia, every element has `PointerPressed`, `PointerMoved` and `PointerReleased` (`e.GetPosition(element)`,
`e.GetCurrentPoint(element).Properties.IsLeftButtonPressed`, `e.KeyModifiers`, `e.Pointer.Type`, `ClickCount`). They are
routed events: raised on the element under the pointer, then on the containers holding it, until a handler sets
`Handled` (a handled press keeps the press from the element itself and from the gestures). `AddHandler(routedEvent,
handler)` listens to any of them on a container, and `RaiseEvent` raises one of your own (`new RoutedEvent<TArgs>(...)`).
The element pressed gets the moves and the release that follow, wherever the pointer goes.

Drag and drop has the API of Avalonia 11.2:

- **A source** calls `DragDrop.DoDragDrop(e, data, allowedEffects)` in a `PointerPressed` or `PointerMoved` handler,
  with a `DataObject` holding the data (`data.Set(DataFormats.Text, "...")`, or formats of its own). The task ends with
  what the drop did; with `DragDropEffects.Move`, the source removes what it gave.
- **A target** says `DragDrop.SetAllowDrop(element, true)` and listens to `DragDrop.DragEnterEvent`, `DragOverEvent`
  (where it sets `e.DragEffects`: `None` refuses), `DragLeaveEvent` and `DropEvent`. The effect starts as what the
  modifier keys ask for among what the source allows: Ctrl copies, Shift moves, Alt (or Ctrl+Shift) links, else move.
  While a drag rests, DragOver comes again a few times a second.
- **Lists and trees**: `CanDragItems` lets the mouse drag the rows (the selection, when the row pressed is in it); a
  list or tree that allows drops places the rows dropped: before or after a row, inside a node (the middle of its row),
  moved or copied with Ctrl, and raises `ItemsDropped`. A line or a box shows where; the rows scroll by the edges and a
  closed node opens when the pointer rests on it. Other data dropped on a list goes to your `DropEvent` handlers, and
  `GetDropLocation(e)` says where. With a finger, a drag on the rows still scrolls them.

With the system's drag and drop, the data also comes from other programs and goes to them:

| Control | Drags from the figure | Drops on the figure |
|---|---|---|
| WinForms `FigureControl` | OLE (`Control.DoDragDrop`): text and files for other programs, every format within the program | OLE: text, files, and the formats of the program |
| native `FigureForm` | OLE, done by the window itself (the thread must be STA: `[STAThread]` on `Main`) | OLE: text and files; `AllowFileDrop` and `FilesDropped` still take the files that no element took |
| Avalonia `FigureView` | Avalonia's `DragDrop.DoDragDrop` | Avalonia's drag events: text, files, other formats |
| Blazor `FigureView` | in the figure only (a browser starts drags from page elements) | text and files of other programs; a file has no path (`TryGetLocalPath` is null) and is read with `OpenReadAsync` |

A drag of the system shows the system's cursor; in the figure only (Blazor, or with no control), a ghost by the pointer
shows the data and the effect, and Esc cancels the drag ([Drag and drop](cookbook/drag-and-drop.md)).

## Controls and clickable plottables

The whole list of controls, what they share and their names in other libraries: [Controls](controls.md).

A plottable or an element can react to the pointer itself, like a button. `IClickable` is told when the left button
(or a finger) goes down on it and comes back up (`IsClick` when over it); while pressed it keeps the pointer, and the
press does not start a gesture. `IHoverable` is told when the mouse comes over it and leaves. Plottables are found by
the hit test of their axes, so a 3D object behind another does not get the pointer; elements by their rectangle.

- Every 3D plottable has the events `Pressed`, `Released`, `Clicked`, `PointerEntered` and `PointerExited`: listening
  to them makes it clickable or hoverable ([Clickable 3D objects](cookbook/plot-controls.md#controls-clickable3-d)).
- `Button2D` is a button on a 2D plot, tied to a point of the data; `Button` is a button placed in the figure.
- Both are drawn with a `ControlStyle`: corner radius, padding, font, colors for each state (normal, under the mouse,
  pressed, disabled), border and shadow. The presets `Light`, `Dark`, `Accent(color)` and `Outline(color)` are
  starting points; `ControlPainter` draws your own controls the same way.
- `ToggleSwitch` is an on/off control (`IsChecked`, `IsCheckedChanged`), and `CheckBox` is one that looks like a check box. Its `ToggleStyle` presets are different designs: `Fluent`
  (the default), `Ios`, `Material`, `Square`, `Labeled` (ON / OFF in the track) and `Checkbox`; the knob slides while a control
  shows the figure.
- `Slider` sets a value between `Minimum` and `Maximum`, on the ticks with `IsSnapToTickEnabled` (`TickFrequency`), horizontal or vertical: drag the thumb,
  click on the track, or use the wheel and the arrow keys over it (`ValueChanged`). `SliderStyle` presets: `Fluent` (the default), `Modern`,
  `Material`, `Minimal`, `Bar`, `Dark`.
- Menus are drawn in the figure too: `ContextMenu.Show` opens one anywhere, `DropDownButton` drops one down below a
  button, `Menu` is a bar of menus. Their items are `MenuItem`s, with check marks (`MenuItem.Check`),
  shortcuts, separators and submenus (`MenuItem.Submenu`); `MenuStyle` (`Light`, `Dark`, `Accent`) is their
  look. The arrow keys move through an open menu, Enter chooses, Escape or a click outside closes it.
- A `FigureCommand` describes once what the user can do: its text, icon, shortcut, action, whether it can run
  (`CanExecute`) and an on/off state (`IsChecked`, or `FigureCommand.Toggle`). Ribbon buttons, menu items
  (`new MenuItem(command)`) and quick access buttons show and run it, all grayed out or checked together, and
  a `Ribbon` binds the shortcuts of its commands in the whole figure.
- `TitleBar` is a window's title bar drawn in the figure (icon, title, minimize, maximize, close). Docked along the
  top, it moves the window, maximizes it on a double click and runs its buttons through `Figure.Window`, which the
  WinForms and Avalonia controls give their figure (in a browser there is none, and the buttons only raise
  `ButtonClicked`). `FigureControl.ReplaceTitleBar()` (WinForms) and `FigureView.ReplaceTitleBar()` (Avalonia) put
  one in place of the window's own bar; the window is still resized from its edges. `TitleBarHost` (WinForms) does it for
  a form of ordinary controls or an MDI child.
- `Ribbon` is Office's ribbon: tabs of groups of large, medium and small buttons (plain, toggle, drop-down, split),
  galleries and any control of the figure, an application menu and quick access buttons. Docked along the top, its
  groups shrink and then fold into buttons when the figure is narrow; it minimizes to its tabs, has contextual tabs,
  and shows key tips with Alt. Along the bottom it is the same upside down, its popups opening above it; on the left
  or right side it is a rail of tabs (`RibbonTab.Icon` over each title) beside a panel of groups one below the
  other. It can also be docked in a panel. See [Ribbon](cookbook/ribbon.md).
- `Menu` follows its side too: along the bottom its menus open above it; on a side its titles stand one below the
  other and their menus open toward the figure.
- `HoverPanel` is a button (a gear, or `Tune`, `Menu`, `Dots`, `Info`, `Palette`, or `DrawIcon` for your own picture)
  that opens a panel of controls when the mouse comes over it; it stays open while the mouse is over the button or
  the panel, and closes shortly after it leaves (`CloseDelay`; `ClosesOnLeave = false` keeps it until a click
  outside). On a touch screen a tap opens it and a tap outside closes it. `panel.Add(control)` stacks any element in
  it; `PanelStyle` (`Light`, `Dark`, `Glass`) is its look, and `Side` where it opens.
- Choosing one option: `SegmentedControl` (a row of segments with a sliding thumb; `SegmentedStyle` presets `Light` (the default), `Ios`,
  `Accent`, `Outline`, `Dark`), `ComboBox` (the chosen option, with a menu of the others) and `RadioGroup` (radio
  buttons, in a column or a row; `RadioStyle`). Each raises `SelectionChanged`.
  `RadioButton` is one choice as a control of its own (`GroupName`).
- `figure.Tooltips()` shows a short text where the mouse rests (after `Delay`): `Set(element, text)` gives an element
  one, and `Providers` give one anywhere else (such as the coordinates or the point under the mouse).
  `TooltipStyle` presets: `Light` (the default), `Dark`, `Frosted`.
- `RangeSlider` sets a range with two thumbs (`LowerValue`, `UpperValue`, `MinimumRange`; drag between the thumbs to
  move the range), in a `SliderStyle`. `NumericUpDown` steps a number with its arrows, the wheel, the arrow keys or a
  sideways drag (`ValueChanged`); a click on the number, or typing, edits it: Enter keeps it, Escape does not (`BeginEdit`, `CommitEdit`,
  `CancelEdit`, `IsEditing`).
- `TextBox` is a one-line text field. In a control (WinForms, Avalonia, the browser) the system edits it: while it
  has the keyboard, a borderless native text box sits over its text in its font and colors, so selection, input
  methods, the clipboard and a phone's keyboard behave as everywhere else (`FigureHost.TextEditStarted`,
  `TextEditSession`); the figure draws the field's box and focus ring. Without a control (an image, a test) the
  field edits itself: caret, selection, Backspace, Delete, the arrows, Home, End, Ctrl+A. `TextChanged`, and
  `Submitted` on Enter; a click elsewhere or Escape ends the editing. Ctrl+Z and Ctrl+Y undo and redo what was typed (`Undo`,
  `Redo`; the native box has the system's).
- `ColorPicker` shows a color and opens a panel with a saturation and brightness square, a hue bar, an opacity bar
  and swatches (`ColorChanged`, live while dragging).
- `ColorView` is the chooser itself, as an element that stays in place (`PreferredSize`, `ColorChanged`): a figure
  holding only one makes a color chooser for any application, as the WinForms and Blazor property inspectors do.
- `HoverPanel.AddTab` splits a panel into tabs; the controls added after it go in that tab.
- `ProgressBar` shows how much is done (`Value`, from `Minimum` to `Maximum`: 0 to 100) as a bar or a ring (`ProgressStyle.Ring`); `IsIndeterminate` runs a
  segment along it, or spins the ring, while a control shows the figure.
- `TabControl` shows one of its pages (`TabItem`) at a time ([recipe](cookbook/containers.md#containers-tabs)): a click on a tab, or the
  arrows, Home and End while it has the keyboard. Tabs that do not fit scroll with the wheel or the arrows at their end.
- Containers (see [Layout](layout.md)): `ScrollViewer`, `GroupBox`, `Expander`, `FloatingWindow` (drag its title bar;
  collapse and close buttons) and `Dialog` (modal: `Dialog.Show(figure, title, message, buttons)`, Enter and
  Escape, `Closed` and `Result`).
- `figure.Toasts().Show(message, kind, seconds, actionText, action)` shows a notification in a corner (`Position`,
  `ToastStyle`), with the icon of its kind, a close button and an optional action; the mouse over it pauses its time.
- For plots: `ViewCube.AddTo(axes3d)` (the CAD navigation cube: click a face, an edge or a corner to look from
  there), `NavigationPad.AddTo(axes)` (joystick, arrows, zoom and home buttons for a touch screen),
  `OverviewNavigator.AddTo(main, overview)` (a window over an overview plot that sets the main plot's X range),
  `StatusBar.AddTo(figure)` (what is under the mouse, and the application's `Items`), `ColorRangeBar` (an
  interactive colorbar: drag its handles to set the range the colors spread over), `ColormapPicker` (a combo box of
  colormaps with their gradients; menu items take an `Icon`), and `LegendView(axes)` (the legend as a list: check
  boxes show and hide plottables, `PlottableHovered`).
- Values and input: `Knob` (rotary; drag, wheel, keys; double click resets), `Gauge` (a dial with `Zones`, a needle
  or a filled arc), `AutoCompleteBox` (a text field with suggestions from `ItemsSource` or `SuggestionProvider`; ↑ ↓ Enter,
  `SelectionChanged`), `ChipGroup` (chips that select and remove), `CalendarDatePicker` (a date and time with a
  `Calendar`), and `DataGrid` (a list whose cells are edited in place; `CellEditEnding` can refuse, `CellEditEnded`).
- `ListBox` and `TreeView` show `ViewItem`s: text, an optional check box (`IsChecked`) and color swatch (`Swatch`),
  the values of other `Columns` (with a header), and in a tree their `Items`. Only the rows in view are drawn, so
  a list may hold many thousands. The wheel, a drag on the rows or the scroll bar scroll them; columns that do not fit
  scroll sideways (a second bar, Shift and the wheel, a drag; `FrozenColumnCount` keeps the first ones in place,
  `HorizontalScrollBarVisibility = Disabled` cuts them instead), and only those in view are drawn; `SelectionMode`
  (`None`, `Single`, `Multiple` with Ctrl, Shift and Ctrl + A, `MultipleSameLevel` on one level of a tree, `Toggle` with plain clicks; from code `SelectedItems`,
  `SelectRange`, `SelectAll`, `UnselectAll`); the arrow keys, Space (check) and Enter (activate) work while
  the mouse is over them. Events: `SelectionChanged`, `ItemChecked`, `ItemHovered`, `ItemActivated` (a double
  click), `ItemExpanded`. `AlwaysSelected` never lets the selection become empty, and `HideSelection = true`
  highlights it only while the control has the keyboard focus. In a tree, `ExpanderKind = PlusMinus` opens the nodes
  with + and − boxes instead of arrows, and `ShowLines` draws the lines of the hierarchy. `ScrollIntoView(item)`
  expands the parents of a node and scrolls to it; setting `SelectedItem` does too. A tree keeps the list of its open
  nodes between frames: after changing a node's `Items` directly (not with `Add`), call the tree's `Invalidate`. `ListStyle` presets: `Light`, `Dark`, `Frosted`, `FrostedDark`.
- Frosted glass: `BackdropBlur` in a `PanelStyle` or a `MenuStyle` blurs what lies below, under a translucent fill
  (presets `Frosted` and `FrostedDark`). The plot below is drawn again, blurred, only where the glass is, also over
  a GPU-drawn 3D axes; SVG and PDF leave the blur out.
- The context menu is such a menu, the same in every control, with `figure.Input.ContextMenuStyle` as its look.
  Set `figure.Input.DrawsContextMenus = false` for the control's native menu instead.

## Changing the gestures

A gesture is a click, double click, drag, wheel, key or mouse move, with the modifier keys that must be held
(`Gesture.Drag(MouseButton.Left, Modifiers.Shift)`, `Gesture.KeyPress('R')`, `Gesture.Wheel(Modifiers.Control)`).
Modifiers match exactly: a left drag with Ctrl held is not a left drag.

- `input.Bindings.Bind(gesture, intent)` adds a binding after the gesture's others; `BindFirst` puts it before them.
- `Unbind(gesture)`, `Unbind(intent)` and `Unbind(gesture, intent)` remove bindings; `Clear()` removes them all,
  `RestoreDefaults()` brings the defaults back.
- `Bind(gesture, intent, setup)` sets values of the action, as the defaults do for Ctrl + left click
  (`e => e.AddToSelection = true`) and the view keys (`e => e.View = ViewPreset.XY`).
- `input.Bindings.GesturesFor(intent)` says which gestures perform an intent, for menus and help.

A gesture can have several bindings, tried in order. A click, double click, key or wheel goes on to the next binding
while an intent changes nothing, so an intent of yours bound first takes only what it uses (a click on your button)
and leaves the rest to the defaults (selection). A drag goes to the first intent that takes it.

What a drag does depends on its intent's `DragKind`:

| `DragKind` | Like | The intent is performed |
|---|---|---|
| `Continuous` | `Pan`, `Rotate` | at the start (`Phase` Begin), as the mouse moves (Move, with `Delta`) and on release (End) |
| `Rectangle` | `ZoomToRectangle`, `SelectRegion` | on release, with the `Rectangle`; drawn right to left, its `Reverse` intent instead |
| `Item` | `DragItem` | Begin, Move, End; it takes the drag only when its Begin changed something (an item was grabbed) |

The rectangle of each rectangle intent has its look in `input.RectangleStyles`, set with `input.SetRectangleStyle(intent, style)`. `WheelZoomFactor`,
`RotationDegreesPerPixel`, `DragThreshold` and `DoubleClickMilliseconds` tune the gestures.

Recipes: [Mouse and keyboard](cookbook/interaction.md), also for 3D axes.

## Changing what an action does

Every action goes through these steps, and each can be changed:

1. **Gesture**: the control passes mouse and keyboard actions to `input.Process(...)`.
2. **Bindings**: `input.Bindings` turns the gesture into an intent. Your own `IFigureResponse` gestures, in
   `input.Responses`, see every action first.
3. **Before**: `input.ActionStarting` can set `Cancel`, change `Target`, change `Intent` or its values.
4. **Action**: `input.DefaultActions[intent]` does it. `input.SetDefaultAction(intent, action)` changes what an intent does.
5. **After**: `input.ActionCompleted` reports what was done.

## Intents and gestures of your own

- **Add an intent**: `new FigureIntent("Name")`, with a `HitTestPurpose` to get `e.Hit` filled in and a `DragKind`
  for a drag; give it an action with `input.SetDefaultAction` and bind gestures to it (recipes:
  [A new intent: a button in the axes](cookbook/interaction.md), [A drag intent of your own](cookbook/interaction.md)).
- **Intercept an intent**: `ActionStarting` sees every action before it runs. Act on any object, ScottPlot's
  plottables included, and set `Cancel` to skip the default; a cancelled click is used up.
- **Wrap a default action**: keep the old action from `input.DefaultActions[intent]` and set one that handles its
  own case and passes the rest on (recipe: [Drag a ScottPlot object](cookbook/selection.md#dragging-drag-scott-plot-line)).
- **Add a gesture the table cannot express**: implement `IFigureResponse` and add it to `input.Responses`; for a 3D
  axes, derive from `Axes3DResponse`, which works in the axes' viewport pixels (recipes:
  [Your own response](cookbook/interaction.md#3d-interaction-click-to-mark)).

## Shapes of your own

`axes.Shapes` draws and edits lines, boxes, paths and the shapes of the gallery ([recipes](cookbook/shapes.md)). A kind of shape
of the application's own has the same editing: selection, moving, resizing, turning, text, copies, undo, `Changing` and
`Changed`, JSON.

- **Only an outline**: `ShapeRegistry.RegisterOutline` (code that adds it to a path, with yellow handles) or
  `RegisterSvgPath`, then `ShapeRegistry.Create`. No class is needed.
- **A class**: derive from `Shape2D`, or from `LineShape` or `PathShape` to start from their editing. Everything is in
  local pixels: from the center of the shape's box, y down, before it is turned or flipped.

| To | Override |
|---|---|
| draw | `AddOutline`; `DrawDetails` over it, `DrawBody` to paint the outline another way, `GetTextRect` for its text |
| be found by the mouse | nothing (its outline), or `HitsShape`; `GetCursor` |
| have handles | `GetAdjustHandles` and `SetAdjustment` for a proportion (`Adjustments`); `GetHandles` and `OnHandleDragged` for anything |
| have gestures | `OnPressed` (true takes the drag), `OnDragged`, `OnReleased`, `OnDoubleClick`, `OnKey`, `AddMenuItems` |
| refuse some editing | `CanMove`, `CanResize`, `CanRotate`, `KeepsProportions`, `CanEditPoints`, `HasText` |
| keep data | `WriteData` and `ReadData`: the same values go to JSON, copies and undo |

A gesture's steps each start from the shape as it was when the button was pressed, so they set values from where the mouse
is; the whole gesture is one step of undo, and `Changing` can limit its data (`e.Proposed.Data`).

- **Read it from JSON**: `ShapeRegistry.Register<MyShape>()` when the application starts. A kind that is not registered is
  left out when a file is read, so register before `LoadJson`.
- **Draw it with the mouse**: a `ShapeToolDefinition`, with a drag, a click for each point or by hand (`Gesture`), used as
  `shapes.CustomTool` or from a button (`toolbar.AddTool`; `ShapeRegistry.RegisterTool` for every toolbar).

The shapes of the cookbook's recipes:

<!-- include: src/tests/AtlasPlot.Cookbook/Cookbook/SampleShapes.cs -->
```cs
using System;
using System.Collections.Generic;
using AtlasPlot.Controls;
using AtlasPlot.Interactivity;
using AtlasPlot.Shapes;
using SkiaSharp;
using Color = ScottPlot.Color;
using Coordinates = ScottPlot.Coordinates;
using Pixel = ScottPlot.Pixel;

namespace AtlasPlot.Cookbook
{
    /// <summary>
    /// A shape of the application's own: a dial whose needle is dragged by its handle. A click inside the dial turns the
    /// needle there, a double click on its handle rounds the value, and the keys + and − change it.
    /// </summary>
    public class DialShape : Shape2D
    {
        /// <summary>A dial, for JSON and copies.</summary>
        public DialShape()
        {
            FillStyle.Color = new Color(248, 250, 252);
            LineStyle.Color = new Color(71, 85, 105);
            LabelStyle.ForeColor = new Color(51, 65, 85);
        }

        /// <summary>A dial around <paramref name="center"/>.</summary>
        public DialShape(Coordinates center, double width, double height, double value) : this()
        {
            Center = center;
            Width = width;
            Height = height;
            Value = value;
        }

        // its name in JSON
        public override string Kind { get { return "Dial"; } }

        // ---- what it keeps of its own

        private double value;

        /// <summary>What the needle shows, from 0 to 100.</summary>
        public double Value { get { return value; } set { this.value = Math.Max(0, Math.Min(100, value)); } }

        /// <summary>The color of the needle and of the arc behind it.</summary>
        public Color NeedleColor { get; set; } = new Color(220, 38, 38);

        // the same values go to JSON, to copies (Ctrl + D) and to undo
        protected override void WriteData(ShapeData data)
        {
            data.Set("value", Value);
            data.Set("needle", NeedleColor);
        }

        protected override void ReadData(ShapeData data)
        {
            Value = data.GetDouble("value", 0);
            NeedleColor = data.GetColor("needle", new Color(220, 38, 38));
        }

        // ---- how it looks: local pixels, from the center of its box, before it is turned

        protected override void AddOutline(SKPath path, float hw, float hh) { path.AddOval(new SKRect(-hw, -hh, hw, hh)); }

        protected override void DrawDetails(SKCanvas canvas, float hw, float hh)
        {
            var arc = new SKRect(-0.8f * hw, -0.8f * hh, 0.8f * hw, 0.8f * hh);
            using (var line = new SKPaint { Style = SKPaintStyle.Stroke, StrokeWidth = 5, IsAntialias = true })
            {
                line.Color = new SKColor(203, 213, 225);
                canvas.DrawArc(arc, 135, 270, false, line);
                line.Color = new SKColor(NeedleColor.R, NeedleColor.G, NeedleColor.B);
                canvas.DrawArc(arc, 135, (float)(2.7 * Value), false, line);
                line.StrokeWidth = 3;
                Pixel tip = Tip(hw, hh);
                canvas.DrawLine(0, 0, tip.X, tip.Y, line);
                line.Style = SKPaintStyle.Fill;
                canvas.DrawCircle(0, 0, 5, line);
            }
        }

        protected override SKRect GetTextRect(float hw, float hh) { return new SKRect(-0.5f * hw, 0.4f * hh, 0.5f * hw, 0.9f * hh); }

        // ---- the mouse and the keys

        protected override IReadOnlyList<ShapeHandle> GetHandles(float hw, float hh)
        {
            return new[] { new ShapeHandle("needle", Tip(hw, hh)) { Look = ShapeHandleLook.Diamond } };
        }

        protected override void OnHandleDragged(ShapeGesture g) { PointAt(g); }

        // a press inside the dial is a gesture of its own; near its edge the drag moves the shape, as usual
        protected override bool OnPressed(ShapeGesture g)
        {
            double x = g.Position.X / g.HalfWidth, y = g.Position.Y / g.HalfHeight;
            return IsSelected && x * x + y * y < 0.7 * 0.7;
        }

        protected override void OnDragged(ShapeGesture g) { PointAt(g); }

        protected override void OnReleased(ShapeGesture g) { PointAt(g); }

        protected override bool OnDoubleClick(ShapeGesture g)
        {
            if (g.Handle == null) return false;   // on the dial: its text, as usual
            Value = 10 * Math.Round(Value / 10);
            return true;
        }

        protected override bool OnKey(Key key, Modifiers modifiers)
        {
            if (key.Equals(Key.Character('+'))) { Value += 5; return true; }
            if (key.Equals(Key.Character('-'))) { Value -= 5; return true; }
            return false;
        }

        protected override void AddMenuItems(IList<MenuItem> items, ShapeGesture g)
        {
            items.Add(new MenuItem("Back to Zero", () => Layer.Edit(() => Value = 0)));
        }

        /// <summary>It would no longer be a dial.</summary>
        public override bool CanEditPoints { get { return false; } }

        private Pixel Tip(float hw, float hh)
        {
            double a = (135 + 2.7 * Value) * Math.PI / 180;
            return new Pixel((float)(0.62 * hw * Math.Cos(a)), (float)(0.62 * hh * Math.Sin(a)));
        }

        private void PointAt(ShapeGesture g)
        {
            double angle = Math.Atan2(g.Position.Y / g.HalfHeight, g.Position.X / g.HalfWidth) * 180 / Math.PI;
            double turned = ((angle - 135) % 360 + 360) % 360;
            if (turned > 270) turned = turned > 315 ? 0 : 270;   // between the two ends: the nearer one
            Value = turned / 2.7;
        }
    }

    /// <summary>A line that says how long it is, in the units of the axes.</summary>
    public class MeasureShape : LineShape
    {
        /// <summary>A measure, for its tool, JSON and copies.</summary>
        public MeasureShape()
        {
            StartCap = EndCap = LineCap.Arrow;
            LabelStyle.ForeColor = new Color(30, 41, 59);
        }

        public override string Kind { get { return "Measure"; } }

        /// <summary>What follows the number.</summary>
        public string Unit { get; set; } = "";

        protected override void WriteData(ShapeData data) { data.Set("unit", Unit); }

        protected override void ReadData(ShapeData data) { Unit = data.GetString("unit", ""); }

        protected override void DrawDetails(SKCanvas canvas, float hw, float hh)
        {
            double dx = End.X - Start.X, dy = End.Y - Start.Y;
            string text = Math.Sqrt(dx * dx + dy * dy).ToString("0.00") + (Unit.Length > 0 ? " " + Unit : "");
            using (var paint = new SKPaint { TextSize = LabelStyle.FontSize, TextAlign = SKTextAlign.Center, IsAntialias = true })
            {
                paint.Color = new SKColor(LabelStyle.ForeColor.R, LabelStyle.ForeColor.G, LabelStyle.ForeColor.B);
                // the canvas is turned with the line: right to left, the text would be upside down
                if (canvas.TotalMatrix.ScaleX < 0) canvas.RotateDegrees(180);
                canvas.DrawText(text, 0, -6, paint);
            }
        }
    }
}
```
<sub>source: [`src/tests/AtlasPlot.Cookbook/Cookbook/SampleShapes.cs`](../src/tests/AtlasPlot.Cookbook/Cookbook/SampleShapes.cs)</sub>
<!-- /include -->
