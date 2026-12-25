using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using AtlasPlot.Controls;
using AtlasPlot.Designer.Code;
using AtlasPlot.Icons;
using AtlasPlot.Interactivity;
using Color = ScottPlot.Color;

namespace AtlasPlot.Designer.Ui
{
    /// <summary>What the designer asks of the window it is in: files, folders and questions.</summary>
    public interface IDesignerWindow
    {
        /// <summary>A designer file or code-behind to open, or null.</summary>
        string AskOpenFile();

        /// <summary>Where to put a new view (MainView.cs), or null.</summary>
        string AskNewFile();

        /// <summary>A folder (of icons), or null.</summary>
        string AskFolder(string title, string current);

        /// <summary>Image files to choose, or null.</summary>
        string[] AskImages();

        /// <summary>A .csproj to open, or null.</summary>
        string AskProject();

        /// <summary>Windows's small icon of a file or a folder (null: none), for the tree of the project.</summary>
        IconSource ShellIcon(string path, bool folder);

        /// <summary>A file for a property of a control ([DesignerEditor(FilePath)]), or null.</summary>
        string AskFile(string title, string filter);

        /// <summary>A zip file (of icons), or null.</summary>
        string AskZip(string title);

        /// <summary>Yes (true), no (false) or cancel (null) to saving the changes.</summary>
        bool? AskSaveChanges(string file);

        /// <summary>Shows the title of the window.</summary>
        void SetTitle(string title);

        /// <summary>Closes the window.</summary>
        void Exit();
    }

    /// <summary>
    /// The designer, made of AtlasPlot's own controls: the ribbon, the toolbox, the page (<see cref="DesignCanvas"/>), the
    /// outline of the view, the inspector of the selected control with the values its panel keeps, its events, and the
    /// status bar.
    /// </summary>
    public sealed class DesignerView : UserControl
    {
        private readonly DesignSession session = new DesignSession();
        private readonly DesignerSettings settings;
        private readonly IDesignerWindow window;
        private ToolboxIcons icons;

        private readonly TextBox toolboxFilter = new TextBox { PlaceholderText = "Search the toolbox" };
        private readonly TreeView toolbox = new TreeView { CanDragItems = true, ItemsDragEffects = DragDropEffects.Copy, ShowLines = false };
        private readonly DesignCanvas canvas;
        private readonly TreeView outline = new TreeView { CanDragItems = true, ItemsDragEffects = DragDropEffects.Move, ShowLines = true };
        private readonly SegmentedControl tabs = new SegmentedControl("Properties", "Events");
        private readonly TextBox nameBox = new TextBox { PlaceholderText = "Name of the field" };
        private readonly TextBlock typeText = new TextBlock { TextTrimming = TextTrimming.CharacterEllipsis };
        private readonly StackPanel attached = new StackPanel { Spacing = 4 };
        private readonly PropertyGrid inspector = new PropertyGrid();
        private TypeResolver gridNames;
        private ToolboxEntry[] toolboxEntries;
        private string toolboxKey;
        private readonly DockPanel propertiesPage = new DockPanel();
        private readonly ScrollViewer eventsPage = new ScrollViewer { IsVisible = false };
        private readonly Grid eventRows = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), ColumnSpacing = 6, RowSpacing = 4 };
        private readonly TextBlock problems = new TextBlock { Foreground = new Color(185, 28, 28), TextTrimming = TextTrimming.CharacterEllipsis, IsVisible = false };
        private readonly StatusBar status = new StatusBar();
        private readonly NumericUpDown widthBox = new NumericUpDown(null, 800, 100, 8000) { Increment = 10, FormatString = "0" };
        private readonly NumericUpDown heightBox = new NumericUpDown(null, 600, 100, 8000) { Increment = 10, FormatString = "0" };
        private readonly SegmentedControl views = new SegmentedControl("Design", "Designer file", "Code-behind");
        private readonly TextArea code = new TextArea { IsReadOnly = true, IsVisible = false, TextWrapping = TextWrapping.NoWrap };
        private readonly SegmentedControl leftTabs = new SegmentedControl("Toolbox", "Project");
        private readonly DockPanel toolboxPage = new DockPanel();
        private readonly DockPanel projectPage = new DockPanel { IsVisible = false };
        private readonly TreeView projectTree = new TreeView { CanDragItems = true, ItemsDragEffects = DragDropEffects.Copy, ShowLines = true };
        private ProjectInfo openedProject;     // a project opened alone, before any view
        private DateTime projectStamp;
        private FileIcons fileIcons;
        private bool updating;

        /// <summary>A designer in <paramref name="window"/>, remembering what <paramref name="settings"/> keeps.</summary>
        public DesignerView(IDesignerWindow window, DesignerSettings settings)
        {
            this.window = window;
            this.settings = settings;
            Fluent.Dark = !settings.LightDesigner;
            // the Visual Studio Image Library, if it was downloaded or extracted where it is usually found
            string found = null;
            if (settings.IconFolder == null && (found = ToolboxIcons.FindLibrary()) != null) settings.IconFolder = found;
            icons = new ToolboxIcons(settings.IconFolder);
            fileIcons = new FileIcons(icons, window.ShellIcon);
            canvas = new DesignCanvas(session) { ShowsLayoutLines = !settings.HideLayoutLines };
            canvas.SetTheme(settings.DarkPreview);
            Content = Build();
            session.Changed += (s, e) => OnChanged();
            session.SelectionChanged += (s, e) => OnSelection();
            canvas.NodeActivated += (s, e) => GoToMainEvent(e.Node);
            canvas.FilesDropped += (s, e) => SetIconFromFile(e.Node, e.Files[0]);
            canvas.Problem += (s, e) => Say(e);
            FillToolbox();
            ShowNothing();
            if (found != null) Say("Toolbox icons from " + found);
        }

        /// <summary>The session: the view open.</summary>
        public DesignSession Session { get { return session; } }

        /// <summary>The page.</summary>
        public DesignCanvas Canvas { get { return canvas; } }

        /// <summary>The toolbox.</summary>
        public TreeView Toolbox { get { return toolbox; } }

        /// <summary>The outline of the view.</summary>
        public TreeView Outline { get { return outline; } }

        /// <summary>The properties of the control selected.</summary>
        public PropertyGrid Inspector { get { return inspector; } }

        /// <summary>Shows only the controls of the toolbox whose name has <paramref name="text"/>.</summary>
        public void FilterToolbox(string text) { toolboxFilter.Text = text ?? ""; FillToolbox(); }

        /// <summary>The icons of the toolbox.</summary>
        public ToolboxIcons Icons { get { return icons; } }

        #region Layout

        private FigureElement Build()
        {
            widthBox.ValueChanged += (s, e) => SizeChanged();
            heightBox.ValueChanged += (s, e) => SizeChanged();
            BuildRibbon();
            toolbox.Style = Fluent.List();
            projectTree.Style = Fluent.List();
            outline.Style = Fluent.List();

            // the toolbox, or the tree of the project
            var left = new DockPanel();
            DockPanel.SetDock(leftTabs, Dock.Top);
            leftTabs.Margin = new Thickness(0, 0, 0, 8);
            leftTabs.SelectedIndex = 0;
            leftTabs.SelectionChanged += (s, e) => ShowLeft(leftTabs.SelectedIndex);
            DockPanel.SetDock(toolboxFilter, Dock.Top);
            toolboxFilter.Margin = new Thickness(0, 0, 0, 6);
            toolboxFilter.TextChanged += (s, e) => FillToolbox();
            toolbox.ItemActivated += (s, e) => InsertFromToolbox(e.Item.Tag as ToolboxEntry);
            toolboxPage.Children.Add(toolboxFilter);
            toolboxPage.Children.Add(toolbox);
            var projectBar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, Margin = new Thickness(0, 0, 0, 6) };
            var newView = new Button(Fluent.NewView, "View") { ToolTip = "A new view in the folder selected: its .cs and .Designer.cs, added to the project", IconSize = 16 };
            var newFolder = new Button(Fluent.Folder, "Folder") { ToolTip = "A new folder in the folder selected", IconSize = 16 };
            var refresh = new Button(Fluent.Reload, "") { ToolTip = "Read the project again", IconSize = 16 };
            newView.Click += (s, e) => AskNewView();
            newFolder.Click += (s, e) => AskNewFolder();
            refresh.Click += (s, e) => FillProject();
            projectBar.Children.AddRange(new FigureElement[] { newView, newFolder, refresh });
            DockPanel.SetDock(projectBar, Dock.Top);
            projectTree.ItemActivated += (s, e) => OpenProjectItem(e.Item.Tag as ProjectNode);
            projectPage.Children.Add(projectBar);
            projectPage.Children.Add(projectTree);
            var leftPages = new Grid();
            leftPages.Children.Add(toolboxPage);
            leftPages.Children.Add(projectPage);
            left.Children.Add(leftTabs);
            left.Children.Add(leftPages);
            leftCard = Card(left, new Thickness(8, 8, 0, 8));

            // the page, or the code of the view
            var center = new DockPanel();
            views.SelectedIndex = 0;
            views.SelectionChanged += (s, e) => ShowView();
            views.HorizontalAlignment = HorizontalAlignment.Left;
            views.Width = 360;
            views.Margin = new Thickness(0, 0, 0, 8);
            DockPanel.SetDock(views, Dock.Top);
            code.Style.FontName = "Consolas";
            code.Style.FontSize = 12;
            var body = new Grid();
            body.Children.Add(canvas);
            body.Children.Add(code);
            center.Children.Add(views);
            center.Children.Add(body);
            centerCard = Card(center, new Thickness(0, 8, 0, 8));

            // the outline, and the selected control below it
            var right = new Grid { RowDefinitions = new RowDefinitions("2*,6,3*") };
            outline.SelectionChanged += (s, e) =>
            {
                if (updating) return;
                var item = outline.SelectedItem;
                session.Selected = item != null ? item.Tag as DesignNode : null;
            };
            DragDrop.SetAllowDrop(outline, true);
            outline.ItemsDropped += OnOutlineDrop;
            var outlineTitle = new TextBlock("Outline") { FontWeight = FontWeight.Bold, Margin = new Thickness(2, 0, 0, 6) };
            DockPanel.SetDock(outlineTitle, Dock.Top);
            var outlinePanel = new DockPanel();
            outlinePanel.Children.AddRange(new FigureElement[] { outlineTitle, outline });
            right.Children.Add(Card(outlinePanel, new Thickness(0)));
            var split = new GridSplitter { ResizeDirection = GridResizeDirection.Rows };
            Grid.SetRow(split, 1);
            right.Children.Add(split);

            var selection = new DockPanel();
            tabs.SelectedIndex = 0;
            tabs.SelectionChanged += (s, e) =>
            {
                propertiesPage.IsVisible = tabs.SelectedIndex == 0;
                eventsPage.IsVisible = tabs.SelectedIndex == 1;
            };
            DockPanel.SetDock(tabs, Dock.Top);
            tabs.Margin = new Thickness(0, 0, 0, 8);
            DockPanel.SetDock(problems, Dock.Bottom);
            problems.Margin = new Thickness(0, 6, 0, 0);

            var header = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), RowDefinitions = new RowDefinitions("Auto,Auto,Auto"), ColumnSpacing = 8, RowSpacing = 4, Margin = new Thickness(8, 0, 8, 4) };
            var nameLabel = new TextBlock("Name") { VerticalAlignment = VerticalAlignment.Center, Foreground = Fluent.Muted };
            mutedLabels.Add(nameLabel);
            Grid.SetColumn(nameBox, 1);
            nameBox.Submitted += (s, e) => RenameSelected();
            nameBox.LostFocus += (s, e) => RenameSelected();
            var typeLabel = new TextBlock("Type") { VerticalAlignment = VerticalAlignment.Center, Foreground = Fluent.Muted };
            mutedLabels.Add(typeLabel);
            Grid.SetRow(typeLabel, 1);
            Grid.SetRow(typeText, 1);
            Grid.SetColumn(typeText, 1);
            Grid.SetRow(attached, 2);
            Grid.SetColumnSpan(attached, 2);
            header.Children.AddRange(new FigureElement[] { nameLabel, nameBox, typeLabel, typeText, attached });
            DockPanel.SetDock(header, Dock.Top);
            propertiesPage.Children.Add(header);
            propertiesPage.Children.Add(inspector);
            inspector.Names = () => gridNames = session.Doc.Resolver();
            inspector.Commit = (p, code) =>
            {
                DesignNode n = session.Selected;
                if (n == null || updating) return;
                string[] usings = gridNames != null ? gridNames.Added.ToArray() : new string[0];
                Run(() => session.SetProperty(n, p, code, usings));
            };
            inspector.IconRequested = p => { if (session.Selected != null) ShowIconPicker(session.Selected, p.Name); };
            inspector.Problem = Say;
            inspector.FileRequested = (p, use) =>
            {
                string file = window.AskFile(p.Name, p.Filter);
                if (file == null) return;
                // inside the project: relative to it, as the program finds it beside its build or in the project
                if (session.Project != null && Path.GetFullPath(file).StartsWith(session.Project.Folder + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                    file = session.Project.Relative(file);
                use(file);
            };
            eventsPage.Content = eventRows;
            eventRows.Margin = new Thickness(8, 0, 8, 0);
            var pages = new Grid();
            pages.Children.Add(propertiesPage);
            pages.Children.Add(eventsPage);
            selection.Children.AddRange(new FigureElement[] { tabs, problems, pages });
            Border selectionCard = Card(selection, new Thickness(0));
            Grid.SetRow(selectionCard, 2);
            right.Children.Add(selectionCard);
            right.Margin = new Thickness(0, 8, 8, 8);
            rightCard = right;

            main = new Grid { ColumnDefinitions = new ColumnDefinitions(LeftWidth + ",8,*,8," + RightWidth) };
            main.ColumnDefinitions[0].MinWidth = 150;
            main.ColumnDefinitions[4].MinWidth = 260;
            leftSplit = new GridSplitter { ResizeDirection = GridResizeDirection.Columns };
            rightSplit = new GridSplitter { ResizeDirection = GridResizeDirection.Columns };
            Grid.SetColumn(leftSplit, 1);
            Grid.SetColumn(centerCard, 2);
            Grid.SetColumn(rightSplit, 3);
            Grid.SetColumn(right, 4);
            main.Children.AddRange(new FigureElement[] { leftCard, leftSplit, centerCard, rightSplit, right });

            var root = new DockPanel { Background = Fluent.Window };
            rootPanel = root;
            DockPanel.SetDock(status, Dock.Bottom);
            status.Background = Fluent.Window;
            status.BorderBrush = Fluent.Stroke;
            status.Foreground = Fluent.Muted;
            problems.Foreground = Fluent.Danger;
            canvas.Background = Fluent.Stage;
            root.Children.AddRange(new FigureElement[] { status, main });
            status.Items.Add("Open a view or a project, or make a new view (Home > New view)");
            return root;
        }

        private const int LeftWidth = 250, RightWidth = 360;
        private readonly List<Border> cards = new List<Border>();
        private readonly List<TextBlock> mutedLabels = new List<TextBlock>();
        private DockPanel rootPanel;
        private RibbonButton darkDesigner;

        private Border Card(FigureElement content, Thickness margin)
        {
            Border card = Fluent.CardOf(content, margin);
            cards.Add(card);
            return card;
        }

        /// <summary>
        /// The colors of the designer, dark (the default) or light, applied to the ribbon, the cards, the lists and every
        /// control of the designer's figure. The view on the page keeps its own theme.
        /// </summary>
        public void SetDarkDesigner(bool dark)
        {
            Fluent.Dark = dark;
            settings.LightDesigner = !dark;
            ApplyLook();
        }

        private void ApplyLook()
        {
            if (Figure != null) Figure.Theme = Fluent.Theme();
            Ribbon.Style = Fluent.Ribbon();
            Ribbon.Tabs.Clear();
            BuildRibbonTabs();
            toolbox.Style = Fluent.List();
            projectTree.Style = Fluent.List();
            outline.Style = Fluent.List();
            foreach (Border card in cards) { card.Background = Fluent.Card; card.BorderBrush = Fluent.Stroke; }
            foreach (TextBlock t in mutedLabels) t.Foreground = Fluent.Muted;
            problems.Foreground = Fluent.Danger;
            rootPanel.Background = Fluent.Window;
            status.Background = Fluent.Window;
            status.BorderBrush = Fluent.Stroke;
            status.Foreground = Fluent.Muted;
            canvas.Background = Fluent.Stage;
            icons.Forget();
            fileIcons = new FileIcons(icons, window.ShellIcon);
            FillToolbox();
            FillProject();
            FillOutline();
            OnSelection();
            Invalidate();
            if (Figure != null) Figure.Invalidate();
        }
        private Grid main;
        private Border leftCard, centerCard;
        private Grid rightCard;
        private GridSplitter leftSplit, rightSplit;
        private RibbonButton leftToggle, rightToggle, lightPage, darkPage;

        /// <summary>The ribbon of the designer, docked at the top of its window.</summary>
        public Ribbon Ribbon { get; private set; }

        /// <summary>True while the toolbox and the tree of the project are shown.</summary>
        public bool IsLeftPanelVisible { get { return leftCard.IsVisible; } }

        /// <summary>True while the outline and the properties are shown.</summary>
        public bool IsRightPanelVisible { get { return rightCard.IsVisible; } }

        /// <summary>Shows or hides the panel of the toolbox and the tree of the project.</summary>
        public void SetLeftPanel(bool shown)
        {
            leftCard.IsVisible = shown;
            leftSplit.IsVisible = shown;
            main.ColumnDefinitions[0].MinWidth = shown ? 150 : 0;
            main.ColumnDefinitions[0].Width = new GridLength(shown ? LeftWidth : 0);
            main.ColumnDefinitions[1].Width = new GridLength(shown ? 8 : 0);
            centerCard.Margin = new Thickness(shown ? 0 : 8, 8, centerCard.Margin.Right, 8);
            if (leftToggle != null) leftToggle.IsChecked = shown;
            main.Invalidate();
            if (Ribbon != null) Ribbon.Invalidate();
        }

        /// <summary>Shows or hides the panel of the outline and the properties.</summary>
        public void SetRightPanel(bool shown)
        {
            rightCard.IsVisible = shown;
            rightSplit.IsVisible = shown;
            main.ColumnDefinitions[4].MinWidth = shown ? 260 : 0;
            main.ColumnDefinitions[4].Width = new GridLength(shown ? RightWidth : 0);
            main.ColumnDefinitions[3].Width = new GridLength(shown ? 8 : 0);
            centerCard.Margin = new Thickness(centerCard.Margin.Left, 8, shown ? 0 : 8, 8);
            if (rightToggle != null) rightToggle.IsChecked = shown;
            main.Invalidate();
            if (Ribbon != null) Ribbon.Invalidate();
        }

        private void BuildRibbon()
        {
            Ribbon = new Ribbon { Style = Fluent.Ribbon() };
            BuildRibbonTabs();
        }

        private void BuildRibbonTabs()
        {

            RibbonTab home = Ribbon.AddTab("Home");
            RibbonGroup file = home.AddGroup("File");
            file.AddLarge("New view", Fluent.NewView).Click += (s, e) => NewFile();
            file.AddLarge("Open", Fluent.Open).Click += (s, e) => OpenFile();
            file.AddLarge("Save", Fluent.Save).Click += (s, e) => Save();
            file.AddMedium("Open a project", Fluent.Project).Click += (s, e) => { string p = window.AskProject(); if (p != null) OpenProject(p); };
            var recent = new List<MenuItem>();
            foreach (string f in settings.RecentFiles)
            {
                string path = f;
                recent.Add(new MenuItem(Path.GetFileName(path) + "   " + Path.GetDirectoryName(path), () => Open(path)));
            }
            if (recent.Count > 0) file.AddDropDown("Recent", Fluent.Open, RibbonItemSize.Medium, recent.ToArray());

            RibbonGroup edit = home.AddGroup("Edit");
            edit.AddLarge("Undo", Fluent.Undo).Click += (s, e) => Undo();
            edit.AddMedium("Redo", Fluent.Redo).Click += (s, e) => Redo();
            edit.AddMedium("Delete", Fluent.Delete).Click += (s, e) => DeleteSelected();
            edit.AddMedium("Panel above", Fluent.SelectParent).Click += (s, e) => { if (session.Selected != null && session.Selected.Parent != null) session.Selected = session.Selected.Parent; };
            edit.AddMedium("Move up", Fluent.MoveUp).Click += (s, e) => Run(() => session.Shift(session.Selected, -1));
            edit.AddMedium("Move down", Fluent.MoveDown).Click += (s, e) => Run(() => session.Shift(session.Selected, 1));

            RibbonGroup panels = home.AddGroup("Panels");
            leftToggle = panels.AddLarge("Toolbox", Fluent.LeftPanel);
            leftToggle.Kind = RibbonButtonKind.Toggle;
            leftToggle.IsChecked = leftCard == null || leftCard.IsVisible;
            leftToggle.ToolTip = "Show or hide the toolbox and the tree of the project";
            leftToggle.Click += (s, e) => SetLeftPanel(leftToggle.IsChecked);
            rightToggle = panels.AddLarge("Properties", Fluent.RightPanel);
            rightToggle.Kind = RibbonButtonKind.Toggle;
            rightToggle.IsChecked = rightCard == null || rightCard.IsVisible;
            rightToggle.ToolTip = "Show or hide the outline and the properties";
            rightToggle.Click += (s, e) => SetRightPanel(rightToggle.IsChecked);

            RibbonTab page = Ribbon.AddTab("Page");
            RibbonGroup size = page.AddGroup("Size");
            size.AddControl(widthBox, 130, "Width");
            size.AddControl(heightBox, 130, "Height");
            RibbonGroup zoomGroup = page.AddGroup("Zoom");
            var zoom = new ComboBox("Fit", "50%", "75%", "100%", "150%", "200%") { SelectedIndex = 0 };
            zoom.SelectionChanged += (s, e) =>
            {
                float[] zooms = { 0, 0.5f, 0.75f, 1, 1.5f, 2 };
                canvas.Zoom = zooms[Math.Max(0, zoom.SelectedIndex)];
            };
            zoomGroup.AddLarge("Fit", Fluent.Fit).Click += (s, e) => { zoom.SelectedIndex = 0; canvas.Zoom = 0; };
            zoomGroup.AddControl(zoom, 100, "Zoom");
            RibbonGroup show = page.AddGroup("Show");
            RibbonButton lines = show.AddLarge("Layout lines", Fluent.LayoutLines);
            lines.Kind = RibbonButtonKind.Toggle;
            lines.IsChecked = canvas.ShowsLayoutLines;
            lines.ToolTip = "The panels in dashed lines: their bounds, and the rows and columns of each grid";
            lines.Click += (s, e) => { canvas.ShowsLayoutLines = lines.IsChecked; settings.HideLayoutLines = !lines.IsChecked; };
            RibbonGroup theme = page.AddGroup("Theme");
            lightPage = theme.AddLarge("Light", Fluent.Light);
            darkPage = theme.AddLarge("Dark", Fluent.Moon);
            lightPage.Kind = darkPage.Kind = RibbonButtonKind.Toggle;
            lightPage.IsChecked = !settings.DarkPreview;
            darkPage.IsChecked = settings.DarkPreview;
            lightPage.Click += (s, e) => SetDark(false);
            darkPage.Click += (s, e) => SetDark(true);

            RibbonTab tools = Ribbon.AddTab("Tools");
            RibbonGroup library = tools.AddGroup("Icons");
            library.AddLarge("Visual Studio library", Fluent.Library).Click += (s, e) => ChooseIconZip();
            library.AddMedium("Folder of icons", Fluent.Folder).Click += (s, e) => ChooseIconFolder();
            library.AddMedium("Designer's glyphs", Fluent.Glyphs).Click += (s, e) => SetIconFolder(null);
            RibbonGroup build = tools.AddGroup("Project");
            build.AddLarge("Load the build", Fluent.Reload).Click += (s, e) => ReloadBuild();
            RibbonGroup look = tools.AddGroup("Designer");
            darkDesigner = look.AddLarge("Dark", Fluent.Dark ? Fluent.Moon : Fluent.Light);
            darkDesigner.Kind = RibbonButtonKind.Toggle;
            darkDesigner.IsChecked = Fluent.Dark;
            darkDesigner.ToolTip = "The colors of the designer; the views keep their own theme";
            darkDesigner.Click += (s, e) => SetDarkDesigner(darkDesigner.IsChecked);
        }

        #endregion

        #region Files

        /// <summary>Opens a view; false if it could not be read.</summary>
        public bool Open(string path)
        {
            if (!AskToSave()) return false;
            try
            {
                session.Open(path);
                settings.AddRecent(session.FilePath);
                Say(session.Status);
                return true;
            }
            catch (Exception e)
            {
                Say("Not opened: " + LiveTree.Message(e));
                return false;
            }
        }

        /// <summary>Asks for a view and opens it.</summary>
        public void OpenFile()
        {
            string path = window.AskOpenFile();
            if (path != null) Open(path);
        }

        /// <summary>Asks where to make a new view and makes it.</summary>
        public void NewFile()
        {
            if (!AskToSave()) return;
            string path = window.AskNewFile();
            if (path == null) return;
            Run(() =>
            {
                if (File.Exists(CodeBehind.DesignerPathOf(path))) { session.Open(path); return; }
                session.New(path);
                settings.AddRecent(session.FilePath);
            });
        }

        /// <summary>Saves the view; false if there is none or it failed.</summary>
        public bool Save()
        {
            if (session.Doc == null) return false;
            try
            {
                session.Save();
                Say(session.Status);
                UpdateTitle();
                return true;
            }
            catch (Exception e)
            {
                Say("Not saved: " + LiveTree.Message(e));
                return false;
            }
        }

        /// <summary>Asks to save the changes, if any; false if the user cancelled.</summary>
        public bool AskToSave()
        {
            if (session.Doc == null || !session.IsDirty) return true;
            bool? answer = window.AskSaveChanges(Path.GetFileName(session.FilePath));
            if (answer == null) return false;
            return answer == false || Save();
        }

        /// <summary>
        /// Called a few times a second by the window: a newer build of the project is loaded, and a file changed by another
        /// program (Visual Studio) is read again when the designer has no changes of its own.
        /// </summary>
        public void Poll()
        {
            if (session.Doc == null) return;
            try
            {
                RedrawIfZoomed();
                if (session.LoadProjectBuild())
                {
                    FillToolbox();
                    FillProject();
                    Say("The build of the project was loaded again");
                }
                if (session.ViewFilesChanged())
                {
                    session.Rebuild();
                    Say("Drawn again: a view in this one was changed");
                }
                ProjectInfo project = CurrentProject;
                if (project != null && project.Stamp != projectStamp) { project.Reload(); FillProject(); }
                if (session.ChangedOnDisk())
                {
                    if (!session.IsDirty) { session.Reload(); Say("Read again: " + Path.GetFileName(session.FilePath) + " was changed by another program"); }
                    else Say(Path.GetFileName(session.FilePath) + " was changed by another program; saving here will replace that change");
                }
            }
            catch (Exception e) { Say(LiveTree.Message(e)); }
        }

        private void ReloadBuild()
        {
            if (session.Project == null) { Say("No project found above the file"); return; }
            if (!session.LoadProjectBuild()) { Say(session.Project.OutputAssembly() == null ? "The project is not built yet" : "The build loaded is the newest"); return; }
            FillToolbox();
            FillProject();
            Say("The build of the project was loaded again");
        }

        /// <summary>
        /// Has the preview draw the page again when the canvas shows it at another scale (zoom, size of the window), so it is
        /// sharp; true if it did.
        /// </summary>
        public bool RedrawIfZoomed()
        {
            float scale = canvas.TakeWantedScale();
            if (scale <= 0 || session.Doc == null) return false;
            session.Redraw(scale);
            return true;
        }

        #endregion

        #region Commands

        /// <summary>Undoes the last change.</summary>
        public void Undo() { Run(session.Undo); }

        /// <summary>Does again the change undone.</summary>
        public void Redo() { Run(session.Redo); }

        /// <summary>Deletes the selected control.</summary>
        public void DeleteSelected() { Run(() => session.Delete(session.Selected)); }

        /// <summary>True when a field of the designer (a text box) has the keyboard: its keys are its own.</summary>
        public bool IsTyping
        {
            get
            {
                Figure f = Figure;
                var focused = f != null ? f.Input.KeyboardFocus as FigureElement : null;
                return focused is TextBox || focused is NumericUpDown || focused is AutoCompleteBox;
            }
        }

        private void Run(Action action)
        {
            try { action(); }
            catch (Exception e) { Say(LiveTree.Message(e)); }
            if (session.Status != null) Say(session.Status);
        }

        private void SetDark(bool dark)
        {
            settings.DarkPreview = dark;
            canvas.SetTheme(dark);
            if (lightPage != null) { lightPage.IsChecked = !dark; darkPage.IsChecked = dark; Ribbon.Invalidate(); }
        }

        private void ChooseIconFolder()
        {
            string folder = window.AskFolder("The folder of the Visual Studio Image Library (or other icons named as the controls)", settings.IconFolder);
            if (folder != null) SetIconFolder(folder);
        }

        private void ChooseIconZip()
        {
            string zip = window.AskZip("The zip of the Visual Studio Image Library, as downloaded");
            if (zip != null) SetIconFolder(zip);
        }

        /// <summary>Uses the icons of <paramref name="folder"/> in the toolbox (null: the designer's own).</summary>
        public void SetIconFolder(string folder)
        {
            settings.IconFolder = folder;
            icons = new ToolboxIcons(folder);
            fileIcons = new FileIcons(icons, window.ShellIcon);
            FillToolbox();
            FillOutline();
            FillProject();
            Say(folder == null ? "The toolbox shows the designer's own icons" : icons.Count + " icons found in " + folder);
        }

        private void SizeChanged()
        {
            if (updating || session.Doc == null) return;
            Run(() => session.SetDesignSize((int)widthBox.Value, (int)heightBox.Value));
        }

        private void InsertFromToolbox(ToolboxEntry type)
        {
            if (type == null || session.Doc == null) return;
            DesignNode target = session.Selected ?? session.Doc.Root;
            while (target != null && !DesignTypes.CanTake(target.Slot, target.Children.Count)) target = target.Parent;
            if (target == null) { Say("Select a panel that can hold one more control"); return; }
            Run(() => session.Insert(type, target));
        }

        private void RenameSelected()
        {
            DesignNode n = session.Selected;
            if (updating || n == null || nameBox.Text == n.Field) return;
            try { session.Rename(n, nameBox.Text); Say(session.Status); }
            catch (Exception e) { Say(LiveTree.Message(e)); nameBox.Text = n.Field; }
        }

        private void GoToMainEvent(DesignNode n)
        {
            if (n == null) return;
            string[] main = { "Click", "ValueChanged", "TextChanged", "SelectionChanged", "IsCheckedChanged", "ColorChanged", "ItemActivated" };
            EventDescription[] events = session.Selected == n ? session.Last.Events : session.Host.Describe(n.Field, session.FilePath).Events;
            EventDescription e = main.Select(m => events.FirstOrDefault(x => x.Name == m)).FirstOrDefault(x => x != null);
            ShowPage(true);
            if (e == null) return;
            DesignEvent had = n.Events.FirstOrDefault(x => x.Name == e.Name);
            if (had != null) { Say(n.Field + "." + e.Name + " → " + had.Handler + " in " + Path.GetFileName(session.Behind.Path)); return; }
            Run(() => session.SetHandler(n, e.Name, DesignSession.HandlerName(n, e.Name)));
        }

        private void OnOutlineDrop(object sender, ItemsDroppedEventArgs e)
        {
            DesignNode parent = e.Location.Parent != null ? e.Location.Parent.Tag as DesignNode : null;
            if (parent == null) { session.Rebuild(); return; }   // nothing goes beside the root
            int index = e.Location.Index;
            Run(() =>
            {
                foreach (ViewItem item in e.Items)
                {
                    var node = item.Tag as DesignNode;
                    var type = item.Tag as ToolboxEntry;
                    if (node != null) session.Move(node, parent, index++);
                    else if (type != null) session.Insert(type, parent, index++);
                }
            });
            if (session.Status != null) session.Rebuild();
        }

        private void SetIconFromFile(DesignNode node, string file, string property = "Icon")
        {
            if (session.Project == null) { Say("No project found above the file: the image cannot be embedded"); return; }
            Run(() =>
            {
                // an image of the project is embedded where it is; one from outside is copied to its Icons folder first
                if (Path.GetFullPath(file).StartsWith(session.Project.Folder, StringComparison.OrdinalIgnoreCase))
                    session.SetIcon(node, property, new ProjectImage { FullPath = file, RelativePath = session.Project.Relative(file) });
                else session.ImportIcon(node, property, Path.GetFileName(file), File.ReadAllBytes(file));
            });
        }

        #endregion

        #region Project

        /// <summary>The project shown in the tree: that of the view open, or one opened alone.</summary>
        public ProjectInfo CurrentProject { get { return session.Project ?? openedProject; } }

        /// <summary>The tree of the project.</summary>
        public TreeView ProjectTreeView { get { return projectTree; } }

        /// <summary>Shows the toolbox (0) or the tree of the project (1).</summary>
        public void ShowLeft(int which)
        {
            leftTabs.SelectedIndex = which;
            toolboxPage.IsVisible = which == 0;
            projectPage.IsVisible = which == 1;
        }

        /// <summary>Shows the tree of a project with no view open yet, to make one or open one.</summary>
        public void OpenProject(string csproj)
        {
            try
            {
                openedProject = ProjectInfo.Load(csproj);
                FillProject();
                ShowLeft(1);
                Say("Project " + Path.GetFileName(csproj) + ": open a view, or make one with New view");
            }
            catch (Exception e) { Say("Not opened: " + LiveTree.Message(e)); }
        }

        private void FillProject()
        {
            ProjectInfo project = CurrentProject;
            projectTree.Items.Clear();
            if (project == null) return;
            projectStamp = project.Stamp;
            ProjectNode root;
            try { root = ProjectTree.Build(project); }
            catch (Exception e) { Say("The project is not read: " + LiveTree.Message(e)); return; }
            string open = session.FilePath;
            projectTree.Items.Add(TreeItem(root, open));
            projectTree.Invalidate();
        }

        private TreeViewItem TreeItem(ProjectNode node, string open)
        {
            string detail = ReferenceDetail(node);
            TreeViewItem item = detail != null ? new TreeViewItem(node.Name, detail) : new TreeViewItem(node.Name);
            item.Tag = node;
            item.Icon = fileIcons.For(node);
            foreach (ProjectNode c in node.Children) item.Items.Add(TreeItem(c, open));
            // the project and the folders of the view open are open
            bool holdsOpen = open != null && node.FullPath.Length > 0 && open.StartsWith(node.FullPath.TrimEnd('\\', '/') + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
            item.IsExpanded = node.Kind == ProjectNodeKind.Project || holdsOpen;
            return item;
        }

        // what the preview did with a library (loaded, its controls), or what the project file says of it
        private string ReferenceDetail(ProjectNode node)
        {
            if (node.Kind != ProjectNodeKind.Reference) return null;
            ReferenceStatus found = session.Last.References.FirstOrDefault(r => string.Equals(r.Name, node.Name, StringComparison.OrdinalIgnoreCase));
            if (found == null) return node.Detail;
            if (found.Controls > 0) return found.Controls + (found.Controls == 1 ? " control" : " controls");
            return found.Status == "loaded" || found.Status == "of .NET" || found.Status.StartsWith("no controls", StringComparison.Ordinal) || found.Status == "the designer's own" ? node.Detail : found.Status;
        }

        // the folder new files go in: the one selected, or that of the file selected, or the project
        private ProjectNode TargetFolder()
        {
            ProjectNode root = projectTree.Items.Count > 0 ? projectTree.Items[0].Tag as ProjectNode : null;
            var selected = projectTree.SelectedItem != null ? projectTree.SelectedItem.Tag as ProjectNode : null;
            if (selected == null || root == null) return root;
            if (selected.IsContainer) return selected;
            return root.SelfAndDescendants().FirstOrDefault(n => n.IsContainer && n.Children.Contains(selected))
                ?? root.SelfAndDescendants().FirstOrDefault(n => n.IsContainer && n.Children.Any(c => c.Children.Contains(selected))) ?? root;
        }

        private void OpenProjectItem(ProjectNode node)
        {
            if (node == null) return;
            switch (node.Kind)
            {
                case ProjectNodeKind.View:
                case ProjectNodeKind.Designer:
                    Open(node.FullPath);
                    return;
                case ProjectNodeKind.CSharp:
                    Say(node.Name + " is not a view (it has no .Designer.cs): open it in Visual Studio");
                    return;
                case ProjectNodeKind.Image:
                    DesignNode n = session.Selected;
                    if (n != null && session.Host.Describe(n.Field, session.FilePath).Properties.Any(p => p.Name == "Icon" && p.Kind == PropertyKind.Icon)) Run(() => session.SetIcon(n, "Icon", new ProjectImage { FullPath = node.FullPath, RelativePath = node.RelativePath }));
                    else Say("Select a control with an icon, then double click the image (or drag it to the control)");
                    return;
            }
        }

        /// <summary>
        /// Makes a view <paramref name="name"/> (a class name) in <paramref name="folder"/> of the project: its two files, in the
        /// namespace of the folder, added to the project, and opens it. False if it could not.
        /// </summary>
        public bool NewViewIn(ProjectNode folder, string name)
        {
            name = (name ?? "").Trim();
            if (name.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)) name = name.Substring(0, name.Length - 3);
            if (!CSharpText.IsIdentifier(name)) { Say(name + " is not a name for a class"); return false; }
            string path = Path.Combine(folder.FullPath, name + ".cs");
            if (File.Exists(path) || File.Exists(CodeBehind.DesignerPathOf(path))) { Say(name + ".cs is already in " + (folder.RelativePath.Length > 0 ? folder.RelativePath : "the project")); return false; }
            if (!AskToSave()) return false;
            try
            {
                session.New(path);
                settings.AddRecent(session.FilePath);
                session.CurrentProjectReload();
                FillProject();
                Say(session.Status);
                return true;
            }
            catch (Exception e) { Say("Not made: " + LiveTree.Message(e)); return false; }
        }

        /// <summary>Makes a folder <paramref name="name"/> in <paramref name="parent"/> of the project; false if it could not.</summary>
        public bool NewFolderIn(ProjectNode parent, string name)
        {
            ProjectInfo project = CurrentProject;
            name = (name ?? "").Trim();
            if (project == null || name.Length == 0 || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) { Say("Not a name for a folder: " + name); return false; }
            try
            {
                project.AddFolder(parent.RelativePath.Length > 0 ? parent.RelativePath + "\\" + name : name);
                project.Reload();
                FillProject();
                Say("New folder " + name);
                return true;
            }
            catch (Exception e) { Say("Not made: " + LiveTree.Message(e)); return false; }
        }

        private void AskNewView()
        {
            ProjectNode folder = TargetFolder();
            if (folder == null) { Say("Open a project or a view first (File > Open a project)"); return; }
            AskName("New view in " + (folder.RelativePath.Length > 0 ? folder.RelativePath : folder.Name), "The name of its class", NextName(folder, "View"), name => NewViewIn(folder, name));
        }

        private void AskNewFolder()
        {
            ProjectNode folder = TargetFolder();
            if (folder == null) { Say("Open a project or a view first (File > Open a project)"); return; }
            AskName("New folder in " + (folder.RelativePath.Length > 0 ? folder.RelativePath : folder.Name), "Its name", "NewFolder", name => NewFolderIn(folder, name));
        }

        private static string NextName(ProjectNode folder, string stem)
        {
            for (int i = 1; ; i++)
                if (!File.Exists(Path.Combine(folder.FullPath, stem + i + ".cs"))) return stem + i;
        }

        // a dialog asking for a name
        private void AskName(string title, string hint, string initial, Action<string> done)
        {
            if (Figure == null) return;
            var box = new TextBox { Text = initial, PlaceholderText = hint };
            var dialog = new Dialog(title, null, "OK", "Cancel") { PreferredWidth = 380, Content = box };
            dialog.Closed += (s, e) => { if (dialog.Result == "OK") done(box.Text); };
            dialog.Show(Figure);
            box.Focus();
            box.SelectAll();
        }

        #endregion

        /// <summary>Shows the page (0), the code of the designer file (1) or the code-behind (2).</summary>
        public void ShowCode(int which)
        {
            views.SelectedIndex = which;
            ShowView();
        }

        /// <summary>The code shown, when a code is shown.</summary>
        public string CodeShown { get { return code.IsVisible ? code.Text : null; } }

        private void ShowView()
        {
            int which = Math.Max(0, views.SelectedIndex);
            canvas.IsVisible = which == 0;
            code.IsVisible = which > 0;
            FillCode();
        }

        // the code of the view as it will be saved, or the code-behind as it is on disk; at the selected control
        private void FillCode()
        {
            if (!code.IsVisible) return;
            string text = "";
            if (session.Doc != null)
            {
                if (views.SelectedIndex == 1) text = DesignerFile.Write(session.Doc);
                else if (session.Behind != null) text = session.Behind.Exists ? File.ReadAllText(session.Behind.Path) : "// " + Path.GetFileName(session.Behind.Path) + " does not exist yet: it is made with the first handler";
            }
            text = text.Replace("\r\n", "\n");
            if (code.Text != text) code.Text = text;
            DesignNode n = session.Selected;
            if (n == null) return;
            string[] lines = text.Split('\n');
            string mark = views.SelectedIndex == 1 ? "// " + n.Field : n.Field;
            int at = Array.FindIndex(lines, l => views.SelectedIndex == 1 ? l.Trim() == mark : l.Contains(mark));
            if (at < 0 && views.SelectedIndex == 1) at = Array.FindIndex(lines, l => l.Contains(" " + n.Field + ";"));
            if (at >= 0) code.ScrollToLine(Math.Max(0, at - 2));
        }

        /// <summary>Shows the properties (false) or the events (true) of the selected control.</summary>
        public void ShowPage(bool events)
        {
            tabs.SelectedIndex = events ? 1 : 0;
            propertiesPage.IsVisible = !events;
            eventsPage.IsVisible = events;
        }

        #region Updates

        private void Say(string text)
        {
            if (text == null) return;
            status.Items.Clear();
            status.Items.Add(text);
            status.Invalidate();
            UpdateTitle();
        }

        private void UpdateTitle()
        {
            window.SetTitle(session.FilePath == null ? "AtlasPlot Designer" : Path.GetFileName(session.FilePath) + (session.IsDirty ? " *" : "") + " - AtlasPlot Designer");
        }

        private void ShowNothing()
        {
            inspector.Show(null);
            eventRows.Children.Clear();
            attached.Children.Clear();
        }

        private void OnChanged()
        {
            if (session.Project != null && (openedProject == null || openedProject.Path != session.Project.Path || projectTree.Items.Count == 0))
            {
                openedProject = null;
                FillProject();
            }
            updating = true;
            try
            {
                widthBox.Value = session.Doc.DesignWidth;
                heightBox.Value = session.Doc.DesignHeight;
            }
            finally { updating = false; }
            canvas.Refresh();
            FillOutline();
            OnSelection();
            FillCode();
            UpdateTitle();
        }

        private void OnSelection()
        {
            updating = true;
            try
            {
                DesignNode n = session.Selected;
                ViewItem item = Find(outline.Items, n);
                if (item != null && outline.SelectedItem != item) { outline.Select(item); outline.ScrollIntoView(item); }
                bool isView = n != null && n == session.Doc.View;
                nameBox.Text = isView ? session.Doc.ClassName : n != null ? n.Field : "";
                nameBox.IsEnabled = n != null && !isView;
                typeText.Text = isView ? "UserControl: the view itself (this)" : n != null ? n.TypeName + (n.Info == null || n.Info.TypeFound ? "" : " (not found)") : "";
                inspector.Show(n != null ? session.Last.Properties : null);
                FillAttached(n);
                FillEvents(n);
                problems.Text = n != null ? string.Join("\n", n.Problems) : "";
                problems.IsVisible = problems.Text.Length > 0;
            }
            finally { updating = false; }
            canvas.Invalidate();
            FillCode();
        }

        private static ViewItem Find(IEnumerable<ViewItem> items, DesignNode n)
        {
            if (n == null) return null;
            foreach (ViewItem i in items)
            {
                if (i.Tag == n) return i;
                ViewItem inside = Find(i.Items, n);
                if (inside != null) return inside;
            }
            return null;
        }

        private void FillToolbox()
        {
            toolbox.Items.Clear();
            string filter = toolboxFilter.Text ?? "";
            // asked of the preview once per view and build (it knows the controls of the project)
            string key = (session.FilePath ?? "") + "|" + session.Host.Generation;
            if (toolboxEntries == null || toolboxKey != key)
            {
                toolboxEntries = session.Doc != null ? session.Host.Toolbox(DesignerFile.Write(session.Doc), session.FilePath) : session.Host.Toolbox(null, null);
                toolboxKey = key;
            }
            ToolboxEntry[] entries = toolboxEntries;
            foreach (IGrouping<string, ToolboxEntry> group in entries.GroupBy(t => t.Group).OrderBy(g => GroupOrder(g.Key)))
            {
                var header = new TreeViewItem(group.Key) { IsExpanded = true };
                foreach (ToolboxEntry t in group.OrderBy(t => t.Name, StringComparer.OrdinalIgnoreCase))
                {
                    if (filter.Length > 0 && t.Name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0) continue;
                    header.Items.Add(new TreeViewItem(t.Name) { Tag = t, Icon = icons.For(t) });
                }
                if (header.Items.Count > 0) toolbox.Items.Add(header);
            }
            toolbox.Invalidate();
        }

        private static int GroupOrder(string group)
        {
            return group == "Layout" ? 0 : group == "Controls" ? 1 : group == "Plots" ? 2 : 3;
        }

        private void FillOutline()
        {
            outline.Items.Clear();
            if (session.Doc == null) return;
            // the view at the top, holding its root
            var view = new TreeViewItem(session.Doc.ClassName, "the view") { Tag = session.Doc.View, IsExpanded = true, Icon = Fluent.AtlasView };
            if (session.Doc.Root != null) view.Items.Add(OutlineItem(session.Doc.Root));
            outline.Items.Add(view);
            foreach (DesignNode c in session.Doc.Components) outline.Items.Add(OutlineItem(c));
            outline.Invalidate();
        }

        private ViewItem OutlineItem(DesignNode n)
        {
            var item = new TreeViewItem(n.Field, n.TypeName) { Tag = n, IsExpanded = true };
            if (n.Info != null) item.Icon = icons.For(n.Info.TypeFullName ?? n.TypeName, n.Info.TypeName ?? n.TypeName, n.Info.Slot != null ? "Layout" : "Controls", n.Info.IsProjectView);
            else if (n.Type != null) item.Icon = icons.For(n.Type);
            if (n.Problems.Count > 0) item.Text += "  ⚠";
            foreach (DesignNode c in n.Children) item.Items.Add(OutlineItem(c));
            return item;
        }

        // Grid.Row, DockPanel.Dock...: the values the panel of the selected control keeps
        private void FillAttached(DesignNode n)
        {
            attached.Children.Clear();
            if (n == null || n.Parent == null || session.Selected != n) return;
            foreach (AttachedDescription info in session.Last.Attached)
            {
                AttachedDescription a = info;
                string label = a.Owner + "." + a.Name;
                if (a.Kind == PropertyKind.Integer)
                {
                    int now;
                    int.TryParse(a.ValueText, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out now);
                    var box = new NumericUpDown(label, now, a.Name.EndsWith("Span", StringComparison.Ordinal) ? 1 : 0, 100) { FormatString = "0" };
                    box.ValueChanged += (s, e) => { if (!updating) Run(() => session.SetAttached(n, a, ((int)box.Value).ToString(System.Globalization.CultureInfo.InvariantCulture))); };
                    attached.Children.Add(box);
                }
                else if (a.Kind == PropertyKind.Enum)
                {
                    var row = new DockPanel();
                    var text = new TextBlock(label) { Width = 110, VerticalAlignment = VerticalAlignment.Center };
                    DockPanel.SetDock(text, Dock.Left);
                    var box = new ComboBox(a.EnumNames) { SelectedIndex = Array.IndexOf(a.EnumNames, a.ValueText) };
                    box.SelectionChanged += (s, e) => { if (!updating && box.SelectedIndex >= 0) Run(() => session.SetAttached(n, a, a.EnumCodes[box.SelectedIndex])); };
                    row.Children.AddRange(new FigureElement[] { text, box });
                    attached.Children.Add(row);
                }
            }
        }

        private void FillEvents(DesignNode n)
        {
            eventRows.Children.Clear();
            var lines = new RowDefinitions();
            if (n != null && session.Selected == n)
                foreach (EventDescription e in session.Last.Events)
                {
                    string ev = e.Name;
                    int row = lines.Count;
                    lines.Add(new RowDefinition(GridLength.Auto));
                    var name = new TextBlock(e.Name) { VerticalAlignment = VerticalAlignment.Center };
                    DesignEvent had = n.Events.FirstOrDefault(x => x.Name == e.Name);
                    var box = new TextBox { Text = had != null ? had.Handler : "", PlaceholderText = "" };
                    var add = new Button("+") { ToolTip = "A handler " + DesignSession.HandlerName(n, ev) + " in " + (session.Behind != null ? Path.GetFileName(session.Behind.Path) : "the code-behind") };
                    EventHandler commit = (s, a) =>
                    {
                        string handler = box.Text.Trim();
                        string current = had != null ? had.Handler : "";
                        if (updating || handler == current) return;
                        Run(() => session.SetHandler(n, ev, handler));
                    };
                    box.Submitted += commit;
                    box.LostFocus += commit;
                    add.Click += (s, a) => Run(() => session.SetHandler(n, ev, had != null ? had.Handler : DesignSession.HandlerName(n, ev)));
                    Grid.SetRow(name, row);
                    Grid.SetRow(box, row);
                    Grid.SetColumn(box, 1);
                    Grid.SetRow(add, row);
                    Grid.SetColumn(add, 2);
                    eventRows.Children.AddRange(new FigureElement[] { name, box, add });
                }
            eventRows.RowDefinitions = lines;
        }

        #endregion

        #region Inspector

        /// <summary>
        /// The picker of icons: the images of the project (embedded, of the .resx, or files to embed), the Visual Studio
        /// Image Library (an icon chosen there is copied to the project and embedded), or a file.
        /// </summary>
        public void ShowIconPicker(DesignNode n, string property)
        {
            if (Figure == null) return;
            List<ProjectImage> images = session.Project != null ? session.Project.Images() : new List<ProjectImage>();
            bool library = icons.Count > 0;
            var source = new SegmentedControl(library ? new[] { "Project", "Visual Studio library" } : new[] { "Project" }) { SelectedIndex = 0 };
            var list = new ListBox { Height = 340 };
            var filter = new TextBox { PlaceholderText = "Search" };
            Action fill = () =>
            {
                list.Items.Clear();
                if (source.SelectedIndex == 1)
                {
                    // the library: at most 300 at a time, found by name
                    foreach (LibraryIcon icon in icons.Search(filter.Text ?? "", 300))
                        list.Items.Add(new ListBoxItem(icon.FileName) { Tag = icon, Icon = icons.Preview(icon) });
                }
                else
                    foreach (ProjectImage image in images)
                    {
                        string text = image.ResxName != null ? "Resources." + image.ResxName : image.RelativePath;
                        if (filter.Text.Length > 0 && text.IndexOf(filter.Text, StringComparison.OrdinalIgnoreCase) < 0) continue;
                        string kind = image.ResxName != null ? ".resx" : image.ResourceName != null ? "embedded" : "file: will be embedded";
                        IconSource icon = null;
                        try { using (Stream st = File.OpenRead(image.FullPath)) icon = IconSource.FromStream(st, image.FullPath); }
                        catch (Exception) { }
                        list.Items.Add(new ListBoxItem(text + "  (" + kind + ")") { Tag = image, Icon = icon });
                    }
                list.Invalidate();
            };
            filter.TextChanged += (s, e) => fill();
            source.SelectionChanged += (s, e) => fill();
            fill();
            var content = new StackPanel { Spacing = 8 };
            if (library) content.Children.Add(source);
            content.Children.AddRange(new FigureElement[] { filter, list });
            string message = library ? null : "Icons of the Visual Studio Image Library: Tools > Zip of the Visual Studio Image Library.";
            var dialog = new Dialog("Icon of " + n.Field + "." + property, message, "Use", "From a file...", "Cancel") { PreferredWidth = 560, Content = content };
            list.ItemActivated += (s, e) => dialog.Close("Use");
            dialog.Closed += (s, e) =>
            {
                if (dialog.Result == "Use" && list.SelectedItem != null)
                {
                    var image = list.SelectedItem.Tag as ProjectImage;
                    var fromLibrary = list.SelectedItem.Tag as LibraryIcon;
                    if (image != null) Run(() => session.SetIcon(n, property, image));
                    else if (fromLibrary != null) Run(() => session.ImportIcon(n, property, fromLibrary.FileName, icons.Read(fromLibrary.Key)));
                }
                else if (dialog.Result == "From a file...")
                {
                    string[] files = window.AskImages();
                    if (files != null && files.Length > 0) SetIconFromFile(n, files[0], property);
                }
            };
            dialog.Show(Figure);
            IconPicker = new IconPickerParts(dialog, source, filter, list);
        }

        /// <summary>The picker of icons open last (for the self-test), or null.</summary>
        public IconPickerParts IconPicker { get; private set; }

        #endregion
    }

    /// <summary>The parts of the picker of icons.</summary>
    public sealed class IconPickerParts
    {
        /// <summary>The parts.</summary>
        public IconPickerParts(Dialog dialog, SegmentedControl source, TextBox filter, ListBox list) { Dialog = dialog; Source = source; Filter = filter; List = list; }

        /// <summary>The dialog.</summary>
        public Dialog Dialog { get; private set; }

        /// <summary>Project or Visual Studio library.</summary>
        public SegmentedControl Source { get; private set; }

        /// <summary>The search box.</summary>
        public TextBox Filter { get; private set; }

        /// <summary>The images.</summary>
        public ListBox List { get; private set; }
    }
}
