using System;
using System.Linq;
using AtlasPlot.Icons;
using AtlasPlot.Interactivity;
using AtlasPlot.Interactivity.UserActions;
using AtlasPlot.Controls;
using SkiaSharp;
using Color = ScottPlot.Color;
using Pixel = ScottPlot.Pixel;

namespace AtlasPlot.Cookbook.Pages
{
    [CookbookCategory(33, "ribbon", "Ribbon", "Office's ribbon drawn in the figure: tabs of groups of buttons, galleries and controls, docked along the top so the axes take the rest. Commands (FigureCommand) describe once what a button, a menu item, a quick access button and a shortcut do. The ribbon shrinks its groups when the figure is narrow, minimizes to its tabs, and shows key tips with Alt.")]
    public static class RibbonPage
    {
        // small line icons in the style of the cookbook's SVG assets, drawn with the item's text color
        private static IconSource Svg(string body)
        {
            return IconSource.FromSvg("<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 24 24' fill='none' stroke='currentColor' " +
                "stroke-width='2' stroke-linecap='round' stroke-linejoin='round'>" + body + "</svg>");
        }

        private static IconSource Asset(string name) { return IconSource.FromResource(typeof(SampleData).Assembly, name); }

        private static readonly IconSource GridIcon = Svg("<rect x='3' y='3' width='18' height='18' rx='2'/><path d='M3 9h18M3 15h18M9 3v18M15 3v18'/>");
        private static readonly IconSource ZoomInIcon = Svg("<circle cx='11' cy='11' r='7'/><path d='M21 21l-4.3-4.3M11 8v6M8 11h6'/>");
        private static readonly IconSource ZoomOutIcon = Svg("<circle cx='11' cy='11' r='7'/><path d='M21 21l-4.3-4.3M8 11h6'/>");
        private static readonly IconSource FitIcon = Svg("<path d='M8 3H3v5M16 3h5v5M8 21H3v-5M16 21h5v-5'/>");
        private static readonly IconSource LineIcon = Svg("<path d='M3 3v18h18'/><path d='M7 15l4-4 3 3 5-6'/>");
        private static readonly IconSource BarsIcon = Svg("<path d='M3 3v18h18'/><path d='M8 17v-6M13 17V7M18 17v-4'/>");
        private static readonly IconSource LegendIcon = Svg("<path d='M10 6h11M10 12h11M10 18h11M4 6h2M4 12h2M4 18h2'/>");
        private static readonly IconSource UndoIcon = Svg("<path d='M9 14L4 9l5-5'/><path d='M4 9h11a5 5 0 0 1 0 10h-3'/>");
        private static readonly IconSource RedoIcon = Svg("<path d='M15 14l5-5-5-5'/><path d='M20 9H9a5 5 0 0 0 0 10h3'/>");
        private static readonly IconSource ImageIcon = Svg("<rect x='3' y='3' width='18' height='18' rx='2'/><circle cx='9' cy='9' r='2'/><path d='M21 15l-5-5L5 21'/>");
        private static readonly IconSource PaletteIcon = Svg("<circle cx='12' cy='12' r='9'/><circle cx='8' cy='10' r='1'/><circle cx='12' cy='7' r='1'/><circle cx='16' cy='10' r='1'/>");
        private static readonly IconSource CubeIcon = Svg("<path d='M12 2l9 5v10l-9 5-9-5V7z'/><path d='M12 22V12M3 7l9 5 9-5'/>");

        private static readonly IconSource ScriptIcon = Svg("<path d='M7 3h11v15a3 3 0 0 1-3 3H6a3 3 0 0 1-3-3v-1h9v1a3 3 0 0 0 3 3'/><path d='M7 3v14M10 8h5M10 12h5'/>");

        // a smaller control style for controls inside a ribbon row
        private static ControlStyle Compact()
        {
            ControlStyle style = ControlStyle.Light();
            style.PaddingY = 2;
            style.FontSize = 12;
            style.CornerRadius = 4;
            style.ShadowColor = ScottPlot.Colors.Transparent;
            return style;
        }

        [Recipe("A ribbon", "A Ribbon docked along the top (DockPlacement.Top) takes its height from the figure and the axes take the rest. Tabs hold groups; a group holds large buttons (an icon over the text), medium ones (icon and text in a row) and small ones (icon only), three rows to a column, and any control of the figure (AddControl, here a combo box and a numeric box). Buttons run FigureCommands: the grid toggle is on, and its button shows it. The File button opens ApplicationMenu; QuickAccess puts commands at the right of the tabs. Here the mouse rests on Zoom in.")]
        public static void RibbonRecipe(Figure figure)
        {
            var ribbon = new Ribbon();
            figure.Add(ribbon, DockPlacement.Top);
            Axes2D axes = figure.AddAxes2D();
            var sine = axes.Plot.Add.Signal(SampleData.Sin(200, amplitude: 3).Select(y => y + 4).ToArray());
            sine.LegendText = "Signal";
            axes.Plot.HideLegend();   // until it is asked for

            var grid = FigureCommand.Toggle("Grid", true, on => axes.Plot.Grid.IsVisible = on, GridIcon);
            var zoomIn = new FigureCommand("Zoom in", () => axes.Plot.Axes.ZoomIn(1.25, 1.25), ZoomInIcon) { Shortcut = "Ctrl+Up" };
            var zoomOut = new FigureCommand("Zoom out", () => axes.Plot.Axes.ZoomOut(1.25, 1.25), ZoomOutIcon) { Shortcut = "Ctrl+Down" };
            var fit = new FigureCommand("Fit", () => axes.Plot.Axes.AutoScale(), FitIcon) { Shortcut = "Ctrl+0" };
            var undo = new FigureCommand("Undo", null, UndoIcon) { Shortcut = "Ctrl+Z", CanExecute = false };
            var redo = new FigureCommand("Redo", null, RedoIcon) { Shortcut = "Ctrl+Y", CanExecute = false };

            ribbon.ApplicationMenu.Add(new MenuItem("Save", () => SampleData.Save(figure)).SetIcon(Asset("icon-save.svg")));
            ribbon.QuickAccess.Add(undo);
            ribbon.QuickAccess.Add(redo);

            RibbonTab home = ribbon.AddTab("Home");
            RibbonGroup view = home.AddGroup("View");
            view.AddLarge(fit);
            view.AddMedium(zoomIn);
            view.AddMedium(zoomOut);
            view.AddMedium(grid);
            RibbonGroup line = home.AddGroup("Line", LineIcon);
            line.AddSplit(new FigureCommand("Line", () => sine.IsVisible = !sine.IsVisible, LineIcon), RibbonItemSize.Large,
                new MenuItem("Solid", () => sine.LinePattern = ScottPlot.LinePattern.Solid),
                new MenuItem("Dashed", () => sine.LinePattern = ScottPlot.LinePattern.Dashed),
                new MenuItem("Dotted", () => sine.LinePattern = ScottPlot.LinePattern.Dotted));
            var width = line.AddControl(new NumericUpDown(null, 1.5, 0.5, 8) { Style = Compact(), Increment = 0.5 }, 90, "Width");
            width.ValueChanged += (sender, e) => sine.LineWidth = (float)width.Value;
            var scale = line.AddControl(new ComboBox("Linear", "Log") { Style = Compact() }, 90, "Scale");
            scale.SelectionChanged += (sender, e) => { axes.YScale = scale.SelectedIndex == 1 ? AxisScaleType.Log10 : AxisScaleType.Linear; axes.AutoScale(); };
            line.Launcher = () => Dialog.Show(figure, "Line", "A dialog with every setting of the line goes here.", "Close");
            RibbonGroup show = home.AddGroup("Show");
            show.Add(new RibbonButton(FigureCommand.Toggle("Legend", false, on => { if (on) axes.Plot.ShowLegend(); else axes.Plot.HideLegend(); }, LegendIcon), RibbonItemSize.Large));
            show.AddDropDown("Export", ImageIcon, RibbonItemSize.Large, new MenuItem("PNG", () => SampleData.Save(figure)), new MenuItem("SVG", () => SampleData.Save(figure, "SVG")));
            RibbonGroup theme = ribbon.AddTab("Theme").AddGroup("Theme");
            theme.AddLarge(new FigureCommand("Light", () => figure.Theme = Theme.Light(), PaletteIcon));
            theme.AddLarge(new FigureCommand("Dark", () => figure.Theme = Theme.Dark(), PaletteIcon));

            Simulate.Move(figure.Input, new Pixel(1, 1));   // lays the figure out
            Simulate.Move(figure.Input, new Pixel(70, 40));
        }

        [Recipe("Commands everywhere", "A FigureCommand is written once and used by a ribbon button, a menu item (new MenuItem(command)), a quick access button and a keyboard shortcut. They share its state: CanExecute grays them all out, and a toggle command (FigureCommand.Toggle) shows the same check everywhere. A ribbon binds the shortcuts of its commands in the whole figure: here Ctrl+G turned the grid off, and the menu opened from code shows it unchecked, with the shortcut at the right.")]
        public static void Commands(Figure figure)
        {
            var ribbon = new Ribbon();
            figure.Add(ribbon, DockPlacement.Top);
            Axes2D axes = figure.AddAxes2D();
            axes.Plot.Add.Signal(SampleData.Sin(200, amplitude: 3));

            var grid = FigureCommand.Toggle("Grid", true, on => axes.Plot.Grid.IsVisible = on, GridIcon);
            grid.Shortcut = "Ctrl+G";
            var fit = new FigureCommand("Fit", () => axes.Plot.Axes.AutoScale(), FitIcon) { Shortcut = "Ctrl+0" };
            var clear = new FigureCommand("Clear", () => axes.Plot.Clear(), Asset("icon-trash.svg")) { CanExecute = false };

            RibbonGroup group = ribbon.AddTab("Home").AddGroup("View");
            group.AddLarge(grid);
            group.AddLarge(fit);
            group.AddLarge(clear);
            ribbon.QuickAccess.Add(grid);

            Simulate.Move(figure.Input, new Pixel(1, 1));
            figure.Input.Process(new KeyDown(Key.Control));
            Simulate.Key(figure.Input, Key.Character('G'), new Pixel(300, 300));   // Ctrl+G: the grid goes off
            figure.Input.Process(new KeyUp(Key.Control));
            ContextMenu.Show(figure, new[] { new MenuItem(grid), new MenuItem(fit), new MenuItem(clear) }, new Pixel(330, 220));
        }

        [Recipe("A narrow ribbon", "When there is not room for every group, the ribbon shrinks them one step at a time, all groups before any takes the next step: large buttons become medium, then medium ones lose their text, then a group folds into one button that opens it below. ReductionPriority decides which groups shrink first (higher first, then from the right). Here a ribbon 230 pixels wide: Style shrinks first and folds; OpenGroup opens it as a click on it does.")]
        public static void NarrowRibbon(Figure figure)
        {
            Axes2D axes = figure.AddAxes2D();
            double[] ys = SampleData.Sin(40, amplitude: 3);
            var line = axes.Plot.Add.Signal(ys);
            line.LegendText = "Signal";
            axes.Plot.HideLegend();   // until it is asked for
            var ribbon = new Ribbon();
            figure.Add(ribbon, AnchorPlacement.TopLeft(230, ribbon.DesiredSize.Height, 10));   // 230 pixels on any screen

            RibbonTab home = ribbon.AddTab("Home");
            RibbonGroup view = home.AddGroup("View");
            view.AddLarge(new FigureCommand("Fit", () => axes.Plot.Axes.AutoScale(), FitIcon));
            view.AddMedium(new FigureCommand("Zoom in", () => axes.Plot.Axes.ZoomIn(1.25, 1.25), ZoomInIcon));
            view.AddMedium(new FigureCommand("Zoom out", () => axes.Plot.Axes.ZoomOut(1.25, 1.25), ZoomOutIcon));
            view.AddMedium(FigureCommand.Toggle("Grid", true, on => axes.Plot.Grid.IsVisible = on, GridIcon));
            RibbonGroup plots = home.AddGroup("Plots", LineIcon);
            plots.AddLarge(new FigureCommand("Line", () => line.IsVisible = !line.IsVisible, LineIcon));
            plots.AddLarge(new FigureCommand("Bars", () => axes.Plot.Add.Bars(ys), BarsIcon));
            plots.AddLarge(new FigureCommand("Image", () => SampleData.Save(figure), ImageIcon));
            RibbonGroup style = home.AddGroup("Style", PaletteIcon);
            style.ReductionPriority = 1;
            style.AddLarge(new FigureCommand("Red", () => line.Color = ScottPlot.Colors.Red, PaletteIcon));
            style.AddLarge(FigureCommand.Toggle("Legend", false, on => { if (on) axes.Plot.ShowLegend(); else axes.Plot.HideLegend(); }, LegendIcon));
            style.AddMedium(new FigureCommand("Light theme", () => figure.Theme = Theme.Light()));
            style.AddMedium(new FigureCommand("Dark theme", () => figure.Theme = Theme.Dark()));

            Simulate.Move(figure.Input, new Pixel(1, 1));
            ribbon.OpenGroup(style);
        }

        [Recipe("Groups with no room", "When even folded the groups do not fit, those on the right go behind a » button at the end of the groups; it lists them (also its tooltip), and a choice opens the group below the ribbon. OpenOverflow opens that list as a click on the button does. Here a ribbon 150 pixels wide: only View fits.")]
        public static void GroupsWithNoRoom(Figure figure)
        {
            Axes2D axes = figure.AddAxes2D();
            double[] ys = SampleData.Sin(40, amplitude: 3);
            var line = axes.Plot.Add.Signal(ys);
            line.LegendText = "Signal";
            axes.Plot.HideLegend();   // until it is asked for
            var ribbon = new Ribbon();
            figure.Add(ribbon, AnchorPlacement.TopLeft(150, ribbon.DesiredSize.Height, 10));

            RibbonTab home = ribbon.AddTab("Home");
            RibbonGroup view = home.AddGroup("View");
            view.AddLarge(new FigureCommand("Fit", () => axes.Plot.Axes.AutoScale(), FitIcon));
            view.AddMedium(new FigureCommand("Zoom in", () => axes.Plot.Axes.ZoomIn(1.25, 1.25), ZoomInIcon));
            view.AddMedium(new FigureCommand("Zoom out", () => axes.Plot.Axes.ZoomOut(1.25, 1.25), ZoomOutIcon));
            view.AddMedium(FigureCommand.Toggle("Grid", true, on => axes.Plot.Grid.IsVisible = on, GridIcon));
            RibbonGroup plots = home.AddGroup("Plots", LineIcon);
            plots.AddLarge(new FigureCommand("Line", () => line.IsVisible = !line.IsVisible, LineIcon));
            plots.AddLarge(new FigureCommand("Bars", () => axes.Plot.Add.Bars(ys), BarsIcon));
            plots.AddLarge(new FigureCommand("Image", () => SampleData.Save(figure), ImageIcon));
            RibbonGroup style = home.AddGroup("Style", PaletteIcon);
            style.ReductionPriority = 1;
            style.AddLarge(new FigureCommand("Red", () => line.Color = ScottPlot.Colors.Red, PaletteIcon));
            style.AddLarge(FigureCommand.Toggle("Legend", false, on => { if (on) axes.Plot.ShowLegend(); else axes.Plot.HideLegend(); }, LegendIcon));
            style.AddMedium(new FigureCommand("Light theme", () => figure.Theme = Theme.Light()));
            style.AddMedium(new FigureCommand("Dark theme", () => figure.Theme = Theme.Dark()));

            Simulate.Move(figure.Input, new Pixel(1, 1));
            ribbon.OpenOverflow();
        }

        [Recipe("Galleries", "A RibbonGallery shows its first items in the ribbon and opens all of them in a grid from the arrow at its right; the selected one is outlined, the row in the ribbon is the one that holds it, and SelectionChanged tells when it changes; a click anywhere outside the grid closes it. Items show an IconSource or anything drawn by code (here colormaps), and a ToolTip describes one under its name. An item with an OnClick (or a Click handler) is a button: it runs its action and is not selected, as Reverse here. OpenGallery opens the grid from code. When the ribbon is narrow, the row shows fewer items, then the gallery becomes a button that opens the grid.")]
        public static void Galleries(Figure figure)
        {
            var ribbon = new Ribbon();
            figure.Add(ribbon, DockPlacement.Top);
            Axes2D axes = figure.AddAxes2D();
            var data = new double[40, 60];
            for (int r = 0; r < 40; r++)
                for (int c = 0; c < 60; c++)
                    data[r, c] = Math.Sin(c / 7.0) * Math.Cos(r / 5.0);
            var heatmap = axes.Plot.Add.Heatmap(data);

            RibbonGroup group = ribbon.AddTab("Colors").AddGroup("Colormap", PaletteIcon);
            RibbonGallery gallery = group.AddGallery("Colormap", PaletteIcon);
            ScottPlot.IColormap[] maps =
            {
                new ScottPlot.Colormaps.Viridis(), new ScottPlot.Colormaps.Turbo(), new ScottPlot.Colormaps.Inferno(),
                new ScottPlot.Colormaps.Balance(), new ScottPlot.Colormaps.Haline(), new ScottPlot.Colormaps.Grayscale(),
                new ScottPlot.Colormaps.Thermal(), new ScottPlot.Colormaps.Magma(), new ScottPlot.Colormaps.Algae(),
            };
            string[] names = { "Viridis", "Turbo", "Inferno", "Balance", "Haline", "Gray", "Thermal", "Magma", "Algae" };
            string[] about =
            {
                "Even steps of lightness, from dark blue to yellow", "Many hues, for detail", "Even steps, from black to pale yellow",
                "Two colors around a middle value", "From dark blue to pale yellow", "Black to white",
                "From dark blue to yellow, through purple", "Even steps, from black to pale pink", "Shades of green",
            };
            for (int k = 0; k < maps.Length; k++)
            {
                ScottPlot.IColormap m = maps[k];
                RibbonGalleryItem item = gallery.Add(names[k], (canvas, rect) =>
                {
                    for (int i = 0; i < (int)rect.Width; i++)
                        using (var paint = new SKPaint { Color = ToSk(m.GetColor(i / rect.Width)) })
                            canvas.DrawRect(rect.Left + i, rect.Top, 1.5f, rect.Height, paint);
                });
                item.ToolTip = about[k];   // under the name, when the mouse rests on it
            }
            RibbonGalleryItem reverse = gallery.Add("Reverse", (canvas, rect) =>
            {
                using (var paint = new SKPaint { Color = new SKColor(100, 116, 139), IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 2 })
                {
                    canvas.DrawLine(rect.Left + 6, rect.MidY, rect.Right - 6, rect.MidY, paint);
                    canvas.DrawLine(rect.Left + 6, rect.MidY, rect.Left + 11, rect.MidY - 5, paint);
                    canvas.DrawLine(rect.Left + 6, rect.MidY, rect.Left + 11, rect.MidY + 5, paint);
                    canvas.DrawLine(rect.Right - 6, rect.MidY, rect.Right - 11, rect.MidY - 5, paint);
                    canvas.DrawLine(rect.Right - 6, rect.MidY, rect.Right - 11, rect.MidY + 5, paint);
                }
            });
            reverse.OnClick = () => heatmap.Colormap = new ScottPlot.Colormaps.CustomInterpolated(
                Enumerable.Range(0, 32).Select(i => heatmap.Colormap.GetColor(1 - i / 31.0)).ToArray());
            gallery.SelectionChanged += (sender, e) => heatmap.Colormap = maps[gallery.SelectedIndex];
            gallery.SelectedIndex = 0;

            Simulate.Move(figure.Input, new Pixel(1, 1));
            ribbon.OpenGallery(gallery);   // as a click on the arrow at its right
        }

        [Recipe("Where a gallery opens", "RibbonGallery.PopupPlacement chooses where all the items open: Over the gallery (the default, as Office), BesideGallery, below it, so that it stays in sight and the mouse is on no item, or BesideRibbon, below the whole ribbon. PopupHorizontalOffset and PopupVerticalOffset move it from there, in pixels. In a ribbon along the bottom it opens upward, and in one on a side toward the figure. Here it is below the ribbon, 20 pixels to the right.")]
        public static void GalleryPlaces(Figure figure)
        {
            Axes2D axes = figure.AddAxes2D();
            axes.Plot.Add.Signal(SampleData.Sin(200, amplitude: 3));
            RibbonGallery gallery;
            Ribbon ribbon = SampleRibbon(axes, out gallery);
            figure.Add(ribbon, DockPlacement.Top);

            gallery.PopupPlacement = GalleryPlacement.BesideRibbon;
            gallery.PopupHorizontalOffset = 20;

            Simulate.Move(figure.Input, new Pixel(1, 1));
            ribbon.OpenGallery(gallery);
        }

        [Recipe("Controls of several rows", "AddControl puts any control of the figure in a ribbon group. It takes one row by default; rows: 2 or rows: 3 (RibbonControl.Rows) makes it higher, up to the whole height of the group, as a large button. A panel of three rows holds a layout of your own: here a list, a Grid of labels and boxes, and a slider under a one row combo box. They work the same in a minimized ribbon, whose groups open over the figure.")]
        public static void TallControls(Figure figure)
        {
            var ribbon = new Ribbon();
            figure.Add(ribbon, DockPlacement.Top);
            Axes2D axes = figure.AddAxes2D();
            double[] ys = new double[200];
            var line = axes.Plot.Add.Signal(ys);
            double phase = 0, offset = 4, amplitude = 3;
            Action fill = () => { double[] fresh = SampleData.Sin(200, amplitude, phase); for (int i = 0; i < 200; i++) ys[i] = fresh[i] + offset; axes.Invalidate(); };
            fill();
            RibbonTab home = ribbon.AddTab("Home");

            var patterns = new ListBox();
            patterns.Style.RowHeight = 20;
            foreach (string name in new[] { "Solid", "Dashed", "Dotted", "Densely dashed" }) patterns.Add(name);
            patterns.SelectedItem = patterns.Items[0];
            home.AddGroup("Pattern").AddControl(patterns, 130, rows: 3);
            ScottPlot.LinePattern[] all = { ScottPlot.LinePattern.Solid, ScottPlot.LinePattern.Dashed, ScottPlot.LinePattern.Dotted, ScottPlot.LinePattern.DenselyDashed };
            patterns.SelectionChanged += (sender, e) => { if (patterns.SelectedItem != null) line.LinePattern = all[patterns.Items.IndexOf(patterns.SelectedItem)]; axes.Invalidate(); };

            var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("60,*"), RowDefinitions = new RowDefinitions("*,*,*"), RowSpacing = 2 };
            string[] names = { "Width", "Phase", "Offset" };
            for (int i = 0; i < names.Length; i++)
            {
                var name = new TextBlock(names[i]) { FontSize = 12 };
                var box = new NumericUpDown(null, i == 0 ? 1.5 : i == 1 ? phase : offset, 0, 8) { Style = Compact(), Increment = 0.5 };
                Grid.SetRow(name, i);
                Grid.SetRow(box, i);
                Grid.SetColumn(box, 1);
                grid.Add(name);
                grid.Add(box);
                int field = i;
                box.ValueChanged += (sender, e) =>
                {
                    if (field == 0) line.LineWidth = (float)box.Value;
                    else if (field == 1) phase = box.Value;
                    else offset = box.Value;
                    fill();
                };
            }
            home.AddGroup("Line").AddControl(grid, 150, rows: 3);

            RibbonGroup scale = home.AddGroup("Scale");
            var kind = scale.AddControl(new ComboBox("Linear", "Log") { Style = Compact(), SelectedIndex = 0 }, 110);
            kind.SelectionChanged += (sender, e) => { axes.YScale = kind.SelectedIndex == 1 ? AxisScaleType.Log10 : AxisScaleType.Linear; axes.AutoScale(); };
            var height = scale.AddControl(new Slider(null, 0, 3.5, amplitude), 110, rows: 2);
            height.ValueChanged += (sender, e) => { amplitude = height.Value; fill(); };
        }

        [Recipe("Disabled ribbon items", "Set IsEnabled to false on a ribbon button, a gallery or one item of a gallery, or CanExecute to false on a FigureCommand (which disables everything that shows it, and its shortcut): the text and the picture turn gray and a click does nothing, a drop-down's menu does not open. The ribbon is drawn again by itself. Here Save waits for a change, as the Changed toggle says; the Export menu, one color and the second gallery are disabled.")]
        public static void DisabledItems(Figure figure)
        {
            var ribbon = new Ribbon();
            figure.Add(ribbon, DockPlacement.Top);
            Axes2D axes = figure.AddAxes2D();
            var line = axes.Plot.Add.Signal(SampleData.Sin(200, amplitude: 3));

            var save = new FigureCommand("Save", () => SampleData.Save(figure), Asset("icon-save.svg")) { CanExecute = false, Shortcut = "Ctrl+S" };
            RibbonTab home = ribbon.AddTab("Home");
            RibbonGroup file = home.AddGroup("File");
            file.AddLarge(save);
            file.AddDropDown("Export", ImageIcon, RibbonItemSize.Large, new MenuItem("PNG", null), new MenuItem("SVG", null)).IsEnabled = false;
            file.AddMedium(FigureCommand.Toggle("Changed", false, on => save.CanExecute = on));

            foreach (bool enabled in new[] { true, false })
            {
                RibbonGallery gallery = home.AddGroup(enabled ? "One item disabled" : "Disabled").AddGallery("Color", PaletteIcon);
                gallery.VisibleItems = 3;
                gallery.IsEnabled = enabled;
                Color[] colors = { new Color(37, 99, 235), new Color(220, 38, 38), new Color(22, 163, 74) };
                gallery.SelectionChanged += (sender, e) => line.Color = colors[gallery.SelectedIndex];
                foreach (Color color in colors)
                {
                    Color c = color;
                    gallery.Add(c.ToHex(), (canvas, rect) =>
                    {
                        using (var paint = new SKPaint { Color = ToSk(c), IsAntialias = true })
                            canvas.DrawRoundRect(rect, 4, 4, paint);
                    });
                }
                gallery.Items[1].IsEnabled = !enabled;
            }
        }

        [Recipe("A list gallery", "With ItemLayout = GalleryLayout.List a RibbonGallery shows lines of an icon and a name in columns, as the scripts of Excel: ListRows lines in the ribbon, and in the open gallery each Category under its heading. Here the items are buttons (OnClick). A right click on one, or a finger held on it, opens its ContextMenu; ItemMenuOpening adds to it when it opens, here the same two entries for all of them, Remove for the user's own only.")]
        public static void ListGallery(Figure figure)
        {
            var ribbon = new Ribbon();
            figure.Add(ribbon, DockPlacement.Top);
            Axes2D axes = figure.AddAxes2D();
            var line = axes.Plot.Add.Signal(SampleData.Sin(200, amplitude: 3));
            axes.Plot.Title("Right click a script");

            RibbonTab tab = ribbon.AddTab("Automate");
            var create = new FigureCommand("New") { Icon = ScriptIcon };
            tab.AddGroup("Scripts").AddLarge(create);
            RibbonGallery scripts = tab.AddGroup("Script gallery").AddGallery("Scripts", ScriptIcon);
            scripts.ItemLayout = GalleryLayout.List;

            Action<string, string, Action> add = (category, name, run) =>
            {
                RibbonGalleryItem item = scripts.Add(name, ScriptIcon);
                item.Category = category;
                item.OnClick = () => { run(); axes.Plot.Title("Ran: " + name); axes.Invalidate(); };
            };
            add("My recent scripts", "Thick red line", () => { line.LineWidth = 5; line.LineColor = ScottPlot.Colors.Red; });
            add("Samples", "Dashed line", () => line.LinePattern = ScottPlot.LinePattern.Dashed);
            add("Samples", "Solid line", () => line.LinePattern = ScottPlot.LinePattern.Solid);
            add("Samples", "Blue line of ordinary width", () => { line.LineWidth = 1.5f; line.LineColor = ScottPlot.Colors.Blue; });
            add("Samples", "Hide the grid", () => axes.Plot.Grid.IsVisible = false);
            add("Samples", "Show the grid", () => axes.Plot.Grid.IsVisible = true);
            add("Samples", "Fit the axes to the data", () => axes.Plot.Axes.AutoScale());
            add("Samples", "Zoom out", () => axes.Plot.Axes.ZoomOut(1.5, 1.5));
            int count = 0;
            create.Execute = () => { float width = 1 + ++count; add("My recent scripts", "Line of width " + width, () => line.LineWidth = width); };

            scripts.ItemMenuOpening += (sender, e) =>
            {
                RibbonGalleryItem item = e.Item;
                e.Items.Add(new MenuItem("Run", item.PerformClick));
                e.Items.Add(new MenuItem("Remove", () => scripts.Items.Remove(item)) { IsEnabled = item.Category != "Samples" });
            };

            Simulate.Move(figure.Input, new Pixel(1, 1));
            ribbon.OpenGallery(scripts);   // as a click on the arrow at its right
        }

        private static SKColor ToSk(Color c) { return new SKColor(c.R, c.G, c.B, c.A); }

        [Recipe("Contextual tabs, key tips and a dark ribbon", "A tab with a RibbonContextualGroup shows only while the group's IsVisible is set (Office's Picture Tools when a picture is selected), tinted with its color. Alt (or F10) shows key tips: a letter selects a tab, then a letter runs an item; KeyTip sets the letters, or they come from the text. figure.ApplyWidgetTheme(WidgetTheme.Dark) gives the ribbon its dark style with every other control.")]
        public static void ContextualAndKeyTips(Figure figure)
        {
            var ribbon = new Ribbon();
            figure.Add(ribbon, DockPlacement.Top);
            Axes3D axes = figure.AddAxes3D();
            var sines = axes.Plot.Add.Function((x, y) => Math.Sin(x) * Math.Cos(y), -3, 3, -3, 3, 40, 40);
            sines.ShowEdges = false;

            ribbon.ApplicationMenu.Add(new MenuItem("Save", () => SampleData.Save(figure)));
            RibbonGroup view = ribbon.AddTab("Home").AddGroup("View");
            view.AddLarge(new FigureCommand("Fit", () => axes.AutoScale(), FitIcon));
            view.AddLarge(new FigureCommand("Top", () => axes.Plot.SetView(ViewPreset.XY), GridIcon));
            ribbon.AddTab("Insert").AddGroup("Plots").AddLarge(new FigureCommand("Sphere", () => axes.Plot.Add.Sphere(new Coordinates3D(0, 0, 0), 1, 32, 16), CubeIcon));
            var tools = new RibbonContextualGroup("Surface tools", new Color(217, 119, 6)) { IsVisible = true };
            RibbonGroup surface = ribbon.AddTab("Surface", tools).AddGroup("Surface");
            surface.AddLarge(new FigureCommand("Colors", () => sines.Colormap = new ScottPlot.Colormaps.Turbo(), PaletteIcon));
            surface.AddLarge(FigureCommand.Toggle("Edges", false, on => sines.ShowEdges = on, GridIcon));
            surface.AddMedium(new FigureCommand("With light", () => sines.IsLit = true));
            surface.AddMedium(new FigureCommand("Plain colors", () => sines.IsLit = false));
            figure.ApplyWidgetTheme(WidgetTheme.Dark);

            Simulate.Move(figure.Input, new Pixel(1, 1));
            Simulate.Key(figure.Input, Key.Character('S'), new Pixel(300, 300));   // no key tips yet: nothing happens
            Simulate.Key(figure.Input, Key.Alt, new Pixel(300, 300));              // Alt: the key tips of the tabs
            Simulate.Key(figure.Input, Key.Character('S'), new Pixel(300, 300));   // S: the Surface tab, and its items' tips
        }

        // the tabs and groups of the side and bottom recipes
        private static Ribbon SampleRibbon(Axes2D axes, out RibbonGallery gallery)
        {
            Figure figure = axes.Figure;
            var signal = axes.Plot.GetPlottables().OfType<ScottPlot.Plottables.Signal>().First();
            var ribbon = new Ribbon();
            ribbon.ApplicationMenu.Add(new MenuItem("Save", () => SampleData.Save(figure)).SetIcon(Asset("icon-save.svg")));
            ribbon.QuickAccess.Add(new FigureCommand("Undo", null, UndoIcon) { CanExecute = false });
            RibbonTab home = ribbon.AddTab("Home");
            home.Icon = LineIcon;
            RibbonGroup view = home.AddGroup("View", FitIcon);
            view.AddLarge(new FigureCommand("Fit", () => axes.Plot.Axes.AutoScale(), FitIcon));
            view.AddLarge(new FigureCommand("Zoom in", () => axes.Plot.Axes.ZoomIn(1.25, 1.25), ZoomInIcon));
            view.AddMedium(FigureCommand.Toggle("Grid", true, on => axes.Plot.Grid.IsVisible = on, GridIcon));
            view.AddMedium(new FigureCommand("Zoom out", () => axes.Plot.Axes.ZoomOut(1.25, 1.25), ZoomOutIcon));
            RibbonGroup line = home.AddGroup("Line", LineIcon);
            line.AddSplit(new FigureCommand("Line", () => signal.IsVisible = !signal.IsVisible, LineIcon), RibbonItemSize.Large,
                new MenuItem("Solid", () => signal.LinePattern = ScottPlot.LinePattern.Solid), new MenuItem("Dashed", () => signal.LinePattern = ScottPlot.LinePattern.Dashed));
            line.AddLarge(new FigureCommand("Bars", () => axes.Plot.Add.Bars(new double[] { 1, 3, 2 }), BarsIcon));
            var width = line.AddControl(new NumericUpDown(null, 1.5, 0.5, 8) { Style = Compact(), Increment = 0.5 }, 90, "Width");
            width.ValueChanged += (sender, e) => signal.LineWidth = (float)width.Value;
            line.Launcher = () => Dialog.Show(figure, "Line", "A dialog with every setting of the line goes here.", "Close");
            RibbonGroup colors = home.AddGroup("Colors", PaletteIcon);
            gallery = colors.AddGallery("Palette", PaletteIcon);
            Color[] swatches = { new Color(37, 99, 235), new Color(220, 38, 38), new Color(22, 163, 74), new Color(217, 119, 6), new Color(147, 51, 234), new Color(8, 145, 178) };
            string[] names = { "Blue", "Red", "Green", "Amber", "Violet", "Cyan" };
            for (int k = 0; k < swatches.Length; k++)
            {
                Color c = swatches[k];
                gallery.Add(names[k], (canvas, rect) =>
                {
                    using (var paint = new SKPaint { Color = ToSk(c), IsAntialias = true })
                        canvas.DrawRoundRect(rect, 4, 4, paint);
                });
            }
            gallery.SelectedIndex = 0;
            RibbonGallery palette = gallery;   // an out parameter cannot go into a lambda
            gallery.SelectionChanged += (sender, e) => signal.Color = swatches[palette.SelectedIndex];
            RibbonTab insert = ribbon.AddTab("Insert");
            insert.Icon = ImageIcon;
            insert.AddGroup("Plots").AddLarge(new FigureCommand("Image", () => SampleData.Save(figure), ImageIcon));
            RibbonTab view3d = ribbon.AddTab("3D");
            view3d.Icon = CubeIcon;
            view3d.AddGroup("Scene").AddLarge(new FigureCommand("Surface", () =>
                figure.AddAxes3D(new InsetRect(axes, 0.6, 0.02, 0.38, 0.45)).Plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 30, 30), CubeIcon));
            return ribbon;
        }

        [Recipe("A ribbon at the bottom", "Docked along the bottom (DockPlacement.Bottom) the ribbon is the same, upside down: its tabs are under the groups, and what it opens (a gallery's grid, a folded group, a drop-down menu, the File menu) opens above it. Here the gallery's grid is open.")]
        public static void BottomRibbon(Figure figure)
        {
            Axes2D axes = figure.AddAxes2D();
            axes.Plot.Add.Signal(SampleData.Sin(200, amplitude: 3));
            RibbonGallery gallery;
            Ribbon ribbon = SampleRibbon(axes, out gallery);
            figure.Add(ribbon, DockPlacement.Bottom);

            Simulate.Move(figure.Input, new Pixel(1, 1));
            ribbon.OpenGallery(gallery);
        }

        [Recipe("A ribbon on the side", "Docked on the left or right side (DockPlacement.Left) the ribbon is a rail of tabs, each with its Icon over its title, beside a panel of the selected tab's groups one below the other: a header on top of each group (with its launcher), large and small buttons side by side, medium buttons, galleries and controls on rows of their own. With AutoSize (the default) the panel is as wide as the widest group of its tabs, at most PanelWidth (188) and 45% of the figure, so it is narrow on a phone; AutoSize = false gives RailWidth and PanelWidth exactly. A gallery stands as a column of its first items with its arrow under them (RibbonGallery.Orientation chooses). When the panel is too short, groups fold into their header, which opens the group beside the panel (here Colors, with ReductionPriority 1). The same tabs and commands work on any side.")]
        public static void SideRibbon(Figure figure)
        {
            Axes2D axes = figure.AddAxes2D();
            axes.Plot.Add.Signal(SampleData.Sin(200, amplitude: 3));
            RibbonGallery gallery;
            Ribbon ribbon = SampleRibbon(axes, out gallery);
            ribbon.Tabs[0].Groups[2].ReductionPriority = 1;
            figure.Add(ribbon, DockPlacement.Left);

            Simulate.Move(figure.Input, new Pixel(1, 1));
            if (ribbon.LastRect.Height < 420) ribbon.OpenGroup(ribbon.Tabs[0].Groups[2]);
            Simulate.Move(figure.Input, new Pixel(ribbon.LastRect.Left + 32, ribbon.LastRect.Top + 110));   // over the Insert tab
        }

        [Recipe("A minimized ribbon on the right", "A minimized ribbon on a side is only its rail; a click on a tab opens the tab's panel over the figure, toward it, until something is chosen or the mouse clicks elsewhere. The arrow at the bottom of the rail (or a double click on a tab) restores it.")]
        public static void MinimizedSideRibbon(Figure figure)
        {
            Axes2D axes = figure.AddAxes2D();
            axes.Plot.Add.Signal(SampleData.Sin(200, amplitude: 3));
            RibbonGallery gallery;
            Ribbon ribbon = SampleRibbon(axes, out gallery);
            ribbon.IsMinimized = true;
            ribbon.Style = RibbonStyle.Office();
            figure.Add(ribbon, DockPlacement.Right);

            Simulate.Move(figure.Input, new Pixel(1, 1));
            Simulate.Click(figure.Input, new Pixel(ribbon.LastRect.Right - 32, ribbon.LastRect.Top + 70));   // the Home tab
        }

        [Recipe("A ribbon and a menu bar in a window", "Any panel (a FloatingWindow, a Dialog, a ScrollViewer, a GroupBox) docks children along its edges: Add(child, Dock.Top) gives a ribbon or a menu bar a strip between the title and the footer, and the other children stack in what is left. Docked strips come in the order they were added. A menu bar's menus open over the whole figure; a ribbon's popups stay inside the window.")]
        public static void RibbonInWindow(Figure figure)
        {
            Axes2D axes = figure.AddAxes2D();
            double[] ys = SampleData.Sin(200, amplitude: 3);
            var signal = axes.Plot.Add.Signal(ys);
            signal.LegendText = "Signal";
            axes.Plot.HideLegend();   // until it is asked for
            Color[] colors = { new Color(37, 99, 235), new Color(220, 38, 38) };
            var window = new FloatingWindow("Line tools", 40, 30, 340, 0);
            var bar = new Menu(
                MenuItem.Submenu("File", new MenuItem("Save", () => SampleData.Save(figure))),
                MenuItem.Submenu("View",
                    MenuItem.Check("Grid", true, on => axes.Plot.Grid.IsVisible = on),
                    MenuItem.Check("Legend", false, on => { if (on) axes.Plot.ShowLegend(); else axes.Plot.HideLegend(); })));
            window.Add(bar, Dock.Top);
            var ribbon = new Ribbon();
            RibbonGroup line = ribbon.AddTab("Line").AddGroup("Style");
            line.AddLarge(new FigureCommand("Solid", () => signal.LinePattern = ScottPlot.LinePattern.Solid, LineIcon));
            line.AddLarge(new FigureCommand("Dashed", () => signal.LinePattern = ScottPlot.LinePattern.Dashed, LineIcon));
            line.AddMedium(new FigureCommand("Light theme", () => figure.Theme = Theme.Light()));
            line.AddMedium(new FigureCommand("Dark theme", () => figure.Theme = Theme.Dark()));
            RibbonGroup paints = ribbon.AddTab("Colors").AddGroup("Line");
            paints.AddLarge(new FigureCommand("Blue", () => signal.Color = colors[0], PaletteIcon));
            paints.AddLarge(new FigureCommand("Red", () => signal.Color = colors[1], PaletteIcon));
            window.Add(ribbon, Dock.Top);
            window.Add(new Slider("Width", 0.5, 8, 1.5)).ValueChanged += (sender, e) => signal.LineWidth = (float)((Slider)sender).Value;
            window.Add(new ToggleSwitch("Markers")).IsCheckedChanged += (sender, e) => signal.MarkerSize = ((ToggleSwitch)sender).IsChecked == true ? 6 : 0;
            figure.Add(window);

            Simulate.Move(figure.Input, new Pixel(1, 1));
            bar.OpenMenu(1);
        }

        [Recipe("Gallery orientation", "RibbonGallery.Orientation chooses how a gallery's items stand in the ribbon: Horizontal, a row with the arrow at its right; Vertical, a column with the arrow under it (two short items along the top, three on a side). Left null, a gallery is a row along the top or bottom and a column on a side, where a row would widen the panel. Here the same items both ways.")]
        public static void GalleryOrientation(Figure figure)
        {
            var ribbon = new Ribbon();
            figure.Add(ribbon, DockPlacement.Top);
            Axes2D axes = figure.AddAxes2D();
            var line = axes.Plot.Add.Signal(SampleData.Sin(200, amplitude: 3));
            RibbonTab home = ribbon.AddTab("Home");
            Color[] swatches = { new Color(37, 99, 235), new Color(220, 38, 38), new Color(22, 163, 74), new Color(217, 119, 6), new Color(147, 51, 234) };
            string[] names = { "Blue", "Red", "Green", "Amber", "Violet" };
            foreach (Orientation orientation in new[] { Orientation.Horizontal, Orientation.Vertical })
            {
                RibbonGallery gallery = home.AddGroup(orientation.ToString()).AddGallery("Color", PaletteIcon);
                gallery.Orientation = orientation;
                for (int k = 0; k < swatches.Length; k++)
                {
                    Color c = swatches[k];
                    gallery.Add(names[k], (canvas, rect) =>
                    {
                        using (var paint = new SKPaint { Color = ToSk(c), IsAntialias = true })
                            canvas.DrawRoundRect(rect, 4, 4, paint);
                    });
                }
                gallery.SelectedIndex = 0;
                gallery.SelectionChanged += (sender, e) => line.Color = swatches[gallery.SelectedIndex];
            }
            Simulate.Move(figure.Input, new Pixel(1, 1));
        }

        [Recipe("A minimized ribbon", "IsMinimized (a double click on a tab, or the arrow at the right) leaves only the tabs, and the axes take the room. A click on a tab opens its groups over the figure until something is chosen or the mouse clicks elsewhere. Here the Home tab of a minimized ribbon, opened.")]
        public static void MinimizedRibbon(Figure figure)
        {
            var ribbon = new Ribbon { IsMinimized = true, Style = RibbonStyle.Office() };
            figure.Add(ribbon, DockPlacement.Top);
            Axes2D axes = figure.AddAxes2D();
            var line = axes.Plot.Add.Signal(SampleData.Sin(200, amplitude: 3));

            RibbonTab home = ribbon.AddTab("Home");
            RibbonGroup view = home.AddGroup("View");
            view.AddLarge(new FigureCommand("Fit", () => axes.Plot.Axes.AutoScale(), FitIcon));
            view.AddMedium(new FigureCommand("Zoom in", () => axes.Plot.Axes.ZoomIn(1.25, 1.25), ZoomInIcon));
            view.AddMedium(new FigureCommand("Zoom out", () => axes.Plot.Axes.ZoomOut(1.25, 1.25), ZoomOutIcon));
            home.AddGroup("Plots").AddLarge(new FigureCommand("Line", () => line.IsVisible = !line.IsVisible, LineIcon));
            ribbon.AddTab("Export").AddGroup("Image").AddLarge(new FigureCommand("Save", () => SampleData.Save(figure), ImageIcon));

            Simulate.Move(figure.Input, new Pixel(1, 1));
            Simulate.Click(figure.Input, new Pixel(30, 12));   // the Home tab
        }

        [Recipe("A ribbon built from its lists", "The tabs, groups and buttons are objects with a constructor of no arguments, put in the lists Tabs, Groups and Items: this is the code AtlasPlot.Designer writes. ShowsEmptyGroups draws a group with nothing in it yet (Office leaves it out), to drop buttons in. PartRect tells where a tab, a group or a button is drawn and PartAt what is under a pixel, as a designer needs to select them: here a frame shows the group View, and the button under the mouse is named in the status line.")]
        public static void RibbonFromLists(Figure figure)
        {
            var ribbon = new Ribbon { ShowsEmptyGroups = true };
            var home = new RibbonTab { Header = "Home" };
            var view = new RibbonGroup { Header = "View" };
            var data = new RibbonGroup { Header = "Data" };
            view.Items.Add(new RibbonButton { Text = "Fit", Icon = FitIcon });
            view.Items.Add(new RibbonButton { Text = "Zoom in", Icon = ZoomInIcon, Size = RibbonItemSize.Medium });
            view.Items.Add(new RibbonButton { Text = "Zoom out", Icon = ZoomOutIcon, Size = RibbonItemSize.Medium });
            home.Groups.Add(view);
            home.Groups.Add(data);   // empty: shown with ShowsEmptyGroups
            ribbon.Tabs.Add(home);
            figure.Add(ribbon, DockPlacement.Top);
            var status = new StatusBar();
            figure.Add(status, DockPlacement.Bottom);
            Axes2D axes = figure.AddAxes2D();
            axes.Plot.Add.Signal(SampleData.Sin(200, amplitude: 3));
            Action[] actions = { () => axes.AutoScale(), () => axes.Plot.Axes.ZoomIn(1.25, 1.25), () => axes.Plot.Axes.ZoomOut(1.25, 1.25) };
            for (int i = 0; i < actions.Length; i++)
            {
                Action run = actions[i];
                ((RibbonButton)view.Items[i]).Click += (sender, e) => run();
            }
            figure.Layout(720, 360);

            ScottPlot.PixelRect frame = ribbon.PartRect(view);
            figure.Add(new Border { BorderBrush = new Color(220, 38, 38), BorderThickness = 2, CornerRadius = 4 },
                new PixelPlacement(new ScottPlot.PixelRect(frame.Left - 2, frame.Right + 2, frame.Bottom + 2, frame.Top - 2)));
            ScottPlot.PixelRect fit = ribbon.PartRect(view.Items[0]);
            var under = ribbon.PartAt(new Pixel((fit.Left + fit.Right) / 2, (fit.Top + fit.Bottom) / 2)) as RibbonButton;
            status.Items.Add("Under the mouse: " + (under != null ? under.Text : "nothing"));
        }
    }
}
