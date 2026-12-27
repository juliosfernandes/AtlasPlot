[Home](README.md) · [Getting started](getting-started.md) · [Cookbook](cookbook/README.md) · [Figures](figures.md) · [Axes](axes.md) · [Layout](layout.md) · [Plottables](plottables.md) · [Interaction](interaction.md) · [Controls](controls.md) · [Designer](designer.md) · **Designer code** · [Colors & themes](colors-and-themes.md) · [Rendering & export](rendering.md) · [Architecture](architecture.md)

# Writing code the designer can open

The rules for code written by hand or by an AI agent, so that [AtlasPlot.Designer](designer.md) opens a view, shows it
and edits it. Follow them when you create or change a view; the designer then keeps working on it, and what it rewrites
stays what you wrote.

## Two files per view

| File | Contents |
|---|---|
| `Views/SettingsView.cs` | `public partial class SettingsView : UserControl`, whose constructor calls `InitializeComponent();`. All logic: handlers, fields of your own, what runs after `InitializeComponent()` |
| `Views/SettingsView.Designer.cs` | `partial class SettingsView` (no base class, no modifiers needed), the fields of the controls and `private void InitializeComponent()`: nothing else |

In an old-style `.csproj`, list both, the designer file with `<DependentUpon>SettingsView.cs</DependentUpon>`.

## The designer file, statement by statement

Write it as the designer does (the [example](../src/examples/AtlasPlot.Examples.Designer/Views/SettingsView.Designer.cs)
was written by it):

1. The usings at the top (`using AtlasPlot;`, `using AtlasPlot.Controls;`, `using AtlasPlot.Icons;` for icons), then a
   `namespace X.Y { ... }` block (not a file-scoped namespace).
2. One field per control, one per line, no value: `private Button saveButton;`.
3. In `InitializeComponent()`, first every control made, with no arguments: `this.saveButton = new Button();`.
4. Then, for each control, its statements:

| What | Write |
|---|---|
| a property | `this.saveButton.Content = "Save";` |
| a child of a `Grid`, `StackPanel` or `DockPanel` | `this.buttons.Children.Add(this.saveButton);` in the order the children have |
| the child of a `Border` | `this.frame.Child = this.grid;` |
| the pages of a `TabControl`, and what is on one | `this.tabs.Children.Add(this.page1);`, `this.page1.Content = this.list;` |
| the content of a `ScrollViewer`, `GroupBox` or `Expander` | `this.scroll.Content = this.list;` |
| the place in a grid or dock panel | `Grid.SetRow(this.saveButton, 1);` `Grid.SetColumnSpan(this.buttons, 2);` `DockPanel.SetDock(this.toolbar, Dock.Top);` |
| a handler | `this.saveButton.Click += this.saveButton_Click;` (the method is in the other file) |

5. Last, the view itself: its own properties and handlers (`this.Padding = new Thickness(16f);`,
   `this.SizeChanged += this.OnSizeChanged;`), then its root, once: `this.Content = this.root;`.

The figure is not in the view: it belongs to the window that shows the view (a `FigureControl`, a `ControlHost`), so its
padding and theme are set there. The view's own padding, background and border are those of the `UserControl`.

Every control must be in the tree (a child of a panel, or the root); one that is only a value of a property of another
(a menu) is kept, shown in the outline beside the tree.

## Values the inspector edits

A property whose value is one of these is shown with its editor; any other code is kept and edited as code.

| Type | Write |
|---|---|
| `string` | `"Run name"`, `@"C:\data"` |
| numbers | `12`, `8f` (float), `1000d` or `2.5` (double), `10m` (decimal) |
| `bool` | `true`, `false` |
| enums | `Orientation.Horizontal`, `HorizontalAlignment.Right` |
| colors | `new Color("#2563EB")` with `using Color = ScottPlot.Color;`, else `new ScottPlot.Color("#2563EB")`; `#RRGGBBAA` for transparency |
| margins, padding | `new Thickness(16f)`, `new Thickness(8f, 4f)`, `new Thickness(1f, 2f, 3f, 4f)` |
| rows and columns of a grid | `new RowDefinitions("Auto,*,120")`, `new ColumnDefinitions("Auto,*")` |
| a row or column size | `GridLength.Auto`, `GridLength.Star`, `new GridLength(2d, GridUnitType.Star)` |
| icons | `IconSource.FromResource(typeof(SettingsView).Assembly, "MyApp.Icons.save.svg")` (the file embedded as a resource: its full name is the root namespace, the folders and the file joined by dots); `IconSource.FromSvgFile(@"Icons\save.svg")` (a path of the program at run time) |

Code of your project is fine as a value (`AppStyles.Primary`, `AppIcons.Save`): the preview shows it once the project is
built.

## What the designer keeps but does not edit

Any other statement about a control is kept as written, in its place among the properties, and the preview runs it when
it can: `this.methodBox.Items.AddRange(new[] { "A", "B" });` before `this.methodBox.SelectedIndex = 0;` stays in that
order. Bindings (`this.nameBox.Bind(...)`) and calls are kept the same way. Statements about no control stay at the end
of `InitializeComponent()`.

## Do not write in the designer file

- Comments in `InitializeComponent()`: the designer writes its own (`// saveButton`) and drops the others.
- `if`, loops, `try`, local variables, lambdas and anonymous methods: put them in the code-behind, after
  `InitializeComponent();`. A block in braces in `InitializeComponent()` is read as one statement with the next one.
- `#region`, methods, properties or fields with values: the designer keeps them, but they belong to the code-behind.
- Generic types, and controls made with arguments when a property would do (`new Button { Content = "Save" }` is read,
  and written back as properties).
- `this.Content = ...` more than once, or a control in two panels.

## Controls of your own

A control the designer shows and offers in its toolbox is a public class deriving from `FigureElement` (usually
`UserControl` or `Control`) with a public constructor that takes no arguments (or only optional ones). It is shown once
the project is built; until then it is a gray frame, and its statements are kept.

## Checking

Open the view in the designer, save it without changes, and compare: a file the designer understands comes back the same
(only its comments and the spaces in it may change). The designer's self-test does the same for a file written by hand
(`AtlasPlot.Designer.exe --selftest report.txt`).
