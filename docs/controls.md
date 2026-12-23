[Home](README.md) · [Getting started](getting-started.md) · [Cookbook](cookbook/README.md) · [Figures](figures.md) · [Axes](axes.md) · [Layout](layout.md) · [Plottables](plottables.md) · [Interaction](interaction.md) · **Controls** · [Colors & themes](colors-and-themes.md) · [Rendering & export](rendering.md) · [Architecture](architecture.md)

# Controls

Controls are drawn in the figure, by the same Skia canvas as the plots: they look the same in WinForms, Avalonia,
the browser and in exported images, and they can sit over a plot, in a panel, or anywhere a placement puts them.
Recipes: [Applications](cookbook/applications.md), [Controls](cookbook/controls.md), [Containers](cookbook/containers.md), [Ribbon](cookbook/ribbon.md),
[Layout](cookbook/layout.md).

## What every control has

- **A base, `Control`** (in `AtlasPlot.Controls`, with all the others): `IsEnabled` (a disabled control takes no input, and the mouse over it reaches nothing below)
  and `ToolTip` (shown when the mouse rests on it).
- **A place**: any placement. `AnchorPlacement` keeps a control at its size in a corner or stretches it along an
  edge; a `TableLayout` cell lines controls up in a form; a `ScrollViewer`, `GroupBox`, `Expander`,
  `FloatingWindow`, `Dialog` or `HoverPanel` holds them; or a tree of panels (`Grid`, `DockPanel`, `StackPanel`) lays out the
  whole figure ([Layout](layout.md)). Every control knows the size it would like
  (`IDesiredSize`), used when the placement gives none.
- **A look**: a style object (`ControlStyle`, `ToggleStyle`, `SliderStyle`, `MenuStyle`, `ListStyle`, `PanelStyle`...)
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
  `UpdateSource()`, `Dispose()`. Every element raises `PropertyChanged`, so one can be the source of another.
- **The names of Avalonia**, for the controls that both have: the types, properties and events below are called as there, and
  the others follow the same pattern: `Minimum`, `Maximum`, `Value` and `ValueChanged` for values; `Items`,
  `SelectedIndex`, `SelectedItem` and `SelectionChanged` for a choice; `Content` for the text in a control, `Header` for a
  title, `Label` for a text beside it; `IsDropDownOpen` for what drops down; `...Changed` after a change, `...Ending`
  before one that can be refused. See [Moving to Avalonia](#moving-to-avalonia).

## The controls

| Control | What it is | Main members | Events | In other libraries |
|---|---|---|---|---|
| `Button` | a push button (in the figure) | `Content`, `Icon`, `IconPlacement`, `Command`, `Style` | `Click` | Button |
| `Button2D` | a button tied to a point of a 2D plot | `Text`, `Position`, `Alignment` | `Clicked` | — |
| `DropDownButton` | a button that drops a menu | `MenuItems`, `IsDropDownOpen`, `MenuStyle` | (the items' `Click`) | DropDownButton, SplitButton |
| `ToggleSwitch`, `CheckBox` | on/off: a switch or a check box | `IsChecked`, `Content`, `Style` (`Ios`, `Material`, `Fluent`, `Checkbox`...) | `IsCheckedChanged` | ToggleSwitch, CheckBox |
| `RadioButton` | one choice of several, a control each | `IsChecked`, `GroupName`, `Content` | `IsCheckedChanged` | RadioButton |
| `RadioGroup` | the choices in one control, one chosen | `Items`, `SelectedIndex`, `Orientation` | `SelectionChanged` | RadioButton group |
| `SegmentedControl` | a row of segments, one chosen | `Items`, `SelectedIndex` | `SelectionChanged` | segmented control, ToggleButton group |
| `ComboBox` | a drop-down choice | `Items`, `SelectedIndex`, `SelectedItem`, `PlaceholderText` | `SelectionChanged` | ComboBox, `<select>` |
| `ColormapPicker` | a combo box of colormaps | `Colormaps`, `Colormap` | `SelectionChanged` | — |
| `Slider` | a value on a track | `Minimum`, `Maximum`, `Value`, `TickFrequency`, `IsSnapToTickEnabled`, `TickPlacement`, `Orientation` | `ValueChanged` | Slider, TrackBar, `<input type=range>` |
| `RangeSlider` | a range with two thumbs | `LowerValue`, `UpperValue`, `MinimumRange` | `RangeChanged` | RangeSlider |
| `Knob` | a rotary value | `Minimum`, `Maximum`, `Value`, `DefaultValue` | `ValueChanged` | knob, dial |
| `NumericUpDown` | a number with − and + | `Minimum`, `Maximum`, `Value`, `Increment`, `FormatString`, `Unit` | `ValueChanged` | NumericUpDown, `<input type=number>` |
| `TextBox` | a line of text (edited by the system's text box) | `Text`, `PlaceholderText`, `MaxLength`, `SelectionStart`, `SelectionEnd` | `TextChanged`, `Submitted`, `GotFocus`, `LostFocus` | TextBox, `<input>` |
| `TextArea` | text of many lines, or a log (`IsReadOnly`) | `Text`, `TextWrapping`, `AppendLine`, `MaxLineCount`, `AcceptsTab`, `Undo`, `Redo` | `TextChanged` | multiline TextBox, `<textarea>` |
| `AutoCompleteBox` | a text field with suggestions | `ItemsSource`, `SuggestionProvider` | `SelectionChanged` | AutoCompleteBox, `<datalist>` |
| `ColorPicker`, `ColorView` | a color, and the chooser itself | `Color`, `IsAlphaEnabled`, `PaletteColors` | `ColorChanged` | ColorPicker, `<input type=color>` |
| `CalendarDatePicker`, `Calendar` | a date (and time), and the calendar | `SelectedDate`, `ShowTime`, `DisplayDateStart`, `DisplayDateEnd` | `SelectedDateChanged`, `SelectedDatesChanged` | DateTimePicker, Calendar |
| `ChipGroup` | chips that select and remove | `Chips`, `SelectionMode` | `SelectionChanged`, `ChipRemoved` | chips, tags |
| `ListBox`, `TreeView` | rows (and nodes), columns, check boxes, rows dragged and dropped | `Items` (`ListBoxItem`, `TreeViewItem`), `Columns`, `SelectionMode`, `CanDragItems`, `GetDropLocation` | `SelectionChanged`, `ItemChecked`, `ItemActivated`, `ItemsDropped` | ListView, TreeView |
| `DataGrid` | a list with cells edited in place | `Columns` (`IsReadOnly`), `BeginEdit`, `CommitEdit`, `CancelEdit` | `CellEditEnding`, `CellEditEnded` | DataGrid |
| `LegendView` | an axes' legend as a list | `Axes` | `PlottableHovered` | — |
| `ProgressBar` | progress, a bar or a ring | `Minimum`, `Maximum`, `Value`, `IsIndeterminate`, `ShowProgressText` | — | ProgressBar |
| `Gauge` | a value on a dial | `Value`, `Zones`, `ShowNeedle` | — | gauge |
| `TextBlock` | a line of text | `Text`, `TextAlignment`, `FontWeight`, `Foreground` | — | Label |
| `ContextMenu`, `Menu` | drawn menus; the context menu is one | `Items` (`MenuItem`, `Separator`) | `Closed` | ContextMenu, MenuStrip |
| `Ribbon` | Office's ribbon: tabs, groups, galleries, application menu, quick access | `Tabs`, `SelectedIndex`, `IsMinimized`, `QuickAccess`, `ApplicationMenu`, `Style` | `SelectionChanged`, `MinimizedChanged` | Ribbon (WPF, DevExpress, Office) |
| `RibbonButton`, `RibbonGallery` | a button (large, medium, small; toggle, drop-down, split) and a gallery of a ribbon group | `Command`, `Size`, `Kind`, `IsChecked`, `Items`, `SelectedIndex` | `Click`, `SelectionChanged` | RibbonButton, RibbonSplitButton, RibbonGallery |
| `TitleBar` | a window's title bar drawn in the figure; replaces the form's (`ReplaceTitleBar()`) | `Title`, `Icon`, `ShowMinimize`, `ShowMaximize`, `ShowClose`, `CanMove`, `Style` | `ButtonClicked` | custom title bar, WindowChrome |
| `FigureCommand` | what the user can do, shown by buttons, menu items and shortcuts | `Text`, `Icon`, `Shortcut`, `Execute`, `CanExecute`, `IsChecked` | `Changed` | ICommand, RoutedCommand |
| `HoverPanel` | a button that opens a panel on hover | `Add`, `AddTab`, `Side` | `Opened`, `Closed` | flyout, popover |
| `ScrollViewer`, `GroupBox`, `Expander` | containers that stack controls, or hold one `Content` | `Children`, `Content`, `Header`, `IsExpanded`, `Group` | `Expanded`, `Collapsed` | ScrollViewer, GroupBox, Expander |
| `StackPanel`, `DockPanel`, `Grid`, `Border` | panels that lay out what is in them ([Layout](layout.md)) | `Children`, `Spacing`, `LastChildFill`, `RowDefinitions`, `ColumnDefinitions` (with `MinWidth`, `MaxWidth`, `ActualWidth`), `Child` | — | the same, in WPF and Avalonia |
| `AxesToolbar` | buttons in the corner of an axes, as MATLAB's axes toolbar: select, pan and zoom modes, zoom in and out, restore the view | `Buttons`, `ButtonSize`, `Orientation`, `Mode`, colors | `ButtonClicked` | — |
| `GridSplitter` | the bar between two columns or rows of a `Grid` that the mouse drags to resize them | `ResizeDirection`, `ResizeBehavior`, `ShowsPreview`, `DragIncrement`, `KeyboardIncrement` | `DragStarted`, `DragDelta`, `DragCompleted` | SplitContainer, GridSplitter |
| `Thumb` | a control the mouse drags, the base of a splitter or a grip of your own | `IsDragging`, `Background` | `DragStarted`, `DragDelta`, `DragCompleted` | Thumb |
| `FigureInspector` | a tree of a figure's parts and editors for their properties | `Target`, `SelectedObject`, `TreeShare` | `Changed` | PropertyGrid |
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

Writing a control of your own: derive from `Control`, draw in `Render` with `ControlPainter` (rounded boxes, states,
shadows, text), take input through `IInputElement`, and the pointer through `IClickable` and `IHoverable`; see
[Interaction](interaction.md).

## Pages in XML

A window, a panel or a control of your own can be written in XML, as in Avalonia's XAML. The page below is a figure
(`Figure` is its root) with a panel of controls beside an axes:

- Attributes set properties: texts, numbers, `bool`, enums, colors (`#RRGGBB` or a name), thicknesses (`"8,4"`), the
  definitions of a grid (`"Auto,*"`), and any type with a static `Parse(string)` or a `[ValueParser]` method.
- `DockPanel.Dock="Left"` and `Grid.Row="1"` are attached properties.
- An event takes the name of a method of the code-behind.
- What is written inside an element goes to its `[Content]` property: the children of a panel, the text of a button,
  the items of a menu or a tree.
- `<Grid.RowDefinitions>` sets a property with elements. A list of texts can be written `Items="Apples, Pears"`, or
  with an `<x:String>` per item.
- `{Binding}` (with `Mode`, `StringFormat`, `Converter`, `ElementName`, `RelativeSource`...), `{RelativeSource}`,
  `{x:Static}`, `{x:Type}` and `{x:Null}` are markup extensions. `{}` starts a value that begins with a brace.
- `x:Name` names an element; `xmlns:local="clr-namespace:MyApp"` gives the page your own types.

<!-- include: src/examples/AtlasPlot.Examples.Xml/MainWindow.axml -->
```
<?xml version="1.0" encoding="utf-8"?>
<!-- A figure written in XML: compiled with the project into MainWindow.axml.g.cs (a partial class of MainWindow). -->
<Figure xmlns="https://github.com/juliosfernandes/AtlasPlot"
        xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
        xmlns:local="clr-namespace:AtlasPlot.Examples.Xml"
        xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance"
        xsi:schemaLocation="https://github.com/juliosfernandes/AtlasPlot atlasplot.xsd"
        x:Class="AtlasPlot.Examples.Xml.MainWindow">
  <DockPanel>
    <StackPanel DockPanel.Dock="Left" Width="260" Spacing="8">
      <!-- a control of this project, written in Header.axml -->
      <local:Header />
      <TextBox x:Name="nameBox" Text="{Binding Name, Mode=TwoWay}" />
      <Slider x:Name="amplitude" Minimum="0" Maximum="4" Value="{Binding Amplitude}" />
      <TextBlock Text="{Binding Amplitude, StringFormat='Amplitude: {0:F2}'}" />
      <ToggleSwitch Content="Grid" IsChecked="{Binding ShowGrid}" />
      <Button x:Name="reset" Click="OnReset">Reset</Button>
    </StackPanel>
    <Axes2D x:Name="axes" />
  </DockPanel>
</Figure>
```
<sub>source: [`src/examples/AtlasPlot.Examples.Xml/MainWindow.axml`](../src/examples/AtlasPlot.Examples.Xml/MainWindow.axml)</sub>
<!-- /include -->

**Compiled with the project** (Visual Studio 2017 and MSBuild): import `AtlasPlot.Xml.targets` after the C# targets
and mark the pages as `AtlasPlotXml` items, as [the example's project](../src/examples/AtlasPlot.Examples.Xml/AtlasPlot.Examples.Xml.csproj)
does. Before the compiler, `CompileAtlasPlotXml` turns each page into `obj\...\Page.axml.g.cs`:

- a partial class of `x:Class`, derived from the root's type, with a field for each `x:Name` and `InitializeComponent()`;
- the code-behind is the other part of the class.

IntelliSense sees the fields, an error in a page is reported at its line and column (a misspelled property says
"did you mean"), and a handler missing from the code-behind is the compiler's error at the line of the page.

The task also writes `atlasplot.xsd` beside the project. For completion in the XML editor:

- point the page to it with `xsi:schemaLocation`;
- once, open the `.axml` files with the XML editor (Tools > Options > Text Editor > File Extension).

The task runs in a process of its own, so Visual Studio keeps no file locked.

<!-- include: src/examples/AtlasPlot.Examples.Xml/MainWindow.axml.cs -->
```cs
using System;

namespace AtlasPlot.Examples.Xml
{
    /// <summary>
    /// The code-behind of MainWindow.axml: the page gives the base class (Figure), a field per x:Name (nameBox,
    /// amplitude, reset, axes) and InitializeComponent; this part has the data and the handlers.
    /// </summary>
    public partial class MainWindow
    {
        private readonly Settings settings = new Settings();

        public MainWindow()
        {
            InitializeComponent();
            DataContext = settings;   // what {Binding ...} reads
            settings.PropertyChanged += (sender, e) => Draw();
            Draw();
        }

        public Settings Settings { get { return settings; } }

        private void Draw()
        {
            axes.Plot.Clear();
            axes.Plot.Add.Signal(ScottPlot.Generate.Sin(200, settings.Amplitude));
            axes.Plot.Grid.IsVisible = settings.ShowGrid;
            axes.Plot.Title(settings.Name);
            axes.Invalidate();
        }

        private void OnReset(object sender, EventArgs e)
        {
            settings.Name = "Signal";
            settings.Amplitude = 1;
            settings.ShowGrid = true;
        }
    }
}
```
<sub>source: [`src/examples/AtlasPlot.Examples.Xml/MainWindow.axml.cs`](../src/examples/AtlasPlot.Examples.Xml/MainWindow.axml.cs)</sub>
<!-- /include -->

**A control of your own** is a page whose root is a `UserControl` (or any element) with `x:Class`. The other pages of
the same project use it as an element (`<local:Header />`), with the properties of its root's type. Properties
declared in its code-behind are not known before the project is compiled: to set those in another page, put the
control in a library that the project references.

<!-- include: src/examples/AtlasPlot.Examples.Xml/Header.axml -->
```
<?xml version="1.0" encoding="utf-8"?>
<!-- A control of its own: a UserControl page, used in MainWindow.axml as <local:Header /> -->
<UserControl xmlns="https://github.com/juliosfernandes/AtlasPlot"
             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
             xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance"
             xsi:schemaLocation="https://github.com/juliosfernandes/AtlasPlot atlasplot.xsd"
             x:Class="AtlasPlot.Examples.Xml.Header"
             Padding="8" Background="#EEF2FF">
  <TextBlock x:Name="title" FontWeight="Bold" Text="{Binding Name, StringFormat='Signal: {0}'}" />
</UserControl>
```
<sub>source: [`src/examples/AtlasPlot.Examples.Xml/Header.axml`](../src/examples/AtlasPlot.Examples.Xml/Header.axml)</sub>
<!-- /include -->

**At run time**, `AxmlLoader` reads the same pages from a text or a file:

- `AxmlLoader.Load(xml, codeBehind)`: the handlers are methods of `codeBehind`, and the named elements go to its
  fields of the same names;
- `AxmlLoader.Populate(this, xml)` fills an object that is the root, as the generated `InitializeComponent` does.

An error throws an `AxmlException` that lists each error with its line and column. See the
[recipe](cookbook/applications.md#applications-xml-page).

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
| `slider.Bind(model, m => m.Amplitude)` | `slider.Bind(Slider.ValueProperty, new Binding("Amplitude") { Source = model })` or XAML |
| `label.Bind(l => l.Text, new Binding("Name"))`, the property named in code | `label.Bind(TextBlock.TextProperty, new Binding("Name"))`; `Binding`, `DataContext`, `Mode` and the rest are the same (`Avalonia.Data`) |
| the default mode: both ways for a property with a `…Changed` event | both ways for the properties declared so (`Text`, `Value`, `IsChecked`...) |
| a `FigureCommand` (an `ICommand`) | works as it is in `Button.Command` and `MenuItem.Command` |
| `Button.Icon`, `Label` on sliders and fields, `NumericUpDown.Unit` | a panel with an image or a `TextBlock` in it |
| `ListBox` with `Columns`, a check box per item (`ViewItem`) | a `DataGrid`, or an item template |
| `DropDownButton.MenuItems` | `DropDownButton.Flyout`, a `MenuFlyout` |
| `GroupBox` | in Avalonia 12, or a `HeaderedContentControl` |
| `GridSplitter.PreviewColor` | `PreviewContent`, a template |
| `DragDrop.SetAllowDrop(element, true)`, `element.AddHandler(DragDrop.DropEvent, h)`, `DragDrop.DoDragDrop(e, data, effects)` | the same (`Avalonia.Input`); `DataObject`, `DataFormats` and `DragEventArgs` too |
| `ListBox.CanDragItems` and the rows a list places itself (`ItemsDropped`) | handlers of your own on the list: Avalonia's lists drag nothing by themselves |
| `e.GetPosition(element)` returns a `Pixel` | a `Point` |
| pages `.axml`, items `AtlasPlotXml`, `xmlns="https://github.com/juliosfernandes/AtlasPlot"` | `.axaml`, items `AvaloniaXaml`, `xmlns="https://github.com/avaloniaui"`; `x:`, `{Binding}`, `x:Name`, `x:Class` and the code-behind are the same |
| `AxmlLoader.Populate(this, xml)`, `AxmlLoader.Load(xml, codeBehind)` | `AvaloniaXamlLoader.Load(this)`, `AvaloniaRuntimeXamlLoader.Load(xml)` |
| a page's code-behind properties are not seen by the other pages of the same project | they are (the XAML compiler sees the project) |

A file that uses both needs an alias for a name that both have: `using AButton = AtlasPlot.Controls.Button;`.

These have no counterpart there: `Knob`, `Gauge`, `RangeSlider`, `SegmentedControl`, `RadioGroup`, `ChipGroup`, `Ribbon`, `HoverPanel`,
`FloatingWindow`, `Dialog`, `StatusBar`, toasts, and what belongs to a plot (`ViewCube`, `NavigationPad`, `ColorRangeBar`, `ColormapPicker`,
`LegendView`, `OverviewNavigator`, `ShapeToolbar`, `FigureInspector`). Neither do `TableLayout`, anchors and docking in the figure: use the panels where the layout
should move.
