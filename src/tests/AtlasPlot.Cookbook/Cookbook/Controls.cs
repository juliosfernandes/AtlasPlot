using System;
using System.Linq;
using AtlasPlot.Interactivity;
using AtlasPlot.Interactivity.UserActions;
using AtlasPlot.Plot3D.Plottables;
using AtlasPlot.Plottables;
using AtlasPlot.Widgets;
using Color = ScottPlot.Color;
using Pixel = ScottPlot.Pixel;

namespace AtlasPlot.Cookbook.Pages
{
    [CookbookCategory(9, "controls", "Controls and clickable plottables", "Buttons, and plottables that react to the pointer themselves: IClickable (pressed, released, clicked) and IHoverable (the mouse comes and goes). A ControlStyle gives them a modern look: rounded corners, colors for each state, a border and a soft shadow.")]
    public static class Controls
    {
        [Recipe("Button styles", "Four presets of ControlStyle (Light, Dark, Accent, Outline), any of them changed further: here a green pill and a disabled button. Each button lights up under the mouse and sinks a little while pressed; in the image the mouse is over the second one and the third is held down.")]
        public static void ButtonStyles(Figure figure)
        {
            Axes2D axes = figure.AddAxes2D();
            axes.Plot.Add.Signal(SampleData.Sin(200, amplitude: 3));

            figure.Add(new Button("Light"), new FigureRect(0.06, 0.06, 0.25, 0.09));
            figure.Add(new Button("Dark") { Style = ControlStyle.Dark() }, new FigureRect(0.37, 0.06, 0.25, 0.09));
            figure.Add(new Button("Accent") { Style = ControlStyle.Accent() }, new FigureRect(0.68, 0.06, 0.25, 0.09));
            figure.Add(new Button("Outline") { Style = ControlStyle.Outline() }, new FigureRect(0.06, 0.18, 0.25, 0.09));

            ControlStyle pill = ControlStyle.Accent(new Color(22, 163, 74));   // green, as round as it gets
            pill.CornerRadius = 100;
            figure.Add(new Button("Pill") { Style = pill }, new FigureRect(0.37, 0.18, 0.25, 0.09));
            figure.Add(new Button("Disabled") { Style = ControlStyle.Accent(), IsEnabled = false }, new FigureRect(0.68, 0.18, 0.25, 0.09));

            var input = figure.Input;
            Simulate.Move(input, new Pixel(318, 50));                    // over "Dark"
            input.Process(new LeftMouseDown(new Pixel(518, 50)));        // "Accent" held down
        }

        [Recipe("A button on the data", "A Button2D is a plottable: tied to a point of the data, it moves with pan and zoom and keeps its size on screen. Its Alignment says which part of it sits on the point (here LowerCenter, above the peak) and Clicked tells when it is clicked; the mouse is over it in the image.")]
        public static void ButtonOnData(Figure figure)
        {
            Axes2D axes = figure.AddAxes2D();
            double[] ys = SampleData.Sin(200, amplitude: 3);
            axes.Plot.Add.Signal(ys);
            axes.Plot.Axes.SetLimits(0, 200, -4, 5);

            var peak = new Button2D("Peak: 3.0", 50, 3)
            {
                Alignment = ScottPlot.Alignment.LowerCenter,
                OffsetY = -8,                         // a little above the point
                Style = ControlStyle.Accent(),
            };
            axes.Plot.Add.Plottable(peak);
            var marker = axes.Plot.Add.Marker(50, 3);
            marker.IsVisible = false;
            peak.Clicked += (sender, e) =>
            {
                marker.IsVisible = !marker.IsVisible;   // each click shows or hides a marker on the peak
                axes.Plot.Title(marker.IsVisible ? "marker on" : "marker off");
            };

            var input = figure.Input;
            Pixel onButton = axes.GetPixel(50, 3);
            onButton = new Pixel(onButton.X, onButton.Y - 25);   // the button is above the point
            Simulate.Click(input, onButton);
            Simulate.Move(input, onButton);
        }

        [Recipe("Clickable 3D objects", "Any 3D plottable becomes clickable by listening to its events: PointerEntered and PointerExited when the mouse comes and goes (here the sphere turns lighter), Clicked when it is pressed and released over it (here it turns orange and the title says which). Where another object covers it, the one in front gets the pointer.")]
        public static void Clickable3D(Figure figure)
        {
            Axes3D axes = figure.AddAxes3D();
            var normal = new Color(59, 130, 246);
            var hover = new Color(147, 197, 253);
            var chosen = new Color(249, 115, 22);
            ParametricSurface3D picked = null;
            for (int k = 0; k < 3; k++)
            {
                ParametricSurface3D ball = axes.Plot.Add.Sphere(new Coordinates3D(3 * k, 0, 0), 1, 32, 20);
                ball.SolidColor = normal;
                ball.ShowEdges = false;
                ball.LegendText = "sphere " + (k + 1);
                ball.PointerEntered += (sender, e) => { if (ball != picked) ball.SolidColor = hover; };
                ball.PointerExited += (sender, e) => { if (ball != picked) ball.SolidColor = normal; };
                ball.Clicked += (sender, e) =>
                {
                    if (picked != null) picked.SolidColor = normal;
                    picked = ball;
                    ball.SolidColor = chosen;
                    axes.Plot.Title("clicked " + ball.LegendText);
                };
            }
            axes.Plot.Axes.EqualScale = true;

            var input = figure.Input;
            Simulate.Click(input, axes.GetPixel(new Coordinates3D(0, 0, 0)));    // the first one is picked
            Simulate.Move(input, axes.GetPixel(new Coordinates3D(6, 0, 0)));     // the mouse over the third
        }

        [Recipe("A 3D push button and switch", "Game controls are 3D plottables listening to the pointer. The red button is a cylinder that sinks while pressed (Pressed and Released move its Transform, so nothing is rebuilt) and counts the clicks; the switch is a track and a knob, and a click on either flips it. In the image the switch is on and the button is held down.")]
        public static void PushButtonAndSwitch(Figure figure)
        {
            Axes3D axes = figure.AddAxes3D();
            axes.Plot.Axes.EqualScale = true;
            axes.Plot.Axes.SetLimits(-2, 6, -2, 2, 0, 2);

            // the push button: a dark base and a red cap on it
            var dark = new Color(55, 65, 81);
            axes.Plot.Add.Cylinder(new Coordinates3D(0, 0, 0), 1.2, 0.3).SolidColor = dark;
            ParametricSurface3D cap = axes.Plot.Add.Cylinder(new Coordinates3D(0, 0, 0.3), 0.9, 0.5);
            var red = new Color(220, 38, 38);
            var redLight = new Color(248, 113, 113);
            cap.SolidColor = red;
            int clicks = 0;
            cap.PointerEntered += (sender, e) => cap.SolidColor = redLight;
            cap.PointerExited += (sender, e) => cap.SolidColor = red;
            cap.Pressed += (sender, e) => cap.Transform.Translation = new Coordinates3D(0, 0, -0.3);   // sinks into the base
            cap.Released += (sender, e) => cap.Transform.Translation = new Coordinates3D(0, 0, 0);
            cap.Clicked += (sender, e) => axes.Plot.Title("clicks: " + ++clicks);

            // the switch: a track (a flattened cylinder) and a knob that slides along it
            ParametricSurface3D track = axes.Plot.Add.Cylinder(new Coordinates3D(0, 0, 0), 0.6, 0.3);
            track.Transform.Scale = new System.Numerics.Vector3(2, 1, 1);           // a stadium, 2.4 long
            track.Transform.Translation = new Coordinates3D(4, 0, 0);
            ParametricSurface3D knob = axes.Plot.Add.Sphere(new Coordinates3D(0, 0, 0.55), 0.5, 32, 20);
            knob.SolidColor = new Color(243, 244, 246);
            bool on = false;
            Action show = () =>
            {
                track.SolidColor = on ? new Color(22, 163, 74) : new Color(156, 163, 175);
                knob.Transform.Translation = new Coordinates3D(on ? 4.6 : 3.4, 0, 0);
            };
            EventHandler<ItemPointerEventArgs> flip = (sender, e) => { on = !on; show(); };
            track.Clicked += flip;
            knob.Clicked += flip;
            show();

            var input = figure.Input;
            Simulate.Click(input, axes.GetPixel(new Coordinates3D(3.4, 0, 0.6)));                    // switch on
            input.Process(new LeftMouseDown(axes.GetPixel(new Coordinates3D(0, 0, 0.8))));           // the button held down
        }
    
        [Recipe("Toggle styles", "ToggleSwitch is an on/off control; its ToggleStyle presets are different designs: Ios, Material, Fluent, Square, Labeled and Checkbox, each off (left) and on (right). A click on the switch or its label flips IsOn and raises Toggled; the knob slides. The mouse has just clicked the Fluent switch on (its knob grows under the mouse), and the last row is disabled.")]
        public static void ToggleStyles(Figure figure)
        {
            figure.Title = "Toggles";
            var styles = new[]
            {
                Tuple.Create("iOS", ToggleStyle.Ios()),
                Tuple.Create("Material", ToggleStyle.Material()),
                Tuple.Create("Fluent", ToggleStyle.Fluent()),
                Tuple.Create("Square", ToggleStyle.Square()),
                Tuple.Create("Labeled", ToggleStyle.Labeled()),
                Tuple.Create("Checkbox", ToggleStyle.Checkbox()),
            };
            for (int i = 0; i < styles.Length; i++)
                for (int on = 0; on < 2; on++)
                {
                    var toggle = new ToggleSwitch(styles[i].Item1 + (on == 1 ? " (on)" : ""), on == 1) { Style = styles[i].Item2 };
                    toggle.Toggled += (sender, e) => figure.Title = ((ToggleSwitch)sender).Text + (((ToggleSwitch)sender).IsOn ? " on" : " off");
                    figure.Add(toggle, new FigureRect(0.08 + 0.46 * on, 0.03 + 0.125 * i, 0.4, 0.1));
                }
            figure.Add(new ToggleSwitch("Disabled") { IsEnabled = false }, new FigureRect(0.08, 0.03 + 0.125 * 6, 0.4, 0.1));
            figure.Add(new ToggleSwitch("Disabled (on)", true) { IsEnabled = false, Style = ToggleStyle.Checkbox() }, new FigureRect(0.54, 0.03 + 0.125 * 6, 0.4, 0.1));

            var input = figure.Input;
            Simulate.Move(input, new Pixel(1, 1));   // lays the figure out: the toggles know where they are
            ToggleSwitch fluent = figure.Elements.OfType<ToggleSwitch>().First(t => t.Text == "Fluent");
            var onFluent = new Pixel(fluent.LastRect.Left + 20, (fluent.LastRect.Top + fluent.LastRect.Bottom) / 2);
            Simulate.Move(input, onFluent);
            Simulate.Click(input, onFluent);   // flips it on: the title says so
        }

        [Recipe("Sliders", "A Slider sets a value by dragging its thumb, clicking on its track, the wheel or the arrow keys; ValueChanged tells when it changes. Here they shape the curve: SliderStyle presets Modern, Material, Minimal and Bar (with a Step and ticks), and a vertical one. The frequency slider is being dragged.")]
        public static void Sliders(Figure figure)
        {
            Axes2D axes = figure.AddAxes2D(new FigureRect(0, 0, 0.86, 0.56));
            double[] ys = new double[400];
            ScottPlot.Plottables.Signal signal = axes.Plot.Add.Signal(ys, 0.025);
            axes.Plot.Axes.SetLimits(0, 10, -3.2, 3.2);

            var amplitude = new Slider("Amplitude", 0, 3, 2) { Style = SliderStyle.Modern() };
            var frequency = new Slider("Frequency", 0.1, 3, 1) { Style = SliderStyle.Material() };
            var phase = new Slider("Phase", 0, 6.28, 0) { Style = SliderStyle.Minimal() };
            var harmonics = new Slider("Harmonics", 1, 7, 1) { Step = 1, TickCount = 7, Style = SliderStyle.Bar() };
            var offset = new Slider("Offset", -1, 1, 0) { IsVertical = true, Style = SliderStyle.Modern(new Color(22, 163, 74)) };
            Action update = () =>
            {
                for (int i = 0; i < ys.Length; i++)
                {
                    double x = i * 0.025, y = 0;
                    for (int k = 1; k <= (int)harmonics.Value; k += 2) y += Math.Sin(k * (frequency.Value * x + phase.Value)) / k;
                    ys[i] = amplitude.Value * y + offset.Value;
                }
            };
            Slider[] all = { amplitude, frequency, phase, harmonics, offset };
            foreach (Slider slider in all) slider.ValueChanged += (sender, e) => update();
            update();

            for (int i = 0; i < 4; i++) figure.Add(all[i], new FigureRect(0.06, 0.6 + 0.1 * i, 0.8, 0.09));
            figure.Add(offset, new FigureRect(0.88, 0.02, 0.1, 0.54));

            var input = figure.Input;
            Simulate.Move(input, new Pixel(1, 1));   // lays the figure out
            float y0 = (frequency.LastRect.Top + frequency.LastRect.Bottom) / 2;
            input.Process(new LeftMouseDown(new Pixel(frequency.LastRect.Left + 0.45f * frequency.LastRect.Width, y0)));
            input.Process(new MouseMove(new Pixel(frequency.LastRect.Left + 0.62f * frequency.LastRect.Width, y0)));   // still held: dragging
        }

        [Recipe("A drawn context menu", "The context menu is drawn in the figure (DrawsContextMenus, on by default), so it looks the same in every control and its ContextMenuStyle is yours: here the Accent preset. Items can have check marks (FigureMenuItem.Check), shortcuts, separators and submenus (FigureMenuItem.Submenu). The arrow keys move through it, Enter chooses, Escape or a click outside closes it.")]
        public static void DrawnContextMenu(Figure figure)
        {
            Axes2D axes = figure.AddAxes2D();
            var line = axes.Plot.Add.Signal(SampleData.Sin(200, amplitude: 3));
            var input = figure.Input;
            input.ContextMenuStyle = MenuStyle.Accent();
            bool grid = true;
            input.ContextMenuRequested += (sender, menu) =>
            {
                menu.Items.Add(FigureMenuItem.Separator());
                menu.Items.Add(FigureMenuItem.Check("Show grid", grid, on => { grid = on; axes.Plot.Grid.IsVisible = on; }));
                menu.Items.Add(FigureMenuItem.Submenu("Line color",
                    new FigureMenuItem("Blue", () => line.Color = new Color(37, 99, 235)),
                    new FigureMenuItem("Red", () => line.Color = new Color(220, 38, 38)),
                    new FigureMenuItem("Green", () => line.Color = new Color(22, 163, 74))));
                menu.Items.Add(FigureMenuItem.Separator());
                menu.Items.Add(new FigureMenuItem("Copy image", null) { Shortcut = "Ctrl+C" });
                menu.Items.Add(new FigureMenuItem("Delete", null) { Shortcut = "Del", IsEnabled = false });
            };

            Simulate.RightClick(input, new Pixel(200, 140));
            PopupMenu popup = figure.Elements.OfType<PopupMenu>().First();
            Simulate.Move(input, Center(popup.ItemRect("Line color")));   // opens the submenu
            Simulate.Move(input, Center(popup.ItemRect("Red")));
        }

        [Recipe("A menu bar and a dropdown", "MenuBar draws a bar of menus (File, Edit, View...) whose items are FigureMenuItem.Submenu; with a menu open, moving along the bar switches menus. MenuButton is a button that drops a menu down. Both use a MenuStyle; here the View menu is open and the mouse is on Grid.")]
        public static void MenuBarAndDropdown(Figure figure)
        {
            var bar = new MenuBar(
                FigureMenuItem.Submenu("File",
                    new FigureMenuItem("New", null) { Shortcut = "Ctrl+N" },
                    new FigureMenuItem("Open…", null) { Shortcut = "Ctrl+O" },
                    FigureMenuItem.Separator(),
                    FigureMenuItem.Submenu("Export", new FigureMenuItem("PNG", null), new FigureMenuItem("SVG", null), new FigureMenuItem("PDF", null))),
                FigureMenuItem.Submenu("Edit", new FigureMenuItem("Undo", null) { Shortcut = "Ctrl+Z" }, new FigureMenuItem("Redo", null) { Shortcut = "Ctrl+Y", IsEnabled = false }),
                FigureMenuItem.Submenu("View",
                    FigureMenuItem.Check("Grid", true, null),
                    FigureMenuItem.Check("Legend", false, null),
                    FigureMenuItem.Separator(),
                    new FigureMenuItem("Autoscale", null) { Shortcut = "Home" }),
                FigureMenuItem.Submenu("Help", new FigureMenuItem("About", null)));
            figure.Add(bar, new FigureRect(0, 0, 1, 0.075));

            Axes2D axes = figure.AddAxes2D(new FigureRect(0, 0.08, 1, 0.92));
            axes.Plot.Add.Signal(SampleData.Sin(200, amplitude: 3));
            var colormap = new MenuButton("Colormap", new FigureMenuItem("Viridis", null), new FigureMenuItem("Turbo", null), new FigureMenuItem("Gray", null))
            {
                Style = ControlStyle.Accent(),
                MenuStyle = MenuStyle.Accent(),
            };
            figure.Add(colormap, new FigureRect(0.76, 0.12, 0.2, 0.075));

            var input = figure.Input;
            input.Process(new MouseMove(new Pixel(1, 1)));   // lays the figure out
            PopupMenu view = bar.OpenMenu(2);                // what a click on "View" does
            Simulate.Move(input, Center(view.ItemRect("Grid")));
        }

        [Recipe("A settings panel on hover", "HoverPanel is a button (a gear here; also Tune, Menu, Dots, Info, Palette, or a picture of your own) that opens a panel of controls when the mouse comes over it. The panel stays open while the mouse is over the button or the panel, and closes shortly after it leaves; on a touch screen a tap opens it and a tap outside closes it. Add any controls: they are stacked one per row.")]
        public static void SettingsPanel(Figure figure)
        {
            Axes2D axes = figure.AddAxes2D();
            double[] ys = SampleData.Sin(120, amplitude: 2);
            var line = axes.Plot.Add.Signal(ys);
            line.LineWidth = 2;

            var panel = new HoverPanel("Plot settings", PanelIcon.Gear);
            figure.Add(panel, new FigureRect(0.92, 0.02, 0.065, 0.085));
            panel.Add(new ToggleSwitch("Grid", true)).Toggled += (sender, e) => axes.Plot.Grid.IsVisible = ((ToggleSwitch)sender).IsOn;
            panel.Add(new ToggleSwitch("Markers")).Toggled += (sender, e) => line.MarkerSize = ((ToggleSwitch)sender).IsOn ? 6 : 0;
            var width = panel.Add(new Slider("Width", 0.5, 6, 2));
            width.ValueChanged += (sender, e) => line.LineWidth = (float)width.Value;
            var amplitude = panel.Add(new Slider("Amplitude", 0, 4, 2));
            amplitude.ValueChanged += (sender, e) =>
            {
                double[] fresh = SampleData.Sin(120, amplitude: amplitude.Value);
                Array.Copy(fresh, ys, ys.Length);
            };
            panel.Add(new MenuButton("Color",
                new FigureMenuItem("Blue", () => line.Color = new Color(37, 99, 235)),
                new FigureMenuItem("Orange", () => line.Color = new Color(234, 88, 12))));
            panel.Add(new Button("Autoscale") { Style = ControlStyle.Accent() }).Clicked += (sender, e) => axes.Plot.Axes.AutoScale();

            var input = figure.Input;
            Simulate.Move(input, new Pixel(1, 1));                                   // lays the figure out
            Simulate.Move(input, Center(panel.LastRect));                            // over the gear: the panel opens
            Simulate.Move(input, Center(width.LastRect));                            // into the panel: it stays open
        }

        [Recipe("Panel styles", "PanelStyle presets: Dark (here with dark controls, behind a Tune icon, opening up from the bottom) and Glass, translucent so the plot shows through (behind a Palette icon); any color may have alpha. Side says where the panel opens (Auto: toward the middle of the figure). Both are opened from code with Open.")]
        public static void PanelStyles(Figure figure)
        {
            Axes2D axes = figure.AddAxes2D();
            axes.Plot.Add.Signal(SampleData.Sin(200, amplitude: 3));
            axes.Plot.Add.Signal(SampleData.Sin(200, amplitude: 2, phase: Math.PI / 2));

            var dark = new HoverPanel("Display", PanelIcon.Tune) { Style = PanelStyle.Dark(), ButtonStyle = ControlStyle.Dark() };
            figure.Add(dark, new FigureRect(0.03, 0.88, 0.065, 0.09));
            ToggleStyle toggle = ToggleStyle.Ios(new Color(96, 165, 250));
            toggle.LabelColor = new Color(243, 244, 246);
            toggle.TrackOffColor = new Color(75, 85, 99);
            dark.Add(new ToggleSwitch("Legend", true) { Style = toggle });
            dark.Add(new ToggleSwitch("Crosshair") { Style = toggle });
            dark.Add(new Slider("Opacity", 0, 1, 0.8) { Style = SliderStyle.Dark(), ValueFormat = "0%" });

            var glass = new HoverPanel("Colors", PanelIcon.Palette) { Style = PanelStyle.Glass(170) };
            figure.Add(glass, new FigureRect(0.92, 0.02, 0.065, 0.085));
            glass.Add(new ToggleSwitch("Dark theme") { Style = ToggleStyle.Material() });
            glass.Add(new Slider("Hue", 0, 360, 220) { Style = SliderStyle.Material(), ValueFormat = "0°" });
            glass.Add(new Slider("Saturation", 0, 1, 0.6) { Style = SliderStyle.Minimal(), ValueFormat = "0%" });

            Simulate.Move(figure.Input, new Pixel(1, 1));   // lays the figure out
            dark.Open();
            glass.Open();
        }

        [Recipe("Frosted glass", "BackdropBlur in a PanelStyle or a MenuStyle blurs what lies below the panel or the menu, under a translucent fill: frosted glass. The presets Frosted and FrostedDark set both. The plot below is drawn again, blurred, only where the glass is; vector output (SVG, PDF) leaves the blur out. Here a dark frosted panel and a light frosted menu over a heatmap.")]
        public static void FrostedGlass(Figure figure)
        {
            Axes2D axes = figure.AddAxes2D();
            var data = new double[60, 80];
            for (int r = 0; r < 60; r++)
                for (int c = 0; c < 80; c++)
                    data[r, c] = Math.Sin(c / 9.0) * Math.Cos(r / 7.0) + 0.5 * Math.Sin((r + c) / 5.0);
            axes.Plot.Add.Heatmap(data);
            axes.Plot.Axes.Margins(0, 0);

            var panel = new HoverPanel("Layers", PanelIcon.Tune) { Style = PanelStyle.FrostedDark(), ButtonStyle = ControlStyle.Dark() };
            figure.Add(panel, new FigureRect(0.92, 0.02, 0.065, 0.085));
            ToggleStyle toggle = ToggleStyle.Ios();
            toggle.LabelColor = new Color(243, 244, 246);
            toggle.TrackOffColor = new Color(255, 255, 255, 60);
            panel.Add(new ToggleSwitch("Contours", true) { Style = toggle });
            panel.Add(new ToggleSwitch("Colorbar") { Style = toggle });
            panel.Add(new Slider("Opacity", 0, 1, 0.7) { Style = SliderStyle.Dark(), ValueFormat = "0%" });

            Simulate.Move(figure.Input, new Pixel(1, 1));   // lays the figure out
            panel.Open();
            PopupMenu.Show(figure, new[]
            {
                new FigureMenuItem("Autoscale", null) { Shortcut = "Home" },
                FigureMenuItem.Check("Interpolate", true, null),
                FigureMenuItem.Separator(),
                new FigureMenuItem("Save image…", null) { Shortcut = "Ctrl+S" },
            }, new Pixel(70, 160), MenuStyle.Frosted());
        }

        private static Pixel Center(ScottPlot.PixelRect r) { return new Pixel((r.Left + r.Right) / 2, (r.Top + r.Bottom) / 2); }
    }
}
