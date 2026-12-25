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
    /// The designer, made of AtlasPlot's own controls: the menu, the toolbox, the page (<see cref="DesignCanvas"/>), the
    /// outline of the view, the inspector of the selected control with the values its panel keeps, its events, and the
    /// status bar.
    /// </summary>
    public sealed class DesignerView : UserControl
    {
        private readonly DesignSession session = new DesignSession();
        private readonly DesignerSettings settings;
        private readonly IDesignerWindow window;
        private ToolboxIcons icons;

        private readonly Menu menu = new Menu();
        private readonly TextBox toolboxFilter = new TextBox { PlaceholderText = "Search the toolbox" };
        private readonly TreeView toolbox = new TreeView { CanDragItems = true, ItemsDragEffects = DragDropEffects.Copy, ShowLines = false };
        private readonly DesignCanvas canvas;
        private readonly TreeView outline = new TreeView { CanDragItems = true, ItemsDragEffects = DragDropEffects.Move };
        private readonly SegmentedControl tabs = new SegmentedControl("Properties", "Events");
        private readonly TextBox nameBox = new TextBox { PlaceholderText = "Name of the field" };
        private readonly TextBlock typeText = new TextBlock { TextTrimming = TextTrimming.CharacterEllipsis };
        private readonly StackPanel attached = new StackPanel { Spacing = 4 };
        private readonly FigureInspector inspector = new FigureInspector { IsTreeVisible = false };
        private readonly DockPanel propertiesPage = new DockPanel();
        private readonly ScrollViewer eventsPage = new ScrollViewer { IsVisible = false };
        private readonly Grid eventRows = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), ColumnSpacing = 6, RowSpacing = 4 };
        private readonly TextBlock problems = new TextBlock { Foreground = new Color(185, 28, 28), TextTrimming = TextTrimming.CharacterEllipsis, IsVisible = false };
        private readonly StatusBar status = new StatusBar();
        private readonly NumericUpDown widthBox = new NumericUpDown("W", 800, 100, 8000) { Increment = 10, FormatString = "0", Width = 110 };
        private readonly NumericUpDown heightBox = new NumericUpDown("H", 600, 100, 8000) { Increment = 10, FormatString = "0", Width = 110 };
        private readonly SegmentedControl views = new SegmentedControl("Design", "Designer file", "Code-behind");
        private readonly TextArea code = new TextArea { IsReadOnly = true, IsVisible = false, TextWrapping = TextWrapping.NoWrap };
        private readonly StackPanel pageBar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        private bool updating;

        /// <summary>A designer in <paramref name="window"/>, remembering what <paramref name="settings"/> keeps.</summary>
        public DesignerView(IDesignerWindow window, DesignerSettings settings)
        {
            this.window = window;
            this.settings = settings;
            // the Visual Studio Image Library, if it was downloaded or extracted where it is usually found
            string found = null;
            if (settings.IconFolder == null && (found = ToolboxIcons.FindLibrary()) != null) settings.IconFolder = found;
            icons = new ToolboxIcons(settings.IconFolder);
            canvas = new DesignCanvas(session);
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

        /// <summary>The inspector.</summary>
        public FigureInspector Inspector { get { return inspector; } }

        /// <summary>The icons of the toolbox.</summary>
        public ToolboxIcons Icons { get { return icons; } }

        #region Layout

        private FigureElement Build()
        {
            BuildMenu();

            // the toolbox
            var left = new DockPanel { Margin = new Thickness(8, 8, 0, 8) };
            DockPanel.SetDock(toolboxFilter, Dock.Top);
            toolboxFilter.Margin = new Thickness(0, 0, 0, 6);
            toolboxFilter.TextChanged += (s, e) => FillToolbox();
            toolbox.ItemActivated += (s, e) => InsertFromToolbox(e.Item.Tag as Type);
            left.Children.Add(toolboxFilter);
            left.Children.Add(toolbox);

            // the page, with its size above it; or the code of the view
            var center = new DockPanel();
            var bar = new DockPanel { Margin = new Thickness(8, 8, 8, 0) };
            var zoom = new ComboBox("Fit", "50%", "75%", "100%", "150%", "200%") { SelectedIndex = 0, Width = 90 };
            zoom.SelectionChanged += (s, e) =>
            {
                float[] zooms = { 0, 0.5f, 0.75f, 1, 1.5f, 2 };
                canvas.Zoom = zooms[Math.Max(0, zoom.SelectedIndex)];
            };
            widthBox.ValueChanged += (s, e) => SizeChanged();
            heightBox.ValueChanged += (s, e) => SizeChanged();
            views.SelectedIndex = 0;
            views.SelectionChanged += (s, e) => ShowView();
            DockPanel.SetDock(views, Dock.Left);
            pageBar.HorizontalAlignment = HorizontalAlignment.Right;
            pageBar.Children.AddRange(new FigureElement[] { new TextBlock("Page") { VerticalAlignment = VerticalAlignment.Center }, widthBox, heightBox, zoom });
            bar.Children.AddRange(new FigureElement[] { views, pageBar });
            DockPanel.SetDock(bar, Dock.Top);
            code.Style.FontName = "Consolas";
            code.Style.FontSize = 12;
            code.Margin = new Thickness(8);
            var body = new Grid { Margin = new Thickness(0, 8, 0, 0) };
            body.Children.Add(canvas);
            body.Children.Add(code);
            center.Children.Add(bar);
            center.Children.Add(body);

            // the outline, and the selected control below it
            var right = new Grid { RowDefinitions = new RowDefinitions("2*,Auto,3*"), Margin = new Thickness(0, 8, 8, 8) };
            outline.SelectionChanged += (s, e) =>
            {
                if (updating) return;
                var item = outline.SelectedItem;
                session.Selected = item != null ? item.Tag as DesignNode : null;
            };
            DragDrop.SetAllowDrop(outline, true);
            outline.ItemsDropped += OnOutlineDrop;
            right.Children.Add(outline);
            var split = new GridSplitter { ResizeDirection = GridResizeDirection.Rows, Height = 8 };
            Grid.SetRow(split, 1);
            right.Children.Add(split);

            var selection = new DockPanel();
            Grid.SetRow(selection, 2);
            tabs.SelectedIndex = 0;
            tabs.SelectionChanged += (s, e) =>
            {
                propertiesPage.IsVisible = tabs.SelectedIndex == 0;
                eventsPage.IsVisible = tabs.SelectedIndex == 1;
            };
            DockPanel.SetDock(tabs, Dock.Top);
            tabs.Margin = new Thickness(0, 0, 0, 6);
            DockPanel.SetDock(problems, Dock.Bottom);
            problems.Margin = new Thickness(0, 6, 0, 0);

            var header = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), RowDefinitions = new RowDefinitions("Auto,Auto,Auto"), ColumnSpacing = 8, RowSpacing = 4, Margin = new Thickness(8, 0, 8, 4) };
            var nameLabel = new TextBlock("Name") { VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(nameBox, 1);
            nameBox.Submitted += (s, e) => RenameSelected();
            nameBox.LostFocus += (s, e) => RenameSelected();
            var typeLabel = new TextBlock("Type") { VerticalAlignment = VerticalAlignment.Center };
            Grid.SetRow(typeLabel, 1);
            Grid.SetRow(typeText, 1);
            Grid.SetColumn(typeText, 1);
            Grid.SetRow(attached, 2);
            Grid.SetColumnSpan(attached, 2);
            header.Children.AddRange(new FigureElement[] { nameLabel, nameBox, typeLabel, typeText, attached });
            DockPanel.SetDock(header, Dock.Top);
            propertiesPage.Children.Add(header);
            propertiesPage.Children.Add(inspector);
            inspector.EditorRequested += OnEditorRequested;
            inspector.ValueChanged += OnValueChanged;
            eventsPage.Content = eventRows;
            eventRows.Margin = new Thickness(8, 0, 8, 0);
            var pages = new Grid();
            pages.Children.Add(propertiesPage);
            pages.Children.Add(eventsPage);
            selection.Children.AddRange(new FigureElement[] { tabs, problems, pages });
            right.Children.Add(selection);

            var main = new Grid { ColumnDefinitions = new ColumnDefinitions("230,8,*,8,360") };
            main.ColumnDefinitions[0].MinWidth = 150;
            main.ColumnDefinitions[4].MinWidth = 260;
            var leftSplit = new GridSplitter { ResizeDirection = GridResizeDirection.Columns };
            var rightSplit = new GridSplitter { ResizeDirection = GridResizeDirection.Columns };
            Grid.SetColumn(leftSplit, 1);
            Grid.SetColumn(center, 2);
            Grid.SetColumn(rightSplit, 3);
            Grid.SetColumn(right, 4);
            main.Children.AddRange(new FigureElement[] { left, leftSplit, center, rightSplit, right });

            var root = new DockPanel();
            DockPanel.SetDock(menu, Dock.Top);
            DockPanel.SetDock(status, Dock.Bottom);
            root.Children.AddRange(new FigureElement[] { menu, status, main });
            status.Items.Add("Open a view (File > Open) or make a new one (File > New)");
            return root;
        }

        private void BuildMenu()
        {
            var file = new MenuItem("File");
            file.Items.Add(new MenuItem("New view...", NewFile) { InputGesture = "Ctrl+N" });
            file.Items.Add(new MenuItem("Open...", OpenFile) { InputGesture = "Ctrl+O" });
            file.Items.Add(new MenuItem("Save", () => Save()) { InputGesture = "Ctrl+S" });
            var recent = new MenuItem("Open recent");
            foreach (string f in settings.RecentFiles)
            {
                string path = f;
                recent.Items.Add(new MenuItem(path, () => Open(path)));
            }
            if (recent.Items.Count > 0) file.Items.Add(recent);
            file.Items.Add(new MenuItem("Exit", () => window.Exit()));

            var edit = new MenuItem("Edit");
            edit.Items.Add(new MenuItem("Undo", Undo) { InputGesture = "Ctrl+Z" });
            edit.Items.Add(new MenuItem("Redo", Redo) { InputGesture = "Ctrl+Y" });
            edit.Items.Add(new MenuItem("Delete", DeleteSelected) { InputGesture = "Del" });
            edit.Items.Add(new MenuItem("Move up", () => Run(() => session.Shift(session.Selected, -1))) { InputGesture = "Alt+Up" });
            edit.Items.Add(new MenuItem("Move down", () => Run(() => session.Shift(session.Selected, 1))) { InputGesture = "Alt+Down" });
            edit.Items.Add(new MenuItem("Select the panel above", () => { if (session.Selected != null && session.Selected.Parent != null) session.Selected = session.Selected.Parent; }) { InputGesture = "Esc" });

            var view = new MenuItem("View");
            view.Items.Add(new MenuItem("Light page", () => SetDark(false)));
            view.Items.Add(new MenuItem("Dark page", () => SetDark(true)));
            view.Items.Add(new MenuItem("Load the build of the project again", ReloadBuild) { InputGesture = "F5" });

            var tools = new MenuItem("Tools");
            tools.Items.Add(new MenuItem("Zip of the Visual Studio Image Library...", ChooseIconZip));
            tools.Items.Add(new MenuItem("Folder of toolbox icons...", ChooseIconFolder));
            tools.Items.Add(new MenuItem("The designer's own toolbox icons", () => SetIconFolder(null)));

            menu.Items.AddRange(new[] { file, edit, view, tools });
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
                if (session.LoadProjectBuild())
                {
                    FillToolbox();
                    session.Rebuild();
                    Say("The build of the project was loaded again");
                }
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
            session.Rebuild();
            Say("The build of the project was loaded again");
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
            FillToolbox();
            FillOutline();
            Say(folder == null ? "The toolbox shows the designer's own icons" : icons.Count + " icons found in " + folder);
        }

        private void SizeChanged()
        {
            if (updating || session.Doc == null) return;
            Run(() => session.SetDesignSize((int)widthBox.Value, (int)heightBox.Value));
        }

        private void InsertFromToolbox(Type type)
        {
            if (type == null || session.Doc == null) return;
            DesignNode target = session.Selected ?? session.Doc.Root;
            while (target != null && !DesignTypes.CanTake(target.Type, target.Children.Count)) target = target.Parent;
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
            if (n == null || n.Type == null) return;
            string[] main = { "Click", "ValueChanged", "TextChanged", "SelectionChanged", "IsCheckedChanged", "ColorChanged", "ItemActivated" };
            EventInfo e = main.Select(m => n.Type.GetEvent(m)).FirstOrDefault(x => x != null);
            ShowPage(true);
            if (e == null) return;
            DesignEvent had = n.Events.FirstOrDefault(x => x.Name == e.Name);
            if (had != null) { Say(n.Field + "." + e.Name + " → " + had.Handler + " in " + Path.GetFileName(session.Behind.Path)); return; }
            Run(() => session.SetHandler(n, e, DesignSession.HandlerName(n, e)));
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
                    var type = item.Tag as Type;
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
            pageBar.IsVisible = which == 0;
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
            inspector.SelectedObject = null;
            eventRows.Children.Clear();
            attached.Children.Clear();
        }

        private void OnChanged()
        {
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
                nameBox.Text = n != null ? n.Field : "";
                nameBox.IsEnabled = n != null;
                typeText.Text = n != null ? n.TypeName + (n.Type != null ? "" : " (not found)") : "";
                inspector.SelectedObject = n != null && n.Type != null && n.Type.IsInstanceOfType(n.Live) ? n.Live : null;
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
            var assemblies = new List<Assembly> { typeof(FigureElement).Assembly };
            if (UserAssemblies.Project != null) assemblies.Add(UserAssemblies.Project);
            string own = session.Doc != null ? session.Doc.Namespace + "." + session.Doc.ClassName : null;
            List<Type> types = DesignTypes.Toolbox(assemblies, t => t.FullName == own);
            foreach (IGrouping<string, Type> group in types.GroupBy(DesignTypes.GroupOf).OrderBy(g => GroupOrder(g.Key)))
            {
                var header = new TreeViewItem(group.Key) { IsExpanded = true };
                foreach (Type t in group.OrderBy(t => t.Name, StringComparer.OrdinalIgnoreCase))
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
            if (session.Doc.Root != null) outline.Items.Add(OutlineItem(session.Doc.Root));
            foreach (DesignNode c in session.Doc.Components) outline.Items.Add(OutlineItem(c));
            outline.Invalidate();
        }

        private ViewItem OutlineItem(DesignNode n)
        {
            var item = new TreeViewItem(n.Field, n.TypeName) { Tag = n, IsExpanded = true };
            if (n.Type != null) item.Icon = icons.For(n.Type);
            if (n.Problems.Count > 0) item.Text += "  ⚠";
            foreach (DesignNode c in n.Children) item.Items.Add(OutlineItem(c));
            return item;
        }

        // Grid.Row, DockPanel.Dock...: the values the panel of the selected control keeps
        private void FillAttached(DesignNode n)
        {
            attached.Children.Clear();
            if (n == null || n.Parent == null || n.Parent.Type == null || !(n.Live is FigureElement)) return;
            foreach (AttachedInfo info in DesignTypes.AttachedOf(n.Parent.Type))
            {
                AttachedInfo a = info;
                object now = a.Get((FigureElement)n.Live);
                string label = a.Owner.Name + "." + a.Name;
                if (a.ValueType == typeof(int))
                {
                    var box = new NumericUpDown(label, now is int ? (int)now : 0, a.Name.EndsWith("Span", StringComparison.Ordinal) ? 1 : 0, 100) { FormatString = "0" };
                    box.ValueChanged += (s, e) => { if (!updating) Run(() => session.SetAttached(n, a, (int)box.Value)); };
                    attached.Children.Add(box);
                }
                else if (a.ValueType.IsEnum)
                {
                    string[] names = Enum.GetNames(a.ValueType);
                    var row = new DockPanel();
                    var text = new TextBlock(label) { Width = 110, VerticalAlignment = VerticalAlignment.Center };
                    DockPanel.SetDock(text, Dock.Left);
                    var box = new ComboBox(names) { SelectedIndex = now != null ? Array.IndexOf(names, now.ToString()) : -1 };
                    box.SelectionChanged += (s, e) => { if (!updating && box.SelectedIndex >= 0) Run(() => session.SetAttached(n, a, Enum.Parse(a.ValueType, names[box.SelectedIndex]))); };
                    row.Children.AddRange(new FigureElement[] { text, box });
                    attached.Children.Add(row);
                }
            }
        }

        private void FillEvents(DesignNode n)
        {
            eventRows.Children.Clear();
            var lines = new RowDefinitions();
            if (n != null && n.Type != null)
                foreach (EventInfo e in DesignTypes.Events(n.Type))
                {
                    EventInfo ev = e;
                    int row = lines.Count;
                    lines.Add(new RowDefinition(GridLength.Auto));
                    var name = new TextBlock(e.Name) { VerticalAlignment = VerticalAlignment.Center };
                    DesignEvent had = n.Events.FirstOrDefault(x => x.Name == e.Name);
                    var box = new TextBox { Text = had != null ? had.Handler : "", PlaceholderText = "" };
                    var add = new Button("+") { ToolTip = "A handler " + DesignSession.HandlerName(n, e) + " in " + (session.Behind != null ? Path.GetFileName(session.Behind.Path) : "the code-behind") };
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

        // which properties the inspector shows, and with which editor: the designer's own for icons and for code
        private void OnEditorRequested(object sender, InspectorEditorEventArgs e)
        {
            DesignNode n = session.Selected;
            if (n == null || n.Type == null) return;
            PropertyInfo info = n.Type.GetProperty(e.PropertyName, BindingFlags.Public | BindingFlags.Instance);
            if (info == null || !info.CanWrite || info.GetSetMethod() == null || !DesignTypes.IsShown(e.PropertyName, e.PropertyType))
            {
                e.IsHidden = true;
                return;
            }
            string code = n.Get(e.PropertyName);
            if (typeof(IconSource).IsAssignableFrom(e.PropertyType)) { e.Editor = IconEditor(n, e.PropertyName, code); return; }
            // code the designer would not write that way (a style of the project, a call, a field): edited as code
            object value = info.GetValue(n.Live);
            string written = CodeValues.ToCode(value, info.PropertyType, session.Tree.Resolver);
            session.Tree.Resolver.Added.Clear();
            bool failed = n.Problems.Any(p => p.StartsWith(e.PropertyName + ":", StringComparison.Ordinal));
            if (code != null && (written == null || failed || !SameCode(code, written, info.PropertyType))) { e.Editor = CodeEditor(n, e.PropertyName, code); return; }
            if (written == null && !info.PropertyType.IsValueType && info.PropertyType != typeof(string)) e.Editor = CodeEditor(n, e.PropertyName, code);
        }

        // the code of the file and the one the designer writes mean the same value
        private bool SameCode(string code, string written, Type type)
        {
            if (code == written) return true;
            object a, b;
            string err;
            return session.Tree.Evaluator.TryEvaluate(code, type, out a, out err) && session.Tree.Evaluator.TryEvaluate(written, type, out b, out err) && CodeValues.Same(a, b);
        }

        private FigureElement CodeEditor(DesignNode n, string property, string code)
        {
            var box = new TextBox { Text = code ?? "", PlaceholderText = "(C# code)", ToolTip = "C# code, kept as written: " + property };
            EventHandler commit = (s, e) =>
            {
                string text = box.Text.Trim();
                if (updating || text == (code ?? "")) return;
                Run(() => session.SetCode(n, property, text.Length == 0 ? null : text));
            };
            box.Submitted += commit;
            box.LostFocus += commit;
            return box;
        }

        private FigureElement IconEditor(DesignNode n, string property, string code)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
            var current = (IconSource)n.Type.GetProperty(property).GetValue(n.Live);
            var choose = new Button(current, current == null ? "Choose..." : "") { ToolTip = code ?? "No icon", IconSize = 20 };
            choose.Click += (s, e) => ShowIconPicker(n, property);
            var clear = new Button("×") { ToolTip = "No icon", IsEnabled = code != null };
            clear.Click += (s, e) => Run(() => session.SetCode(n, property, null));
            row.Children.AddRange(new FigureElement[] { choose, clear });
            return row;
        }

        private void OnValueChanged(object sender, InspectorValueChangedEventArgs e)
        {
            DesignNode n = session.Selected;
            if (n == null || !ReferenceEquals(n.Live, e.Target)) return;
            Run(() =>
            {
                if (!session.SetValue(n, e.PropertyName, e.Value)) Say(session.Status);
            });
        }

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
