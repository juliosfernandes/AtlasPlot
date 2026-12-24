using System;
using System.Linq;
using AtlasPlot.Interactivity;
using AtlasPlot.Interactivity.UserActions;
using AtlasPlot.Controls;
using AtlasPlot.Xml;
using Color = ScottPlot.Color;
using Pixel = ScottPlot.Pixel;

namespace AtlasPlot.Cookbook.Pages
{
    [CookbookCategory(32, "applications", "Applications", "A figure as the whole window of an application: the keyboard, a theme for everything, data binding and text of many lines.")]
    public static class Applications
    {
        [Recipe("A whole application", "A figure can be the whole window of a tool: a ribbon docked along the top, a status bar along the bottom, a panel of settings on the left, and the plot in what is left. The settings are bound to an object of the application, and each command is written once for its button and its shortcut. Show the figure in a FigureForm (AtlasPlot.Native), a FigureControl (WinForms) or a FigureView (Avalonia, Blazor): the code is the same.")]
        public static void WholeApplication(Figure figure)
        {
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
            view.AddLarge(new FigureCommand("Fit", () => { axes.Plot.Axes.AutoScale(); axes.Invalidate(); }, FitIcon) { Shortcut = "Ctrl+0" });
        }

        private static readonly AtlasPlot.Icons.IconSource FitIcon = AtlasPlot.Icons.IconSource.FromSvg("<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 24 24' fill='none' stroke='currentColor' stroke-width='2' stroke-linecap='round' stroke-linejoin='round'><path d='M8 3H3v5M16 3h5v5M8 21H3v-5M16 21h5v-5'/></svg>");

        private static AtlasPlot.Icons.IconSource Icon(string name) { return AtlasPlot.Icons.IconSource.FromResource(typeof(SampleData).Assembly, name); }

        [Recipe("The keyboard in a form", "Tab and Shift+Tab move the focus through the controls, in the order they were added (or by TabIndex), and a ring shows where it is. Keys go to the focused control wherever the mouse is: Space and Enter press buttons and flip switches, the arrows move sliders and lists. An open dialog keeps the focus inside, Enter presses its first button and Escape closes it. Focus(), IsFocused, GotFocus and LostFocus are on every element. Here Tab was pressed three times, then the right arrow.")]
        public static void KeyboardFocus(Figure figure)
        {
            var dialog = new Dialog("New signal", null, "Create", "Cancel");
            dialog.Add(new TextBox("Name", "Signal 1"));
            dialog.Add(new ComboBox("Sine", "Square", "Noise"));
            var amplitude = dialog.Add(new Slider("Amplitude", 0, 4, 2) { TickFrequency = 0.5, IsSnapToTickEnabled = true });
            dialog.Add(new ToggleSwitch("Show markers"));
            dialog.Closed += (sender, e) => { if (dialog.Result == "Create") figure.Title = "Created, amplitude " + amplitude.Value; };
            dialog.Show(figure);

            for (int i = 0; i < 3; i++) figure.Input.Process(new KeyDown(new Key("Tab")));
            figure.Input.Process(new KeyDown(Key.Right));
        }

        [Recipe("A property inspector", "FigureInspector shows everything in a figure as a tree, and an editor for each property of what is selected: check boxes, lists, numbers, colors, points, colormaps and tick generators, found by reflection, so your own plottables show up too. It is made of the figure's own controls, so it is the same in every window and in the browser. Here it is docked in the figure it inspects; new FigureControl { Figure = FigureInspector.CreateFigure(figure) } shows it in a control of its own (a FigureView in Avalonia and Blazor).")]
        public static void PropertyInspector(Figure figure)
        {
            var axes = new Axes3D();
            axes.Plot.Add.Function((x, y) => Math.Sin(x) * Math.Cos(y), -3, 3, -3, 3);
            figure.Add(axes);

            var inspector = new FigureInspector(figure);
            inspector.Changed += (sender, e) => figure.Title = "Changed: " + inspector.SelectedObject.GetType().Name;
            figure.Add(inspector, new DockPlacement(Dock.Right, 330));
        }

        [Recipe("One theme for the whole figure", "figure.Theme gives the background, the axes and every control their colors and font, those added later too. Start from Theme.Light() or Theme.Dark() and change what you like: Accent, Surface, Text, Border, FontName, FontSize, CornerRadius. What you styled yourself keeps your style, as the red button here.")]
        public static void WholeTheme(Figure figure)
        {
            figure.Theme = new Theme(isDark: true) { Accent = new Color(245, 158, 11), CornerRadius = 4 };

            var side = figure.Add(new ScrollViewer(), new DockPlacement(Dock.Left, 220));
            side.Add(new TextBlock("Signal") { FontWeight = FontWeight.Bold });
            side.Add(new Slider("Width", 0.5, 6, 2.5));
            side.Add(new ComboBox("Linear", "Logarithmic"));
            side.Add(new TextBox(null, "Pressure"));
            side.Add(new RadioGroup("Volts", "Amperes"));
            side.Add(new ProgressBar("Loading", 60));
            side.Add(new Button("Delete") { Style = ControlStyle.Accent(new Color(220, 38, 38)) });
            GridSpec grid = figure.Grid(2, 1);
            Axes2D axes = figure.AddAxes2D(grid[0, 0]);
            axes.Plot.Add.Signal(SampleData.Sin(200, amplitude: 3));
            axes.Plot.Axes.Bottom.Label.Text = "Time (s)";
            Axes3D surface = figure.AddAxes3D(grid[1, 0]);
            surface.Plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 40, 40);
        }

        [Recipe("Data binding", "Bind ties a control to a property of an object of yours, named in code: the control shows the property, changes it, and follows it when the object implements INotifyPropertyChanged. Numbers of any type, texts, enums (a segment or an option per value), colors and dates work; a property that cannot be written is only shown, as the summary here. FigureCommand has BindCanExecute and BindIsChecked, and every element BindVisible. Here the settings (an ordinary class) were changed from code after binding.")]
        public static void DataBinding(Figure figure)
        {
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
        }

        [Recipe("Bindings to the data context", "As in Avalonia: figure.DataContext is the object the bindings read when they name no source, and a container's DataContext is that of the elements inside it. Bind(c => c.Property, new Binding(\"Path\")) ties any property of a control: both ways for what the user changes (a slider's Value, a box's Text, a switch), else to the control only; Mode says otherwise (OneWay, TwoWay, OneTime, OneWayToSource). StringFormat, Converter, FallbackValue and TargetNullValue shape what is shown; ElementName binds to another control, RelativeSource to the control itself or a container; Delay and UpdateSourceTrigger say when a value goes back. Here the settings were changed from code after binding.")]
        public static void DataContextBinding(Figure figure)
        {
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
        }

        [Recipe("A page in XML", "A page of XML describes elements as Avalonia's XAML does: attributes set properties (numbers, enums, colors, thicknesses), attached properties (DockPanel.Dock, Grid.Row) and handlers; what is inside an element is its content (a panel's children, a button's text); {Binding}, {x:Static}, {x:Type} and {x:Null} are markup extensions. AxmlLoader.Load reads it at run time, with an object whose methods are the handlers and whose fields get the elements named with x:Name. Compiled with the project instead (an AtlasPlotXml item and AtlasPlot.Xml.targets, see the Controls guide), the same page becomes a class with InitializeComponent, checked by the compiler.")]
        public static void XmlPage(Figure figure)
        {
            const string page = @"
<DockPanel xmlns=""https://github.com/juliosfernandes/AtlasPlot""
           xmlns:x=""http://schemas.microsoft.com/winfx/2006/xaml"">
  <Border DockPanel.Dock=""Left"" Width=""280"" Padding=""10"" Background=""#F3F6FB"">
    <StackPanel Spacing=""8"">
      <TextBlock FontWeight=""Bold"" Text=""{Binding Name, StringFormat='Signal: {0}'}"" />
      <TextBox Text=""{Binding Name, Mode=TwoWay}"" />
      <Slider Minimum=""0"" Maximum=""4"" Value=""{Binding Amplitude}"" />
      <TextBlock Text=""{Binding Amplitude, StringFormat='Amplitude: {0:F1}'}"" />
      <ToggleSwitch Content=""Grid"" IsChecked=""{Binding ShowGrid}"" />
      <ComboBox Items=""Solid, Dashed, Dotted"" SelectedIndex=""{Binding Look}"" />
      <Button x:Name=""reset"" Click=""OnReset"">Reset</Button>
    </StackPanel>
  </Border>
  <Axes2D x:Name=""axes"" />
</DockPanel>";
            var code = new XmlPageCode();
            figure.DataContext = code.Settings;   // what the bindings read
            figure.Content = AxmlLoader.Load<FigureElement>(page, code);
            code.Draw();
            code.Settings.Name = "Pressure";
            code.Settings.Amplitude = 3.2;
        }

        /// <summary>The code-behind of the page of <see cref="XmlPage"/>: the elements named in it, and its handler.</summary>
        private class XmlPageCode
        {
            public readonly SampleSettings Settings = new SampleSettings();
            private Axes2D axes = null;    // x:Name="axes": AxmlLoader sets it
            private Button reset = null;   // x:Name="reset"

            public XmlPageCode() { Settings.PropertyChanged += (sender, e) => Draw(); }

            public void Draw()
            {
                if (axes == null) return;
                axes.Plot.Clear();
                double[] ys = SampleData.Sin(Settings.Points, amplitude: Settings.Amplitude);
                var line = axes.Plot.Add.ScatterLine(ScottPlot.Generate.Consecutive(ys.Length), ys);
                line.LineStyle.Pattern = new[] { ScottPlot.LinePattern.Solid, ScottPlot.LinePattern.Dashed, ScottPlot.LinePattern.Dotted }[(int)Settings.Look];
                axes.Plot.Grid.IsVisible = Settings.ShowGrid;
                axes.Invalidate();
            }

            private void OnReset(object sender, EventArgs e)
            {
                Settings.Name = "Signal 1";
                Settings.Amplitude = 2;
                if (reset != null) reset.Focus();
            }
        }

        [Recipe("Text of many lines", "TextArea wraps and scrolls text, with selection, the clipboard (Ctrl+C, X, V) and undo and redo (Ctrl+Z, Ctrl+Y). Enter starts a new line; Tab goes to the next control unless AcceptsTab is set. Text is the whole text, its lines separated by \\n. Here a word is selected with a double click.")]
        public static void TextAreaRecipe(Figure figure)
        {
            var notes = new TextArea("Test 14, second run.\n\nThe pressure rises after 2.4 s, before the valve opens. Check the sensor of line B: its offset changed since the calibration.\n\n- repeat with the valve closed\n- compare with test 12");
            figure.Add(new TextBlock("Notes") { FontWeight = FontWeight.Bold }, new FigureRect(0.08, 0.05, 0.84, 0.08));
            figure.Add(notes, new FigureRect(0.08, 0.14, 0.5, 0.5));

            Simulate.Move(figure.Input, new Pixel(1, 1));   // lays the figure out
            Pixel word = new Pixel(notes.LastRect.Left + 60, notes.LastRect.Top + 55);
            Simulate.Click(figure.Input, word);
            Simulate.Click(figure.Input, word);
        }

        [Recipe("A log", "A TextArea with IsReadOnly shows a log: AppendLine adds to it and, while its end is in view, scrolls to it. Only the lines seen are drawn, so it may hold many thousands; MaxLineCount drops the first ones. The user can still select and copy.")]
        public static void Log(Figure figure)
        {
            Axes2D axes = figure.AddAxes2D();
            axes.Plot.Add.Signal(SampleData.Sin(200, amplitude: 3));
            var log = figure.Add(new TextArea { IsReadOnly = true, MaxLineCount = 5000 }, new DockPlacement(Dock.Bottom, 130));
            log.Style.FontSize = 12;
            for (int i = 1; i <= 8000; i++) log.AppendLine("step " + i + "  t = " + (i * 0.01).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " s  converged");
        }

        [Recipe("A window at another DPI", "On a screen at 150% a window is laid out at 100% and drawn with 1.5 pixels for each of its own: text, lines and controls grow, stay sharp, and leave less room for the plots. Drag the slider to see it on a window with a ribbon, a panel of controls, and 2D and 3D axes, drawn here as a picture. The switch gives the scale back to the screen, here one at 125%. In a Windows Forms window, a FigureControl, a RibbonHost and a ControlHost follow the scale of the screen they are on (DpiScaleMode.Automatic) until you give one: control.DpiScale = 1.5f; the example AtlasPlot.Examples.Dpi is that window, live.")]
        public static void WindowAtAnotherDpi(Figure figure)
        {
            // the window: a ribbon, a panel of controls and two axes
            var window = new Figure();
            RibbonTab home = window.Add(new Ribbon(), DockPlacement.Top).AddTab("Home");
            RibbonGroup view = home.AddGroup("View");
            view.AddLarge(new FigureCommand("Fit", null, FitIcon));
            view.AddMedium(new FigureCommand("Zoom in", null));
            view.AddMedium(new FigureCommand("Zoom out", null));
            var panel = window.Add(new ScrollViewer(), new DockPlacement(Dock.Left, 190));
            panel.Add(new ComboBox("Solid", "Dashed", "Dotted") { SelectedIndex = 0 });
            panel.Add(new CalendarDatePicker(new DateTime(2026, 3, 14)) { CustomDateFormatString = "yyyy-MM-dd" });
            panel.Add(new ToggleSwitch("Grid", true));
            panel.Add(new Button("Apply"));
            GridSpec grid = window.Grid(1, 2);
            window.AddAxes2D(grid[0, 0]).Plot.Add.ScatterLine(SampleData.Linspace(0, 199, 200), SampleData.Sin(200, amplitude: 3));
            window.AddAxes3D(grid[0, 1]).Plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 30, 30);

            // its picture, and the scale of the screen it is on
            var screen = figure.Add(new WindowPicture(window) { DpiScale = 1.5f });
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
        }

        // draws a window's figure at a scale: laid out in fewer pixels, each drawn larger
        private sealed class WindowPicture : Control, AtlasPlot.Skia.ISkiaRenderable
        {
            private readonly Figure window;
            private float dpiScale = 1;

            public WindowPicture(Figure window) { this.window = window; }

            public float DpiScale { get { return dpiScale; } set { SetProperty(ref dpiScale, value); } }

            public void Render(SkiaSharp.SKCanvas canvas, ScottPlot.PixelRect rect, AtlasPlot.Skia.SkiaRenderOptions options)
            {
                int width = (int)Math.Ceiling(rect.Width / DpiScale), height = (int)Math.Ceiling(rect.Height / DpiScale);
                canvas.Save();
                canvas.ClipRect(new SkiaSharp.SKRect(rect.Left, rect.Top, rect.Right, rect.Bottom));
                canvas.Translate(rect.Left, rect.Top);
                canvas.Scale(DpiScale);
                AtlasPlot.Skia.SkiaBackend.Render(window, canvas, width, height);
                canvas.Restore();
            }
        }
    }
}
