# Changelog

What changes for those who use the library, newest first. Versions follow [Semantic Versioning](https://semver.org): until 1.0
a minor version may change the API, and says so here.

## 0.1.0-preview.2 (2026-12-30)

The code of 0.1.0-preview.1, published by `release.yml`: each package is built from the commit of its tag, records that
commit, and is tested in new programs before it is pushed. The packages of 0.1.0-preview.1 were packed by hand. All six
are published: `AtlasPlot`, `AtlasPlot.WinForms`, `AtlasPlot.OpenGL`, `AtlasPlot.Native`, `AtlasPlot.Avalonia` and
`AtlasPlot.Blazor`.

## 0.1.0-preview.1 (2026-12-30)

The first version to be published. Compared with the code of earlier commits:

### Added

- Formatted text: `TextBlock.Inlines` with Avalonia's `Run`, `Bold`, `Italic`, `Underline`, `Span` and `LineBreak`
  (`AtlasPlot.Controls.Documents`), each with its color, background, size, font, weight, style and decorations;
  `TextBlock.TextWrapping` and `LineHeight`, trimming and alignment with sizes mixed on one baseline; words right to left,
  accents and emoji. `Hyperlink`, a link in the text (Tab, Enter, a click; `TextBlock.LinkClicked`). `Run.Bind`. A reader
  hears the whole text and each link; SVG and PDF keep it as text. A `TextBlock` with only `Text` is drawn as before. The
  designer edits the pieces (bold, italic, underlined, a color, a link) with the text as it will look beside them; a link
  to no address is in Problems. A `LinkLabel` whose `LinkArea` is a part of its text is imported as a `TextBlock` with a
  `Hyperlink`; a `RichTextBox` is reported as having no equivalent.
  Formatted text may change on one thread while another draws it (Avalonia's render thread); a span that would hold
  itself is refused.
  The new `AtlasPlot.Controls.FontStyle` has the name of `ScottPlot.FontStyle`: a file with both namespaces names it whole.
- `ComboBox` with several choices: `SelectionMode` Multiple (one, as before, by default) gives its list a check box per
  option that leaves it open, `ShowsSelectAll` an item that checks them all; the box shows the texts chosen, or how many.
  `SelectedValues` holds the objects chosen (the texts without an `ItemsSource`), in a collection of yours that it follows
  both ways, on any thread (a value whose option is gone stays there, chosen again when it comes back); `SelectedItems` their
  texts. `MenuItem.StaysOpenOnClick`, as in Avalonia.
- Commands lent to their controls: a `Button` or a `MenuItem` shows the text and the icon of its `FigureCommand`, each
  where it has none of its own, and the `Shortcut` of a command of a button or a menu bar runs it anywhere in the figure, as a ribbon's
  did. `FigureCommand` can be made with no arguments. While a field is typed in, it keeps its keys (Ctrl+C, the arrows…),
  other keys with Ctrl or Alt and F1 to F12 run the commands once what was typed is written (`TextEditSession.Shortcut` for
  the system's text box). In the designer, a view has a list of commands (in the outline), each
  with its text, icon, shortcut and method (`Execute += this.OnSave`); buttons, menu items, context menus and ribbon
  buttons choose one in their row Command. A shortcut two commands share, or a command deleted while in use, is in Problems.
- `HyperlinkButton`, as in Avalonia (`NavigateUri`, `IsVisited`): underlined text in the theme's new `Link` color; a click,
  Enter, Space or a screen reader opens an http, https or mailto address with the launcher of the control that shows the
  figure (Avalonia's, a new tab in Blazor, the system's program elsewhere), any other only raises `Click`. `Button` has
  Avalonia's `OnClick`. In the designer its address is edited as an address; a `LinkLabel` of Windows Forms imports as one.
- Errors of a value, as Avalonia's `DataValidationErrors` (`GetErrors`, `GetHasErrors`, `SetError`, `SetErrors`,
  `ClearErrors`): a text that does not convert and a setter that throws (the text stays, the source keeps its value and the
  message says so), the data annotations of the property or its class's `INotifyDataErrorInfo` (from any thread),
  `TextBox.Pattern`, `PatternMessage`, `IsRequired` and `AllowedCharacters`. A field shows them with a border in the theme's
  new `Error` color and the message below it, or as a tip with an icon (`ErrorDisplay`); a cell, with a border, an icon and a
  tip. A panel has `HasErrors` and `Validate()`, which checks tabs not chosen, collapsed expanders and every row of
  its lists, and leaves out what is hidden or disabled.
- Typed columns: a number, a date or an option can be emptied where the property takes null (Delete, the list's (none)).
- Columns of a type in `ListBox`, `TreeView` and `DataGrid`: `DataGridTextColumn` and `DataGridCheckBoxColumn` (as in
  Avalonia, with `IsThreeState` and `bool?`), `DataGridComboBoxColumn` (as in WPF: `ItemsSource`, `DisplayMemberBinding`, an
  enum's values by itself), `DataGridNumericColumn` (`Minimum`, `Maximum`, `Increment`, `DecimalPlaces`, `Unit`, edited as a
  `NumericUpDown`) and `DataGridDateColumn` (the calendar of a `CalendarDatePicker`, `ShowTime`). A check box changes with one
  click or Space; each type sorts, is found and aligns by its value; Ctrl+C copies the selected rows as text; a value refused
  goes back to the object's; the screen reader says each cell's kind and value.
- A list or a choice made of an `ItemsSource` follows its collection on the thread that shows the figure (that of the
  control hosting it), wherever the figure was built; a picture or a video drawn on another thread never takes it.
- `ItemsSource`, as in Avalonia, on `ListBox`, `TreeView`, `DataGrid`, `ComboBox`, `SegmentedControl` and `RadioGroup`: a row
  (or option) per object of any collection, each column showing its `DataGridColumn.Binding` (else `DisplayMemberBinding` or
  `ToString()`). A live collection changes only its rows and an object that says a property changed is read again, the
  selection, scrolling, order and open branches staying; `SelectedValue` is the object, both ways. A tree reads the children
  at `ChildrenPath` as a node opens, stops at a cycle, sorts each branch by the values and keeps the parents of what a filter
  finds; an edited cell is written to the object; the texts of a row are read when it is drawn (a hundred thousand rows open
  at once). A change on another thread is shown on the thread of the figure. In the designer, with a data type, its
  collections are offered for `ItemsSource`, their objects' properties for each column and their collections for
  `ChildrenPath` (in a tree of several classes, the properties of every level), Items show sets `DisplayMemberBinding`;
  the page shows sample rows of the types of the properties, never written, and Problems tells of a path the objects do not
  have. Enums sort by their value.
- The designer from the keyboard: Enter in **Find a control** selects the control named so, Enter in the inspector's search
  box edits the property named so (the palette's **Find a property** goes there), the task **Edit formatted text…** opens
  the editor of pieces, **Add command** is a task of the root panel too, and Escape cancels a dialog of the designer even
  when one of its fields has the keyboard. An editor closed with OK and nothing changed makes no edit. Through the pipe of
  a code editor (`--vscode`), the state says which dialog is open and the tab Problems is sent with the line of each
  control: the extension for VS Code (0.2.0) shows it in VS Code's Problems.
- The designer offers `AxesPolar` in the group Plots of its toolbox, with its icon, a rose drawn on the page while it has
  no data (never written in the file), and the tasks Title and Legend.
- `ContextMenu` on every element, as in Avalonia: a right click, the menu key or Shift+F10 (then beside the element that has
  the keyboard) opens it. A control with none passes the click to the first panel around it that has one; an axes with none
  keeps its own menu, a text field what it had. Its items take the element's `DataContext`: `MenuItem.Bind`,
  `MenuItem.DataContext`, and a `Command` bound to any `ICommand`, run with `CommandParameter`; a submenu's items take their
  item's. `Key.Apps` is the menu key. A tab, the header of a list with a column menu and an embedded figure keep their own
  right click, and a right drag opens nothing. A text field with a menu shows it while the system's box edits it too (in
  Windows Forms, Win32, Avalonia and the browser), instead of the box's own. A chosen item runs with its command, its
  parameter and its data context, which the menu lets go of only afterwards; `ContextMenu.PlacementTarget` tells which
  control opened a menu that several share. A right click on a list, a tree or a grid chooses the row under the mouse
  first (a row already in the selection keeps it), and from the keyboard the menu opens by the current row.
  In the designer, the task Add context menu gives a control one, shown in the outline inside it and open below it on the page
  while it or one of its items is selected; copy, paste, delete and undo take it along, and a view made of controls takes
  their menus (a copy of one that a control left behind also has). A ContextMenuStrip of Windows Forms
  becomes a `ContextMenu`.
- `Scatter2D` shows a third and a fourth variable: `SizeValues` as the size of the markers, by area or by diameter
  (`SizeScale`, `SizeRange`; `Add.SizeLegend` draws the scale), and `ColorValues` as their color (`Colormap`,
  `ColormapRange`, `Add.ColorBar`). `PointSizes` and `PointColors` set them one by one. The point under the mouse shows its values
  (`ShowHighlightLabel`, `HighlightLabelFormatter`), and is found by the edge of its marker.
- `Contour2D` (`axes.Plot.Add.Contour2D(xs, ys, zs)`): contour lines on 2D axes, thick ones with `MinorPerMajor` thin ones
  between them, or at the values you choose (`Levels`, `LevelStep`, `MajorLevels`), the value written along the thick lines or
  those of `LabelLevels`, and the curve under the mouse highlighted with its value.
- A password field: `TextBox.PasswordChar` hides the text behind that character and `RevealPassword` shows it, for an eye
  button, as in Avalonia. A password is never copied nor cut (keys and menus, in the figure and in the native boxes of Windows
  Forms, Win32, Avalonia and the browser, nor dragged out of them; the program may make a field a password while it is
  edited), a screen reader is told it is protected but not its text
  (`AutomationPeer.IsPassword`), and Ctrl with the arrows jumps to its ends. In the designer a Text written on a password field
  is a problem (the password would be in the code); a TextBox with `PasswordChar` or `UseSystemPasswordChar` is imported as
  one, its Text left out.
- `WrapPanel`: children one after another, on to a new line where the room ends, as Avalonia's: `Orientation`, `ItemWidth`,
  `ItemHeight`, `ItemSpacing`, `LineSpacing`. Its height is that of the lines it makes in the width it gets; when that width
  changes, the figure lays itself out once more (the other panels are measured as before). It wraps in the room its parent
  offers, so one that is not stretched grows back when the window does, and a `WrapPanel` in a `WrapPanel` wraps in its line. In the designer a drop between two
  of its controls, or at the end of a line where it wraps, shows where it goes, controls are reordered by dragging, and it is
  in Change to and Put in (a StackPanel's `Spacing` becomes its `ItemSpacing`); a FlowLayoutPanel that wraps becomes a
  `WrapPanel`, one that does not a `StackPanel`.
- `Image`: a picture in a panel, as Avalonia's: `Source` takes any `IconSource` (left as it is, so other controls can show it
  too), `Stretch` (`None`, `Fill`, `Uniform`, `UniformToFill`) and `StretchDirection` (`UpOnly`, `DownOnly`, `Both`) say how
  it fills its room. With no size it is the size of its picture; given only a width or a height, the other keeps the
  picture's proportions (with `Fill` too), and a `MaxWidth` or `MaxHeight` that holds one side scales both. A missing or broken picture takes no room. The designer has it in its toolbox, with the icon picker
  for `Source` (a picture dropped on it or double clicked in the project is its `Source`) and an outline with its name while
  it has none; a PictureBox of Windows Forms becomes an `Image`, its `SizeMode` a `Stretch`.
- `TabControl` with `TabItem`: pages one over the other, chosen by tabs along any edge (`TabStripPlacement`), as boxes joined
  to the page or underlined (`UnderlinesTab`). Tabs that do not fit scroll.
  For documents, as an editor of code (`TabStyle.Documents`): a tab with `CanClose` closes by its cross, the middle button or
  its menu (`TabClosing` can keep it, `TabClosed`, `CloseTab`), `IsModified` puts a dot on it, `CanReorderTabs` moves it by a
  drag (`TabMoved`), and `ToolTip`, `Description` and `TabMenuOpening` say more about it. At the height of one tab it is the
  strip alone. The designer's tabs of the views are this control. `ElementCollection.Move` puts a child at another place.
- The texts the library writes itself (menus, tips, titles of dialogs, what a screen reader says) are translated: they follow
  `CultureInfo.CurrentUICulture`, or `Localization.Culture`. Portuguese is included, `Localization.Add` brings other languages, and
  `Localization.Get` gives the library's word for a menu of your own.
- The columns of `ListBox`, `TreeView` and `DataGrid` sort by a click on the header (ascending, descending, off, with an
  arrow; numbers as numbers; a tree by level; `Items` keeps its order), move by dragging a header (`DisplayIndex`), hide
  and show from the menu of the columns (the button at the header's right end, or a right click), and fit their content
  by a double click on the line between two headers (`SortBy`, `Sorting`, `ColumnReordered`, `FitColumn`, `ResetColumns`).
- Lists and trees sort by several columns (Shift+click on a header, `SortColumns`), filter their rows (`FilterText`,
  `Filter`; a tree opens the path to a match) and save and restore the layout of their columns (`SaveColumnLayout`,
  `RestoreColumnLayout`, `ColumnLayoutChanged`). The header of the last column stops before the button of the menu.
- `AtlasPlot.Designer.exe`: lays out a view of controls with the mouse and writes its `.Designer.cs` file ([Designer](docs/designer.md)).
  Icons of the Visual Studio Image Library, from its zip, are copied to the project when chosen.
  It shows the tree of the project, draws the page in an AppDomain of its own that loads the build of the project and the
  libraries it refers to (their controls are in the toolbox), draws a view used in another from its own designer file, and
  draws the page again when one of those files changes.
- The designer resizes with handles (in a grid, the cell and spans), selects several controls, copies, cuts, pastes and
  duplicates through the clipboard, edits the items of lists and the rows and columns of grids in a list, lays out
  ribbons and menus (tabs, groups, buttons, items), and places the controls of a canvas. Its own window and dialogs are
  views it opens.
- The designer can run inside another program: it opens views through its window (`IDesignerWindow.OpenView`), makes the
  files of a new view without opening it (`DesignSession.CreateView`), decides its shortcuts in
  `DesignerView.HandleShortcut`, and tells of each edit (`Edited`), of a handler made or gone to (`HandlerReady`) and of a
  file it is about to change (`BeforeWrite`, which can stop the edit). Undo restores the code-behind of a rename, a failed
  edit leaves nothing behind, and undoing back to the file saved marks it saved. Several designers share the settings.
- In the designer a part of a ribbon tab selected shows that tab at once; in an Auto row or column of a grid a handle sizes
  the control (the row follows) instead of spanning; the lines between rows and columns of a grid drag to size them.
- The designer shows an arrow of tasks beside the control selected (add tabs, groups, buttons of each size, items,
  controls, rows and columns; size to content; delete), the same menu with the clipboard on a right click, and a **+**
  after the tabs of a ribbon that adds one.
- The designer changes a panel's type (Grid, StackPanel, DockPanel, Canvas, Border, ScrollViewer, GroupBox; the root
  too), puts controls in a new panel and takes a panel out keeping its controls; shows a ruler over the columns and
  beside the rows of a grid to make each Auto, a share or fixed, insert and remove them (the controls move with their
  row); aligns a control from its tasks; moves the controls of a canvas with the arrows; opens the menu of a control
  from the outline; and F2 goes to its name.
- The designer's inspector searches the properties, shows only those set, and puts one back to its default; New view
  starts from a template (an empty grid or stack, a window with a ribbon, a dialog, a form).
- The designer reads and writes the code-behind in its own encoding (a mark; else UTF-8; else the ANSI code page),
  keeping its mark or its absence, so accents survive a handler or a rename in a Windows-1252 file; a failed edit gives
  back the code-behind and the project byte for byte; an undo that cannot write the code-behind changes nothing and can
  be done again; an icon imported in an edit that is refused or fails leaves no file.
- The designer's window has AtlasPlot's title bar, in its colors, dark or light with it.
- The designer in VS Code: the extension **AtlasPlot Designer** (a `.vsix`) opens a view's `.Designer.cs` in a tab, each with
  its own `AtlasPlot.Designer.exe --vscode`. Undo, redo, save, revert and hot exit are VS Code's; the keys, the clipboard of
  Windows, dead keys and AltGr work as in the designer's window; its dialogs and the window of F5 open in front, and the
  keyboard comes back to the tab when they close. Its colors follow VS Code's theme (`atlasplot.designerTheme`: auto, light
  or dark); the view being edited keeps its own theme. `DesignerView.WindowDark` gives the designer its colors from its window.
- The inspector of the designer is a table as Visual Studio's grid of properties: groups in bands that fold, two
  columns with lines and a line that moves, values edited in their cells, in bold when set, Categorized and Alphabetical,
  a double click flipping a choice, Reset and Copy on a right click.
- A `Dialog` with no title and no message has no band for them, and with no button (its `Buttons` cleared) no row
  of buttons.
- The designer tries a view in a window (F5: from the build with its code-behind when it is newer, else from the
  designer file), has a palette of commands (Ctrl+Shift+P) and breadcrumbs under the tabs. Lists and trees hide the
  headers of their columns with `HeadersVisibility`.
- The tabs of the views open in the designer look and work as an editor of code's: flat, the one shown marked by a line of
  the accent, a dot when changed, a cross on hover, middle click to close, dragged to reorder, a menu (Close others...).
- The designer edits the columns of a list, a tree or a grid (**Edit columns…**: header, widths, alignment, read-only,
  resizable, visible, order), sets a column's width by dragging the line of its header on the page, with snapping, and
  adds a title bar to a view (**Add title bar**).
- The designer edits the rows of a list of columns with a value per column, offers the events of a control in its tasks,
  has templates of a window and a dialog with a title bar, and draws the page in both themes side by side (**Both**).
- In the designer the text of a control (Text, Header, a text Content) is typed on the page: F2, or a double click on
  one with no event (a text, a tab, a group); a control chosen in the toolbox is placed by a click on the page (Ctrl:
  several; Esc: none); a control moved in a canvas or sized snaps to the edges and middles of the others, with guides
  (Alt: no snapping).
- The designer lines up several controls (left, center, right, top, middle, bottom), gives them one width or height,
  and spaces those of a canvas evenly; its inspector has a color picker, four boxes for a margin, the fonts of the
  system, an A-Z order and a line of help; a mode shows and sets the order of Tab by clicks; the status bar tells what is
  under the mouse and where a drag would go; controls can be locked (a line of the header of the designer file).
- The designer makes a view of a form or user control of Windows Forms (New view > From Windows Forms): its controls,
  docking, anchors, tables, split containers, menus and tool bars become AtlasPlot's, its handlers get methods in the
  new code-behind, and a list shows what has no equivalent.
- In the designer axes show sample data on the page (never written) and take a title, labels, log scales and a legend from
  their tasks; controls become a view of their own (Make a view); a tab Problems lists what may be wrong; views open in
  tabs; the page is previewed at other sizes; a view says the type of its data and its controls bind to its properties;
  groups of controls are saved in the toolbox; the outline finds controls (Ctrl+F); Undo and Redo list what each step
  did; Tab, Shift+Tab and Enter move the selection.
- `Canvas`, as in Avalonia: `Canvas.SetLeft`, `SetTop`, `SetRight`, `SetBottom`; a child held by both edges of a direction,
  with no size, stretches.
- `Ribbon.PartRect`, `Ribbon.PartAt`, `Ribbon.ShowsEmptyGroups`, `Menu.ItemRect`, and `RibbonTab()` and `RibbonGroup()` with
  no arguments, for designers.
- `AtlasPlot.Design`: attributes that tell the designer how to show a control (`ToolboxGroup`, `ToolboxIcon`,
  `DesignerCaption`, `DesignerEditor`); it also reads `Browsable`, `Category`, `Description`, `DisplayName`, `DefaultValue`,
  `DesignerSerializationVisibility` and `ToolboxItem` of `System.ComponentModel`.
- `FigureInspector` as the property grid of one object: `IsTreeVisible`, a settable `SelectedObject`, `EditorRequested` and
  `ValueChanged`.
- `TextArea.ScrollToLine`.
- Logarithmic axes in 2D: `Axes2D.XScale`, `YScale` and `SetScale`, as `Scale` in 3D.
- `Figure.RenderFailed`: a plottable or an element that throws while it is drawn is left out, and the rest is drawn.
- Screen readers: every control and axes tells what it is, its name and its value, in Windows Forms, the native window, Avalonia
  and the browser. `AutomationProperties` and `AutomationPeer`.
- `axes.Plot.Add.Scatter2D` and `Add.Button2D`: AtlasPlot's 2D plottables are added as ScottPlot's.
- `AtlasPalette`, the colors new series take, which follow the theme: a gray almost black (almost white on a dark theme), petrol
  and raspberry first. `plot.Add.Palette = new ScottPlot.Palettes.Category10()` brings the former ones back.
- Contours, isosurfaces, slices, bars and vector fields in 3D; date axes in 3D.

### Changed

- The key tip of a ribbon button of medium size with no icon stands before its text instead of over its first letters,
  and that of a large button no longer touches the title of the group.
- A theme colors the text, ticks and frame of a colorbar on 2D axes too: on a dark theme they stayed black.
- A `TextBox` changed by the program while a box of the system edits it (the next row of a list put in it) shows the change:
  `TextEditSession.FieldChanged`, which the controls of Windows Forms, Avalonia, Blazor and the native window handle.
- The designer offers the controls made for a plot (`ViewCube`, `LegendView`, `NavigationPad`, `AxesToolbar`): dropped on a
  plot they go with it (`new ViewCube(this.axes3D1)`, made after it), and the row **Axes** of the inspector chooses another.
  The CI builds a view of many controls with the mouse and the keys alone on every push (`--usability … tour`).
- `ColorRangeBar()` with no arguments: Viridis from 0 to 1, so the designer's toolbox has it.
- In a `Dialog`, Enter in a `TextBox` presses the default button only when nothing handles its `Submitted`: a field that does
  something with Enter (a row typed in a list) keeps it.
- The designer: a `GroupBox`, an `Expander`, a `ScrollViewer` and a page of a `TabControl` take several controls, stacked
  (`Children.Add`; one alone is their `Content`, which fills them); in **Edit items…** and **Edit columns…** Enter adds the
  next one.
- Enter in a `TextBox` of a `Dialog` presses its default button (the first), after `Submitted`, as it does when no field has
  the keyboard; in Windows Forms, where a box of Windows takes the typing, Enter did nothing in a dialog.
- The designer: with a project open, Ctrl+N asks for the view's name and template in its own dialog; F2 and Shift+F2 work
  while a search box or a cell of the inspector has the keyboard; a drop near an edge of the control that fills a DockPanel
  docks into the DockPanel; a page of a `TabControl` is added with **Add tab** and shown by a click on its tab; the rows of
  a `TreeView` are edited as indented lines; the toolbox finds by group; a new view shows in the tree of the project.
- A program on a Portuguese Windows shows the menus of a figure in Portuguese. To keep them in English:
  `Localization.Culture = new CultureInfo("en")` before the first figure.
- A sorted column puts the blanks first, then the numbers by their value, then the texts: with both in a column the order
  depended on the one the rows were in. Numbers with their digits in groups (1,000) are numbers too.
- The caret of `TextBox` and `TextArea` goes over an emoji, a flag or a letter with a combining accent as one character, and
  Backspace takes all of it. Typing in a `TextArea` that wraps a very long line is fast.
- `NumericUpDown` can be typed in: a click on the number, or a digit while it has the keyboard, edits it (`BeginEdit`, `CommitEdit`,
  `CancelEdit`, `IsEditing`). Enter or a click elsewhere keeps it, Escape does not.
- `TextBox` undoes and redoes what was typed, with Ctrl+Z and Ctrl+Y (`Undo`, `Redo`, `CanUndo`, `CanRedo`).
- The cell editor of a `DataGrid` has the colors of the grid, and Escape in it keeps the old text (it kept the new one).
- The presets of `SliderStyle`, `ProgressStyle`, `ToggleStyle` and `RadioStyle` can be read on a dark theme: a color of theirs that
  was not given (the label, the value, the track) is the theme's. `SliderStyle.Minimal` is in the color of the text by default.
- The controls look as those of Microsoft Office (Fluent 2) by default, light and dark: `Light()` and `Dark()` of every style and
  `Theme` have its colors, corners and spacing. The switch is `ToggleStyle.Fluent`, the slider `SliderStyle.Fluent`, a tooltip
  is light, and text fields have a line along their bottom
  (`ControlStyle.FieldLineColor`). `ToggleStyle.Ios`, `SliderStyle.Modern`, `SegmentedStyle.Ios` and `RibbonStyle.Office` are still there.
- `NumericUpDown` has its arrows one over the other at the right, in place of − and + at the sides.
- Saving a figure with a size below 1 throws an `ArgumentOutOfRangeException`, and one too large for Skia an
  `ArgumentException`, which say so.
- Elements and children of panels may be added and removed on another thread while the figure is drawn.
- A control taken out of its figure stops listening to what it is bound to until it is back.
- `AxisScaleType` is in the namespace `AtlasPlot`.
- What only draws the library's figures is no longer public (the 3D renderers, text measuring, the classes behind `IconSource`).

### Deprecated

- `Axes2D.AddScatter2D(xs, ys)`: use `axes.Plot.Add.Scatter2D(xs, ys)`.

### Removed

- The Vulkan renderer, and user interfaces written in XML with the build tasks that compiled them.
