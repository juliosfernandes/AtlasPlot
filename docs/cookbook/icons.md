[Home](../README.md) · [Getting started](../getting-started.md) · **[Cookbook](README.md)** · [Figures](../figures.md) · [Axes](../axes.md) · [Layout](../layout.md) · [Plottables](../plottables.md) · [Interaction](../interaction.md) · [Controls](../controls.md) · [Colors & themes](../colors-and-themes.md) · [Rendering & export](../rendering.md) · [Architecture](../architecture.md)

# Icons

An IconSource is a picture for a button, a menu item, a toolbar or a shape: an SVG drawing (SVG text, a file, or a resource embedded in the assembly), an image, or code that draws. It is fitted into its place keeping its proportions, and takes the control's text color where the SVG says currentColor, so one icon follows every style and state.

Recipes on this page:

- [Icons on buttons](#icons-icons-on-buttons)
- [Icons from SVG text, on the data and as shapes](#icons-icons-from-svg-text)
- [Icons in a toolbar and in menus](#icons-icons-in-toolbar-and-menus)

Every recipe starts from `var figure = new Figure();` and runs the code below. The figures on this page are rendered from exactly this code.

<a id="icons-icons-on-buttons"></a>

## Icons on buttons

Button.Icon takes an IconSource; IconPlacement puts it left, right, above or below the text, and a button with no text shows only the icon. These icons are SVG files embedded in the assembly (IconSource.FromResource), drawn with currentColor, so each one takes its button's text color, grayed out when disabled. The last one is drawn by code (IconSource.FromDrawing).

<img src="../images/cookbook/icons-icons-on-buttons.png" alt="Icons on buttons">

<sub>[PNG](../images/cookbook/icons-icons-on-buttons.png) · source: [`Icons.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Icons.cs) → `IconsPage.IconsOnButtons`</sub>

```cs
Axes2D axes = figure.AddAxes2D();
axes.Plot.Add.Signal(SampleData.Sin(200, amplitude: 3));

figure.Add(new Button(Asset("icon-save.svg"), "Save"), new FigureRect(0.06, 0.06, 0.2, 0.09));
figure.Add(new Button(Asset("icon-folder.svg"), "Open") { Style = ControlStyle.Dark() }, new FigureRect(0.29, 0.06, 0.2, 0.09));
figure.Add(new Button(Asset("icon-trash.svg"), "Delete") { Style = ControlStyle.Outline(), IconPlacement = IconPlacement.Right },
    new FigureRect(0.52, 0.06, 0.2, 0.09));
figure.Add(new Button(Asset("icon-play.svg")) { Style = ControlStyle.Accent() }, new FigureRect(0.75, 0.06, 0.09, 0.09));
figure.Add(new Button(Asset("icon-gear.svg"), "Settings") { IconPlacement = IconPlacement.Top, IconSize = 22 },
    new FigureRect(0.06, 0.18, 0.2, 0.16));
figure.Add(new Button(Asset("icon-save.svg"), "Disabled") { IsEnabled = false }, new FigureRect(0.29, 0.18, 0.2, 0.09));

// an icon drawn by code: the canvas, the rectangle to fill and the color to use
IconSource target = IconSource.FromDrawing((canvas, r, color) =>
{
    using (var ring = new SKPaint { Color = new SKColor(color.R, color.G, color.B, color.A), IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = r.Width / 10 })
    {
        canvas.DrawCircle(r.MidX, r.MidY, r.Width * 0.42f, ring);
        canvas.DrawCircle(r.MidX, r.MidY, r.Width * 0.18f, ring);
    }
});
figure.Add(new Button(target, "Aim") { Style = ControlStyle.Accent(new Color(22, 163, 74)) }, new FigureRect(0.52, 0.18, 0.2, 0.09));

Simulate.Move(figure.Input, new Pixel(222, 50));   // over "Open"
```

<a id="icons-icons-from-svg-text"></a>

## Icons from SVG text, on the data and as shapes

IconSource.FromSvg reads SVG text (here written in the code); Button2D.Icon puts it on a button tied to the data. axes.Shapes.AddIcon adds an icon as a shape, as PowerPoint's Insert > Icons: it moves, turns and resizes like a picture, keeps its own colors (the sun and the cloud), or takes IconShape.Color where the SVG says currentColor (the red gear, turned).

<img src="../images/cookbook/icons-icons-from-svg-text.png" alt="Icons from SVG text, on the data and as shapes">

<sub>[PNG](../images/cookbook/icons-icons-from-svg-text.png) · source: [`Icons.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Icons.cs) → `IconsPage.IconsFromSvgText`</sub>

```cs
const string pin = "<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 24 24'>"
    + "<path d='M12 2a7 7 0 0 0-7 7c0 5 7 13 7 13s7-8 7-13a7 7 0 0 0-7-7z' fill='currentColor'/>"
    + "<circle cx='12' cy='9' r='2.6' fill='white'/></svg>";

Axes2D axes = figure.AddAxes2D();
axes.Plot.Axes.SetLimits(0, 10, 0, 6);
var peak = new Button2D(IconSource.FromSvg(pin), 2, 4.5, "Peak")
{
    Style = ControlStyle.Accent(new Color(220, 38, 38)),
    Alignment = ScottPlot.Alignment.LowerCenter,
};
axes.Plot.Add.Plottable(peak);

ShapeLayer shapes = axes.Shapes;
shapes.AddIcon(Asset("icon-weather.svg"), new Coordinates(5, 3), 3);
IconShape gear = shapes.AddIcon(Asset("icon-gear.svg"), new Coordinates(8.2, 3), 2);
gear.Color = new Color(220, 38, 38);
gear.Rotation = 20;
shapes.Select(gear);
```

<a id="icons-icons-in-toolbar-and-menus"></a>

## Icons in a toolbar and in menus

ShapeToolbar.SetIcon replaces the drawn picture of a tool or a command with an icon of yours (here the delete command shows the trash icon), and FigureMenuItem.SetIcon puts one before a menu item's text.

<img src="../images/cookbook/icons-icons-in-toolbar-and-menus.png" alt="Icons in a toolbar and in menus">

<sub>[PNG](../images/cookbook/icons-icons-in-toolbar-and-menus.png) · source: [`Icons.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Icons.cs) → `IconsPage.IconsInToolbarAndMenus`</sub>

```cs
Axes2D axes = figure.AddAxes2D();
axes.Plot.Axes.SetLimits(0, 10, 0, 6);
ShapeToolbar toolbar = ShapeToolbar.AddTo(axes);
toolbar.SetIcon(ShapeToolbarCommand.Delete, Asset("icon-trash.svg"));
toolbar.SetIcon(ShapeTool.Callout, IconSource.FromSvg(
    "<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 24 24' fill='none' stroke='currentColor' stroke-width='1.6' stroke-linejoin='round'>"
    + "<path d='M3 4h18v12H10l-5 4v-4H3z'/></svg>"));
axes.Shapes.AddRectangle(new Coordinates(6, 2), 2.4, 1.6);

UserInputProcessor input = figure.Input;
input.ContextMenuRequested += (sender, menu) =>
{
    menu.Items.Add(FigureMenuItem.Separator());
    menu.Items.Add(new FigureMenuItem("Open...", null).SetIcon(Asset("icon-folder.svg")));
    menu.Items.Add(new FigureMenuItem("Save", null) { Shortcut = "Ctrl+S" }.SetIcon(Asset("icon-save.svg")));
    menu.Items.Add(new FigureMenuItem("Settings", null).SetIcon(Asset("icon-gear.svg"), new Color(37, 99, 235)));
};
Simulate.Move(input, new Pixel(1, 1));   // lays the figure out
Simulate.RightClick(input, axes.GetPixel(4.5, 4.5));
PopupMenu popup = figure.Elements.OfType<PopupMenu>().First();
ScottPlot.PixelRect save = popup.ItemRect("Save");
Simulate.Move(input, new Pixel(save.HorizontalCenter, save.VerticalCenter));
```

---

← [Shapes](shapes.md) · [Cookbook index](README.md) · [Ribbon](ribbon.md) →
