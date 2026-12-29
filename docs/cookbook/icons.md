[Home](../README.md) · [Getting started](../getting-started.md) · **[Cookbook](README.md)** · [Figures](../figures.md) · [Axes](../axes.md) · [Layout](../layout.md) · [Plottables](../plottables.md) · [Interaction](../interaction.md) · [Controls](../controls.md) · [Designer](../designer.md) · [Designer code](../writing-designer-code.md) · [Colors & themes](../colors-and-themes.md) · [Rendering & export](../rendering.md) · [Architecture](../architecture.md)

# Icons

An IconSource is a picture for a button, a menu item, a toolbar or a shape: an SVG drawing (SVG text, a file, or a resource embedded in the assembly), an image, or code that draws. It is fitted into its place keeping its proportions, and takes the control's text color where the SVG says currentColor, so one icon follows every style and state.

Recipes on this page:

- [Icons on buttons](#icons-icons-on-buttons)
- [Icons of disabled controls](#icons-disabled-icons)
- [Icons from SVG text, on the data and as shapes](#icons-icons-from-svg-text)
- [SVG icons with a style sheet](#icons-svg-style-sheets)
- [An SVG icon in other colors (WithColor, WithStyle)](#icons-recolor-svg-icons)
- [A badge on an icon (WithOverlay)](#icons-icon-badges)
- [SVG icons with gradients, symbols and clip paths](#icons-svg-gradients)
- [SVG drawings with text, markers, patterns, masks and filters](#icons-svg-drawings)
- [PNG icons at their own size (Stretch)](#icons-icon-stretch)
- [Pictures (Image)](#icons-pictures)
- [Icons in a toolbar and in menus](#icons-icons-in-toolbar-and-menus)

Every recipe starts from `var figure = new Figure();` and runs the code below. The figures on this page are rendered from exactly this code.

<a id="icons-icons-on-buttons"></a>

## Icons on buttons

Button.Icon takes an IconSource; IconPlacement puts it left, right, above or below the text, and a button with no text shows only the icon. These icons are SVG files embedded in the assembly (IconSource.FromResource), drawn with currentColor, so each one takes its button's text color, grayed out when disabled. The last one is drawn by code (IconSource.FromDrawing).

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/icons-icons-on-buttons.png" alt="Icons on buttons">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/icons-icons-on-buttons.png) · source: [`Icons.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Icons.cs) → `IconsPage.IconsOnButtons`</sub>

```cs
Axes2D axes = figure.AddAxes2D();
var line = axes.Plot.Add.Signal(SampleData.Sin(200, amplitude: 3));

Button save = figure.Add(new Button(Asset("icon-save.svg"), "Save"), new FigureRect(0.06, 0.06, 0.2, 0.09));
save.Click += (sender, e) => SampleData.Save(figure);
Button hide = figure.Add(new Button(Asset("icon-trash.svg"), "Hide") { Style = ControlStyle.Dark() }, new FigureRect(0.29, 0.06, 0.2, 0.09));
hide.Click += (sender, e) => line.IsVisible = false;
Button show = figure.Add(new Button(Asset("icon-folder.svg"), "Show") { Style = ControlStyle.Outline(), IconPlacement = IconPlacement.Right },
    new FigureRect(0.52, 0.06, 0.2, 0.09));
show.Click += (sender, e) => line.IsVisible = true;
int shift = 0;
Button next = figure.Add(new Button(Asset("icon-play.svg")) { Style = ControlStyle.Accent(), ToolTip = "Move the wave" }, new FigureRect(0.75, 0.06, 0.09, 0.09));
next.Click += (sender, e) => line.Data.XOffset = shift = (shift + 10) % 100;
Button grid = figure.Add(new Button(Asset("icon-gear.svg"), "Grid") { IconPlacement = IconPlacement.Top, IconSize = 22 },
    new FigureRect(0.06, 0.18, 0.2, 0.16));
grid.Click += (sender, e) => axes.Plot.Grid.IsVisible = !axes.Plot.Grid.IsVisible;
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
Button center = figure.Add(new Button(target, "Center") { Style = ControlStyle.Accent(new Color(22, 163, 74)) }, new FigureRect(0.52, 0.18, 0.2, 0.09));
center.Click += (sender, e) => axes.AutoScale();

Simulate.Move(figure.Input, new Pixel(222, 50));   // over "Hide"
```

<a id="icons-disabled-icons"></a>

## Icons of disabled controls

Set IsEnabled to false and the icon turns gray with the text, as in Windows Forms: there is no second picture to supply. The icon's own colors (fills, gradients, the pixels of a PNG) become soft grays around the style's DisabledTextColor, so they suit light and dark styles, and currentColor takes that color. It works the same on buttons, menus, lists, toolbars and the ribbon, and the icon stays a vector drawing in an exported SVG. Above, enabled; below, disabled (a click on one enables the one below it); the last column is a PNG image. IconSource.Draw has an overload with an enabled argument for controls of your own.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/icons-disabled-icons.png" alt="Icons of disabled controls">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/icons-disabled-icons.png) · source: [`Icons.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Icons.cs) → `IconsPage.DisabledIcons`</sub>

```cs
IconSource weather = Asset("icon-weather.svg");
IconSource chart = IconSource.FromSvg("<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 24 24'>"
    + "<defs><linearGradient id='g' x1='0' y1='0' x2='0' y2='1'><stop offset='0' stop-color='#60a5fa'/><stop offset='1' stop-color='#1e3a8a'/></linearGradient></defs>"
    + "<rect x='4' y='11' width='4' height='9' fill='#f97316'/><rect x='10' y='5' width='4' height='15' fill='url(#g)'/>"
    + "<rect x='16' y='8' width='4' height='12' fill='#16a34a'/><path d='M2 21h20' stroke='currentColor' stroke-width='1.6'/></svg>");

// a PNG, as one loaded from a file or a resource
IconSource png;
using (SKSurface surface = SKSurface.Create(new SKImageInfo(64, 64)))
{
    weather.Draw(surface.Canvas, SKRect.Create(0, 0, 64, 64), new Color(0, 0, 0));
    using (SKImage image = surface.Snapshot())
    using (SKData data = image.Encode(SKEncodedImageFormat.Png, 100))
        png = IconSource.FromStream(data.AsStream(), "weather.png");
}

var buttons = new Button[2, 4];
for (int row = 0; row < 2; row++)
{
    bool enabled = row == 0;
    double y = 0.12 + 0.4 * row;
    buttons[row, 0] = figure.Add(new Button(weather, "Weather") { IconPlacement = IconPlacement.Top, IconSize = 56, IsEnabled = enabled }, new FigureRect(0.04, y, 0.21, 0.3));
    buttons[row, 1] = figure.Add(new Button(chart, "Chart") { IconPlacement = IconPlacement.Top, IconSize = 56, IsEnabled = enabled }, new FigureRect(0.28, y, 0.21, 0.3));
    buttons[row, 2] = figure.Add(new Button(chart, "Dark") { IconPlacement = IconPlacement.Top, IconSize = 56, IsEnabled = enabled, Style = ControlStyle.Dark() }, new FigureRect(0.52, y, 0.21, 0.3));
    buttons[row, 3] = figure.Add(new Button(png, "PNG") { IconPlacement = IconPlacement.Top, IconSize = 56, IsEnabled = enabled }, new FigureRect(0.76, y, 0.21, 0.3));
}
for (int column = 0; column < 4; column++)
{
    Button below = buttons[1, column];
    buttons[0, column].Click += (sender, e) => below.IsEnabled = !below.IsEnabled;   // a click enables the one below, or disables it again
    below.Click += (sender, e) => below.IsEnabled = false;
}
```

<a id="icons-icons-from-svg-text"></a>

## Icons from SVG text, on the data and as shapes

IconSource.FromSvg reads SVG text (here written in the code); Button2D.Icon puts it on a button tied to the data. axes.Shapes.AddIcon adds an icon as a shape, as PowerPoint's Insert > Icons: it moves, turns and resizes like a picture, keeps its own colors (the sun and the cloud), or takes IconShape.Color where the SVG says currentColor (the red gear, turned).

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/icons-icons-from-svg-text.png" alt="Icons from SVG text, on the data and as shapes">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/icons-icons-from-svg-text.png) · source: [`Icons.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Icons.cs) → `IconsPage.IconsFromSvgText`</sub>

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
peak.Clicked += (sender, e) => axes.Plot.Axes.SetLimits(0, 4, 3, 6);   // zooms to it
axes.Plot.Add.Plottable(peak);

ShapeLayer shapes = axes.Shapes;
shapes.AddIcon(Asset("icon-weather.svg"), new Coordinates(5, 3), 3);
IconShape gear = shapes.AddIcon(Asset("icon-gear.svg"), new Coordinates(8.2, 3), 2);
gear.Color = new Color(220, 38, 38);
gear.Rotation = 20;
shapes.Select(gear);
```

<a id="icons-svg-style-sheets"></a>

## SVG icons with a style sheet

Icons exported by Illustrator, Figma or Inkscape put their colors in a <style> sheet and give the shapes classes (class=\"cls-1\"). IconSource.FromSvg reads those sheets: rules for tags, .classes and #ids, compound selectors (path.a.b), descendant and child selectors (g .a, g > .a), comma lists, !important and @media blocks (as on a screen in light colors). A rule wins over a fill attribute by its specificity and loses to a style attribute, as in a browser; display: none and visibility: hidden hide a shape. Here a badge drawn only with classes, on three buttons.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/icons-svg-style-sheets.png" alt="SVG icons with a style sheet">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/icons-svg-style-sheets.png) · source: [`Icons.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Icons.cs) → `IconsPage.SvgStyleSheets`</sub>

```cs
const string badge = "<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 24 24'>"
    + "<defs><style>/* as a design tool writes it */ .cls-1 { fill: #2563eb } .cls-2, .cls-3 { fill: none; stroke: #fff; stroke-width: 2.2; stroke-linecap: round; stroke-linejoin: round }"
    + " g > .cls-3 { stroke: #fde047 } #hidden { display: none }</style></defs>"
    + "<circle class='cls-1' cx='12' cy='12' r='10'/>"
    + "<path class='cls-2' d='M7 12.5l3.2 3.2L17 9'/>"
    + "<g><path class='cls-3' d='M6 6.5l1.5-1.5M18 6.5l-1.5-1.5'/></g>"
    + "<rect id='hidden' x='0' y='0' width='24' height='24' fill='red'/></svg>";
IconSource icon = IconSource.FromSvg(badge);

Axes2D axes = figure.AddAxes2D();
axes.Plot.Add.Signal(SampleData.Sin(200, amplitude: 3));
Button approve = figure.Add(new Button(icon, "Approve"), new FigureRect(0.06, 0.06, 0.22, 0.09));
approve.Click += (sender, e) => axes.Plot.Title("Approved");
Button grid = figure.Add(new Button(icon) { Style = ControlStyle.Dark(), ToolTip = "Grid" }, new FigureRect(0.31, 0.06, 0.09, 0.09));
grid.Click += (sender, e) => axes.Plot.Grid.IsVisible = !axes.Plot.Grid.IsVisible;
Button fit = figure.Add(new Button(icon, "Fit") { IconPlacement = IconPlacement.Top, IconSize = 32 }, new FigureRect(0.43, 0.06, 0.18, 0.2));
fit.Click += (sender, e) => axes.AutoScale();
```

<a id="icons-recolor-svg-icons"></a>

## An SVG icon in other colors (WithColor, WithStyle)

SvgIcon.WithColor gives a copy of an icon with one of its colors replaced, however the SVG spells it, in fills, strokes, gradients and style sheets; WithStyle gives a copy with CSS rules of yours added, to restyle, recolor or hide parts by tag, .class or #id. The icon itself does not change, and SvgIcon.Svg of the copy is its SVG text, ready to be saved. Pick a color: the first button's icon takes it.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/icons-recolor-svg-icons.png" alt="An SVG icon in other colors (WithColor, WithStyle)">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/icons-recolor-svg-icons.png) · source: [`Icons.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Icons.cs) → `IconsPage.RecolorSvgIcons`</sub>

```cs
const string folder = "<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 24 24'>"
    + "<path d='M2 6a2 2 0 0 1 2-2h5l2 2h9a2 2 0 0 1 2 2v3H2z' fill='#d97706'/>"
    + "<path d='M2 9h20v9a2 2 0 0 1-2 2H4a2 2 0 0 1-2-2z' fill='#fbbf24'/>"
    + "<path class='mark' d='M8 14.5l2.7 2.7 5-5' fill='none' stroke='white' stroke-width='1.8' stroke-linecap='round' stroke-linejoin='round'/></svg>";
SvgIcon icon = IconSource.FromSvg(folder);
Color back = Color.FromHex("#d97706"), front = Color.FromHex("#fbbf24");

int count = 0;
Func<IconSource, string, Button> add = (source, text) =>
{
    var place = new FigureRect(0.05 + 0.31 * (count % 3), 0.05 + 0.31 * (count / 3), 0.28, 0.28);
    count++;
    return figure.Add(new Button(source, text) { IconPlacement = IconPlacement.Top, IconSize = 56 }, place);
};
Button picked = add(icon, "Picked");
add(icon, "Original");
add(icon.WithColor(back, Color.FromHex("#1d4ed8")).WithColor(front, Color.FromHex("#60a5fa")), "WithColor");
add(icon.WithStyle(".mark { stroke: #dc2626; stroke-width: 3 }"), "WithStyle");
add(icon.WithStyle(".mark { display: none }"), "Hidden mark");

var picker = figure.Add(new ColorPicker("Color", Color.FromHex("#16a34a")), new FigureRect(0.05, 0.7, 0.45, 0.1));
Action apply = () => picked.Icon = icon.WithColor(front, picker.Color).WithColor(back, picker.Color.Darken(0.25));
picker.ColorChanged += (sender, e) => apply();
apply();
foreach (Button button in figure.Elements.OfType<Button>())
    button.Click += (sender, e) => figure.Title = ((Button)sender).Content + ": " + ((SvgIcon)((Button)sender).Icon).Svg.Length + " characters of SVG";
```

<a id="icons-icon-badges"></a>

## A badge on an icon (WithOverlay)

IconSource.WithOverlay draws an icon over another, as a badge: a plus for New, a warning, a check. Any icons go together (SVG, images, code), at the corner or side and the size you say, and the result is an icon as any other: for buttons, ribbons, menus and shapes, turning gray when disabled. The combo box and the slider change the badge of the first button, and a click on Not saved or Ready changes its own.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/icons-icon-badges.png" alt="A badge on an icon (WithOverlay)">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/icons-icon-badges.png) · source: [`Icons.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Icons.cs) → `IconsPage.IconBadges`</sub>

```cs
IconSource folder = Asset("icon-folder.svg"), save = Asset("icon-save.svg"), gear = Asset("icon-gear.svg");
Func<string, string, IconSource> badge = (color, mark) => IconSource.FromSvg("<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 24 24'>"
    + "<circle cx='12' cy='12' r='11' fill='" + color + "' stroke='white' stroke-width='2'/>"
    + "<path d='" + mark + "' fill='none' stroke='white' stroke-width='3' stroke-linecap='round' stroke-linejoin='round'/></svg>");
IconSource plus = badge("#16a34a", "M12 7v10M7 12h10"), warning = badge("#dc2626", "M12 6.5v6M12 17v.1"), check = badge("#2563eb", "M7.5 12.5l3 3 6-6.5");

var first = figure.Add(new Button(folder.WithOverlay(plus), "New") { IconPlacement = IconPlacement.Top, IconSize = 52 }, new FigureRect(0.05, 0.05, 0.28, 0.28));
var unsaved = figure.Add(new Button(save.WithOverlay(warning), "Not saved") { IconPlacement = IconPlacement.Top, IconSize = 52 }, new FigureRect(0.36, 0.05, 0.28, 0.28));
figure.Add(new Button(save.WithOverlay(warning), "Disabled") { IconPlacement = IconPlacement.Top, IconSize = 52, IsEnabled = false }, new FigureRect(0.67, 0.05, 0.28, 0.28));
var ready = figure.Add(new Button(gear.WithOverlay(check, ScottPlot.Alignment.UpperRight, 0.45f), "Ready") { IconPlacement = IconPlacement.Top, IconSize = 52, Style = ControlStyle.Dark() }, new FigureRect(0.05, 0.36, 0.28, 0.28));

var corners = new[] { ScottPlot.Alignment.LowerRight, ScottPlot.Alignment.UpperRight, ScottPlot.Alignment.UpperLeft, ScottPlot.Alignment.LowerLeft };
var corner = figure.Add(new ComboBox(corners.Select(c => c.ToString()).ToArray()) { SelectedIndex = 0 }, new FigureRect(0.05, 0.7, 0.35, 0.1));
var size = figure.Add(new Slider("Size", 0.2, 1, 0.5), new FigureRect(0.45, 0.7, 0.5, 0.1));
Action apply = () => first.Icon = folder.WithOverlay(plus, corners[Math.Max(0, corner.SelectedIndex)], (float)size.Value);
corner.SelectionChanged += (sender, e) => apply();
size.ValueChanged += (sender, e) => apply();
int added = 0;
first.Click += (sender, e) => first.Content = "New (" + ++added + ")";
unsaved.Click += (sender, e) => { unsaved.Icon = save.WithOverlay(check); unsaved.Content = "Saved"; };
bool isReady = true;
ready.Click += (sender, e) =>
{
    isReady = !isReady;
    ready.Icon = isReady ? gear.WithOverlay(check, ScottPlot.Alignment.UpperRight, 0.45f) : gear;
    ready.Content = isReady ? "Ready" : "Not ready";
};
```

<a id="icons-svg-gradients"></a>

## SVG icons with gradients, symbols and clip paths

The icons of designers and of icon sets use more than plain colors. IconSource.FromSvg draws linear and radial gradients (fill=\"url(#id)\", in the shape's box or in user space, with gradientTransform, spreadMethod, stop-opacity, and stops taken from another gradient through href), a color after url(...) for when the reference is missing, use of shapes and of symbols (fitted into the use's width and height), clip-path, stroke-dasharray, embedded images (data: URLs), nested svg elements, and every CSS color: #rgb, #rrggbbaa, rgb() and hsl() with percentages, and the names. Here one such icon, on buttons and large.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/icons-svg-gradients.png" alt="SVG icons with gradients, symbols and clip paths">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/icons-svg-gradients.png) · source: [`Icons.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Icons.cs) → `IconsPage.SvgGradients`</sub>

```cs
const string badge = "<svg xmlns='http://www.w3.org/2000/svg' xmlns:xlink='http://www.w3.org/1999/xlink' viewBox='0 0 64 64'>"
    + "<defs>"
    + "<linearGradient id='sky' x1='0' y1='0' x2='0' y2='1'><stop offset='0' stop-color='#60a5fa'/><stop offset='1' stop-color='#1e3a8a'/></linearGradient>"
    + "<radialGradient id='glow' cx='0.3' cy='0.25' r='0.6'><stop offset='0' stop-color='white' stop-opacity='0.75'/><stop offset='1' stop-color='white' stop-opacity='0'/></radialGradient>"
    + "<linearGradient id='sun' xlink:href='#sunStops' x1='0' y1='0' x2='1' y2='1'/>"
    + "<linearGradient id='sunStops'><stop offset='0' stop-color='hsl(48, 96%, 60%)'/><stop offset='1' stop-color='#f97316'/></linearGradient>"
    + "<symbol id='star' viewBox='0 0 10 10'><path d='M5 0l1.5 3.4 3.5.3-2.7 2.3.9 3.5L5 7.6 1.8 9.5l.9-3.5L0 3.7l3.5-.3z' fill='#fef9c3'/></symbol>"
    + "<clipPath id='inside'><rect x='4' y='4' width='56' height='56' rx='14'/></clipPath>"
    + "</defs>"
    + "<rect x='4' y='4' width='56' height='56' rx='14' fill='url(#sky)'/>"
    + "<g clip-path='url(#inside)'>"
    + "<circle cx='44' cy='44' r='16' fill='url(#sun)'/>"
    + "<path d='M0 54 Q16 40 32 50 T64 46 V64 H0z' fill='#14532d' fill-opacity='0.85'/>"
    + "</g>"
    + "<use href='#star' x='12' y='12' width='9' height='9'/><use href='#star' x='26' y='9' width='6' height='6'/><use href='#star' x='18' y='26' width='5' height='5'/>"
    + "<rect x='4' y='4' width='56' height='56' rx='14' fill='url(#glow)'/>"
    + "<rect x='6.5' y='6.5' width='51' height='51' rx='11.5' fill='none' stroke='rgba(255, 255, 255, 50%)' stroke-width='1.5' stroke-dasharray='4 3'/>"
    + "</svg>";
IconSource icon = IconSource.FromSvg(badge);

Axes2D axes = figure.AddAxes2D();
axes.Plot.Add.Signal(SampleData.Sin(200, amplitude: 3));
Button night = figure.Add(new Button(icon, "Night mode"), new FigureRect(0.06, 0.06, 0.26, 0.1));
bool dark = false;
night.Click += (sender, e) => { dark = !dark; figure.Theme = dark ? Theme.Dark() : Theme.Light(); };
Button grid = figure.Add(new Button(icon) { Style = ControlStyle.Dark(), ToolTip = "Grid" }, new FigureRect(0.35, 0.06, 0.1, 0.1));
grid.Click += (sender, e) => axes.Plot.Grid.IsVisible = !axes.Plot.Grid.IsVisible;
Button large = figure.Add(new Button(icon, "Large") { IconPlacement = IconPlacement.Top, IconSize = 96 }, new FigureRect(0.48, 0.06, 0.3, 0.42));
large.Click += (sender, e) => { large.IconSize = large.IconSize == 96 ? 48 : 96; large.Content = large.IconSize == 96 ? "Large" : "Small"; };
```

<a id="icons-svg-drawings"></a>

## SVG drawings with text, markers, patterns, masks and filters

Beyond icons, IconSource.FromSvg draws what diagrams and illustrations use: text and tspan (font family, size, weight, style, text-anchor, x, y, dx, dy), markers at the vertices of lines and paths (arrow heads turned with orient=\"auto\"), pattern fills, masks (luminance and mask-type: alpha), the opacity of a group as one layer, and filters: feGaussianBlur, feOffset, feDropShadow, feFlood, feMerge, feComposite, feBlend and feColorMatrix. Here a small diagram drawn from one SVG text.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/icons-svg-drawings.png" alt="SVG drawings with text, markers, patterns, masks and filters">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/icons-svg-drawings.png) · source: [`Icons.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Icons.cs) → `IconsPage.SvgDrawings`</sub>

```cs
const string diagram = "<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 320 200'>"
    + "<defs>"
    + "<marker id='arrow' viewBox='0 0 10 10' refX='9' refY='5' markerWidth='7' markerHeight='7' orient='auto'><path d='M0 0L10 5L0 10z' fill='#475569'/></marker>"
    + "<pattern id='hatch' patternUnits='userSpaceOnUse' width='8' height='8' patternTransform='rotate(45)'><rect width='3' height='8' fill='#93c5fd'/></pattern>"
    + "<filter id='shadow'><feDropShadow dx='0' dy='3' stdDeviation='3' flood-color='#0f172a' flood-opacity='0.35'/></filter>"
    + "<linearGradient id='fade' x1='0' y1='0' x2='1' y2='0'><stop offset='0' stop-color='white'/><stop offset='1' stop-color='black'/></linearGradient>"
    + "<mask id='fadeOut'><rect x='200' y='120' width='110' height='60' fill='url(#fade)'/></mask>"
    + "</defs>"
    + "<rect x='0' y='0' width='320' height='200' rx='12' fill='#f8fafc'/>"
    + "<g filter='url(#shadow)'>"
    + "<rect x='20' y='30' width='110' height='56' rx='10' fill='#2563eb'/>"
    + "<rect x='190' y='30' width='110' height='56' rx='10' fill='url(#hatch)' stroke='#2563eb' stroke-width='2'/>"
    + "</g>"
    + "<text x='75' y='64' font-family='sans-serif' font-size='16' font-weight='bold' fill='white' text-anchor='middle'>Input</text>"
    + "<text x='245' y='64' font-family='sans-serif' font-size='16' fill='#1e3a8a' text-anchor='middle'>Model <tspan font-style='italic' fill='#dc2626'>f(x)</tspan></text>"
    + "<path d='M130 58 H186' fill='none' stroke='#475569' stroke-width='2' marker-end='url(#arrow)'/>"
    + "<path d='M245 86 C245 120 120 110 90 146' fill='none' stroke='#475569' stroke-width='2' stroke-dasharray='5 4' marker-end='url(#arrow)'/>"
    + "<rect x='20' y='146' width='110' height='36' rx='8' fill='#16a34a' opacity='0.85'/>"
    + "<text x='75' y='169' font-family='sans-serif' font-size='14' fill='white' text-anchor='middle'>Output</text>"
    + "<rect x='200' y='120' width='110' height='60' rx='8' fill='#f59e0b' mask='url(#fadeOut)'/>"
    + "<text x='206' y='156' font-family='sans-serif' font-size='13' fill='#78350f'>fading out</text>"
    + "</svg>";
IconSource picture = IconSource.FromSvg(diagram);
Button drawing = figure.Add(new Button(picture) { IconSize = 240, Style = ControlStyle.Outline(), ToolTip = "Larger or smaller" }, new FigureRect(0.1, 0.1, 0.8, 0.8));
drawing.Click += (sender, e) => drawing.IconSize = drawing.IconSize == 240 ? 340 : 240;
```

<a id="icons-icon-stretch"></a>

## PNG icons at their own size (Stretch)

IconSource.Stretch says how an icon fills the room a control gives it, as Avalonia's Stretch: Uniform (the default) scales it to fit, keeping its proportions; None draws an image at its own size, as Avalonia: its pixels in the figure's units, so a pixel of the PNG on a pixel of the screen at 100 %, sharp, centered and cut at the room; Fill stretches it; UniformToFill covers the room and is cut. Here a 16 × 16 pixel image on buttons of 40 units: scaled (blurred), at its own size, stretched and covering. Set IconSize to the image's size for the control to make room for exactly that.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/icons-icon-stretch.png" alt="PNG icons at their own size (Stretch)">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/icons-icon-stretch.png) · source: [`Icons.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Icons.cs) → `IconsPage.IconStretch`</sub>

```cs
// a 16 × 16 pixel picture: a little house
string[] rows =
{
    "................", ".......##.......", "......####......", ".....######.....", "....########....", "...##########...",
    "..############..", ".##############.", "...##########...", "...##..####..#..", "...##..####..#..", "...#######.....#",
    "...##########...", "...###oo######..", "...###oo######..", "...###oo######..",
};
var bitmap = new SKBitmap(16, 16);
for (int y = 0; y < 16; y++)
    for (int x = 0; x < 16; x++)
        bitmap.SetPixel(x, y, rows[y][x] == '#' ? new SKColor(37, 99, 235) : rows[y][x] == 'o' ? new SKColor(234, 88, 12) : SKColors.Transparent);
SKImage house = SKImage.FromBitmap(bitmap);

var panel = figure.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 }, new FigureRect(0.06, 0.08, 0.9, 0.2));
foreach (Stretch stretch in new[] { Stretch.Uniform, Stretch.None, Stretch.Fill, Stretch.UniformToFill })
{
    IconSource icon = IconSource.FromImage(house);
    icon.Stretch = stretch;
    Button button = panel.Add(new Button(icon, stretch.ToString()) { IconSize = 40, IconPlacement = IconPlacement.Top });
    button.Click += (sender, e) => button.IconSize = button.IconSize == 40 ? 16 : 40;   // the image's own size, and back
}
Axes2D axes = figure.AddAxes2D();
axes.Plot.Add.Signal(SampleData.Sin(100));
```

<a id="icons-pictures"></a>

## Pictures (Image)

Image shows a picture in a panel, as Avalonia's Image: Source takes any IconSource (an SVG, a PNG, a resource, a drawing) and is not changed, so the same icon can be on a button too. Stretch says how it fills its room: Uniform (the default) as large as fits, Fill stretched, UniformToFill covering and cut, None at its own size; StretchDirection lets it only grow (UpOnly) or only shrink (DownOnly). With neither Width nor Height it is the size of its picture; with only one, the other follows the picture's proportions (the last one has only a Width of 120). Each room is outlined.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/icons-pictures.png" alt="Pictures (Image)">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/icons-pictures.png) · source: [`Icons.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Icons.cs) → `IconsPage.Pictures`</sub>

```cs
IconSource weather = Asset("icon-weather.svg");
var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*,*"), RowDefinitions = new RowDefinitions("Auto,120,Auto,120"), ColumnSpacing = 16, RowSpacing = 6, Margin = new Thickness(16) };
figure.Content = grid;
var rooms = new[]
{
    new Image(weather), new Image(weather) { Stretch = Stretch.Fill }, new Image(weather) { Stretch = Stretch.UniformToFill }, new Image(weather) { Stretch = Stretch.None },
    new Image(weather) { StretchDirection = StretchDirection.DownOnly }, new Image(weather) { StretchDirection = StretchDirection.UpOnly, Width = 40 },
    new Image(weather) { Stretch = Stretch.UniformToFill, StretchDirection = StretchDirection.DownOnly }, new Image(weather) { Width = 120, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
};
string[] names = { "Uniform", "Fill", "UniformToFill", "None", "DownOnly", "UpOnly, Width 40", "UniformToFill, Down", "only Width = 120" };
for (int i = 0; i < rooms.Length; i++)
{
    int row = i / 4 * 2, column = i % 4;
    var label = new TextBlock(names[i]);
    Grid.SetRow(label, row);
    Grid.SetColumn(label, column);
    var room = new Border { BorderBrush = new Color(148, 163, 184), BorderThickness = 1, Child = rooms[i] };
    Grid.SetRow(room, row + 1);
    Grid.SetColumn(room, column);
    grid.Children.Add(label);
    grid.Children.Add(room);
}
```

<a id="icons-icons-in-toolbar-and-menus"></a>

## Icons in a toolbar and in menus

ShapeToolbar.SetIcon replaces the drawn picture of a tool or a command with an icon of yours (here the delete command shows the trash icon), and MenuItem.SetIcon puts one before a menu item's text.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/icons-icons-in-toolbar-and-menus.png" alt="Icons in a toolbar and in menus">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/icons-icons-in-toolbar-and-menus.png) · source: [`Icons.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Icons.cs) → `IconsPage.IconsInToolbarAndMenus`</sub>

```cs
Axes2D axes = figure.AddAxes2D();
axes.Plot.Axes.SetLimits(0, 10, 0, 6);
ShapeToolbar toolbar = ShapeToolbar.AddTo(axes);
toolbar.SetIcon(ShapeToolbarCommand.Delete, Asset("icon-trash.svg"));
toolbar.SetIcon(ShapeTool.Callout, IconSource.FromSvg(
    "<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 24 24' fill='none' stroke='currentColor' stroke-width='1.6' stroke-linejoin='round'>"
    + "<path d='M3 4h18v12H10l-5 4v-4H3z'/></svg>"));
axes.Shapes.AddRectangle(new Coordinates(6, 2), 2.4, 1.6);

string saved = axes.Shapes.ToJson();   // what Save keeps and Open brings back
UserInputProcessor input = figure.Input;
input.ContextMenuRequested += (sender, menu) =>
{
    menu.Items.Add(MenuItem.Separator());
    menu.Items.Add(new MenuItem("Open", () => axes.Shapes.LoadJson(saved)).SetIcon(Asset("icon-folder.svg")));
    menu.Items.Add(new MenuItem("Save", () => saved = axes.Shapes.ToJson()).SetIcon(Asset("icon-save.svg")));
    menu.Items.Add(new MenuItem("Grid", () => axes.Plot.Grid.IsVisible = !axes.Plot.Grid.IsVisible).SetIcon(Asset("icon-gear.svg"), new Color(37, 99, 235)));
};
Simulate.Move(input, new Pixel(1, 1));   // lays the figure out
Simulate.RightClick(input, axes.GetPixel(4.5, 4.5));
ContextMenu popup = figure.Elements.OfType<ContextMenu>().First();
ScottPlot.PixelRect save = popup.ItemRect("Save");
Simulate.Move(input, new Pixel(save.HorizontalCenter, save.VerticalCenter));
```

---

← [Controls for a plot](plot-controls.md) · [Cookbook index](README.md) · [Themes and controls of your own](own-controls.md) →
