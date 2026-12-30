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
    /// <summary>A command on the view open that the window of another program may do itself (<see cref="IDesignerWindow.RunDocumentCommand"/>).</summary>
    public enum DocumentCommand
    {
        /// <summary>Undo the last changes.</summary>
        Undo,

        /// <summary>Do again the changes undone.</summary>
        Redo,

        /// <summary>Save the view.</summary>
        Save,
    }

    /// <summary>What the designer asks of the window it is in: files, folders and questions.</summary>
    public interface IDesignerWindow
    {
        /// <summary>
        /// Opens a view (a designer file or its code-behind) where the window shows views: the designer's own window opens
        /// it in place of the one shown, asking to save that first. False if it was not opened.
        /// </summary>
        bool OpenView(string path);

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

        /// <summary>The text of the clipboard of the system (null: none, or it cannot be read).</summary>
        string ClipboardText { get; }

        /// <summary>
        /// Puts <paramref name="text"/> on the clipboard of the system: false when it could not (another program holds the
        /// clipboard), the clipboard then as it was.
        /// </summary>
        bool SetClipboardText(string text);

        /// <summary>A zip file (of icons), or null.</summary>
        string AskZip(string title);

        /// <summary>Yes (true), no (false) or cancel (null) to saving the changes.</summary>
        bool? AskSaveChanges(string file);

        /// <summary>Shows the title of the window.</summary>
        void SetTitle(string title);

        /// <summary>Closes the window.</summary>
        void Exit();

        /// <summary>
        /// Undo, Redo or Save asked by the ribbon, the palette, a shortcut or the lists of Undo and Redo (with
        /// <paramref name="count"/> the number of steps; 1 for Save): true when the window did it itself, and the view then
        /// does nothing; false to have the view do it, as the designer's own window does. <see cref="DesignSession.Undo"/>,
        /// <see cref="DesignSession.Redo"/> and <see cref="DesignSession.Save"/> act on the view without asking.
        /// </summary>
        bool RunDocumentCommand(DocumentCommand command, int count);
    }

    /// <summary>
    /// The designer, made of AtlasPlot's own controls: the ribbon, the toolbox, the page (<see cref="DesignCanvas"/>), the
    /// outline of the view, the inspector of the selected control with the values its panel keeps, its events, and the
    /// status bar.
    /// </summary>
    public sealed partial class DesignerView : UserControl
    {
        private readonly DesignSession session = new DesignSession();
        private readonly DesignerSettings settings;
        private readonly IDesignerWindow window;
        private ToolboxIcons icons;

        private readonly DesignCanvas canvas;
        private TypeResolver gridNames;
        private ToolboxEntry[] toolboxEntries;
        private string toolboxKey;
        private readonly NumericUpDown widthBox = new NumericUpDown(null, 800, 100, 8000) { Increment = 10, FormatString = "0" };
        private readonly NumericUpDown heightBox = new NumericUpDown(null, 600, 100, 8000) { Increment = 10, FormatString = "0" };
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
            InitializeComponent();
            LookInspector();
            // the tabs of the views: the TabControl of the library as the strip alone (the page is below it), and at its
            // right end a thin play that tries the view (F5), as the button Run of an editor of code
            var documentRow = new DockPanel { Height = 35 };
            DockPanel.SetDock(stripPlay, Dock.Right);
            documentRow.Children.Add(stripPlay);
            documentRow.Children.Add(documentTabs);
            documentBar.Children.Add(documentRow);
            documentBar.Children.Add(breadcrumbs);
            breadcrumbs.Clicked += (s, c) => CrumbMenu(c.Item1, c.Item2);
            documentTabs.SelectionChanged += (s, e) => { if (!fillingTabs && documentTabs.SelectedIndex >= 0 && documentTabs.SelectedIndex != shownDocument) ShowView(documentTabs.SelectedIndex); };
            // the designer closes a view itself (asking to save it): the tab goes when the list of the views is drawn again
            documentTabs.TabClosing += (s, e) => { e.Cancel = true; int i = documentTabs.Items.IndexOf(e.Item); if (i >= 0) CloseView(i); };
            documentTabs.TabMoved += (s, e) => MoveView(e.OldIndex, e.NewIndex);
            documentTabs.TabMenuOpening += (s, e) => { int i = documentTabs.Items.IndexOf(e.Item); e.Items.Clear(); if (i >= 0) e.Items.AddRange(TabMenu(i)); };
            stripPlay.Play = () => TryView();
            stripPlay.ToolTip = "Try the view (F5)";
            LookTabs();
            canvas = new DesignCanvas(session) { ShowsLayoutLines = !settings.HideLayoutLines };
            canvas.SetTheme(settings.DarkPreview);
            Wire();
            session.Changed += (s, e) => { OnChanged(); FillBreadcrumbs(); };
            session.Redrawn += (s, e) => canvas.Refresh();   // the page alone: the outline, the inspector and the code are as they were
            session.Renamed += (s, e) => RenameInOutline(e.OldName, e.NewName);
            outlineFilter.Submitted += (s, e) => SelectFound();
            session.SelectionChanged += (s, e) => { OnSelection(); FillBreadcrumbs(); };
            canvas.NodeActivated += (s, e) => GoToMainEvent(e.Node);
            canvas.MenuRequested += (s, e) => ShowMenu(e.Node, e.At, true);
            canvas.TasksRequested += (s, e) => ShowMenu(e.Node, e.At, false);
            canvas.RulerClicked += (s, e) => ShowItems(RulerMenu(e), e.At);
            // the status bar: what was done, then what is under the mouse
            canvas.PointerInfoChanged += (s, e) =>
            {
                status.Items.Clear();
                status.Items.Add(said);
                if (!string.IsNullOrEmpty(canvas.PointerInfo)) status.Items.Add(canvas.PointerInfo);
                status.Invalidate();
            };
            // a control chosen in the toolbox: the next click on the page places it
            toolbox.SelectionChanged += (s, e) =>
            {
                if (updating) return;
                var entry = toolbox.SelectedItem != null ? toolbox.SelectedItem.Tag as ToolboxEntry : null;
                canvas.ArmedTool = entry;
                if (entry != null) Say("Click on the page to place a " + entry.Name + " (Ctrl+click: several; Esc: none)");
            };
            canvas.ArmedToolChanged += (s, e) =>
            {
                if (canvas.ArmedTool != null || toolbox.SelectedItem == null) return;
                updating = true;
                try { toolbox.SelectedItem = null; } finally { updating = false; }
            };
            // a right click in the outline: the control there selected, the same menu as on the page
            AddHandler(PointerPressedEvent, (s, e) =>
            {
                if (!e.GetCurrentPoint(this).Properties.IsRightButtonPressed) return;
                ScottPlot.Pixel p = e.GetPosition(null);
                // a group of the toolbox the user saved: a menu to take it out
                ToolboxEntry mine = ToolboxEntryAt(p);
                if (mine != null && mine.Snippet != null)
                {
                    e.Handled = true;
                    ShowItems(new List<MenuItem> { new MenuItem("Remove " + mine.Name + " from the toolbox", () => RemoveFromToolbox(mine.Name)) }, p);
                    return;
                }
                if (!outline.IsVisible) return;
                DesignNode at = OutlineNodeAt(p);
                if (at == null) return;
                e.Handled = true;
                if (!session.Selection.Contains(at)) session.Selected = at;
                ShowMenu(at, p, at != session.Doc.View);
            }, true);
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

        /// <summary>The status bar: what was done, then what is under the mouse.</summary>
        public StatusBar Status { get { return status; } }

        /// <summary>The properties of the control selected.</summary>
        public PropertyGrid Inspector { get { return inspector; } }

        // the buttons over the tree of the project: new view, new folder, refresh (for the self-test)
        internal Button[] ProjectButtons { get { return new[] { newViewButton, newFolderButton, refreshButton }; } }

        // the box of the name of the control selected, above the inspector (for the self-test)
        internal TextBox NameBox { get { return nameBox; } }

        // true when the name of the control, the bar of the inspector (its buttons) and the description under it are on screen:
        // every panel they are in shown, and each laid out with a height (for the self-test)
        internal bool InspectorInSight
        {
            get
            {
                foreach (FigureElement e in new FigureElement[] { nameBox, inspector.ToolButtons[2], inspector.ToolButtons[3], helpText, inspector })
                {
                    if (e.LastRect.Height <= 0) return false;
                    for (FigureElement x = e; x != null; x = x.Parent) if (!x.IsVisible) return false;
                }
                for (FigureElement x = inspector; x != null; x = x.Parent) if (!x.IsVisible) return false;
                return true;
            }
        }

        /// <summary>Shows only the controls of the toolbox whose name has <paramref name="text"/>.</summary>
        public void FilterToolbox(string text) { toolboxFilter.Text = text ?? ""; FillToolbox(); }

        /// <summary>The icons of the toolbox.</summary>
        public ToolboxIcons Icons { get { return icons; } }

        #region Layout

        // what the designer file does not say: the page (made with the session), the ribbon, the callbacks of the
        // inspector, the colors of the theme
        private void Wire()
        {
            widthBox.ValueChanged += (s, e) => SizeChanged();
            heightBox.ValueChanged += (s, e) => SizeChanged();
            WireRibbon();
            body.Children.Insert(0, canvas);
            DragDrop.SetAllowDrop(outline, true);
            code.Style.FontName = "Consolas";
            code.Style.FontSize = 12;
            toolbox.Style = Fluent.List();
            projectTree.Style = Fluent.List();
            outline.Style = Fluent.List();
            cards.AddRange(new[] { leftCard, centerCard, outlineCard, selectionCard });
            mutedLabels.AddRange(new[] { nameLabel, typeLabel, propertyHelp });
            // under the properties: what the one under the mouse, or edited, is
            // the description under the table, as Visual Studio's: the name in bold, then what it is
            inspector.HelpChanged += (s, e) => { propertyHelp.Text = inspector.HelpTitle ?? ""; helpText.Text = inspector.HelpText ?? ""; propertyHelp.ToolTip = inspector.Help; };
            inspector.EventCommit = (ev, handler) => { DesignNode n = session.Selected; if (n != null && !updating) Run(() => session.SetHandler(n, ev, handler)); };
            inspector.EventGoTo = ev => GoToEvent(session.Selected, ev);
            inspector.Names = () => gridNames = session.Doc.Resolver();
            inspector.Commit = (p, value) =>
            {
                DesignNode n = session.Selected;
                if (n == null || updating) return;
                string[] usings = gridNames != null ? gridNames.Added.ToArray() : new string[0];
                Run(() => session.SetProperty(n, p, value, usings));
            };
            inspector.ItemsRequested = items =>
            {
                DesignNode n = session.Selected;
                if (n == null) return;
                EditItems(n, items);
            };
            inspector.IconRequested = p => { if (session.Selected != null) ShowIconPicker(session.Selected, p.Name); };
            inspector.Commands = () => session.Commands().Select(c => c.Field).ToArray();
            inspector.NewCommandRequested = p =>
            {
                DesignNode user = session.Selected;
                if (user == null) return;
                // the new command takes the text the control shows, which then comes from it
                string own = user.Get("Content") ?? user.Get("Header") ?? user.Get("Text");
                string text = own != null && own.StartsWith("\"", StringComparison.Ordinal) ? CSharpText.Unquote(own) : null;
                Run(() =>
                {
                    DesignNode command = session.AddCommand(text);
                    session.UseCommand(user, command);
                });
            };
            inspector.Problem = Say;
            inspector.CopyText = text => ToClipboard(text);
            inspector.FileRequested = (p, use) =>
            {
                string file = window.AskFile(p.Name, p.Filter);
                if (file == null) return;
                // inside the project: relative to it, as the program finds it beside its build or in the project
                if (session.Project != null && Path.GetFullPath(file).StartsWith(session.Project.Folder + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                    file = session.Project.Relative(file);
                use(file);
            };
            ApplyColors();
            said = "Open a view or a project, or make a new view (Home > New view)";
            status.Items.Add(said);
        }

        // the colors of the theme of the designer on its cards, labels, status bar and page
        private void ApplyColors()
        {
            foreach (Border card in cards) { card.Background = Fluent.Card; card.BorderBrush = Fluent.Stroke; }
            foreach (TextBlock t in mutedLabels) t.Foreground = Fluent.Muted;
            problems.Foreground = Fluent.Danger;
            rootPanel.Background = Fluent.Window;
            status.Background = Fluent.Window;
            status.BorderBrush = Fluent.Stroke;
            status.Foreground = Fluent.Muted;
            canvas.Background = Fluent.Stage;
        }

        #region Handlers of the designer file

        private void leftTabs_SelectionChanged(object sender, EventArgs e) { ShowLeft(leftTabs.SelectedIndex); }

        private void toolboxFilter_TextChanged(object sender, EventArgs e) { FillToolbox(); }

        private void toolbox_ItemActivated(object sender, ViewItemEventArgs e) { canvas.ArmedTool = null; InsertFromToolbox(e.Item.Tag as ToolboxEntry); }

        private void newViewButton_Click(object sender, ItemPointerEventArgs e) { AskNewView(); }

        private void newFolderButton_Click(object sender, ItemPointerEventArgs e) { AskNewFolder(); }

        private void refreshButton_Click(object sender, ItemPointerEventArgs e) { FillProject(); }

        private void projectTree_ItemActivated(object sender, ViewItemEventArgs e)
        {
            var node = e.Item.Tag as ProjectNode;
            // a folder (the project, References): a double click opens it or closes it, as in Visual Studio; a view opens
            if (e.Item.Items.Count > 0 && (node == null || (node.Kind != ProjectNodeKind.View && node.Kind != ProjectNodeKind.Designer)))
            {
                e.Item.IsExpanded = !e.Item.IsExpanded;
                projectTree.Invalidate();
                return;
            }
            OpenProjectItem(node);
        }

        private void views_SelectionChanged(object sender, EventArgs e) { ShowView(); }

        private void outline_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (updating) return;
            // Ctrl or Shift in the outline selects several, as on the page
            List<DesignNode> picked = outline.SelectedItems.Select(i => i.Tag as DesignNode).Where(x => x != null).ToList();
            if (picked.Count > 1)
            {
                var first = outline.SelectedItem != null ? outline.SelectedItem.Tag as DesignNode : null;
                if (first != null && picked.Remove(first)) picked.Insert(0, first);
                session.SelectAll(picked);
                return;
            }
            var item = outline.SelectedItem;
            session.Selected = item != null ? item.Tag as DesignNode : null;
        }

        private void outline_ItemsDropped(object sender, ItemsDroppedEventArgs e) { OnOutlineDrop(sender, e); }

        private void nameBox_Submitted(object sender, EventArgs e) { RenameSelected(); }

        private void nameBox_LostFocus(object sender, EventArgs e) { RenameSelected(); }

        #endregion

        private const int LeftWidth = 250, RightWidth = 360;
        private readonly List<Border> cards = new List<Border>();
        private readonly List<TextBlock> mutedLabels = new List<TextBlock>();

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

        /// <summary>
        /// The colors of the designer as its window says (a code editor following its own theme): true dark, false light,
        /// null back to the designer's own choice. Not written in the settings, so the designer alone keeps its own; the
        /// button Dark of the ribbon is hidden meanwhile. The view, its undo and the text being typed are left as they are.
        /// </summary>
        public bool? WindowDark
        {
            get { return windowDark; }
            set
            {
                windowDark = value;
                darkDesigner.IsVisible = value == null;
                LookFromWindow();
            }
        }
        private bool? windowDark;
        private FigureElement lookWaitsFor;

        // the colors the window gave: at once, or once the user leaves the name or a field of the inspector being typed in (making
        // the inspector again would take the text, the caret and the keyboard from it; the text is not written by this)
        private void LookFromWindow()
        {
            bool dark = windowDark ?? !settings.LightDesigner;
            if (dark == Fluent.Dark && Figure != null && Figure.Theme != null) return;
            FigureElement typing = Figure != null ? Figure.Input.KeyboardFocus as FigureElement : null;
            if (typing != null && (typing == nameBox || inspector.Holds(typing)))
            {
                if (lookWaitsFor != typing)
                {
                    if (lookWaitsFor != null) lookWaitsFor.LostFocus -= LookAfterTyping;
                    lookWaitsFor = typing;
                    typing.LostFocus += LookAfterTyping;   // after its own handler, which writes what was typed
                }
                return;
            }
            Fluent.Dark = dark;
            ApplyLook();
        }

        private void LookAfterTyping(object sender, EventArgs e)
        {
            if (lookWaitsFor != null) lookWaitsFor.LostFocus -= LookAfterTyping;
            lookWaitsFor = null;
            LookFromWindow();
        }

        /// <summary>True while colors given by the window wait for the user to leave a field being typed in.</summary>
        internal bool LookWaits { get { return lookWaitsFor != null; } }

        private void ApplyLook()
        {
            if (Figure != null) Figure.Theme = Fluent.Theme();
            ribbon.Style = Fluent.Ribbon();
            // the icons of the ribbon and of the buttons, in the colors of the theme
            foreach (RibbonTab tab in ribbon.Tabs)
                foreach (RibbonGroup group in tab.Groups)
                    foreach (RibbonItem item in group.Items) item.Icon = Fluent.ForTheme(item.Icon);
            foreach (Button b in new[] { newViewButton, newFolderButton, refreshButton }) b.Icon = Fluent.ForTheme(b.Icon);
            darkDesigner.Icon = Fluent.Dark ? Fluent.Moon : Fluent.Light;
            LookInspector();
            inspector.Relook();
            LookTabs();
            if (LookChanged != null) LookChanged(this, EventArgs.Empty);
            darkDesigner.IsChecked = Fluent.Dark;
            toolbox.Style = Fluent.List();
            projectTree.Style = Fluent.List();
            outline.Style = Fluent.List();
            ApplyColors();
            icons.Forget();
            fileIcons = new FileIcons(icons, window.ShellIcon);
            FillToolbox();
            FillProject();
            FillOutline();
            OnSelection();
            FillBreadcrumbs();   // their icons
            FillDocumentBar();   // the icons of the tabs of the views
            Invalidate();
            if (Figure != null) Figure.Invalidate();
        }

        /// <summary>The ribbon of the designer, docked at the top of its window.</summary>
        public Ribbon Ribbon { get { return ribbon; } }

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

        private readonly ComboBox zoom = new ComboBox("Fit", "50%", "75%", "100%", "150%", "200%") { SelectedIndex = 0 };
        private readonly ComboBox previewSize = new ComboBox("Design size", "Half", "800 × 600", "1024 × 768", "1280 × 720", "1366 × 768", "1920 × 1080", "Double") { SelectedIndex = 0, ToolTip = "The page at another size than the design size (nothing written)" };

        /// <summary>
        /// Previews the page at a size of the list "Preview at": 0 the design size, 1 half of it, 2 to 6 the usual screens,
        /// 7 twice the design size. The design size, and the file, stay as they are.
        /// </summary>
        public void SetPreviewSize(int choice)
        {
            if (session.Doc == null) return;
            int w = session.Doc.DesignWidth, h = session.Doc.DesignHeight;
            int[][] screens = { null, new[] { w / 2, h / 2 }, new[] { 800, 600 }, new[] { 1024, 768 }, new[] { 1280, 720 }, new[] { 1366, 768 }, new[] { 1920, 1080 }, new[] { w * 2, h * 2 } };
            choice = Math.Max(0, Math.Min(screens.Length - 1, choice));
            if (previewSize.SelectedIndex != choice) previewSize.SelectedIndex = choice;
            session.PreviewSize = screens[choice] == null ? null : new PixelSizeOverride(screens[choice][0], screens[choice][1]);
            Run(() => session.Rebuild());
            Say(session.PreviewSize == null ? "The page at its design size" : "The page previewed at " + session.PageWidth + " × " + session.PageHeight + " (the design size stays " + w + " × " + h + ")");
        }

        // what the designer file does not say of the ribbon: its style, the controls in it, the recent files, the
        // states of its toggles
        private void WireRibbon()
        {
            ribbon.Style = Fluent.Ribbon();
            sizeGroup.AddControl(widthBox, 130, "Width");
            sizeGroup.AddControl(heightBox, 130, "Height");
            zoom.SelectionChanged += (s, e) =>
            {
                float[] zooms = { 0, 0.5f, 0.75f, 1, 1.5f, 2 };
                canvas.Zoom = zooms[Math.Max(0, zoom.SelectedIndex)];
            };
            zoomGroup.AddControl(zoom, 100, "Zoom");
            // the page at another size than its design size, to see how it fits a smaller or larger window
            previewSize.SelectionChanged += (s, e) => SetPreviewSize(previewSize.SelectedIndex);
            zoomGroup.AddControl(previewSize, 150, "Preview at");
            // New view: its arrow lists the templates
            foreach (string t in ViewTemplates.Names)
            {
                string template = t;
                newViewItem.Items.Add(new MenuItem(template + ": " + ViewTemplates.Description(template), () => NewFile(template)));
            }
            newViewItem.Items.Add(MenuItem.Separator());
            newViewItem.Items.Add(new MenuItem("From Windows Forms: a form or user control of Windows Forms made a view", () => ImportWinForms(null, null)));
            FillRecent();
            leftToggle.IsChecked = true;
            rightToggle.IsChecked = true;
            layoutLinesItem.IsChecked = canvas.ShowsLayoutLines;
            lightPage.IsChecked = !settings.DarkPreview;
            darkPage.IsChecked = settings.DarkPreview;
            darkDesigner.Icon = Fluent.Dark ? Fluent.Moon : Fluent.Light;
            darkDesigner.IsChecked = Fluent.Dark;
        }

        // the files opened last, under Recent
        private void FillRecent()
        {
            recentItem.Items.Clear();
            foreach (string f in settings.RecentFiles)
            {
                string path = f;
                recentItem.Items.Add(new MenuItem(Path.GetFileName(path) + "   " + Path.GetDirectoryName(path), () => window.OpenView(path)));
            }
            recentItem.IsVisible = recentItem.Items.Count > 0;
        }

        #region Handlers of the ribbon

        private void newViewItem_Click(object sender, EventArgs e) { NewFile(); }

        private void openItem_Click(object sender, EventArgs e) { OpenFile(); }

        private void saveItem_Click(object sender, EventArgs e) { Save(); }

        private void openProjectItem_Click(object sender, EventArgs e) { string p = window.AskProject(); if (p != null) OpenProject(p); }

        private void pasteItem_Click(object sender, EventArgs e) { PasteHere(); }

        private void copyItem_Click(object sender, EventArgs e) { CopySelected(); }

        private void cutItem_Click(object sender, EventArgs e) { CutSelected(); }

        private void duplicateItem_Click(object sender, EventArgs e) { DuplicateSelected(); }

        private void undoItem_Click(object sender, EventArgs e) { Undo(); }

        private void redoItem_Click(object sender, EventArgs e) { Redo(); }

        private void deleteItem_Click(object sender, EventArgs e) { DeleteSelected(); }

        private void panelAboveItem_Click(object sender, EventArgs e) { if (session.Selected != null && session.Selected.Parent != null) session.Selected = session.Selected.Parent; }

        private void moveUpItem_Click(object sender, EventArgs e) { Run(() => session.Shift(session.Selected, -1)); }

        private void moveDownItem_Click(object sender, EventArgs e) { Run(() => session.Shift(session.Selected, 1)); }

        private void leftToggle_Click(object sender, EventArgs e) { SetLeftPanel(leftToggle.IsChecked); }

        private void rightToggle_Click(object sender, EventArgs e) { SetRightPanel(rightToggle.IsChecked); }

        private void fitItem_Click(object sender, EventArgs e) { zoom.SelectedIndex = 0; canvas.Zoom = 0; }

        private void tabOrderItem_Click(object sender, EventArgs e) { SetTabOrder(tabOrderItem.IsChecked); }

        /// <summary>
        /// Shows the turn of each control when Tab moves through the view (true), where a click on each, in order, gives it
        /// the next one (0, 1, 2...); false (or Esc) ends it.
        /// </summary>
        public void SetTabOrder(bool on)
        {
            canvas.ShowsTabOrder = on;
            tabOrderItem.IsChecked = on;
            Say(on ? "Tab order: click the controls in the order Tab takes them (Esc: done)" : "Tab order done");
        }

        private void layoutLinesItem_Click(object sender, EventArgs e) { canvas.ShowsLayoutLines = layoutLinesItem.IsChecked; settings.HideLayoutLines = !layoutLinesItem.IsChecked; }

        private void lightPage_Click(object sender, EventArgs e) { SetDark(false); }

        private void darkPage_Click(object sender, EventArgs e) { SetDark(true); }

        private void bothPages_Click(object sender, EventArgs e) { SetBothThemes(!session.BothThemes); }

        private void tryItem_Click(object sender, EventArgs e) { TryView(); }

        private CommandPalette palette;

        /// <summary>The palette of commands open (Ctrl+Shift+P), or null.</summary>
        public CommandPalette Palette { get { return palette != null && palette.IsOpen ? palette : null; } }

        /// <summary>Opens the palette of commands: every button of the ribbon, the tasks of the control selected, the views open.</summary>
        public CommandPalette OpenPalette()
        {
            if (Figure == null) return null;
            if (palette != null && palette.IsOpen) palette.Close();
            palette = CommandPalette.Show(Figure, Commands());
            return palette;
        }

        // the keys of the buttons of the ribbon, by their text
        private static readonly Dictionary<string, string> KeysOf = new Dictionary<string, string>
        {
            { "New view", "Ctrl+N" }, { "Open", "Ctrl+O" }, { "Save", "Ctrl+S" }, { "Undo", "Ctrl+Z" }, { "Redo", "Ctrl+Y" },
            { "Copy", "Ctrl+C" }, { "Cut", "Ctrl+X" }, { "Paste", "Ctrl+V" }, { "Duplicate", "Ctrl+D" }, { "Delete", "Delete" },
            { "Try", "F5" },
        };

        /// <summary>The commands the palette offers.</summary>
        public List<PaletteCommand> Commands()
        {
            var commands = new List<PaletteCommand>();
            foreach (RibbonTab tab in Ribbon.Tabs)
                foreach (RibbonGroup group in tab.Groups)
                    foreach (RibbonItem item in group.Items)
                    {
                        var button = item as RibbonButton;
                        if (button == null || !button.IsEnabled || string.IsNullOrEmpty(button.Text)) continue;
                        string keys;
                        KeysOf.TryGetValue(button.Text, out keys);
                        RibbonButton b = button;
                        if (button.Kind != RibbonButtonKind.DropDown || button.Items.Count == 0)
                            commands.Add(new PaletteCommand { Category = tab.Header, Name = button.Text, Shortcut = keys, Run = b.PerformClick });
                        foreach (MenuItem m in Flatten(button.Items))
                            commands.Add(new PaletteCommand { Category = tab.Header, Name = button.Text + ": " + m.Header, Shortcut = m.InputGesture, Run = m.Invoke });
                    }
            // what the control selected can do: its tasks
            DesignNode selected = session.Selected;
            if (selected != null && session.Doc != null)
                foreach (MenuItem m in Flatten(MenuOf(selected, false)))
                    commands.Add(new PaletteCommand { Category = "Selection", Name = m.Header, Shortcut = m.InputGesture, Run = m.Invoke });
            // the views open, and a few of the window
            for (int i = 0; i < documents.Count && !singleDocument; i++)
            {
                int index = i;
                commands.Add(new PaletteCommand { Category = "View", Name = "Go to " + TabName(documents[i].Path), Run = () => ShowView(index) });
            }
            if (shownDocument >= 0 && !singleDocument) commands.Add(new PaletteCommand { Category = "View", Name = "Close", Shortcut = "Ctrl+F4", Run = () => CloseView(shownDocument) });
            commands.Add(new PaletteCommand { Category = "View", Name = "Close the windows tried", Shortcut = "Shift+F5", Run = () => session.Host.CloseRunWindows() });
            commands.Add(new PaletteCommand { Category = "View", Name = "Find a control", Shortcut = "Ctrl+F", Run = () => { if (!IsRightPanelVisible) SetRightPanel(true); outlineFilter.Focus(); } });
            commands.Add(new PaletteCommand { Category = "View", Name = "Find a property", Run = () => { if (!IsRightPanelVisible) SetRightPanel(true); inspector.FocusSearch(); } });
            return commands;
        }

        // the items of a menu with those of its submenus, each named with the way to it; no separator, none disabled
        private static IEnumerable<MenuItem> Flatten(IEnumerable<MenuItem> items, string path = null)
        {
            foreach (MenuItem m in items)
            {
                if (m == null || m.IsSeparator || !m.IsEnabled) continue;
                string name = path == null ? m.Header : path + ": " + m.Header;
                if (m.Items.Count > 0) { foreach (MenuItem sub in Flatten(m.Items, name)) yield return sub; continue; }
                yield return new MenuItem(name, m.Invoke) { InputGesture = m.InputGesture };
            }
        }

        /// <summary>
        /// The view shown in a window, to be tried: from the build with its code-behind when the build is newer than the
        /// view and it is saved, else from the designer file; the status says which, and why.
        /// </summary>
        public RunResult TryView()
        {
            if (session.Doc == null) { Say("Open a view to try it"); return null; }
            RunResult r = null;
            Run(() => r = session.RunView());
            return r;
        }

        /// <summary>The page in the other theme too, beside the one edited (read only), or not.</summary>
        public void SetBothThemes(bool both)
        {
            session.BothThemes = both;
            if (bothPages != null) { bothPages.IsChecked = both; Ribbon.Invalidate(); }
            if (session.Doc != null) session.Rebuild();
            canvas.InvalidateLayout();
        }

        private void libraryItem_Click(object sender, EventArgs e) { ChooseIconZip(); }

        private void iconFolderItem_Click(object sender, EventArgs e) { ChooseIconFolder(); }

        private void glyphsItem_Click(object sender, EventArgs e) { SetIconFolder(null); }

        private void loadBuildItem_Click(object sender, EventArgs e) { ReloadBuild(); }

        private void darkDesigner_Click(object sender, EventArgs e) { SetDarkDesigner(darkDesigner.IsChecked); }

        #endregion

        #endregion

        #region Files

        // the views open, one tab each: the one shown lives in the session, the others are kept as they were
        private sealed class DocumentTab
        {
            public string Path;
            public DesignSession.DocumentState State;
        }
        private readonly List<DocumentTab> documents = new List<DocumentTab>();
        private int shownDocument = -1;
        private readonly List<string> recentViews = new List<string>();   // the views shown, the last first: Ctrl+Tab goes back to the one before

        /// <summary>The designer files open, one tab each, in the order of their tabs.</summary>
        public IList<string> OpenViews { get { return documents.Select(d => d.Path).ToList(); } }

        /// <summary>The tab shown (-1: none).</summary>
        public int ShownView { get { return shownDocument; } }

        /// <summary>
        /// Opens a view in a tab of its own (the views open stay as they are, changes and undo included); a view open
        /// already is shown, read again when it has no changes. False if it was not opened.
        /// </summary>
        public bool Open(string path)
        {
            string full;
            try { full = Path.GetFullPath(CodeBehind.DesignerPathOf(path)); }
            catch (Exception e) { Say("Not opened: " + LiveTree.Message(e)); return false; }
            int at = documents.FindIndex(d => string.Equals(d.Path, full, StringComparison.OrdinalIgnoreCase));
            if (singleDocument && at < 0 && documents.Count > 0) { Say("Not opened: this designer shows one view, " + TabName(documents[0].Path)); return false; }
            CommitEdits();
            try
            {
                if (at >= 0)
                {
                    if (at != shownDocument) ShowView(at);
                    if (!session.IsDirty) session.Open(full);
                }
                else
                {
                    if (!File.Exists(full)) throw new FileNotFoundException("no such file", full);
                    DesignSession.DocumentState kept = shownDocument >= 0 ? session.SaveState() : null;
                    try { session.Open(full); }
                    catch { if (kept != null) session.RestoreState(kept); throw; }
                    if (shownDocument >= 0) documents[shownDocument].State = kept;
                    documents.Add(new DocumentTab { Path = full });
                    shownDocument = documents.Count - 1;
                }
                settings.AddRecent(session.FilePath);
                FillRecent();
                FillDocumentBar();
                Say(session.Status);
                return true;
            }
            catch (Exception e)
            {
                Say("Not opened: " + LiveTree.Message(e));
                return false;
            }
        }

        /// <summary>
        /// Ends the typing in progress, so the view holds it: the text typed over a control on the page is written, and the
        /// field of the designer that has the keyboard (a cell of the inspector, the name) gives it up, which writes what it
        /// holds. Done before saving and before showing or closing a view.
        /// </summary>
        public void CommitEdits()
        {
            canvas.FinishTextEdit(true);
            Figure f = Figure;
            if (f != null && IsTyping) f.Input.KeyboardFocus = null;
        }

        /// <summary>Shows the view of tab <paramref name="index"/>, the one shown kept as it is.</summary>
        public void ShowView(int index)
        {
            if (index < 0 || index >= documents.Count || index == shownDocument) return;
            CommitEdits();
            if (shownDocument >= 0) documents[shownDocument].State = session.SaveState();
            session.RestoreState(documents[index].State);
            documents[index].State = null;
            shownDocument = index;
            FillDocumentBar();
            Say(Path.GetFileName(session.FilePath));
        }

        /// <summary>Closes the tab of a view, asking to save its changes; false if it stays open.</summary>
        public bool CloseView(int index)
        {
            if (index < 0 || index >= documents.Count) return false;
            CommitEdits();
            if (index != shownDocument) ShowView(index);
            if (!AskToSaveShown()) return false;
            documents.RemoveAt(index);
            if (documents.Count == 0) { shownDocument = -1; session.CloseDocument(); }
            else
            {
                shownDocument = Math.Min(index, documents.Count - 1);
                session.RestoreState(documents[shownDocument].State);
                documents[shownDocument].State = null;
            }
            FillDocumentBar();
            UpdateTitle();
            return true;
        }

        /// <summary>
        /// True when the designer shows one view alone, as inside another program that has tabs of its own: no tabs over
        /// the page (the play that tries the view and the breadcrumbs stay), no shortcut nor command of the palette that
        /// goes to another view or closes this one, and <see cref="Open"/> refuses a second view. False by default. It is set
        /// before a second view is open.
        /// </summary>
        public bool SingleDocument
        {
            get { return singleDocument; }
            set
            {
                if (value == singleDocument) return;
                if (value && documents.Count > 1) throw new InvalidOperationException("more than one view is open");
                singleDocument = value;
                FillDocumentBar();
            }
        }
        private bool singleDocument;

        private readonly TabControl documentTabs = new TabControl { CanReorderTabs = true, Height = 35, Focusable = false };   // the keys stay with the page
        private readonly StripPlay stripPlay = new StripPlay { CornerRadius = 7 };
        private bool fillingTabs;

        // the tabs of the views in the colors of the designer: those of an editor of code, the tab shown of the card's color,
        // the top left corner round as the card's
        private void LookTabs()
        {
            TabStyle look = TabStyle.Documents(Fluent.Dark);
            look.FillColor = Fluent.Card;
            look.CornerRadius = 7;
            documentTabs.Style = look;
            stripPlay.Look = look;
            documentTabs.Invalidate();
            stripPlay.Invalidate();
        }
        private readonly Breadcrumbs breadcrumbs = new Breadcrumbs { Margin = new Thickness(0, 4, 0, 0) };

        /// <summary>The way to the control selected, under the tabs.</summary>
        public Breadcrumbs Breadcrumbs { get { return breadcrumbs; } }

        // the name and icon of a node in the breadcrumbs and their menus
        private Crumb CrumbOf(DesignNode n)
        {
            if (session.Doc != null && n == session.Doc.View) return new Crumb { Text = session.Doc.ClassName, Icon = Fluent.AtlasView, Tag = n };
            string type = n.TypeName ?? "";
            type = type.Substring(type.LastIndexOf('.') + 1);
            return new Crumb { Text = n.Field, Icon = Fluent.ControlIcon(type), Tag = n };
        }

        // the view, the panels the control selected is in, and the control
        private void FillBreadcrumbs()
        {
            breadcrumbs.Crumbs.Clear();
            if (session.Doc != null)
            {
                var way = new List<DesignNode>();
                for (DesignNode n = session.Selected; n != null; n = n.Parent) way.Insert(0, n);
                if (way.Count == 0 || way[0] != session.Doc.View) way.Insert(0, session.Doc.View);
                foreach (DesignNode n in way) breadcrumbs.Crumbs.Add(CrumbOf(n));
            }
            breadcrumbs.IsVisible = breadcrumbs.Crumbs.Count > 0;
            breadcrumbs.Invalidate();
        }

        /// <summary>
        /// The menu of a part of the breadcrumbs: the controls of its level (the one there checked), and for the last part
        /// the controls inside it; a choice selects it.
        /// </summary>
        public List<MenuItem> CrumbItems(int index)
        {
            var items = new List<MenuItem>();
            if (index < 0 || index >= breadcrumbs.Crumbs.Count) return items;
            var node = breadcrumbs.Crumbs[index].Tag as DesignNode;
            if (node == null) return items;
            Func<DesignNode, MenuItem> item = n => { DesignNode target = n; Crumb c = CrumbOf(n); IconSource icon = c.Icon; return new MenuItem(c.Text, () => Select(target)) { Icon = icon == null ? null : (Action<SkiaSharp.SKCanvas, SkiaSharp.SKRect>)((canvas, r) => icon.Draw(canvas, r, Fluent.Text)), IsChecked = n == node }; };
            IEnumerable<DesignNode> level = node.Parent != null ? (IEnumerable<DesignNode>)node.Parent.Children : node == session.Doc.View ? new[] { node } : (IEnumerable<DesignNode>)session.Doc.View.Children;
            items.AddRange(level.Select(item));
            if (index == breadcrumbs.Crumbs.Count - 1 && node.Children.Count > 0)
            {
                items.Add(MenuItem.Separator());
                items.AddRange(node.Children.Select(item));
            }
            return items;
        }

        private void CrumbMenu(int index, ScottPlot.Pixel at)
        {
            List<MenuItem> items = CrumbItems(index);
            if (items.Count > 0 && Figure != null) ContextMenu.Show(Figure, items, at);
        }

        private void Select(DesignNode n)
        {
            session.Selected = session.Doc.Find(n.Field) ?? n;
        }

        /// <summary>The tabs of the views open, over the page: a <see cref="TabControl"/> whose pages are empty, one per view.</summary>
        public TabControl DocumentTabs { get { return documentTabs; } }

        /// <summary>The play at the right end of the tabs, which tries the view (F5).</summary>
        public StripPlay StripPlay { get { return stripPlay; } }

        // the name of a view in its tab: the file without .Designer.cs
        private static string TabName(string path)
        {
            string name = Path.GetFileName(path);
            return name.EndsWith(".Designer.cs", StringComparison.OrdinalIgnoreCase) ? name.Substring(0, name.Length - ".Designer.cs".Length) : name;
        }

        // the tabs over the page: one per view open, its name, a dot when changed, a cross to close it
        private void FillDocumentBar()
        {
            // the order the views were shown in, the last first
            if (shownDocument >= 0 && shownDocument < documents.Count)
            {
                recentViews.Remove(documents[shownDocument].Path);
                recentViews.Insert(0, documents[shownDocument].Path);
            }
            recentViews.RemoveAll(r => !documents.Any(d => d.Path == r));
            fillingTabs = true;
            try
            {
                var pages = new List<TabItem>();
                for (int i = 0; i < documents.Count; i++)
                {
                    bool shown = i == shownDocument, dirty = shown ? session.IsDirty : documents[i].State != null && documents[i].State.Dirty;
                    pages.Add(new TabItem(TabName(documents[i].Path)) { ToolTip = documents[i].Path, IsModified = dirty, Icon = Fluent.AtlasView, CanClose = true });
                }
                // two views of one name: each with its folder
                for (int i = 0; i < pages.Count; i++)
                    if (pages.Where((t, k) => k != i && t.Header == pages[i].Header).Any())
                        pages[i].Description = Path.GetFileName(Path.GetDirectoryName(documents[i].Path));
                documentTabs.Items.Clear();
                documentTabs.Items.AddRange(pages);
                if (shownDocument >= 0 && shownDocument < pages.Count) documentTabs.SelectedIndex = shownDocument;
            }
            finally { fillingTabs = false; }
            documentTabs.IsVisible = !singleDocument;
            documentBar.IsVisible = documents.Count > 0;
        }

        /// <summary>Puts the tab of a view at another place among the tabs.</summary>
        public void MoveView(int from, int to)
        {
            if (from < 0 || from >= documents.Count || to < 0 || to >= documents.Count || from == to) return;
            DocumentTab moved = documents[from];
            DocumentTab shown = shownDocument >= 0 ? documents[shownDocument] : null;
            documents.RemoveAt(from);
            documents.Insert(to, moved);
            shownDocument = shown != null ? documents.IndexOf(shown) : -1;
            FillDocumentBar();
        }

        // the views open closed from the last, those chosen; one kept open (its changes not to be lost) keeps the rest
        private Action CloseWhere(Func<int, bool> which)
        {
            return () =>
            {
                for (int i = documents.Count - 1; i >= 0; i--)
                    if (which(i) && !CloseView(i)) break;
            };
        }

        private bool IsDirtyAt(int i) { return i == shownDocument ? session.IsDirty : documents[i].State != null && documents[i].State.Dirty; }

        // the menu of a tab, as an editor of code has it
        internal List<MenuItem> TabMenu(int index)
        {
            string path = index >= 0 && index < documents.Count ? documents[index].Path : null;
            Func<int> place = () => documents.FindIndex(d => d.Path == path);
            return new List<MenuItem>
            {
                new MenuItem("Close", () => { int i = place(); if (i >= 0) CloseView(i); }) { InputGesture = "Ctrl+F4" },
                new MenuItem("Close Others", CloseWhere(i => documents[i].Path != path)) { IsEnabled = documents.Count > 1 },
                new MenuItem("Close to the Right", CloseWhere(i => i > place())) { IsEnabled = index < documents.Count - 1 },
                new MenuItem("Close Saved", CloseWhere(i => !IsDirtyAt(i))),
                new MenuItem("Close All", CloseWhere(i => true)),
                MenuItem.Separator(),
                new MenuItem("Copy Path", () => { if (path != null) ToClipboard(path); }) { IsEnabled = window != null },
                new MenuItem("Copy Relative Path", () => { if (path != null) ToClipboard(RelativePath(path)); }) { IsEnabled = window != null },
            };
        }

        // a path from the folder of the project open (else the path itself)
        private string RelativePath(string path)
        {
            string root = CurrentProject != null ? CurrentProject.Folder : null;
            if (string.IsNullOrEmpty(root)) return path;
            string full = Path.GetFullPath(path), folder = Path.GetFullPath(root).TrimEnd('\\', '/') + Path.DirectorySeparatorChar;
            return full.StartsWith(folder, StringComparison.OrdinalIgnoreCase) ? full.Substring(folder.Length) : path;
        }

        /// <summary>The entries the toolbox shows, group by group.</summary>
        public IEnumerable<ToolboxEntry> ToolboxShown { get { return toolbox.Items.SelectMany(g => g.Items).Select(i => i.Tag as ToolboxEntry).Where(t => t != null); } }

        /// <summary>The entry of the toolbox under a pixel, or null.</summary>
        public ToolboxEntry ToolboxEntryAt(ScottPlot.Pixel p)
        {
            if (!toolbox.IsVisible) return null;
            foreach (ViewItem group in toolbox.Items)
                foreach (ViewItem item in group.Items)
                {
                    ScottPlot.PixelRect r = toolbox.ItemRect(item);
                    if (r.Width > 0 && p.X >= r.Left && p.X <= r.Right && p.Y >= r.Top && p.Y <= r.Bottom) return item.Tag as ToolboxEntry;
                }
            return null;
        }

        /// <summary>The node of the line of the outline under a pixel, or null.</summary>
        public DesignNode OutlineNodeAt(ScottPlot.Pixel p)
        {
            if (session.Doc == null) return null;
            foreach (DesignNode n in new[] { session.Doc.View }.Concat(session.Doc.Nodes))
            {
                ViewItem item = Find(outline.Items, n);
                if (item == null) continue;
                ScottPlot.PixelRect r = outline.ItemRect(item);
                if (r.Width > 0 && p.X >= r.Left && p.X <= r.Right && p.Y >= r.Top && p.Y <= r.Bottom) return n;
            }
            return null;
        }

        /// <summary>
        /// The rows of a tree, typed: one row a line, two spaces deeper for a row under the one above (a Tab is two
        /// spaces). OK writes them (<see cref="DesignSession.SetTree"/>). The dialog, or null.
        /// </summary>
        public Dialog EditTree(DesignNode node, ItemsDescription items)
        {
            if (Figure == null || node == null || items == null) return null;
            var lines = items.Texts.Select((t, i) => new string(' ', 2 * (items.Depths != null && i < items.Depths.Length ? items.Depths[i] : 0)) + t);
            var box = new TextArea(string.Join("\n", lines)) { Height = 220 };
            string message = "One row a line; two spaces at the start put a row under the one above it." + (session.ItemsAreTexts(node) ? "" : " These rows are written with more than their texts: on OK they are written again as texts alone.");
            var dialog = new Dialog("The rows of " + node.Field, message, "OK", "Cancel") { PreferredWidth = 420, Content = box };
            dialog.Closed += (s, e) =>
            {
                if (dialog.Result != "OK") return;
                Run(() => session.SetTree(session.Doc.Find(node.Field) ?? node, items, TreeRows(box.Text)));
            };
            dialog.Show(Figure);
            box.Focus();
            return dialog;
        }

        /// <summary>The rows typed for a tree (see <see cref="EditTree"/>): how deep each is, and its text; empty lines left out.</summary>
        public static List<KeyValuePair<int, string>> TreeRows(string text)
        {
            var rows = new List<KeyValuePair<int, string>>();
            foreach (string raw in (text ?? "").Replace("\r", "").Split('\n'))
            {
                string line = raw.Replace("\t", "  ");
                string trimmed = line.TrimStart(' ');
                if (trimmed.Trim().Length == 0) continue;
                rows.Add(new KeyValuePair<int, string>((line.Length - trimmed.Length) / 2, trimmed.TrimEnd()));
            }
            return rows;
        }

        /// <summary>
        /// The editor of the items of a list: their texts, or for a list of columns a row each with a value per column;
        /// OK writes them.
        /// </summary>
        public ListEditor EditItems(DesignNode node, ItemsDescription items)
        {
            if (Figure == null || node == null || items == null) return null;
            if (items.Kind == "Tree") { EditTree(node, items); return null; }
            if (items.Kind != "ViewItems" || items.Headers == null)
                return inspector.EditItems(items, !session.ItemsAreTexts(node), list => Run(() => session.SetItems(session.Doc.Find(node.Field) ?? node, items, list)));
            string message = session.ItemsAreTexts(node) ? null : "These items are written with more than their texts: on OK they are written again as texts alone.";
            var rows = items.Texts.Select((t, i) => new[] { t }.Concat(i < items.Values.Length ? items.Values[i] : new string[0]).ToArray());
            return ListEditor.ShowRows(Figure, message, items.Headers, rows, list => Run(() => session.SetRows(session.Doc.Find(node.Field) ?? node, items, list)));
        }

        /// <summary>
        /// The editor of the columns of a list, a tree or a grid: header, width, minimum, alignment, read-only, resizable,
        /// shown, and their order; OK writes them.
        /// </summary>
        public ListEditor EditColumns(DesignNode node)
        {
            if (Figure == null || node == null) return null;
            string message = session.ColumnsAreSimple(node) ? null : "These columns are written with more than the editor shows: on OK they are written again.";
            // with a data type: the properties of its objects for each column, and Add from data
            string[] properties = session.ItemProperties(node).Select(x => x.Split('|')).Where(x => x.Length < 4 || x[3].Length == 0).Select(x => x[0]).ToArray();
            Func<IEnumerable<ColumnSpec>, List<ColumnSpec>> fromData = properties.Length == 0 ? null : (Func<IEnumerable<ColumnSpec>, List<ColumnSpec>>)(have => session.ColumnsFromData(node, have));
            ListEditor editor = ListEditor.ShowColumns(Figure, message, session.ColumnsOf(node), columns => Run(() => session.SetColumns(session.Doc.Find(node.Field) ?? node, columns)), properties, fromData);
            return editor;
        }

        // the row Inlines of the control selected (a TextBlock), null: none, or code the editor does not edit
        private PropertyDescription InlinesOf()
        {
            PropertyDescription p = session.Last != null && session.Last.Properties != null ? session.Last.Properties.FirstOrDefault(x => x.Kind == PropertyKind.Inlines) : null;
            return p != null && !p.IsOwnCode ? p : null;
        }

        /// <summary>The editor of the pieces of the formatted text of <paramref name="node"/> (selected), or null.</summary>
        public InlineEditor EditInlines(DesignNode node)
        {
            PropertyDescription p = InlinesOf();
            if (Figure == null || node == null || p == null) return null;
            DesignDocument opened = session.Doc;
            return InlineEditor.Show(Figure, p.Pieces ?? new InlinePiece[0], p.PiecesBeyondEditor, pieces =>
            {
                // the view it was opened for, still shown (not closed nor another one shown meanwhile)
                if (session.Doc == null || session.Doc != opened || session.Doc.Find(node.Field) == null) { Say(node.Field + ".Inlines is not changed: the view is no longer shown"); return; }
                Run(() =>
                {
                    TypeResolver names = session.Doc.Resolver();
                    string made;
                    try { made = InlineCode.Write(pieces, names) ?? p.DefaultCode ?? "null"; }
                    catch (Exception x) { Say(node.Field + ".Inlines is not changed: " + x.Message); return; }
                    session.SetProperty(session.Doc.Find(node.Field), p, made, names.Added.ToArray());
                });
            });
        }

        /// <summary>Raised when the designer turns dark or light: a window of its own follows (its title bar).</summary>
        public event EventHandler LookChanged;

        // the properties of a control worth binding, with the kind of value each takes
        private static IEnumerable<string[]> BindableOf(DesignNode n)
        {
            string type = n.TypeName.Substring(n.TypeName.LastIndexOf('.') + 1);
            switch (type)
            {
                case "TextBox": case "TextArea": case "AutoCompleteBox": yield return new[] { "Text", "text" }; break;
                case "TextBlock": yield return new[] { "Text", "text" }; break;
                case "Slider": case "NumericUpDown": case "ProgressBar": case "Knob": case "Gauge": yield return new[] { "Value", "number" }; break;
                case "CheckBox": case "ToggleSwitch": case "RadioButton": yield return new[] { "IsChecked", "bool" }; break;
                case "ComboBox": case "ListBox": case "SegmentedControl": case "RadioGroup": case "DataGrid": case "TreeView":
                    if (type != "TreeView" && type != "DataGrid" && type != "RadioGroup") yield return new[] { "SelectedIndex", "integer" };
                    yield return new[] { "ItemsSource", "collection" };
                    yield return new[] { "SelectedValue", "object" };
                    break;
                case "Button": yield return new[] { "Content", "text" }; break;
            }
            yield return new[] { "IsEnabled", "bool" };
            yield return new[] { "IsVisible", "bool" };
        }

        // a property of the data of that type can feed a value of that kind
        private static bool Fits(string kind, string type)
        {
            switch (kind)
            {
                case "text": case "object": return true;
                case "number": return type == "Double" || type == "Single" || type == "Int32" || type == "Int64" || type == "Decimal" || type == "Int16" || type == "Byte";
                case "integer": return type == "Int32" || type == "Int64" || type == "Int16";
                case "bool": return type == "Boolean";
                default: return false;
            }
        }

        /// <summary>Saves controls in the group Mine of the toolbox under <paramref name="name"/>; false if it was not saved.</summary>
        public bool SaveInToolbox(IList<DesignNode> nodes, string name)
        {
            name = (name ?? "").Trim();
            if (name.Length == 0 || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) { Say("Not a name for the toolbox: " + name); return false; }
            try
            {
                string kind = nodes.Count > 0 && nodes[0].Info != null && nodes[0].Info.Kind != null ? nodes[0].Info.Kind : "Element";
                settings.SaveSnippet(name, kind, session.Copy(nodes));
                FillToolbox();
                Say(name + " is in the toolbox, group Mine: drag it, or double click it, to put it in a view");
                return true;
            }
            catch (Exception e) { Say("Not saved: " + LiveTree.Message(e)); return false; }
        }

        /// <summary>Takes a group of controls out of the group Mine of the toolbox.</summary>
        public void RemoveFromToolbox(string name)
        {
            try { settings.DeleteSnippet(name); FillToolbox(); Say(name + " is no longer in the toolbox"); }
            catch (Exception e) { Say("Not removed: " + LiveTree.Message(e)); }
        }

        // a name for a new view beside the one open: PartView, PartView2...
        private string NextViewName()
        {
            string folder = Path.GetDirectoryName(session.FilePath);
            for (int i = 1; ; i++)
            {
                string name = i == 1 ? "PartView" : "PartView" + i;
                if (!File.Exists(Path.Combine(folder, name + ".cs")) && !File.Exists(Path.Combine(folder, name + ".Designer.cs"))) return name;
            }
        }

        /// <summary>The list of what to look at by hand after the last view made of controls (empty: nothing).</summary>
        public List<string> LastExtractReport { get; private set; } = new List<string>();

        /// <summary>
        /// Makes a view <paramref name="name"/> (a class name) of controls, beside the view open: they move into it, their
        /// handlers are copied to its code-behind, and an instance of it takes their place. False if it was not made.
        /// </summary>
        public bool MakeView(IList<DesignNode> nodes, string name)
        {
            name = (name ?? "").Trim();
            if (name.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)) name = name.Substring(0, name.Length - 3);
            if (!CSharpText.IsIdentifier(name)) { Say(name + " is not a name for a class"); return false; }
            try
            {
                LastExtractReport = session.ExtractView(nodes, Path.Combine(Path.GetDirectoryName(session.FilePath), name + ".cs"));
                session.CurrentProjectReload();
                FillProject();
                Say("Made " + name + (LastExtractReport.Count > 0 ? ": " + string.Join("; ", LastExtractReport) : ""));
                return true;
            }
            catch (Exception e) { Say("Not made: " + LiveTree.Message(e)); return false; }
        }

        /// <summary>What may be wrong in the view open, as the tab Problems lists it.</summary>
        public List<DesignProblem> Problems { get; private set; } = new List<DesignProblem>();

        /// <summary>The list of the tab Problems.</summary>
        public ListBox ProblemList { get { return problemList; } }

        // the problems found again after each change: the list, and their number on the tab
        private void FillProblems()
        {
            List<DesignProblem> found;
            try { found = session.FindProblems(); }
            catch (Exception) { found = new List<DesignProblem>(); }
            if (found.Select(p => p.Field + p.Text).SequenceEqual(Problems.Select(p => p.Field + p.Text))) return;
            Problems = found;
            updating = true;
            try
            {
                problemList.Items.Clear();
                foreach (DesignProblem p in found) problemList.Items.Add(new ViewItem(p.Text) { Tag = p });
                if (found.Count == 0) problemList.Items.Add(new ViewItem("Nothing found"));
                leftTabs.Items[2] = found.Count == 0 ? "Problems" : "Problems (" + found.Count + ")";
                leftTabs.Invalidate();
            }
            finally { updating = false; }
        }

        private void problemList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (updating) return;
            var p = problemList.SelectedItem != null ? problemList.SelectedItem.Tag as DesignProblem : null;
            if (p == null || session.Doc == null) return;
            DesignNode n = p.Field == "this" ? session.Doc.View : session.Doc.Find(p.Field);
            if (n != null) session.Selected = n;
        }

        // the lists of the Undo and Redo buttons: what each change did, the last first; a pick goes back to there
        private void FillHistory()
        {
            undoItem.Items.Clear();
            IList<string> undone = session.UndoNames;
            for (int i = 0; i < Math.Min(15, undone.Count); i++)
            {
                int count = i + 1;
                undoItem.Items.Add(new MenuItem(undone[i], () => Undo(count)));
            }
            if (undone.Count > 15) undoItem.Items.Add(new MenuItem("… " + (undone.Count - 15) + " more", () => { }) { IsEnabled = false });
            redoItem.Items.Clear();
            IList<string> redone = session.RedoNames;
            for (int i = 0; i < Math.Min(15, redone.Count); i++)
            {
                int count = i + 1;
                redoItem.Items.Add(new MenuItem(redone[i], () => Redo(count)));
            }
        }

        /// <summary>The box that finds a control in the outline.</summary>
        public TextBox OutlineFilter { get { return outlineFilter; } }

        /// <summary>The menu of a control open on the page (its tasks, or its right-click menu), or null.</summary>
        public ContextMenu OpenMenu { get; private set; }

        // a menu of a control at a pixel of the canvas: with the clipboard for a right click, its tasks alone for the arrow
        private void ShowMenu(DesignNode n, ScottPlot.Pixel at, bool withClipboard)
        {
            if (n != null) ShowItems(MenuOf(n, withClipboard), at);
        }

        private void ShowItems(List<MenuItem> items, ScottPlot.Pixel at)
        {
            Figure f = Figure;
            if (f == null || items.Count == 0) return;
            if (OpenMenu != null && OpenMenu.IsOpen) OpenMenu.Close();
            OpenMenu = ContextMenu.Show(f, items, at);
            OpenMenu.Closed += (s, e) => OpenMenu = null;
        }

        /// <summary>
        /// The menu of a part of the ruler of a grid: for a row or column its length (Auto, a share, its size now in pixels),
        /// one more before or after it, its removal; for the + the kinds of one more at the end.
        /// </summary>
        public List<MenuItem> RulerMenu(GridRulerHit hit)
        {
            var items = new List<MenuItem>();
            DesignNode g = hit.Grid;
            if (g == null || g.Info == null) return items;
            bool row = hit.Row;
            string[] now = row ? g.Info.GridRowLengths : g.Info.GridColumnLengths;
            if (now.Length == 0) now = new[] { "*" };
            string what = row ? "row" : "column";
            Func<int, string, MenuItem> insert = (at, length) => new MenuItem(length, () => Run(() =>
            {
                var list = now.ToList();
                list.Insert(at, length);
                session.SetGridLengths(g, row, list, insertedAt: at);
            }));
            if (hit.Index < 0)
            {
                items.Add(insert(now.Length, "Auto"));
                items.Add(insert(now.Length, "*"));
                items.Add(insert(now.Length, row ? "40" : "120"));
                foreach (MenuItem i in items) i.Header = "One more " + what + ": " + i.Header;
                return items;
            }
            int index = hit.Index;
            string size = Math.Max(0, Math.Round(hit.Size)).ToString(System.Globalization.CultureInfo.InvariantCulture);
            Func<string, string, MenuItem> set = (header, length) => new MenuItem(header, () => Run(() =>
            {
                string[] list = (string[])now.Clone();
                list[index] = length;
                session.SetGridLengths(g, row, list);
            })) { IsChecked = string.Equals(now[index], length, StringComparison.OrdinalIgnoreCase) };
            items.Add(set("Auto: as " + (row ? "tall" : "wide") + " as what is in it", "Auto"));
            items.Add(set("*: a share of what is left", "*"));
            items.Add(set("Fixed: " + size + " pixels", size));
            items.Add(MenuItem.Separator());
            items.Add(new MenuItem("Insert a " + what + (row ? " above" : " before"), () => Run(() =>
            {
                var list = now.ToList();
                list.Insert(index, now[index].EndsWith("*", StringComparison.Ordinal) ? "*" : "Auto");
                session.SetGridLengths(g, row, list, insertedAt: index);
            })));
            items.Add(new MenuItem("Insert a " + what + (row ? " below" : " after"), () => Run(() =>
            {
                var list = now.ToList();
                list.Insert(index + 1, now[index].EndsWith("*", StringComparison.Ordinal) ? "*" : "Auto");
                session.SetGridLengths(g, row, list, insertedAt: index + 1);
            })));
            if (now.Length > 1)
                items.Add(new MenuItem("Remove this " + what, () => Run(() =>
                {
                    var list = now.ToList();
                    list.RemoveAt(index);
                    session.SetGridLengths(g, row, list, removedAt: index);
                })));
            return items;
        }

        /// <summary>
        /// What can be done with a control on the page: add the parts it holds (tabs, groups, buttons of each size, items),
        /// rows and columns of a grid, its items, select the panel above, give back the size of its content, delete it;
        /// for a right click (<paramref name="withClipboard"/>) cut, copy, paste and duplicate first.
        /// </summary>
        public List<MenuItem> MenuOf(DesignNode n, bool withClipboard)
        {
            var items = new List<MenuItem>();
            if (n == null || session.Doc == null) return items;
            bool isView = n == session.Doc.View;
            // several selected: line them up, one size, even spaces
            List<DesignNode> several = session.Selection.Where(x => x != session.Doc.View).ToList();
            if (withClipboard && several.Count > 1 && several.Contains(n))
            {
                Func<string, MenuItem> align = how => new MenuItem(how, () => Run(() => session.Align(several, how)));
                items.Add(MenuItem.Submenu("Align", align("Left"), align("Center"), align("Right"), MenuItem.Separator(), align("Top"), align("Middle"), align("Bottom")));
                items.Add(MenuItem.Submenu("Make same size",
                    new MenuItem("Width", () => Run(() => session.SameSize(several, true, false))),
                    new MenuItem("Height", () => Run(() => session.SameSize(several, false, true))),
                    new MenuItem("Both", () => Run(() => session.SameSize(several, true, true)))));
                if (several.Count > 2 && several.All(x => DesignSession.CanvasName(x.Parent) != null && x.Parent == several[0].Parent))
                    items.Add(MenuItem.Submenu("Space evenly",
                        new MenuItem("Across", () => Run(() => session.SpaceEvenly(several, true))),
                        new MenuItem("Down", () => Run(() => session.SpaceEvenly(several, false)))));
                items.Add(MenuItem.Separator());
            }
            if (withClipboard && !isView)
            {
                items.Add(new MenuItem("Cut", CutSelected) { InputGesture = "Ctrl+X" });
                items.Add(new MenuItem("Copy", CopySelected) { InputGesture = "Ctrl+C" });
                items.Add(new MenuItem("Paste", PasteHere) { InputGesture = "Ctrl+V" });
                items.Add(new MenuItem("Duplicate", DuplicateSelected) { InputGesture = "Ctrl+D" });
                items.Add(MenuItem.Separator());
            }
            int before = items.Count;
            string accepts = n.Info != null ? n.Info.Accepts : null;
            Func<string, Type, string[], MenuItem> add = (text, type, values) => new MenuItem(text, () => Run(() =>
                session.Insert(type, n, -1, -1, -1, values == null ? null : new[] { new KeyValuePair<string, string>(values[0], values[1]) })));
            switch (accepts)
            {
                case "RibbonTab":
                    items.Add(add("Add tab", typeof(RibbonTab), null));
                    break;
                case "RibbonGroup":
                    items.Add(add("Add group", typeof(RibbonGroup), null));
                    break;
                case "RibbonItem":
                    items.Add(add("Add large button", typeof(RibbonButton), null));
                    items.Add(add("Add medium button", typeof(RibbonButton), new[] { "Size", "RibbonItemSize.Medium" }));
                    items.Add(add("Add small button", typeof(RibbonButton), new[] { "Size", "RibbonItemSize.Small" }));
                    items.Add(add("Add toggle button", typeof(RibbonButton), new[] { "Kind", "RibbonButtonKind.Toggle" }));
                    items.Add(add("Add drop-down button", typeof(RibbonButton), new[] { "Kind", "RibbonButtonKind.DropDown" }));
                    items.Add(add("Add split button", typeof(RibbonButton), new[] { "Kind", "RibbonButtonKind.Split" }));
                    items.Add(add("Add gallery", typeof(RibbonGallery), null));
                    items.Add(add("Add separator", typeof(RibbonSeparator), null));
                    break;
                case "MenuItem":
                    items.Add(add("Add item", typeof(MenuItem), null));
                    break;
                case "TabItem":
                    items.Add(add("Add tab", typeof(TabItem), null));
                    break;
                case "Element":
                    if (!DesignTypes.Accepts(n, "Element", n.Children.Count)) break;
                    items.Add(MenuItem.Submenu("Add control",
                        add("Button", typeof(Button), null), add("Text", typeof(TextBlock), null), add("Text box", typeof(TextBox), null),
                        add("Check box", typeof(CheckBox), null), add("Combo box", typeof(ComboBox), null), add("Stack panel", typeof(StackPanel), null),
                        add("Grid", typeof(Grid), null), add("Border", typeof(Border), null)));
                    break;
            }
            // a picture: its image chosen (embedded in the project), how it fills its room
            if (IsImage(n))
            {
                items.Add(new MenuItem("Choose image…", () => ShowIconPicker(n, "Source")));
                string stretchNow = n.Get("Stretch");
                string shownStretch = stretchNow != null ? stretchNow.Substring(stretchNow.LastIndexOf('.') + 1) : "Uniform";
                items.Add(MenuItem.Submenu("Stretch", Enum.GetNames(typeof(AtlasPlot.Icons.Stretch)).Select(name => new MenuItem(name, () => Run(() =>
                    session.SetValue(n, "Stretch", Enum.Parse(typeof(AtlasPlot.Icons.Stretch), name)))) { IsChecked = name == shownStretch }).ToArray()));
            }
            if (n.Info != null && n.Info.GridRowLengths != null && n.Info.GridColumnLengths != null)
            {
                string[] rows = n.Info.GridRowLengths, columns = n.Info.GridColumnLengths;
                items.Add(new MenuItem("Add row", () => Run(() => session.SetValue(n, "RowDefinitions", new RowDefinitions(string.Join(",", (rows.Length == 0 ? new[] { "*" } : rows).Concat(new[] { "Auto" })))))));
                items.Add(new MenuItem("Add column", () => Run(() => session.SetValue(n, "ColumnDefinitions", new ColumnDefinitions(string.Join(",", (columns.Length == 0 ? new[] { "*" } : columns).Concat(new[] { "*" })))))));
                if (rows.Length > 1) items.Add(new MenuItem("Remove last row", () => Run(() => session.SetValue(n, "RowDefinitions", new RowDefinitions(string.Join(",", rows.Take(rows.Length - 1)))))));
                if (columns.Length > 1) items.Add(new MenuItem("Remove last column", () => Run(() => session.SetValue(n, "ColumnDefinitions", new ColumnDefinitions(string.Join(",", columns.Take(columns.Length - 1)))))));
            }
            if (n == session.Selected && session.Last.Items != null)
            {
                ItemsDescription list = session.Last.Items;
                items.Add(new MenuItem("Edit items…", () => EditItems(n, list)));
            }
            if (DesignSession.HasColumns(n)) items.Add(new MenuItem("Edit columns…", () => EditColumns(n)));
            // formatted text: the editor of its pieces, as the row Inlines of the inspector opens it
            if (n == session.Selected && InlinesOf() != null) items.Add(new MenuItem("Edit formatted text…", () => EditInlines(n)));
            // its events: the usual ones first, those handled checked; a click writes the handler or goes to it
            if (n == session.Selected && session.Last.Events.Length > 0)
            {
                List<MenuItem> events = EventsOf(n).Select(e => new MenuItem(e, () => GoToEvent(n, e)) { IsChecked = n.Events.Any(x => x.Name == e) }).ToList();
                events.Add(MenuItem.Separator());
                events.Add(new MenuItem("All events…", () => ShowPage(true)));
                items.Add(MenuItem.Submenu("Events", events.ToArray()));
            }
            if ((isView || n == session.Doc.Root) && !session.HasTitleBar) items.Add(new MenuItem("Add title bar", () => Run(() => session.AddTitleBar())));
            if (isView || n == session.Doc.Root) items.Add(new MenuItem("Add command", () => Run(() => session.AddCommand())));
            // the menu of a right click on it: added, or chosen to edit (shown open on the page)
            if (n.Info != null && n.Info.Kind == "Element" && !session.Doc.Components.Contains(n))
            {
                DesignNode menu = session.ContextMenuOf(n);
                if (menu == null) items.Add(new MenuItem("Add context menu", () => Run(() => session.AddContextMenu(n))));
                else items.Add(new MenuItem("Edit context menu", () => session.Selected = menu));
            }
            // the data of the view: its type, and the bindings of the controls to its properties
            if (isView)
            {
                string[] types = session.Host.DataTypes(session.FilePath);
                string current = session.Doc.DataType;
                var choices = new List<MenuItem> { new MenuItem("None", () => Run(() => session.SetDataType(null))) { IsChecked = current == null } };
                choices.AddRange(types.Select(t => new MenuItem(t, () => Run(() => session.SetDataType(t))) { IsChecked = t == current }));
                if (current != null && !types.Contains(current)) choices.Add(new MenuItem(current, () => { }) { IsChecked = true });
                items.Add(MenuItem.Submenu("Data type" + (current != null ? ": " + current.Substring(current.LastIndexOf('.') + 1) : ""), choices.ToArray()));
            }
            else if (session.Doc.DataType != null && n.Info != null && n.Info.Kind == "Element")
            {
                string[] props = session.DataProperties();
                var bindable = new List<MenuItem>();
                foreach (string[] target in BindableOf(n))
                {
                    string property = target[0], kind = target[1];
                    string bound = session.BindingOf(n, property);
                    var paths = props.Select(x => x.Split('|')).Where(x => kind == "collection" ? x.Length > 3 && x[3].Length > 0 : Fits(kind, x[1])).Select(x => new MenuItem(x[0] + " (" + x[1] + ")", () => Run(() => session.Bind(n, property, x[0]))) { IsChecked = bound == x[0] }).ToList();
                    if (bound != null) { paths.Add(MenuItem.Separator()); paths.Add(new MenuItem("Not bound", () => Run(() => session.Bind(n, property, null)))); }
                    if (paths.Count > 0) bindable.Add(MenuItem.Submenu(property + (bound != null ? " → " + bound : ""), paths.ToArray()));
                }
                if (bindable.Count > 0) items.Add(MenuItem.Submenu("Bind", bindable.ToArray()));
                // the objects of its ItemsSource: what each column shows, where a tree's children are
                string[] ofObjects = session.ElementProperties(n);
                if (ofObjects.Length > 0)
                {
                    string[][] parts = ofObjects.Select(x => x.Split('|')).ToArray();
                    string[][] ofAll = session.ItemProperties(n).Select(x => x.Split('|')).ToArray();   // in a tree, the children's too
                    List<ColumnSpec> columns = DesignSession.HasColumns(n) ? session.ColumnsOf(n) : new List<ColumnSpec>();
                    var shows = new List<MenuItem>();
                    for (int c = 0; c < columns.Count; c++)
                    {
                        int column = c;
                        string now = columns[c].BindingPath;
                        var choices = ofAll.Where(x => x.Length < 4 || x[3].Length == 0).Select(x => new MenuItem(x[0] + " (" + x[1] + ")", () => Run(() => session.SetColumnBinding(n, column, x[0]))) { IsChecked = now == x[0] }).ToList();
                        if (now != null) { choices.Add(MenuItem.Separator()); choices.Add(new MenuItem("Nothing", () => Run(() => session.SetColumnBinding(n, column, null)))); }
                        shows.Add(MenuItem.Submenu((columns[c].Header.Length > 0 ? columns[c].Header : "Column " + (c + 1)) + (now != null ? " → " + now : ""), choices.ToArray()));
                    }
                    if (shows.Count > 0) items.Add(MenuItem.Submenu("Columns show", shows.ToArray()));
                    // without columns: what each row or option shows (its DisplayMemberBinding)
                    if (columns.Count == 0)
                    {
                        string display = session.DisplayMemberOf(n);
                        var texts = ofAll.Where(x => x.Length < 4 || x[3].Length == 0).Select(x => new MenuItem(x[0] + " (" + x[1] + ")", () => Run(() => session.SetDisplayMember(n, x[0]))) { IsChecked = display == x[0] }).ToList();
                        if (display != null) { texts.Add(MenuItem.Separator()); texts.Add(new MenuItem("Its text (ToString)", () => Run(() => session.SetDisplayMember(n, null)))); }
                        if (texts.Count > 0) items.Add(MenuItem.Submenu("Items show" + (display != null ? " → " + display : ""), texts.ToArray()));
                    }
                    if (n.TypeName.EndsWith("TreeView", StringComparison.Ordinal))
                    {
                        string children = n.Get("ChildrenPath") != null ? CSharpText.Unquote(n.Get("ChildrenPath")) : null;
                        var kids = parts.Where(x => x.Length > 3 && x[3].Length > 0).Select(x => new MenuItem(x[0], () => Run(() => session.SetValue(n, "ChildrenPath", x[0]))) { IsChecked = children == x[0] }).ToList();
                        if (kids.Count > 0) items.Add(MenuItem.Submenu("Children" + (children != null ? " → " + children : ""), kids.ToArray()));
                    }
                }
            }
            // axes: their title and labels typed on the page, log scales, the legend
            string typeName = n.Info != null ? n.Info.TypeName : null;
            if (typeName == "Axes2D" || typeName == "Axes3D" || typeName == "AxesPolar")
            {
                Func<string, string, MenuItem> text = (header, method) => new MenuItem(header + "…", () =>
                    canvas.BeginTextEdit(n, n.Field + "." + method, session.PlotText(n, method) ?? "", t => session.SetPlotCall(n, method, t.Length == 0 ? null : t)));
                items.Add(text("Title", "Title"));
                if (typeName == "Axes2D")
                {
                    items.Add(text("X label", "XLabel"));
                    items.Add(text("Y label", "YLabel"));
                    foreach (string axis in new[] { "X", "Y" })
                    {
                        string property = axis + "Scale";
                        bool log = (n.Get(property) ?? "").EndsWith("Log10", StringComparison.Ordinal);
                        items.Add(new MenuItem("Log scale " + axis, () => Run(() => session.SetValue(n, property, log ? AxisScaleType.Linear : AxisScaleType.Log10))) { IsChecked = log });
                    }
                }
                if (typeName == "Axes2D" || typeName == "AxesPolar")
                {
                    bool legend = session.HasPlotCall(n, "ShowLegend");
                    items.Add(new MenuItem("Legend", () => Run(() => session.SetPlotCall(n, "ShowLegend", legend ? null : "", true))) { IsChecked = legend });
                }
                items.Add(MenuItem.Separator());
            }
            // where it sits in its room: left, center, right or stretched; top, center, bottom or stretched
            bool aligned = !isView && n != session.Doc.Root && n.Info != null && n.Info.Kind == "Element";
            if (aligned)
            {
                Func<string, string[], MenuItem> align = (property, names) =>
                {
                    string now = n.Get(property);
                    string shown = now != null ? now.Substring(now.LastIndexOf('.') + 1) : "Stretch";
                    return MenuItem.Submenu(property == "HorizontalAlignment" ? "Horizontal alignment" : "Vertical alignment", names.Select(name => new MenuItem(name, () => Run(() =>
                    {
                        Type t = property == "HorizontalAlignment" ? typeof(HorizontalAlignment) : typeof(VerticalAlignment);
                        session.SetValue(n, property, Enum.Parse(t, name));
                    })) { IsChecked = name == shown }).ToArray());
                };
                items.Add(align("HorizontalAlignment", new[] { "Stretch", "Left", "Center", "Right" }));
                items.Add(align("VerticalAlignment", new[] { "Stretch", "Top", "Center", "Bottom" }));
            }
            // another kind of panel, a panel around it, or none
            bool element = !isView && (n == session.Doc.Root || n.Info == null || n.Info.Kind == null || n.Info.Kind == "Element");
            if (element)
            {
                Type[] panels = { typeof(Grid), typeof(StackPanel), typeof(WrapPanel), typeof(DockPanel), typeof(Canvas), typeof(Border), typeof(ScrollViewer), typeof(GroupBox) };
                string slot = n.Slot;
                bool isPanel = slot == "Children" || slot == "Child" || slot == "Content" || slot == "Stack";
                if (isPanel)
                {
                    var change = panels.Where(t => t.Name != n.TypeName.Substring(n.TypeName.LastIndexOf('.') + 1))
                        .Where(t => DesignTypes.IsCollection(DesignTypes.SlotOf(t)) || n.Children.Count <= 1)
                        .Select(t => new MenuItem(t.Name, () => Run(() => session.ChangeType(n, t)))).ToArray();
                    if (change.Length > 0) items.Add(MenuItem.Submenu("Change to", change));
                }
                List<DesignNode> wrapped = session.Selection.Contains(n) ? session.Selection.ToList() : new List<DesignNode> { n };
                var wrap = panels.Where(t => DesignTypes.IsCollection(DesignTypes.SlotOf(t)) || wrapped.Count == 1)
                    .Select(t => new MenuItem(t.Name, () => Run(() => session.Wrap(wrapped, t)))).ToArray();
                items.Add(MenuItem.Submenu("Put in", wrap));
                if (isPanel && n.Children.Count > 0 && (n != session.Doc.Root || n.Children.Count == 1))
                    items.Add(new MenuItem("Remove, keep its controls", () => Run(() => session.Unwrap(n))));
            }
            if (session.CaptionOf(n) != null) items.Add(new MenuItem("Edit the text", () => canvas.BeginTextEdit(n)) { InputGesture = "F2" });
            if (items.Count > before) items.Add(MenuItem.Separator());
            if (n.Parent != null && !isView) items.Add(new MenuItem("Select " + (n.Parent == session.Doc.View ? "the view" : n.Parent.Field), () => session.Selected = n.Parent) { InputGesture = "Esc" });
            if (!isView && (n.Get("Width") != null || n.Get("Height") != null))
                items.Add(new MenuItem("Size to content", () => Run(() => session.Resize(n, float.NaN, float.NaN))));
            if (withClipboard && !isView && n != session.Doc.Root)
            {
                List<DesignNode> saved = session.Selection.Contains(n) ? session.Selection.ToList() : new List<DesignNode> { n };
                items.Add(new MenuItem("Save in the toolbox…", () => AskName("Save in the toolbox", "The name it has in the group Mine", n.Field, name => SaveInToolbox(saved, name))));
            }
            if (withClipboard && !isView && n != session.Doc.Root && n.Parent != null && session.FilePath != null)
            {
                List<DesignNode> parts = session.Selection.Contains(n) ? session.Selection.ToList() : new List<DesignNode> { n };
                items.Add(new MenuItem("Make a view of " + (parts.Count == 1 ? n.Field : parts.Count + " controls") + "…", () => AskName("Make a view", "The name of its class", NextViewName(), name => MakeView(parts, name))));
            }
            if (!isView)
            {
                List<DesignNode> lockedOnes = session.Selection.Contains(n) ? session.Selection.ToList() : new List<DesignNode> { n };
                bool isLocked = session.IsLocked(n);
                items.Add(new MenuItem(isLocked ? "Unlock" : "Lock", () => Run(() => session.SetLocked(lockedOnes, !isLocked))) { IsChecked = isLocked });
            }
            if (!isView && n != session.Doc.Root)
                items.Add(new MenuItem("Delete", () => Run(() => session.Delete(session.Selection.Contains(n) ? session.Selection : new[] { n }))) { InputGesture = "Del" });
            while (items.Count > 0 && items[items.Count - 1].IsSeparator) items.RemoveAt(items.Count - 1);
            return items;
        }

        private const string PageSizeNote = "Set here, the view always takes this size where it is used; the size of the page in the designer is in Size on the tab Page.";

        /// <summary>Asks for a view and opens it.</summary>
        public void OpenFile()
        {
            string path = window.AskOpenFile();
            if (path != null) window.OpenView(path);
        }

        /// <summary>What the last import from Windows Forms could not take as it was (empty: all of it).</summary>
        public List<string> LastImportReport { get; private set; } = new List<string>();

        /// <summary>
        /// Makes a view of a form or user control of Windows Forms: <paramref name="source"/> its .Designer.cs (null: asked),
        /// <paramref name="target"/> where the view goes (null: asked). Its controls become AtlasPlot's, its handlers get
        /// methods in the new code-behind, and what has no equivalent is shown in a list. False if nothing was made.
        /// </summary>
        public bool ImportWinForms(string source, string target)
        {
            source = source ?? window.AskFile("A designer file of Windows Forms", "Designer files (*.Designer.cs)|*.Designer.cs|C# files (*.cs)|*.cs");
            if (source == null) return false;
            target = target ?? window.AskNewFile();
            if (target == null) return false;
            WinFormsImportResult made;
            string file = Path.GetFullPath(CodeBehind.DesignerPathOf(target));
            try
            {
                if (File.Exists(file)) { Say(Path.GetFileName(file) + " is already there: choose another name"); return false; }
                file = session.CreateView(target);
                DesignDocument empty = DesignerFile.Read(File.ReadAllText(file));
                made = WinFormsImport.Convert(TextFile.Read(CodeBehind.DesignerPathOf(source)), empty.Namespace, empty.ClassName);
                File.WriteAllText(file, DesignerFile.Write(made.Document), new System.Text.UTF8Encoding(true));
            }
            catch (Exception e) { Say("Not imported: " + LiveTree.Message(e)); return false; }
            LastImportReport = made.Report;
            if (!window.OpenView(file)) return true;
            if (session.FilePath == Path.GetFullPath(file))
            {
                foreach (string[] ev in made.Events)
                {
                    DesignNode n = ev[0] == "this" ? session.Doc.View : session.Doc.Find(ev[0]);
                    if (n == null) continue;
                    try { session.SetHandler(n, ev[1], ev[2]); }
                    catch (Exception e) { made.Report.Add(ev[0] + "." + ev[1] + " → " + ev[2] + ": not added (" + LiveTree.Message(e) + ")"); }
                }
                if (session.IsDirty) session.Save();
            }
            string summary = "Imported " + Path.GetFileName(CodeBehind.DesignerPathOf(source)) + ": " + made.Events.Count + " handlers" + (made.Title != null ? ", title \"" + made.Title + "\" (set it on the window)" : "")
                + (made.Report.Count == 0 ? "; all of it taken" : "; " + made.Report.Count + " things to look at");
            Say(summary);
            if (made.Report.Count > 0 && Figure != null)
                Dialog.Show(Figure, "Imported from Windows Forms", "What was not taken as it was:\n\n• " + string.Join("\n• ", made.Report.Take(40)) + (made.Report.Count > 40 ? "\n..." : ""), "OK");
            return true;
        }

        /// <summary>The template the next new view starts from (one of <see cref="ViewTemplates.Names"/>).</summary>
        public string NewViewTemplate { get; set; } = ViewTemplates.Names[0];

        /// <summary>Asks where to make a new view from <paramref name="template"/>, makes its files and has the window open it.</summary>
        public void NewFile(string template)
        {
            NewViewTemplate = template ?? ViewTemplates.Names[0];
            NewFile();
        }

        /// <summary>Asks where to make a new view (from <see cref="NewViewTemplate"/>), makes its files and has the window open it.</summary>
        public void NewFile()
        {
            // with a project open, the view goes into it: its name and template asked here, not by a dialog of Windows
            if (CurrentProject != null && Figure != null) { AskNewView(); return; }
            string path = window.AskNewFile();
            if (path == null) return;
            string file = CodeBehind.DesignerPathOf(path);
            if (!File.Exists(file))
            {
                try { file = session.CreateView(path, NewViewTemplate); }
                catch (Exception e) { Say("Not made: " + LiveTree.Message(e)); return; }
                Say("New view " + Path.GetFileNameWithoutExtension(CodeBehind.DesignerPathOf(path)).Replace(".Designer", ""));
            }
            window.OpenView(file);
        }

        /// <summary>
        /// Saves the view, the text being typed included (<see cref="CommitEdits"/>), or has the window save it
        /// (<see cref="IDesignerWindow.RunDocumentCommand"/>: then true); false if there is no view or it failed.
        /// </summary>
        public bool Save()
        {
            if (session.Doc == null) return false;
            CommitEdits();
            if (window.RunDocumentCommand(DocumentCommand.Save, 1)) return true;
            return SaveHere();
        }

        // the view saved by the designer itself
        private bool SaveHere()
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
            // every view open with changes, one after the other
            for (int i = 0; i < documents.Count; i++)
            {
                bool dirty = i == shownDocument ? session.IsDirty : documents[i].State != null && documents[i].State.Dirty;
                if (!dirty) continue;
                ShowView(i);
                if (!AskToSaveShown()) return false;
            }
            return AskToSaveShown();
        }

        // the view shown: its changes saved, or not, or the question cancelled (false)
        private bool AskToSaveShown()
        {
            CommitEdits();
            if (session.Doc == null || !session.IsDirty) return true;
            bool? answer = window.AskSaveChanges(Path.GetFileName(session.FilePath));
            if (answer == null) return false;
            return answer == false || SaveHere();
        }

        /// <summary>
        /// Called a few times a second by the window: a newer build of the project is loaded, and a file changed by another
        /// program (Visual Studio) is read again when the designer has no changes of its own (with
        /// <see cref="ReloadsChangedFile"/> false, <see cref="FileChanged"/> is raised instead).
        /// </summary>
        public void Poll()
        {
            if (session.Doc == null) return;
            try
            {
                Update(canvas.TakeWantedScale());
                ProjectInfo project = CurrentProject;
                if (project != null && project.Stamp != projectStamp) { project.Reload(); FillProject(); }
                if (!ReloadsChangedFile)
                {
                    // the window reads it again, or not: told once for each change
                    string now = session.ChangedOnDisk() ? DiskText() : null;
                    if (now != null && now != notedDiskText) { notedDiskText = now; if (FileChanged != null) FileChanged(this, EventArgs.Empty); }
                    else if (now == null) notedDiskText = null;
                }
                else if (session.ChangedOnDisk())
                {
                    if (!session.IsDirty) { session.Reload(); Say("Read again: " + Path.GetFileName(session.FilePath) + " was changed by another program"); }
                    else Say(Path.GetFileName(session.FilePath) + " was changed by another program; saving here will replace that change");
                }
            }
            catch (Exception e) { Say(LiveTree.Message(e)); }
        }

        /// <summary>
        /// True (the default) when <see cref="Poll"/> reads the designer file again after another program changed it and
        /// the view has no changes of its own; false to leave that to the window, told by <see cref="FileChanged"/>.
        /// </summary>
        public bool ReloadsChangedFile { get; set; } = true;

        /// <summary>
        /// The designer file of the view shown (<see cref="DesignSession.FilePath"/>) was changed by another program: raised
        /// by <see cref="Poll"/> once for each change, when <see cref="ReloadsChangedFile"/> is false.
        /// </summary>
        public event EventHandler FileChanged;

        private string notedDiskText;   // the text on disk FileChanged was raised for

        private string DiskText()
        {
            try { return TextFile.Read(session.FilePath); }
            catch (IOException) { return null; }   // being written: seen at the next poll
            catch (UnauthorizedAccessException) { return null; }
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
            Update(scale);
            return true;
        }

        // the page brought up to date: a new build of the project, or a view drawn in this one changed, makes everything
        // again (the toolbox, the outline, the inspector, the code), at the new scale when the zoom changed too; the zoom
        // alone (scale > 0) draws only the page again
        private void Update(float scale)
        {
            bool zoomed = scale > 0;
            if (zoomed) session.Scale = scale;
            bool all = false;
            if (session.LoadProjectBuild())
            {
                all = true;
                FillToolbox();
                FillProject();
                Say("The build of the project was loaded again");
            }
            if (session.ViewFilesChanged())
            {
                all = true;
                session.Rebuild();
                Say("Drawn again: a view in this one was changed");
            }
            if (zoomed && !all) session.Redraw(scale);
        }

        #endregion

        #region Commands

        /// <summary>Undoes the last change (or the window does it: <see cref="IDesignerWindow.RunDocumentCommand"/>).</summary>
        public void Undo() { if (!window.RunDocumentCommand(DocumentCommand.Undo, 1)) Run(session.Undo); }

        /// <summary>Undoes the last <paramref name="count"/> changes (or the window does it).</summary>
        public void Undo(int count) { if (count > 0 && !window.RunDocumentCommand(DocumentCommand.Undo, count)) Run(() => session.UndoTimes(count)); }

        /// <summary>Does again the change undone (or the window does it: <see cref="IDesignerWindow.RunDocumentCommand"/>).</summary>
        public void Redo() { if (!window.RunDocumentCommand(DocumentCommand.Redo, 1)) Run(session.Redo); }

        /// <summary>Does again the last <paramref name="count"/> changes undone (or the window does it).</summary>
        public void Redo(int count) { if (count > 0 && !window.RunDocumentCommand(DocumentCommand.Redo, count)) Run(() => session.RedoTimes(count)); }

        /// <summary>Deletes the selected controls.</summary>
        public void DeleteSelected() { Run(() => session.Delete(session.Selection)); }

        /// <summary>What the status bar says when another program holds the clipboard of the system.</summary>
        public const string ClipboardBusy = "The clipboard is in use by another program";

        // a text (a path, a value of the inspector) to the clipboard of the system; when it cannot, the status bar says so
        internal bool ToClipboard(string text)
        {
            if (window == null || text == null) return false;
            if (text.Length == 0) { Say("Nothing to copy: the value is empty"); return false; }
            if (window.SetClipboardText(text)) return true;
            Say(ClipboardBusy + ": nothing copied");
            return false;
        }

        // the controls selected to the clipboard of the system (as code); when it cannot, the designer's copy stays the one
        // before and the status bar says so. Null: nothing selected to copy, or not copied
        private string CopyToClipboard(string verb)
        {
            string before = session.Clipboard;
            string text = session.Copy(session.Selection);
            if (text == null) { session.Status = null; Say("Select controls to " + verb + " (not the view nor its root)"); return null; }
            if (window != null && window.SetClipboardText(text)) return text;
            session.Clipboard = before;   // the copy before is still the one Ctrl+V pastes, here and on the clipboard
            session.Status = ClipboardBusy + ": nothing " + (verb == "cut" ? "cut" : "copied");
            return null;
        }

        /// <summary>Copies the selected controls, to the clipboard of the system (as code), so another view or designer can paste them.</summary>
        public void CopySelected() { Run(() => CopyToClipboard("copy")); }

        /// <summary>Copies the selected controls and deletes them; nothing is deleted when they could not be copied.</summary>
        public void CutSelected()
        {
            Run(() =>
            {
                if (CopyToClipboard("cut") != null) session.Delete(session.Selection);
            });
        }

        /// <summary>
        /// Pastes the controls copied: into the panel selected, or after the control selected in its panel.
        /// </summary>
        public void PasteHere()
        {
            string text = window.ClipboardText;
            if (!DesignSession.IsCopied(text)) text = session.Clipboard;
            if (!DesignSession.IsCopied(text)) { Say("Nothing copied from the designer to paste"); return; }
            DesignNode at = session.Selected ?? session.Doc.Root;
            if (at == session.Doc.View) at = session.Doc.Root;
            DesignNode target = at;
            int index = -1;
            if (at.Slot == null && at.Parent != null) { target = at.Parent; index = at.Parent.Children.IndexOf(at) + 1; }
            Run(() => session.Paste(text, target, index));
        }

        /// <summary>Copies the selected controls after themselves, in their panel.</summary>
        public void DuplicateSelected() { Run(() => session.Duplicate(session.Selection)); }

        /// <summary>True when a field of the designer (a text box) has the keyboard: its keys are its own.</summary>
        public bool IsTyping
        {
            get
            {
                Figure f = Figure;
                var focused = f != null ? f.Input.KeyboardFocus as FigureElement : null;
                return focused is TextBox || focused is NumericUpDown || focused is AutoCompleteBox || focused is TextArea;
            }
        }

        /// <summary>
        /// Does what a shortcut of the designer asks. Whatever has the keyboard: Ctrl+Shift+P and F1 (the palette of
        /// commands), Ctrl+S (save, the text being typed included), Ctrl+O, Ctrl+N, F5 (try the view in a window), Shift+F5
        /// (close those windows), F2 and Shift+F2 (type the text or the name of the control selected), Ctrl+F (find a
        /// control), and for the tabs of the views Ctrl+W and Ctrl+F4 (close), Ctrl+Tab (the view shown before),
        /// Ctrl+Shift+Tab, Ctrl+PageDown and Ctrl+PageUp (the tab before or after), none of these six with <see cref="SingleDocument"/>. While no field has the keyboard
        /// (<see cref="IsTyping"/>): Ctrl+Z, Ctrl+Y, Delete, Ctrl+C, Ctrl+X, Ctrl+V, Ctrl+D, Tab, Shift+Tab, Enter, the
        /// arrows in a canvas, Alt+Up, Alt+Down and Esc. Undo, Redo and Save go through
        /// <see cref="IDesignerWindow.RunDocumentCommand"/>. True when the key was a shortcut and was taken: the window
        /// does nothing more with it. Any window (Windows Forms, another toolkit) only turns its keys into
        /// <see cref="Key"/> and <see cref="KeyModifiers"/> and calls this.
        /// </summary>
        public bool HandleShortcut(Key key, KeyModifiers modifiers)
        {
            bool taken = Shortcut(key, modifiers);
            if (taken) ribbon.KeyTakenWithAlt();   // Alt held with it (Alt+Up): no key tips when the Alt is let go
            return taken;
        }

        private bool Shortcut(Key key, KeyModifiers modifiers)
        {
            if (key == null) return false;
            bool ctrl = modifiers == KeyModifiers.Control, alt = modifiers == KeyModifiers.Alt, none = modifiers == KeyModifiers.None;
            // Escape cancels the dialog on top of the page even when one of its fields has the keyboard (as Windows' dialogs
            // do); a list opened over it closes first
            if (none && key.Equals(Key.Escape) && Figure != null)
            {
                IReadOnlyList<FigureElement> all = Figure.Elements;
                int at = -1;
                for (int i = all.Count - 1; i >= 0 && at < 0; i--) if (all[i] is Dialog && ((Dialog)all[i]).IsOpen) at = i;
                bool listOver = false;   // a menu or a list open over the dialog (its tips do not count)
                for (int i = at + 1; at >= 0 && i < all.Count; i++)
                {
                    var popup = all[i] as IPopup;   // a list kept in the figure while closed shows nothing
                    if (popup != null && popup.IsPopup && !(all[i] is Tooltips) && !popup.PopupBounds.IsEmpty) listOver = true;
                }
                if (at >= 0 && !listOver) { ((Dialog)all[at]).Close(null); return true; }
            }
            Func<char, bool> letter = c => key.Equals(Key.Character(c));
            // files and the build: whatever has the keyboard
            // the palette of commands: Ctrl+Shift+P or F1 opens it; while it is open, Up, Down, Enter and Escape are its
            if (palette != null && palette.IsOpen)
            {
                if (key.Name == "Up") { palette.Move(-1); return true; }
                if (key.Name == "Down") { palette.Move(1); return true; }
                if (key.Name == "PageUp" || key.Name == "Prior") { palette.Move(-10); return true; }
                if (key.Name == "PageDown" || key.Name == "Next") { palette.Move(10); return true; }
                if (key.Name == "Enter" || key.Name == "Return") { palette.RunSelected(); return true; }
                if (key.Equals(Key.Escape)) { palette.Close(); return true; }
                return false;
            }
            if ((modifiers == (KeyModifiers.Control | KeyModifiers.Shift) && letter('P')) || (none && key.Name == "F1")) { OpenPalette(); return true; }
            if (ctrl && letter('S')) { Save(); return true; }
            if (ctrl && letter('O')) { OpenFile(); return true; }
            if (ctrl && letter('N')) { NewFile(); return true; }
            // F5: the view in a window, to be tried; Shift+F5 closes those windows
            if (none && key.Name == "F5") { TryView(); return true; }
            if (modifiers == KeyModifiers.Shift && key.Name == "F5") { session.Host.CloseRunWindows(); Say("The windows of the views tried are closed"); return true; }
            // the tabs of the views, as an editor of code has them: Ctrl+F4 or Ctrl+W closes the one shown, Ctrl+Tab and
            // Ctrl+PageDown show the next, Ctrl+Shift+Tab and Ctrl+PageUp the one before
            // with one view alone (SingleDocument) these keys are not the designer's: the window may use them
            if (ctrl && (key.Name == "F4" || letter('W')) && shownDocument >= 0 && !singleDocument) { CloseView(shownDocument); return true; }
            bool ctrlShift = modifiers == (KeyModifiers.Control | KeyModifiers.Shift);
            bool pageDown = key.Name == "PageDown" || key.Name == "Next", pageUp = key.Name == "PageUp" || key.Name == "Prior";   // WinForms names them Next and Prior
            // Ctrl+Tab: the view shown before this one, as an editor of code does (again: back here)
            if (!singleDocument && documents.Count > 1 && shownDocument >= 0 && ctrl && key.Name == "Tab")
            {
                string current = documents[shownDocument].Path;
                string before = recentViews.FirstOrDefault(r => r != current && documents.Any(d => d.Path == r));
                int to = before != null ? documents.FindIndex(d => d.Path == before) : (shownDocument + 1) % documents.Count;
                ShowView(to);
                return true;
            }
            if (!singleDocument && documents.Count > 1 && shownDocument >= 0 && ((ctrl && (pageDown || pageUp)) || (ctrlShift && key.Name == "Tab")))
            {
                int step = (ctrl && pageUp) || ctrlShift ? -1 : 1;
                ShowView((shownDocument + step + documents.Count) % documents.Count);
                return true;
            }
            // F2: the text of the control selected typed on the page (a control with no text, or Shift+F2: its name)
            // F2 has no use in a text field, so it works wherever the keyboard is: after typing in a search box or a cell of
            // the inspector, the control selected is still the one F2 edits (not while its text, or a dialog, has the keys)
            bool f2Free = canvas.TextEditNode == null && (Figure == null || !Figure.Elements.OfType<Dialog>().Any());
            if (none && key.Name == "F2" && session.Selected != null && session.Selected != session.Doc.View && f2Free && canvas.BeginTextEdit(session.Selected)) return true;
            if (key.Equals(Key.Escape) && canvas.TextEditNode != null) { canvas.FinishTextEdit(false); return true; }
            if (key.Equals(Key.Escape) && canvas.ShowsTabOrder) { SetTabOrder(false); return true; }
            if (key.Equals(Key.Escape) && canvas.ArmedTool != null) { canvas.ArmedTool = null; Say("No control to place"); return true; }
            if ((none || modifiers == KeyModifiers.Shift) && key.Name == "F2" && session.Selected != null && session.Selected != session.Doc.View && f2Free)
            {
                if (!IsRightPanelVisible) SetRightPanel(true);
                ShowPage(false);
                nameBox.Focus();
                nameBox.SelectAll();
                return true;
            }
            // Ctrl+F: the box that finds a control in the outline
            if (ctrl && letter('F')) { if (!IsRightPanelVisible) SetRightPanel(true); outlineFilter.Focus(); outlineFilter.SelectAll(); return true; }
            // the controls of the view: not while a field is typed in, whose keys are its own
            if (IsTyping) return false;
            // Tab and Shift+Tab: the next control of the panel (or the one before); Enter: the first inside the one selected
            bool onPage = Figure == null || Figure.Input.KeyboardFocus == null || Figure.Input.KeyboardFocus == outline;
            if (onPage && session.Selected != null && session.Selected != session.Doc.View && key.Name == "Tab" && (none || modifiers == KeyModifiers.Shift))
            {
                DesignNode n = session.Selected, parent = n.Parent;
                if (parent == null || parent.Children.Count < 2) return true;
                int i = parent.Children.IndexOf(n), step = modifiers == KeyModifiers.Shift ? -1 : 1;
                session.Selected = parent.Children[(i + step + parent.Children.Count) % parent.Children.Count];
                return true;
            }
            if (onPage && none && key.Equals(Key.Enter) && session.Selected != null && session.Selected.Children.Count > 0)
            {
                session.Selected = session.Selected.Children[0];
                return true;
            }
            if (ctrl && letter('Z')) { Undo(); return true; }
            if (ctrl && letter('Y')) { Redo(); return true; }
            if (none && key.Equals(Key.Delete)) { DeleteSelected(); return true; }
            if (ctrl && letter('C')) { CopySelected(); return true; }
            if (ctrl && letter('X')) { CutSelected(); return true; }
            if (ctrl && letter('V')) { PasteHere(); return true; }
            if (ctrl && letter('D')) { DuplicateSelected(); return true; }
            // in a canvas the arrows move the control one pixel (with Shift ten)
            bool shift = modifiers == KeyModifiers.Shift;
            if ((none || shift) && session.Selected != null && !session.IsLocked(session.Selected) && DesignSession.CanvasName(session.Selected.Parent) != null
                && (key.Equals(Key.Left) || key.Equals(Key.Right) || key.Equals(Key.Up) || key.Equals(Key.Down)))
            {
                float step = shift ? 10 : 1;
                float dx = key.Equals(Key.Left) ? -step : key.Equals(Key.Right) ? step : 0, dy = key.Equals(Key.Up) ? -step : key.Equals(Key.Down) ? step : 0;
                DesignNode moved = session.Selected;
                Run(() =>
                {
                    CanvasEdges c = canvas.EdgesFor(moved, canvas.ToViewRect(canvas.RectOf(moved)), dx, dy, false, false);
                    session.PlaceInCanvas(moved, c.Left, c.Top, c.Right, c.Bottom);
                });
                return true;
            }
            if (alt && key.Equals(Key.Up)) { Run(() => session.Shift(session.Selected, -1)); return true; }
            if (alt && key.Equals(Key.Down)) { Run(() => session.Shift(session.Selected, 1)); return true; }
            if (none && key.Equals(Key.Escape) && session.Selected != null && session.Selected.Parent != null)
            {
                session.Selected = session.Selected.Parent;
                return true;
            }
            return false;
        }

        private void Run(Action action)
        {
            try { action(); }
            catch (Exception e)
            {
                Say(LiveTree.Message(e));
                if (ActionFailed != null) ActionFailed(this, new System.Threading.ThreadExceptionEventArgs(e));
            }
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
            while (target != null && !DesignTypes.Accepts(target, type.Kind, target.Children.Count)) target = target.Parent;
            if (target == null) { Say("Select a panel that can hold one more control"); return; }
            Run(() => { if (type.Snippet != null) session.Paste(type.Snippet, target); else session.Insert(type, target); });
        }

        private void RenameSelected()
        {
            DesignNode n = session.Selected;
            if (updating || n == null || nameBox.Text == n.Field) return;
            try { session.Rename(n, nameBox.Text); Say(session.Status); }
            catch (Exception e) { Say(LiveTree.Message(e)); nameBox.Text = n.Field; }
        }

        // the events offered in the tasks: those handled, then the usual ones the control has, at most eight
        private static readonly string[] UsualEvents =
        {
            "Click", "ValueChanged", "TextChanged", "SelectionChanged", "IsCheckedChanged", "ItemActivated", "ItemChecked",
            "Sorting", "ColumnLayoutChanged", "CellEditEnded", "ColorChanged", "ButtonClicked", "SelectedTabChanged", "ExpandedChanged",
            "GotFocus", "LostFocus", "KeyDown", "PointerPressed",
        };

        private IEnumerable<string> EventsOf(DesignNode n)
        {
            string[] has = session.Last.Events.Select(e => e.Name).ToArray();
            return n.Events.Select(e => e.Name).Where(has.Contains).Concat(UsualEvents.Where(has.Contains)).Distinct().Take(8);
        }

        /// <summary>The handler of an event of a node: written in the code-behind if it has none, then shown there.</summary>
        public void GoToEvent(DesignNode n, string eventName)
        {
            if (n == null) return;
            ShowPage(true);
            if (n.Events.Any(x => x.Name == eventName)) { session.GoToHandler(n, eventName); Say(session.Status); return; }
            Run(() => session.SetHandler(n, eventName, DesignSession.HandlerName(n, eventName)));
        }

        private void GoToMainEvent(DesignNode n)
        {
            if (n == null) return;
            string[] main = { "Click", "ValueChanged", "TextChanged", "SelectionChanged", "IsCheckedChanged", "ColorChanged", "ItemActivated" };
            EventDescription[] events = session.Selected == n ? session.Last.Events : session.Host.Describe(n.Field, session.FilePath).Events;
            EventDescription e = main.Select(m => events.FirstOrDefault(x => x.Name == m)).FirstOrDefault(x => x != null);
            ShowPage(true);
            if (e == null) { canvas.BeginTextEdit(n); return; }   // no event (a text, a tab, a group): its text typed in place
            DesignEvent had = n.Events.FirstOrDefault(x => x.Name == e.Name);
            if (had != null) { session.GoToHandler(n, e.Name); Say(session.Status); return; }
            Run(() => session.SetHandler(n, e.Name, DesignSession.HandlerName(n, e.Name)));
        }

        private void OnOutlineDrop(object sender, ItemsDroppedEventArgs e)
        {
            DesignNode parent = e.Location.Parent != null ? e.Location.Parent.Tag as DesignNode : null;
            if (parent == null) { session.Rebuild(); return; }   // nothing goes beside the root
            int index = e.Location.Index;
            List<DesignNode> moved = e.Items.Select(i => i.Tag as DesignNode).Where(x => x != null).ToList();
            if (moved.Count > 1 && moved.Count == e.Items.Count()) { Run(() => session.Move(moved, parent, index)); if (session.Status != null) session.Rebuild(); return; }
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

        private static bool IsImage(DesignNode n)
        {
            if (n == null) return false;
            if (n.Type != null) return typeof(AtlasPlot.Controls.Image).IsAssignableFrom(n.Type);
            return n.Info != null && n.Info.TypeName == "Image";
        }

        // the property that takes a picture dropped on a control or double clicked in the project: an Image's Source, else Icon
        private static string IconPropertyOf(DesignNode n)
        {
            Type t = n == null ? null : n.Type;
            if (t == null) return IsImage(n) ? "Source" : "Icon";
            foreach (string name in new[] { "Source", "Icon" })
            {
                System.Reflection.PropertyInfo p = t.GetProperty(name);
                if (p != null && p.CanWrite && typeof(AtlasPlot.Icons.IconSource).IsAssignableFrom(p.PropertyType)) return name;
            }
            return "Icon";
        }

        internal void SetIconFromFile(DesignNode node, string file, string property = null)
        {
            property = property ?? IconPropertyOf(node);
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
            problemsPage.IsVisible = which == 2;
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

        internal void OpenProjectItem(ProjectNode node)
        {
            if (node == null) return;
            switch (node.Kind)
            {
                case ProjectNodeKind.View:
                case ProjectNodeKind.Designer:
                    window.OpenView(node.FullPath);
                    return;
                case ProjectNodeKind.CSharp:
                    Say(node.Name + " is not a view (it has no .Designer.cs): open it in Visual Studio");
                    return;
                case ProjectNodeKind.Image:
                    DesignNode n = session.Selected;
                    string iconProperty = IconPropertyOf(n);
                    if (n != null && session.Host.Describe(n.Field, session.FilePath).Properties.Any(p => p.Name == iconProperty && p.Kind == PropertyKind.Icon)) Run(() => session.SetIcon(n, iconProperty, new ProjectImage { FullPath = node.FullPath, RelativePath = node.RelativePath }));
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
            string file;
            try { file = session.CreateView(path, NewViewTemplate); }
            catch (Exception e) { Say("Not made: " + LiveTree.Message(e)); return false; }
            // the project of the session, and the one opened with no view (the tree shows it): both read the new files
            session.CurrentProjectReload();
            if (CurrentProject != null) CurrentProject.Reload();
            FillProject();
            Say("New view " + name);
            window.OpenView(file);
            return true;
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
            // its name and what it starts from, in one dialog: Enter takes both
            var view = new NameView();
            TextBox box = view.NameBox;
            box.Text = NextName(folder, "View");
            box.PlaceholderText = "The name of its class";
            var templates = new ComboBox(ViewTemplates.Names) { SelectedIndex = Math.Max(0, Array.IndexOf(ViewTemplates.Names, NewViewTemplate)) };
            var hint = new TextBlock(ViewTemplates.Description(templates.SelectedItem) ?? "");
            templates.SelectionChanged += (s, e) => hint.Text = ViewTemplates.Description(templates.SelectedItem) ?? "";
            var content = new StackPanel { Spacing = 8 };
            content.Children.Add(view);
            content.Children.Add(templates);
            content.Children.Add(hint);
            var dialog = new Dialog("New view in " + (folder.RelativePath.Length > 0 ? folder.RelativePath : folder.Name), null, "OK", "Cancel") { PreferredWidth = 420, Content = content };
            dialog.Closed += (s, e) =>
            {
                if (dialog.Result != "OK") return;
                NewViewTemplate = templates.SelectedItem ?? ViewTemplates.Names[0];
                NewViewIn(folder, box.Text);
            };
            dialog.Show(Figure);
            box.Focus();
            box.SelectAll();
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
            var view = new NameView();
            TextBox box = view.NameBox;
            box.Text = initial;
            box.PlaceholderText = hint;
            var dialog = new Dialog(title, null, "OK", "Cancel") { PreferredWidth = 380, Content = view };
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
                else if (session.Behind != null) text = session.Behind.Exists ? TextFile.Read(session.Behind.Path) : "// " + Path.GetFileName(session.Behind.Path) + " does not exist yet: it is made with the first handler";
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

        /// <summary>Shows the properties (false) or the events (true) of the selected control, in the same table.</summary>
        public void ShowPage(bool events)
        {
            inspector.ShowsEvents = events;
        }

        // the header of the inspector and its description in the look of Visual Studio's: the name in bold with no border,
        // the type dimmer; the description flat
        private void LookInspector()
        {
            var clear = new Color(0, 0, 0, 0);
            ControlStyle name = Fluent.Dark ? ControlStyle.Dark() : ControlStyle.Light();
            name.FillColor = clear;
            name.HoverFillColor = Fluent.Dark ? new Color(255, 255, 255, 14) : new Color(0, 0, 0, 10);
            name.BorderColor = clear;
            name.HoverBorderColor = clear;
            name.FieldLineColor = clear;
            name.ShadowColor = clear;
            name.Bold = true;
            name.FontSize = 13;
            name.PaddingX = 4;
            nameBox.Style = name;
            typeText.Foreground = Fluent.Muted;
            ControlStyle help = Fluent.Dark ? ControlStyle.Dark() : ControlStyle.Light();
            help.FillColor = clear;
            help.BorderColor = clear;
            help.HoverBorderColor = clear;
            help.FieldLineColor = clear;
            help.ShadowColor = clear;
            help.FontSize = 12;
            help.PaddingX = 8;
            help.PaddingY = 2;
            help.TextColor = Fluent.Muted;
            helpText.Style = help;
            // the table touches the edges of its card, as Visual Studio's: no frame, no padding
            var flat = new PanelStyle { FillColor = clear, BorderColor = clear, BorderWidth = 0, CornerRadius = 0, Padding = 0, ShadowColor = clear };
            inspector.Style = flat;
        }

        #region Updates

        private string said = "";

        /// <summary>An action of the user failed (its message is in the status bar): the exception, for a log.</summary>
        public event EventHandler<System.Threading.ThreadExceptionEventArgs> ActionFailed;

        /// <summary>What the status bar says: what was done last, then what is under the mouse on the page.</summary>
        public string StatusText { get { return string.IsNullOrEmpty(canvas.PointerInfo) ? said : said + "   " + canvas.PointerInfo; } }

        private void Say(string text)
        {
            if (text == null) return;
            said = text;
            status.Items.Clear();
            status.Items.Add(text);
            if (!string.IsNullOrEmpty(canvas.PointerInfo)) status.Items.Add(canvas.PointerInfo);
            status.Invalidate();
            UpdateTitle();
        }

        private void UpdateTitle()
        {
            var tab = shownDocument >= 0 && shownDocument < documentTabs.Items.Count ? documentTabs.Items[shownDocument] as TabItem : null;
            if (tab != null && tab.IsModified != session.IsDirty) tab.IsModified = session.IsDirty;
            window.SetTitle(session.FilePath == null ? "AtlasPlot Designer" : Path.GetFileName(session.FilePath) + (session.IsDirty ? " *" : "") + " - AtlasPlot Designer");
        }

        private void ShowNothing()
        {
            inspector.Show(null);
            inspector.ShowEvents(null, null);
            attached.Children.Clear();
        }

        /// <summary>How many times the outline, the inspector and the code were made again for a change (for the tests).</summary>
        internal int ViewsFilled { get; private set; }

        private void OnChanged()
        {
            ViewsFilled++;
            FillProblems();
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
                IList<DesignNode> all = session.Selection;
                ViewItem item = Find(outline.Items, n);
                if (all.Count > 1) outline.SelectedItems = all.Select(x => Find(outline.Items, x)).Where(x => x != null).ToList();
                else if (item != null && outline.SelectedItem != item) outline.Select(item);
                // a new selection (a click, Tab, the search, a control inserted or pasted) is shown: its branch opened, the
                // outline scrolled to it. The same selection again (the outline made again, a rename) leaves it as it is
                if (item != null) ShowInOutline(n.Field, item);
                else if (n == null) outlineShown.Remove(session.FilePath ?? "");
                bool isView = n != null && n == session.Doc.View;
                nameBox.Text = isView ? session.Doc.ClassName : n != null ? n.Field : "";
                nameBox.IsEnabled = n != null && !isView;
                typeText.Text = isView ? "UserControl: the view itself (this)" : n != null ? n.TypeName + (n.Info == null || n.Info.TypeFound ? "" : " (not found)") : "";
                if (all.Count > 1) typeText.Text += "  (" + all.Count + " selected: the properties of " + n.Field + ")";
                // the view's own Width and Height are what it asks for where it is used, not the page of the designer
                if (isView && session.Last.Properties != null)
                    foreach (PropertyDescription p in session.Last.Properties)
                        if ((p.Name == "Width" || p.Name == "Height") && (p.Description ?? "").IndexOf(PageSizeNote, StringComparison.Ordinal) < 0)
                            p.Description = (string.IsNullOrEmpty(p.Description) ? "" : p.Description + " ") + PageSizeNote;
                inspector.Show(n != null ? session.Last.Properties : null, n != null ? session.Last.Items : null);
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

        /// <summary>How many times the toolbox was filled (for the tests).</summary>
        internal int ToolboxFilled { get; private set; }

        private void FillToolbox()
        {
            ToolboxFilled++;
            toolbox.Items.Clear();
            string filter = toolboxFilter.Text ?? "";
            // asked of the preview once per view and build (it knows the controls of the project)
            string key = (session.FilePath ?? "") + "|" + session.Host.Generation;
            if (toolboxEntries == null || toolboxKey != key)
            {
                toolboxEntries = session.Doc != null ? session.Host.Toolbox(DesignerFile.Write(session.Doc), session.FilePath) : session.Host.Toolbox(null, null);
                toolboxKey = key;
            }
            // the groups of controls the user saved: the group Mine
            ToolboxEntry[] entries = toolboxEntries.Concat(settings.Snippets().Select(x => new ToolboxEntry
            {
                Name = x[0], FullName = x[0], Group = "Mine", Kind = x[1], Snippet = x[2], Description = "A group of controls saved in the toolbox",
            })).ToArray();
            foreach (IGrouping<string, ToolboxEntry> group in entries.GroupBy(t => t.Group).OrderBy(g => GroupOrder(g.Key)))
            {
                var header = new TreeViewItem(group.Key) { IsExpanded = true };
                foreach (ToolboxEntry t in group.OrderBy(t => t.Name, StringComparer.OrdinalIgnoreCase))
                {
                    // its name, or the start of its group ("plot" finds Axes2D and Axes3D in Plots)
                    if (filter.Length > 0 && t.Name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0 && !(group.Key ?? "").StartsWith(filter, StringComparison.OrdinalIgnoreCase)) continue;
                    header.Items.Add(new TreeViewItem(t.Name) { Tag = t, Icon = icons.For(t) });
                }
                if (header.Items.Count > 0) toolbox.Items.Add(header);
            }
            toolbox.Invalidate();
        }

        private static int GroupOrder(string group)
        {
            return group == "Mine" ? -1 : group == "Layout" ? 0 : group == "Controls" ? 1 : group == "Plots" ? 2 : 3;
        }

        private void outlineFilter_TextChanged(object sender, EventArgs e) { FillOutline(); }

        // Enter in Find a control: the control named so selected (else the first whose name has the text), the page given
        // the keyboard
        private void SelectFound()
        {
            string wanted = (outlineFilter.Text ?? "").Trim();
            if (wanted.Length == 0 || session.Doc == null) return;
            DesignNode n = session.Doc.Nodes.FirstOrDefault(x => string.Equals(x.Field, wanted, StringComparison.OrdinalIgnoreCase))
                ?? session.Doc.Nodes.FirstOrDefault(x => x.Field != null && x.Field.IndexOf(wanted, StringComparison.OrdinalIgnoreCase) >= 0)
                ?? session.Doc.Nodes.FirstOrDefault(x => x.Field != null && x.TypeName != null && x.TypeName.IndexOf(wanted, StringComparison.OrdinalIgnoreCase) >= 0);   // as the filter: by type too
            if (n == null) { Say("No control named " + wanted); return; }
            session.Selected = n;
            canvas.Focus();
            Say("Selected " + n.Field);
        }

        // what the outline of each view open shows, by its designer file: the branches folded (by name) and how far it is
        // scrolled; kept when the outline is made again (an edit, undo, another view shown and back)
        private sealed class OutlineState
        {
            public readonly HashSet<string> Folded = new HashSet<string>(StringComparer.Ordinal);
            public float Scroll;
        }

        private readonly Dictionary<string, OutlineState> outlineStates = new Dictionary<string, OutlineState>(StringComparer.OrdinalIgnoreCase);
        private string outlineOf;   // the designer file whose tree the outline shows (null: none, or the filtered list)

        private OutlineState OutlineStateOf(string file)
        {
            OutlineState state;
            if (!outlineStates.TryGetValue(file ?? "", out state)) outlineStates[file ?? ""] = state = new OutlineState();
            return state;
        }

        // the branches folded and the scrolling of the outline shown, noted for its view
        private void KeepOutline()
        {
            if (outlineOf == null) return;
            OutlineState state = OutlineStateOf(outlineOf);
            state.Folded.Clear();
            Action<IEnumerable<ViewItem>> walk = null;
            walk = items =>
            {
                foreach (ViewItem i in items)
                {
                    var n = i.Tag as DesignNode;
                    var t = i as TreeViewItem;
                    if (n != null && t != null && i.Items.Count > 0 && !t.IsExpanded) state.Folded.Add(n.Field);
                    else if (n == null && t != null && t.Text == "Commands" && !t.IsExpanded) state.Folded.Add("(commands)");
                    walk(i.Items);
                }
            };
            walk(outline.Items);
            state.Scroll = outline.ScrollOffset;
        }

        // the control last shown in the outline of each view (by name): a selection that is another one is scrolled to
        private readonly Dictionary<string, string> outlineShown = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        private void ShowInOutline(string field, ViewItem item)
        {
            string key = session.FilePath ?? "", shown;
            if (outlineShown.TryGetValue(key, out shown) && shown == field) return;
            outlineShown[key] = field;
            outline.ScrollIntoView(item);
        }

        // a control renamed (or its rename undone): a branch folded stays folded under its new name, and it is still the
        // control shown in the outline
        private void RenameInOutline(string oldName, string newName)
        {
            string shown, key = session.FilePath ?? "";
            if (oldName != null && newName != null && outlineShown.TryGetValue(key, out shown) && shown == oldName) outlineShown[key] = newName;
            KeepOutline();
            outlineOf = null;   // noted: the outline made again next does not note the old names over it
            OutlineState state = OutlineStateOf(session.FilePath);
            if (oldName != null && newName != null && state.Folded.Remove(oldName)) state.Folded.Add(newName);
        }

        private void FillOutline()
        {
            KeepOutline();
            outlineOf = null;
            outline.Items.Clear();
            FillHistory();
            if (session.Doc == null) return;
            string find = (outlineFilter.Text ?? "").Trim();
            if (find.Length > 0)
            {
                // the controls whose name or type has the text, each with the panels above it
                foreach (DesignNode n in session.Doc.Nodes.Where(x => x.Field.IndexOf(find, StringComparison.OrdinalIgnoreCase) >= 0 || x.TypeName.IndexOf(find, StringComparison.OrdinalIgnoreCase) >= 0))
                {
                    var item = new TreeViewItem(n.Field, n.TypeName) { Tag = n };
                    if (n.Info != null) item.Icon = icons.For(n.Info.TypeFullName ?? n.TypeName, n.Info.TypeName ?? n.TypeName, n.Info.Slot != null ? "Layout" : "Controls", n.Info.IsProjectView);
                    var path = new List<string>();
                    for (DesignNode up = n.Parent; up != null; up = up.Parent) path.Insert(0, up.Field);
                    item.Text = n.Field + (path.Count > 0 ? "   in " + string.Join(" › ", path) : "");
                    outline.Items.Add(item);
                }
                if (outline.Items.Count == 0) outline.Items.Add(new TreeViewItem("No control has \"" + find + "\""));
                outline.Invalidate();
                return;
            }
            // the view at the top, holding its root; the branches folded and the scrolling as they were for this view
            OutlineState state = OutlineStateOf(session.FilePath);
            var view = new TreeViewItem(session.Doc.ClassName, "the view") { Tag = session.Doc.View, IsExpanded = !state.Folded.Contains(session.Doc.View.Field), Icon = Fluent.AtlasView };
            if (session.Doc.Root != null) view.Items.Add(OutlineItem(session.Doc.Root, state.Folded));
            DesignNode viewMenu = session.ContextMenuOf(session.Doc.View);
            if (viewMenu != null && session.OwnerOfMenu(viewMenu) == session.Doc.View) view.Items.Add(OutlineItem(viewMenu, state.Folded));   // the view's own
            outline.Items.Add(view);
            // the components at the end; a context menu inside its control instead; the commands in a list of their own
            foreach (DesignNode c in session.Doc.Components.Where(c => session.OwnerOfMenu(c) == null && !DesignSession.IsCommand(c))) outline.Items.Add(OutlineItem(c, state.Folded));
            List<DesignNode> commands = session.Commands();
            if (commands.Count > 0)
            {
                var list = new TreeViewItem("Commands", commands.Count + (commands.Count == 1 ? " command" : " commands")) { IsExpanded = !state.Folded.Contains("(commands)"), Icon = Fluent.Command };
                foreach (DesignNode c in commands) list.Items.Add(CommandItem(c));
                outline.Items.Add(list);
            }
            outlineOf = session.FilePath;
            outline.ScrollOffset = state.Scroll;
            // the selection as it was, its lines selected where they are: a branch folded over one stays folded, and the
            // outline does not scroll (only a selection that changes opens and scrolls to its line, in OnSelection)
            bool was = updating;
            updating = true;
            try { outline.SelectedItems = session.Selection.Select(n => Find(outline.Items, n)).Where(i => i != null).ToList(); }
            finally { updating = was; }
            outline.Invalidate();
        }

        // a command in the list: its name, then its text, shortcut, method and how many run it
        private ViewItem CommandItem(DesignNode c)
        {
            Func<string, string> text = name => { string code = c.Get(name); return code != null && code.StartsWith("\"", StringComparison.Ordinal) ? CSharpText.Unquote(code) : null; };
            var parts = new List<string>();
            if (text("Text") != null) parts.Add(text("Text"));
            if (text("Shortcut") != null) parts.Add(text("Shortcut"));
            DesignEvent run = c.Events.FirstOrDefault(e => e.Name == "Execute");
            parts.Add(run != null ? "→ " + run.Handler : "→ no method");
            int users = session.UsersOf(c).Count;
            parts.Add(users == 0 ? "not used" : users == 1 ? "1 use" : users + " uses");
            var item = new TreeViewItem(c.Field + "   " + string.Join(" · ", parts), string.Join(" · ", parts)) { Tag = c };
            if (c.Type != null) item.Icon = icons.For(c.Type);
            if (c.Problems.Count > 0) item.Text += "  ⚠";
            return item;
        }

        private ViewItem OutlineItem(DesignNode n, HashSet<string> folded)
        {
            var item = new TreeViewItem(n.Field, n.TypeName) { Tag = n, IsExpanded = !folded.Contains(n.Field) };
            if (n.Info != null) item.Icon = icons.For(n.Info.TypeFullName ?? n.TypeName, n.Info.TypeName ?? n.TypeName, n.Info.Slot != null ? "Layout" : "Controls", n.Info.IsProjectView);
            else if (n.Type != null) item.Icon = icons.For(n.Type);
            if (n.Problems.Count > 0) item.Text += "  ⚠";
            foreach (DesignNode c in n.Children) item.Items.Add(OutlineItem(c, folded));
            DesignNode menu = session.ContextMenuOf(n);
            if (menu != null && session.OwnerOfMenu(menu) == n) item.Items.Add(OutlineItem(menu, folded));   // in no layout: after what it holds
            return item;
        }

        // Grid.Row, DockPanel.Dock, the edges of a canvas: the values the panel of the selected control keeps, as rows of
        // the table of the inspector in a band named after the panel, as Visual Studio shows attached properties
        private void FillAttached(DesignNode n)
        {
            attached.Children.Clear();
            var rows = new List<PropertyGrid.ExtraRow>();
            // a control made for an axes (a ViewCube, a legend): the axes it works on, among those of the view
            string linked = n != null && session.Selected == n ? session.LinkedType(n) : null;
            if (linked != null)
            {
                List<DesignNode> axes = session.AxesFor(linked);
                DesignNode now = session.LinkedAxes(n);
                var box = new ComboBox(axes.Select(x => x.Field).ToArray()) { SelectedIndex = now != null ? axes.IndexOf(now) : -1 };
                box.SelectionChanged += (s, e) => { if (!updating && box.SelectedIndex >= 0 && axes[box.SelectedIndex] != session.LinkedAxes(n)) Run(() => session.LinkTo(n, axes[box.SelectedIndex])); };
                string kind = linked.Substring(linked.LastIndexOf('.') + 1);
                rows.Add(new PropertyGrid.ExtraRow
                {
                    Group = "Made with", Name = "Axes", Editor = box, IsSet = now != null,
                    Help = "The " + kind + " it works on (new " + n.TypeName + "(this." + (now != null ? now.Field : "…") + ")): another of the view chosen here",
                });
            }
            if (n != null && n.Parent != null && session.Selected == n)
            {
                string canvas = DesignSession.CanvasName(n.Parent);
                foreach (AttachedDescription info in session.Last.Attached)
                {
                    AttachedDescription a = info;
                    string group = a.Owner + " (" + n.Parent.Field + ")";
                    string help = a.Owner + "." + a.Name + ": kept by " + n.Parent.Field + (a.ValueText.Length > 0 ? " = " + a.ValueText : "");
                    if (a.Kind == PropertyKind.Double && a.Owner == canvas)
                    {
                        // an edge of a canvas: its distance in pixels; empty, not held by it
                        string name = a.Name;
                        var box = new TextBox { Text = a.ValueText, PlaceholderText = "not held", ToolTip = "Pixels from the " + name.ToLowerInvariant() + " edge of " + n.Parent.Field + "; empty: not held by it" };
                        string shown = a.ValueText;
                        EventHandler commit = (s, e) =>
                        {
                            double v;
                            string text = (box.Text ?? "").Trim();
                            if (updating || text == shown) return;
                            shown = text;
                            if (text.Length == 0) Run(() => PlaceEdge(n, name, double.NaN));
                            else if (double.TryParse(text, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v)) Run(() => PlaceEdge(n, name, v));
                            else Say(name + " is not changed: " + text + " is not a number");
                        };
                        box.Submitted += commit;
                        box.LostFocus += commit;
                        rows.Add(new PropertyGrid.ExtraRow { Group = group, Name = name, Editor = box, IsSet = a.ValueText.Length > 0, Help = "Held at this distance from the " + name.ToLowerInvariant() + " edge of " + n.Parent.Field + ", in pixels; empty: not held by it" });
                    }
                    else if (a.Kind == PropertyKind.Integer)
                    {
                        var box = new TextBox { Text = a.ValueText, PlaceholderText = a.Name.EndsWith("Span", StringComparison.Ordinal) ? "1" : "0" };
                        string shown = a.ValueText;
                        EventHandler commit = (s, e) =>
                        {
                            int v;
                            string text = (box.Text ?? "").Trim();
                            if (updating || text == shown) return;
                            shown = text;
                            if (int.TryParse(text.Length == 0 ? box.PlaceholderText : text, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out v)) Run(() => session.SetAttached(n, a, v.ToString(System.Globalization.CultureInfo.InvariantCulture)));
                            else Say(a.Name + " is not changed: " + text + " is not a whole number");
                        };
                        box.Submitted += commit;
                        box.LostFocus += commit;
                        rows.Add(new PropertyGrid.ExtraRow { Group = group, Name = a.Name, Editor = box, IsSet = a.ValueText.Length > 0 && a.ValueText != box.PlaceholderText, Help = help });
                    }
                    else if (a.Kind == PropertyKind.Enum)
                    {
                        var box = new ComboBox(a.EnumNames) { SelectedIndex = Array.IndexOf(a.EnumNames, a.ValueText) };
                        box.SelectionChanged += (s, e) => { if (!updating && box.SelectedIndex >= 0) Run(() => session.SetAttached(n, a, a.EnumCodes[box.SelectedIndex])); };
                        rows.Add(new PropertyGrid.ExtraRow { Group = group, Name = a.Name, Editor = box, IsSet = a.DefaultCode == null || a.ValueText != a.DefaultCode, Help = help });
                    }
                }
            }
            inspector.ShowExtras(rows);
        }

        // the distance of a control to an edge of its canvas, as the page shows it
        private double CurrentDistance(DesignNode n, string edge)
        {
            NodeInfo me = n.Info, panel = n.Parent != null ? n.Parent.Info : null;
            if (me == null || panel == null) return 0;
            switch (edge)
            {
                case "Left": return Math.Round(me.Left - panel.Left);
                case "Top": return Math.Round(me.Top - panel.Top);
                case "Right": return Math.Round(panel.Right - me.Right);
                default: return Math.Round(panel.Bottom - me.Bottom);
            }
        }

        private void PlaceEdge(DesignNode n, string edge, double value)
        {
            session.PlaceInCanvas(n, edge == "Left" ? value : (double?)null, edge == "Top" ? value : (double?)null, edge == "Right" ? value : (double?)null, edge == "Bottom" ? value : (double?)null);
        }

        private void FillEvents(DesignNode n)
        {
            // the events in the table of the inspector, with the handlers the file gives them
            inspector.ShowEvents(n != null && session.Selected == n ? session.Last.Events : new EventDescription[0],
                n == null ? null : n.Events.GroupBy(x => x.Name).ToDictionary(g => g.Key, g => g.First().Handler));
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
            var view = new IconPickerView();
            SegmentedControl source = view.Source;
            ListBox list = view.List;
            TextBox filter = view.Filter;
            source.IsVisible = library;   // only the project: nothing to choose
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
            string message = library ? null : "Icons of the Visual Studio Image Library: Tools > Zip of the Visual Studio Image Library.";
            var dialog = new Dialog("Icon of " + n.Field + "." + property, message, "Use", "From a file...", "Cancel") { PreferredWidth = 560, Content = view };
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
