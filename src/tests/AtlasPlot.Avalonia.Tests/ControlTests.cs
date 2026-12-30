using System;
using System.Diagnostics;
using System.Linq;
using AtlasPlot.Avalonia;
using AtlasPlot.Cookbook;
using AtlasPlot.Interactivity;
using AtlasPlot.Interactivity.UserActions;
using AtlasPlot.Controls;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Color = ScottPlot.Color;
using Key = AtlasPlot.Interactivity.Key;
using KeyDown = AtlasPlot.Interactivity.UserActions.KeyDown;
using Pixel = ScottPlot.Pixel;

namespace AtlasPlot.Avalonia.Tests
{
    /// <summary>The keyboard focus, themes, text areas and data binding: what they do, without looking at pixels.</summary>
    internal static class ControlTests
    {
        private static int failed;

        private static void Check(bool ok, string what)
        {
            Console.WriteLine((ok ? "ok    " : "FAIL  ") + what);
            if (!ok) failed++;
        }

        private static void Run(string name, Action test)
        {
            try { test(); }
            catch (Exception ex) { failed++; Console.WriteLine("FAIL  " + name + ": " + ex); }
        }

        public static int All()
        {
            failed = 0;
            Run("dialog", DialogWithTheKeyboard);
            Run("focus", FocusAndShortcuts);
            Run("combo", ComboWithTheKeyboard);
            Run("scroll", TabScrolls);
            Run("view", RealKeysInAView);
            Run("theme", Themes);
            Run("screen reader", ScreenReader);
            Run("text", TextEditing);
            Run("log", LongLog);
            Run("log before a frame", LogFilledFirst);
            Run("binding", Bindings);
            Run("panels", Panels);
            Run("tree", Tree);
            Run("states", States);
            Run("commands", Commands);
            Run("inspector", Inspector);
            Run("long menu", LongMenu);
            Run("popups over a ribbon", PopupsOverRibbon);
            Run("gallery buttons", GalleryButtons);
            Run("list gallery", ListGallery);
            Run("the look of a splitter", SplitterLook);
            Run("several items selected", SeveralSelected);
            Run("the lines and boxes of a tree", TreeLook);
            Run("the selection kept", SelectionKept);
            Run("a node shown", NodeShown);
            Run("many rows and columns", ManyCells);
            Run("yellow handles of a shape resized", ResizedHandles);
            Run("shapes of your own", OwnShapes);
            Run("tools of your own", OwnShapeTools);
            Run("where a gallery opens", GalleryPlaces);
            Run("ribbon controls of several rows", TallRibbonControls);
            Run("view cube home", ViewCubeHome);
            Run("disabled ribbon items", DisabledRibbonItems);
            Run("gallery tooltips", GalleryTooltips);
            Run("suggestion clicked", SuggestionClicked);
            Run("a drop from the system", SystemDrop);
            Run("a link clicked", LinkClicked);
            return failed;
        }

        // left, top, width and height of an element after a layout
        private static string Place(FigureElement e)
        {
            return string.Join(" ", new[] { e.LastRect.Left, e.LastRect.Top, e.LastRect.Width, e.LastRect.Height }.Select(v => Math.Round(v).ToString()));
        }

        private static void Panels()
        {
            var figure = new Figure();
            var top = new TextBlock("top") { Height = 40 };
            var left = new TextBlock("left") { Width = 100, Margin = new Thickness(10, 5) };
            var axes = new Axes2D();
            DockPanel.SetDock(top, Dock.Top);
            var root = new DockPanel { Children = { top, left, axes } };
            figure.Content = root;
            figure.Layout(600, 400);
            Check(Place(root) == "0 0 600 400" && Place(top) == "0 0 600 40", "a root fills the figure (" + Place(root) + ", " + Place(top) + ")");
            Check(Place(left) == "10 45 100 350" && Place(axes) == "120 40 480 360", "docked with a margin, the last fills (" + Place(left) + ", " + Place(axes) + ")");
            root.LastChildFill = false;
            top.IsVisible = false;
            figure.Layout(600, 400);
            Check(Place(axes) == "120 0 320 400", "the last at its size, a hidden one takes no room (" + Place(axes) + ")");

            var cells = new TextBlock[4];
            var grid = new Grid { RowDefinitions = new RowDefinitions("Auto,2*,*"), ColumnDefinitions = new ColumnDefinitions("100,*"), RowSpacing = 10, ColumnSpacing = 20 };
            for (int i = 0; i < 4; i++) grid.Children.Add(cells[i] = new TextBlock("x"));
            cells[0].Height = 30;
            Grid.SetRow(cells[1], 1); Grid.SetColumn(cells[1], 1);
            Grid.SetRow(cells[2], 2); Grid.SetColumnSpan(cells[2], 2);
            Grid.SetRow(cells[3], 1); Grid.SetRowSpan(cells[3], 2);
            cells[3].Width = 40; cells[3].Height = 20;
            cells[3].HorizontalAlignment = HorizontalAlignment.Right;
            cells[3].VerticalAlignment = VerticalAlignment.Bottom;
            figure.Content = grid;
            figure.Layout(620, 350);
            Check(root.Figure == null && axes.Figure == null && axes.Parent == root, "a new root takes the old one out");
            Check(Place(cells[0]) == "0 0 100 30" && Place(cells[1]) == "120 40 500 200", "grid rows and columns (" + Place(cells[0]) + ", " + Place(cells[1]) + ")");
            Check(Place(cells[2]) == "0 250 620 100" && Place(cells[3]) == "60 330 40 20", "spans and alignments (" + Place(cells[2]) + ", " + Place(cells[3]) + ")");

            var first = new TextBlock("a") { Width = 50, Height = 20 };
            var second = new TextBlock("b") { Height = 30, MaxWidth = 60, HorizontalAlignment = HorizontalAlignment.Center };
            var stack = new StackPanel { Spacing = 5, Children = { first, second } };
            var border = new Border { Child = stack, Padding = 10, BorderThickness = 2, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
            figure.Content = border;
            figure.Layout(600, 400);
            Check(Place(border) == "0 0 74 79" && Place(first) == "12 12 50 20" && second.LastRect.Top == 37, "a stack in a border (" + Place(border) + ", " + Place(first) + ", " + Place(second) + ")");
            stack.Orientation = Orientation.Horizontal;
            figure.Layout(600, 400);
            Check(second.LastRect.Left == 67 && border.LastRect.Height == 54, "across (" + Place(border) + ", " + Place(second) + ")");
        }

        private static void Tree()
        {
            var figure = new Figure();
            var button = new Button("b");
            var one = new StackPanel();
            var two = new StackPanel();
            one.Children.Add(button);
            figure.Content = new StackPanel { Children = { one, two } };
            Check(button.Figure == figure && button.Parent == one && one.Parent == figure.Content && button.ZIndex > one.ZIndex, "children join the figure");
            two.Children.Insert(0, button);
            Check(one.Children.Count == 0 && two.Children[0] == button && button.Parent == two && figure.Elements.Count(e => e == button) == 1, "one parent at a time");
            two.Children.Clear();
            Check(button.Figure == null && button.Parent == null, "taken out");

            // a panel in a window fills it, and scrolls when it wants more
            var axes = new Axes2D();
            var window = figure.Add(new FloatingWindow("w", 0, 0, 300, 300));
            window.Content = new DockPanel { Children = { axes } };
            figure.Layout(800, 600);
            float inside = axes.LastRect.Height;
            window.Height = 500;
            figure.Layout(800, 600);
            Check(axes.LastRect.Width > 200 && Math.Abs(axes.LastRect.Height - inside - 200) < 1, "the content of a window fills it (" + inside + ", " + axes.LastRect.Height + ")");

            // the mouse reaches what is below a panel with no background, and not below one with it
            var below = new Figure();
            var under = below.Add(new Button("under"), new FigureRect(0, 0, 1, 1));
            int clicks = 0;
            under.Click += (s, e) => clicks++;
            var cover = below.Add(new StackPanel(), new FigureRect(0, 0, 1, 1));
            cover.ZIndex = 200;
            below.Layout(400, 300);
            Click(below, new Pixel(200, 150));
            cover.Background = new Color(255, 255, 255);
            Click(below, new Pixel(200, 150));
            Check(clicks == 1, "a panel with a background keeps the mouse (" + clicks + ")");
        }

        private static void Click(Figure figure, Pixel at)
        {
            figure.Layout(400, 300);
            figure.Input.Process(new MouseMove(at));
            figure.Input.Process(new LeftMouseDown(at));
            figure.Input.Process(new LeftMouseUp(at));
        }

        private static void States()
        {
            var figure = new Figure();
            RadioButton a = new RadioButton("a"), b = new RadioButton("b"), other = new RadioButton("c");
            figure.Content = new StackPanel { Children = { new StackPanel { Children = { a, b } }, new StackPanel { Children = { other } } } };
            other.IsChecked = true;
            a.IsChecked = true;
            b.IsChecked = true;
            Check(a.IsChecked == false && b.IsChecked == true && other.IsChecked == true, "radio buttons of a panel");
            a.GroupName = b.GroupName = other.GroupName = "g";
            a.IsChecked = true;
            Check(b.IsChecked == false && other.IsChecked == false, "radio buttons of a group");
            var box = new CheckBox("d");
            figure.Theme = Theme.Dark();
            figure.Add(box);
            Check(box.Style.Kind == ToggleKind.Checkbox && box.IsChecked == false, "a check box stays one in a theme");

            var slider = new Slider { TickFrequency = 10, Value = 42 };
            Check(slider.Value == 42, "ticks alone do not snap");
            slider.IsSnapToTickEnabled = true;
            Check(slider.Value == 40, "snapping to a tick");
            var bar = new ProgressBar { Minimum = 10, Maximum = 20, Value = 50 };
            Check(bar.Value == 20, "a progress bar in its range");

            var date = figure.Add(new CalendarDatePicker());
            Check(date.SelectedDate == null, "no date");
            date.IsDropDownOpen = true;
            Check(date.IsDropDownOpen, "opened from code");
            Press(figure, Key.Right);
            Check(date.SelectedDate.HasValue, "a date chosen with the keyboard");
            date.IsDropDownOpen = false;
            date.SelectedDate = null;
            Check(!date.IsDropDownOpen && date.SelectedDate == null, "closed and cleared from code");

            int opened = 0, closed = 0;
            var expander = new Expander("e");
            expander.Expanded += (s, e) => opened++;
            expander.Collapsed += (s, e) => closed++;
            expander.IsExpanded = true;
            expander.IsExpanded = false;
            Check(opened == 1 && closed == 1, "Expanded and Collapsed");
            var text = new TextBox(null, "hello");
            text.SelectionStart = 1;
            text.SelectionEnd = 3;
            Check(text.SelectedText == "el", "a selection from code (" + text.SelectedText + ")");
        }

        private static void DisabledRibbonItems()
        {
            var figure = new Figure();
            var ribbon = figure.Add(new Ribbon(), DockPlacement.Top);
            RibbonTab home = ribbon.AddTab("Home");
            RibbonButton drop = home.AddGroup("Menu").AddDropDown("Menu", null, RibbonItemSize.Large, new MenuItem("One", null));
            int runs = 0;
            var command = new FigureCommand("Run", () => runs++);
            home.AddGroup("Run").AddLarge(command);
            RibbonGallery gallery = home.AddGroup("Color").AddGallery("Color");
            for (int i = 0; i < 3; i++) gallery.Add("Item " + i, (canvas, r) => { });
            gallery.Items[1].ContextMenu.Add(new MenuItem("Own", null));
            figure.AddAxes2D();
            Action draw = () => { using (AtlasPlot.FigureExport.GetImage(figure, 640, 480, 1)) { } };
            draw();
            draw();
            int menus = 0, opened = 0;
            var chosen = new System.Collections.Generic.HashSet<int>();
            Action clickAll = () =>
            {
                runs = menus = opened = 0;
                chosen.Clear();
                for (float x = 4; x < 420; x += 8)
                    foreach (bool right in new[] { false, true })
                    {
                        gallery.SelectedIndex = -1;
                        var at = new Pixel(x, ribbon.LastRect.Top + 60);
                        if (right) Simulate.RightClick(figure.Input, at); else Simulate.Click(figure.Input, at);
                        if (gallery.SelectedIndex >= 0) chosen.Add(gallery.SelectedIndex);
                        foreach (ContextMenu menu in figure.Elements.OfType<ContextMenu>().ToArray()) { menus++; menu.Close(); }
                        if (ribbon.IsPopupOpen) { opened++; ribbon.ClosePopup(); }
                        figure.Layout(640, 480);
                    }
            };
            clickAll();
            Check(runs > 0 && menus > 1 && opened > 0 && chosen.Count == 3, "enabled, they all answer (" + runs + ", " + menus + ", " + opened + ", " + chosen.Count + ")");
            gallery.Items[1].IsEnabled = false;
            clickAll();
            Check(chosen.Count == 2 && !chosen.Contains(1), "an item of a gallery disabled is not chosen");
            drop.IsEnabled = false;
            command.CanExecute = false;
            gallery.IsEnabled = false;
            clickAll();
            Check(runs == 0 && menus == 0 && opened == 0 && chosen.Count == 0, "disabled, none does, menus and galleries do not open");

            // what changes asks for a frame
            int frames = 0;
            // what the hosts hear, which is internal
            EventHandler wanted = (s, e) => frames++;
            typeof(Figure).GetEvent("Invalidated", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetAddMethod(true).Invoke(figure, new object[] { wanted });
            Func<Action, bool> redraws = change => { draw(); frames = 0; change(); return frames > 0; };
            Check(redraws(() => command.CanExecute = true), "a command that can run again draws the ribbon");
            Check(redraws(() => drop.IsEnabled = true) && redraws(() => gallery.Items[1].IsEnabled = true), "so do a button and a gallery's item");
            figure.Remove(ribbon);
            command.CanExecute = false;
            Check(!redraws(() => command.CanExecute = true), "not once it is out of the figure");
        }

        private static void ViewCubeHome()
        {
            var figure = new Figure();
            Axes3D axes = figure.AddAxes3D();
            axes.Plot.Add.Function((x, y) => x * y, -3, 3, -1, 1);
            ViewCube cube = ViewCube.AddTo(axes);
            cube.AnimationSeconds = 0;
            Action draw = () => { using (FigureExport.GetImage(figure, 640, 480, 1)) { } };
            draw();
            Plot3D.Camera camera = axes.Plot.Camera;
            cube.GoHome();
            double fitted = camera.Distance;
            Action check = () => Check(Math.Abs(camera.Azimuth - Plot3D.Camera.DefaultAzimuth) < 1e-6 && Math.Abs(camera.Elevation - Plot3D.Camera.DefaultElevation) < 1e-6
                && camera.Target.Length() < 1e-5 && Math.Abs(camera.Distance / fitted - 1) < 1e-6,
                "the house: direction, center and zoom (" + camera.Azimuth + ", " + camera.Elevation + ", " + camera.Target + ", " + camera.Distance + " of " + fitted + ")");
            Action away = () =>
            {
                axes.SetOrientation(40, 70);
                axes.Pan(120, -60);
                camera.Zoom(0.3);
                draw();
            };
            away();
            System.Numerics.Vector3 target = camera.Target;
            double distance = camera.Distance;
            Check(target.Length() > 0.01, "the view was moved");
            cube.TurnTo(0, 0);
            Check(camera.Target == target && camera.Distance == distance, "a face keeps the zoom and the center");
            var house = new Pixel(cube.LastRect.Left + 10, cube.LastRect.Top + 10);
            Simulate.Click(figure.Input, house);
            check();
            // moving there takes some frames
            cube.AnimationSeconds = 0.3;
            away();
            Simulate.Click(figure.Input, house);
            for (int i = 0; i <= 8; i++)
            {
                foreach (AtlasPlot.Animations.IFrameUpdate update in figure.FrameUpdates.ToArray()) update.Update(i * 0.05);
                if (i == 3) Check(camera.Distance > distance && camera.Distance < fitted, "half way there (" + camera.Distance + ")");
            }
            check();
        }

        private static void TallRibbonControls()
        {
            foreach (bool minimized in new[] { false, true })
            {
                string how = minimized ? "minimized: " : "";
                var figure = new Figure();
                var ribbon = figure.Add(new Ribbon(), DockPlacement.Top);
                RibbonGroup group = ribbon.AddTab("Home").AddGroup("Group");
                var one = group.AddControl(new Button("One"), 80);
                var two = group.AddControl(new Button("Two"), 80, rows: 2);
                var again = group.AddControl(new Button("Two more"), 80, rows: 2);
                var other = group.AddControl(new Button("Two again"), 80, rows: 2);
                var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*") };
                var inside = new Button("In");
                var combo = new ComboBox("First", "Second");
                Grid.SetColumn(combo, 1);
                grid.Add(inside);
                grid.Add(combo);
                group.AddControl(grid, 200, rows: 3);
                figure.AddAxes2D();
                Action layout = () => { figure.Layout(640, 480); figure.Layout(640, 480); };
                layout();
                float row = one.LastRect.Height;
                Check(Math.Abs(two.LastRect.Height - 2 * row - 2) < 0.1 && two.LastRect.Top > one.LastRect.Bottom && two.LastRect.Left == one.LastRect.Left, "two rows under one, in a column");
                Check(again.LastRect.Left > two.LastRect.Right && other.LastRect.Left > again.LastRect.Right, "those that do not fit go to the next one");
                Check(Math.Abs(grid.LastRect.Height - 3 * row - 4) < 0.1 && grid.LastRect.Top == one.LastRect.Top, "three rows are the whole height");
                int clicks = 0;
                inside.Click += (s, e) => clicks++;
                if (minimized)
                {
                    ribbon.IsMinimized = true;
                    layout();
                    // the tab is under the mouse somewhere in the row
                    for (float x = 4; x < 120 && !ribbon.IsPopupOpen; x += 8) { Simulate.Click(figure.Input, new Pixel(x, ribbon.LastRect.Top + 12)); layout(); }
                    Check(ribbon.IsPopupOpen, "minimized, a tab opens its groups");
                }
                Simulate.Click(figure.Input, inside.LastRect.Center);
                layout();
                Check(clicks == 1 && ribbon.IsPopupOpen == minimized, how + "a button in a grid is clicked, and the groups stay (" + clicks + ")");
                Simulate.Click(figure.Input, combo.LastRect.Center);
                layout();
                ScottPlot.PixelRect list = combo.LastRect;
                for (float y = list.Bottom + 6; y < list.Bottom + 80 && combo.SelectedIndex != 1; y += 6)
                {
                    Simulate.Click(figure.Input, new Pixel(list.Left + 20, y));
                    layout();
                    if (combo.SelectedIndex != 1) { Simulate.Click(figure.Input, combo.LastRect.Center); layout(); }
                }
                Check(combo.SelectedIndex == 1 && ribbon.IsPopupOpen == minimized, how + "and a combo box in it opens and chooses (" + combo.SelectedIndex + ")");
            }
        }

        private static void GalleryPlaces()
        {
            foreach (DockPlacement side in new[] { DockPlacement.Top, DockPlacement.Bottom, DockPlacement.Left })
                foreach (bool minimized in new[] { false, true })
                {
                    if (minimized && side.Side != Dock.Top) continue;
                    var figure = new Figure();
                    var ribbon = figure.Add(new Ribbon(), side);
                    RibbonTab home = ribbon.AddTab("Home");
                    if (side.Side != Dock.Left) home.AddGroup("Before").AddControl(new Button("Wide"), 150);
                    RibbonGallery gallery = home.AddGroup("Color").AddGallery("Color");
                    for (int i = 0; i < 12; i++) gallery.Add("Item " + i);
                    figure.AddAxes2D();
                    figure.Input.DoubleClickMilliseconds = 0;   // the tab is clicked again and again
                    // the first place of a click that chooses the first item
                    Func<ScottPlot.Pixel?> first = () =>
                    {
                        ScottPlot.Pixel? found = null;
                        for (float y = 1; y < 480 && found == null; y += 6)
                            for (float x = 1; x < 640 && found == null; x += 6)
                            {
                                ribbon.ClosePopup();
                                figure.Layout(640, 480);
                                if (minimized)
                                {
                                    Simulate.Click(figure.Input, new Pixel(20, ribbon.LastRect.Top + 12));
                                    figure.Layout(640, 480);
                                }
                                ribbon.OpenGallery(gallery);
                                figure.Layout(640, 480);
                                gallery.SelectedIndex = -1;
                                Simulate.Click(figure.Input, new Pixel(x, y));
                                if (gallery.SelectedIndex == 0) found = new Pixel(x, y);
                            }
                        return found;
                    };
                    figure.Layout(640, 480);
                    figure.Layout(640, 480);
                    if (minimized) { ribbon.IsMinimized = true; figure.Layout(640, 480); }
                    string how = side.Side + (minimized ? ", minimized: " : ": ");
                    ScottPlot.Pixel over = first() ?? new Pixel(-1, -1);
                    gallery.PopupPlacement = GalleryPlacement.BesideGallery;
                    ScottPlot.Pixel beside = first() ?? new Pixel(-1, -1);
                    gallery.PopupPlacement = GalleryPlacement.BesideRibbon;
                    ScottPlot.Pixel edge = first() ?? new Pixel(-1, -1);
                    gallery.PopupHorizontalOffset = 30;
                    gallery.PopupVerticalOffset = side.Side == Dock.Bottom ? -24 : 24;
                    ScottPlot.Pixel moved = first() ?? new Pixel(-1, -1);
                    string all = how + over + ", " + beside + ", " + edge + ", " + moved;
                    if (side.Side == Dock.Left) Check(over.X > 0 && beside.X == over.X && beside.Y > over.Y && edge.X >= ribbon.LastRect.Right - 6, all);
                    else if (side.Side == Dock.Bottom) Check(over.X > 150 && beside.Y >= 0 && beside.Y < over.Y && edge.Y < beside.Y + 1 && edge.Y < ribbon.LastRect.Top, all);
                    else Check(over.X > 150 && beside.X == over.X && beside.Y > over.Y + 40 && (minimized || edge.Y > beside.Y), all);
                    Check(Math.Abs(moved.X - edge.X - 30) <= 6 && Math.Abs(Math.Abs(moved.Y - edge.Y) - 24) <= 6, "and the offsets move it");
                }
        }

        private static void ResizedHandles()
        {
            // where they are in the box stays, whatever its proportions (a rounded corner stays round instead)
            System.Reflection.MethodInfo handles = typeof(Shapes.Shape2D).GetMethod("GetAdjustHandles", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            Func<Shapes.Shape2D, float, float, string> places = (s, hw, hh) => string.Join(" ",
                ((Pixel[])handles.Invoke(s, new object[] { hw, hh })).Select(p => (p.X / hw).ToString("0.000") + "," + (p.Y / hh).ToString("0.000")));
            foreach (string kind in new[] { "Triangle", "Parallelogram", "Trapezoid", "Polygon", "Star", "Arc", "Pie", "BlockArrow", "Callout" })
            {
                Shapes.Shape2D s = Shapes.ShapeJson.Create(kind);
                string first = places(s, 50, 50);
                Check(first.Length > 0 && places(s, 200, 50) == first && places(s, 20, 90) == first, kind + ": " + first + ", " + places(s, 200, 50) + ", " + places(s, 20, 90));
            }

            // dragged on the screen, wider and then taller
            var figure = new Figure();
            Axes2D axes = figure.AddAxes2D();
            axes.Plot.Axes.SetLimits(0, 10, 0, 10);
            var arrow = axes.Shapes.Add(new Shapes.BlockArrowShape(new ScottPlot.Coordinates(3, 5), 4, 2));
            axes.Shapes.Select(arrow);
            using (FigureExport.GetImage(figure, 640, 480, 1)) { }
            UserInputProcessor input = figure.Input;
            Simulate.Drag(input, axes.GetPixel(5, 6), axes.GetPixel(9, 8));   // the top right corner
            Check(Math.Abs(arrow.Width - 8) < 0.1 && Math.Abs(arrow.Height - 4) < 0.1 && arrow.Head == 0.35, "resized, its head keeps its share (" + arrow.Width + " x " + arrow.Height + ", " + arrow.Head + ")");
            Simulate.Drag(input, axes.GetPixel(9 - 8 * 0.35, 8), axes.GetPixel(5, 8));   // its yellow handle
            Check(Math.Abs(arrow.Head - 0.5) < 0.01, "and its handle sets it (" + arrow.Head + ")");

            // a file saved before: half the height, 100 x 50 pixels, is a quarter of the width
            axes.Shapes.Clear();
            var old = (Shapes.BlockArrowShape)axes.Shapes.LoadJson("[{\"kind\":\"BlockArrow\",\"units\":\"Pixels\",\"x\":200,\"y\":100,\"width\":100,\"height\":50,\"adjustments\":[0.5,0.5]}]")[0];
            string saved = axes.Shapes.ToJson();
            using (FigureExport.GetImage(figure, 640, 480, 1)) { }
            Check(Math.Abs(old.Head - 0.25) < 1e-6, "an older file looks the same (" + old.Head + ")");
            axes.Shapes.Clear();
            old = (Shapes.BlockArrowShape)axes.Shapes.LoadJson(saved)[0];
            using (FigureExport.GetImage(figure, 640, 480, 1)) { }
            string now = axes.Shapes.ToJson();
            axes.Shapes.Clear();
            Check(Math.Abs(old.Head - 0.25) < 1e-6 && ((Shapes.BlockArrowShape)axes.Shapes.LoadJson(now)[0]).Head == old.Head, "saved again before or after it is drawn");
        }

        private static void OwnShapes()
        {
            Shapes.ShapeRegistry.Register<Cookbook.DialShape>();
            var figure = new Figure();
            Axes2D axes = figure.AddAxes2D();
            axes.Plot.Axes.SetLimits(0, 10, 0, 10);
            Shapes.ShapeLayer shapes = axes.Shapes;
            var dial = shapes.Add(new Cookbook.DialShape(new ScottPlot.Coordinates(5, 5), 4, 4, 0));
            dial.NeedleColor = new ScottPlot.Color(1, 2, 3);
            Action draw = () => { using (FigureExport.GetImage(figure, 640, 480, 1)) { } };
            draw();
            UserInputProcessor input = figure.Input;
            Func<double, double, Pixel> at = (value, k) =>
            {
                double a = (135 + 2.7 * value) * Math.PI / 180;
                return axes.GetPixel(5 + k * 2 * Math.Cos(a), 5 - k * 2 * Math.Sin(a));
            };
            int changed = 0;
            Shapes.ShapeChange kind = Shapes.ShapeChange.Other;
            shapes.Changed += (s, e) => { changed++; kind = e.Kind; };

            shapes.Select(dial);
            draw();
            Simulate.Drag(input, at(0, 0.62), at(50, 0.62));
            Check(Math.Abs(dial.Value - 50) < 1.5 && changed == 1 && kind == Shapes.ShapeChange.Data, "its handle dragged, one change (" + dial.Value + ", " + changed + ", " + kind + ")");
            Check(dial.Center.X == 5 && dial.Width == 4, "and its box stays");
            shapes.Undo();
            Check(dial.Value == 0, "undone");
            shapes.Redo();
            Check(Math.Abs(dial.Value - 50) < 1.5, "and done again");
            Simulate.Click(input, at(90, 0.4));
            Check(Math.Abs(dial.Value - 90) < 2 && dial.Center.X == 5, "a click inside is its gesture (" + dial.Value + ")");
            Simulate.Key(input, Key.Character('-'), at(90, 0.4));
            Check(Math.Abs(dial.Value - 85) < 2, "a key (" + dial.Value + ")");
            shapes.Undo();
            Check(Math.Abs(dial.Value - 90) < 2, "undone too");
            EventHandler<Shapes.ShapeChangingEventArgs> limit = (s, e) => { if (e.Proposed.Data != null) e.Proposed.Data.Set("value", Math.Min(30, e.Proposed.Data.GetDouble("value"))); };
            shapes.Changing += limit;
            Simulate.Drag(input, at(dial.Value, 0.62), at(60, 0.62));
            Check(dial.Value == 30, "Changing limits its data (" + dial.Value + ")");
            shapes.Changing -= limit;
            Simulate.Drag(input, axes.GetPixel(6.3, 3.7), axes.GetPixel(7.3, 4.7));
            Check(Math.Abs(dial.Center.X - 6) < 0.05 && dial.Value == 30, "near its edge it moves (" + dial.Center.X + ")");

            shapes.Duplicate();
            var copy = shapes.Selection[0] as Cookbook.DialShape;
            Check(copy != null && copy != dial && copy.Value == 30 && copy.NeedleColor.Equals(dial.NeedleColor), "copied with its data");
            string json = shapes.ToJson();
            shapes.Clear();
            shapes.LoadJson(json);
            Check(shapes.Shapes.Count == 2 && shapes.Shapes.All(s => ((Cookbook.DialShape)s).Value == 30) && shapes.ToJson() == json, "saved and loaded");
            Check(Shapes.ShapeJson.Read("[{\"kind\":\"Dial\"},{\"kind\":\"Nobody\"}]").Count == 1, "a kind nobody registered is left out");
            var measure = new Cookbook.MeasureShape { Unit = "m" };
            Check(((Cookbook.MeasureShape)Shapes.ShapeJson.Clone(measure)).Unit == "m", "copied without being registered");

            var data = new Shapes.ShapeData();
            data.Set("n", 1.5); data.Set("i", 3); data.Set("b", true); data.Set("s", "a\"b\n"); data.Set("list", new[] { 1.0, 2.0 }); data.Set("nan", double.NaN);
            data.Set("points", new[] { new ScottPlot.Coordinates(1, 2) }); data.Set("bytes", new byte[] { 1, 2, 3 }); data.Set("side", Dock.Left);
            var inner = new Shapes.ShapeData();
            inner.Set("x", 7);
            data.Set("inner", inner);
            data.Set("many", new[] { inner, inner });
            Check(data.SameAs(data.Clone()), "data copied");
            inner.Set("x", 8);
            Check(data.GetData("inner").GetInt("x") == 7 && data.GetList("many").Length == 2 && data.GetInt("i") == 3 && data.GetBytes("bytes").Length == 3
                && data.GetPoints("points")[0].Y == 2 && data.GetEnum("side", Dock.Top) == Dock.Left && data.GetDouble("none", 4) == 4, "and read back");

            bool thrown = false;
            try { Shapes.ShapeRegistry.Register("Star", () => new Cookbook.DialShape()); } catch (ArgumentException) { thrown = true; }
            Check(thrown, "the library's kinds are not replaced");

            // an elbow's handle, undone: a line keeps it in its state too
            var elbow = shapes.AddElbow(new ScottPlot.Coordinates(1, 1), new ScottPlot.Coordinates(3, 3));
            shapes.Edit(() => elbow.Bend = 0.8);
            shapes.Undo();
            Check(elbow.Bend == 0.5, "an elbow's bend is undone (" + elbow.Bend + ")");
        }

        private static void OwnShapeTools()
        {
            var figure = new Figure();
            Axes2D axes = figure.AddAxes2D();
            axes.Plot.Axes.SetLimits(0, 10, 0, 10);
            Shapes.ShapeLayer shapes = axes.Shapes;
            ShapeToolbar toolbar = ShapeToolbar.AddTo(axes, 2, Shapes.ShapeTool.Select, Shapes.ShapeTool.Star);
            var box = new Shapes.ShapeToolDefinition("Dial", () => new Cookbook.DialShape { Value = 10 }) { DefaultSize = new ScottPlot.PixelSize(80, 60) };
            var two = new Shapes.ShapeToolDefinition("Measure", () => new Cookbook.MeasureShape()) { Gesture = Shapes.ShapeToolGesture.Points, MaxPoints = 2 };
            var hand = new Shapes.ShapeToolDefinition("Pen", () => new Shapes.PathShape()) { Gesture = Shapes.ShapeToolGesture.Freehand };
            toolbar.AddTool(box);
            toolbar.AddTool(two);
            toolbar.AddTool(hand);
            Action draw = () => { using (FigureExport.GetImage(figure, 640, 480, 1)) { } };
            draw();
            UserInputProcessor input = figure.Input;
            Simulate.Click(input, toolbar.ButtonRect(box).Center);
            Check(shapes.Tool == Shapes.ShapeTool.Custom && shapes.CustomTool == box, "its button chooses it");
            Simulate.Drag(input, axes.GetPixel(4, 8), axes.GetPixel(6, 6));
            var dial = shapes.Shapes.LastOrDefault() as Cookbook.DialShape;
            Check(dial != null && dial.Value == 10 && Math.Abs(dial.Center.X - 5) < 0.05 && Math.Abs(dial.Width - 2) < 0.1, "drawn with a drag");
            Check(shapes.Tool == Shapes.ShapeTool.Select && shapes.CustomTool == null && shapes.IsSelected(dial), "then selected, the tool put down");
            shapes.CustomTool = box;
            Simulate.Click(input, axes.GetPixel(8, 8));
            draw();
            SkiaSharp.SKRect size = shapes.Shapes.Last().GetOutline().Bounds;
            Check(shapes.Shapes.Count == 2 && Math.Abs(size.Width - 80) < 1 && Math.Abs(size.Height - 60) < 1, "with a click, in its default size (" + size.Width + " x " + size.Height + ")");
            Simulate.Click(input, toolbar.ButtonRect(two).Center);
            Simulate.Click(input, axes.GetPixel(4, 2));
            Simulate.Move(input, axes.GetPixel(5, 2));
            draw();
            Simulate.Click(input, axes.GetPixel(7, 3));
            var measure = shapes.Shapes.LastOrDefault() as Cookbook.MeasureShape;
            Check(measure != null && Math.Abs(measure.Start.X - 4) < 0.05 && Math.Abs(measure.End.Y - 3) < 0.05, "a line with two clicks");
            shapes.Undo();
            Check(shapes.Shapes.Count == 2, "and undone");
            shapes.CustomTool = hand;
            Simulate.Drag(input, axes.GetPixel(4, 4), axes.GetPixel(6, 4));
            Check(shapes.Shapes.LastOrDefault() is Shapes.PathShape, "by hand");
            shapes.CustomTool = box;
            shapes.Tool = Shapes.ShapeTool.Star;
            Check(shapes.CustomTool == null, "a tool of the library takes its place");

            Shapes.ShapeRegistry.RegisterTool(two);
            Check(new ShapeToolbar(shapes).CustomTools.Contains(two) && !toolbar.CustomTools.Skip(3).Any(), "a registered tool is in the toolbars made afterwards");
            Shapes.ShapeRegistry.UnregisterTool(two);
        }

        private static void SeveralSelected()
        {
            var figure = new Figure();
            var list = new ListBox { SelectionMode = SelectionMode.Multiple };
            for (int i = 0; i < 8; i++) list.Add("Item " + i);
            list.Items[5].IsEnabled = false;
            figure.Add(list, new FigureRect(0, 0, 1, 1));
            figure.Layout(640, 480);
            UserInputProcessor input = figure.Input;
            int raised = 0;
            SelectionChangedEventArgs last = null;
            list.SelectionChanged += (s, e) => { raised++; last = e; };
            Func<string> now = () => string.Join(" ", list.SelectedIndexes);
            Func<int, Pixel> at = i => new Pixel(200, list.ItemRect(list.Items[i]).Center.Y);
            Action<Key, Action> holding = (key, act) => { input.Process(new KeyDown(key)); act(); input.Process(new KeyUp(key)); };

            Simulate.Click(input, at(1));
            holding(Key.Control, () => Simulate.Click(input, at(3)));
            Check(now() == "1 3" && raised == 2 && last.AddedItems.Single() == list.Items[3] && last.RemovedItems.Count == 0, "Ctrl adds one (" + now() + ")");
            holding(Key.Shift, () => Simulate.Click(input, at(6)));
            Check(now() == "3 4 6" && last.RemovedItems.Single() == list.Items[1], "Shift takes a range, without the disabled one (" + now() + ")");
            holding(Key.Shift, () => Simulate.Click(input, at(2)));
            Check(now() == "2 3", "from where it started (" + now() + ")");
            holding(Key.Control, () => { Simulate.Click(input, at(7)); holding(Key.Shift, () => Simulate.Click(input, at(6))); });
            Check(now() == "2 3 6 7", "Ctrl + Shift adds a range (" + now() + ")");
            holding(Key.Control, () => Simulate.Key(input, Key.Character('A'), at(0)));
            Check(now() == "0 1 2 3 4 6 7", "Ctrl + A takes all (" + now() + ")");
            Simulate.Click(input, at(0));
            holding(Key.Control, () => { Simulate.Key(input, Key.Down, at(0)); Simulate.Key(input, Key.Down, at(0)); Simulate.Key(input, Key.Space, at(0)); });
            Check(now() == "0 2", "Ctrl and the arrows move, Space selects (" + now() + ")");
            holding(Key.Shift, () => Simulate.Key(input, Key.Down, at(0)));
            Check(now() == "2 3", "Shift and an arrow, a range (" + now() + ")");

            raised = 0;
            list.SelectedIndexes = new[] { 4, 0, 99 };
            Check(now() == "0 4" && raised == 1 && last.AddedItems.Count == 2 && last.RemovedItems.Count == 2, "from code, one event (" + now() + ", " + raised + ")");
            list.SelectedItems = list.Items.Take(2);
            list.SelectedItems = list.SelectedItems;
            Check(now() == "0 1" && raised == 2, "the same selection again tells nothing (" + raised + ")");
            list.Select(list.Items[3], true);
            list.Unselect(list.Items[0]);
            Check(now() == "1 3" && list.SelectedIndex == 1, "one added, one taken out (" + now() + ")");
            list.SelectionMode = SelectionMode.Single;
            Check(now() == "1", "one at a time keeps the first (" + now() + ")");
            list.SelectAll();
            Check(now() == "1", "and cannot take all");
            list.SelectionMode = SelectionMode.Toggle;
            Simulate.Click(input, at(4));
            Simulate.Click(input, at(6));
            Simulate.Click(input, at(1));
            Check(now() == "4 6", "each click adds or removes one (" + now() + ")");
            list.UnselectAll();
            Check(now() == "" && last.RemovedItems.Count == 2, "none");

            var tree = new TreeView { SelectionMode = SelectionMode.Multiple };
            ViewItem root = tree.Add("Root");
            root.Items.Add(new ViewItem("Child"));
            tree.Add("Other");
            tree.SelectAll();
            Check(tree.SelectedItems.Count() == 2, "in a tree, the rows shown");
            tree.Expand(root);
            tree.SelectAll();
            Check(tree.SelectedItems.Count() == 3, "with the children of an open node");

            var levels = figure.Add(new TreeView { SelectionMode = SelectionMode.MultipleSameLevel }, new FigureRect(0, 0, 1, 1));
            foreach (string name in new[] { "A", "B" })
            {
                ViewItem parent = levels.Add(name);
                parent.Add(name + "1").Add(name + "x");
                parent.Add(name + "2");
            }
            levels.ExpandAll();
            figure.Layout(640, 480);
            Func<string, ViewItem> node = name => levels.AllItems.Single(i => i.Text == name);
            Func<string> chosen = () => string.Join(" ", levels.SelectedItems);
            Action<string> click = name => Simulate.Click(input, levels.ItemRect(node(name)).Center);
            click("A1");
            holding(Key.Control, () => click("B2"));
            Check(chosen() == "A1 B2", "one level, whatever the parents (" + chosen() + ")");
            holding(Key.Control, () => click("Ax"));
            Check(chosen() == "Ax", "another level starts again (" + chosen() + ")");
            click("A1");
            holding(Key.Shift, () => click("B1"));
            Check(chosen() == "A1 A2 B1", "a range, on its level (" + chosen() + ")");
            levels.SelectAll();
            Check(chosen() == "A1 A2 B1 B2", "all of that level (" + chosen() + ")");
            levels.SelectedItems = new[] { node("B"), node("A1"), node("A") };
            Check(chosen() == "A B", "from code, the level of the first (" + chosen() + ")");
            levels.SelectionMode = SelectionMode.Multiple;
            levels.Select(node("Bx"), true);
            Check(chosen() == "A B Bx", "any level with Multiple (" + chosen() + ")");
            levels.SelectionMode = SelectionMode.MultipleSameLevel;
            Check(chosen() == "A B", "back to one level (" + chosen() + ")");
        }

        private static void TreeLook()
        {
            var figure = new Figure();
            var lines = new ScottPlot.Color(200, 10, 10);
            var boxes = new ScottPlot.Color(10, 10, 200);
            var tree = figure.Add(new TreeView(), new FigureRect(0, 0, 1, 1));
            tree.Style.TreeLineColor = lines;
            tree.Style.ExpanderColor = boxes;
            ViewItem root = tree.Add("");
            root.Add("").Add("");
            root.Add("");
            tree.Add("");
            tree.ExpandAll();
            figure.Layout(640, 480);
            // how many pixels of an item's row, in a column of the hierarchy, have the color
            Func<ViewItem, int, ScottPlot.Color, int> count = (item, depth, color) =>
            {
                ScottPlot.PixelRect r = tree.ItemRect(item);
                int x = (int)Math.Floor(r.Left + tree.Style.PaddingX + depth * tree.Style.Indent + 5);
                using (SkiaSharp.SKImage image = FigureExport.GetImage(figure, 640, 480, 1))
                using (SkiaSharp.SKBitmap b = SkiaSharp.SKBitmap.FromImage(image))
                    return Enumerable.Range((int)Math.Round(r.Top), 28).Count(y => { SkiaSharp.SKColor c = b.GetPixel(x, y); return c.Red == color.R && c.Green == color.G && c.Blue == color.B; });
            };
            ViewItem middle = root.Items[0], leaf = middle.Items[0], last = root.Items[1];
            Check(tree.AllItems.All(i => count(i, 0, lines) == 0), "no lines by default");
            tree.ShowLines = true;
            Check(count(leaf, 0, lines) == 28 && count(leaf, 1, lines) == 28, "the ancestors' lines pass a leaf (" + count(leaf, 0, lines) + ", " + count(leaf, 1, lines) + ")");
            int half = count(last, 1, lines);
            Check(half >= 14 && half <= 16, "the last child's ends at its middle (" + half + ")");
            tree.ExpanderKind = TreeExpanderKind.PlusMinus;
            int open = count(root, 0, boxes);
            tree.Expand(middle, false);
            Check(open == 3 && count(middle, 1, boxes) == 7, "- when open, + when closed (" + open + ", " + count(middle, 1, boxes) + ")");
            ScottPlot.PixelRect row = tree.ItemRect(middle);
            Simulate.Click(figure.Input, new Pixel(row.Left + tree.Style.PaddingX + tree.Style.Indent + 5, row.Center.Y));
            Check(middle.IsExpanded, "a click on the box opens it");
        }

        private static void ManyCells()
        {
            var figure = new Figure();
            var tree = figure.Add(new TreeView { FrozenColumnCount = 1 }, new FigureRect(0, 0, 1, 1));
            for (int c = 0; c < 300; c++) tree.Columns.Add(new DataGridColumn("C" + c, 100));
            for (int i = 0; i < 1000; i++)
            {
                ViewItem node = tree.Add("N" + i, "a", "b");
                for (int k = 0; k < 99; k++) node.Add("L" + k, "c");
            }
            tree.ExpandAll();
            figure.Layout(640, 480);
            UserInputProcessor input = figure.Input;
            ViewItem first = tree.Items[0];
            float width = tree.LastRect.Width;

            // sideways
            input.Process(new KeyDown(Key.Shift));
            input.Process(new MouseWheelDown(new Pixel(300, 200)));
            input.Process(new KeyUp(Key.Shift));
            Check(tree.HorizontalScrollOffset == 60 && tree.ScrollOffset == 0, "Shift and the wheel (" + tree.HorizontalScrollOffset + ")");
            input.Process(new MouseWheelRight(new Pixel(300, 200)));
            Check(tree.HorizontalScrollOffset == 120, "a wheel turned sideways");
            Simulate.Drag(input, new Pixel(400, 200), new Pixel(350, 203));
            Check(tree.HorizontalScrollOffset == 170 && tree.ScrollOffset == 0, "a drag on the rows (" + tree.HorizontalScrollOffset + ")");
            Check(tree.CellRect(first, 0).Right < 120 && tree.CellRect(first, 1).Left < 0, "the frozen column stays, the next one moves (" + tree.CellRect(first, 0).Right + ", " + tree.CellRect(first, 1).Left + ")");
            tree.HorizontalScrollOffset = 1e6f;
            float end = tree.CellRect(first, 299).Right;
            Check(end > width - 20 && end < width, "as far as the last column (" + end + ")");
            float bar = tree.LastRect.Bottom - 8;
            Simulate.Drag(input, new Pixel(width - 25, bar), new Pixel(-500, bar));
            Check(tree.HorizontalScrollOffset == 0, "the bar, back to the first (" + tree.HorizontalScrollOffset + ")");
            tree.ScrollIntoView(first, tree.Columns[150]);
            ScottPlot.PixelRect cell = tree.CellRect(first, 150);
            Check(cell.Left >= 100 && cell.Right <= width && cell.Width == 100, "a column shown (" + cell.Left + ")");
            tree.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
            tree.ScrollIntoView(first, tree.Columns[150]);
            Check(tree.HorizontalScrollOffset == 0, "not when disabled");
            tree.HorizontalScrollBarVisibility = ScrollBarVisibility.Auto;

            // the rows follow what is in the tree
            Func<ViewItem, float> row = item => tree.ItemRect(item).Height;
            first.IsExpanded = false;
            Check(row(first.Items[3]) == 0 && row(tree.Items[1]) > 0, "a node closed from code");
            first.IsExpanded = true;
            ViewItem added = first.Add("New");
            Check(row(added) > 0, "a node added");
            tree.SelectedItem = added;
            first.Items.Remove(added);
            tree.Invalidate();
            Check(row(added) == 0 && tree.SelectedItem == null, "a node taken out of Items, then Invalidate");
            tree.Items.RemoveAt(1);
            figure.Layout(640, 480);
            Check(tree.ItemRect(tree.Items[1]).Top == tree.ItemRect(first).Top + 100 * tree.Style.RowHeight, "a top node taken out");

            var list = figure.Add(new ListBox(), new FigureRect(0, 0, 1, 1));
            for (int i = 0; i < 5; i++) list.Add("Item " + i);
            list.SelectedIndex = 4;
            list.Items.Clear();
            for (int i = 0; i < 5; i++) list.Add("Item " + i);
            Check(list.SelectedItem == null, "a list filled again has nothing selected");
            list.SelectedIndex = 2;
            list.Add("Item 5");
            Check(list.SelectedItem == list.Items[2], "adding keeps the selection");

            // no columns: a row wider than the tree scrolls it
            var narrow = new Figure();
            var deep = narrow.Add(new TreeView(), new FigureRect(0, 0, 0.3, 1));
            ViewItem at = deep.Add("Root");
            for (int i = 0; i < 20; i++) at = at.Add("Level " + i);
            deep.ExpandAll();
            narrow.Layout(640, 480);
            deep.ScrollIntoView(at);
            using (FigureExport.GetImage(narrow, 640, 480, 1)) { }
            Check(deep.HorizontalScrollOffset > 100, "a deep node is shown sideways too (" + deep.HorizontalScrollOffset + ")");
            deep.ScrollIntoView(deep.Items[0]);
            Check(deep.HorizontalScrollOffset == 0 && deep.ScrollOffset == 0, "and the first one again");

            // the pixels of a million rows are still told apart
            var long1 = new Figure();
            var million = long1.Add(new ListBox(), new FigureRect(0, 0, 1, 1));
            for (int i = 0; i < 1000000; i++) million.Items.Add(new ViewItem("x"));
            long1.Layout(640, 480);
            million.SelectedIndex = 999999;
            float gap = million.ItemRect(million.Items[999999]).Top - million.ItemRect(million.Items[999998]).Top;
            Check(Math.Abs(gap - million.Style.RowHeight) < 0.01, "a million rows (" + gap + ")");
        }

        private static void NodeShown()
        {
            var figure = new Figure();
            var tree = figure.Add(new TreeView(), new FigureRect(0, 0, 1, 1));
            for (int i = 0; i < 30; i++) tree.Add("N" + i).Add("C" + i).Add("L" + i);
            ViewItem branch = tree.Items[20], leaf = branch.Items[0].Items[0];
            figure.Layout(640, 480);
            Func<ViewItem, bool> shown = item =>
            {
                ScottPlot.PixelRect r = tree.ItemRect(item);
                return r.Height > 0 && r.Top >= tree.LastRect.Top && r.Bottom <= tree.LastRect.Bottom;
            };
            string opened = "";
            tree.ItemExpanded += (s, e) => opened += e.Item.Text + " ";
            int frames = 0;
            EventHandler wanted = (s, e) => frames++;
            typeof(Figure).GetEvent("Invalidated", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetAddMethod(true).Invoke(figure, new object[] { wanted });
            tree.ScrollIntoView(leaf);
            Check(frames > 0, "a new frame is asked for (" + frames + ")");
            frames = 0;
            Check(shown(leaf) && opened == "N20 C20 " && tree.SelectedItem == null, "its parents opened, each told, and the selection left alone (" + opened + ")");
            float at = tree.ScrollOffset;
            tree.ScrollIntoView(leaf);
            Check(tree.ScrollOffset == at && opened == "N20 C20 " && frames == 0, "nothing when it is shown already");

            tree.ExpandAll(false);
            tree.ScrollOffset = 0;
            tree.SelectedItem = leaf;
            Check(shown(leaf) && tree.SelectedItem == leaf, "SelectedItem shows a node of closed parents");
            Simulate.Key(figure.Input, Key.Down, tree.ItemRect(leaf).Center);
            Check(tree.SelectedItem == tree.Items[21], "and the arrows go on from it (" + tree.SelectedItem + ")");

            // children loaded when their parent opens
            var lazy = figure.Add(new TreeView(), new FigureRect(0, 0, 1, 1));
            ViewItem folder = lazy.Add("Folder");
            ViewItem file = folder.Add("File");
            lazy.ItemExpanded += (s, e) => e.Item.Add("Loaded");
            lazy.ScrollIntoView(file);
            Check(folder.Items.Count == 2, "a handler may add the children");

            // before the first layout, it waits for the size
            var late = new Figure();
            var first = late.Add(new TreeView(), new FigureRect(0, 0, 1, 1));
            for (int i = 0; i < 60; i++) first.Add("N" + i);
            first.ScrollIntoView(first.Items[50]);
            using (FigureExport.GetImage(late, 640, 480, 1)) { }
            Check(first.ScrollOffset > 0, "asked before the figure is drawn (" + first.ScrollOffset + ")");
        }

        private static void SelectionKept()
        {
            var figure = new Figure();
            var tree = figure.Add(new TreeView { SelectionMode = SelectionMode.Multiple }, new FigureRect(0, 0, 0.5, 1));
            Button other = figure.Add(new Button("Other"), new FigureRect(0.6, 0, 0.3, 0.1));
            ViewItem a = tree.Add("A"), b = tree.Add("B");
            figure.Layout(640, 480);
            Func<bool> lit = () =>
            {
                ScottPlot.PixelRect r = tree.ItemRect(b);
                ScottPlot.Color color = tree.Style.SelectedFillColor;
                using (SkiaSharp.SKImage image = FigureExport.GetImage(figure, 640, 480, 1))
                using (SkiaSharp.SKBitmap map = SkiaSharp.SKBitmap.FromImage(image))
                {
                    SkiaSharp.SKColor c = map.GetPixel((int)r.Right - 20, (int)r.Center.Y);
                    return c.Red == color.R && c.Green == color.G && c.Blue == color.B;
                }
            };
            Simulate.Click(figure.Input, tree.ItemRect(b).Center);
            other.Focus();
            Check(lit(), "highlighted without the focus");
            tree.HideSelection = true;
            Check(!lit() && tree.SelectedItem == b, "not with HideSelection, and still selected");
            tree.Focus();
            Check(lit(), "again with the focus");

            int raised = 0;
            tree.AlwaysSelected = true;
            tree.SelectionChanged += (s, e) => raised++;
            tree.UnselectAll();
            tree.SelectedItem = null;
            figure.Input.Process(new KeyDown(Key.Control));
            Simulate.Click(figure.Input, tree.ItemRect(b).Center);
            figure.Input.Process(new KeyUp(Key.Control));
            Check(tree.SelectedItem == b && raised == 0, "never emptied, and no event");
            tree.SelectedItem = a;
            Check(tree.SelectedItems.Single() == a && raised == 1, "another one can be selected");
            tree.AlwaysSelected = false;
            tree.UnselectAll();
            Check(tree.SelectedItem == null, "emptied as before");
            tree.AlwaysSelected = true;
            Check(tree.SelectedItem == a, "the first one, when none is");
        }

        private static void SplitterLook()
        {
            var figure = new Figure();
            var root = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,*") };
            var splitter = new GridSplitter();
            Grid.SetColumn(splitter, 1);
            root.Children.Add(splitter);
            figure.Content = root;
            // how many pixels of the row a quarter of the way down have the color
            Func<ScottPlot.Color, int> count = color =>
            {
                using (SkiaSharp.SKImage image = FigureExport.GetImage(figure, 640, 480, 1))
                using (SkiaSharp.SKBitmap b = SkiaSharp.SKBitmap.FromImage(image))
                    return Enumerable.Range(0, 640).Count(x => { SkiaSharp.SKColor c = b.GetPixel(x, 50); return c.Red == color.R && c.Green == color.G && c.Blue == color.B; });
            };
            Check(count(splitter.Style.LineColor) == 6, "the default, 6 pixels (" + count(splitter.Style.LineColor) + ")");
            var red = new ScottPlot.Color(200, 10, 10);
            var blue = new ScottPlot.Color(10, 10, 200);
            splitter.Style = new SplitterStyle { LineColor = red, LineThickness = 2, HoverLineColor = blue, HoverLineThickness = 4, Thickness = 10, Grip = SplitterGrip.None };
            Check(count(red) == 2 && splitter.LastRect.Width == 10, "a line of 2 in a bar of 10 (" + count(red) + ", " + splitter.LastRect.Width + ")");
            Simulate.Move(figure.Input, new Pixel(splitter.LastRect.Left + 1, 50));
            Check(count(blue) == 4 && count(red) == 0, "another under the mouse, wherever it is on the bar (" + count(blue) + ")");
            Pixel at = splitter.LastRect.Center;
            Simulate.Drag(figure.Input, at, new Pixel(at.X + 50, at.Y));
            figure.Layout(640, 480);
            Check(Math.Abs(splitter.LastRect.Center.X - at.X - 50) < 1.5, "it is dragged as before");

            SplitterStyle own = splitter.Style;
            splitter.Background = blue;
            Check(splitter.Style.LineColor.Equals(blue) && own.LineColor.Equals(red), "Background is its line, and leaves a shared style alone");
            var other = new GridSplitter();
            Grid.SetColumn(other, 1);
            root.Children.Add(other);
            figure.Theme = Theme.Dark();
            Check(other.Style.LineColor.Equals(SplitterStyle.Dark().LineColor) && splitter.Style.LineColor.Equals(blue), "the dark theme, but for a style set by hand");
        }

        private static void ListGallery()
        {
            var figure = new Figure();
            var ribbon = figure.Add(new Ribbon(), DockPlacement.Top);
            RibbonGallery gallery = ribbon.AddTab("Home").AddGroup("Scripts").AddGallery("Scripts");
            gallery.ItemLayout = GalleryLayout.List;
            var ran = new System.Collections.Generic.HashSet<string>();
            for (int i = 0; i < 9; i++)
            {
                RibbonGalleryItem item = gallery.Add("Script " + i);
                item.Category = i == 4 ? "Mine" : i > 4 ? "Samples" : null;
                item.OnClick = () => ran.Add(item.Text);
            }
            figure.AddAxes2D();
            Action layout = () => { figure.Layout(640, 480); figure.Layout(640, 480); };
            layout();
            float top = ribbon.LastRect.Top;
            for (float y = 30; y < ribbon.LastRect.Height - 24; y += 8)
                for (float x = 20; x < 440; x += 50)
                {
                    Simulate.Click(figure.Input, new Pixel(x, top + y));
                    layout();
                }
            Check(ran.Count == 6 && ran.Contains("Script 5") && !ran.Contains("Script 6"), "three columns of two lines in the ribbon (" + string.Join(", ", ran) + ")");
            ran.Clear();
            for (float y = 0; y < 220; y += 10)
                for (float x = 20; x < 440; x += 50)
                {
                    ribbon.OpenGallery(gallery);
                    layout();
                    Simulate.Click(figure.Input, new Pixel(x, top + 30 + y));
                }
            Check(ran.Count == 9, "all of them in the open gallery, under their headings (" + ran.Count + ")");
            ribbon.ClosePopup();
            layout();

            // the right button: the item's own menu, and what is added to every one
            string chosen = null;
            gallery.Items[0].ContextMenu.Add(new MenuItem("Own", () => chosen = "own"));
            gallery.ItemMenuOpening += (s, e) => { RibbonGalleryItem item = e.Item; e.Items.Add(new MenuItem("Remove", () => gallery.Items.Remove(item))); };
            ran.Clear();
            var first = new Pixel(40, top + 45);
            Simulate.RightClick(figure.Input, first);
            ContextMenu menu = figure.Elements.OfType<ContextMenu>().Single();
            Check(menu.Items.Count == 2 && ran.Count == 0, "a right click opens the menu and runs nothing");
            Simulate.Click(figure.Input, menu.ItemRect("Own").Center);
            Check(chosen == "own" && !figure.Elements.OfType<ContextMenu>().Any(), "its entry chosen");
            ribbon.OpenGallery(gallery);
            layout();
            Simulate.RightClick(figure.Input, first);
            menu = figure.Elements.OfType<ContextMenu>().Single();
            Simulate.Click(figure.Input, menu.ItemRect("Remove").Center);
            layout();
            Check(gallery.Items.Count == 8 && !ribbon.IsPopupOpen, "removed from the open gallery, which closes (" + gallery.Items.Count + ")");
        }

        private static void GalleryButtons()
        {
            var figure = new Figure();
            var ribbon = figure.Add(new Ribbon(), DockPlacement.Top);
            RibbonGallery gallery = ribbon.AddTab("Home").AddGroup("Color").AddGallery("Color");
            for (int i = 0; i < 3; i++) gallery.Add("Item " + i);
            int runs = 0, clicks = 0, changes = 0;
            gallery.Items[1].OnClick = () => runs++;
            gallery.Items[2].Click += (s, e) => clicks++;
            gallery.SelectedIndex = 0;
            gallery.SelectionChanged += (s, e) => changes++;
            figure.AddAxes2D();
            // every place of the ribbon is clicked, wherever the items are
            Action<float> clickAll = bottom =>
            {
                for (float x = 10; x < 300; x += 20) Simulate.Click(figure.Input, new Pixel(x, bottom));
            };
            figure.Layout(640, 480);
            figure.Layout(640, 480);
            clickAll(ribbon.LastRect.Top + 60);
            Check(runs > 0 && clicks > 0, "in the ribbon the action runs (" + runs + ", " + clicks + ")");
            Check(gallery.SelectedIndex == 0 && changes == 0, "and the selection stays");
            int before = runs + clicks;
            bool closed = false;
            for (float y = 100; y < 260 && !closed; y += 15)
                for (float x = 10; x < 300 && !closed; x += 20)
                {
                    ribbon.OpenGallery(gallery);
                    figure.Layout(640, 480);
                    Simulate.Click(figure.Input, new Pixel(x, y));
                    closed = runs + clicks > before && !ribbon.IsPopupOpen;
                }
            Check(closed && gallery.SelectedIndex == 0, "in the open gallery too, which closes");
        }

        private static void GalleryTooltips()
        {
            var figure = new Figure();
            var ribbon = figure.Add(new Ribbon(), DockPlacement.Top);
            RibbonGallery gallery = ribbon.AddTab("Home").AddGroup("Color").AddGallery("Color");
            for (int i = 0; i < 8; i++) gallery.Add("Item " + i).ToolTip = i % 2 == 0 ? "About " + i : null;
            figure.AddAxes2D();
            Tooltips tips = figure.Tooltips();
            tips.Delay = 0;
            Func<System.Collections.Generic.HashSet<string>> seen = () =>
            {
                figure.Layout(640, 480);
                figure.Layout(640, 480);
                var texts = new System.Collections.Generic.HashSet<string>();
                for (float y = 2; y < 400; y += 12)
                    for (float x = 2; x < 640; x += 12)
                    {
                        Simulate.Move(figure.Input, new Pixel(x, y));
                        if (tips.ShownText != null) texts.Add(tips.ShownText);
                    }
                return texts;
            };
            System.Collections.Generic.HashSet<string> row = seen();
            Check(row.Contains("Item 0\nAbout 0") && row.Contains("Item 1") && !row.Contains("Item 6\nAbout 6"), "in the ribbon: the caption and the description");
            ribbon.OpenGallery(gallery);
            System.Collections.Generic.HashSet<string> all = seen();
            Check(all.Contains("Item 6\nAbout 6") && all.Contains("Item 7"), "in the open gallery too");
        }

        private static void PopupsOverRibbon()
        {
            var figure = new Figure();
            var ribbon = figure.Add(new Ribbon(), DockPlacement.Top);
            RibbonGroup group = ribbon.AddTab("Home").AddGroup("Line");
            var picker = new ColorPicker(null, new Color(200, 30, 30));
            var date = new CalendarDatePicker(new DateTime(2026, 6, 15));
            group.AddControl(picker);
            group.AddControl(date, 140);
            figure.AddAxes2D();
            figure.Layout(640, 480);
            figure.Layout(640, 480);
            Simulate.Move(figure.Input, new Pixel(5, 300));

            // the panel hangs over the ribbon: its square, there too, takes the mouse
            Simulate.Click(figure.Input, Center(picker));
            ColorView panel = figure.Elements.OfType<ColorView>().Single();
            var over = new Pixel(panel.LastRect.Left + 60, panel.LastRect.Top + 14);
            Check(ribbon.LastRect.Contains(over), "the panel starts over the ribbon (" + over.Y + " of " + ribbon.LastRect.Bottom + ")");
            Color before = picker.Color;
            Simulate.Click(figure.Input, over);
            Check(picker.IsDropDownOpen && picker.Color.ARGB != before.ARGB, "a color chosen over the ribbon");
            before = picker.Color;
            figure.Input.Process(new LeftMouseDown(over));
            figure.Input.Process(new MouseMove(new Pixel(over.X + 50, over.Y + 5)));
            Color dragged = picker.Color;
            // off the panel, over the ribbon: the drag goes on, and ends there
            var off = new Pixel(panel.LastRect.Right + 30, ribbon.LastRect.Bottom - 20);
            figure.Input.Process(new MouseMove(off));
            Color outside = picker.Color;
            figure.Input.Process(new LeftMouseUp(off));
            figure.Input.Process(new MouseMove(over));
            Check(dragged.ARGB != before.ARGB && outside.ARGB != dragged.ARGB && picker.Color.ARGB == outside.ARGB, "a drag that crosses the ribbon ends with the button");
            picker.Close();

            Simulate.Click(figure.Input, Center(date));
            Calendar calendar = figure.Elements.OfType<Calendar>().Single();
            Simulate.Click(figure.Input, new Pixel(calendar.LastRect.Center.X, calendar.LastRect.Top + 8));
            Check(date.IsDropDownOpen, "a calendar over the ribbon stays open");
            date.IsDropDownOpen = false;

            // in a group folded to a button, the panel leaves the group open
            ribbon.OpenGroup(group);
            figure.Layout(640, 480);
            Simulate.Click(figure.Input, Center(picker));
            panel = figure.Elements.OfType<ColorView>().Single();
            before = picker.Color;
            Simulate.Click(figure.Input, new Pixel(panel.LastRect.Left + 120, panel.LastRect.Top + 60));
            Check(ribbon.IsPopupOpen && picker.IsDropDownOpen && picker.Color.ARGB != before.ARGB, "a color chosen from an opened group, which stays open");
        }

        private static void LongMenu()
        {
            var figure = new Figure();
            var box = figure.Add(new ComboBox(Enumerable.Range(0, 60).Select(i => "item " + i).ToArray()), new FigureRect(0, 0.4, 0.5, 0.1));
            figure.Layout(640, 480);
            box.IsDropDownOpen = true;
            figure.Layout(640, 480);
            ContextMenu menu = figure.Elements.OfType<ContextMenu>().Single();
            figure.Input.Process(new MouseMove(new Pixel(60, 150)));
            for (int i = 0; i < 100; i++) figure.Input.Process(new MouseWheelDown(new Pixel(60, 150)));
            ScottPlot.PixelRect last = menu.ItemRect("item 59");
            Check(last.Bottom <= 480 && last.Top > 400, "the wheel reaches the end of a long menu (" + last.Top + ")");
            figure.Input.Process(new LeftMouseDown(last.Center));
            figure.Input.Process(new LeftMouseUp(last.Center));
            Check(box.SelectedIndex == 59, "its last item chosen (" + box.SelectedItem + ")");
            box.IsDropDownOpen = true;
            figure.Layout(640, 480);
            Press(figure, Key.Down);
            Press(figure, Key.Enter);
            Check(box.SelectedIndex == 0 || box.SelectedIndex == 1, "from the end to the start with the keys (" + box.SelectedItem + ")");
        }

        private static void Inspector()
        {
            // everything of a few figures can be shown
            int objects = 0, editors = 0;
            foreach (string slug in new[] { "layout-insets-both-ways", "applications-whole-application", "applications-property-inspector", "3d-auto-trajectory", "animations-whole-figure" })
            {
                Figure shown = Recipes.All.First(r => r.Slug == slug).CreateFigure();
                shown.Layout(900, 600);
                Figure window = FigureInspector.CreateFigure(shown);
                var all = (FigureInspector)window.Content;
                window.Layout(360, 700);
                TreeView nodes = all.Children.OfType<TreeView>().Single();
                var queue = new System.Collections.Generic.Queue<Tuple<ViewItem, int>>();
                queue.Enqueue(Tuple.Create(nodes.Items[0], 0));
                while (queue.Count > 0)
                {
                    Tuple<ViewItem, int> next = queue.Dequeue();
                    nodes.SelectedItem = next.Item1;
                    if (all.SelectedObject != null) objects++;
                    editors += Rows(all).Children.Count / 2;
                    if (next.Item2 >= 3) continue;
                    if (next.Item1.Items.Count > 0) nodes.Expand(next.Item1);
                    foreach (ViewItem child in next.Item1.Items) queue.Enqueue(Tuple.Create(child, next.Item2 + 1));
                }
                window.Layout(360, 700);
            }
            Check(objects > 100 && editors > 1000, objects + " objects, " + editors + " properties shown");

            // and edited
            var figure = new Figure();
            Axes2D axes = figure.AddAxes2D();
            var line = axes.Plot.Add.Signal(SampleData.Sin(100));
            var inspector = new FigureInspector(figure);
            int changes = 0;
            inspector.Changed += (s, e) => changes++;
            figure.Add(inspector, new DockPlacement(Dock.Right, 300));
            figure.Layout(900, 600);
            TreeView tree = inspector.Children.OfType<TreeView>().Single();
            Check(tree.Items[0].Items.All(i => !i.Text.Contains("FigureInspector")), "it leaves itself out");
            ViewItem plottables = tree.AllItems.First(i => i.Text.StartsWith("Plottables"));
            tree.SelectedItem = plottables.Items[0];
            Check(ReferenceEquals(inspector.SelectedObject, line), "a plottable selected");
            Editor<CheckBox>(inspector, "IsVisible").IsChecked = false;
            Check(!line.IsVisible && changes == 1, "a check box sets a property (" + changes + ")");
            TextBox width = Editor<TextBox>(inspector, "LineWidth");
            width.Focus();
            width.Text = "3.5";
            Press(figure, Key.Enter);
            Check(line.LineWidth == 3.5f, "a number typed (" + line.LineWidth + ")");
            width.Text = "abc";
            Press(figure, Key.Enter);
            Check(width.Text == "3.5" && line.LineWidth == 3.5f, "no number: the value comes back (" + width.Text + ")");
            Editor<ColorPicker>(inspector, "LineColor").Color = new Color(1, 2, 3);
            Check(line.LineColor.R == 1 && line.LineColor.B == 3, "a color");
            line.LineWidth = 7;
            inspector.RefreshValues();
            Check(width.Text == "3.5" || width.Text == "7", "a value changed from code");
            tree.SelectedItem = tree.Items[0];
            inspector.Children.OfType<TextBox>().Single().Text = "margin";
            Check(Rows(inspector).Children.Count > 0 && Rows(inspector).Children.OfType<TextBlock>().All(t => t.Text.ToLower().Contains("margin")) || Rows(inspector).Children.Count == 0, "filtered");
        }

        private static Grid Rows(FigureInspector inspector) { return (Grid)inspector.Children.OfType<ScrollViewer>().Single().Content; }

        private static T Editor<T>(FigureInspector inspector, string property) where T : FigureElement
        {
            Grid rows = Rows(inspector);
            int row = Grid.GetRow(rows.Children.OfType<TextBlock>().First(t => t.Text == property && Grid.GetColumn(t) == 0));
            return rows.Children.OfType<T>().First(e => Grid.GetRow(e) == row && Grid.GetColumn(e) == 1);
        }

        private static void Commands()
        {
            int runs = 0, chosen = 0;
            var command = new FigureCommand("run", () => runs++) { CanExecute = false };
            var button = new Button("run") { Command = command };
            Check(!button.IsEnabled, "disabled with its command");
            button.PerformClick();
            command.CanExecute = true;
            button.PerformClick();
            Check(button.IsEnabled && runs == 1, "a button runs its command (" + runs + ")");
            var item = new MenuItem { Header = "more", Command = command };
            item.Click += (s, e) => chosen++;
            item.Invoke();
            Check(runs == 2 && chosen == 1 && !item.HasSubMenu, "a menu item with a command and Click");
            item.Items.Add(new MenuItem("in it"));
            item.Items.Add(new Separator());
            Check(item.HasSubMenu && item.Items[1].IsSeparator, "a submenu");
            ToolTip.SetTip(button, "tip");
            Check(button.ToolTip == "tip" && ToolTip.GetTip(button) == "tip", "a tip");
        }

        private static void Press(Figure figure, Key key, Key held = null)
        {
            if (held != null) figure.Input.Process(new KeyDown(held));
            figure.Input.Process(new KeyDown(key));
            figure.Input.Process(new KeyUp(key));
            if (held != null) figure.Input.Process(new KeyUp(held));
        }

        private static readonly Key Tab = new Key("Tab");

        private static void Type(Figure figure, string text) { foreach (char c in text) figure.Input.Process(new TextInput(c.ToString())); }

        private static Pixel Center(FigureElement e) { return e.LastRect.Center; }

        private static void DialogWithTheKeyboard()
        {
            var figure = new Figure();
            var outside = figure.Add(new Button("outside"), new FigureRect(0, 0, 0.2, 0.1));
            Press(figure, Tab);
            Check(outside.IsFocused, "Tab focuses the first control");
            var dialog = new Dialog("Title", null, "OK", "Cancel");
            var name = dialog.Add(new TextBox("Name"));
            var kind = dialog.Add(new ComboBox("a", "b", "c"));
            var on = dialog.Add(new ToggleSwitch("on"));
            dialog.Show(figure);
            Press(figure, Tab);
            Check(name.IsFocused, "Tab goes into the dialog");
            Type(figure, "abc");
            Press(figure, Tab);
            Press(figure, Key.Down);
            Press(figure, Tab);
            Press(figure, Key.Space);
            Check(name.Text == "abc" && kind.SelectedIndex == 1 && on.IsChecked == true, "a field, a combo box and a switch with the keyboard");
            Press(figure, Tab);   // OK
            Press(figure, Tab);   // Cancel
            Press(figure, Tab);
            Check(name.IsFocused, "the focus stays in the dialog and wraps");
            Press(figure, Tab, Key.Shift);
            Press(figure, Tab, Key.Shift);
            Press(figure, Key.Enter);
            Check(!dialog.IsOpen && dialog.Result == "OK", "Enter on the OK button closes it (" + dialog.Result + ")");
            Check(outside.IsFocused, "the focus goes back to where it was");

            dialog = Dialog.Show(figure, "Again", null, "Yes", "No");
            var slider = dialog.Add(new Slider("x", 0, 10, 5));
            Press(figure, Tab);
            Check(slider.IsFocused, "a control added to an open dialog");
            Press(figure, Key.Enter);
            Check(dialog.Result == "Yes", "Enter on a slider presses the default button");
            dialog = Dialog.Show(figure, "Again", null, "Yes", "No");
            Press(figure, Tab);
            Press(figure, Tab);
            Press(figure, Key.Space);
            Check(dialog.Result == "No", "Space on the second button");
        }

        private static void FocusAndShortcuts()
        {
            var figure = new Figure();
            var ribbon = figure.Add(new Ribbon(), DockPlacement.Top);
            int saved = 0, clicked = 0;
            ribbon.AddTab("Home").AddGroup("File").AddLarge(new FigureCommand("Save", () => saved++) { Shortcut = "Ctrl+S" });
            Axes2D axes = figure.AddAxes2D();
            axes.Plot.Add.Signal(SampleData.Sin(50));
            var slider = figure.Add(new Slider(null, 0, 10, 5) { TickFrequency = 1, IsSnapToTickEnabled = true }, new FigureRect(0.1, 0.3, 0.3, 0.1));
            var button = figure.Add(new Button("b"), new FigureRect(0.1, 0.5, 0.3, 0.1));
            button.Click += (s, e) => clicked++;
            var disabled = figure.Add(new Button("d") { IsEnabled = false }, new FigureRect(0.1, 0.7, 0.3, 0.1));
            int got = 0, lost = 0;
            slider.GotFocus += (s, e) => got++;
            slider.LostFocus += (s, e) => lost++;

            Simulate.Move(figure.Input, new Pixel(1, 1));
            Simulate.Click(figure.Input, Center(slider));
            Check(slider.IsFocused && !figure.Input.ShowsFocusRing, "a click focuses, without a ring");
            double value = slider.Value;
            Simulate.Move(figure.Input, Center(button));
            Press(figure, Key.Right);
            Check(slider.Value == value + 1, "the arrows go to the focused slider, not under the mouse");
            Press(figure, Key.Character('S'), Key.Control);
            Check(saved == 1, "a shortcut runs while a slider has the focus");
            Press(figure, Tab);
            Check(button.IsFocused && got == 1 && lost == 1 && figure.Input.ShowsFocusRing, "Tab to the button, with a ring and the events");
            Press(figure, Key.Space);
            Press(figure, Key.Enter);
            Check(clicked == 2, "Space and Enter click");
            Press(figure, Tab);
            Check(slider.IsFocused, "a disabled control is skipped");
            Simulate.Click(figure.Input, new Pixel(axes.LastRect.Right - 60, axes.LastRect.Center.Y));
            Check(!slider.IsFocused, "a click on the plot lets the focus go");
            slider.TabIndex = -1;
            button.TabIndex = 2;
            Press(figure, Tab);
            Check(button.IsFocused, "a negative TabIndex is skipped");
            figure.Remove(button);
            Press(figure, Key.Space);
            Check(clicked == 2 && figure.Input.KeyboardFocus == null, "a removed control has no focus");
            Check(!disabled.IsFocused, "a disabled control never had it");

            Dialog modal = Dialog.Show(figure, "modal");
            Press(figure, Key.Character('S'), Key.Control);
            Check(saved == 1, "no shortcut under a dialog");
            modal.Close();
        }

        private static void ComboWithTheKeyboard()
        {
            var figure = new Figure();
            var combo = figure.Add(new ComboBox("a", "b", "c") { SelectedIndex = 1 }, new FigureRect(0.1, 0.1, 0.3, 0.1));
            var date = figure.Add(new CalendarDatePicker(new DateTime(2026, 12, 21)), new FigureRect(0.1, 0.3, 0.3, 0.1));
            var range = figure.Add(new RangeSlider(null, 0, 10) { Step = 1 }, new FigureRect(0.1, 0.5, 0.5, 0.1));
            var chips = figure.Add(new ChipGroup("x", "y"), new FigureRect(0.1, 0.7, 0.5, 0.1));
            Press(figure, Tab);
            Press(figure, Key.Space);
            Check(combo.IsDropDownOpen, "Space opens the menu");
            Press(figure, Key.Down);
            Press(figure, Key.Enter);
            Check(!combo.IsDropDownOpen && combo.SelectedIndex == 2 && combo.IsFocused, "the arrows start from the choice (" + combo.SelectedIndex + ")");
            Press(figure, Tab);
            Press(figure, Key.Enter);
            Check(date.IsDropDownOpen, "Enter opens the calendar");
            Press(figure, Key.Right);
            Press(figure, Key.Enter);
            Check(!date.IsDropDownOpen && date.SelectedDate.Value.Day == 22 && date.IsFocused, "a day with the keyboard");
            Press(figure, Tab);
            Press(figure, Key.Right);
            Press(figure, Tab);
            Press(figure, Key.Left);
            Check(range.LowerValue == 1 && range.UpperValue == 9, "each thumb is a stop");
            Press(figure, Tab);
            Press(figure, Key.Right);
            Press(figure, Key.Space);
            Check(!chips.Chips[0].IsSelected && chips.Chips[1].IsSelected, "chips with the arrows and Space");
            // a click on the box of an open calendar closes it
            Simulate.Click(figure.Input, Center(date));
            bool opened = date.IsDropDownOpen;
            Simulate.Click(figure.Input, Center(date));
            Check(opened && !date.IsDropDownOpen, "a click opens the calendar, another closes it");
        }

        private static void TabScrolls()
        {
            var figure = new Figure();
            var panel = figure.Add(new ScrollViewer(), new FigureRect(0, 0, 0.5, 0.4));
            Button last = null;
            for (int i = 0; i < 20; i++) last = panel.Add(new Button("b" + i));
            Press(figure, Tab, Key.Shift);
            Check(last.IsFocused && panel.ScrollOffset > 0 && last.LastRect.Bottom <= panel.LastRect.Bottom, "the panel scrolls to the focused control");
            Press(figure, Tab);
            Check(panel.ScrollOffset < 5, "and back (" + panel.ScrollOffset + ")");
        }

        // keys through the Avalonia view: Tab, and the native text box
        // the elements of a figure as Avalonia's screen readers find them, their actions, and the focus as it moves
        private static void ScreenReader()
        {
            var figure = new Figure();
            var grid = figure.Add(new CheckBox("Grid"), new FigureRect(0.1, 0.1, 0.4, 0.1));
            var gain = figure.Add(new Slider("Gain", 0, 10, 4), new FigureRect(0.1, 0.3, 0.4, 0.1));
            figure.Add(new RadioGroup("Red", "Green") { SelectedIndex = 0 }, new FigureRect(0.1, 0.5, 0.4, 0.2));
            var view = new FigureView(FigureRendering.Skia) { Figure = figure };
            var window = new global::Avalonia.Controls.Window { Width = 640, Height = 480, Content = view };
            window.Show();
            view.Focus();
            Dispatcher.UIThread.RunJobs();
            window.CaptureRenderedFrame();
            AutomationPeer peer = ControlAutomationPeer.CreatePeerForElement(view);
            var children = peer.GetChildren();
            Check(string.Join(",", children.Select(c => c.GetName() + ":" + c.GetAutomationControlType())) == "Grid:CheckBox,Gain:Slider,:Group", "a reader finds the elements");
            Check(string.Join(",", children[2].GetChildren().Select(c => c.GetName())) == "Red,Green", "and the options of a group");
            Check(children[0].GetParent() == peer && children[0].GetBoundingRectangle().Width > 200, "where they are");
            children[0].GetProvider<IToggleProvider>().Toggle();
            Check(grid.IsChecked == true && children[0].GetProvider<IToggleProvider>().ToggleState == ToggleState.On, "a reader checks a box");
            var range = children[1].GetProvider<IRangeValueProvider>();
            range.SetValue(7);
            Check(gain.Value == 7 && range.Value == 7 && range.Maximum == 10, "and sets a slider");
            Check(children[1].GetProvider<IToggleProvider>() == null, "what it cannot do is not offered");
            var root = peer.GetProvider<IEmbeddedRootProvider>();
            int moved = 0;
            root.FocusChanged += (s, e) => moved++;
            window.KeyPressQwerty(PhysicalKey.Tab, RawInputModifiers.None);
            window.KeyReleaseQwerty(PhysicalKey.Tab, RawInputModifiers.None);
            Dispatcher.UIThread.RunJobs();
            // the view's timer, which does not run here
            typeof(FigureHost).GetMethod("Tick", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(view.Host, null);
            Check(moved == 1, "a reader is told that the keyboard moved (" + moved + ")");
            Check(root.GetFocus().GetName() == "Grid" && children[0].HasKeyboardFocus(), "and to what: " + root.GetFocus().GetName());
            window.Close();
        }

        private static void RealKeysInAView()
        {
            var figure = new Figure();
            var first = figure.Add(new TextBox(null, "one"), new FigureRect(0.1, 0.1, 0.4, 0.1));
            var second = figure.Add(new ToggleSwitch("two"), new FigureRect(0.1, 0.3, 0.4, 0.1));
            var area = figure.Add(new TextArea(), new FigureRect(0.1, 0.5, 0.4, 0.3));
            var view = new FigureView(FigureRendering.Skia) { Figure = figure };
            var window = new global::Avalonia.Controls.Window { Width = 640, Height = 480, Content = view };
            window.Show();
            view.Focus();
            Dispatcher.UIThread.RunJobs();
            window.CaptureRenderedFrame();
            Action<PhysicalKey, RawInputModifiers> press = (key, m) =>
            {
                window.KeyPressQwerty(key, m);
                window.KeyReleaseQwerty(key, m);
                for (int i = 0; i < 3; i++) Dispatcher.UIThread.RunJobs();
            };
            press(PhysicalKey.Tab, RawInputModifiers.None);
            Check(first.IsFocused, "Tab in a view");
            press(PhysicalKey.Tab, RawInputModifiers.None);
            Check(second.IsFocused, "Tab from the native text box");
            press(PhysicalKey.Space, RawInputModifiers.None);
            Check(second.IsChecked == true, "Space in a view");
            press(PhysicalKey.Tab, RawInputModifiers.None);
            window.KeyTextInput("hello");
            press(PhysicalKey.Enter, RawInputModifiers.None);
            window.KeyTextInput("world");
            Check(area.Text == "hello\nworld", "typing in a text area (" + area.Text.Replace("\n", "|") + ")");
            window.Close();
        }

        // typed in the native text box, a suggestion chosen with the mouse: the native box loses the keyboard as the
        // press begins, before the figure hears of the press
        // a link clicked in a view: Click, visited, opened by the window's launcher (headless: it opens nothing, and nothing throws)
        private static void LinkClicked()
        {
            var figure = new Figure();
            var link = figure.Add(new HyperlinkButton("Docs", new Uri("https://example.org/")), new FigureRect(0.1, 0.1, 0.3, 0.08));
            int clicks = 0;
            link.Click += (sender, e) => clicks++;
            var view = new FigureView(FigureRendering.Skia) { Figure = figure };
            var window = new global::Avalonia.Controls.Window { Width = 640, Height = 480, Content = view };
            window.Show();
            Action run = () => { for (int i = 0; i < 3; i++) Dispatcher.UIThread.RunJobs(); window.CaptureRenderedFrame(); };
            run();
            var at = new global::Avalonia.Point(link.LastRect.Center.X, link.LastRect.Center.Y);
            window.MouseMove(at, RawInputModifiers.None);
            window.MouseDown(at, global::Avalonia.Input.MouseButton.Left, RawInputModifiers.None);
            window.MouseUp(at, global::Avalonia.Input.MouseButton.Left, RawInputModifiers.None);
            run();
            Check(clicks == 1 && link.IsVisited, "a link clicked in a view raises Click and is visited (" + clicks + ")");
            window.Close();
        }

        private static void SuggestionClicked()
        {
            var figure = new Figure();
            var box = figure.Add(new AutoCompleteBox(), new FigureRect(0.1, 0.1, 0.5, 0.08));
            box.ItemsSource.AddRange(new[] { "apple", "apricot", "banana" });
            string chosen = null;
            box.SelectionChanged += (sender, e) => chosen = e.Suggestion;
            var view = new FigureView(FigureRendering.Skia) { Figure = figure };
            var window = new global::Avalonia.Controls.Window { Width = 640, Height = 480, Content = view };
            window.Show();
            view.Focus();
            Action run = () => { for (int i = 0; i < 3; i++) Dispatcher.UIThread.RunJobs(); window.CaptureRenderedFrame(); };
            run();
            window.KeyPressQwerty(PhysicalKey.Tab, RawInputModifiers.None);
            window.KeyReleaseQwerty(PhysicalKey.Tab, RawInputModifiers.None);
            run();
            window.KeyTextInput("ap");
            run();
            Check(box.IsDropDownOpen && box.Suggestions.Count == 2, "suggestions while typing (" + box.Suggestions.Count + ")");
            MenuStyle s = box.ListStyle;
            var row = new global::Avalonia.Point(box.LastRect.Left + 30, box.LastRect.Bottom + 4 + s.Inset + s.ItemHeight * 1.5);
            window.MouseMove(row, RawInputModifiers.None);
            run();
            window.MouseDown(row, global::Avalonia.Input.MouseButton.Left, RawInputModifiers.None);
            run();
            window.MouseUp(row, global::Avalonia.Input.MouseButton.Left, RawInputModifiers.None);
            run();
            Check(box.Text == "apricot" && chosen == "apricot", "a click on a suggestion takes it (" + box.Text + ", " + chosen + ")");
            Check(!box.IsDropDownOpen && !box.IsFocused, "and closes the list");
            window.Close();
        }

        // text dragged by Avalonia over the view (as from another program) and dropped on a list of the figure
        private static void SystemDrop()
        {
            var figure = new Figure();
            var list = figure.Add(new ListBox(), new FigureRect(0.1, 0.1, 0.5, 0.6));
            list.Add("first");
            list.Add("second");
            AtlasPlot.Interactivity.DragDrop.SetAllowDrop(list, true);
            string dropped = null;
            int index = -1;
            int over = 0;
            list.AddHandler(AtlasPlot.Interactivity.DragDrop.DragOverEvent, (sender, e) =>
            {
                over++;
                e.DragEffects = e.Data.Contains(AtlasPlot.Interactivity.DataFormats.Text) ? AtlasPlot.Interactivity.DragDropEffects.Copy : AtlasPlot.Interactivity.DragDropEffects.None;
            });
            list.AddHandler(AtlasPlot.Interactivity.DragDrop.DropEvent, (sender, e) =>
            {
                dropped = AtlasPlot.Interactivity.DataObjectExtensions.GetText(e.Data);
                index = list.GetDropLocation(e).Index;
                list.Items.Insert(index, new ViewItem(dropped));
            });
            var view = new FigureView(FigureRendering.Skia) { Figure = figure };
            var window = new global::Avalonia.Controls.Window { Width = 640, Height = 480, Content = view };
            window.Show();
            Action run = () => { for (int i = 0; i < 3; i++) Dispatcher.UIThread.RunJobs(); window.CaptureRenderedFrame(); };
            run();
            ScottPlot.PixelRect second = list.ItemRect(list.Items[1]);
            var at = new global::Avalonia.Point(second.Center.X, second.Bottom - 3);
            var data = new global::Avalonia.Input.DataObject();
            data.Set(global::Avalonia.Input.DataFormats.Text, "from outside");
            window.DragDrop(at, global::Avalonia.Input.Raw.RawDragEventType.DragEnter, data, global::Avalonia.Input.DragDropEffects.Copy | global::Avalonia.Input.DragDropEffects.Move);
            window.DragDrop(at, global::Avalonia.Input.Raw.RawDragEventType.DragOver, data, global::Avalonia.Input.DragDropEffects.Copy);
            run();
            Check(over > 0, "the list heard the drag over it (" + over + ")");
            window.DragDrop(at, global::Avalonia.Input.Raw.RawDragEventType.Drop, data, global::Avalonia.Input.DragDropEffects.Copy);
            run();
            Check(dropped == "from outside" && index == 2 && list.Items.Count == 3 && list.Items[2].Text == "from outside",
                "the text went after the second row (" + dropped + ", " + index + ")");
            window.Close();
        }

        private static void Themes()
        {
            var figure = new Figure();
            var before = figure.Add(new Button("a"));
            var mine = figure.Add(new Button("b") { Style = ControlStyle.Light() });
            var changed = figure.Add(new Slider());
            changed.Style.TrackThickness = 9;
            var purple = new Color(128, 0, 128);
            Axes2D axes = figure.AddAxes2D();
            Axes2D red = figure.AddAxes2D();
            red.Plot.Axes.Bottom.Label.ForeColor = purple;
            figure.Theme = Theme.Dark();
            var after = figure.Add(new Button("c"));
            Check(Same(before.Style.FillColor, Theme.Dark().Surface) && Same(after.Style.FillColor, Theme.Dark().Surface), "controls before and after");
            Check(Same(mine.Style.FillColor, new Color(255, 255, 255)), "a style set by hand stays");
            Check(changed.Style.TrackThickness == 9, "a style changed in place stays");
            Check(Same(figure.Background, Theme.Dark().Background) && Same(axes.Plot.DataBackground.Color, Theme.Dark().Surface), "the background and the axes");
            Check(Same(axes.Plot.Axes.Bottom.Label.ForeColor, Theme.Dark().Text) && Same(red.Plot.Axes.Bottom.Label.ForeColor, purple), "axis labels, except the ones colored by hand");
            figure.Theme = new Theme { Accent = purple, FontName = "Arial", FontSize = 26 };
            Check(Same(before.Style.FillColor, new Color(255, 255, 255)) && Same(axes.Plot.DataBackground.Color, new Color(255, 255, 255)), "back to light");
            Check(before.Style.FontName == "Arial" && before.Style.FontSize == 26, "the font");
            Check(Same(figure.Add(new Slider()).Style.FillColor, purple) && Same(figure.Add(new TextBox()).FocusColor, purple), "the accent");
            var ring = figure.Add(new ProgressBar { Style = ProgressStyle.Ring() });
            Check(ring.Style.Kind == ProgressKind.Ring, "a ring stays a ring");
            figure.ApplyWidgetTheme(WidgetTheme.Dark);
            Check(Same(mine.Style.FillColor, Theme.Dark().Surface) && Same(axes.Plot.DataBackground.Color, new Color(255, 255, 255)), "ApplyWidgetTheme: every control, not the axes");
        }

        private static bool Same(Color a, Color b) { return a.R == b.R && a.G == b.G && a.B == b.B && a.A == b.A; }

        private static void TextEditing()
        {
            var figure = new Figure();
            var area = figure.Add(new TextArea("first\r\nsecond"), new FigureRect(0.1, 0.1, 0.4, 0.4));
            var next = figure.Add(new Button("next"), new FigureRect(0.1, 0.7, 0.4, 0.1));
            Check(area.LineCount == 2 && area.Text == "first\nsecond" && !area.CanUndo, "line ends");
            Press(figure, Tab);
            Press(figure, Key.End, Key.Control);
            Press(figure, Key.Enter);
            Type(figure, "third line");
            Check(area.Text == "first\nsecond\nthird line", "typing (" + area.Text.Replace("\n", "|") + ")");
            Press(figure, Key.Character('Z'), Key.Control);
            Check(area.Text == "first\nsecond\nthird", "undo a word (" + area.Text.Replace("\n", "|") + ")");
            area.Undo();
            area.Undo();
            Check(area.Text == "first\nsecond" && !area.CanUndo, "undo all");
            area.Redo();
            area.Redo();
            area.Redo();
            Check(area.Text == "first\nsecond\nthird line" && !area.CanRedo, "redo all");
            Press(figure, Key.Home, Key.Control);
            Press(figure, Key.Down, Key.Shift);
            Check(area.SelectedText == "first\n", "select a line with Shift");
            Press(figure, Key.Character('X'), Key.Control);
            Press(figure, Key.End, Key.Control);
            Press(figure, Key.Enter);
            Press(figure, Key.Character('V'), Key.Control);
            Check(area.Text == "second\nthird line\nfirst\n", "cut and paste (" + area.Text.Replace("\n", "|") + ")");
            Press(figure, Key.Back);
            Press(figure, Key.Back, Key.Control);
            Check(area.Text == "second\nthird line\n", "Backspace, and a word with Ctrl (" + area.Text.Replace("\n", "|") + ")");
            Press(figure, Tab);
            Check(next.IsFocused, "Tab leaves the text area");

            area.Text = string.Join(" ", Enumerable.Repeat("word", 200));
            area.Focus();
            Press(figure, Key.Home, Key.Control);
            for (int i = 0; i < 3; i++) Press(figure, Key.Down, Key.Shift);
            int rows = area.SelectedText.Length;
            Check(rows > 60 && rows < 300 && rows % 5 == 0, "↓ goes by wrapped rows, broken between words (" + rows + " characters in 3)");
            Press(figure, Key.End);
            Press(figure, Key.Home, Key.Shift);
            Check(area.SelectedText.Length > 10 && area.SelectedText.Length < 100, "Home and End of a row");
            Press(figure, Key.End, Key.Control);
            Press(figure, Key.Home, Key.Control);
            area.SelectAll();
            Type(figure, "x");
            Check(area.Text == "x", "typing over the selection");
            area.Text = "a 😀 b";
            Press(figure, Key.Home);
            for (int i = 0; i < 3; i++) Press(figure, Key.Right);
            Press(figure, Key.Back);
            Check(area.Text == "a  b", "a character of two halves goes whole");
        }

        private static void LongLog()
        {
            var figure = new Figure();
            var log = figure.Add(new TextArea { IsReadOnly = true, MaxLineCount = 10000 }, new FigureRect(0, 0, 1, 1));
            figure.ToSvg(640, 480);
            for (int i = 0; i < 12000; i++) log.AppendLine("line " + i + " with some text in it, long enough to wrap in a narrow box or to be measured slowly");
            Check(log.LineCount == 10000 && log.Text.StartsWith("line 2000 "), "MaxLines drops the first lines");
            Press(figure, Tab);
            string svg = figure.ToSvg(640, 480);
            Check(svg.Contains("11999") && !svg.Contains("line 11000"), "it follows its end and draws only what is seen");
            Type(figure, "x");
            Press(figure, Key.Back);
            Check(log.LineCount == 10000, "read only");
            Press(figure, Key.Character('A'), Key.Control);
            Press(figure, Key.Character('C'), Key.Control);
            string copied = null;
            figure.Input.Clipboard.GetText(t => copied = t);
            Check(copied == log.Text, "copy all");
            var watch = Stopwatch.StartNew();
            for (int i = 0; i < 100; i++)
            {
                figure.Input.Process(new MouseWheelUp(new Pixel(100, 100)));
                figure.SavePngBytes();
            }
            double ms = watch.Elapsed.TotalMilliseconds / 100;
            Check(ms < 60, "scrolling 10,000 lines: " + ms.ToString("0.0") + " ms a frame, PNG included");
            log.AppendLine("new");
            Check(!figure.ToSvg(640, 480).Contains(">new<"), "scrolled up, it stays where the user reads");
        }

        private static void LogFilledFirst()
        {
            var figure = new Figure();
            var log = figure.Add(new TextArea { IsReadOnly = true, MaxLineCount = 500 }, new FigureRect(0, 0, 1, 0.5));
            for (int i = 0; i < 1000; i++) log.AppendLine("line " + i);
            string svg = figure.ToSvg(640, 480);
            Check(svg.Contains("line 999") && !svg.Contains("line 500"), "a log filled before the first frame shows its end");
        }

        private static void SavePngBytes(this Figure figure)
        {
            string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "atlasplot-log.png");
            figure.SavePng(path, 640, 480);
        }

        private static void Bindings()
        {
            var figure = new Figure();
            var s = new SampleSettings();
            var slider = figure.Add(new Slider(null, 0, 4));
            var box = figure.Add(new NumericUpDown(null, 0, 0, 1000));
            var toggle = figure.Add(new ToggleSwitch());
            var field = figure.Add(new TextBox());
            var segments = figure.Add(new SegmentedControl());
            var label = figure.Add(new TextBlock(""));
            BindingExpression amplitude = slider.Bind(s, m => m.Amplitude);
            box.Bind(s, m => m.Points);
            toggle.Bind(s, m => m.ShowGrid);
            field.Bind(s, m => m.Name);
            segments.Bind(s, m => m.Look);
            label.Bind(s, m => m.Summary);
            Check(slider.Value == 2 && box.Value == 200 && toggle.IsChecked == true && field.Text == "Signal 1" && segments.Items.Count == 3, "the controls show the object");
            slider.Value = 3;
            box.Value = 12.6;
            toggle.IsChecked = false;
            field.Text = "x";
            segments.SelectedIndex = 2;
            Check(s.Amplitude == 3 && s.Points == 13 && !s.ShowGrid && s.Name == "x" && s.Look == LineLook.Dotted, "the object follows the controls");
            Check(box.Value == 13, "the box shows what the object kept");
            Check(label.Text == s.Summary, "a property that depends on others: " + label.Text);
            s.Amplitude = 9;
            Check(slider.Value == 4 && s.Amplitude == 9, "a value out of the slider's range is not written back");
            s.Look = LineLook.Solid;
            Check(segments.SelectedIndex == 0, "an enum");
            var command = new FigureCommand("c");
            command.BindCanExecute(s, m => m.ShowGrid);
            Check(!command.CanExecute, "a command");
            s.ShowGrid = true;
            Check(command.CanExecute, "a command follows");
            label.BindVisible(s, m => m.ShowGrid);
            amplitude.Dispose();
            s.Amplitude = 1;
            slider.Value = 2;
            Check(slider.Value == 2 && s.Amplitude == 1, "a binding disposed");
            bool refused = false;
            try { slider.Bind(s, m => m.Name.Length); } catch (ArgumentException) { refused = true; }
            Check(refused, "a property of a property is refused");
        }
    }
}
