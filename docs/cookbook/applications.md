[Home](../README.md) · [Getting started](../getting-started.md) · **[Cookbook](README.md)** · [Figures](../figures.md) · [Axes](../axes.md) · [Layout](../layout.md) · [Plottables](../plottables.md) · [Interaction](../interaction.md) · [Controls](../controls.md) · [Designer](../designer.md) · [Designer code](../writing-designer-code.md) · [Colors & themes](../colors-and-themes.md) · [Rendering & export](../rendering.md) · [Architecture](../architecture.md)

# Applications

A figure as the whole window of an application: the keyboard, a theme for everything, data binding and text of many lines.

Recipes on this page:

- [A whole application](#applications-whole-application)
- [The keyboard in a form](#applications-keyboard-focus)
- [A property inspector](#applications-property-inspector)
- [An inspector of one object](#applications-inspector-of-one-object)
- [One theme for the whole figure](#applications-whole-theme)
- [Data binding](#applications-data-binding)
- [Bindings to the data context](#applications-data-context-binding)
- [Text of many lines](#applications-text-area-recipe)
- [Formatted text](#applications-formatted-text)
- [A log](#applications-log)
- [Going to a line](#applications-go-to-line)
- [A window at another DPI](#applications-window-at-another-dpi)

Every recipe starts from `var figure = new Figure();` and runs the code below. The figures on this page are rendered from exactly this code.

<a id="applications-whole-application"></a>

## A whole application

A figure can be the whole window of a tool: a ribbon docked along the top, a status bar along the bottom, a panel of settings on the left, and the plot in what is left. The settings are bound to an object of the application, and each command is written once for its button and its shortcut: a FigureCommand gives its text, icon and shortcut to the ribbon, to a Button or a MenuItem that has none of its own (the button Fit of the panel), and its Shortcut runs it anywhere in the figure, from a ribbon, a button or a menu bar. In the designer, the commands of a view are listed in the outline and chosen in the row Command of a button, a menu item or a ribbon button. Show the figure in a FigureForm (AtlasPlot.Native), a FigureControl (WinForms) or a FigureView (Avalonia, Blazor): the code is the same.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/applications-whole-application.png" alt="A whole application">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/applications-whole-application.png) · source: [`Applications.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Applications.cs) → `Applications.WholeApplication`</sub>

```cs
var settings = new SampleSettings();
var ribbon = figure.Add(new Ribbon(), DockPlacement.Top);
figure.Add(new StatusBar(), DockPlacement.Bottom).Items.Add("Ready");
var side = figure.Add(new ScrollViewer(), new DockPlacement(Dock.Left, 220));
side.Add(new TextBox("Name")).Bind(settings, s => s.Name);
side.Add(new Slider("Amplitude", 0, 4)).Bind(settings, s => s.Amplitude);
side.Add(new NumericUpDown("Points", 0, 10, 1000, 10)).Bind(settings, s => s.Points);
side.Add(new ToggleSwitch("Grid")).Bind(settings, s => s.ShowGrid);

Axes2D axes = figure.AddAxes2D();
Action draw = () =>
{
    axes.Plot.Clear();
    axes.Plot.Add.Signal(SampleData.Sin(settings.Points, amplitude: settings.Amplitude));
    axes.Plot.Title(settings.Name);
    axes.Plot.Grid.IsVisible = settings.ShowGrid;
    axes.Invalidate();
};
settings.PropertyChanged += (sender, e) => draw();
draw();

RibbonTab home = ribbon.AddTab("Home");
RibbonGroup file = home.AddGroup("File");
file.AddLarge(new FigureCommand("Save", () => figure.SavePng("signal.png", 1280, 720), Icon("icon-save.svg")) { Shortcut = "Ctrl+S" });
RibbonGroup view = home.AddGroup("View");
var fit = new FigureCommand("Fit", () => { axes.Plot.Axes.AutoScale(); axes.Invalidate(); }, FitIcon) { Shortcut = "Ctrl+0" };
view.AddLarge(fit);
side.Add(new Button { Command = fit });   // its text and icon are the command's
```

<a id="applications-keyboard-focus"></a>

## The keyboard in a form

Tab and Shift+Tab move the focus through the controls, in the order they were added (or by TabIndex), and a ring shows where it is. Keys go to the focused control wherever the mouse is: Space and Enter press buttons and flip switches, the arrows move sliders and lists. An open dialog keeps the focus inside, Enter presses its first button and Escape closes it. Focus(), IsFocused, GotFocus and LostFocus are on every element. Here Tab was pressed three times, then the right arrow.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/applications-keyboard-focus.png" alt="The keyboard in a form">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/applications-keyboard-focus.png) · source: [`Applications.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Applications.cs) → `Applications.KeyboardFocus`</sub>

```cs
var dialog = new Dialog("New signal", null, "Create", "Cancel");
var name = dialog.Add(new TextBox("Name", "Signal 1"));
var shape = dialog.Add(new ComboBox("Sine", "Square", "Noise") { SelectedIndex = 0 });
var amplitude = dialog.Add(new Slider("Amplitude", 0, 4, 2) { TickFrequency = 0.5, IsSnapToTickEnabled = true });
var markers = dialog.Add(new ToggleSwitch("Show markers"));
dialog.Closed += (sender, e) =>
{
    if (dialog.Result != "Create") return;
    double[] ys = shape.SelectedItem == "Noise" ? SampleData.RandomNormal(1, 100, std: amplitude.Value) : SampleData.Sin(100, amplitude.Value);
    if (shape.SelectedItem == "Square") ys = ys.Select(y => amplitude.Value * Math.Sign(y)).ToArray();
    Axes2D axes = figure.AddAxes2D();
    axes.Plot.Add.Signal(ys).MaximumMarkerSize = markers.IsChecked == true ? 8 : 0;
    axes.Plot.Title(name.Text);
};
dialog.Show(figure);

for (int i = 0; i < 3; i++) figure.Input.Process(new KeyDown(new Key("Tab")));
figure.Input.Process(new KeyDown(Key.Right));
```

<a id="applications-property-inspector"></a>

## A property inspector

FigureInspector shows everything in a figure as a tree, and an editor for each property of what is selected: check boxes, lists, numbers, colors, points, colormaps and tick generators, found by reflection, so your own plottables show up too. It is made of the figure's own controls, so it is the same in every window and in the browser. Here it is docked in the figure it inspects; new FigureControl { Figure = FigureInspector.CreateFigure(figure) } shows it in a control of its own (a FigureView in Avalonia and Blazor).

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/applications-property-inspector.png" alt="A property inspector">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/applications-property-inspector.png) · source: [`Applications.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Applications.cs) → `Applications.PropertyInspector`</sub>

```cs
var axes = new Axes3D();
axes.Plot.Add.Function((x, y) => Math.Sin(x) * Math.Cos(y), -3, 3, -3, 3);
figure.Add(axes);

var inspector = new FigureInspector(figure);
inspector.Changed += (sender, e) => figure.Title = "Changed: " + inspector.SelectedObject.GetType().Name;
figure.Add(inspector, new DockPlacement(Dock.Right, 330));
```

<a id="applications-inspector-of-one-object"></a>

## An inspector of one object

With IsTreeVisible = false, FigureInspector is the property grid of one object, any object set as its SelectedObject, as in a designer. EditorRequested lets you hide a property or give it an editor of your own (here Content gets a list of words); ValueChanged tells which property the user changed and its value. Here the width of the button was changed in the inspector.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/applications-inspector-of-one-object.png" alt="An inspector of one object">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/applications-inspector-of-one-object.png) · source: [`Applications.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Applications.cs) → `Applications.InspectorOfOneObject`</sub>

```cs
var button = new Button("Open") { Width = 120, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
var log = new TextBlock("Change a property") { Margin = new Thickness(12) };
button.Click += (sender, e) => log.Text = button.Content + " clicked";
var inspector = new FigureInspector { IsTreeVisible = false, SelectedObject = button };
inspector.EditorRequested += (sender, e) =>
{
    if (e.PropertyName != "Content" && e.PropertyName != "Width" && e.PropertyName != "IsEnabled" && e.PropertyName != "Margin") { e.IsHidden = true; return; }
    if (e.PropertyName != "Content") return;
    var words = new ComboBox("Open", "Save", "Close") { SelectedIndex = 0 };
    words.SelectionChanged += (s, a) => { button.Content = words.SelectedItem; log.Text = "Content = " + words.SelectedItem; };
    e.Editor = words;
};
inspector.ValueChanged += (sender, e) => log.Text = e.PropertyName + " = " + e.Value;
var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,320") };
var left = new DockPanel();
DockPanel.SetDock(log, Dock.Top);
left.Children.Add(log);
left.Children.Add(new Border { Child = button });
Grid.SetColumn(inspector, 1);
grid.Children.Add(left);
grid.Children.Add(inspector);
figure.Content = grid;

// the width typed in its box
TextBox width = inspector.Children.OfType<ScrollViewer>().SelectMany(v => ((Grid)v.Content).Children).OfType<TextBox>().FirstOrDefault(t => t.ToolTip != null && t.ToolTip.StartsWith("Width", StringComparison.Ordinal));
if (width != null)
{
    width.Focus();
    width.Text = "180";
    figure.Input.Process(new KeyDown(new Key("Enter")));
}
```

<a id="applications-whole-theme"></a>

## One theme for the whole figure

figure.Theme gives the background, the axes and every control their colors and font, those added later too. Start from Theme.Light() or Theme.Dark() and change what you like: Accent, Surface, Text, Border, FontName, FontSize, CornerRadius. What you styled yourself keeps your style, as the red button here.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/applications-whole-theme.png" alt="One theme for the whole figure">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/applications-whole-theme.png) · source: [`Applications.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Applications.cs) → `Applications.WholeTheme`</sub>

```cs
figure.Theme = new Theme(isDark: true) { Accent = new Color(245, 158, 11), CornerRadius = 4 };

var side = figure.Add(new ScrollViewer(), new DockPlacement(Dock.Left, 220));
side.Add(new TextBlock("Signal") { FontWeight = FontWeight.Bold });
var width = side.Add(new Slider("Width", 0.5, 6, 2.5));
var scale = side.Add(new ComboBox("Linear", "Logarithmic") { SelectedIndex = 0 });
var name = side.Add(new TextBox(null, "Pressure"));
var unit = side.Add(new RadioGroup("Volts", "Amperes"));
var strength = side.Add(new ProgressBar("Width", 40));
var delete = side.Add(new Button("Hide the line") { Style = ControlStyle.Accent(new Color(220, 38, 38)) });
GridSpec grid = figure.Grid(2, 1);
Axes2D axes = figure.AddAxes2D(grid[0, 0]);
var line = axes.Plot.Add.Signal(SampleData.Sin(200, amplitude: 3).Select(y => y + 4).ToArray());
width.ValueChanged += (sender, e) => { line.LineWidth = (float)width.Value; strength.Value = 100 * width.Value / 6; };
scale.SelectionChanged += (sender, e) => { axes.YScale = scale.SelectedIndex == 1 ? AxisScaleType.Log10 : AxisScaleType.Linear; axes.AutoScale(); };
name.TextChanged += (sender, e) => axes.Plot.Title(name.Text);
unit.SelectionChanged += (sender, e) => axes.Plot.Axes.Left.Label.Text = unit.SelectedIndex == 1 ? "Amperes" : "Volts";
delete.Click += (sender, e) => { line.IsVisible = !line.IsVisible; delete.Content = line.IsVisible ? "Hide the line" : "Show the line"; };
axes.Plot.Axes.Bottom.Label.Text = "Time (s)";
Axes3D surface = figure.AddAxes3D(grid[1, 0]);
surface.Plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 40, 40);
```

<a id="applications-data-binding"></a>

## Data binding

Bind ties a control to a property of an object of yours, named in code: the control shows the property, changes it, and follows it when the object implements INotifyPropertyChanged. Numbers of any type, texts, enums (a segment or an option per value), colors and dates work; a property that cannot be written is only shown, as the summary here. FigureCommand has BindCanExecute and BindIsChecked, and every element BindVisible. Here the settings (an ordinary class) were changed from code after binding.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/applications-data-binding.png" alt="Data binding">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/applications-data-binding.png) · source: [`Applications.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Applications.cs) → `Applications.DataBinding`</sub>

```cs
var settings = new SampleSettings();
var side = figure.Add(new ScrollViewer(), new DockPlacement(Dock.Left, 280));
side.Add(new TextBox("Name")).Bind(settings, s => s.Name);
side.Add(new Slider("Amplitude", 0, 4)).Bind(settings, s => s.Amplitude);
side.Add(new NumericUpDown("Points", 0, 10, 1000, 10)).Bind(settings, s => s.Points);
side.Add(new ToggleSwitch("Grid")).Bind(settings, s => s.ShowGrid);
side.Add(new SegmentedControl()).Bind(settings, s => s.Look);
side.Add(new TextBlock("")).Bind(settings, s => s.Summary);

Axes2D axes = figure.AddAxes2D();
var patterns = new[] { ScottPlot.LinePattern.Solid, ScottPlot.LinePattern.Dashed, ScottPlot.LinePattern.Dotted };
Action draw = () =>
{
    axes.Plot.Clear();
    double[] ys = SampleData.Sin(settings.Points, amplitude: settings.Amplitude);
    var line = axes.Plot.Add.ScatterLine(ScottPlot.Generate.Consecutive(ys.Length), ys);
    line.LineStyle.Pattern = patterns[(int)settings.Look];
    axes.Plot.Grid.IsVisible = settings.ShowGrid;
    axes.Invalidate();   // the plot changed: draw it again
};
settings.PropertyChanged += (sender, e) => draw();

settings.Name = "Pressure";
settings.Amplitude = 3.2;
settings.Points = 400;
settings.Look = LineLook.Dashed;
```

<a id="applications-data-context-binding"></a>

## Bindings to the data context

As in Avalonia: figure.DataContext is the object the bindings read when they name no source, and a container's DataContext is that of the elements inside it. Bind(c => c.Property, new Binding(\"Path\")) ties any property of a control: both ways for what the user changes (a slider's Value, a box's Text, a switch), else to the control only; Mode says otherwise (OneWay, TwoWay, OneTime, OneWayToSource). StringFormat, Converter, FallbackValue and TargetNullValue shape what is shown; ElementName binds to another control, RelativeSource to the control itself or a container; Delay and UpdateSourceTrigger say when a value goes back. Here the settings were changed from code after binding.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/applications-data-context-binding.png" alt="Bindings to the data context">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/applications-data-context-binding.png) · source: [`Applications.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Applications.cs) → `Applications.DataContextBinding`</sub>

```cs
var settings = new SampleSettings();
figure.DataContext = settings;   // every binding below reads the settings
var side = figure.Add(new ScrollViewer(), new DockPlacement(Dock.Left, 300));
side.Add(new TextBlock("")).Bind(t => t.Text, new Binding("Name") { Mode = BindingMode.OneTime, StringFormat = "Opened as {0}" });
side.Add(new TextBox("Name")).Bind(b => b.Text, new Binding("Name"));
side.Add(new Slider("Amplitude", 0, 4) { Name = "amplitude" }).Bind(s => s.Value, new Binding("Amplitude"));
side.Add(new TextBlock("")).Bind(t => t.Text, new Binding("Value") { ElementName = "amplitude", StringFormat = "The slider is at {0:F2}" });
side.Add(new NumericUpDown("Points", 0, 10, 1000, 10)).Bind(n => n.Value, new Binding("Points"));
side.Add(new TextBlock("")).Bind(t => t.Text, new Binding("Points")
{
    Converter = new FuncValueConverter<int, string>(n => n >= 300 ? "Fine sampling" : "Coarse sampling"),
});
side.Add(new ToggleSwitch("Grid")).Bind(t => t.IsChecked, new Binding("ShowGrid"));
side.Add(new TextBlock("")).Bind(t => t.Text, new Binding("Summary"));

Axes2D axes = figure.AddAxes2D();
Action draw = () =>
{
    axes.Plot.Clear();
    double[] ys = SampleData.Sin(settings.Points, amplitude: settings.Amplitude);
    axes.Plot.Add.ScatterLine(ScottPlot.Generate.Consecutive(ys.Length), ys);
    axes.Plot.Grid.IsVisible = settings.ShowGrid;
    axes.Invalidate();   // the plot changed: draw it again
};
settings.PropertyChanged += (sender, e) => draw();

settings.Name = "Pressure";
settings.Amplitude = 3.2;
settings.Points = 400;
settings.ShowGrid = false;
```

<a id="applications-text-area-recipe"></a>

## Text of many lines

TextArea wraps and scrolls text, with selection, the clipboard (Ctrl+C, X, V) and undo and redo (Ctrl+Z, Ctrl+Y). Enter starts a new line; Tab goes to the next control unless AcceptsTab is set. Text is the whole text, its lines separated by \\n. Here a word is selected with a double click.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/applications-text-area-recipe.png" alt="Text of many lines">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/applications-text-area-recipe.png) · source: [`Applications.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Applications.cs) → `Applications.TextAreaRecipe`</sub>

```cs
var notes = new TextArea("Test 14, second run.\n\nThe pressure rises after 2.4 s, before the valve opens. Check the sensor of line B: its offset changed since the calibration.\n\n- repeat with the valve closed\n- compare with test 12");
figure.Add(new TextBlock("Notes") { FontWeight = FontWeight.Bold }, new FigureRect(0.08, 0.05, 0.84, 0.08));
figure.Add(notes, new FigureRect(0.08, 0.14, 0.5, 0.5));

Simulate.Move(figure.Input, new Pixel(1, 1));   // lays the figure out
Pixel word = new Pixel(notes.LastRect.Left + 60, notes.LastRect.Top + 55);
Simulate.Click(figure.Input, word);
Simulate.Click(figure.Input, word);
```

<a id="applications-formatted-text"></a>

## Formatted text

TextBlock.Inlines holds formatted text, with Avalonia's names: Run, Bold, Italic, Underline, Span and LineBreak; each piece may set its color, background, size, font, weight and decorations (Strikethrough), and what it does not set comes from its span and the TextBlock, which follows the theme. Text stays as it was: with Inlines filled, they are shown in its place. TextWrapping breaks between words, TextAlignment, TextTrimming (an ellipsis on the last line that fits) and LineHeight work with sizes mixed on one baseline, and words right to left, accents and emoji keep their order. A Hyperlink is a link in the text, with the rules, the color and IsVisited of HyperlinkButton: it may break across lines, Tab goes through each link and Enter or a click opens it (LinkClicked tells which). Run.Text takes a binding. A screen reader hears the whole text and each link as a link; SVG and PDF keep it as text.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/applications-formatted-text.png" alt="Formatted text">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/applications-formatted-text.png) · source: [`Applications.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Applications.cs) → `Applications.FormattedText`</sub>

```cs
var test = new { Name = "Test 14" };
var title = new TextBlock { FontSize = 18, DataContext = test };
var name = new Run();
name.Bind("Text", new Binding("Name"));   // the run follows the data context
title.Inlines.Add(new Bold(name));
title.Inlines.Add(new Run(" · second run") { Foreground = new Color(117, 117, 117), FontSize = 14 });
figure.Add(title, new FigureRect(0.06, 0.05, 0.88, 0.1));

var notes = new TextBlock { TextWrapping = TextWrapping.Wrap, LineHeight = 22, VerticalAlignment = VerticalAlignment.Top };
notes.Inlines.Add(new Run("The pressure rises after "));
notes.Inlines.Add(new Bold(new Run("2.4 s")));
notes.Inlines.Add(new Run(", before the valve opens: "));
notes.Inlines.Add(new Italic(new Run("check the sensor of line B")));
notes.Inlines.Add(new Run(". Its offset of "));
notes.Inlines.Add(new Run("0.3 bar") { Background = new Color(255, 236, 153) });
notes.Inlines.Add(new Run(" is "));
notes.Inlines.Add(new Run("acceptable") { TextDecorations = TextDecorations.Strikethrough, Foreground = new Color(117, 117, 117) });
notes.Inlines.Add(new Run(" too large") { Foreground = new Color(196, 43, 28) });
notes.Inlines.Add(new LineBreak());
notes.Inlines.Add(new Run("Results: ") { FontSize = 16 });
notes.Inlines.Add(new Underline(new Run("repeat with the valve closed")));
notes.Inlines.Add(new Run(" — שלום, café, ✅"));
notes.Inlines.Add(new LineBreak());
notes.Inlines.Add(new Run("Read the "));
notes.Inlines.Add(new Hyperlink(new Run("procedure of calibration")) { NavigateUri = new Uri("https://github.com/juliosfernandes/AtlasPlot"), IsVisited = true });
notes.Inlines.Add(new Run(" or write to "));
var mail = new Hyperlink(new Run("the laboratory team")) { NavigateUri = new Uri("mailto:lab@example.org") };
notes.Inlines.Add(mail);
notes.Inlines.Add(new Run("."));
figure.Add(notes, new FigureRect(0.06, 0.17, 0.62, 0.7));
notes.LinkClicked += (sender, e) => title.Inlines.Add(new Run("  opened " + e.NavigateUri));
```

<a id="applications-log"></a>

## A log

A TextArea with IsReadOnly shows a log: AppendLine adds to it and, while its end is in view, scrolls to it. Only the lines seen are drawn, so it may hold many thousands; MaxLineCount drops the first ones. The user can still select and copy.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/applications-log.png" alt="A log">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/applications-log.png) · source: [`Applications.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Applications.cs) → `Applications.Log`</sub>

```cs
Axes2D axes = figure.AddAxes2D();
axes.Plot.Add.Signal(SampleData.Sin(200, amplitude: 3));
var log = figure.Add(new TextArea { IsReadOnly = true, MaxLineCount = 5000 }, new DockPlacement(Dock.Bottom, 130));
log.Style.FontSize = 12;
for (int i = 1; i <= 8000; i++) log.AppendLine("step " + i + "  t = " + (i * 0.01).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " s  converged");
```

<a id="applications-go-to-line"></a>

## Going to a line

TextArea.ScrollToLine(n) puts line n (from 0) at the top, as Avalonia's: a viewer of code going to a method, of a log going to an error. Here a read-only file of code shown from its line 40, where the second method starts.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/applications-go-to-line.png" alt="Going to a line">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/applications-go-to-line.png) · source: [`Applications.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Applications.cs) → `Applications.GoToLine`</sub>

```cs
var lines = new System.Text.StringBuilder();
for (int i = 0; i < 80; i++) lines.Append(i == 40 ? "    private void Second()   // line 40" : i == 0 ? "    private void First()" : "        Step(" + i + ");").Append('\n');
var code = new TextArea(lines.ToString()) { IsReadOnly = true, Margin = new Thickness(12) };
code.Style.FontName = "Consolas";
figure.Content = code;
code.ScrollToLine(40);
```

<a id="applications-window-at-another-dpi"></a>

## A window at another DPI

On a screen at 150% a window is laid out at 100% and drawn with 1.5 pixels for each of its own: text, lines and controls grow, stay sharp, and leave less room for the plots. Drag the slider to see it on a window with a ribbon, a panel of controls, and 2D and 3D axes, all of them working: a FigurePresenter shows a whole figure inside another, at the DpiScale you give it. The switch gives the scale back to the screen, here one at 125%. In a Windows Forms window, a FigureControl, a RibbonHost and a ControlHost follow the scale of the screen they are on (DpiScaleMode.Automatic) until you give one: control.DpiScale = 1.5f; the example AtlasPlot.Examples.Dpi is that window, live.

<img src="https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/applications-window-at-another-dpi.png" alt="A window at another DPI">

<sub>[PNG](https://raw.githubusercontent.com/juliosfernandes/AtlasPlot/docs-images/cookbook/applications-window-at-another-dpi.png) · source: [`Applications.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Applications.cs) → `Applications.WindowAtAnotherDpi`</sub>

```cs
// the window: a ribbon, a panel of controls and two axes
var window = new Figure();
GridSpec grid = window.Grid(1, 2);
Axes2D axes = window.AddAxes2D(grid[0, 0]);
var line = axes.Plot.Add.ScatterLine(SampleData.Linspace(0, 199, 200), SampleData.Sin(200, amplitude: 3));
window.AddAxes3D(grid[0, 1]).Plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 30, 30);

RibbonGroup view = window.Add(new Ribbon(), DockPlacement.Top).AddTab("Home").AddGroup("View");
view.AddLarge(new FigureCommand("Fit", () => { axes.Plot.Axes.AutoScale(); axes.Invalidate(); }, FitIcon));
view.AddMedium(new FigureCommand("Zoom in", () => { axes.Plot.Axes.ZoomIn(1.25, 1.25); axes.Invalidate(); }));
view.AddMedium(new FigureCommand("Zoom out", () => { axes.Plot.Axes.ZoomOut(1.25, 1.25); axes.Invalidate(); }));

var panel = window.Add(new ScrollViewer(), new DockPlacement(Dock.Left, 190));
var patterns = new[] { ScottPlot.LinePattern.Solid, ScottPlot.LinePattern.Dashed, ScottPlot.LinePattern.Dotted };
var pattern = new ComboBox("Solid", "Dashed", "Dotted") { SelectedIndex = 0 };
pattern.SelectionChanged += (sender, e) => { line.LinePattern = patterns[pattern.SelectedIndex]; axes.Invalidate(); };
var color = new ColorPicker(null, line.Color);
color.ColorChanged += (sender, e) => { line.Color = color.Color; axes.Invalidate(); };
var lines = new ToggleSwitch("Grid", true);
lines.IsCheckedChanged += (sender, e) => { axes.Plot.Grid.IsVisible = lines.IsChecked == true; axes.Invalidate(); };
var width = new Slider("Width", 1, 8, 2);
width.ValueChanged += (sender, e) => { line.LineWidth = (float)width.Value; axes.Invalidate(); };
line.LineWidth = 2;
panel.Add(pattern);
panel.Add(color);
panel.Add(lines);
panel.Add(width);

// the window as a screen at that scale shows it
var screen = figure.Add(new FigurePresenter(window) { DpiScale = 1.5f });
var scale = new Slider("DPI scale", 75, 250, 150) { TickFrequency = 5, ValueFormat = "0' %'", Margin = 8 };
scale.ValueChanged += (sender, e) => screen.DpiScale = (float)scale.Value / 100;
var automatic = new ToggleSwitch("Automatic") { Margin = 8 };
automatic.IsCheckedChanged += (sender, e) =>
{
    scale.IsEnabled = automatic.IsChecked != true;
    screen.DpiScale = automatic.IsChecked == true ? 1.25f : (float)scale.Value / 100;
};
var bar = new DockPanel();
bar.Add(automatic, Dock.Left);
bar.Add(scale);
figure.Add(bar, DockPlacement.Bottom);
```

---

← [Animations](animations.md) · [Cookbook index](README.md)
