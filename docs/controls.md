[Home](README.md) · [Getting started](getting-started.md) · [Cookbook](cookbook/README.md) · [Figures](figures.md) · [Axes](axes.md) · [Layout](layout.md) · [Plottables](plottables.md) · [Interaction](interaction.md) · **Controls** · [Colors & themes](colors-and-themes.md) · [Rendering & export](rendering.md) · [Architecture](architecture.md)

# Controls

Controls are drawn in the figure, by the same Skia canvas as the plots: they look the same in WinForms, Avalonia,
the browser and in exported images, and they can sit over a plot, in a panel, or anywhere a placement puts them.
Recipes: [Applications](cookbook/applications.md), [Controls](cookbook/controls.md), [Containers](cookbook/containers.md), [Ribbon](cookbook/ribbon.md),
[Layout](cookbook/layout.md).

## What every control has

- **A base, `Widget`**: `IsEnabled` (a disabled control takes no input, and the mouse over it reaches nothing below)
  and `ToolTip` (shown when the mouse rests on it).
- **A place**: any placement. `AnchorPlacement` keeps a control at its size in a corner or stretches it along an
  edge; a `TableLayout` cell lines controls up in a form; a `ScrollPanel`, `GroupBox`, `Expander`,
  `FloatingWindow`, `Dialog` or `HoverPanel` holds them. Every control knows the size it would like
  (`IDesiredSize`), used when the placement gives none.
- **A look**: a style object (`ControlStyle`, `ToggleStyle`, `SliderStyle`, `MenuStyle`, `ListStyle`, `PanelStyle`...)
  with `Light()` and `Dark()` presets and design presets of its own, or color properties on the simpler controls.
  `figure.ApplyWidgetTheme(WidgetTheme.Dark)` gives every control of a figure its dark preset, whatever its style was.
- **The keyboard**: Tab and Shift+Tab go from control to control (in the order they were added, or by `TabIndex`), a
  click focuses one, and the keys go to the focused control wherever the mouse is: Space and Enter press, the arrows
  move. A ring shows the focus when the keyboard put it there. `Focus()`, `IsFocused`, `IsFocusable`, `GotFocus` and
  `LostFocus` are on every element; an open dialog keeps the focus inside.
- **A theme**: `figure.Theme = Theme.Dark()`, or one with your own colors and font, styles the background, the axes and
  every control, those added later too, and leaves alone what you styled yourself.
- **Data binding**: `slider.Bind(model, m => m.Amplitude)` ties a control to a property of your object, both ways when
  the object implements `INotifyPropertyChanged`.
- **The same names for the same things**, as in WinForms, WPF and Avalonia: `Minimum`, `Maximum`, `Value`, `Step`
  and `ValueChanged` for values; `Options`, `SelectedIndex`, `SelectedOption` and `SelectionChanged` for a choice of
  one; `Items`, `SelectedItems`, `SelectionMode` and `SelectionChanged` for lists; `Label` for the text beside a
  control, `Text` for the text in it; `Orientation`; `Open`, `Close`, `IsOpen`, `Closed` for what pops up;
  `Show...` for what can be hidden; `...Changed` after a change, `...ing` before one that can be refused.

## The controls

| Control | What it is | Main members | Events | In other libraries |
|---|---|---|---|---|
| `Button` | a push button (in the figure) | `Text`, `Icon`, `IconPlacement`, `Style` | `Clicked` | Button |
| `Button2D` | a button tied to a point of a 2D plot | `Text`, `Position`, `Alignment` | `Clicked` | — |
| `MenuButton` | a button that drops a menu | `Items`, `MenuStyle` | (the items' `OnClick`) | DropDownButton, SplitButton |
| `ToggleSwitch` | on/off: a switch or a check box | `IsOn`, `Label`, `Style` (`Ios`, `Material`, `Fluent`, `Checkbox`...) | `Toggled` | ToggleSwitch, CheckBox |
| `RadioGroup` | radio buttons, one chosen | `Options`, `SelectedIndex`, `Orientation` | `SelectionChanged` | RadioButton group |
| `SegmentedControl` | a row of segments, one chosen | `Options`, `SelectedIndex` | `SelectionChanged` | segmented control, ToggleButton group |
| `ComboBox` | a drop-down choice | `Options`, `SelectedIndex`, `Placeholder` | `SelectionChanged` | ComboBox, `<select>` |
| `ColormapPicker` | a combo box of colormaps | `Colormaps`, `Colormap` | `SelectionChanged` | — |
| `Slider` | a value on a track | `Minimum`, `Maximum`, `Value`, `Step`, `Orientation` | `ValueChanged` | Slider, TrackBar, `<input type=range>` |
| `RangeSlider` | a range with two thumbs | `LowerValue`, `UpperValue`, `MinimumRange` | `RangeChanged` | RangeSlider |
| `Knob` | a rotary value | `Minimum`, `Maximum`, `Value`, `DefaultValue` | `ValueChanged` | knob, dial |
| `NumericBox` | a number with − and + | `Minimum`, `Maximum`, `Value`, `Step`, `Unit` | `ValueChanged` | NumericUpDown, `<input type=number>` |
| `TextField` | a line of text (edited by the system's text box) | `Text`, `Placeholder`, `MaxLength` | `TextChanged`, `Submitted`, `GotFocus`, `LostFocus` | TextBox, `<input>` |
| `TextArea` | text of many lines, or a log (`IsReadOnly`) | `Text`, `WordWrap`, `AppendLine`, `MaxLines`, `AcceptsTab`, `Undo`, `Redo` | `TextChanged` | multiline TextBox, `<textarea>` |
| `SearchBox` | a text field with suggestions | `Items`, `SuggestionProvider` | `SuggestionChosen` | AutoSuggestBox, `<datalist>` |
| `ColorPicker`, `ColorPanel` | a color, and the chooser itself | `Color`, `ShowAlpha`, `Swatches` | `ColorChanged` | ColorPicker, `<input type=color>` |
| `DatePicker`, `CalendarPanel` | a date (and time), and the calendar | `Value`, `ShowTime`, `Minimum`, `Maximum` | `ValueChanged` | DateTimePicker, Calendar |
| `ChipGroup` | chips that select and remove | `Chips`, `SelectionMode` | `SelectionChanged`, `ChipRemoved` | chips, tags |
| `ListView`, `TreeView` | rows (and nodes), columns, check boxes | `Items`, `Columns`, `SelectionMode` | `SelectionChanged`, `ItemChecked`, `ItemActivated` | ListView, TreeView |
| `DataGrid` | a list with cells edited in place | `Columns` (`IsReadOnly`) | `CellEditing`, `CellEdited` | DataGrid |
| `LegendView` | an axes' legend as a list | `Axes` | `PlottableHovered` | — |
| `ProgressBar` | progress, a bar or a ring | `Value`, `IsIndeterminate` | — | ProgressBar |
| `Gauge` | a value on a dial | `Value`, `Zones`, `ShowNeedle` | — | gauge |
| `TextLabel` | a line of text | `Text`, `Alignment` | — | Label |
| `PopupMenu`, `MenuBar` | drawn menus; the context menu is one | `Items` (`FigureMenuItem`, `Command`) | `Closed` | ContextMenu, MenuStrip |
| `Ribbon` | Office's ribbon: tabs, groups, galleries, application menu, quick access | `Tabs`, `SelectedIndex`, `IsMinimized`, `QuickAccess`, `ApplicationMenu`, `Style` | `SelectionChanged`, `MinimizedChanged` | Ribbon (WPF, DevExpress, Office) |
| `RibbonButton`, `RibbonGallery` | a button (large, medium, small; toggle, drop-down, split) and a gallery of a ribbon group | `Command`, `Size`, `Kind`, `IsChecked`, `Items`, `SelectedIndex` | `Clicked`, `SelectionChanged` | RibbonButton, RibbonSplitButton, RibbonGallery |
| `TitleBar` | a window's title bar drawn in the figure; replaces the form's (`ReplaceTitleBar()`) | `Title`, `Icon`, `ShowMinimize`, `ShowMaximize`, `ShowClose`, `CanMove`, `Style` | `ButtonClicked` | custom title bar, WindowChrome |
| `FigureCommand` | what the user can do, shown by buttons, menu items and shortcuts | `Text`, `Icon`, `Shortcut`, `Execute`, `CanExecute`, `IsChecked` | `Changed` | ICommand, RoutedCommand |
| `HoverPanel` | a button that opens a panel on hover | `Add`, `AddTab`, `Side` | `Opened`, `Closed` | flyout, popover |
| `ScrollPanel`, `GroupBox`, `Expander` | containers that stack controls | `Add`, `Title`, `IsExpanded`, `Group` | `ExpandedChanged` | ScrollViewer, GroupBox, Expander |
| `FloatingWindow` | a window in the figure | `Title`, `X`, `Y`, `IsCollapsed` | `Closed` | tool window |
| `Dialog` | a modal dialog | `Show`, `Buttons`, `Result` | `Closed` | MessageBox, ContentDialog |
| toasts | `figure.Toasts().Show(...)` | `Position`, `Style` | — | toast, snackbar |
| tooltips | `figure.Tooltips()`, or a control's `ToolTip` | `Set`, `Providers`, `Delay` | — | ToolTip |
| `ViewCube` | the CAD navigation cube of a 3D axes | `AddTo(axes)` | — | ViewCube |
| `ShapeToolbar` | a button per shape tool of `axes.Shapes`, with undo, redo and delete | `AddTo(axes)`, `Columns`, `Orientation`, `ButtonRect` | `ToolChosen` | PowerPoint's shapes gallery |
| `NavigationPad` | joystick, arrows and zoom buttons | `AddTo(axes)` | — | — |
| `OverviewNavigator` | a range window over an overview plot | `AddTo(main, overview)` | `RangeChanged` | range selector |
| `StatusBar` | what is under the mouse, and items | `Items`, `ShowPointer` | — | StatusStrip |
| `ColorRangeBar` | an interactive colorbar | `LowerValue`, `UpperValue`, `Colormap` | `RangeChanged` | colorbar |

Writing a control of your own: derive from `Widget`, draw in `Render` with `ControlPainter` (rounded boxes, states,
shadows, text), take input through `IInputElement`, and the pointer through `IClickable` and `IHoverable`; see
[Interaction](interaction.md).
