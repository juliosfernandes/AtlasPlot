[Home](README.md) · [Getting started](getting-started.md) · [Cookbook](cookbook/README.md) · [Figures](figures.md) · [Axes](axes.md) · [Layout](layout.md) · [Plottables](plottables.md) · [Interaction](interaction.md) · **Controls** · [Designer](designer.md) · [Designer code](writing-designer-code.md) · [Colors & themes](colors-and-themes.md) · [Rendering & export](rendering.md) · [Architecture](architecture.md)

# Controls

Controls are drawn in the figure, by the same Skia canvas as the plots: they look the same in WinForms, Avalonia,
the browser and in exported images, and they can sit over a plot, in a panel, or anywhere a placement puts them.
Recipes: [Applications](cookbook/applications.md), [Buttons and inputs](cookbook/controls.md), [Lists, trees and grids](cookbook/lists.md),
[Menus, bars and panels](cookbook/menus.md), [Controls for a plot](cookbook/plot-controls.md), [Containers](cookbook/containers.md), [Ribbon](cookbook/ribbon.md),
[Panels and docking](cookbook/panels.md), [Themes and controls of your own](cookbook/own-controls.md).

## What every control has

- **A base, `Control`** (in `AtlasPlot.Controls`, with all the others): `IsEnabled` (a disabled control takes no input, and the mouse over it reaches nothing below)
  and `ToolTip` (shown when the mouse rests on it).
- **A place**: any placement. `AnchorPlacement` keeps a control at its size in a corner or stretches it along an
  edge; a `TableLayout` cell lines controls up in a form; a `ScrollViewer`, `GroupBox`, `Expander`,
  `FloatingWindow`, `Dialog` or `HoverPanel` holds them; or a tree of panels (`Grid`, `DockPanel`, `StackPanel`) lays out the
  whole figure ([Layout](layout.md)). Every control knows the size it would like
  (`IDesiredSize`), used when the placement gives none.
- **A look**, by default that of Microsoft Office (the Fluent 2 design system): small corners, neutral grays, one blue, no shadow
  but under what floats; a field has a darker line along its bottom, blue while it is edited. It is a style object (`ControlStyle`, `ToggleStyle`, `SliderStyle`, `MenuStyle`, `ListStyle`, `PanelStyle`...)
  with `Light()` and `Dark()` presets and design presets of its own, or color properties on the simpler controls.
  `figure.ApplyWidgetTheme(WidgetTheme.Dark)` gives every control of a figure its dark preset, whatever its style was.
- **The keyboard**: Tab and Shift+Tab go from control to control (in the order they were added, or by `TabIndex`), a
  click focuses one, and the keys go to the focused control wherever the mouse is: Space and Enter press, the arrows
  move. A ring shows the focus when the keyboard put it there. `Focus()`, `IsFocused`, `Focusable`, `GotFocus` and
  `LostFocus` are on every element; an open dialog keeps the focus inside.
- **A theme**: `figure.Theme = Theme.Dark()`, or one with your own colors and font, styles the background, the axes and
  every control, those added later too, and leaves alone what you styled yourself.
- **Data binding**: `slider.Bind(model, m => m.Amplitude)` ties a control to a property of your object, both ways when
  the object implements `INotifyPropertyChanged`. As in Avalonia, `figure.DataContext = model` (or a panel's
  `DataContext`, which the elements inside it take) is what `label.Bind(l => l.Text, new Binding("Name"))` reads: any
  property of any element, with `Mode` (`OneWay`, `TwoWay`, `OneTime`, `OneWayToSource`; by default both ways for what
  the user changes), dotted paths (`"Address.Street"`), `StringFormat`, `Converter` (`IValueConverter`,
  `FuncValueConverter`), `FallbackValue`, `TargetNullValue`, `Source`, `ElementName` (an element's `Name`),
  `RelativeSource`, `Delay` and `UpdateSourceTrigger`. `Bind` returns the `BindingExpression`: `UpdateTarget()`,
  `UpdateSource()`, `Dispose()`. Every element raises `PropertyChanged`, so one can be the source of another. A control taken
  out of its figure stops listening to the source until it is back, and a source does not keep a figure in memory.
- **Collections of objects**: as in Avalonia, `ItemsSource` takes any collection: `ListBox`, `TreeView` and `DataGrid`
  make a row per object, each column showing its `Binding` (`new DataGridColumn("Steps") { Binding = new Binding("Steps") }`;
  without columns, `DisplayMemberBinding` or the object's `ToString()`), and `ComboBox`, `SegmentedControl` and `RadioGroup`
  an option per object. An `ObservableCollection` (any `INotifyCollectionChanged`) inserts, removes, moves and replaces only the
  rows it changed, and an object that raises `INotifyPropertyChanged` is read again: the selection, the scrolling, the order
  and the open branches stay. `SelectedItem` stays the row; the object is `SelectedValue`, which a binding ties both ways. A
  tree reads the children at `ChildrenPath` when a node opens (an object above itself shows none, so a cycle does not go on
  for ever), with the same columns at every level, sorts each branch by the values and keeps the parents of what a filter
  finds. A cell edited in a `DataGrid` is written to the object. The texts of a row are read when it is drawn, so a hundred
  thousand rows open at once. A collection or an object changed on another thread is shown on the thread that shows the
  figure: that of the control hosting it, wherever the figure was built (without a host, the thread that draws it; never one
  that draws it for an export). The change is posted to that thread's `SynchronizationContext`; without one, the host is
  asked for a frame at its next tick: the rows are made again from the collection as
  it is then and the objects that changed are read again; the rows never change on another thread, nothing draws from it,
  and a collection read while another thread changes it is read again later. A `SelectedValue` set before its object is
  there is selected when it comes. A `List` that gained or lost objects without saying so is read again by
  `RefreshItemsSource()`. `Items` holds the rows made of the source; items of your own and an `ItemsSource` together throw.
  Another source, or the control taken out of its figure, lets go of the events, and a collection that outlives the window
  does not keep it in memory ([recipe](cookbook/lists.md#controls-long-list)).
- **Columns of a type**: `DataGridTextColumn` and `DataGridCheckBoxColumn`, as in Avalonia, `DataGridComboBoxColumn`, as
  in WPF, and `DataGridNumericColumn` and `DataGridDateColumn`, ours (`DataGridColumn` stays the text column), in a `ListBox`,
  a `TreeView` or a `DataGrid`, with an `ItemsSource` or rows of your own. A check box changes with one click or Space (with
  `IsThreeState`, or bound to a `bool?`, it also shows neither; in a tree, only its own row). A list offers its `ItemsSource`,
  each shown by its `DisplayMemberBinding`, or the values of the enum it is bound to. A number is edited as a `NumericUpDown`
  edits it (`Minimum`, `Maximum`, `Increment`, `DecimalPlaces`, `Unit`; ↑ and ↓ a step), a date in the calendar of a
  `CalendarDatePicker` (`ShowTime` for the hour). Each type sorts and is found by its value, aligns as it should and is
  copied as text (Ctrl+C copies the selected rows); `IsReadOnly` holds for each column; Enter, Tab and Escape end an edit as in
  a text column. A number, a date or an option is emptied (the text erased, Delete on the cell, the list's (none)) where the property takes null or in rows of your own; a property of a value type refuses it. A value refused, by the column or by the object, goes back to what the object has. The screen reader says
  each cell's title, kind and value ([recipe](cookbook/lists.md#controls-data-grid-recipe)).
- **Errors of a value**: as in Avalonia, a binding's errors are the control's (`DataValidationErrors.GetErrors`,
  `GetHasErrors`, `SetError`, `SetErrors`, `ClearErrors`). A text that does not convert and a setter that throws are errors:
  the text stays in the field, the source keeps its last value, and the message says so ("Not a number: it stays 1200"). The
  source's property is then checked: by its class's `INotifyDataErrorInfo` when it has one (alone; its errors may come from
  any thread, shown on the thread of the figure), else by its data annotations (`Required`, `Range`, `RegularExpression`,
  `StringLength` and your own `ValidationAttribute`s). A `TextBox` checks itself too: `Pattern`, a regular expression the
  whole text matches (an empty text passes; a check that takes too long gives up), with its `PatternMessage`; `IsRequired`;
  and `AllowedCharacters`, which leaves the other characters out of what is typed or pasted. A field shows its errors with a
  border in the theme's `Error` color and the message below it, wrapped at its width, which takes room in the layout
  (`ErrorDisplay = ErrorDisplay.Tip`: a border and an icon, the message in a tip). Errors show as the binding's
  `UpdateSourceTrigger` writes; a pattern is checked when the field is left, then at each letter; an empty field shows no
  error before the user has been in it. A cell of a `ListBox`, a `TreeView` or a `DataGrid` shows its error with a border and
  an icon (at the left of a text at the right), the message in a tip on pointing at it or with the keyboard, inside the figure
  and never over the cell: an edit refused keeps the object's value and says so (Enter leaves the field open with the
  message, Escape goes back to the object's value, Tab or a click elsewhere closes it). That cell is right (it is back to the
  object's value), so its message is a notice: it stays until the cell is edited again or `Validate()` runs, and is not an
  error of the list; a rule broken (a `Range`) is. In a `TextBox` a text that does not convert stays in the field, so it is
  an error. A control with a label at its left has the border around its box only, and the message starts under the box.
  A panel's `HasErrors` (and `HasErrorsChanged`) tells whether a control in it shows an error, for the `IsEnabled` of an OK
  button (one not shown yet, as an empty required field never touched, does not count: OK runs `Validate()`, which shows
  it). `Validate()` checks the controls in it, as if the user had been in each: those in tabs not chosen, in collapsed
  expanders and out of view too, and every row of a list in its bound columns (rows not drawn and rows the filter hides; the
  children of a node not opened yet are not read). A control hidden (`IsVisible`) or disabled, or in a panel that is (a
  disabled tab), is neither checked nor counted in `HasErrors`, until it is shown or enabled again. The first control in
  error gets the keyboard: its tab is chosen, its expander opened and the view scrolled to it; in a list, its first cell in
  error becomes the current one. A screen reader hears the messages
  ([recipe](cookbook/controls.md#controls-validated-form-recipe)).
- **A menu of its own**: `ContextMenu`, as in Avalonia, on any element (a control, a panel, an axes) opens on a right
  click, with the menu key, or with Shift+F10 beside the element that has the keyboard. A control with none passes the click
  to the first panel around it that has one; an axes with none shows its own menu, and a text field what it showed before. Its
  items take the `DataContext` of the element that opened it: `item.Bind("Command", new Binding("Save"))` runs any
  `ICommand` of it, with `CommandParameter` ([recipe](cookbook/menus.md#controls-control-menu)).
- **A name for screen readers**: a reader (Narrator, NVDA, the browser's) is told what each control is, its text or label
  and its value, and may press or set it; for an axes, its title, its limits and its data. Name a control that shows only an
  icon with `AutomationProperties.SetName(button, "Zoom in")`; an element of your own describes itself with an
  `AutomationPeer` ([recipe](cookbook/own-controls.md#controls-screen-reader)). In a browser the reader is told of the control that
  has the keyboard, of messages, and of the axes as a description of the figure; elsewhere it can go through every element.
- **The language of the program**: the texts the library writes itself (menus, tips, titles of dialogs, what a screen reader
  says) follow `CultureInfo.CurrentUICulture`, or `Localization.Culture`. They are in English and Portuguese; `Localization.Add`
  brings another language ([recipe](cookbook/interaction.md#interaction-translation)). `FigureInspector`, a tool for developers,
  stays in English.
- **The names of Avalonia**, for the controls that both have: the types, properties and events below are called as there, and
  the others follow the same pattern: `Minimum`, `Maximum`, `Value` and `ValueChanged` for values; `Items`,
  `SelectedIndex`, `SelectedItem` and `SelectionChanged` for a choice; `Content` for the text in a control, `Header` for a
  title, `Label` for a text beside it; `IsDropDownOpen` for what drops down; `...Changed` after a change, `...Ending`
  before one that can be refused. See [Moving to Avalonia](#moving-to-avalonia).

## The controls

| Control | What it is | Main members | Events | In other libraries |
|---|---|---|---|---|
| `Button` | a push button (in the figure) | `Content`, `Icon`, `IconPlacement`, `Command`, `Style` | `Click` | Button |
| `HyperlinkButton` | a link: underlined text in the theme's `Link` color | `NavigateUri`, `IsVisited`, `Content`, `Command` | `Click` | HyperlinkButton, LinkLabel, `<a>` |
| `Button2D` | a button tied to a point of a 2D plot | `Text`, `Position`, `Alignment` | `Clicked` | — |
| `DropDownButton` | a button that drops a menu | `MenuItems`, `IsDropDownOpen`, `MenuStyle` | (the items' `Click`) | DropDownButton, SplitButton |
| `ToggleSwitch`, `CheckBox` | on/off: a switch or a check box | `IsChecked`, `Content`, `Style` (`Ios`, `Material`, `Fluent`, `Checkbox`...) | `IsCheckedChanged` | ToggleSwitch, CheckBox |
| `RadioButton` | one choice of several, a control each | `IsChecked`, `GroupName`, `Content` | `IsCheckedChanged` | RadioButton |
| `RadioGroup` | the choices in one control, one chosen | `Items`, `ItemsSource`, `DisplayMemberBinding`, `SelectedValue`, `SelectedIndex`, `Orientation` | `SelectionChanged` | RadioButton group |
| `SegmentedControl` | a row of segments, one chosen | `Items`, `ItemsSource`, `DisplayMemberBinding`, `SelectedValue`, `SelectedIndex` | `SelectionChanged` | segmented control, ToggleButton group |
| `ComboBox` | a drop-down choice, or several (`SelectionMode` Multiple: check boxes in a list that stays open, the texts chosen or how many in the box) | `Items`, `ItemsSource`, `DisplayMemberBinding`, `SelectedValue`, `SelectedIndex`, `SelectedItem`, `PlaceholderText`, `SelectionMode`, `SelectedValues`, `SelectedItems`, `ShowsSelectAll` | `SelectionChanged` | ComboBox, `<select multiple>`, CheckedComboBox |
| `ColormapPicker` | a combo box of colormaps | `Colormaps`, `Colormap` | `SelectionChanged` | — |
| `Slider` | a value on a track | `Minimum`, `Maximum`, `Value`, `TickFrequency`, `IsSnapToTickEnabled`, `TickPlacement`, `Orientation` | `ValueChanged` | Slider, TrackBar, `<input type=range>` |
| `RangeSlider` | a range with two thumbs | `LowerValue`, `UpperValue`, `MinimumRange` | `RangeChanged` | RangeSlider |
| `Knob` | a rotary value | `Minimum`, `Maximum`, `Value`, `DefaultValue` | `ValueChanged` | knob, dial |
| `NumericUpDown` | a number with arrows up and down, or typed | `Minimum`, `Maximum`, `Value`, `Increment`, `FormatString`, `Unit` | `ValueChanged` | NumericUpDown, `<input type=number>` |
| `TextBox` | a line of text (edited by the system's text box) | `Text`, `PlaceholderText`, `MaxLength`, `SelectionStart`, `SelectionEnd`, `PasswordChar`, `RevealPassword` | `TextChanged`, `Submitted`, `GotFocus`, `LostFocus` | TextBox, `<input>` |
| `TextArea` | text of many lines, or a log (`IsReadOnly`) | `Text`, `TextWrapping`, `AppendLine`, `MaxLineCount`, `AcceptsTab`, `Undo`, `Redo` | `TextChanged` | multiline TextBox, `<textarea>` |
| `AutoCompleteBox` | a text field with suggestions | `ItemsSource`, `SuggestionProvider` | `SelectionChanged` | AutoCompleteBox, `<datalist>` |
| `ColorPicker`, `ColorView` | a color, and the chooser itself | `Color`, `IsAlphaEnabled`, `PaletteColors` | `ColorChanged` | ColorPicker, `<input type=color>` |
| `CalendarDatePicker`, `Calendar` | a date (and time), and the calendar | `SelectedDate`, `ShowTime`, `DisplayDateStart`, `DisplayDateEnd` | `SelectedDateChanged`, `SelectedDatesChanged` | DateTimePicker, Calendar |
| `ChipGroup` | chips that select and remove | `Chips`, `SelectionMode` | `SelectionChanged`, `ChipRemoved` | chips, tags |
| `ListBox`, `TreeView` | rows (and nodes), columns, check boxes, rows dragged and dropped | `Items` (`ListBoxItem`, `TreeViewItem`), `ItemsSource`, `DisplayMemberBinding`, `SelectedValue`, `Columns` (`Binding`), a tree's `ChildrenPath`, `SelectionMode`, `SelectedItem`, `SelectedItems`, `SelectAll`, `ScrollIntoView`, `FrozenColumnCount`, `HeadersVisibility`, `SortBy`, `SortColumns`, `Filter`, `FilterText`, `SaveColumnLayout`, `RestoreColumnLayout`, `FitColumn`, `ResetColumns`, `OpenColumnMenu`, `CanUserSortColumns`, `CanUserReorderColumns`, `ShowsColumnMenu`, `HorizontalScrollBarVisibility`, `AlwaysSelected`, `HideSelection`, `CanDragItems`, `GetDropLocation`; a tree's `ExpanderKind`, `ShowLines` | `SelectionChanged`, `ItemChecked`, `ItemActivated`, `ItemsDropped`, `Sorting`, `ColumnReordered`, `ColumnResized`, `ColumnVisibilityChanged`, `ColumnLayoutChanged` | ListView, TreeView |
| `DataGrid` | a list with cells edited in place | `Columns` (`IsReadOnly`), `BeginEdit`, `CommitEdit`, `CancelEdit` | `CellEditEnding`, `CellEditEnded` | DataGrid |
| `LegendView` | an axes' legend as a list | `Axes` | `PlottableHovered` | — |
| `ProgressBar` | progress, a bar or a ring | `Minimum`, `Maximum`, `Value`, `IsIndeterminate`, `ShowProgressText` | — | ProgressBar |
| `Gauge` | a value on a dial | `Value`, `Zones`, `ShowNeedle` | — | gauge |
| `TextBlock` | a line of text, or formatted text that may wrap, with links ([Formatted text](#formatted-text)) | `Text`, `Inlines`, `TextWrapping`, `TextTrimming`, `LineHeight`, `TextAlignment`, `FontWeight`, `Foreground` | `LinkClicked` | Label, LinkLabel, `<p>` |
| `Image` | a picture: SVG, PNG, a resource or a drawing ([recipe](cookbook/icons.md#icons-pictures)) | `Source`, `Stretch`, `StretchDirection` | — | Image, PictureBox, `<img>` |
| `ContextMenu`, `Menu` | drawn menus; the context menu is one, and any element's `ContextMenu` | `Items` (`MenuItem`, `Separator`; `DataContext`, `CommandParameter`, `Bind`) | `Closed` | ContextMenu, MenuStrip, ContextMenuStrip |
| `Ribbon` | Office's ribbon: tabs, groups, galleries, application menu, quick access | `Tabs`, `SelectedIndex`, `IsMinimized`, `QuickAccess`, `ApplicationMenu`, `Style` | `SelectionChanged`, `MinimizedChanged` | Ribbon (WPF, DevExpress, Office) |
| `RibbonButton`, `RibbonGallery` | a button (large, medium, small; toggle, drop-down, split) and a gallery of a ribbon group: tiles or a list, items to choose or to run | `Command`, `Size`, `Kind`, `IsChecked`, `Items` (`OnClick`, `Category`, `ContextMenu`), `ItemLayout`, `PopupPlacement`, `SelectedIndex` | `Click`, `SelectionChanged`, `ItemMenuOpening` | RibbonButton, RibbonSplitButton, RibbonGallery |
| `TitleBar` | a window's title bar drawn in the figure; replaces the form's (`TitleBarHost`, `ReplaceTitleBar()`) | `Title`, `Icon`, `ShowMinimize`, `ShowMaximize`, `ShowClose`, `CanMove`, `IsActive`, `Style` | `ButtonClicked` | custom title bar, WindowChrome |
| `FigureCommand` | what the user can do, shown by buttons, menu items and shortcuts (a button or an item shows the command's text and icon, each where it has none of its own; its `Shortcut` runs it anywhere in the figure, from a ribbon, a button or a menu bar, also from a field being typed in: [Shortcuts while typing](#shortcuts-while-typing)) | `Text`, `Icon`, `Shortcut`, `Execute`, `CanExecute`, `IsChecked` | `Changed` | ICommand, RoutedCommand |
| `HoverPanel` | a button that opens a panel on hover | `Add`, `AddTab`, `Side` | `Opened`, `Closed` | flyout, popover |
| `TabControl` | pages one over the other, chosen by tabs; for documents, tabs that close, show a change and move (`TabStyle.Documents`) | `Items` (`TabItem`: `Header`, `Icon`, `Content`, `CanClose`, `IsModified`, `ToolTip`, `Description`), `SelectedIndex`, `SelectedItem`, `TabStripPlacement`, `UnderlinesTab`, `CanReorderTabs` | `SelectionChanged`, `TabClosing`, `TabClosed`, `TabMoved`, `TabMenuOpening` | TabControl |
| `ScrollViewer`, `GroupBox`, `Expander` | containers that stack controls, or hold one `Content` | `Children`, `Content`, `Header`, `IsExpanded`, `Group` | `Expanded`, `Collapsed` | ScrollViewer, GroupBox, Expander |
| `StackPanel`, `DockPanel`, `Grid`, `Border` | panels that lay out what is in them ([Layout](layout.md)) | `Children`, `Spacing`, `LastChildFill`, `RowDefinitions`, `ColumnDefinitions` (with `MinWidth`, `MaxWidth`, `ActualWidth`), `Child` | — | the same, in WPF and Avalonia |
| `WrapPanel` | a panel that puts its children one after another and goes on to a new line where the room ends ([recipe](cookbook/panels.md#layout-wrapping)) | `Orientation`, `ItemWidth`, `ItemHeight`, `ItemSpacing`, `LineSpacing` | — | WrapPanel, FlowLayoutPanel |
| `Canvas` | a panel that puts each child at distances from its edges | `Canvas.SetLeft`, `SetTop`, `SetRight`, `SetBottom` (and `Get…`) | — | Canvas, in WPF and Avalonia; a child held by both edges of a direction, with no size of its own, stretches between them (in Avalonia the left and top win) |
| `AxesToolbar` | buttons in the corner of an axes, as MATLAB's axes toolbar: select, pan and zoom modes, zoom in and out, restore the view | `Buttons`, `ButtonSize`, `Orientation`, `Mode`, colors | `ButtonClicked` | — |
| `GridSplitter` | the bar between two columns or rows of a `Grid` that the mouse drags to resize them | `ResizeDirection`, `ResizeBehavior`, `ShowsPreview`, `DragIncrement`, `KeyboardIncrement`, `Style` | `DragStarted`, `DragDelta`, `DragCompleted` | SplitContainer, GridSplitter |
| `Thumb` | a control the mouse drags, the base of a splitter or a grip of your own | `IsDragging`, `Background` | `DragStarted`, `DragDelta`, `DragCompleted` | Thumb |
| `FigureInspector` | a tree of a figure's parts and editors for their properties | `Target`, `SelectedObject`, `TreeShare` | `Changed` | PropertyGrid |
| `FloatingWindow` | a window in the figure | `Title`, `X`, `Y`, `IsCollapsed` | `Closed` | tool window |
| `Dialog` | a modal dialog | `Show`, `Buttons`, `Result` | `Closed` | MessageBox, ContentDialog |
| toasts | `figure.Toasts().Show(...)` | `Position`, `Style` | — | toast, snackbar |
| tooltips | `figure.Tooltips()`, or a control's `ToolTip` | `Set`, `Providers`, `Delay` | — | ToolTip |
| `ViewCube` | the CAD navigation cube of a 3D axes | `AddTo(axes)`, `TurnTo`, `GoHome` | — | ViewCube |
| `ShapeToolbar` | a button per shape tool of `axes.Shapes`, with undo, redo and delete | `AddTo(axes)`, `AddTool`, `Columns`, `Orientation`, `ButtonRect` | `ToolChosen` | PowerPoint's shapes gallery |
| `NavigationPad` | joystick, arrows and zoom buttons | `AddTo(axes)` | — | — |
| `OverviewNavigator` | a range window over an overview plot | `AddTo(main, overview)` | `RangeChanged` | range selector |
| `FigurePresenter` | a whole figure, live, inside another | `Content`, `DpiScale` | — | — |
| `StatusBar` | what is under the mouse, and items | `Items`, `ShowPointer` | — | StatusStrip |
| `ColorRangeBar` | an interactive colorbar | `LowerValue`, `UpperValue`, `Colormap` | `RangeChanged` | colorbar |

Writing a control of your own: derive from `Control`, draw in `Render` with `ControlPainter` (rounded boxes, states,
shadows, text), take input through `IInputElement`, and the pointer through `IClickable` and `IHoverable`; see
[Interaction](interaction.md).

## A ribbon over the controls of a Windows Forms window

`RibbonHost` (namespace `AtlasPlot.WinForms`) puts a `Ribbon` above ordinary Windows Forms controls:

- it docks at the top, as tall as the ribbon;
- minimized (`IsMinimized`, Ctrl+F1, a double click on a tab, or the button at the right of the tabs), it keeps only
  the tabs, and the controls under it move up;
- its menus, galleries, tooltips and the groups of a minimized ribbon open over the controls under it, OpenGL figures
  included. A click elsewhere, Esc, the form moving or another window taking the keyboard closes them.

Add it to the form after the controls that fill the rest, so it docks above them. Build the ribbon through
`ribbonHost.Ribbon`.

<!-- include: src/examples/AtlasPlot.Examples.RibbonHost/Program.cs -->
```cs
// A Windows Forms window with a ribbon above its controls (RibbonHost): docked at the top, as tall as the ribbon, and
// its menus and galleries open over the tree and the figure under it. Ctrl+F1, a double click on a tab or the button at
// the right of the tabs minimizes it; the controls under it move up.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using AtlasPlot.Controls;
using AtlasPlot.WinForms;
using Control = System.Windows.Forms.Control;
using MenuItem = AtlasPlot.Controls.MenuItem;
using ContextMenu = AtlasPlot.Controls.ContextMenu;
using TreeView = System.Windows.Forms.TreeView;
using FigureCommand = AtlasPlot.Interactivity.FigureCommand;

namespace AtlasPlot.Examples.RibbonHost
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            Application.EnableVisualStyles();
            WinForms.RibbonHost ribbonHost;
            RibbonGallery colors;
            if (args.Length == 2 && args[0] == "--selftest")
            {
                try
                {
                    Form window = MakeWindow(out ribbonHost, out colors);
                    return SelfTest(window, ribbonHost, colors, args[1]);
                }
                catch (Exception ex)
                {
                    File.WriteAllText(args[1], "FAIL  " + ex);
                    return 1;
                }
            }
            Form form = MakeWindow(out ribbonHost, out colors);
            Application.Run(form);
            return 0;
        }

        private static Form MakeWindow(out WinForms.RibbonHost ribbonHost, out RibbonGallery colors)
        {
            var form = new Form { Text = "A ribbon above the controls of a form", Width = 1000, Height = 620 };

            // under the ribbon: ordinary Windows Forms controls, and a figure
            var split = new SplitContainer { Dock = DockStyle.Fill };
            var tree = new TreeView { Dock = DockStyle.Fill };
            TreeNode runs = tree.Nodes.Add("Runs");
            for (int i = 1; i <= 12; i++) runs.Nodes.Add("Run " + i);
            runs.Expand();
            split.Panel1.Controls.Add(tree);
            var figure = new FigureControl { Dock = DockStyle.Fill };
            Axes2D axes = figure.Figure.AddAxes2D();
            var signal = axes.Plot.Add.Signal(ScottPlot.Generate.Sin(200, 3));
            split.Panel2.Controls.Add(figure);

            // the ribbon
            ribbonHost = new WinForms.RibbonHost();
            Ribbon ribbon = ribbonHost.Ribbon;
            ribbon.ApplicationMenu.Add(new MenuItem("Open…", null));
            ribbon.ApplicationMenu.Add(new MenuItem("Save", null) { InputGesture = "Ctrl+S" });
            RibbonTab home = ribbon.AddTab("Home");
            RibbonGroup view = home.AddGroup("View");
            view.AddLarge(new FigureCommand("Fit", () => { axes.Plot.Axes.AutoScale(); axes.Invalidate(); }));
            view.AddMedium(new FigureCommand("Zoom in", () => { axes.Plot.Axes.ZoomIn(1.25, 1.25); axes.Invalidate(); }));
            view.AddMedium(new FigureCommand("Zoom out", () => { axes.Plot.Axes.ZoomOut(1.25, 1.25); axes.Invalidate(); }));
            view.AddMedium(FigureCommand.Toggle("Grid", true, on => { axes.Plot.Grid.IsVisible = on; axes.Invalidate(); }));
            RibbonGroup line = home.AddGroup("Line");
            line.AddDropDown("Pattern", null, RibbonItemSize.Large,
                new MenuItem("Solid", () => { signal.LineStyle.Pattern = ScottPlot.LinePattern.Solid; axes.Invalidate(); }),
                new MenuItem("Dashed", () => { signal.LineStyle.Pattern = ScottPlot.LinePattern.Dashed; axes.Invalidate(); }),
                new MenuItem("Dotted", () => { signal.LineStyle.Pattern = ScottPlot.LinePattern.Dotted; axes.Invalidate(); }));
            colors = line.AddGallery("Color");
            var swatches = new Dictionary<string, ScottPlot.Color>
            {
                { "Blue", ScottPlot.Colors.Blue }, { "Orange", ScottPlot.Colors.Orange }, { "Green", ScottPlot.Colors.Green },
                { "Red", ScottPlot.Colors.Red }, { "Purple", ScottPlot.Colors.Purple }, { "Brown", ScottPlot.Colors.Brown },
                { "Pink", ScottPlot.Colors.Pink }, { "Gray", ScottPlot.Colors.Gray },
            };
            foreach (KeyValuePair<string, ScottPlot.Color> swatch in swatches)
            {
                ScottPlot.Color color = swatch.Value;
                RibbonGalleryItem item = colors.Add(swatch.Key, (canvas, r) =>
                {
                    using (var paint = new SkiaSharp.SKPaint { Color = color.ToSKColor(), IsAntialias = true })
                        canvas.DrawRoundRect(r, 3, 3, paint);
                });
                item.Tag = color;
            }
            RibbonGallery gallery = colors;
            colors.SelectionChanged += (s, e) =>
            {
                if (gallery.SelectedItem == null) return;
                signal.LineStyle.Color = (ScottPlot.Color)gallery.SelectedItem.Tag;
                axes.Invalidate();
            };
            ribbon.AddTab("Insert").AddGroup("Shapes").AddLarge("Rectangle");
            ribbon.AddTab("View").AddGroup("Window").AddLarge(new FigureCommand("Minimize the ribbon", ribbonHost.ToggleMinimized));

            // the ribbon is added last: docked at the top, above the controls that fill the rest
            form.Controls.Add(split);
            form.Controls.Add(ribbonHost);
            split.SplitterDistance = 220;
            return form;
        }

        // the window on the screen: the ribbon's height, minimizing it, a gallery opened over the controls
        private static int SelfTest(Form form, WinForms.RibbonHost host, RibbonGallery colors, string output)
        {
            var text = new StringBuilder();
            int failed = 0;
            Action<bool, string> check = (ok, what) => { text.AppendLine((ok ? "ok    " : "FAIL  ") + what); if (!ok) failed++; };
            Control under = form.Controls[0];
            form.StartPosition = FormStartPosition.Manual;
            form.Location = new Point(40, 40);
            form.Show();
            Pump(800);
            int full = host.Height;
            check(full == host.RibbonHeight && full > 60, "as tall as the ribbon: " + full);
            check(under.Top == full, "the controls under it start at its bottom: " + under.Top);

            host.IsMinimized = true;
            Pump(400);
            check(host.Height < full && host.Height == host.RibbonHeight, "minimized, only the tabs: " + host.Height);
            check(under.Top == host.Height, "the controls moved up: " + under.Top);
            host.IsMinimized = false;
            Pump(400);
            check(host.Height == full, "restored: " + host.Height);

            host.Ribbon.OpenGallery(colors);
            Pump(600);
            check(host.IsPopupOpen, "the gallery opens over the controls under the ribbon");
            for (int i = 0; i < 20; i++) { host.Figure.Invalidate(); Pump(30); }   // frames again: the shadow must not darken
            check(host.Height == full && under.Top == full, "the ribbon and the controls did not move: " + host.Height + ", " + under.Top);
            SaveScreen(form, Path.ChangeExtension(output, ".png"));
            host.ClosePopup();
            Pump(300);

            // a drop-down menu (as a drop-down button of the ribbon opens): drawn in a layer over the whole figure
            ContextMenu.Show(host.Figure, new[] { new MenuItem("Solid", null), new MenuItem("Dashed", null), new MenuItem("Dotted", null) },
                new ScottPlot.Pixel(150, host.Height - 8));
            host.Figure.Invalidate();   // opened from code, not by a click: ask for the frame
            Pump(500);
            check(host.IsPopupOpen, "a drop-down menu opens over the controls under the ribbon");
            SaveScreen(form, Path.ChangeExtension(output, ".menu.png"));
            host.ClosePopup();
            Pump(400);
            check(!host.IsPopupOpen, "closed");

            host.Ribbon.OpenGallery(colors);
            Pump(400);
            form.Location = new Point(60, 60);   // the form moves: what is open closes
            Pump(400);
            check(!host.IsPopupOpen, "closed when the form moves");

            form.Close();
            Mdi(check);

            text.AppendLine(failed == 0 ? "self test: all passed" : "self test: " + failed + " failed");
            File.WriteAllText(output, text.ToString());
            return failed == 0 ? 0 : 1;
        }

        // an MDI application: a ribbon on the parent above the children, and a ribbon in a child
        private static void Mdi(Action<bool, string> check)
        {
            var parent = new Form { IsMdiContainer = true, Width = 900, Height = 600, StartPosition = FormStartPosition.Manual, Location = new Point(40, 40) };
            var top = new WinForms.RibbonHost();
            RibbonGallery gallery = top.Ribbon.AddTab("Home").AddGroup("Colors").AddGallery("Color");
            for (int i = 0; i < 8; i++) gallery.Add("Item " + i);
            parent.Controls.Add(top);
            parent.Show();
            var child = new Form { MdiParent = parent, Text = "Child", Width = 500, Height = 350 };
            var inner = new WinForms.RibbonHost();
            RibbonGallery childGallery = inner.Ribbon.AddTab("Child").AddGroup("Colors").AddGallery("Color");
            for (int i = 0; i < 8; i++) childGallery.Add("Item " + i);
            child.Controls.Add(new TreeView { Dock = DockStyle.Fill });
            child.Controls.Add(inner);
            child.Show();
            Pump(600);
            check(top.Height == top.RibbonHeight && top.Height > 60, "MDI: the parent's ribbon above the children: " + top.Height);
            top.Ribbon.OpenGallery(gallery);
            Pump(500);
            check(top.IsPopupOpen, "MDI: the parent's gallery opens over the children");
            top.ClosePopup();
            Pump(300);
            inner.Ribbon.OpenGallery(childGallery);
            Pump(500);
            check(inner.IsPopupOpen, "MDI: a child's ribbon opens its gallery");
            inner.ClosePopup();
            Pump(300);
            check(!inner.IsPopupOpen, "MDI: and closes it");
            parent.Close();
        }

        private static void Pump(int milliseconds)
        {
            DateTime end = DateTime.Now.AddMilliseconds(milliseconds);
            while (DateTime.Now < end)
            {
                Application.DoEvents();
                Thread.Sleep(10);
            }
        }

        private static void SaveScreen(Form form, string path)
        {
            Rectangle r = form.Bounds;
            using (var picture = new Bitmap(r.Width, r.Height))
            {
                // BitBlt with CAPTUREBLT: the layered windows (what the ribbon opened) are in the picture too
                using (Graphics g = Graphics.FromImage(picture))
                {
                    IntPtr target = g.GetHdc();
                    IntPtr screen = GetDC(IntPtr.Zero);
                    BitBlt(target, 0, 0, r.Width, r.Height, screen, r.X, r.Y, 0x00CC0020 | 0x40000000);
                    ReleaseDC(IntPtr.Zero, screen);
                    g.ReleaseHdc(target);
                }
                picture.Save(path, System.Drawing.Imaging.ImageFormat.Png);
            }
        }

        [System.Runtime.InteropServices.DllImport("gdi32.dll")]
        private static extern bool BitBlt(IntPtr dest, int x, int y, int width, int height, IntPtr source, int sx, int sy, int operation);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern IntPtr GetDC(IntPtr window);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern int ReleaseDC(IntPtr window, IntPtr dc);
    }
}
```
<sub>source: [`src/examples/AtlasPlot.Examples.RibbonHost/Program.cs`](../src/examples/AtlasPlot.Examples.RibbonHost/Program.cs)</sub>
<!-- /include -->

What opens is shown in a layered window of its own above the form. Windows blends it, alpha included, over the
controls under it, and those controls go on drawing (an OpenGL figure too). A click where it is transparent reaches
them, and the keyboard stays with the ribbon.

## A control among those of a Windows Forms window

`ControlHost` (namespace `AtlasPlot.WinForms`) shows one control of AtlasPlot in an ordinary form, without a figure to
set up:

```cs
var units = new AtlasPlot.Controls.ComboBox("mm", "cm", "m") { SelectedIndex = 0 };
form.Controls.Add(new ControlHost(units) { Location = new Point(12, 12) });
```

- `Content` is any element: a control, or a panel (`StackPanel`, `Grid`) with a whole toolbar.
- It is as large as its content wants, also in a `TableLayoutPanel` or a `FlowLayoutPanel`, and follows it when that changes.
  Docked, it stretches along its edge; with `AutoSize = false` it keeps the size you give it, and the content fills it.
- It has the color of what it is in; set `BackColor` for another.
- Lists, menus, calendars, color panels and tooltips open past it and past the form (see the next section).
- Tab goes through the controls in it, then to the next control of the form; `Enabled = false` shows them disabled.

Each host is a window of its own: for many controls together, put one panel with all of them in one host.

<!-- include: src/examples/AtlasPlot.Examples.ControlHost/Program.cs -->
```cs
// Controls of AtlasPlot among those of a Windows Forms window (ControlHost): each as large as it wants, in a
// TableLayoutPanel beside native labels, and their lists, calendar, colors and tooltips open past the window.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using AtlasPlot.Controls;
using AtlasPlot.WinForms;
using Button = AtlasPlot.Controls.Button;
using ComboBox = AtlasPlot.Controls.ComboBox;
using ContextMenu = AtlasPlot.Controls.ContextMenu;
using Control = System.Windows.Forms.Control;
using Orientation = AtlasPlot.Controls.Orientation;

namespace AtlasPlot.Examples.ControlHost
{
    using ControlHost = AtlasPlot.WinForms.ControlHost;

    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            Application.EnableVisualStyles();
            var window = new Window();
            if (args.Length == 2 && args[0] == "--selftest")
            {
                try { return SelfTest(window, args[1]); }
                catch (Exception ex)
                {
                    File.WriteAllText(args[1], "FAIL  " + ex);
                    return 1;
                }
            }
            Application.Run(window);
            return 0;
        }

        private sealed class Window : Form
        {
            public readonly ComboBox Material = new ComboBox("Oak", "Maple", "Walnut", "Cherry", "Pine", "Cedar") { SelectedIndex = 0, ToolTip = "The wood of the table" };
            public readonly CalendarDatePicker Delivery = new CalendarDatePicker(new DateTime(2026, 3, 14)) { CustomDateFormatString = "yyyy-MM-dd" };
            public readonly ColorPicker Finish = new ColorPicker(null, new ScottPlot.Color(180, 120, 60));
            public readonly Button Order = new Button("Order");
            public readonly System.Windows.Forms.TextBox Notes = new System.Windows.Forms.TextBox { Dock = DockStyle.Fill };
            public readonly TableLayoutPanel Table = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Padding = new System.Windows.Forms.Padding(8) };
            public readonly ControlHost Toolbar;

            public Window()
            {
                Text = "Controls in a form";
                ClientSize = new Size(300, 340);

                // one control of AtlasPlot beside each native label
                AddRow("Material", new ControlHost(Material));
                AddRow("Delivery", new ControlHost(Delivery));
                AddRow("Finish", new ControlHost(Finish));
                AddRow("Notes", Notes);
                AddRow("", new ControlHost(Order));
                Order.Click += (s, e) => Order.Content = "Order " + Material.SelectedItem;   // the button, and its host, get wider

                // a whole toolbar in one host, docked
                var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
                buttons.Children.Add(new Button("New"));
                buttons.Children.Add(new Button("Open"));
                Toolbar = new ControlHost(buttons) { Dock = DockStyle.Top };

                Controls.Add(Table);
                Controls.Add(Toolbar);
            }

            private void AddRow(string label, Control control)
            {
                Table.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left });
                Table.Controls.Add(control);
            }

            public ControlHost HostOf(FigureElement content) { return Table.Controls.OfType<ControlHost>().First(h => h.Content == content); }
        }

        // the window on the screen: the sizes, what opens past it, the keyboard
        private static int SelfTest(Window form, string output)
        {
            var text = new StringBuilder();
            int failed = 0;
            Action<bool, string> check = (ok, what) => { text.AppendLine((ok ? "ok    " : "FAIL  ") + what); if (!ok) failed++; };
            form.StartPosition = FormStartPosition.Manual;
            Rectangle screen = Screen.PrimaryScreen.WorkingArea;
            form.Location = new Point(screen.Left + 60, screen.Top + 40);
            form.Show();
            form.Activate();
            Pump(800);
            Func<Form> popup = () => Application.OpenForms.Cast<Form>().FirstOrDefault(f => f != form && f.Visible);

            ControlHost material = form.HostOf(form.Material), order = form.HostOf(form.Order), delivery = form.HostOf(form.Delivery), finish = form.HostOf(form.Finish);
            check(material.Width >= form.Material.DesiredSize.Width && material.Width < form.Material.DesiredSize.Width + 60 && material.Height < 70, "as large as the combo box wants: " + material.Size);
            check(form.Toolbar.Width == form.ClientSize.Width && form.Toolbar.Height < 70 && form.Table.Top == form.Toolbar.Bottom, "the toolbar docked, as tall as its buttons: " + form.Toolbar.Size);
            check(PixelAt(material, new Point(1, 1)) == form.BackColor.ToArgb(), "over the color of the form");
            SaveScreen(form, Path.ChangeExtension(output, ".form.png"));

            form.Material.IsDropDownOpen = true;
            Pump(400);
            check(popup() != null && popup().Bottom > material.PointToScreen(new Point(0, material.Height)).Y + 100, "its list opens past it");
            ContextMenu menu = material.Figure.Elements.OfType<ContextMenu>().First();
            Click(popup(), OnScreen(material, menu.ItemRect("Walnut")));
            Pump(300);
            check(form.Material.SelectedItem == "Walnut" && popup() == null, "a click there chooses: " + form.Material.SelectedItem);

            form.Delivery.IsDropDownOpen = true;
            Pump(400);
            Form calendar = popup();
            check(calendar != null && calendar.Bottom > form.Bottom && screen.Contains(calendar.Bounds), "the calendar reaches past the form: " + (calendar == null ? "" : calendar.Bounds + ", the form " + form.Bounds));
            SaveScreen(form, Path.ChangeExtension(output, ".calendar.png"));
            if (calendar != null) Click(calendar, OnScreen(delivery, delivery.Figure.Elements.OfType<Calendar>().First().LastRect));
            Pump(300);
            check(!form.Delivery.IsDropDownOpen && popup() == null && form.Delivery.SelectedDate != new DateTime(2026, 3, 14), "a click on a day chooses it: " + form.Delivery.SelectedDate);

            form.Finish.Open();
            Pump(400);
            check(popup() != null && popup().Bottom > form.Bottom, "the color panel reaches past the form");
            string before = form.Finish.Color.ToHex();
            ScottPlot.PixelRect panel = finish.Figure.Elements.OfType<ColorView>().First().LastRect;
            if (popup() != null) Click(popup(), OnScreen(finish, new ScottPlot.PixelRect(panel.Left + 90, panel.Left + 100, panel.Top + 60, panel.Top + 50)));
            Pump(300);
            check(form.Finish.IsDropDownOpen && popup() != null && form.Finish.Color.ToHex() != before, "a click there chooses a color: " + form.Finish.Color.ToHex());
            SaveScreen(form, Path.ChangeExtension(output, ".color.png"));
            Click(form.Notes, form.Notes.PointToScreen(new Point(5, 5)));
            Pump(300);
            check(!form.Finish.IsDropDownOpen && popup() == null, "closed by a click on a native control");

            // a tooltip, with the real mouse on the box
            Cursor.Position = material.PointToScreen(new Point(material.Width / 2 - 4, material.Height / 2));
            Pump(100);
            Cursor.Position = material.PointToScreen(new Point(material.Width / 2, material.Height / 2 + 2));
            Pump(1300);
            check(popup() != null && !material.RectangleToScreen(material.ClientRectangle).Contains(popup().Bounds), "a tooltip opens past the control: " + material.Figure.Tooltips().ShownText);
            SaveScreen(form, Path.ChangeExtension(output, ".tooltip.png"));
            Cursor.Position = new Point(screen.Right - 5, screen.Bottom - 5);
            Pump(400);
            check(popup() == null, "and goes away with the mouse");

            Size size = order.Size;
            Click(order.Controls[0], order.PointToScreen(new Point(order.Width / 2, order.Height / 2)));
            Pump(500);
            check(order.Width > size.Width + 20 && order.Height == size.Height, "the host follows its content: " + size + " to " + order.Size);

            // Tab: through the form, in and out of the hosts
            form.ActiveControl = material;
            Pump(100);
            Tab(material);
            check(form.ActiveControl == delivery && form.Delivery.IsFocused, "Tab goes to the next host: " + Name(form));
            Tab(delivery);
            Tab(finish);
            check(form.ActiveControl == form.Notes, "and from a host to a native control: " + Name(form));
            form.ActiveControl = form.Toolbar;
            Tab(form.Toolbar);
            check(form.ActiveControl == form.Toolbar, "in a toolbar, to its next button first: " + Name(form));

            order.Enabled = false;
            check(!form.Order.IsEnabled, "a disabled host disables its control");
            order.Enabled = true;
            check(form.Order.IsEnabled, "and enables it again");

            foreach (ControlHost host in new[] { material, delivery, finish, order, form.Toolbar })
                if (host.LastRenderError != null) check(false, "a frame failed: " + host.LastRenderError);
            form.Close();
            text.AppendLine(failed == 0 ? "self test: all passed" : "self test: " + failed + " failed");
            File.WriteAllText(output, text.ToString());
            return failed == 0 ? 0 : 1;
        }

        private static string Name(Form form)
        {
            var host = form.ActiveControl as ControlHost;
            return host != null ? "the host of " + host.Content : form.ActiveControl + "";
        }

        private static void Tab(ControlHost host)
        {
            PostMessage(host.Controls[0].Handle, 0x0100, (IntPtr)Keys.Tab, IntPtr.Zero);
            Pump(150);
        }

        private static Point OnScreen(ControlHost host, ScottPlot.PixelRect r)
        {
            return host.Controls[0].PointToScreen(new Point((int)(r.Left + r.Right) / 2, (int)(r.Top + r.Bottom) / 2));
        }

        private static void Click(Control window, Point screen)
        {
            Point p = window.PointToClient(screen);
            var at = (IntPtr)((p.Y << 16) | (p.X & 0xFFFF));
            PostMessage(window.Handle, 0x0200, IntPtr.Zero, at);
            PostMessage(window.Handle, 0x0201, (IntPtr)1, at);
            PostMessage(window.Handle, 0x0202, IntPtr.Zero, at);
        }

        private static void Pump(int milliseconds)
        {
            DateTime end = DateTime.Now.AddMilliseconds(milliseconds);
            while (DateTime.Now < end)
            {
                Application.DoEvents();
                Thread.Sleep(10);
            }
        }

        private static int PixelAt(Control control, Point p)
        {
            using (Bitmap picture = Capture(new Rectangle(control.PointToScreen(p), new Size(1, 1)))) return picture.GetPixel(0, 0).ToArgb();
        }

        private static void SaveScreen(Form form, string path)
        {
            Rectangle r = Rectangle.Inflate(form.Bounds, 20, 10);
            r.Height += 260;
            using (Bitmap picture = Capture(r)) picture.Save(path, System.Drawing.Imaging.ImageFormat.Png);
        }

        // BitBlt with CAPTUREBLT: the layered windows are in the picture too
        private static Bitmap Capture(Rectangle r)
        {
            var picture = new Bitmap(r.Width, r.Height);
            using (Graphics g = Graphics.FromImage(picture))
            {
                IntPtr target = g.GetHdc();
                IntPtr screen = GetDC(IntPtr.Zero);
                BitBlt(target, 0, 0, r.Width, r.Height, screen, r.X, r.Y, 0x00CC0020 | 0x40000000);
                ReleaseDC(IntPtr.Zero, screen);
                g.ReleaseHdc(target);
            }
            return picture;
        }

        [DllImport("user32.dll")]
        private static extern bool PostMessage(IntPtr window, int message, IntPtr w, IntPtr l);

        [DllImport("gdi32.dll")]
        private static extern bool BitBlt(IntPtr dest, int x, int y, int width, int height, IntPtr source, int sx, int sy, int operation);

        [DllImport("user32.dll")]
        private static extern IntPtr GetDC(IntPtr window);

        [DllImport("user32.dll")]
        private static extern int ReleaseDC(IntPtr window, IntPtr dc);
    }
}
```
<sub>source: [`src/examples/AtlasPlot.Examples.ControlHost/Program.cs`](../src/examples/AtlasPlot.Examples.ControlHost/Program.cs)</sub>
<!-- /include -->

## Lists and menus past the edges of the window

In a small control a combo box has little room for its list. With `AllowPopupsOutside = true`, a `FigureControl` (Windows
Forms) opens it past the control and its form, on any side, as native menus do:

- the lists of `ComboBox`, `DropDownButton` and `AutoCompleteBox`, `Menu`, the context menu with its submenus, the
  calendar of `CalendarDatePicker`, the panel of `ColorPicker` and the tooltips have the whole screen for room, whether
  the figure is drawn with OpenGL or Skia;
- a list opens above its box where the screen ends below it;
- a click elsewhere, Esc, the control moving, or another window taking the keyboard closes them.

It is off by default: popups then stay inside the figure, moved, turned or scrolled to fit, as they always do in the other
hosts. A frosted menu
(`MenuStyle.BackdropBlur`) blurs the figure under it, and shows the figure's background color where it reaches past it.

<!-- include: src/examples/AtlasPlot.Examples.Popups/Program.cs -->
```cs
// A small Windows Forms window whose figure opens its lists and menus past the window's edges, as native ones do
// (FigureControl.AllowPopupsOutside): a combo box at the bottom of the figure, and the context menu of a right click.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using AtlasPlot.WinForms;
using ComboBox = AtlasPlot.Controls.ComboBox;
using ContextMenu = AtlasPlot.Controls.ContextMenu;
using MenuItem = AtlasPlot.Controls.MenuItem;

namespace AtlasPlot.Examples.Popups
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            Application.EnableVisualStyles();
            if (args.Length == 3 && args[0] == "--selftest")
            {
                try { return SelfTest(args[1], (FigureRendering)Enum.Parse(typeof(FigureRendering), args[2])); }
                catch (Exception ex)
                {
                    File.WriteAllText(args[1], "FAIL  " + ex);
                    return 1;
                }
            }
            FigureControl control;
            ComboBox colors;
            Application.Run(MakeWindow(FigureRendering.Auto, out control, out colors));
            return 0;
        }

        private static Form MakeWindow(FigureRendering rendering, out FigureControl figureControl, out ComboBox colors)
        {
            var form = new Form { Text = "Popups past the window", ClientSize = new Size(380, 220) };
            var control = new FigureControl(rendering) { Dock = DockStyle.Fill, AllowPopupsOutside = true };
            Axes2D axes = control.Figure.Add(new Axes2D(), new FigureRect(0, 0, 1, 0.8));
            var signal = axes.Plot.Add.Signal(ScottPlot.Generate.Sin(200, 3));

            // a list longer than the room under it: it opens over what is below the window
            var names = new[] { "Blue", "Orange", "Green", "Red", "Purple", "Brown", "Pink", "Gray", "Olive", "Cyan" };
            var color = new ComboBox(names);
            color.SelectionChanged += (s, e) =>
            {
                signal.Color = new ScottPlot.Palettes.Category10().GetColor(color.SelectedIndex);
                axes.Invalidate();
            };
            control.Figure.Add(color, AnchorPlacement.BottomLeft(110, 28));

            // a right click: submenus open past the right edge
            control.Figure.Input.ContextMenuRequested += (s, menu) => menu.Items.Add(
                MenuItem.Submenu("Line width", new MenuItem("Thin", () => SetWidth(axes, signal, 1)), new MenuItem("Thick", () => SetWidth(axes, signal, 4))));

            form.Controls.Add(control);
            figureControl = control;
            colors = color;
            return form;
        }

        private static void SetWidth(Axes2D axes, ScottPlot.Plottables.Signal signal, float width)
        {
            signal.LineWidth = width;
            axes.Invalidate();
        }

        // the window on the screen: where the popups are, clicks in them, what closes them
        private static int SelfTest(string output, FigureRendering rendering)
        {
            var text = new StringBuilder();
            int failed = 0;
            Action<bool, string> check = (ok, what) => { text.AppendLine((ok ? "ok    " : "FAIL  ") + what); if (!ok) failed++; };
            FigureControl control;
            ComboBox colors;
            Form form = MakeWindow(rendering, out control, out colors);
            var other = new Button { Text = "Another control", Dock = DockStyle.Top };
            form.Controls.Add(other);
            form.StartPosition = FormStartPosition.Manual;
            Rectangle screen = Screen.PrimaryScreen.WorkingArea;
            form.Location = new Point(screen.Left + 60, screen.Top + 60);
            form.Show();
            Pump(1000);
            check(control.IsOpenGL == (rendering == FigureRendering.OpenGL), "drawn with " + control.RendererInfo);
            Func<Form> popup = () => Application.OpenForms.Cast<Form>().FirstOrDefault(f => f != form && f.Visible);

            colors.IsDropDownOpen = true;
            Pump(500);
            Form list = popup();
            check(list != null, "the list of the combo box is a window of its own");
            check(list != null && list.Bottom > form.Bottom + 50 && screen.Contains(list.Bounds), "it reaches past the form, on the screen: " + (list == null ? "" : list.Bounds + ", the form " + form.Bounds));
            ContextMenu menu = OpenMenu(control);
            Point pink = OnScreen(control, menu.ItemRect("Pink"));
            check(pink.Y > form.Bottom, "Pink is below the form: " + pink);
            check(HasInk(menu, control, "Pink"), "its text is drawn there");
            SaveScreen(form, Path.ChangeExtension(output, ".list.png"));
            if (list != null) Click(list, pink);
            Pump(500);
            check(colors.SelectedItem == "Pink", "a click there chooses it: " + colors.SelectedItem);
            check(!colors.IsDropDownOpen && popup() == null, "and closes the list");

            colors.IsDropDownOpen = true;
            Pump(400);
            form.Left += 25;
            Pump(300);
            check(!colors.IsDropDownOpen && popup() == null, "closed when the form moves");

            colors.IsDropDownOpen = true;
            Pump(400);
            Click(other, other.PointToScreen(new Point(20, 10)));
            Pump(300);
            check(!colors.IsDropDownOpen && popup() == null, "closed by a click on another control");

            form.Top = screen.Bottom - form.Height;
            Pump(300);
            colors.IsDropDownOpen = true;
            Pump(500);
            list = popup();
            check(list != null && screen.Contains(list.Bounds) && list.Top < form.Top, "at the bottom of the screen it opens above: " + (list == null ? "" : list.Bounds.ToString()));
            colors.IsDropDownOpen = false;
            Pump(300);
            check(popup() == null, "closed from code");

            form.Location = new Point(screen.Left + 60, screen.Top + 60);
            Pump(300);
            Control surface = control.Controls[0];
            Point at = surface.PointToScreen(new Point(surface.Width - 30, 60));
            Post(surface, 0x0204, at);   // the right button down and up
            Post(surface, 0x0205, at);
            Pump(500);
            menu = OpenMenu(control);
            check(menu != null && popup() != null && popup().Right > form.Right, "the context menu opens past the right edge");
            if (menu != null && popup() != null)
            {
                Point submenu = OnScreen(control, menu.ItemRect("Line width"));
                Post(popup(), 0x0200, submenu);
                Pump(400);
                check(menu.ItemRect("Thick").Width > 0 && screen.Contains(OnScreen(control, menu.ItemRect("Thick"))), "and its submenu beside it");
                SaveScreen(form, Path.ChangeExtension(output, ".menu.png"));
            }

            control.AllowPopupsOutside = false;
            Pump(300);
            check(popup() == null && OpenMenu(control) == null, "turned off: closed");
            colors.IsDropDownOpen = true;
            Pump(400);
            check(colors.IsDropDownOpen && popup() == null, "then the list opens in the figure");
            check(control.LastRenderError == null, "no frame failed: " + control.LastRenderError);
            form.Close();

            text.AppendLine(failed == 0 ? "self test: all passed" : "self test: " + failed + " failed");
            File.WriteAllText(output, text.ToString());
            return failed == 0 ? 0 : 1;
        }

        private static ContextMenu OpenMenu(FigureControl control) { return control.Figure.Elements.OfType<ContextMenu>().FirstOrDefault(); }

        private static Point OnScreen(FigureControl control, ScottPlot.PixelRect r)
        {
            return control.Controls[0].PointToScreen(new Point((int)(r.Left + r.Right) / 2, (int)(r.Top + r.Bottom) / 2));
        }

        // whether the screen shows more than one color along an item of the menu
        private static bool HasInk(ContextMenu menu, FigureControl control, string item)
        {
            ScottPlot.PixelRect r = menu.ItemRect(item);
            Point corner = control.Controls[0].PointToScreen(new Point((int)r.Left, (int)r.Top));
            using (Bitmap picture = Capture(new Rectangle(corner.X, corner.Y, (int)r.Width, (int)r.Height)))
            {
                var seen = new HashSet<int>();
                for (int y = 4; y < picture.Height - 4; y++)
                    for (int x = 4; x < picture.Width - 4; x++) seen.Add(picture.GetPixel(x, y).ToArgb());
                return seen.Count > 4 && seen.Count < 400;
            }
        }

        private static void Click(Control window, Point screen)
        {
            Post(window, 0x0200, screen);
            Post(window, 0x0201, screen);
            Post(window, 0x0202, screen);
        }

        private static void Post(Control window, int message, Point screen)
        {
            Point p = window.PointToClient(screen);
            PostMessage(window.Handle, message, message == 0x0201 ? (IntPtr)1 : message == 0x0204 ? (IntPtr)2 : IntPtr.Zero, (IntPtr)((p.Y << 16) | (p.X & 0xFFFF)));
        }

        private static void Pump(int milliseconds)
        {
            DateTime end = DateTime.Now.AddMilliseconds(milliseconds);
            while (DateTime.Now < end)
            {
                Application.DoEvents();
                Thread.Sleep(10);
            }
        }

        private static void SaveScreen(Form form, string path)
        {
            Rectangle r = Rectangle.Inflate(form.Bounds, 60, 0);
            r.Height += 260;
            r.Width += 160;
            using (Bitmap picture = Capture(r)) picture.Save(path, System.Drawing.Imaging.ImageFormat.Png);
        }

        // BitBlt with CAPTUREBLT: the layered windows are in the picture too
        private static Bitmap Capture(Rectangle r)
        {
            var picture = new Bitmap(r.Width, r.Height);
            using (Graphics g = Graphics.FromImage(picture))
            {
                IntPtr target = g.GetHdc();
                IntPtr screen = GetDC(IntPtr.Zero);
                BitBlt(target, 0, 0, r.Width, r.Height, screen, r.X, r.Y, 0x00CC0020 | 0x40000000);
                ReleaseDC(IntPtr.Zero, screen);
                g.ReleaseHdc(target);
            }
            return picture;
        }

        [DllImport("user32.dll")]
        private static extern bool PostMessage(IntPtr window, int message, IntPtr w, IntPtr l);

        [DllImport("gdi32.dll")]
        private static extern bool BitBlt(IntPtr dest, int x, int y, int width, int height, IntPtr source, int sx, int sy, int operation);

        [DllImport("user32.dll")]
        private static extern IntPtr GetDC(IntPtr window);

        [DllImport("user32.dll")]
        private static extern int ReleaseDC(IntPtr window, IntPtr dc);
    }
}
```
<sub>source: [`src/examples/AtlasPlot.Examples.Popups/Program.cs`](../src/examples/AtlasPlot.Examples.Popups/Program.cs)</sub>
<!-- /include -->

## A title bar for any form, MDI children too

`TitleBarHost` (namespace `AtlasPlot.WinForms`) puts a `TitleBar` in place of the one Windows gives a form. Add it to the
form, a main window, an MDI parent or an MDI child: `Controls.Add(new TitleBarHost())`.

- It docks at the top and stays above the controls added after it, a `RibbonHost` too.
- It shows the form's text, icon and buttons (`MinimizeBox`, `MaximizeBox`, `ControlBox`), and whether the form is active.
- The form keeps its `FormBorderStyle`: it is resized from its borders, and a main window snaps and has its shadow. A right
  click on the bar opens the window's menu.
- `UseNativeTitleBar` switches to Windows' own bar and back while the form is open; removing the control does it too.
- `host.TitleBar` is the bar, to style it or to hear its buttons (`ButtonClicked`).

A maximized MDI child keeps its bar, which restores it. A minimized one is a
small bar of the same look at the bottom of the parent, with its restore, maximize and close buttons.
A form whose whole content is one `FigureControl` can use `ReplaceTitleBar()` instead, which draws the bar in that figure.

<!-- include: src/examples/AtlasPlot.Examples.Mdi/Program.cs -->
```cs
// An MDI application whose windows, the parent and its children, have AtlasPlot's title bar in place of Windows'
// (TitleBarHost), and a ribbon. "Windows' title bars" in the ribbon switches between the two.
using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using AtlasPlot.Controls;
using AtlasPlot.WinForms;
using FigureCommand = AtlasPlot.Interactivity.FigureCommand;

namespace AtlasPlot.Examples.Mdi
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            Application.EnableVisualStyles();
            if (args.Length == 2 && args[0] == "--selftest") return SelfTest.Run(args[1]);
            Application.Run(new MainForm());
            return 0;
        }
    }

    internal sealed class MainForm : Form
    {
        private bool nativeBars;

        public readonly TitleBarHost Bar = new TitleBarHost();

        public MainForm()
        {
            Text = "An MDI application";
            Size = new Size(1000, 680);
            IsMdiContainer = true;
            Bar.TitleBar.Style = TitleBarStyle.Accent();
            Controls.Add(Bar);

            var ribbon = new RibbonHost();
            RibbonTab home = ribbon.Ribbon.AddTab("Home");
            RibbonGroup windows = home.AddGroup("Windows");
            windows.AddLarge(new FigureCommand("New", () => AddChild()));
            windows.AddMedium(new FigureCommand("Cascade", () => LayoutMdi(MdiLayout.Cascade)));
            windows.AddMedium(new FigureCommand("Side by side", () => LayoutMdi(MdiLayout.TileVertical)));
            home.AddGroup("Title bars").AddMedium(FigureCommand.Toggle("Windows' title bars", false, UseNativeBars));
            Controls.Add(ribbon);   // under the title bar, which stays the first

            AddChild();
            AddChild();
        }

        public ChildForm AddChild()
        {
            var child = new ChildForm("Signal " + (MdiChildren.Length + 1)) { MdiParent = this };
            child.Bar.UseNativeTitleBar = nativeBars;
            child.Show();
            return child;
        }

        public void UseNativeBars(bool use)
        {
            nativeBars = use;
            Bar.UseNativeTitleBar = use;
            foreach (ChildForm child in MdiChildren.OfType<ChildForm>()) child.Bar.UseNativeTitleBar = use;
        }
    }

    internal sealed class ChildForm : Form
    {
        public readonly TitleBarHost Bar = new TitleBarHost();

        public ChildForm(string title)
        {
            Text = title;
            Size = new Size(460, 320);
            var figure = new FigureControl { Dock = DockStyle.Fill };
            figure.Figure.AddAxes2D().Plot.Add.Signal(ScottPlot.Generate.Sin(200, 3));
            Controls.Add(figure);
            Controls.Add(Bar);   // that is all it takes
        }
    }
}
```
<sub>source: [`src/examples/AtlasPlot.Examples.Mdi/Program.cs`](../src/examples/AtlasPlot.Examples.Mdi/Program.cs)</sub>
<!-- /include -->

## Colors, images and fonts of Windows Forms

`DrawingExtensions` (namespace `AtlasPlot.WinForms`) converts between System.Drawing and what a figure takes:

| From System.Drawing | To a figure | Back |
|---|---|---|
| `Color`, a list of colors | `ToScottPlotColor()`, `ToScottPlotColors()` | `ToDrawingColor()` |
| `Image`, `Icon` | `ToIconSource()` | `ToBitmap(width, height, color)` |
| `Image` | `ToSKImage()`, `ToScottPlotImage()` | `ToBitmap()` |
| `Font` | `labelStyle.SetFont(font)` | |
| `Point`, `PointF` | `ToPixel()` | `ToPointF()` |
| `Size`, `SizeF` | `ToPixelSize()` | `ToSizeF()` |
| `Rectangle`, `RectangleF` | `ToPixelRect()` | `ToRectangleF()` |

`figure.ToBitmap(width, height)` draws a whole figure into a bitmap. Images are copied, so the original can be disposed;
convert an image once and keep the result, rather than at each frame.

<!-- include: src/examples/AtlasPlot.Examples.DrawingExtensions/Program.cs -->
```cs
// Colors, images and fonts of Windows Forms in a figure, and the figure's icons and drawings in Windows Forms controls
// (the extension methods of AtlasPlot.WinForms.DrawingExtensions).
using System;
using System.Drawing;
using System.Windows.Forms;
using AtlasPlot.Icons;
using AtlasPlot.WinForms;
using Button = AtlasPlot.Controls.Button;

namespace AtlasPlot.Examples.DrawingExtensions
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            if (args.Length == 2 && args[0] == "--selftest") return SelfTest.Run(args[1]);
            Application.EnableVisualStyles();
            Application.Run(MakeWindow());
            return 0;
        }

        internal static Form MakeWindow()
        {
            var form = new Form { Text = "System.Drawing and AtlasPlot", Width = 900, Height = 520 };
            var control = new FigureControl { Dock = DockStyle.Fill };
            Figure figure = control.Figure;

            // the colors of Windows, and the form's font, in the plot
            Axes2D axes = figure.AddAxes2D();
            figure.Background = SystemColors.Control.ToScottPlotColor();
            axes.Plot.Add.Palette = ScottPlot.Palette.FromColors(
                new[] { Color.SteelBlue, Color.DarkOrange, Color.SeaGreen }.ToScottPlotColors());
            for (int i = 0; i < 3; i++) axes.Plot.Add.Signal(ScottPlot.Generate.Sin(200, 3 - i));
            axes.Plot.Title("In the font of the form");
            axes.Plot.Axes.Title.Label.SetFont(new Font(form.Font.FontFamily, 14, FontStyle.Italic));

            // a System.Drawing image (a resource of the project, say) on a button of the figure
            figure.Add(new Button(SystemIcons.Information.ToIconSource(), "About"), new FigureRect(0.8, 0.02, 0.16, 0.08));

            // an SVG icon of AtlasPlot on a ToolStrip, and the figure as a bitmap
            IconSource camera = IconSource.FromSvg("<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 24 24'>"
                + "<path d='M3 7h4l2-3h6l2 3h4v13H3z' fill='currentColor'/><circle cx='12' cy='13' r='4' fill='white'/></svg>");
            var tools = new ToolStrip();
            tools.Items.Add("Preview", camera.ToBitmap(16, 16, SystemColors.ControlText), (s, e) =>
            {
                using (Bitmap picture = figure.ToBitmap(640, 360))
                using (var preview = new Form { Text = "Preview", ClientSize = picture.Size, BackgroundImage = picture })
                    preview.ShowDialog(form);
            });

            form.Controls.Add(control);
            form.Controls.Add(tools);
            return form;
        }
    }
}
```
<sub>source: [`src/examples/AtlasPlot.Examples.DrawingExtensions/Program.cs`](../src/examples/AtlasPlot.Examples.DrawingExtensions/Program.cs)</sub>
<!-- /include -->

## Formatted text

`TextBlock.Inlines` holds formatted text, read only, with Avalonia's names (namespace `AtlasPlot.Controls.Documents`): a
`Run` of text, a `Span` of other pieces, `Bold`, `Italic` and `Underline` (spans that set those), a `LineBreak`. Each piece
may set `Foreground`, `Background`, `FontSize`, `FontFamily`, `FontWeight`, `FontStyle` and `TextDecorations` (`Underline`,
`Strikethrough`); what it does not set comes from its span and, at the top, from the `TextBlock`, which follows the theme.
`Text` stays as it was: with `Inlines` filled, they are shown in its place; a `TextBlock` with only `Text`, on one line, is
drawn as before. `TextWrapping` breaks between words (inside a word longer than the line, by characters), `TextAlignment`,
`TextTrimming` (an ellipsis where a line has no room, or on the last line that fits when it wraps) and `LineHeight` work
with sizes mixed on one baseline. Each part is drawn in a font that has its characters (the system's for an emoji or a
script the font lacks) and shaped by HarfBuzz; a stretch right to left among others, or the other way round, is put in
the order it is read, numbers left to right.

A `Hyperlink` is a link in the text, with the rules, the color (`Theme.Link`) and `IsVisited` of `HyperlinkButton`: only an
http, https or mailto `NavigateUri` opens, any other only raises its `Click` and `TextBlock.LinkClicked`. It may break
across lines. Tab goes through each link of the text, Enter or a click opens it. `run.Bind("Text", new Binding("Name"))`
ties a run to the data context of its `TextBlock`. A screen reader hears the whole text, and each link as a link; SVG and
PDF keep it as text ([recipe](cookbook/applications.md#applications-formatted-text)).

## Shortcuts while typing

The `Shortcut` of a command of a ribbon, a button or a menu bar runs it anywhere in the figure. While a field is typed in
(a `TextBox`, a `TextArea`, a cell being edited, the system's text box that Windows Forms, Avalonia or Blazor puts over a
field), the field keeps the keys it uses, even when they do nothing at that moment: the arrows, Home, End, Page Up and Down,
Delete, Backspace, Insert, Enter, Tab, Escape, and Ctrl with C, V, X, A, Z or Y. Any other key with Ctrl or with Alt, and
F1 to F12, reach the commands; Ctrl and Alt together (AltGr, which types a character) stay text, and a key with neither is
always text. Before the command runs, the field writes what was typed as leaving it would (its binding, the object of its
cell), so Ctrl+S saves what is on the screen; the field keeps the keyboard and the caret. In Blazor, a page served by
WebAssembly stops the browser's own use of the key (saving the page); on a server the command runs and the browser may act
too. With a field focused that does not type (a list, a slider), a key with Ctrl or Alt goes to it first (Ctrl+C copies
the rows of a list), and to the commands when it does not use it.

## Moving to Avalonia

The controls that Avalonia has too are called as there, so a user interface written here can move to Avalonia later (or the other way)
without being thought out again: the tree of panels, the names of the types, of most properties and of the events stay. What
to change:

| In AtlasPlot | In Avalonia |
|---|---|
| `using AtlasPlot.Controls;` | `using Avalonia.Controls;`, and `Avalonia` and `Avalonia.Layout` for `Thickness`, the alignments and `Orientation` |
| `figure.Content = panel` | `window.Content = panel` |
| an axes in a panel | a `FigureView` with a figure that holds the axes |
| colors: `Background = color`, `Foreground`, `BorderBrush` | brushes: `Background = new SolidColorBrush(color)` |
| sizes are `float`, `NumericUpDown.Value` is a `double` | sizes are `double`, `NumericUpDown.Value` is a `decimal?` |
| `Border.BorderThickness` and `CornerRadius` are numbers | a `Thickness` and a `CornerRadius` |
| `Style` objects (`ControlStyle`, `SliderStyle`...), `figure.Theme` | styles and themes |
| `TextArea` | a `TextBox` with `AcceptsReturn = true` |
| `Image.Source`: an `IconSource` (`IconSource.FromSvgFile`, `FromResource`, `FromImage`) | an `IImage`: `new Bitmap(path)`, or an `SvgImage` of Avalonia.Svg |
| `slider.Bind(model, m => m.Amplitude)` | `slider.Bind(Slider.ValueProperty, new Binding("Amplitude") { Source = model })` or XAML |
| `label.Bind(l => l.Text, new Binding("Name"))`, the property named in code | `label.Bind(TextBlock.TextProperty, new Binding("Name"))`; `Binding`, `DataContext`, `Mode` and the rest are the same (`Avalonia.Data`) |
| the default mode: both ways for a property with a `…Changed` event | both ways for the properties declared so (`Text`, `Value`, `IsChecked`...) |
| `HyperlinkButton` opens an http, https or mailto `NavigateUri` with the launcher of the control that shows the figure (Avalonia's, a new tab of the browser in Blazor, the system's program in Windows Forms) | the same; any other address only raises `Click` here |
| `ComboBox.SelectionMode` Multiple, `SelectedValues`, `ShowsSelectAll` | a `ComboBox` holds one choice: a `ListBox` with `SelectionMode="Multiple"` in a `Flyout` of a `DropDownButton`, or a third-party CheckComboBox |
| a `FigureCommand` (an `ICommand`) | works as it is in `Button.Command` and `MenuItem.Command` |
| `Hyperlink` in `TextBlock.Inlines` (as WPF's) | Avalonia has no link in a `TextBlock`: a `HyperlinkButton` beside it, or `InlineUIContainer`; `TextBlock.LinkClicked` is AtlasPlot's |
| `Button.Icon`, `Label` on sliders and fields, `NumericUpDown.Unit` | a panel with an image or a `TextBlock` in it |
| `ListBox` with `Columns`, a check box per item (`ViewItem`) | a `DataGrid`, or an item template |
| `DataGridNumericColumn`, `DataGridDateColumn`, and the typed columns in a `ListBox` or a `TreeView` | a `DataGridTemplateColumn` with a `NumericUpDown` or a `CalendarDatePicker`; a `TreeDataGrid` for a tree with columns |
| `DataGridComboBoxColumn` (`ItemsSource`, `DisplayMemberBinding`, the cell's `Binding`) | a `DataGridTemplateColumn` with a `ComboBox`: Avalonia's `DataGrid` has no combo box column |
| `TextBox.Pattern`, `PatternMessage`, `IsRequired`, `AllowedCharacters` | a `RegularExpression` or `Required` attribute on the property, or a `ValidationRule` of your own; a handler of `TextInput` that sets `e.Handled` |
| `ErrorDisplay`, a panel's `HasErrors` and `Validate()` | the `DataValidationErrors` template of the theme; code of your own that walks the controls |
| `DropDownButton.MenuItems` | `DropDownButton.Flyout`, a `MenuFlyout` |
| `AutomationProperties.SetName(control, "…")` | the same (`Avalonia.Automation`) |
| `GroupBox` | in Avalonia 12, or a `HeaderedContentControl` |
| `GridSplitter.PreviewColor` | `PreviewContent`, a template |
| `DragDrop.SetAllowDrop(element, true)`, `element.AddHandler(DragDrop.DropEvent, h)`, `DragDrop.DoDragDrop(e, data, effects)` | the same (`Avalonia.Input`); `DataObject`, `DataFormats` and `DragEventArgs` too |
| `TreeView.ExpanderKind`, `TreeView.ShowLines` | a control theme of your own for `TreeViewItem` |
| `HorizontalScrollBarVisibility` of a list or a tree | `ScrollViewer.HorizontalScrollBarVisibility` attached to it; its own property in `DataGrid`, as `FrozenColumnCount` |
| `FilterText`, `Filter` of a list or a tree | a filter of your own on the collection shown (`DataGridCollectionView.Filter` in a `DataGrid`) |
| `SaveColumnLayout`, `RestoreColumnLayout` | code of your own that reads and writes each column's `Width`, `DisplayIndex`, `IsVisible` and `SortDirection` |
| columns of a list or a tree sorted by a click on the header, also in a tree (`SortBy`, `Sorting`), and the menu of the columns (`ShowsColumnMenu`) | `DataGrid` sorts and reorders its own columns (`CanUserSortColumns`, `CanUserReorderColumns`, `Sorting`, `ColumnReordered`); it has no menu of the columns, and no tree |
| `SelectionMode.MultipleSameLevel`, `HideSelection` | nothing by themselves: a handler of `SelectionChanged`, a style of your own |
| `AlwaysSelected = true`, `SelectionMode.Toggle` alone | flags of `SelectionMode`: `Multiple, Toggle, AlwaysSelected` |
| `ListBox.CanDragItems` and the rows a list places itself (`ItemsDropped`) | handlers of your own on the list: Avalonia's lists drag nothing by themselves |
| `e.GetPosition(element)` returns a `Pixel` | a `Point` |
| `TabItem.CanClose`, `IsModified`, `TabControl.CanReorderTabs`, `TabClosing`, `TabMoved`, `TabStyle.Documents` | a header template of your own for `TabItem` (a button that removes the item), and drag handlers on the tabs |

A file that uses both needs an alias for a name that both have: `using AButton = AtlasPlot.Controls.Button;`.

These have no counterpart there: `Knob`, `Gauge`, `RangeSlider`, `SegmentedControl`, `RadioGroup`, `ChipGroup`, `Ribbon`, `HoverPanel`,
`FloatingWindow`, `Dialog`, `StatusBar`, toasts, and what belongs to a plot (`ViewCube`, `NavigationPad`, `ColorRangeBar`, `ColormapPicker`,
`LegendView`, `OverviewNavigator`, `ShapeToolbar`, `FigureInspector`). Neither do `TableLayout`, anchors and docking in the figure: use the panels where the layout
should move.
