[Home](../README.md) · [Getting started](../getting-started.md) · **[Cookbook](README.md)** · [Figures](../figures.md) · [Axes](../axes.md) · [Layout](../layout.md) · [Plottables](../plottables.md) · [Interaction](../interaction.md) · [Controls](../controls.md) · [Designer](../designer.md) · [Designer code](../writing-designer-code.md) · [Colors & themes](../colors-and-themes.md) · [Rendering & export](../rendering.md) · [Architecture](../architecture.md)

# Drag and drop

Drag and drop as in Avalonia: DragDrop.DoDragDrop starts a drag from a pointer event and ends with what the drop did; an element takes drops with DragDrop.SetAllowDrop and hears DragEnter, DragOver, DragLeave and Drop through AddHandler, which bubble up through the containers holding it. A ListBox or TreeView with CanDragItems lets the mouse drag its rows, and one that allows drops places the rows dropped: a line shows where, Ctrl copies, a closed node opens when the pointer rests on it. In a control with the system's drag and drop (WinForms, Avalonia, the native window, a browser for drops), the data also comes from other programs and goes to them; elsewhere, a ghost by the pointer shows the drag, and Esc cancels it.

Recipes on this page:

- [Reorder a list](#drag-and-drop-reorder-list)
- [From a list to a tree](#drag-and-drop-list-to-tree)
- [A drag of your own, a drop on a plot](#drag-and-drop-own-drag)

Every recipe starts from `var figure = new Figure();` and runs the code below. The figures on this page are rendered from exactly this code.

<a id="drag-and-drop-reorder-list"></a>

## Reorder a list

CanDragItems lets the mouse drag the rows; DragDrop.SetAllowDrop on the same list takes them back, where the line shows: the rows are moved, and ItemsDropped says where they went. A finger still scrolls the list. Here \"Thursday\" is dragged above \"Tuesday\".

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/drag-and-drop-reorder-list.png" alt="Reorder a list">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/drag-and-drop-reorder-list.png) · source: [`DragAndDrop.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/DragAndDrop.cs) → `DragAndDrop.ReorderList`</sub>

```cs
var list = new ListBox { CanDragItems = true };
foreach (string day in new[] { "Monday", "Tuesday", "Wednesday", "Thursday", "Friday" }) list.Add(day);
DragDrop.SetAllowDrop(list, true);
var said = new TextBlock("Drag a day to reorder the week");
list.ItemsDropped += (s, e) => said.Text = e.Items[0].Text + " is now day " + (e.Location.Index + 1);
figure.Add(list, new FigureRect(0.1, 0.1, 0.45, 0.6));
figure.Add(said, new FigureRect(0.1, 0.75, 0.8, 0.08));

Simulate.Move(figure.Input, new Pixel(1, 1));   // lays the figure out
ScottPlot.PixelRect from = list.ItemRect(list.Items[3]), to = list.ItemRect(list.Items[1]);
figure.Input.Process(new LeftMouseDown(from.Center));
figure.Input.Process(new MouseMove(new Pixel(from.Center.X, from.Center.Y - 20)));
figure.Input.Process(new MouseMove(new Pixel(to.Center.X + 20, to.Top + 4)));   // still held: the ghost and the line show
```

<a id="drag-and-drop-list-to-tree"></a>

## From a list to a tree

Rows dragged from a list to a tree: dropped on the middle of a node, they go inside it; on its upper or lower part, before or after it. A node cannot go inside itself. Rows moved to another list or tree leave theirs; with Ctrl held they are copied (ViewItem.Clone). Here \"Report.pdf\" is dragged into the folder \"Documents\".

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/drag-and-drop-list-to-tree.png" alt="From a list to a tree">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/drag-and-drop-list-to-tree.png) · source: [`DragAndDrop.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/DragAndDrop.cs) → `DragAndDrop.ListToTree`</sub>

```cs
var files = new ListBox { CanDragItems = true };
foreach (string name in new[] { "Report.pdf", "Holidays.jpg", "Budget.xlsx", "Notes.txt" }) files.Add(name);
var tree = new TreeView { CanDragItems = true };
ViewItem documents = tree.Add("Documents");
documents.Add("Letter.docx");
ViewItem pictures = tree.Add("Pictures");
pictures.Add("Cat.png");
tree.Add("Music");
DragDrop.SetAllowDrop(tree, true);
DragDrop.SetAllowDrop(files, true);
figure.Add(files, new FigureRect(0.05, 0.1, 0.4, 0.6));
figure.Add(tree, new FigureRect(0.55, 0.1, 0.4, 0.6));

Simulate.Move(figure.Input, new Pixel(1, 1));
ScottPlot.PixelRect from = files.ItemRect(files.Items[0]), to = tree.ItemRect(documents);
figure.Input.Process(new LeftMouseDown(from.Center));
figure.Input.Process(new MouseMove(new Pixel(from.Center.X + 30, from.Center.Y)));
figure.Input.Process(new MouseMove(to.Center));
```

<a id="drag-and-drop-own-drag"></a>

## A drag of your own, a drop on a plot

Any element can start a drag: in its PointerPressed or PointerMoved, DragDrop.DoDragDrop(e, data, effects) with a DataObject holding the data in formats (DataFormats.Text, or a name of your own). Any element can take drops: here the axes, whose DragOver says Copy when the data holds a color and whose Drop paints the line with it. The task DoDragDrop returns ends with what the drop did. Here the green chip has been dropped on the plot.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/drag-and-drop-own-drag.png" alt="A drag of your own, a drop on a plot">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/drag-and-drop-own-drag.png) · source: [`DragAndDrop.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/DragAndDrop.cs) → `DragAndDrop.OwnDrag`</sub>

```cs
Axes2D axes = figure.AddAxes2D();
var line = axes.Plot.Add.Signal(SampleData.Sin(100, amplitude: 3));
line.LineWidth = 3;
const string ColorFormat = "color";

DragDrop.SetAllowDrop(axes, true);
axes.AddHandler(DragDrop.DragOverEvent, (s, e) =>
    e.DragEffects = e.Data.Contains(ColorFormat) ? DragDropEffects.Copy : DragDropEffects.None);
axes.AddHandler(DragDrop.DropEvent, (s, e) => line.Color = (Color)e.Data.Get(ColorFormat));

Color[] colors = { new Color(220, 38, 38), new Color(22, 163, 74), new Color(37, 99, 235) };
string[] names = { "Red", "Green", "Blue" };
for (int k = 0; k < colors.Length; k++)
{
    Color color = colors[k];
    string name = names[k];
    var chip = new Button(names[k]) { Style = ControlStyle.Accent(color) };
    chip.Click += (s, e) => line.Color = color;   // without dragging it
    chip.PointerMoved += async (s, e) =>
    {
        if (!e.GetCurrentPoint(chip).Properties.IsLeftButtonPressed) return;
        var data = new DataObject();
        data.Set(ColorFormat, color);
        data.Set(DataFormats.Text, name);
        if (await DragDrop.DoDragDrop(e, data, DragDropEffects.Copy) == DragDropEffects.Copy) chip.ToolTip = name + " was used";
    };
    figure.Add(chip, new FigureRect(0.06 + 0.16 * k, 0.06, 0.14, 0.08));
}

Simulate.Move(figure.Input, new Pixel(1, 1));
Button green = figure.Elements.OfType<Button>().ElementAt(1);
ScottPlot.PixelRect plot = axes.LastRect;
Simulate.Drag(figure.Input, green.LastRect.Center, new Pixel(plot.Left + plot.Width * 0.6f, plot.Top + plot.Height * 0.55f));
```

---

← [Selection, dragging and hit tests](selection.md) · [Cookbook index](README.md) · [Shapes](shapes.md) →
