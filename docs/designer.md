[Home](README.md) · [Getting started](getting-started.md) · [Cookbook](cookbook/README.md) · [Figures](figures.md) · [Axes](axes.md) · [Layout](layout.md) · [Plottables](plottables.md) · [Interaction](interaction.md) · [Controls](controls.md) · **Designer** · [Colors & themes](colors-and-themes.md) · [Rendering & export](rendering.md) · [Architecture](architecture.md)

# Designer

`AtlasPlot.Designer.exe` lays out a view made of AtlasPlot's [controls](controls.md) with the mouse, and writes its
code. A view is a `UserControl` in two files, as a form of Windows Forms:

| File | Whose | What |
|---|---|---|
| `MainView.Designer.cs` | the designer's | a `partial class` with a field for each control and `InitializeComponent()`, which makes them, sets their properties, puts them in their panels and adds the handlers |
| `MainView.cs` | yours | the other half of the class: its constructor calls `InitializeComponent()`, and your code and handlers |

The designer rewrites the first file when it saves. Statements in it that the designer does not understand (a binding,
a call, a property whose value is code of your project) are kept as written, so a change made by hand is not lost.
It only adds to the second file: a handler of an event, when you ask for one, and the file itself if it is missing.

## Opening a view

- **File > New view** makes `MainView.cs` and `MainView.Designer.cs` in the folder chosen, in the namespace of that
  folder in the project, and adds both to an old-style `.csproj` (the designer file under the other, as Visual Studio
  shows a form).
- **File > Open** opens a designer file, or the code-behind of one.
- From Visual Studio: **Tools > External Tools**, *Command* the path of `AtlasPlot.Designer.exe`, *Arguments*
  `"$(ItemPath)"`. Run it on `MainView.cs` in the Solution Explorer.

The designer reads the file again when it changes on disk and it has no changes of its own, so it can stay open beside
Visual Studio.

## The window

| Part | What it does |
|---|---|
| Toolbox | the panels, controls and axes of AtlasPlot, and the controls of your project once it is built. Drag one to the page or to the outline, or double click it to add it to the selected panel |
| Page | the view live, at its design size (above it) and a zoom. A click selects, a drag moves a control to another place or panel, a double click adds the handler of the main event (Click, ValueChanged...) |
| Outline | the tree of the view; drag to reorder or move into another panel |
| Properties | the name of the field, the values its panel keeps (Grid row and column, DockPanel side), and the inspector of the control. A property whose value is code the designer would not write (`AppStyles.Primary`) is edited as code |
| Events | a handler for each event: type a name, or + for `button1_Click` |

Shortcuts: Ctrl+N, Ctrl+O, Ctrl+S, Ctrl+Z, Ctrl+Y, Delete, Alt+Up and Alt+Down (order among the siblings), Esc (the
panel above), F5 (load the build again).

## Icons

The inspector's button for an `Icon` opens the images of the project:

- files embedded as resources: `IconSource.FromResource(typeof(MainView).Assembly, "MyApp.Icons.open.svg")`;
- image files of the project not embedded yet: the designer embeds them (Build Action = Embedded Resource) and writes
  the same;
- images of `Properties\Resources.resx`: `MyApp.Properties.Resources.open.ToIconSource()` (with `AtlasPlot.WinForms`).

An image file dropped from Windows Explorer on a control sets its icon; a file from outside the project is copied to
its `Icons` folder first. Icons are shown before the project is built: the designer reads them from the files of the
project.

## The controls of your project

The designer loads the last build of the project (from its bytes: the build is never locked) and loads it again after
each build. Your controls then appear in the toolbox, and the properties set with your own code (styles, icons of a
class of yours) are shown as they will be. Before the first build, a control of the project is shown as a gray frame.

## Icons of the toolbox

**Tools > Folder of toolbox icons** chooses a folder where the toolbox finds an icon by the name of each control
(`Button.svg`, `StackPanel_16x.png`; SVG first). The Visual Studio Image Library, which Microsoft distributes for
applications to look like Visual Studio, is such a folder once extracted from its zip; it is not shipped with the
designer. Without a folder, the toolbox draws its own simple glyphs.
