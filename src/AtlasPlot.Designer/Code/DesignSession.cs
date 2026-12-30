using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using AtlasPlot.Controls;

namespace AtlasPlot.Designer.Code
{
    /// <summary>
    /// A view open in the designer: its document, its project, the live controls of the preview, the selection, and every
    /// change as an operation that can be undone. The window and the self-test both drive it.
    /// </summary>
    public sealed class DesignSession
    {
        private readonly List<UndoStep> undo = new List<UndoStep>();   // what each change goes back to
        private readonly List<UndoStep> redo = new List<UndoStep>();
        private string cleanText;   // the designer file as the designer writes it, when it was opened or saved last

        // a step of undo or redo: the designer file to go to, the controls selected there, and for a rename the code-behind
        internal sealed class UndoStep
        {
            public string Text;
            public string What;
            public string[] Selection;
            public string NameThere, NameHere;         // a rename: the name in Text, and the name now
            public string BehindThere, BehindHere;     // the code-behind that goes with Text, and the one written now
        }
        private DesignNode selected;

        /// <summary>The designer file.</summary>
        public string FilePath { get; private set; }

        /// <summary>The document.</summary>
        public DesignDocument Doc { get; private set; }

        /// <summary>The project of the file, or null.</summary>
        public ProjectInfo Project { get; private set; }

        /// <summary>The code-behind.</summary>
        public CodeBehind Behind { get; private set; }

        /// <summary>The preview: the live controls are made in the AppDomain of the project, never in the designer's.</summary>
        public PreviewHost Host { get; private set; }

        /// <summary>What the preview made last: the picture, where each node is, the node selected described.</summary>
        public PreviewResult Last { get; private set; } = new PreviewResult();

        /// <summary>Pixels of the picture for each pixel of the view (the zoom of the page).</summary>
        public float Scale { get; set; } = 1;

        /// <summary>
        /// A size to preview the view at, other than its design size (null: the design size): what it looks like in a
        /// smaller or larger window. Not written in the file.
        /// </summary>
        public PixelSizeOverride PreviewSize { get; set; }

        /// <summary>The width the page is drawn at: <see cref="PreviewSize"/>, else the design size.</summary>
        public int PageWidth { get { return PreviewSize != null ? PreviewSize.Width : Doc != null ? Doc.DesignWidth : 800; } }

        /// <summary>The height the page is drawn at: <see cref="PreviewSize"/>, else the design size.</summary>
        public int PageHeight { get { return PreviewSize != null ? PreviewSize.Height : Doc != null ? Doc.DesignHeight : 600; } }

        /// <summary>The page in the dark theme.</summary>
        public bool DarkPage { get; set; }

        /// <summary>A session whose preview runs in <paramref name="host"/> (null: in an AppDomain of its own when possible).</summary>
        public DesignSession(PreviewHost host = null) { Host = host ?? new PreviewHost(); }

        /// <summary>True when there are changes not saved.</summary>
        public bool IsDirty { get; private set; }

        /// <summary>The text written last, or read: to tell a change of the file by another program.</summary>
        public string SavedText { get; private set; }

        /// <summary>The last message for the status bar: what was done, or what went wrong.</summary>
        public string Status { get; set; }

        /// <summary>Raised after the document changed: the preview, the outline and the inspector are made again.</summary>
        public event EventHandler Changed;

        /// <summary>Raised after the selection changed.</summary>
        public event EventHandler SelectionChanged;

        /// <summary>
        /// Raised when the page was drawn again at another scale (<see cref="Redraw"/>): the document is the same, so the
        /// views keep their outline, inspector and code and draw only the page again.
        /// </summary>
        public event EventHandler Redrawn;

        /// <summary>
        /// Raised when a control's name changes by a rename, its undo or its redo, before <see cref="Changed"/>: a view
        /// keeps what it notes by name (a branch of the outline folded) under the new name.
        /// </summary>
        public event EventHandler<NodeRenamedEventArgs> Renamed;

        /// <summary>
        /// Raised once for each new change done, after the preview was made again: not by undo, redo, the selection, the
        /// zoom, opening or reading the file again, nor by a change that failed.
        /// </summary>
        public event EventHandler<SessionEditedEventArgs> Edited;

        /// <summary>
        /// Raised when a handler of an event was made in the code-behind, or when the user asks to go to one that is there:
        /// where it is, for a window that shows the code.
        /// </summary>
        public event EventHandler<HandlerReadyEventArgs> HandlerReady;

        /// <summary>
        /// Raised before the code-behind or the project is read to be changed; <see cref="BeforeWriteEventArgs.Cancel"/>
        /// stops the change, and the edit that asked for it fails as a whole (document, undo and files as they were).
        /// </summary>
        public event EventHandler<BeforeWriteEventArgs> BeforeWrite;

        /// <summary>How many changes can be undone (200 by default; 0 or less: no limit).</summary>
        public int UndoLimit { get; set; } = 200;

        /// <summary>The node selected (null: none); the preview describes it.</summary>
        public DesignNode Selected
        {
            get { return selected; }
            set
            {
                if (selected == value && others.Count == 0) return;
                selected = value;
                others.Clear();
                if (!FollowTab()) DescribeSelected();
                if (SelectionChanged != null) SelectionChanged(this, EventArgs.Empty);
            }
        }

        private readonly List<DesignNode> others = new List<DesignNode>();

        /// <summary>The nodes selected: <see cref="Selected"/> first (the one the inspector shows), then the others, in the order chosen.</summary>
        public IList<DesignNode> Selection
        {
            get
            {
                var list = new List<DesignNode>();
                if (selected != null) list.Add(selected);
                list.AddRange(others.Where(n => n != selected));
                return list.AsReadOnly();
            }
        }

        /// <summary>
        /// Adds a node to the selection, or takes it out if it is in it (Ctrl+click); the node added becomes the one the
        /// inspector shows. The view and the root are selected alone.
        /// </summary>
        public void ToggleSelected(DesignNode node)
        {
            if (node == null) return;
            if (node == Doc.View || node == Doc.Root || selected == null || selected == Doc.View || selected == Doc.Root) { Selected = node; return; }
            if (node == selected)
            {
                if (others.Count == 0) return;
                selected = others[others.Count - 1];
                others.RemoveAt(others.Count - 1);
            }
            else if (others.Contains(node)) others.Remove(node);
            else { others.Add(selected); selected = node; }
            if (!FollowTab()) DescribeSelected();
            if (SelectionChanged != null) SelectionChanged(this, EventArgs.Empty);
        }

        /// <summary>Selects several nodes; the first is the one the inspector shows.</summary>
        public void SelectAll(IEnumerable<DesignNode> nodes)
        {
            List<DesignNode> list = nodes.Where(n => n != null).Distinct().ToList();
            selected = list.FirstOrDefault();
            others.Clear();
            others.AddRange(list.Skip(1));
            if (!FollowTab()) DescribeSelected();
            if (SelectionChanged != null) SelectionChanged(this, EventArgs.Empty);
        }

        private readonly List<string> shownTabs = new List<string>();   // the tab each ribbon shows, chosen by a selection

        // a part of a tab selected (the tab, a group, an item) that its ribbon does not show, or a page of a TabControl (or
        // what is in it) not shown: drawn again on that tab
        private bool FollowTab()
        {
            // a context menu, or one of its items, is shown open on the page while selected: drawn again when that changes
            DesignNode top = selected;
            while (top != null && top.Parent != null) top = top.Parent;
            string menu = top != null && Doc != null && Doc.Components.Contains(top) && OwnerOfMenu(top) != null ? top.Field : null;
            bool again = menu != shownMenu;
            shownMenu = menu;
            DesignNode tab = selected;
            while (tab != null && !(tab.Info != null && (tab.Info.Kind == "RibbonTab" || tab.Info.Kind == "TabItem"))) tab = tab.Parent;
            if (tab != null && !shownTabs.Contains(tab.Field))
            {
                if (tab.Parent != null)
                    foreach (DesignNode sibling in tab.Parent.Children) shownTabs.Remove(sibling.Field);
                shownTabs.Add(tab.Field);
                again = true;
            }
            if (again) Rebuild();
            return again;
        }

        private string shownMenu;   // the context menu the page shows open (its field), or null

        // the properties, events and panel values of the node selected, from the controls the preview made last
        private void DescribeSelected()
        {
            if (Doc == null) return;
            PreviewResult d = selected != null ? Host.Describe(selected.Field, FilePath) : new PreviewResult();
            Last.Properties = d.Properties;
            Last.Events = d.Events;
            Last.Attached = d.Attached;
            Last.Items = d.Items;
        }

        /// <summary>True when there is something to undo.</summary>
        public bool CanUndo { get { return undo.Count > 0; } }

        /// <summary>True when there is something to redo.</summary>
        public bool CanRedo { get { return redo.Count > 0; } }

        #region Files

        /// <summary>Opens a designer file (or the designer file of a code-behind).</summary>
        public void Open(string path)
        {
            path = Path.GetFullPath(CodeBehind.DesignerPathOf(path));
            string text = TextFile.Read(path);   // in its own encoding: Windows-1252 too
            FilePath = path;
            Project = Guarded(ProjectInfo.Find(path));
            Behind = Guarded(new CodeBehind(path));
            Doc = DesignerFile.Read(text);
            SavedText = text;
            cleanText = DesignerFile.Write(Doc);   // a file written by hand compares as the designer would write it
            shownTabs.Clear();
            undo.Clear();
            redo.Clear();
            IsDirty = false;
            selected = null;
            others.Clear();
            Rebuild();
            Status = "Opened " + Path.GetFileName(path);
        }

        /// <summary>
        /// Starts a new view at <paramref name="path"/> (MainView.Designer.cs): makes its files (<see cref="CreateView"/>)
        /// and opens it.
        /// </summary>
        public void New(string path)
        {
            string file = CreateView(path);
            Open(file);
            Status = "New view " + Doc.ClassName + (Project != null ? " in " + Path.GetFileName(Project.Path) : "");
        }

        /// <summary>
        /// Makes the files of a new view at <paramref name="path"/> (MainView.cs or MainView.Designer.cs), in the namespace
        /// of its folder in the project: the designer file, its code-behind, both added to an old-style project. The view
        /// open in this session stays as it is. Made from the template <paramref name="template"/> of
        /// <see cref="ViewTemplates"/> (null: an empty grid). Returns the designer file.
        /// </summary>
        public string CreateView(string path, string template = null)
        {
            path = Path.GetFullPath(CodeBehind.DesignerPathOf(path));
            ProjectInfo project = ProjectInfo.Find(path);
            var behind = new CodeBehind(path);
            string className = Path.GetFileName(behind.Path);
            className = className.Substring(0, className.Length - 3);
            // asked first for every file it changes, so that nothing is made when one is refused
            if (!behind.Exists) AskBeforeWrite(behind.Path);
            if (project != null && !project.IsSdkStyle) AskBeforeWrite(project.Path);
            DesignDocument doc = DesignerFile.Read(ViewTemplates.Text(template, NamespaceFor(path, project), className));
            string written = DesignerFile.Write(doc);
            TextFile.Retry(path, () => File.WriteAllText(path, written, new UTF8Encoding(true)));
            behind.CreateIfMissing(doc);
            if (project != null)
            {
                project.AddCompile(behind.Path);
                project.AddCompile(path, behind.Path);
            }
            return path;
        }

        // the code-behind and the project ask before they change a file
        private CodeBehind Guarded(CodeBehind behind) { behind.BeforeWrite = AskBeforeWrite; return behind; }

        private ProjectInfo Guarded(ProjectInfo project) { if (project != null) project.BeforeWrite = AskBeforeWrite; return project; }

        // raises BeforeWrite; throws when it is refused. During an edit, the first answer for a file keeps a copy of it as it
        // is then: what the editor saved on the way is in it, and a failed edit or an undo gives that back, not older bytes
        private void AskBeforeWrite(string path)
        {
            if (BeforeWrite != null)
            {
                var e = new BeforeWriteEventArgs(path);
                BeforeWrite(this, e);
                if (e.Cancel) throw new OperationCanceledException(Path.GetFileName(path) + " may not be changed now");
            }
            if (editFiles != null && path != null)
            {
                string full = Path.GetFullPath(path);
                if (!editFiles.ContainsKey(full)) editFiles[full] = CopyOf(full);   // a file there that cannot be read: the edit stops here
            }
        }

        // during an edit: each file the designer was allowed to write, as it was after its first BeforeWrite (null: it was
        // not there, and only then may a failed edit take it away)
        private Dictionary<string, byte[]> editFiles;

        private string NamespaceFor(string path) { return NamespaceFor(path, Project); }

        private static string NamespaceFor(string path, ProjectInfo project)
        {
            if (project == null) return "MyApp";
            string rel = project.Relative(Path.GetDirectoryName(path) + Path.DirectorySeparatorChar);
            var parts = new List<string> { project.RootNamespace };
            foreach (string folder in rel.Split(new[] { '\\', '/' }, StringSplitOptions.RemoveEmptyEntries))
                if (CSharpText.IsIdentifier(folder)) parts.Add(folder);
            return string.Join(".", parts);
        }

        /// <summary>Reads the .csproj again (after the designer or another program changed it).</summary>
        public void CurrentProjectReload() { if (Project != null) Project.Reload(); }

        /// <summary>Writes the designer file.</summary>
        public void Save()
        {
            string text = DesignerFile.Write(Doc);
            TextFile.Retry(FilePath, () => File.WriteAllText(FilePath, text, new UTF8Encoding(true)));
            SavedText = text;
            cleanText = text;
            IsDirty = false;
            Status = "Saved " + Path.GetFileName(FilePath);
        }

        /// <summary>
        /// Puts <paramref name="text"/> (the code of a designer file, a copy kept of changes not saved, say) in place of the
        /// view open: the undo and the redo are emptied, and the view is changed (<see cref="IsDirty"/>) when the text is
        /// not what the file open holds. When the text cannot be read nothing changes and the exception goes on.
        /// </summary>
        public void Restore(string text)
        {
            if (FilePath == null) throw new InvalidOperationException("no view is open");
            if (text == null) throw new ArgumentNullException("text");
            DesignDocument doc = DesignerFile.Read(text);   // first: when it fails, the view open stays as it is
            string field = Selected != null ? Selected.Field : null;
            Doc = doc;
            undo.Clear();
            redo.Clear();
            selected = null;
            others.Clear();
            IsDirty = DesignerFile.Write(Doc) != cleanText;
            Status = "Restored " + Path.GetFileName(FilePath);
            Rebuild();
            DesignNode again = field == null ? null : field == "this" ? Doc.View : Doc.Find(field);
            if (again != null) Selected = again;
            else if (SelectionChanged != null) SelectionChanged(this, EventArgs.Empty);
        }

        /// <summary>True when the file on disk is not what the designer read or wrote last.</summary>
        public bool ChangedOnDisk()
        {
            if (FilePath == null || !File.Exists(FilePath)) return false;
            string now;
            try { now = TextFile.Read(FilePath); }
            catch (IOException) { return false; }   // being written
            return now.Replace("\r\n", "\n") != (SavedText ?? "").Replace("\r\n", "\n");
        }

        /// <summary>Reads the file again (after another program changed it), keeping the selection.</summary>
        public void Reload()
        {
            string field = Selected != null ? Selected.Field : null;
            Open(FilePath);
            Selected = field == "this" ? Doc.View : field != null ? Doc.Find(field) : null;
        }

        /// <summary>
        /// True when the project was built again since its build was loaded: the AppDomain of the preview is then unloaded and
        /// made again, with the new build, and the preview made again.
        /// </summary>
        public bool LoadProjectBuild()
        {
            if (Project == null || !Host.IsStale(Project.BuildFiles())) return false;
            Host.Recycle();
            if (Doc != null) Rebuild();
            return true;
        }

        #endregion

        #region Preview

        /// <summary>
        /// Shows the view in a window, to be tried: the class of the build with its code-behind when the build is newer
        /// and the view is saved, else the controls of the designer file. <see cref="Status"/> says which.
        /// </summary>
        public RunResult RunView()
        {
            if (Doc == null) throw new InvalidOperationException("no view is open");
            RunResult r = Host.Run(new PreviewRequest
            {
                DesignerText = DesignerFile.Write(Doc),
                DesignerPath = FilePath,
                Width = PageWidth,
                Height = PageHeight,
                Scale = 1,
                Dark = DarkPage,
                Unsaved = IsDirty,
            });
            Status = !r.Shown ? "Not shown: " + r.Message
                : r.FromBuild ? Doc.ClassName + " runs from the build, its code-behind with it"
                : Doc.ClassName + " shown from the designer file, no code-behind: " + r.Message;
            return r;
        }

        /// <summary>
        /// True: each preview also draws the page in the other theme (<see cref="OtherTheme"/>), to be seen beside the
        /// page edited; it takes about twice the time.
        /// </summary>
        public bool BothThemes { get; set; }

        /// <summary>The page drawn in the theme that is not <see cref="DarkPage"/>, while <see cref="BothThemes"/>; else null.</summary>
        public PreviewResult OtherTheme { get; private set; }

        /// <summary>Makes the live controls again and tells the views.</summary>
        public void Rebuild()
        {
            Render();
            if (Changed != null) Changed(this, EventArgs.Empty);
        }

        // the live controls made again, and what the preview found of each node
        private void Render()
        {
            if (selected != null && selected != Doc.View && !Doc.Nodes.Contains(selected)) selected = selected.Field == "this" ? Doc.View : Doc.Find(selected.Field);
            for (int i = others.Count - 1; i >= 0; i--)
            {
                if (Doc.Nodes.Contains(others[i])) continue;
                DesignNode again = Doc.Find(others[i].Field);
                if (again != null) others[i] = again; else others.RemoveAt(i);
            }
            // a build changed since the domain was made (or the domain is new: its files noted)
            if (Project != null && Host.IsStale(Project.BuildFiles())) Host.Recycle();
            Last = Host.Render(new PreviewRequest
            {
                DesignerText = DesignerFile.Write(Doc),
                DesignerPath = FilePath,
                Width = PageWidth,
                Height = PageHeight,
                Scale = Scale,
                Dark = DarkPage,
                Selected = selected != null ? selected.Field : null,
                ShownTabs = shownTabs.Where(f => Doc.Find(f) != null).ToArray(),
            });
            // the other theme too, to be seen beside it
            OtherTheme = !BothThemes ? null : Host.Render(new PreviewRequest
            {
                DesignerText = DesignerFile.Write(Doc),
                DesignerPath = FilePath,
                Width = PageWidth,
                Height = PageHeight,
                Scale = Scale,
                Dark = !DarkPage,
                ShownTabs = shownTabs.Where(f => Doc.Find(f) != null).ToArray(),
            });
            viewStamps = Stamps(Last.ViewFiles);
            if (Last.BuildProblem != null) Status = Last.BuildProblem;
            if (Last.Error != null) Status = "The preview failed: " + Last.Error;
            // what the preview found of each node: how it holds children, its problems
            foreach (NodeInfo info in Last.Nodes)
            {
                DesignNode n = info.Field == "this" ? Doc.View : Doc.Find(info.Field);
                if (n == null) continue;
                n.Slot = info.Slot;
                n.Info = info;
                n.Problems.Clear();
                n.Problems.AddRange(info.Problems);
            }
        }

        private string viewStamps;

        // the designer files of the views drawn in the page, with when each was written
        private static string Stamps(IEnumerable<string> files)
        {
            return string.Join(";", files.Select(f => f + "|" + (File.Exists(f) ? File.GetLastWriteTimeUtc(f).Ticks : 0)));
        }

        /// <summary>
        /// True when the designer file of a view drawn in this one (a SettingsView in the MainView, nested ones too) was
        /// written since the page was drawn: it is then drawn again.
        /// </summary>
        public bool ViewFilesChanged()
        {
            return viewStamps != null && Last != null && Stamps(Last.ViewFiles) != viewStamps;
        }

        /// <summary>
        /// The page drawn again at another scale (the zoom changed): <see cref="Redrawn"/> is raised, not
        /// <see cref="Changed"/>, as nothing in the document changed.
        /// </summary>
        public void Redraw(float scale)
        {
            Scale = scale;
            if (Doc == null) return;
            Render();
            if (Redrawn != null) Redrawn(this, EventArgs.Empty);
        }

        #endregion

        #region Changes

        // every change: what to undo to, the change, the preview made again. A change that fails leaves the document,
        // the selection, the code-behind, undo, redo and IsDirty as they were, and its exception goes on.
        private void Edit(string what, Action change, string renamedFrom = null, string renamedTo = null)
        {
            string before = DesignerFile.Write(Doc);
            string[] selection = SelectionFields();
            string behindBefore = ReadBehind();   // a code-behind the edit does not ask for is not written: as it is now
            Dictionary<string, byte[]> files = editFiles = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
            try { change(); }
            catch
            {
                editFiles = null;
                Doc = DesignerFile.Read(before);
                SelectFields(selection);
                RestoreFiles(files);
                try { Rebuild(); } catch (Exception) { }
                throw;
            }
            finally { editFiles = null; }
            byte[] behindAsked;
            if (Behind != null && files.TryGetValue(Path.GetFullPath(Behind.Path), out behindAsked))
            {
                Encoding unused;
                behindBefore = behindAsked == null ? null : TextFile.Decode(behindAsked, out unused);
            }
            var step = new UndoStep { Text = before, Selection = selection, What = what };
            if (renamedFrom != null)
            {
                step.NameThere = renamedFrom;
                step.NameHere = renamedTo;
                step.BehindThere = behindBefore;
                step.BehindHere = ReadBehind();
            }
            undo.Add(step);
            if (UndoLimit > 0 && undo.Count > UndoLimit) undo.RemoveRange(0, undo.Count - UndoLimit);
            redo.Clear();
            IsDirty = DesignerFile.Write(Doc) != cleanText;
            Status = what;
            if (renamedFrom != null && Renamed != null) Renamed(this, new NodeRenamedEventArgs(renamedFrom, renamedTo));
            Rebuild();
            if (Edited != null) Edited(this, new SessionEditedEventArgs(what));
        }

        // the files a failed edit was allowed to write, byte for byte as they were after their first BeforeWrite (their
        // encoding and mark too, and what the editor saved then): a file it made is removed, the project read again. A
        // file it was not allowed to write is left alone
        private void RestoreFiles(Dictionary<string, byte[]> files)
        {
            foreach (KeyValuePair<string, byte[]> f in files)
                try
                {
                    string path = f.Key;
                    if (f.Value == null)
                    {
                        if (File.Exists(path)) TextFile.Retry(path, () => File.Delete(path));   // made by the edit
                        continue;
                    }
                    byte[] now = ReadBytes(path), was = f.Value;
                    if (now == null || !now.SequenceEqual(was)) TextFile.Retry(path, () => File.WriteAllBytes(path, was));
                }
                catch (Exception) { }
            if (Project != null)
                try { Project.Reload(); }
                catch (Exception) { }
        }

        // the bytes of a file, or null when it is not there or cannot be read (tried again for a moment while it is held)
        private static byte[] ReadBytes(string path)
        {
            try { return path != null && File.Exists(path) ? TextFile.Retry(path, () => File.ReadAllBytes(path)) : null; }
            catch (Exception) { return null; }
        }

        // the copy of a file an edit may give back: null only when the file is not there; a file there that cannot be read
        // (held by another program longer than a moment) stops the edit before anything is written
        private static byte[] CopyOf(string path)
        {
            if (!File.Exists(path)) return null;
            try { return TextFile.Retry(path, () => File.ReadAllBytes(path)); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                throw new IOException(Path.GetFileName(path) + " is in use by another program: nothing was changed (" + e.Message + ")", e);
            }
        }

        // the code-behind as it is on disk, in its own encoding, or null
        private string ReadBehind()
        {
            try { return Behind != null && Behind.Exists ? TextFile.Read(Behind.Path) : null; }
            catch (Exception) { return null; }
        }

        // the fields of the nodes selected, the one the inspector shows first ("this" for the view)
        private string[] SelectionFields()
        {
            return Selection.Select(n => n == Doc.View ? "this" : n.Field).ToArray();
        }

        // the nodes of these fields selected again, in the document as it is now (read again: new nodes)
        private void SelectFields(string[] fields)
        {
            List<DesignNode> nodes = fields.Select(f => f == "this" ? Doc.View : Doc.Find(f)).Where(n => n != null).ToList();
            selected = nodes.FirstOrDefault();
            others.Clear();
            others.AddRange(nodes.Skip(1));
        }

        /// <summary>
        /// Gives row (or column) <paramref name="index"/> of a grid a height (or width) of <paramref name="pixels"/>, the
        /// others as they are: a divider of the grid dragged on the page.
        /// </summary>
        public void SetGridLength(DesignNode grid, bool row, int index, float pixels)
        {
            string[] lengths = grid != null && grid.Info != null ? (row ? grid.Info.GridRowLengths : grid.Info.GridColumnLengths) : null;
            if (lengths == null || index < 0 || index >= lengths.Length) throw new ArgumentException("the grid has no " + (row ? "row " : "column ") + index);
            string[] now = (string[])lengths.Clone();
            now[index] = Math.Max(0, Math.Round(pixels)).ToString(System.Globalization.CultureInfo.InvariantCulture);
            SetGridLengths(grid, row, now);
            Status = (row ? "Row " : "Column ") + index + " of " + grid.Field + ": " + now[index] + " (" + string.Join(",", now) + ")";
        }

        /// <summary>
        /// Writes the rows (or columns) of a grid, in one step of undo. With <paramref name="insertedAt"/> or
        /// <paramref name="removedAt"/>, the controls below (or after) move with their row, and spans over a row removed shrink.
        /// </summary>
        public void SetGridLengths(DesignNode grid, bool row, IList<string> lengths, int insertedAt = -1, int removedAt = -1)
        {
            if (grid == null || lengths == null || lengths.Count == 0) throw new ArgumentException("a grid has a row and a column at least");
            foreach (string l in lengths) GridLength.Parse(l);   // a length that is not one throws here
            string text = string.Join(",", lengths);
            string property = row ? "RowDefinitions" : "ColumnDefinitions";
            TypeResolver names = Names();
            string code = CodeValues.ToCode(row ? (object)new RowDefinitions(text) : new ColumnDefinitions(text), row ? typeof(RowDefinitions) : typeof(ColumnDefinitions), names);
            string owner = grid.Info != null ? grid.Info.ChildAttachedOwners.FirstOrDefault(o => o == "Grid" || o.EndsWith(".Grid", StringComparison.Ordinal)) ?? "Grid" : "Grid";
            string cell = row ? "Row" : "Column";
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            Edit((insertedAt >= 0 ? (row ? "Added a row to " : "Added a column to ") : removedAt >= 0 ? (row ? "Removed a row of " : "Removed a column of ") : (row ? "Rows of " : "Columns of ")) + grid.Field + ": " + text, () =>
            {
                grid.Set(property, code);
                AddUsings(names);
                foreach (DesignNode child in grid.Children)
                {
                    int at, span;
                    if (!int.TryParse(child.GetAttached(cell) ?? "0", System.Globalization.NumberStyles.Integer, inv, out at)) continue;
                    if (!int.TryParse(child.GetAttached(cell + "Span") ?? "1", System.Globalization.NumberStyles.Integer, inv, out span)) span = 1;
                    if (insertedAt >= 0 && at >= insertedAt) at++;
                    else if (insertedAt >= 0 && at < insertedAt && at + span > insertedAt) span++;
                    if (removedAt >= 0)
                    {
                        if (at > removedAt) at--;
                        else if (at <= removedAt && at + span > removedAt && span > 1) span--;
                    }
                    at = Math.Max(0, Math.Min(at, lengths.Count - 1));
                    span = Math.Max(1, Math.Min(span, lengths.Count - at));
                    child.Attached.RemoveAll(a => a.Owner == owner && (a.Name == cell || a.Name == cell + "Span"));
                    if (at > 0) child.SetAttached(owner, cell, at.ToString(inv));
                    if (span > 1) child.SetAttached(owner, cell + "Span", span.ToString(inv));
                }
            });
        }

        /// <summary>
        /// The property that holds the text a control shows, edited on the page (Text, Header, or Content when it is text),
        /// or null when it shows none.
        /// </summary>
        public string CaptionOf(DesignNode node)
        {
            if (node == null || Doc == null || node == Doc.View) return null;
            foreach (string name in new[] { "Text", "Header", "Content" })
            {
                PropertyDescription p = Describe(node, name);
                if (p == null || p.Kind != PropertyKind.Text) continue;
                if (p.FileCode != null && !p.FileCode.TrimStart().StartsWith("\"", StringComparison.Ordinal) && !p.FileCode.TrimStart().StartsWith("@\"", StringComparison.Ordinal)) continue;   // code, not a text
                return name;
            }
            return null;
        }

        /// <summary>
        /// The text given to a call on the plot of axes kept in the file, such as <c>this.axes1.Plot.Title("Signal")</c>
        /// for <paramref name="method"/> "Title"; null when the file makes no such call.
        /// </summary>
        public string PlotText(DesignNode node, string method)
        {
            string call = PlotCallOf(node, method);
            if (call == null) return null;
            int open = call.IndexOf('(');
            List<string> args = CSharpText.SplitTopLevel(call.Substring(open + 1, call.Length - open - 2), ',');
            return args.Count > 0 ? CSharpText.Unquote(args[0].Trim()) : "";
        }

        /// <summary>True when the file calls <paramref name="method"/> on the plot of the axes (ShowLegend).</summary>
        public bool HasPlotCall(DesignNode node, string method) { return PlotCallOf(node, method) != null; }

        /// <summary>
        /// Writes (or with null removes) a call on the plot of axes: <c>this.axes1.Plot.Title("text")</c>, or with
        /// <paramref name="text"/> "" and <paramref name="noArguments"/> a call with none (<c>Plot.ShowLegend()</c>). One step of undo.
        /// </summary>
        public void SetPlotCall(DesignNode node, string method, string text, bool noArguments = false)
        {
            if (node == null || node == Doc.View) throw new ArgumentException("not axes");
            string old = PlotCallOf(node, method);
            string made = text == null ? null : "this." + node.Field + ".Plot." + method + "(" + (noArguments ? "" : CSharpText.Quote(text)) + ")";
            if (old == made) return;
            Edit(node.Field + ": " + method + (text == null ? " taken away" : noArguments ? "" : " \"" + text + "\""), () =>
            {
                int order = 0;
                if (old != null) { node.ExtraOrder.TryGetValue(old, out order); node.Extra.Remove(old); node.ExtraOrder.Remove(old); }
                if (made == null) return;
                node.Extra.Add(made);
                node.ExtraOrder[made] = old != null ? order : node.NextOrder();
            });
        }

        private static string PlotCallOf(DesignNode node, string method)
        {
            if (node == null) return null;
            string start = "this." + node.Field + ".Plot." + method + "(";
            return node.Extra.FirstOrDefault(x => x.StartsWith(start, StringComparison.Ordinal) && x.EndsWith(")", StringComparison.Ordinal));
        }

        /// <summary>
        /// What a view open in this session is: its file, document, undo and redo, selection, what is saved. Kept while
        /// another view is shown in the session (a tab of the designer), given back by <see cref="RestoreState"/>.
        /// </summary>
        public sealed class DocumentState
        {
            internal string FilePath, SavedText, CleanText, ViewStamps, Status;
            internal DesignDocument Doc;
            internal ProjectInfo Project;
            internal CodeBehind Behind;
            internal bool IsDirty;
            internal List<UndoStep> Undo, Redo;
            internal string[] Selection;
            internal List<string> ShownTabs;

            /// <summary>The designer file.</summary>
            public string Path { get { return FilePath; } }

            /// <summary>True when it has changes not saved.</summary>
            public bool Dirty { get { return IsDirty; } }
        }

        /// <summary>The view shown, kept to show it again later (<see cref="RestoreState"/>); null when none is open.</summary>
        public DocumentState SaveState()
        {
            if (Doc == null) return null;
            return new DocumentState
            {
                FilePath = FilePath, SavedText = SavedText, CleanText = cleanText, ViewStamps = viewStamps, Status = Status,
                Doc = Doc, Project = Project, Behind = Behind, IsDirty = IsDirty,
                Undo = undo.ToList(), Redo = redo.ToList(), Selection = SelectionFields(), ShownTabs = shownTabs.ToList(),
            };
        }

        /// <summary>Shows again a view kept by <see cref="SaveState"/>, as it was: its changes, undo and redo, selection.</summary>
        public void RestoreState(DocumentState state)
        {
            if (state == null) { CloseDocument(); return; }
            FilePath = state.FilePath; SavedText = state.SavedText; cleanText = state.CleanText; viewStamps = state.ViewStamps;
            Doc = state.Doc; Project = state.Project; Behind = state.Behind; IsDirty = state.IsDirty;
            undo.Clear(); undo.AddRange(state.Undo);
            redo.Clear(); redo.AddRange(state.Redo);
            shownTabs.Clear(); shownTabs.AddRange(state.ShownTabs);
            SelectFields(state.Selection);
            Status = state.Status;
            Rebuild();
            if (SelectionChanged != null) SelectionChanged(this, EventArgs.Empty);
        }

        /// <summary>Shows no view: the session is as when it was made.</summary>
        public void CloseDocument()
        {
            Doc = null; FilePath = null; Project = null; Behind = null; SavedText = null; cleanText = null; viewStamps = null;
            undo.Clear(); redo.Clear(); shownTabs.Clear();
            IsDirty = false;
            selected = null;
            others.Clear();
            Last = new PreviewResult();
            Status = "No view open";
            if (Changed != null) Changed(this, EventArgs.Empty);
            if (SelectionChanged != null) SelectionChanged(this, EventArgs.Empty);
        }

        /// <summary>What each change that can be undone did, the last first ("Renamed ok to okButton").</summary>
        public IList<string> UndoNames { get { return undo.Select(u => u.What ?? "a change").Reverse().ToList(); } }

        /// <summary>What each change undone that can be done again did, the next first.</summary>
        public IList<string> RedoNames { get { return redo.Select(u => u.What ?? "a change").Reverse().ToList(); } }

        /// <summary>Undoes the last <paramref name="count"/> changes (a pick in the list of the Undo button).</summary>
        public void UndoTimes(int count) { for (int i = 0; i < count && CanUndo; i++) Undo(); }

        /// <summary>Does again the next <paramref name="count"/> changes undone.</summary>
        public void RedoTimes(int count) { for (int i = 0; i < count && CanRedo; i++) Redo(); }

        /// <summary>Goes back before the last change.</summary>
        public void Undo() { Step(undo, redo, "Undone"); }

        /// <summary>Does again the change undone last.</summary>
        public void Redo() { Step(redo, undo, "Redone"); }

        private void Step(List<UndoStep> from, List<UndoStep> to, string what)
        {
            if (from.Count == 0) return;
            UndoStep state = from[from.Count - 1];
            if (state.NameThere != null && Behind.Exists) AskBeforeWrite(Behind.Path);   // refused: nothing undone
            var back = new UndoStep { Text = DesignerFile.Write(Doc), Selection = SelectionFields(), What = state.What };
            DesignDocument there = DesignerFile.Read(state.Text);
            if (state.NameThere != null)
            {
                // the code-behind follows the rename: as it was when nobody wrote in it since, else renamed back alone, in
                // its own encoding. Written before anything else changes: when it cannot be, the step stays where it was
                Encoding encoding = null;
                string now = Behind.Exists ? TextFile.Read(Behind.Path, out encoding) : null;
                if (now != null)
                {
                    string next = now == state.BehindHere && state.BehindThere != null ? state.BehindThere : CSharpText.RenameIdentifier(now, state.NameHere, state.NameThere);
                    if (next != now) TextFile.Write(Behind.Path, next, encoding);
                }
                back.NameThere = state.NameHere;
                back.NameHere = state.NameThere;
                back.BehindThere = now;
                back.BehindHere = ReadBehind();
            }
            from.RemoveAt(from.Count - 1);
            to.Add(back);
            Doc = there;
            SelectFields(state.Selection);
            IsDirty = DesignerFile.Write(Doc) != cleanText;
            Status = what;
            if (state.NameThere != null && Renamed != null) Renamed(this, new NodeRenamedEventArgs(state.NameHere, state.NameThere));
            Rebuild();
            if (SelectionChanged != null) SelectionChanged(this, EventArgs.Empty);
        }

        private TypeResolver Names()
        {
            return Doc.Resolver();   // the types of AtlasPlot and of .NET: those of the project are named by the preview
        }

        // the usings a name or a value of code needed
        private void AddUsings(TypeResolver names)
        {
            foreach (string ns in names.Added)
            {
                string line = "using " + ns + ";";
                if (!Doc.Usings.Contains(line)) Doc.Usings.Add(line);
            }
            names.Added.Clear();
            names.Namespaces.Clear();
            names.Namespaces.AddRange(Doc.Namespaces);
        }

        private void AddUsings(IEnumerable<string> namespaces)
        {
            foreach (string ns in namespaces ?? new string[0])
            {
                string line = "using " + ns + ";";
                if (!Doc.Usings.Contains(line)) Doc.Usings.Add(line);
            }
        }

        /// <summary>Puts a new control of <paramref name="type"/> (of AtlasPlot) in <paramref name="parent"/>: see the other Insert.</summary>
        public DesignNode Insert(Type type, DesignNode parent, int index = -1, int row = -1, int column = -1, IEnumerable<KeyValuePair<string, string>> values = null)
        {
            return Insert(PreviewWorker.Entry(type, Names()), parent, index, row, column, double.NaN, double.NaN, values);
        }

        /// <summary>
        /// Puts a new control of the toolbox in <paramref name="parent"/> at <paramref name="index"/> (-1: at the end), in a
        /// cell of a grid when <paramref name="row"/> and <paramref name="column"/> are given, with the properties of
        /// <paramref name="values"/> (name → code) set in the same change. Returns it, selected.
        /// </summary>
        public DesignNode Insert(ToolboxEntry entry, DesignNode parent, int index = -1, int row = -1, int column = -1, double canvasLeft = double.NaN, double canvasTop = double.NaN, IEnumerable<KeyValuePair<string, string>> values = null, string dock = null, string arguments = null)
        {
            if (parent == null || !DesignTypes.Accepts(parent, entry.Kind, parent.Children.Count)) throw new InvalidOperationException((parent != null ? parent.Field : "nothing") + " cannot hold " + (entry.Kind == "Element" ? "one more control" : "a " + entry.Name));
            // made for an axes: the one selected, or the only one of the view
            if (arguments == null && entry.LinkedTo != null) arguments = LinkArguments(entry, selected);
            DesignNode node = null;
            Edit("Added a " + entry.Name, () =>
            {
                node = new DesignNode { Field = Doc.NewFieldName(entry.Name), TypeName = entry.TypeCode, Slot = entry.Slot, ConstructorArguments = arguments ?? "" };
                if (entry.Caption != null) node.Set(entry.Caption, CSharpText.Quote(node.Field));
                foreach (KeyValuePair<string, string> v in values ?? new KeyValuePair<string, string>[0]) node.Set(v.Key, v.Value);
                if (row >= 0 && parent.Info != null && parent.Info.GridRows != null)
                {
                    string grid = parent.Info.ChildAttachedOwners.FirstOrDefault(o => o == "Grid" || o.EndsWith(".Grid", StringComparison.Ordinal)) ?? "Grid";
                    if (row > 0) node.SetAttached(grid, "Row", row.ToString(System.Globalization.CultureInfo.InvariantCulture));
                    if (column > 0) node.SetAttached(grid, "Column", column.ToString(System.Globalization.CultureInfo.InvariantCulture));
                }
                // dropped on a canvas: where it was dropped
                string canvas = CanvasName(parent);
                if (canvas != null && !double.IsNaN(canvasLeft)) SetCanvas(node, canvas, canvasLeft, canvasTop, null, null);
                if (dock != null) node.SetAttached(DockOwner(parent), "Dock", "Dock." + dock);
                if (entry.Namespace != null) AddUsings(new[] { entry.Namespace });
                node.Parent = parent;
                if (index < 0 || index > parent.Children.Count) parent.Children.Add(node);
                else parent.Children.Insert(index, node);
                // a TabControl comes with two pages (named once it is in the view, so the names differ)
                if (entry.Snippet == null && entry.Name == "TabControl")
                {
                    ToolboxEntry pageEntry = PreviewWorker.Entry(typeof(TabItem), Names());
                    for (int i = 1; i <= 2; i++)
                    {
                        var page = new DesignNode { Field = Doc.NewFieldName(pageEntry.Name), TypeName = pageEntry.TypeCode, Type = typeof(TabItem), Slot = pageEntry.Slot, Parent = node };
                        page.Set("Header", CSharpText.Quote("Tab " + i));
                        node.Children.Add(page);
                    }
                    if (pageEntry.Namespace != null) AddUsings(new[] { pageEntry.Namespace });
                }
                selected = node;
            });
            DescribeSelected();
            if (SelectionChanged != null) SelectionChanged(this, EventArgs.Empty);
            return node;
        }

        /// <summary>The axes of the view a control made for axes of <paramref name="axesType"/> (full name) can be made with.</summary>
        public List<DesignNode> AxesFor(string axesType)
        {
            Type wanted = typeof(Axes).Assembly.GetType(axesType ?? "", false);
            var found = new List<DesignNode>();
            if (wanted == null || Doc == null) return found;
            foreach (DesignNode n in Doc.Nodes)
            {
                Type t = TypeOfNode(n);
                if (t != null && wanted.IsAssignableFrom(t)) found.Add(n);
            }
            return found;
        }

        // the type of a node of AtlasPlot, as written or as the preview found it
        private static Type TypeOfNode(DesignNode n)
        {
            if (n.Type != null) return n.Type;
            string full = n.Info != null ? n.Info.TypeFullName : null;
            Type t = full != null ? typeof(Axes).Assembly.GetType(full, false) : null;
            if (t == null && n.TypeName != null) t = typeof(Axes).Assembly.GetType("AtlasPlot." + n.TypeName.Split('.').Last(), false) ?? typeof(Axes).Assembly.GetType("AtlasPlot.Controls." + n.TypeName.Split('.').Last(), false);
            return t;
        }

        /// <summary>The full name of the type of axes a node is made with (a ViewCube: AtlasPlot.Axes3D), or null.</summary>
        public string LinkedType(DesignNode n)
        {
            Type t = n != null ? DesignTypes.AxesOf(TypeOfNode(n)) : null;
            return t != null ? t.FullName : null;
        }

        /// <summary>The axes a node is made with (<c>new ViewCube(this.axes3D1)</c>), or null.</summary>
        public DesignNode LinkedAxes(DesignNode n)
        {
            System.Text.RegularExpressions.Match m = System.Text.RegularExpressions.Regex.Match(n != null ? n.ConstructorArguments ?? "" : "", @"^\s*this\.(\w+)");
            return m.Success ? Doc.Find(m.Groups[1].Value) : null;
        }

        /// <summary>
        /// The arguments a control made for axes is made with: the axes at or above <paramref name="near"/> (where it was
        /// dropped, or the control selected), else the only one of the view, else the first (another is chosen in the
        /// inspector). None: an error that says which axes to put first.
        /// </summary>
        public string LinkArguments(ToolboxEntry entry, DesignNode near)
        {
            List<DesignNode> axes = AxesFor(entry.LinkedTo);
            string kind = entry.LinkedTo.Substring(entry.LinkedTo.LastIndexOf('.') + 1);
            if (axes.Count == 0) throw new InvalidOperationException("a " + entry.Name + " goes with an " + kind + ": put one in the view first");
            DesignNode chosen = null;
            for (DesignNode up = near; up != null && chosen == null; up = up.Parent) if (axes.Contains(up)) chosen = up;
            if (chosen == null && near != null) chosen = axes.FirstOrDefault(a => a.Parent == near.Parent);   // beside it
            if (chosen == null) chosen = axes[0];
            if (axes.Count > 1) Status = "The " + entry.Name + " goes with " + chosen.Field + ": another axes in its row Axes of the inspector";
            return "this." + chosen.Field;
        }

        /// <summary>Makes <paramref name="n"/> with <paramref name="axes"/> (its first argument), one step of undo.</summary>
        public void LinkTo(DesignNode n, DesignNode axes)
        {
            if (n == null || axes == null) return;
            string args = n.ConstructorArguments ?? "";
            int comma = TopComma(args);
            string rest = comma >= 0 ? args.Substring(comma) : "";
            Edit(n.Field + " with " + axes.Field, () => n.ConstructorArguments = "this." + axes.Field + rest);
        }

        // the first comma between arguments (not in parentheses or a string), or -1
        private static int TopComma(string s)
        {
            int depth = 0;
            bool quote = false;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c == '"' && (i == 0 || s[i - 1] != '\\')) quote = !quote;
                else if (quote) continue;
                else if (c == '(' || c == '[' || c == '{') depth++;
                else if (c == ')' || c == ']' || c == '}') depth--;
                else if (c == ',' && depth == 0) return i;
            }
            return -1;
        }

        /// <summary>True when a control of the view is a TitleBar.</summary>
        public bool HasTitleBar
        {
            get { return Doc != null && Doc.Nodes.Any(n => n != Doc.View && (n.Type == typeof(TitleBar) || (n.TypeName ?? "").EndsWith("TitleBar", StringComparison.Ordinal))); }
        }

        /// <summary>
        /// Puts a <see cref="TitleBar"/> at the top of the view, showing the view's name: first in the root when it is a
        /// DockPanel (docked at the top), else in a new DockPanel that takes the root below it. One step of undo. When the
        /// view is shown in a window, the bar moves it, maximizes it and closes it.
        /// </summary>
        public DesignNode AddTitleBar()
        {
            if (Doc == null) throw new InvalidOperationException("no view is open");
            if (HasTitleBar) throw new InvalidOperationException("the view has a title bar");
            ToolboxEntry bar = PreviewWorker.Entry(typeof(TitleBar), Names()), dock = PreviewWorker.Entry(typeof(DockPanel), Names());
            DesignNode made = null;
            Edit("Added a title bar", () =>
            {
                DesignNode panel = Doc.Root;
                if (panel == null || (panel.Type != typeof(DockPanel) && panel.TypeName != "DockPanel" && !(panel.TypeName ?? "").EndsWith(".DockPanel", StringComparison.Ordinal)))
                {
                    panel = new DesignNode { Field = Doc.NewFieldName(dock.Name), TypeName = dock.TypeCode, Type = typeof(DockPanel), Slot = DesignTypes.SlotOf(typeof(DockPanel)) };
                    if (Doc.Root != null)
                    {
                        Doc.Root.Parent = panel;
                        panel.Children.Add(Doc.Root);
                    }
                    Doc.Root = panel;
                    if (dock.Namespace != null) AddUsings(new[] { dock.Namespace });
                }
                made = new DesignNode { Field = Doc.NewFieldName(bar.Name), TypeName = bar.TypeCode, Type = typeof(TitleBar), Slot = bar.Slot };
                made.Set("Title", CSharpText.Quote(Doc.ClassName ?? made.Field));
                made.SetAttached("DockPanel", "Dock", "Dock.Top");
                if (bar.Namespace != null) AddUsings(new[] { bar.Namespace });
                made.Parent = panel;
                panel.Children.Insert(0, made);
                selected = made;
                others.Clear();
            });
            DescribeSelected();
            if (SelectionChanged != null) SelectionChanged(this, EventArgs.Empty);
            return made;
        }

        /// <summary>
        /// Moves <paramref name="node"/> into <paramref name="parent"/> at <paramref name="index"/> (-1: at the end); in a
        /// DockPanel, <paramref name="dock"/> ("Top", "Bottom", "Left", "Right") is the edge it is docked to (null: kept).
        /// </summary>
        public void Move(DesignNode node, DesignNode parent, int index = -1, string dock = null)
        {
            if (node == null || parent == null || node == Doc.Root || node == Doc.View) return;
            for (DesignNode p = parent; p != null; p = p.Parent) if (p == node) throw new InvalidOperationException("a control cannot go into itself");
            bool same = node.Parent == parent;
            if (!same && !DesignTypes.Accepts(parent, DesignTypes.KindOf(node), parent.Children.Count)) throw new InvalidOperationException(parent.Field + " cannot hold " + node.Field);
            Edit("Moved " + node.Field, () =>
            {
                int old = node.Parent != null ? node.Parent.Children.IndexOf(node) : -1;
                if (node.Parent != null) node.Parent.Children.Remove(node);
                else Doc.Components.Remove(node);
                if (same && old >= 0 && index > old) index--;
                // what the old panel kept for it means nothing in another kind of panel
                if (!same) node.Attached.RemoveAll(a => parent.Info == null || !parent.Info.ChildAttachedOwners.Contains(a.Owner));
                if (dock != null) node.SetAttached(DockOwner(parent), "Dock", "Dock." + dock);
                node.Parent = parent;
                if (index < 0 || index > parent.Children.Count) parent.Children.Add(node);
                else parent.Children.Insert(index, node);
            });
        }

        // how the code names the DockPanel that keeps a Dock for its children
        private static string DockOwner(DesignNode panel)
        {
            return panel.Info != null ? panel.Info.ChildAttachedOwners.FirstOrDefault(o => o == "DockPanel" || o.EndsWith(".DockPanel", StringComparison.Ordinal)) ?? "DockPanel" : "DockPanel";
        }

        /// <summary>
        /// Makes a control (the root too) a control of another type of AtlasPlot: its name, its controls and what the new
        /// type also has are kept (properties, events); what its controls kept for the old panel (Grid.Row, DockPanel.Dock,
        /// the edges of a canvas) goes. Grid ↔ StackPanel ↔ WrapPanel ↔ DockPanel ↔ Canvas, and Border, ScrollViewer, GroupBox for one.
        /// </summary>
        public void ChangeType(DesignNode node, Type type)
        {
            if (node == null || node == Doc.View) throw new InvalidOperationException("the view itself keeps its type");
            if (type == null) throw new ArgumentNullException("type");
            string slot = DesignTypes.SlotOf(type);
            int count = node.Children.Count;
            if (count > 0 && (slot == null || DesignTypes.AcceptsOf(type) != "Element" || (!DesignTypes.IsCollection(slot) && count > 1)))
                throw new InvalidOperationException("a " + type.Name + " cannot hold the " + count + " controls of " + node.Field);
            ToolboxEntry entry = PreviewWorker.Entry(type, Names());
            string old = node.TypeName.Substring(node.TypeName.LastIndexOf('.') + 1);
            Edit("Changed " + node.Field + " to a " + type.Name, () =>
            {
                // the spacing of a stack is that between the items of a wrap, and back
                string spacing = old == "StackPanel" && type == typeof(WrapPanel) ? node.Get("Spacing") : old == "WrapPanel" && type == typeof(StackPanel) ? node.Get("ItemSpacing") : null;
                node.TypeName = entry.TypeCode;
                node.Type = type;
                node.Slot = slot;
                node.ConstructorArguments = "";
                if (spacing != null) node.Set(type == typeof(WrapPanel) ? "ItemSpacing" : "Spacing", spacing);
                node.Properties.RemoveAll(p => type.GetProperty(p.Name, System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance) == null);
                node.Events.RemoveAll(e => type.GetEvent(e.Name) == null);
                foreach (DesignNode child in node.Children)
                    child.Attached.RemoveAll(a => a.Owner == old || a.Owner.EndsWith("." + old, StringComparison.Ordinal));
                if (entry.Namespace != null) AddUsings(new[] { entry.Namespace });
            });
        }

        /// <summary>
        /// Puts controls of one panel (or the root) in a new control of <paramref name="type"/>, where the first of them was:
        /// it takes what they had for that panel (Grid.Row, DockPanel.Dock...). Returns it, selected.
        /// </summary>
        public DesignNode Wrap(IEnumerable<DesignNode> nodes, Type type)
        {
            List<DesignNode> list = nodes.Where(n => n != null && n != Doc.View).Distinct().ToList();
            bool root = list.Count == 1 && list[0] == Doc.Root;
            List<DesignNode> tops = root ? list : TopsOf(list);
            if (tops.Count == 0) throw new InvalidOperationException("nothing to put in a " + type.Name);
            DesignNode parent = tops[0].Parent;
            if (!root && tops.Any(t => t.Parent != parent || t.Parent == null)) throw new InvalidOperationException("the controls are not in one panel");
            string slot = DesignTypes.SlotOf(type);
            if (slot == null || DesignTypes.AcceptsOf(type) != "Element" || (!DesignTypes.IsCollection(slot) && tops.Count > 1))
                throw new InvalidOperationException("a " + type.Name + " cannot hold " + Names(tops));
            ToolboxEntry entry = PreviewWorker.Entry(type, Names());
            DesignNode wrapper = null;
            Edit("Put " + Names(tops) + " in a " + type.Name, () =>
            {
                wrapper = new DesignNode { Field = Doc.NewFieldName(entry.Name), TypeName = entry.TypeCode, Type = type, Slot = slot };
                if (entry.Caption != null) wrapper.Set(entry.Caption, CSharpText.Quote(wrapper.Field));
                if (entry.Namespace != null) AddUsings(new[] { entry.Namespace });
                if (root)
                {
                    DesignNode was = Doc.Root;
                    Doc.Root = wrapper;
                    was.Parent = wrapper;
                    wrapper.Children.Add(was);
                }
                else
                {
                    int index = tops.Min(t => parent.Children.IndexOf(t));
                    foreach (DesignAttached a in tops[0].Attached) wrapper.Attached.Add(new DesignAttached { Owner = a.Owner, Name = a.Name, Code = a.Code });
                    foreach (DesignNode t in tops)
                    {
                        parent.Children.Remove(t);
                        t.Attached.Clear();
                        t.Parent = wrapper;
                        wrapper.Children.Add(t);
                    }
                    wrapper.Parent = parent;
                    parent.Children.Insert(Math.Min(index, parent.Children.Count), wrapper);
                }
                selected = wrapper;
                others.Clear();
            });
            DescribeSelected();
            if (SelectionChanged != null) SelectionChanged(this, EventArgs.Empty);
            return wrapper;
        }

        /// <summary>
        /// Removes a panel and keeps its controls, where it was in its panel (one control alone takes what the panel had there);
        /// the root gives its place to its one control.
        /// </summary>
        public void Unwrap(DesignNode node)
        {
            if (node == null || node == Doc.View || node.Children.Count == 0) throw new InvalidOperationException("nothing to keep");
            List<DesignNode> kids = node.Children.ToList();
            if (node == Doc.Root && kids.Count != 1) throw new InvalidOperationException("the root holds " + kids.Count + " controls: the view takes one");
            DesignNode parent = node.Parent;
            if (node != Doc.Root && (parent == null || (kids.Count > 1 && !DesignTypes.IsCollection(parent.Slot)) || kids.Any(k => !DesignTypes.Accepts(parent, DesignTypes.KindOf(k), 0))))
                throw new InvalidOperationException((parent != null ? parent.Field : "its panel") + " cannot hold the controls of " + node.Field);
            Edit("Removed " + node.Field + ", its controls kept", () =>
            {
                if (node == Doc.Root)
                {
                    Doc.Root = kids[0];
                    kids[0].Parent = null;
                    kids[0].Attached.Clear();
                }
                else
                {
                    int index = parent.Children.IndexOf(node);
                    parent.Children.RemoveAt(index);
                    foreach (DesignNode k in kids)
                    {
                        k.Attached.Clear();
                        if (kids.Count == 1) foreach (DesignAttached a in node.Attached) k.Attached.Add(a);
                        k.Parent = parent;
                        parent.Children.Insert(index++, k);
                    }
                }
                node.Children.Clear();
                selected = kids[0];
                others.Clear();
            });
            DescribeSelected();
            if (SelectionChanged != null) SelectionChanged(this, EventArgs.Empty);
        }

        /// <summary>Moves a node one place up (-1) or down (+1) among its siblings.</summary>
        public void Shift(DesignNode node, int by)
        {
            if (node == null || node.Parent == null) return;
            List<DesignNode> list = node.Parent.Children;
            int i = list.IndexOf(node), j = i + by;
            if (j < 0 || j >= list.Count) return;
            Edit("Moved " + node.Field, () =>
            {
                list.RemoveAt(i);
                list.Insert(j, node);
            });
        }

        /// <summary>Deletes a node and what is in it (not the root).</summary>
        public void Delete(DesignNode node) { Delete(new[] { node }); }

        #region Commands

        /// <summary>True for a command of the view: a <see cref="AtlasPlot.Interactivity.FigureCommand"/> it makes.</summary>
        public static bool IsCommand(DesignNode n)
        {
            if (n == null) return false;
            if (n.Type != null) return typeof(AtlasPlot.Interactivity.FigureCommand).IsAssignableFrom(n.Type);
            return n.TypeName == "FigureCommand" || n.TypeName.EndsWith(".FigureCommand", StringComparison.Ordinal);
        }

        // the commands deleted in this session: a control that still names one runs nothing (a property of the code-behind
        // that is no field of the view, an MVVM command, is not one of them)
        private readonly HashSet<string> deletedCommands = new HashSet<string>();

        /// <summary>The keys of a shortcut in one spelling: the modifiers in a fixed order ("Shift+Ctrl+s" and "Ctrl+Shift+S" are one).</summary>
        public static string NormalShortcut(string keys)
        {
            string[] parts = keys.Split('+').Select(k => k.Trim()).Where(k => k.Length > 0).ToArray();
            if (parts.Length == 0) return "";
            var mods = new List<string>();
            foreach (string p in parts.Take(parts.Length - 1))
            {
                string m = p.ToLowerInvariant();
                if (m == "control") m = "ctrl";
                if (!mods.Contains(m)) mods.Add(m);
            }
            mods.Sort(StringComparer.Ordinal);
            mods.Add(parts[parts.Length - 1].ToLowerInvariant());
            return string.Join("+", mods);
        }

        /// <summary>The commands of the view, in the order of the file.</summary>
        public List<DesignNode> Commands()
        {
            return Doc == null ? new List<DesignNode>() : Doc.Components.Where(IsCommand).ToList();
        }

        /// <summary>The command a node runs (its Command is one of the view's), or null.</summary>
        public DesignNode CommandOf(DesignNode n)
        {
            string code = n == null ? null : n.Get("Command");
            if (code == null || !code.StartsWith("this.", StringComparison.Ordinal)) return null;
            DesignNode c = Doc.Find(code.Substring(5).Trim());
            return IsCommand(c) ? c : null;
        }

        /// <summary>The nodes that run <paramref name="command"/>.</summary>
        public List<DesignNode> UsersOf(DesignNode command)
        {
            return Doc.Nodes.Where(n => n.Get("Command") == "this." + command.Field).ToList();
        }

        /// <summary>
        /// Adds a command to the view (<c>this.saveCommand = new FigureCommand()</c>) showing <paramref name="text"/>, selects it
        /// and returns it. Its text, icon, shortcut and method are set as any property and handler (Execute).
        /// </summary>
        public DesignNode AddCommand(string text = null)
        {
            DesignNode command = null;
            Edit("Added a command", () =>
            {
                command = new DesignNode { Field = Doc.NewFieldName("Command"), TypeName = "FigureCommand", Type = typeof(AtlasPlot.Interactivity.FigureCommand) };
                command.Set("Text", CSharpText.Quote(string.IsNullOrEmpty(text) ? "Command " + (Commands().Count + 1) : text));
                Doc.Components.Add(command);
                AddUsings(new[] { "AtlasPlot.Interactivity" });
                selected = command;
                others.Clear();
            });
            DescribeSelected();
            if (SelectionChanged != null) SelectionChanged(this, EventArgs.Empty);
            return command;
        }

        /// <summary>
        /// Makes <paramref name="node"/> (a button, a menu item, a ribbon button) run <paramref name="command"/> (null: none). With
        /// no text, icon or shortcut of its own, it shows the command's.
        /// </summary>
        public void UseCommand(DesignNode node, DesignNode command)
        {
            if (command != null && !IsCommand(command)) throw new ArgumentException(command.Field + " is not a command");
            SetCode(node, "Command", command == null ? null : "this." + command.Field, node.Field + (command == null ? " runs no command" : " runs " + command.Field));
        }

        #endregion

        #region Context menus

        /// <summary>The menu (a component of the file) that <paramref name="n"/>'s ContextMenu is, or null.</summary>
        public DesignNode ContextMenuOf(DesignNode n)
        {
            if (n == null || Doc == null) return null;
            string code = n.Get("ContextMenu");
            if (code == null || !code.StartsWith("this.", StringComparison.Ordinal)) return null;
            string field = code.Substring(5).Trim();
            return Doc.Components.FirstOrDefault(c => c.Field == field);
        }

        /// <summary>The control whose ContextMenu <paramref name="menu"/> is (the first, when several share it), or null.</summary>
        public DesignNode OwnerOfMenu(DesignNode menu)
        {
            if (menu == null || Doc == null || !Doc.Components.Contains(menu)) return null;
            return new[] { Doc.View }.Concat(Doc.Nodes).FirstOrDefault(n => n != menu && ContextMenuOf(n) == menu);
        }

        /// <summary>
        /// Gives <paramref name="n"/> a context menu with one item, as a component of the file (<c>this.n.ContextMenu =
        /// this.contextMenu1</c>), in one step of undo; the item is selected, to be named. Returns the menu.
        /// </summary>
        public DesignNode AddContextMenu(DesignNode n)
        {
            if (n == null) throw new ArgumentNullException(nameof(n));
            if (ContextMenuOf(n) != null) throw new InvalidOperationException(n.Field + " has a context menu already");
            DesignNode menu = null, item = null;
            Edit("Added a context menu to " + n.Field, () =>
            {
                menu = new DesignNode { Field = Doc.NewFieldName("ContextMenu"), TypeName = "ContextMenu", Type = typeof(ContextMenu), Slot = DesignTypes.SlotOf(typeof(ContextMenu)) };
                Doc.Components.Add(menu);
                item = new DesignNode { Field = Doc.NewFieldName("MenuItem"), TypeName = "MenuItem", Type = typeof(MenuItem), Slot = DesignTypes.SlotOf(typeof(MenuItem)), Parent = menu };
                item.Set("Header", CSharpText.Quote(item.Field));
                menu.Children.Add(item);
                AddUsings(new[] { "AtlasPlot.Controls" });
                n.Set("ContextMenu", "this." + menu.Field);
                selected = item;
                others.Clear();
            });
            shownMenu = menu.Field;   // the preview shows it open: its item is selected
            DescribeSelected();
            if (SelectionChanged != null) SelectionChanged(this, EventArgs.Empty);
            return menu;
        }

        // the context menus of these nodes (and of what is in them) that no other node has: they go with them
        private List<DesignNode> MenusOnlyOf(IEnumerable<DesignNode> nodes)
        {
            var these = new HashSet<DesignNode>(nodes.SelectMany(t => t.SelfAndDescendants()));
            return these.Select(ContextMenuOf).Where(m => m != null && !these.Contains(m)).Distinct()
                .Where(m => !new[] { Doc.View }.Concat(Doc.Nodes).Any(o => !these.Contains(o) && ContextMenuOf(o) == m)).ToList();
        }

        #endregion

        /// <summary>Deletes nodes and what is in them (not the root nor the view), in one step of undo.</summary>
        public void Delete(IEnumerable<DesignNode> nodes)
        {
            List<DesignNode> tops = TopsOf(nodes);
            if (tops.Count == 0) return;
            DesignNode parent = tops[0].Parent;
            Edit("Deleted " + Names(tops), () =>
            {
                // a control's context menu, no other's, goes with it
                List<DesignNode> menus = MenusOnlyOf(tops);
                foreach (DesignNode node in tops.Concat(menus))
                {
                    if (node.Parent != null) node.Parent.Children.Remove(node);
                    else Doc.Components.Remove(node);
                }
                // statements of others that named them would not compile: they go too
                var gone = new HashSet<string>(tops.Concat(menus).SelectMany(t => t.SelfAndDescendants()).Select(n => n.Field));
                // a command deleted stays named by those that ran it: Problems lists them, to choose another command
                var goneCommands = new HashSet<string>(tops.Where(IsCommand).Select(t => t.Field));
                deletedCommands.UnionWith(goneCommands);
                foreach (DesignNode n in new[] { Doc.View }.Concat(Doc.Nodes))   // the view too (its ContextMenu)
                {
                    n.Properties.RemoveAll(p => gone.Any(g => Mentions(p.Code, g) && !(p.Name == "Command" && goneCommands.Contains(g))));
                    n.Extra.RemoveAll(x => gone.Any(g => Mentions(x, g)));
                }
                Doc.Extra.RemoveAll(x => gone.Any(g => Mentions(x, g)));
                selected = parent;
                others.Clear();
            });
            DescribeSelected();
            if (SelectionChanged != null) SelectionChanged(this, EventArgs.Empty);
        }

        // the nodes that are not in another of them (not the root nor the view), in the order of the file
        private List<DesignNode> TopsOf(IEnumerable<DesignNode> nodes)
        {
            var set = new HashSet<DesignNode>(nodes.Where(n => n != null && n != Doc.Root && n != Doc.View));
            return Doc.Nodes.Where(n => set.Contains(n) && !Ancestors(n).Any(set.Contains)).ToList();
        }

        private static IEnumerable<DesignNode> Ancestors(DesignNode n)
        {
            for (DesignNode p = n.Parent; p != null; p = p.Parent) yield return p;
        }

        private static string Names(List<DesignNode> nodes)
        {
            return nodes.Count == 1 ? nodes[0].Field : nodes.Count + " controls";
        }

        /// <summary>Moves nodes into <paramref name="parent"/> at <paramref name="index"/> (-1: at the end), in their order, in one step.</summary>
        public void Move(IEnumerable<DesignNode> nodes, DesignNode parent, int index = -1)
        {
            List<DesignNode> tops = TopsOf(nodes);
            if (tops.Count == 1) { Move(tops[0], parent, index); return; }
            if (tops.Count == 0 || parent == null) return;
            foreach (DesignNode node in tops)
                for (DesignNode p = parent; p != null; p = p.Parent) if (p == node) throw new InvalidOperationException("a control cannot go into itself");
            int coming = tops.Count(t => t.Parent != parent);
            if (coming > 0 && (!DesignTypes.IsCollection(parent.Slot) || tops.Any(t => t.Parent != parent && !DesignTypes.Accepts(parent, DesignTypes.KindOf(t), 0)))) throw new InvalidOperationException(parent.Field + " cannot hold " + Names(tops));
            Edit("Moved " + Names(tops), () =>
            {
                foreach (DesignNode node in tops)
                {
                    bool same = node.Parent == parent;
                    int old = node.Parent != null ? node.Parent.Children.IndexOf(node) : -1;
                    if (node.Parent != null) node.Parent.Children.Remove(node);
                    else Doc.Components.Remove(node);
                    if (same && old >= 0 && index > old) index--;
                    if (!same) node.Attached.RemoveAll(a => parent.Info == null || !parent.Info.ChildAttachedOwners.Contains(a.Owner));
                    node.Parent = parent;
                    if (index < 0 || index > parent.Children.Count) parent.Children.Add(node);
                    else parent.Children.Insert(index++, node);
                }
            });
        }

        #region Items

        // a statement on the items of a node: this.box.Items.Add(...), .AddRange(...), .Clear()
        private static System.Text.RegularExpressions.Regex ItemsStatement(string field)
        {
            return new System.Text.RegularExpressions.Regex(@"^\s*this\." + System.Text.RegularExpressions.Regex.Escape(field) + @"\.Items\.(Add|AddRange|Clear|Insert)\s*\(");
        }

        /// <summary>
        /// False when the items of a node are written with more than texts (icons, tags, a loop, a method): editing them
        /// in the designer writes them again as texts alone.
        /// </summary>
        public bool ItemsAreTexts(DesignNode node)
        {
            var statement = ItemsStatement(node.Field);
            const string text = @"(@?""(?:[^""\\]|\\.|"""")*"")";
            var simple = new[]
            {
                new System.Text.RegularExpressions.Regex(@"\.Items\.Add\(\s*" + text + @"\s*\)$"),
                new System.Text.RegularExpressions.Regex(@"\.Items\.Add\(\s*new\s+[\w.]*ListBoxItem\(\s*" + text + @"(\s*,\s*" + text + @")*\s*\)\s*\)$"),
                new System.Text.RegularExpressions.Regex(@"\.Items\.AddRange\(\s*new\s*(string)?\[\]\s*\{\s*(" + text + @"\s*,?\s*)*\}\s*\)$"),
                new System.Text.RegularExpressions.Regex(@"\.Items\.Clear\(\s*\)$"),
                // the rows of a tree: new TreeViewItem("a") { Items = { new TreeViewItem("b"), ... } }, as deep as they go
                new System.Text.RegularExpressions.Regex(@"^[^(]*\.Items\.Add\((\s*(new\s+[\w.]*TreeViewItem\(\s*" + text + @"\s*\)|\{|\}|Items\s*=|,))*\s*\)$"),
            };
            return node.Extra.Where(x => statement.IsMatch(x)).All(x => simple.Any(r => r.IsMatch(x.Trim().TrimEnd(';').Trim())));
        }

        /// <summary>
        /// Writes the items of a list (<see cref="ItemsDescription"/>) as <paramref name="texts"/>, in place of the
        /// statements that added them, at the same place in the file (before SelectedIndex): an AddRange of strings, or an
        /// Add of a row each.
        /// </summary>
        public void SetItems(DesignNode node, ItemsDescription items, IList<string> texts)
        {
            SetRows(node, items, texts.Select(t => new[] { t }).ToList());
        }

        /// <summary>
        /// Writes the rows of a list of columns: each its text and its values in the columns after the first
        /// (<c>Items.Add(new ListBoxItem("a", "1", "m"))</c>, empty values at the end left out), as <see cref="SetItems"/> does.
        /// </summary>
        public void SetRows(DesignNode node, ItemsDescription items, IList<string[]> rows)
        {
            SetRows(node, items, rows, null);
        }

        /// <summary>
        /// Writes the rows of a tree: <paramref name="rows"/> in the order they are shown, each with how deep it is (0: a row of
        /// the tree itself; one more than the row before at most), as <c>Items.Add(new TreeViewItem("a") { Items = { ... } })</c>.
        /// </summary>
        public void SetTree(DesignNode node, ItemsDescription items, IList<KeyValuePair<int, string>> rows)
        {
            if (node == null || items == null) return;
            // no row deeper than one under the row before it
            var even = new List<KeyValuePair<int, string>>();
            foreach (KeyValuePair<int, string> r in rows) even.Add(new KeyValuePair<int, string>(Math.Max(0, Math.Min(r.Key, even.Count == 0 ? 0 : even[even.Count - 1].Key + 1)), r.Value));
            rows = even;
            string type = items.ItemTypeCode ?? "TreeViewItem";
            int at = 0;
            Func<int, string> row = null;
            // a row and those under it (deeper than it, up to the next one as deep)
            row = depth =>
            {
                string text = "new " + type + "(" + CSharpText.Quote(rows[at].Value ?? "") + ")";
                at++;
                var inner = new List<string>();
                while (at < rows.Count && rows[at].Key > depth) inner.Add(row(depth + 1));
                return inner.Count == 0 ? text : text + " { Items = { " + string.Join(", ", inner) + " } }";
            };
            var made = new List<string>();
            while (at < rows.Count) made.Add("this." + node.Field + ".Items.Add(" + row(0) + ")");
            SetRows(node, items, rows.Select(r => new[] { r.Value }).ToList(), made);
        }

        private void SetRows(DesignNode node, ItemsDescription items, IList<string[]> rows, List<string> written)
        {
            if (node == null || items == null) return;
            List<string> texts = rows.Select(r => r.Length > 0 ? r[0] ?? "" : "").ToList();
            var statement = ItemsStatement(node.Field);
            Edit(node.Field + ": " + texts.Count + (texts.Count == 1 ? " item" : " items"), () =>
            {
                List<string> old = node.Extra.Where(x => statement.IsMatch(x)).ToList();
                int at = int.MaxValue;
                foreach (string x in old)
                {
                    int o;
                    if (node.ExtraOrder.TryGetValue(x, out o)) at = Math.Min(at, o);
                    node.Extra.Remove(x);
                    node.ExtraOrder.Remove(x);
                }
                // items given to the constructor (new ComboBox("a", "b")) move to the statements
                if (items.Kind == "Strings" && System.Text.RegularExpressions.Regex.IsMatch(node.ConstructorArguments, @"^\s*(@?""(?:[^""\\]|\\.|"""")*""\s*,?\s*)+$")) node.ConstructorArguments = "";
                var made = new List<string>();
                if (written != null) made.AddRange(written);
                else if (items.Kind == "Strings" && texts.Count > 0)
                    made.Add("this." + node.Field + ".Items.AddRange(new[] { " + string.Join(", ", texts.Select(CSharpText.Quote)) + " })");
                else if (items.Kind == "ViewItems")
                    foreach (string[] r in rows)
                    {
                        List<string> cells = r.Select(c => c ?? "").ToList();
                        if (cells.Count == 0) cells.Add("");
                        while (cells.Count > 1 && cells[cells.Count - 1].Length == 0) cells.RemoveAt(cells.Count - 1);
                        made.Add("this." + node.Field + ".Items.Add(new " + (items.ItemTypeCode ?? "ListBoxItem") + "(" + string.Join(", ", cells.Select(CSharpText.Quote)) + "))");
                    }
                if (made.Count == 0) return;
                // where they were; else before what picks an item (SelectedIndex), else at the end
                if (at == int.MaxValue)
                {
                    DesignProperty pick = node.Properties.FirstOrDefault(p => p.Name == "SelectedIndex" || p.Name == "SelectedItem");
                    at = pick != null ? pick.Order : node.NextOrder();
                }
                foreach (DesignProperty p in node.Properties) if (p.Order >= at) p.Order += made.Count;
                foreach (string k in node.ExtraOrder.Keys.ToList()) if (node.ExtraOrder[k] >= at) node.ExtraOrder[k] += made.Count;
                foreach (string m in made)
                {
                    node.Extra.Add(m);
                    node.ExtraOrder[m] = at++;
                }
            });
        }

        #endregion

        #region Columns

        /// <summary>True for a list, a tree or a grid: a node whose columns <see cref="SetColumns"/> writes.</summary>
        public static bool HasColumns(DesignNode node)
        {
            string t = node == null ? null : node.Info != null ? node.Info.TypeName : node.TypeName;
            if (t == null) return false;
            t = t.Substring(t.LastIndexOf('.') + 1);
            return t == "ListBox" || t == "TreeView" || t == "DataGrid";
        }

        /// <summary>The columns written for <paramref name="node"/>, in order; those written otherwise are left out (see <see cref="ColumnsAreSimple"/>).</summary>
        public List<ColumnSpec> ColumnsOf(DesignNode node)
        {
            var statement = ColumnSpec.Statement(node.Field);
            return node.Extra.Where(x => statement.IsMatch(x)).OrderBy(x => { int o; return node.ExtraOrder.TryGetValue(x, out o) ? o : int.MaxValue; })
                .Select(ColumnSpec.Read).Where(c => c != null).ToList();
        }

        /// <summary>False when the columns of a node are written with more than the designer reads: editing them writes them again.</summary>
        public bool ColumnsAreSimple(DesignNode node)
        {
            var statement = ColumnSpec.Statement(node.Field);
            return node.Extra.Where(x => statement.IsMatch(x)).All(x => ColumnSpec.Read(x) != null) && (node.ConstructorArguments ?? "").Trim().Length == 0;
        }

        /// <summary>Writes the columns of a list, a tree or a grid, in place of the statements that added them (else before its items).</summary>
        public void SetColumns(DesignNode node, IList<ColumnSpec> columns)
        {
            if (node == null || columns == null) return;
            var statement = ColumnSpec.Statement(node.Field);
            Edit(node.Field + ": " + columns.Count + (columns.Count == 1 ? " column" : " columns"), () =>
            {
                List<string> old = node.Extra.Where(x => statement.IsMatch(x)).ToList();
                int at = int.MaxValue;
                foreach (string x in old)
                {
                    int o;
                    if (node.ExtraOrder.TryGetValue(x, out o)) at = Math.Min(at, o);
                    node.Extra.Remove(x);
                    node.ExtraOrder.Remove(x);
                }
                if ((node.ConstructorArguments ?? "").Trim().Length > 0 && node.ConstructorArguments.Contains("DataGridColumn")) node.ConstructorArguments = "";
                List<string> made = columns.Select(c => c.Write(node.Field)).ToList();
                if (made.Count == 0) return;
                // where they were; else before the items, else at the end
                if (at == int.MaxValue)
                {
                    var items = ItemsStatement(node.Field);
                    foreach (string x in node.Extra.Where(x => items.IsMatch(x)))
                    {
                        int o;
                        if (node.ExtraOrder.TryGetValue(x, out o)) at = Math.Min(at, o);
                    }
                    if (at == int.MaxValue) at = node.NextOrder();
                }
                foreach (DesignProperty p in node.Properties) if (p.Order >= at) p.Order += made.Count;
                foreach (string k in node.ExtraOrder.Keys.ToList()) if (node.ExtraOrder[k] >= at) node.ExtraOrder[k] += made.Count;
                foreach (string m in made)
                {
                    node.Extra.Add(m);
                    node.ExtraOrder[m] = at++;
                }
            });
        }

        /// <summary>The width of one column (its index among those written), as a drag of its line on the page writes it.</summary>
        public void SetColumnWidth(DesignNode node, int column, float width)
        {
            List<ColumnSpec> columns = ColumnsOf(node);
            if (column < 0 || column >= columns.Count) throw new ArgumentOutOfRangeException("column");
            columns[column].Width = (float)Math.Round(Math.Max(columns[column].MinWidth, width));
            SetColumns(node, columns);
        }

        #endregion

        #region Copy and paste

        private const string ClipboardMark = "// AtlasPlot.Designer: controls copied";

        /// <summary>What was copied last, when the window has no clipboard of the system.</summary>
        public string Clipboard { get; set; }

        /// <summary>
        /// The code of <paramref name="nodes"/> and what is in them, as a designer file of their own (so it can be pasted in
        /// this view, another view or another designer): their properties, panel values, events and statements; what names
        /// a control not copied is left out. Null when there is nothing to copy (the view, the root).
        /// </summary>
        public string Copy(IEnumerable<DesignNode> nodes)
        {
            List<DesignNode> tops = TopsOf(nodes);
            if (tops.Count == 0) return null;
            // their context menus go with them, as components of the copy
            var menuFields = new HashSet<string>(tops.SelectMany(t => t.SelfAndDescendants()).Select(ContextMenuOf).Where(m => m != null && !tops.Contains(m)).Select(m => m.Field));
            DesignDocument copy = DesignerFile.Read(DesignerFile.Write(Doc));   // a copy to cut from
            var holder = new DesignNode { Field = "copied", TypeName = "StackPanel", Slot = "Children" };
            foreach (DesignNode top in tops)
            {
                DesignNode n = copy.Find(top.Field);
                if (n == null) continue;
                if (n.Parent != null) n.Parent.Children.Remove(n); else copy.Components.Remove(n);
                n.Parent = holder;
                holder.Children.Add(n);
            }
            copy.Root = holder;
            copy.Components.RemoveAll(c => !menuFields.Contains(c.Field));
            copy.Extra.Clear();
            copy.View.Properties.Clear();
            copy.View.Events.Clear();
            copy.View.Extra.Clear();
            var kept = new HashSet<string>(holder.SelfAndDescendants().Concat(copy.Components.SelectMany(c => c.SelfAndDescendants())).Select(n => n.Field));
            var all = new HashSet<string>(Doc.Nodes.Select(n => n.Field));
            all.ExceptWith(kept);
            var commands = new HashSet<string>(Commands().Select(c => "this." + c.Field));   // kept: pasted here, they still run them
            foreach (DesignNode n in holder.SelfAndDescendants().Skip(1).Concat(copy.Components.SelectMany(c => c.SelfAndDescendants())))
            {
                n.Properties.RemoveAll(p => all.Any(f => Mentions(p.Code, f)) && !(p.Name == "Command" && commands.Contains(p.Code)));
                foreach (string x in n.Extra.Where(x => all.Any(f => Mentions(x, f))).ToList()) { n.Extra.Remove(x); n.ExtraOrder.Remove(x); }
            }
            string text = ClipboardMark + "\r\n" + DesignerFile.Write(copy);
            Clipboard = text;
            Status = "Copied " + Names(tops);
            return text;
        }

        /// <summary>True when <paramref name="text"/> is controls copied by the designer.</summary>
        public static bool IsCopied(string text) { return text != null && text.StartsWith(ClipboardMark, StringComparison.Ordinal); }

        /// <summary>
        /// Pastes controls copied (<see cref="Copy"/>) into <paramref name="target"/> at <paramref name="index"/> (-1: at the
        /// end), or into the first panel above it that can hold them. A name taken here becomes a new one (button1 →
        /// button2), in the code that names it too; handlers are kept in the same view, left out in another. The controls
        /// pasted are selected and returned.
        /// </summary>
        public List<DesignNode> Paste(string text, DesignNode target, int index = -1)
        {
            if (!IsCopied(text)) throw new InvalidOperationException("nothing the designer copied to paste");
            DesignDocument frag = DesignerFile.Read(text.Substring(ClipboardMark.Length).TrimStart('\r', '\n'));
            List<DesignNode> pasted = frag.Root != null ? frag.Root.Children.ToList() : new List<DesignNode>();
            if (pasted.Count == 0) return pasted;
            string kind = KindOfTypeName(pasted[0].TypeName);
            if (kind == "ContextMenu") return PasteComponents(frag, pasted);   // menus copied alone: components again
            while (target != null && !(DesignTypes.Accepts(target, kind, target.Children.Count + pasted.Count - 1) || (DesignTypes.Accepts(target, kind, 0) && target.Children.Count == 0 && pasted.Count == 1))) target = target.Parent;
            if (target == null) throw new InvalidOperationException("no panel here can hold " + Names(pasted));
            DesignNode into = target;
            bool sameView = frag.ClassName == Doc.ClassName && frag.Namespace == Doc.Namespace;
            Edit("Pasted " + Names(pasted), () =>
            {
                // new names where they are taken, in two passes so button1 → button2 and button2 → button3 do not meet
                var taken = new HashSet<string>(Doc.Nodes.Select(n => n.Field));
                List<DesignNode> coming = pasted.Concat(frag.Components).SelectMany(p => p.SelfAndDescendants()).ToList();
                var names = new Dictionary<string, string>();
                foreach (DesignNode n in coming)
                {
                    string name = n.Field;
                    if (taken.Contains(name)) name = FreeName(n.TypeName, taken);
                    taken.Add(name);
                    names[n.Field] = name;
                }
                int k = 0;
                var temp = names.Keys.ToDictionary(old => old, old => "__pasted" + (k++) + "__");
                foreach (KeyValuePair<string, string> kv in temp) foreach (DesignNode n in coming) RenameIn(n, kv.Key, kv.Value);
                foreach (KeyValuePair<string, string> kv in temp) foreach (DesignNode n in coming) RenameIn(n, kv.Value, names[kv.Key]);
                foreach (DesignNode n in coming)
                {
                    n.Field = names[n.Field];
                    if (!sameView) n.Events.Clear();   // the handlers are methods of the other view
                }
                foreach (string u in frag.Usings) if (!Doc.Usings.Contains(u)) Doc.Usings.Add(u);
                Doc.Components.AddRange(frag.Components);   // their context menus
                foreach (DesignNode p in pasted)
                {
                    if (into.Info != null) p.Attached.RemoveAll(a => !into.Info.ChildAttachedOwners.Contains(a.Owner));
                    p.Parent = into;
                    if (index < 0 || index > into.Children.Count) into.Children.Add(p);
                    else into.Children.Insert(index++, p);
                }
                selected = pasted[0];
                others.Clear();
                others.AddRange(pasted.Skip(1));
            });
            DescribeSelected();
            if (SelectionChanged != null) SelectionChanged(this, EventArgs.Empty);
            return pasted;
        }

        // context menus copied alone (from the outline): pasted as components, under new names where theirs are taken
        private List<DesignNode> PasteComponents(DesignDocument frag, List<DesignNode> pasted)
        {
            Edit("Pasted " + Names(pasted), () =>
            {
                var taken = new HashSet<string>(Doc.Nodes.Select(n => n.Field));
                List<DesignNode> coming = pasted.SelectMany(p => p.SelfAndDescendants()).ToList();
                var names = new Dictionary<string, string>();
                foreach (DesignNode n in coming)
                {
                    string name = taken.Contains(n.Field) ? FreeName(n.TypeName, taken) : n.Field;
                    taken.Add(name);
                    names[n.Field] = name;
                }
                foreach (DesignNode n in coming) n.Field = names[n.Field];
                foreach (string u in frag.Usings) if (!Doc.Usings.Contains(u)) Doc.Usings.Add(u);
                foreach (DesignNode p in pasted) { p.Parent = null; Doc.Components.Add(p); }
                selected = pasted[0];
                others.Clear();
                others.AddRange(pasted.Skip(1));
            });
            DescribeSelected();
            if (SelectionChanged != null) SelectionChanged(this, EventArgs.Empty);
            return pasted;
        }

        /// <summary>Copies the nodes and pastes them after the last of them, in the same panel.</summary>
        public List<DesignNode> Duplicate(IEnumerable<DesignNode> nodes)
        {
            List<DesignNode> tops = TopsOf(nodes);
            if (tops.Count == 0) return new List<DesignNode>();
            DesignNode last = tops[tops.Count - 1];
            string keep = Clipboard;
            string text = Copy(tops);
            Clipboard = keep;   // a duplicate leaves the clipboard as it was
            DesignNode parent = last.Parent;
            int index = parent != null ? parent.Children.IndexOf(last) + 1 : -1;
            return Paste(text, parent ?? Doc.Root, index);
        }

        // what a node of a type named in the file is (a control, or a part of a ribbon or a menu)
        private string KindOfTypeName(string typeName)
        {
            Type t = Doc.Resolver().Resolve(typeName);
            return DesignTypes.KindOf(t) ?? "Element";
        }

        private static string FreeName(string typeName, HashSet<string> taken)
        {
            string bare = typeName.Substring(typeName.LastIndexOf('.') + 1);
            int generic = bare.IndexOf('<');
            if (generic > 0) bare = bare.Substring(0, generic);
            string stem = bare.Length == 0 ? "control" : char.ToLowerInvariant(bare[0]) + bare.Substring(1);
            for (int i = 1; ; i++) if (!taken.Contains(stem + i)) return stem + i;
        }

        // a field renamed in the code of a node: its properties and statements
        private static void RenameIn(DesignNode n, string old, string name)
        {
            foreach (DesignProperty p in n.Properties) p.Code = CSharpText.RenameIdentifier(p.Code, old, name);
            foreach (DesignAttached a in n.Attached) a.Code = CSharpText.RenameIdentifier(a.Code, old, name);
            for (int i = 0; i < n.Extra.Count; i++)
            {
                string was = n.Extra[i], now = CSharpText.RenameIdentifier(was, old, name);
                if (now == was) continue;
                n.Extra[i] = now;
                int order;
                if (n.ExtraOrder.TryGetValue(was, out order)) { n.ExtraOrder.Remove(was); n.ExtraOrder[now] = order; }
            }
        }

        #endregion

        private static bool Mentions(string code, string field)
        {
            return CSharpText.RenameIdentifier(code, field, field + "\u0001") != code;
        }

        /// <summary>The description of a property of a node, by the preview (null if it has none).</summary>
        public PropertyDescription Describe(DesignNode node, string property)
        {
            PreviewResult d = Host.Describe(node.Field, FilePath);
            return d.Properties.FirstOrDefault(p => p.Name == property);
        }

        /// <summary>
        /// Sets a property of a node to a value of AtlasPlot or of .NET (a number, a margin, a color): written as code, or
        /// removed when it is the default. False when the node has no such property or the value cannot be written as code.
        /// </summary>
        public bool SetValue(DesignNode node, string property, object value)
        {
            PropertyDescription p = Describe(node, property);
            if (p == null) { Status = node.Field + " has no property " + property + " the designer sets"; return false; }
            TypeResolver names = Names();
            string code = value == null ? "null" : CodeValues.ToCode(value, value.GetType(), names);
            if (code == null) { Status = property + " is not written: the designer cannot write a " + value.GetType().Name + " as code"; return false; }
            SetProperty(node, p, code, names.Added.ToArray());
            return true;
        }

        /// <summary>Sets a property from the code an editor of the inspector made: removed when it is the default.</summary>
        public void SetProperty(DesignNode node, PropertyDescription p, string code, IEnumerable<string> usings = null)
        {
            bool isDefault = code == p.DefaultCode;
            if (isDefault && node.Get(p.Name) == null) return;
            if (!isDefault && node.Get(p.Name) == code) return;   // the code it has already (an editor closed with OK, unchanged): no edit
            Edit(node.Field + "." + p.Name + (isDefault ? " back to its default" : " = " + code), () =>
            {
                node.Set(p.Name, isDefault ? null : code);
                if (!isDefault) { AddUsings(p.Usings); AddUsings(usings); }
            });
        }

        /// <summary>Sets the code of a property as written by the user (null removes it).</summary>
        public void SetCode(DesignNode node, string property, string code, string what = null)
        {
            Edit(what ?? node.Field + "." + property + (code == null ? " removed" : " = " + code), () => node.Set(property, code));
        }

        /// <summary>Sets a value the panel keeps for a node (Grid.Row, DockPanel.Dock) as code; null or the default removes it.</summary>
        public void SetAttached(DesignNode node, string owner, string name, string code, string defaultCode = null)
        {
            bool isDefault = code == null || code == defaultCode || (defaultCode == null && code == "0" && (name == "Row" || name == "Column"));
            Edit(node.Field + "." + name + " = " + (isDefault ? "default" : code), () => node.SetAttached(owner, name, isDefault ? null : code));
        }

        /// <summary>Sets a value the panel keeps for a node, as the preview describes it.</summary>
        public void SetAttached(DesignNode node, AttachedDescription a, string code)
        {
            SetAttached(node, a.Owner, a.Name, code, a.DefaultCode);
        }

        /// <summary>
        /// Sets the handler of an event (null or "" removes it). A new handler gets an empty method in the code-behind,
        /// made first if missing. Returns the line of the method added, or 0.
        /// </summary>
        public int SetHandler(DesignNode node, string eventName, string handler)
        {
            handler = string.IsNullOrWhiteSpace(handler) ? null : handler.Trim();
            if (handler != null && !CSharpText.IsIdentifier(handler)) throw new ArgumentException(handler + " is not a name of a method");
            EventDescription e = Host.Describe(node.Field, FilePath).Events.FirstOrDefault(x => x.Name == eventName);
            if (handler != null && e == null) throw new ArgumentException(node.Field + " has no event " + eventName);
            int line = 0;
            Edit(node.Field + "." + eventName + (handler == null ? " has no handler" : " → " + handler), () =>
            {
                node.Events.RemoveAll(x => x.Name == eventName);
                if (handler == null) return;
                node.Events.Add(new DesignEvent { Name = eventName, Handler = handler });
                Behind.CreateIfMissing(Doc);
                if (Project != null) Project.AddCompile(Behind.Path);
                line = Behind.AddHandler(Doc.ClassName, handler, e.HandlerParameters);
                if (line > 0) line += Behind.AddUsings(e.Usings);
            });
            if (line > 0) Status = "Added " + handler + " to " + Path.GetFileName(Behind.Path) + " (line " + line + ")";
            if (handler != null) RaiseHandlerReady(handler, line > 0 ? line : Behind.LineOf(handler));
            return line;
        }

        /// <summary>
        /// Goes to the handler of an event of <paramref name="node"/> in the code-behind (raises <see cref="HandlerReady"/>);
        /// false when the event has no handler.
        /// </summary>
        public bool GoToHandler(DesignNode node, string eventName)
        {
            DesignEvent had = node.Events.FirstOrDefault(x => x.Name == eventName);
            if (had == null || Behind == null) return false;
            int line = Behind.LineOf(had.Handler);
            Status = node.Field + "." + eventName + " → " + had.Handler + " in " + Path.GetFileName(Behind.Path) + (line > 0 ? " (line " + line + ")" : "");
            RaiseHandlerReady(had.Handler, line);
            return true;
        }

        private void RaiseHandlerReady(string handler, int line)
        {
            if (HandlerReady != null) HandlerReady(this, new HandlerReadyEventArgs(Behind.Path, handler, line));
        }

        /// <summary>The name a new handler of an event gets: button1_Click.</summary>
        public static string HandlerName(DesignNode node, string eventName) { return (node.Field == "this" ? "View" : node.Field) + "_" + eventName; }

        /// <summary>Renames the field of a node, in the designer file and in the code-behind.</summary>
        public void Rename(DesignNode node, string name)
        {
            if (node == Doc.View) throw new ArgumentException("the view is renamed with its class, in Visual Studio");
            name = (name ?? "").Trim();
            if (name == node.Field) return;
            if (!CSharpText.IsIdentifier(name)) throw new ArgumentException(name + " is not a name for a field");
            if (Doc.Find(name) != null) throw new ArgumentException("there is already a " + name);
            string old = node.Field;
            Edit("Renamed " + old + " to " + name, () =>
            {
                foreach (DesignNode n in new[] { Doc.View }.Concat(Doc.Nodes))   // the view too (its ContextMenu)
                {
                    foreach (DesignProperty p in n.Properties) p.Code = CSharpText.RenameIdentifier(p.Code, old, name);
                    n.ConstructorArguments = CSharpText.RenameIdentifier(n.ConstructorArguments ?? "", old, name);   // new ViewCube(this.axes3D1)
                    for (int i = 0; i < n.Extra.Count; i++)
                    {
                        string was = n.Extra[i], now = CSharpText.RenameIdentifier(was, old, name);
                        if (now == was) continue;
                        n.Extra[i] = now;
                        int order;
                        if (n.ExtraOrder.TryGetValue(was, out order)) { n.ExtraOrder.Remove(was); n.ExtraOrder[now] = order; }
                    }
                }
                for (int i = 0; i < Doc.Extra.Count; i++) Doc.Extra[i] = CSharpText.RenameIdentifier(Doc.Extra[i], old, name);
                node.Field = name;
                if (Doc.Locked.Remove(old)) Doc.Locked.Add(name);
                Behind.Rename(old, name);
            }, old, name);
        }

        /// <summary>Sets the size the view is shown at.</summary>
        public void SetDesignSize(int width, int height)
        {
            width = Math.Max(100, Math.Min(8000, width));
            height = Math.Max(100, Math.Min(8000, height));
            if (width == Doc.DesignWidth && height == Doc.DesignHeight) return;
            Edit("Design size " + width + " x " + height, () => { Doc.DesignWidth = width; Doc.DesignHeight = height; });
        }

        /// <summary>
        /// Resizes a control as the handles of the page did, in one step of undo: <paramref name="width"/> and
        /// <paramref name="height"/> in pixels of the view (NaN: back to its size from its content; null: not changed), and in
        /// a grid its cell and spans (null: not changed; 0 for a row or column and 1 for a span are not written).
        /// </summary>
        public void Resize(DesignNode node, float? width, float? height, int? column = null, int? row = null, int? columnSpan = null, int? rowSpan = null, string grid = "Grid",
            double? canvasLeft = null, double? canvasTop = null, double? canvasRight = null, double? canvasBottom = null, string canvas = "Canvas")
        {
            if (node == null || node == Doc.View) return;
            Func<float, string> size = v => float.IsNaN(v) ? null : CodeValues.ToCode((float)Math.Round(Math.Max(1, v)), typeof(float), null);
            Func<int, int, string> cell = (v, none) => v == none ? null : v.ToString(System.Globalization.CultureInfo.InvariantCulture);
            var parts = new List<string>();
            if (width.HasValue) parts.Add(float.IsNaN(width.Value) ? "auto width" : "width " + Math.Round(width.Value));
            if (height.HasValue) parts.Add(float.IsNaN(height.Value) ? "auto height" : "height " + Math.Round(height.Value));
            if (column.HasValue || columnSpan.HasValue) parts.Add("columns");
            if (row.HasValue || rowSpan.HasValue) parts.Add("rows");
            if (canvasLeft.HasValue || canvasTop.HasValue || canvasRight.HasValue || canvasBottom.HasValue) parts.Add("place");
            if (parts.Count == 0) return;
            Edit(node.Field + ": " + string.Join(", ", parts), () =>
            {
                if (width.HasValue) node.Set("Width", size(width.Value));
                if (height.HasValue) node.Set("Height", size(height.Value));
                if (column.HasValue) node.SetAttached(grid, "Column", cell(Math.Max(0, column.Value), 0));
                if (row.HasValue) node.SetAttached(grid, "Row", cell(Math.Max(0, row.Value), 0));
                if (columnSpan.HasValue) node.SetAttached(grid, "ColumnSpan", cell(Math.Max(1, columnSpan.Value), 1));
                if (rowSpan.HasValue) node.SetAttached(grid, "RowSpan", cell(Math.Max(1, rowSpan.Value), 1));
                SetCanvas(node, canvas, canvasLeft, canvasTop, canvasRight, canvasBottom);
            });
        }

        /// <summary>
        /// Places a control of a canvas, in one step: its distances to the left, top, right and bottom edges of the canvas
        /// (null: not changed; NaN: not held by that edge), in pixels of the view.
        /// </summary>
        public void PlaceInCanvas(DesignNode node, double? left, double? top, double? right, double? bottom)
        {
            if (node == null || node.Parent == null) return;
            string canvas = CanvasName(node.Parent);
            Edit(node.Field + ": placed", () => SetCanvas(node, canvas, left, top, right, bottom));
        }

        /// <summary>
        /// Lines up controls with the first of them (<see cref="Selected"/> when it is one of them): "Left", "Center",
        /// "Right", "Top", "Middle" or "Bottom". In a canvas they move there; in another panel they take that alignment
        /// (HorizontalAlignment, VerticalAlignment). One step of undo.
        /// </summary>
        public void Align(IList<DesignNode> nodes, string how)
        {
            List<DesignNode> list = Formatted(nodes);
            if (list.Count < 2) throw new InvalidOperationException("select two controls or more to line them up");
            DesignNode first = list[0];
            bool across = how == "Left" || how == "Center" || how == "Right";
            Func<NodeInfo, double> at = i => how == "Left" ? i.Left : how == "Right" ? i.Right : how == "Center" ? (i.Left + i.Right) / 2
                : how == "Top" ? i.Top : how == "Bottom" ? i.Bottom : (i.Top + i.Bottom) / 2;
            double target = at(first.Info);
            Edit("Lined up " + list.Count + " controls: " + how.ToLowerInvariant(), () =>
            {
                foreach (DesignNode n in list.Skip(1))
                {
                    string canvas = CanvasName(n.Parent);
                    if (canvas != null && n.Parent.Info != null)
                    {
                        NodeInfo i = n.Info, p = n.Parent.Info;
                        double shift = target - at(i);
                        if (across) SetCanvasEdges(n, canvas, true, i.Left + shift - p.Left, p.Right - (i.Right + shift));
                        else SetCanvasEdges(n, canvas, false, i.Top + shift - p.Top, p.Bottom - (i.Bottom + shift));
                    }
                    else if (across) n.Set("HorizontalAlignment", how == "Left" ? "HorizontalAlignment.Left" : how == "Right" ? "HorizontalAlignment.Right" : "HorizontalAlignment.Center");
                    else n.Set("VerticalAlignment", how == "Top" ? "VerticalAlignment.Top" : how == "Bottom" ? "VerticalAlignment.Bottom" : "VerticalAlignment.Center");
                }
            });
        }

        /// <summary>Gives controls the width, the height or both of the first of them (<see cref="Selected"/> when it is one of them), as drawn.</summary>
        public void SameSize(IList<DesignNode> nodes, bool width, bool height)
        {
            List<DesignNode> list = Formatted(nodes);
            if (list.Count < 2) throw new InvalidOperationException("select two controls or more to give them one size");
            NodeInfo f = list[0].Info;
            string w = CodeValues.ToCode((float)Math.Round(f.Right - f.Left), typeof(float), null), h = CodeValues.ToCode((float)Math.Round(f.Bottom - f.Top), typeof(float), null);
            Edit("Gave " + list.Count + " controls the " + (width && height ? "size" : width ? "width" : "height") + " of " + list[0].Field, () =>
            {
                foreach (DesignNode n in list.Skip(1))
                {
                    if (width) n.Set("Width", w);
                    if (height) n.Set("Height", h);
                }
            });
        }

        /// <summary>Spaces three controls or more of a canvas evenly, left to right (or top to bottom): the first and the last stay.</summary>
        public void SpaceEvenly(IList<DesignNode> nodes, bool across)
        {
            List<DesignNode> list = Formatted(nodes);
            if (list.Count < 3 || list.Any(n => CanvasName(n.Parent) == null || n.Parent != list[0].Parent)) throw new InvalidOperationException("select three controls or more of one canvas to space them");
            string canvas = CanvasName(list[0].Parent);
            NodeInfo p = list[0].Parent.Info;
            List<DesignNode> order = list.OrderBy(n => across ? n.Info.Left : n.Info.Top).ToList();
            Func<NodeInfo, double> size = i => across ? i.Right - i.Left : i.Bottom - i.Top;
            double start = across ? order[0].Info.Left : order[0].Info.Top, end = across ? order[order.Count - 1].Info.Right : order[order.Count - 1].Info.Bottom;
            double gap = (end - start - order.Sum(n => size(n.Info))) / (order.Count - 1);
            Edit("Spaced " + order.Count + " controls " + (across ? "across" : "down"), () =>
            {
                double next = start + size(order[0].Info) + gap;
                foreach (DesignNode n in order.Skip(1).Take(order.Count - 2))
                {
                    double s = size(n.Info);
                    if (across) SetCanvasEdges(n, canvas, true, next - p.Left, p.Right - (next + s));
                    else SetCanvasEdges(n, canvas, false, next - p.Top, p.Bottom - (next + s));
                    next += s + gap;
                }
            });
        }

        // the controls to format: drawn, not the view, the one selected first
        private List<DesignNode> Formatted(IList<DesignNode> nodes)
        {
            List<DesignNode> list = (nodes ?? new DesignNode[0]).Where(n => n != null && n != Doc.View && n.Info != null && n.Info.Shown).Distinct().ToList();
            if (selected != null && list.Remove(selected)) list.Insert(0, selected);
            return list;
        }

        // a control of a canvas at a new place in one direction: by the edge it is held by (the left or top when none)
        private static void SetCanvasEdges(DesignNode n, string canvas, bool across, double fromStart, double fromEnd)
        {
            string start = across ? "Left" : "Top", end = across ? "Right" : "Bottom";
            bool byStart = n.GetAttached(start) != null || n.GetAttached(end) == null;
            bool byEnd = n.GetAttached(end) != null;
            if (byStart) SetCanvas(n, canvas, across ? (double?)fromStart : null, across ? null : (double?)fromStart, null, null);
            if (byEnd) SetCanvas(n, canvas, null, null, across ? (double?)fromEnd : null, across ? null : (double?)fromEnd);
        }

        /// <summary>True when a control is locked: the mouse selects it but does not move nor size it.</summary>
        public bool IsLocked(DesignNode node) { return node != null && Doc != null && Doc.Locked.Contains(node.Field); }

        /// <summary>Locks controls on the page (or unlocks them), in one step of undo.</summary>
        public void SetLocked(IEnumerable<DesignNode> nodes, bool locked)
        {
            List<DesignNode> list = nodes.Where(n => n != null && n != Doc.View && IsLocked(n) != locked).ToList();
            if (list.Count == 0) return;
            Edit((locked ? "Locked " : "Unlocked ") + Names(list), () =>
            {
                foreach (DesignNode n in list)
                {
                    if (locked) Doc.Locked.Add(n.Field);
                    else Doc.Locked.Remove(n.Field);
                }
            });
        }

        /// <summary>
        /// Makes a view of controls of one panel: a new view at <paramref name="path"/> holds them (one panel alone becomes
        /// its root, several go in a grid), their handlers are copied to its code-behind (the old methods stay where they
        /// are: the code of the user is never taken away), and an instance of it takes their place. Returns what to look at
        /// by hand: names the old code-behind or other controls still use.
        /// </summary>
        public List<string> ExtractView(IList<DesignNode> nodes, string path)
        {
            List<DesignNode> tops = TopsOf(nodes);
            if (tops.Count == 0) throw new InvalidOperationException("select the controls to make a view of");
            DesignNode parent = tops[0].Parent;
            if (parent == null || tops.Any(t => t.Parent != parent)) throw new InvalidOperationException("the controls are not in one panel");
            path = Path.GetFullPath(CodeBehind.DesignerPathOf(path));
            if (File.Exists(path)) throw new InvalidOperationException(Path.GetFileName(path) + " is already there");
            var report = new List<string>();
            var moved = new HashSet<string>(tops.SelectMany(t => t.SelfAndDescendants()).Select(n => n.Field));
            // what stays and still names them
            foreach (DesignNode n in Doc.Nodes.Where(n => !moved.Contains(n.Field)))
                foreach (string f in moved)
                    if (n.Properties.Any(p => Mentions(p.Code, f)) || n.Extra.Any(x => Mentions(x, f))) report.Add(n.Field + " names " + f + ", which moved: change it by hand");
            string behindText = ReadBehind();
            if (behindText != null)
                foreach (string f in moved.Where(f => Mentions(behindText, f)).OrderBy(f => f, StringComparer.Ordinal))
                    report.Add(Path.GetFileName(Behind.Path) + " uses " + f + ", which moved to the new view");

            string made = CreateView(path);
            var created = new List<string> { made, new CodeBehind(made).Path };
            try
            {
                DesignDocument view = DesignerFile.Read(File.ReadAllText(made));
                foreach (string u in Doc.Usings) if (!view.Usings.Contains(u)) view.Usings.Add(u);
                DesignNode root;
                DesignDocument source = DesignerFile.Read(DesignerFile.Write(Doc));
                List<DesignNode> parts = tops.Select(t => source.Find(t.Field)).ToList();
                bool panel = parts.Count == 1 && DesignTypes.IsCollection(parts[0].Slot);
                if (panel) root = parts[0];
                else
                {
                    root = view.Root;
                    root.Children.Clear();
                    foreach (DesignNode p in parts) { p.Parent = root; root.Children.Add(p); }
                }
                foreach (DesignNode p in parts) { p.Attached.Clear(); if (p.Parent != root) p.Parent = null; }
                root.Parent = null;
                view.Root = root;
                // their context menus go with them (copied when a control that stays has one of them too)
                List<DesignNode> menus = tops.SelectMany(t => t.SelfAndDescendants()).Select(ContextMenuOf).Where(m => m != null).Distinct().ToList();
                foreach (DesignNode m in menus)
                {
                    DesignNode copy = source.Find(m.Field);
                    source.Components.Remove(copy);
                    copy.Parent = null;
                    view.Components.Add(copy);
                }
                // the size of the view: of the controls as drawn
                var shown = tops.Where(t => t.Info != null && t.Info.Shown).Select(t => t.Info).ToList();
                if (shown.Count > 0)
                {
                    view.DesignWidth = Math.Max(40, (int)Math.Ceiling(shown.Max(i => i.Right) - shown.Min(i => i.Left)));
                    view.DesignHeight = Math.Max(20, (int)Math.Ceiling(shown.Max(i => i.Bottom) - shown.Min(i => i.Top)));
                }
                foreach (string f in moved.Where(f => Doc.Locked.Contains(f))) view.Locked.Add(f);
                string madeText = DesignerFile.Write(view);
                TextFile.Retry(made, () => File.WriteAllText(made, madeText, new UTF8Encoding(true)));
                // the handlers: copied to the new code-behind
                var methods = new List<string>();
                foreach (string handler in view.Nodes.SelectMany(n => n.Events).Select(e => e.Handler).Distinct())
                {
                    string m = Behind != null ? Behind.MethodText(handler) : null;
                    if (m != null) methods.Add(m);
                    else report.Add(handler + " is not in " + (Behind != null ? Path.GetFileName(Behind.Path) : "the code-behind") + ": write it in the new view");
                }
                if (methods.Count > 0)
                {
                    var newBehind = Guarded(new CodeBehind(made));
                    newBehind.AddMembers(view.ClassName, methods);
                    report.Add(methods.Count + " handlers copied to " + Path.GetFileName(newBehind.Path) + "; the old ones are still in " + Path.GetFileName(Behind.Path));
                }
                // an instance where they were
                string typeName = view.Namespace == Doc.Namespace ? view.ClassName : view.Namespace + "." + view.ClassName;
                Edit("Made " + view.ClassName + " of " + Names(tops), () =>
                {
                    int index = tops.Min(t => parent.Children.IndexOf(t));
                    var instance = new DesignNode { Field = Doc.NewFieldName(view.ClassName), TypeName = typeName };
                    foreach (DesignAttached a in tops[0].Attached) instance.Attached.Add(new DesignAttached { Owner = a.Owner, Name = a.Name, Code = a.Code });
                    foreach (DesignNode t in tops) parent.Children.Remove(t);
                    foreach (string f in moved) Doc.Locked.Remove(f);
                    // a menu no control left here has: gone from this view (it is in the new one)
                    foreach (DesignNode m in Doc.Components.Where(c => menus.Any(x => x.Field == c.Field)).ToList())
                        if (!new[] { Doc.View }.Concat(Doc.Nodes).Any(o => ContextMenuOf(o) == m)) Doc.Components.Remove(m);
                    instance.Parent = parent;
                    parent.Children.Insert(Math.Min(index, parent.Children.Count), instance);
                    selected = instance;
                    others.Clear();
                });
                DescribeSelected();
                if (SelectionChanged != null) SelectionChanged(this, EventArgs.Empty);
            }
            catch
            {
                foreach (string f in created) try { if (File.Exists(f)) File.Delete(f); } catch (Exception) { }
                throw;
            }
            return report;
        }

        private HashSet<string> dataProperties;   // the properties of the type of data, for the bindings
        private string dataPropertiesOf;

        /// <summary>
        /// What may be wrong in the view, control by control: what the preview could not do, controls in the same cell of a
        /// grid, a handler not in the code-behind, a group of a ribbon with nothing in it, a button with no text, an image
        /// from outside the project, a control drawn outside the view or larger than it.
        /// </summary>
        public List<DesignProblem> FindProblems()
        {
            var list = new List<DesignProblem>();
            if (Doc == null) return list;
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            // the code-behind read once: the handlers of every control are looked for in that text
            string behindText = null;
            HashSet<string> methods = null;
            if (Behind != null && Behind.Exists && new[] { Doc.View }.Concat(Doc.Nodes).Any(n => n.Events.Count > 0))
            {
                behindText = TextFile.Read(Behind.Path);
                methods = CodeBehind.MethodNames(behindText);
            }
            // the links: an address they open
            foreach (DesignNode n in Doc.Nodes)
                foreach (string property in new[] { "Inlines", "NavigateUri" })
                    foreach (string address in InlineCode.Addresses(n.Get(property)))
                    {
                        string wrong = InlineCode.Wrong(address);
                        if (wrong != null) list.Add(new DesignProblem(n.Field, n.Field + "." + property + ": the link to " + wrong));
                    }
            // the shortcuts of the commands: one each
            var shortcuts = new Dictionary<string, DesignNode>(StringComparer.OrdinalIgnoreCase);
            foreach (DesignNode c in Commands())
            {
                string code = c.Get("Shortcut");
                string keys = code == null || !code.StartsWith("\"", StringComparison.Ordinal) ? null : CSharpText.Unquote(code);
                if (string.IsNullOrWhiteSpace(keys)) continue;
                string normal = NormalShortcut(keys);
                DesignNode first;
                if (shortcuts.TryGetValue(normal, out first))
                    list.Add(new DesignProblem(c.Field, c.Field + " has the shortcut " + keys + " of " + first.Field + ": only one of them would run; give it another"));
                else shortcuts[normal] = c;
            }
            foreach (DesignNode n in new[] { Doc.View }.Concat(Doc.Nodes))
            {
                // a command deleted that it still runs
                string runs = n.Get("Command");
                string missing = runs != null && runs.StartsWith("this.", StringComparison.Ordinal) && Doc.Find(runs.Substring(5).Trim()) == null
                    && deletedCommands.Contains(runs.Substring(5).Trim()) ? runs.Substring(5).Trim() : null;
                if (missing != null) list.Add(new DesignProblem(n.Field, n.Field + " runs " + missing + ", which is not in the view any more: choose another command, or none, in its row Command"));
                foreach (string p in n.Problems)
                    if (missing == null || !p.Contains(missing)) list.Add(new DesignProblem(n.Field, p));
                // made for an axes that is not in the view any more
                if (n != Doc.View && LinkedType(n) != null && LinkedAxes(n) == null)
                    list.Add(new DesignProblem(n.Field, n.Field + " goes with an " + LinkedType(n).Substring(LinkedType(n).LastIndexOf('.') + 1) + " that is not in the view (" + (n.ConstructorArguments ?? "") + "): choose one in its row Axes of the inspector"));
                // a handler named that the code-behind does not have
                foreach (DesignEvent e in n.Events)
                    if (behindText != null && !CodeBehind.HasMethod(behindText, methods, e.Handler))
                        list.Add(new DesignProblem(n.Field, n.Field + "." + e.Name + " → " + e.Handler + ": no such method in " + Path.GetFileName(Behind.Path)));
                string kind = n.Info != null ? n.Info.Kind : null, type = n.TypeName.Substring(n.TypeName.LastIndexOf('.') + 1);
                if (kind == "RibbonGroup" && n.Children.Count == 0) list.Add(new DesignProblem(n.Field, "the group " + n.Field + " has nothing in it: Office leaves it out"));
                if ((type == "Button" || type == "ToggleButton") && n.Get("Content") == null && n.Get("Icon") == null && CommandOf(n) == null)
                    list.Add(new DesignProblem(n.Field, n.Field + " has no text nor icon: nothing tells what it does, nor a screen reader"));
                // a password written in the view: it would be in the code, and in the program built
                string passwordChar = n.Get("PasswordChar"), passwordText = n.Get("Text");
                if (passwordChar != null && passwordChar != "'\\0'" && !string.IsNullOrEmpty(passwordText) && passwordText != "\"\"" && passwordText != "null")
                    list.Add(new DesignProblem(n.Field, n.Field + " is a password field with a Text: the password would be in the code; leave Text empty"));
                foreach (DesignProperty p in n.Properties)
                {
                    Match path = Regex.Match(p.Code ?? "", @"From(?:Svg|Image)?File\(\s*@?""([^""]+)""");
                    if (path.Success && (Path.IsPathRooted(path.Groups[1].Value) || Regex.IsMatch(path.Groups[1].Value, @"^[A-Za-z]:[\\/]"))
                        && (Project == null || !path.Groups[1].Value.StartsWith(Project.Folder, StringComparison.OrdinalIgnoreCase)))
                        list.Add(new DesignProblem(n.Field, n.Field + "." + p.Name + " is an image outside the project (" + path.Groups[1].Value + "): it is not there on another computer"));
                }
                // drawn outside the view, or larger than it
                if (n != Doc.View && n.Info != null && n.Info.Shown && Doc.View.Info != null && Doc.View.Info.Shown)
                {
                    NodeInfo i = n.Info, v = Doc.View.Info;
                    if (i.Right - i.Left > Doc.DesignWidth + 0.5 || i.Bottom - i.Top > Doc.DesignHeight + 0.5)
                        list.Add(new DesignProblem(n.Field, string.Format(inv, "{0} is larger than the view ({1:0} × {2:0} in {3} × {4})", n.Field, i.Right - i.Left, i.Bottom - i.Top, Doc.DesignWidth, Doc.DesignHeight)));
                    else if (i.Left >= v.Right - 0.5 || i.Top >= v.Bottom - 0.5 || i.Right <= v.Left + 0.5 || i.Bottom <= v.Top + 0.5)
                        list.Add(new DesignProblem(n.Field, n.Field + " is drawn outside the view: it cannot be seen"));
                }
                // a pattern that is no regular expression: the field would throw when it is made
                string patternCode = n.Get("Pattern");
                string pattern = patternCode != null ? CSharpText.Unquote(patternCode) : null;
                if (!string.IsNullOrEmpty(pattern))
                {
                    try { AtlasPlot.Controls.TextBox.MakePattern(pattern); }
                    catch (ArgumentException x) { list.Add(new DesignProblem(n.Field, n.Field + ".Pattern is not a regular expression: " + (x.InnerException ?? x).Message)); }
                }
                // a binding to a property the type of data of the view does not have
                if (Doc.DataType != null)
                {
                    if (dataProperties == null || dataPropertiesOf != Doc.DataType) { dataProperties = new HashSet<string>(DataProperties().Select(x => x.Split('|')[0])); dataPropertiesOf = Doc.DataType; }
                    foreach (KeyValuePair<string, string> b in BindingsOf(n))
                        if (dataProperties.Count > 0 && !dataProperties.Contains(b.Value.Split('.')[0]))
                            list.Add(new DesignProblem(n.Field, n.Field + "." + b.Key + " is bound to " + b.Value + ", which " + Doc.DataType + " does not have"));
                    // what the objects of its ItemsSource show: the columns' bindings, the children of a tree, the text of each
                    string element = ElementTypeOf(n);
                    if (element != null && element != "System.Object")
                    {
                        var names = new HashSet<string>(ElementProperties(n).Select(x => x.Split('|')[0]));
                        string children = n.Get("ChildrenPath") != null ? CSharpText.Unquote(n.Get("ChildrenPath")) : null;
                        if (children != null && names.Count > 0 && !names.Contains(children.Split('.')[0]))
                            list.Add(new DesignProblem(n.Field, n.Field + ".ChildrenPath is " + children + ", which " + element + " does not have"));
                        // in a tree, the children may be of other classes, level after level: what they have counts too
                        names.UnionWith(ItemProperties(n).Select(x => x.Split('|')[0]));
                        if (names.Count > 0)
                        {
                            foreach (ColumnSpec c in ColumnsOf(n).Where(c => !string.IsNullOrEmpty(c.BindingPath) && !names.Contains(c.BindingPath.Split('.')[0])))
                                list.Add(new DesignProblem(n.Field, n.Field + ": the column " + c.Header + " shows " + c.BindingPath + ", which " + element + " does not have"));
                            string display = DisplayMemberOf(n);
                            if (!string.IsNullOrEmpty(display) && !names.Contains(display.Split('.')[0]))
                                list.Add(new DesignProblem(n.Field, n.Field + ".DisplayMemberBinding shows " + display + ", which " + element + " does not have"));
                        }
                    }
                }
                // controls in the same cell of a grid
                if (n.Info != null && n.Info.GridRows != null)
                {
                    var cells = new Dictionary<string, DesignNode>();
                    foreach (DesignNode c in n.Children)
                    {
                        if (c.Get("IsVisible") == "false") continue;
                        string cell = (c.GetAttached("Row") ?? "0") + "," + (c.GetAttached("Column") ?? "0");
                        DesignNode other;
                        if (cells.TryGetValue(cell, out other))
                            list.Add(new DesignProblem(c.Field, c.Field + " and " + other.Field + " are in the same cell of " + n.Field + " (row " + cell.Replace(",", ", column ") + "): one covers the other"));
                        else cells[cell] = c;
                    }
                }
            }
            return list;
        }

        /// <summary>Says what type of data the view shows (null: none), for the bindings; a line of the header of the file.</summary>
        public void SetDataType(string typeName)
        {
            typeName = string.IsNullOrWhiteSpace(typeName) ? null : typeName.Trim();
            if (typeName == Doc.DataType) return;
            Edit(typeName == null ? "No type of data" : "The view shows a " + typeName, () => Doc.DataType = typeName);
        }

        /// <summary>The public properties of the type of data of the view ("Name|Type|writable"), or an empty list.</summary>
        public string[] DataProperties()
        {
            if (Doc == null || Doc.DataType == null) return new string[0];
            return Host.DataProperties(Doc.DataType, FilePath) ?? new string[0];
        }

        /// <summary>The path a property of a control is bound to (<c>this.box.Bind("Text", new Binding("Name"))</c>), or null.</summary>
        public string BindingOf(DesignNode node, string property)
        {
            string call = BindCallOf(node, property);
            if (call == null) return null;
            Match m = Regex.Match(call, @"new\s+Binding\s*\(\s*(@?""(?:[^""\\]|\\.)*"")");
            return m.Success ? CSharpText.Unquote(m.Groups[1].Value) : "";
        }

        /// <summary>
        /// The full name of what the ItemsSource of <paramref name="node"/> holds, as its binding to the data of the view says
        /// ("System.Object" for a collection of anything), or null when it is not bound to a collection.
        /// </summary>
        public string ElementTypeOf(DesignNode node)
        {
            if (node == null || Doc.DataType == null) return null;
            string path = BindingOf(node, "ItemsSource");
            if (string.IsNullOrEmpty(path)) return null;
            string[] found = DataProperties().Select(x => x.Split('|')).FirstOrDefault(x => x[0] == path);
            return found != null && found.Length > 3 && found[3].Length > 0 ? found[3] : null;
        }

        /// <summary>The properties of what the ItemsSource of <paramref name="node"/> holds, each "Name|Type|writable|element".</summary>
        public string[] ElementProperties(DesignNode node)
        {
            string element = ElementTypeOf(node);
            if (element == null || element == "System.Object") return new string[0];
            return Host.DataProperties(element, FilePath) ?? new string[0];
        }

        /// <summary>
        /// What the objects of the ItemsSource of <paramref name="node"/> have, each "Name|Type|writable|element": those of
        /// its element, and in a tree those of the children's elements, level after level (each property once).
        /// </summary>
        public string[] ItemProperties(DesignNode node)
        {
            var found = new List<string>();
            var names = new HashSet<string>();
            string element = ElementTypeOf(node);
            string children = node != null && node.Get("ChildrenPath") != null ? CSharpText.Unquote(node.Get("ChildrenPath")) : null;
            var seen = new HashSet<string>();
            while (element != null && element != "System.Object" && seen.Add(element))
            {
                string[] props = Host.DataProperties(element, FilePath) ?? new string[0];
                foreach (string p in props) if (names.Add(p.Split('|')[0])) found.Add(p);
                if (children == null) break;
                string[] child = props.Select(x => x.Split('|')).FirstOrDefault(x => x[0] == children.Split('.')[0]);
                element = child != null && child.Length > 3 && child[3].Length > 0 ? child[3] : null;
            }
            return found.ToArray();
        }

        /// <summary>
        /// The columns the data of <paramref name="node"/> makes (its ItemsSource's objects, every level of a tree): one per
        /// property not shown yet, of the type of the property (a check box for a bool, a number, a date, a list for an enum).
        /// </summary>
        public List<ColumnSpec> ColumnsFromData(DesignNode node, IEnumerable<ColumnSpec> have = null)
        {
            var made = new List<ColumnSpec>();
            var shown = new HashSet<string>((have ?? ColumnsOf(node)).Where(c => !string.IsNullOrEmpty(c.BindingPath)).Select(c => c.BindingPath));
            string element = ElementTypeOf(node);
            string children = node != null && node.Get("ChildrenPath") != null ? CSharpText.Unquote(node.Get("ChildrenPath")) : null;
            var seen = new HashSet<string>();
            while (element != null && element != "System.Object" && seen.Add(element))
            {
                string[] props = Host.DataProperties(element, FilePath) ?? new string[0];
                string[] kinds = Host.ColumnKinds(element, FilePath) ?? new string[0];
                foreach (string[] k in kinds.Select(x => x.Split('|')))
                {
                    string[] p = props.Select(x => x.Split('|')).FirstOrDefault(x => x[0] == k[0]);
                    if (p != null && p.Length > 3 && p[3].Length > 0) continue;   // a collection: the children, not a column
                    if (!shown.Add(k[0])) continue;
                    made.Add(ColumnSpec.FromProperty(k[0], k[1], k.Length > 2 && k[2] == "true"));
                }
                if (children == null) break;
                string[] child = props.Select(x => x.Split('|')).FirstOrDefault(x => x[0] == children.Split('.')[0]);
                element = child != null && child.Length > 3 && child[3].Length > 0 ? child[3] : null;
            }
            return made;
        }

        /// <summary>The path the rows of <paramref name="node"/> show when they have no columns (its DisplayMemberBinding), or null.</summary>
        public string DisplayMemberOf(DesignNode node)
        {
            string code = node == null ? null : node.Get("DisplayMemberBinding");
            if (code == null) return null;
            Match m = Regex.Match(code, @"^\s*new\s+Binding\s*\(\s*(@?""(?:[^""\\]|\\.)*"")\s*\)\s*$");
            return m.Success ? CSharpText.Unquote(m.Groups[1].Value) : null;
        }

        /// <summary>What the rows (or options) of <paramref name="node"/> show of each object (null: its ToString()), in one step of undo.</summary>
        public void SetDisplayMember(DesignNode node, string path)
        {
            SetCode(node, "DisplayMemberBinding", string.IsNullOrEmpty(path) ? null : "new Binding(" + CSharpText.Quote(path) + ")",
                node.Field + (string.IsNullOrEmpty(path) ? " shows each object as its text" : " shows " + path + " of each object"));
        }

        /// <summary>What a column of <paramref name="node"/> shows of each object (null: nothing), in one step of undo.</summary>
        public void SetColumnBinding(DesignNode node, int column, string path)
        {
            List<ColumnSpec> columns = ColumnsOf(node);
            if (column < 0 || column >= columns.Count) throw new ArgumentOutOfRangeException(nameof(column));
            columns[column].BindingPath = string.IsNullOrEmpty(path) ? null : path;
            SetColumns(node, columns);
        }

        /// <summary>Binds a property of a control to a path of the data of the view (null: no binding), in one step of undo.</summary>
        public void Bind(DesignNode node, string property, string path)
        {
            if (node == null || node == Doc.View) throw new ArgumentException("not a control");
            string old = BindCallOf(node, property);
            string made = string.IsNullOrEmpty(path) ? null : "this." + node.Field + ".Bind(" + CSharpText.Quote(property) + ", new Binding(" + CSharpText.Quote(path) + "))";
            if (old == made) return;
            Edit(made == null ? node.Field + "." + property + " not bound" : node.Field + "." + property + " bound to " + path, () =>
            {
                int order = 0;
                if (old != null) { node.ExtraOrder.TryGetValue(old, out order); node.Extra.Remove(old); node.ExtraOrder.Remove(old); }
                if (made == null) return;
                node.Extra.Add(made);
                node.ExtraOrder[made] = old != null ? order : node.NextOrder();
                if (!Doc.Usings.Contains("using AtlasPlot.Controls;")) Doc.Usings.Add("using AtlasPlot.Controls;");
            });
        }

        /// <summary>The properties of a control bound, and their paths.</summary>
        public List<KeyValuePair<string, string>> BindingsOf(DesignNode node)
        {
            var list = new List<KeyValuePair<string, string>>();
            if (node == null) return list;
            foreach (string x in node.Extra)
            {
                Match m = Regex.Match(x, @"^this\." + Regex.Escape(node.Field) + @"\.Bind\(\s*""(\w+)""\s*,\s*new\s+Binding\s*\(\s*(@?""(?:[^""\\]|\\.)*"")");
                if (m.Success) list.Add(new KeyValuePair<string, string>(m.Groups[1].Value, CSharpText.Unquote(m.Groups[2].Value)));
            }
            return list;
        }

        private static string BindCallOf(DesignNode node, string property)
        {
            if (node == null) return null;
            string start = "this." + node.Field + ".Bind(" + CSharpText.Quote(property) + ",";
            return node.Extra.FirstOrDefault(x => x.Replace(", ", ",").StartsWith(start, StringComparison.Ordinal) || x.StartsWith(start, StringComparison.Ordinal));
        }

        /// <summary>How the canvas a node is in is named in the file ("Canvas"), or null when its panel is not a canvas.</summary>
        public static string CanvasName(DesignNode panel)
        {
            if (panel == null || panel.Info == null) return null;
            return panel.Info.ChildAttachedOwners.FirstOrDefault(o => o == "Canvas" || o.EndsWith(".Canvas", StringComparison.Ordinal));
        }

        private static void SetCanvas(DesignNode node, string canvas, double? left, double? top, double? right, double? bottom)
        {
            Func<double, string> code = v => double.IsNaN(v) ? null : CodeValues.ToCode(Math.Round(v), typeof(double), null);
            if (left.HasValue) node.SetAttached(canvas, "Left", code(left.Value));
            if (top.HasValue) node.SetAttached(canvas, "Top", code(top.Value));
            if (right.HasValue) node.SetAttached(canvas, "Right", code(right.Value));
            if (bottom.HasValue) node.SetAttached(canvas, "Bottom", code(bottom.Value));
        }

        /// <summary>
        /// Puts an image from outside the project (an icon of the Visual Studio Image Library, a file) in its Icons folder,
        /// embeds it, and sets the icon property from it. A file of the same name and content is used again; one of the same
        /// name and another content gets a number. Returns the code written.
        /// </summary>
        public string ImportIcon(DesignNode node, string property, string fileName, byte[] bytes)
        {
            if (Project == null) throw new InvalidOperationException("no project above the file: the image cannot be embedded");
            string dir = Path.Combine(Project.Folder, "Icons");
            string stem = Path.GetFileNameWithoutExtension(fileName), ext = Path.GetExtension(fileName);
            string full = Path.Combine(dir, fileName);
            for (int i = 2; File.Exists(full) && !File.ReadAllBytes(full).SequenceEqual(bytes); i++) full = Path.Combine(dir, stem + i + ext);
            // copied only inside the edit, once the project may be changed; taken away again when the edit fails (an image
            // that was there is never touched)
            bool newFolder = !Directory.Exists(dir), newFile = !File.Exists(full);
            try
            {
                return SetIcon(node, property, new ProjectImage { FullPath = full, RelativePath = Project.Relative(full) }, () =>
                {
                    if (!newFile) return;
                    Directory.CreateDirectory(dir);
                    TextFile.Retry(full, () => File.WriteAllBytes(full, bytes));
                });
            }
            catch
            {
                try
                {
                    if (newFile && File.Exists(full)) File.Delete(full);
                    if (newFolder && Directory.Exists(dir) && !Directory.EnumerateFileSystemEntries(dir).Any()) Directory.Delete(dir);
                }
                catch (Exception) { }
                throw;
            }
        }

        /// <summary>
        /// Sets an icon property from an image of the project: an embedded resource (embedded now if it was not), an image
        /// of the .resx, or a file. Returns the code written.
        /// </summary>
        public string SetIcon(DesignNode node, string property, ProjectImage image) { return SetIcon(node, property, image, null); }

        // with what to do once the project was changed (the image copied), inside the same edit
        private string SetIcon(DesignNode node, string property, ProjectImage image, Action copy)
        {
            string code;
            TypeResolver names = Names();
            string icons = names.NameOf(typeof(AtlasPlot.Icons.IconSource));
            if (image == null) code = null;
            else if (image.ResxName != null)
            {
                string resources = (Project != null ? Project.RootNamespace + "." : "") + "Properties.Resources." + image.ResxName;
                if (!Doc.Usings.Contains("using AtlasPlot.WinForms;")) names.Added.Add("AtlasPlot.WinForms");
                code = resources + ".ToIconSource()";
            }
            else code = "";   // made in the edit: embedding changes the project
            Edit(node.Field + "." + property + (code == null ? " has no icon" : " = " + image), () =>
            {
                if (code == "")
                {
                    string name = image.ResourceName;
                    if (name == null && Project != null) name = Project.Embed(image.FullPath);
                    code = name != null
                        ? icons + ".FromResource(typeof(" + Doc.ClassName + ").Assembly, " + CSharpText.Quote(name) + ")"
                        : image.FullPath.EndsWith(".svg", StringComparison.OrdinalIgnoreCase)
                            ? icons + ".FromSvgFile(" + CSharpText.Quote(image.RelativePath) + ")"
                            : icons + ".FromImage(SkiaSharp.SKImage.FromEncodedData(" + CSharpText.Quote(image.RelativePath) + "))";
                }
                if (copy != null) copy();
                node.Set(property, code);
                AddUsings(names);
            });
            return code;
        }

        #endregion
    }

    /// <summary>A control renamed in a <see cref="DesignSession"/> (by a rename, its undo or its redo).</summary>
    public sealed class NodeRenamedEventArgs : EventArgs
    {
        /// <summary>A control named <paramref name="oldName"/> now named <paramref name="newName"/>.</summary>
        public NodeRenamedEventArgs(string oldName, string newName) { OldName = oldName; NewName = newName; }

        /// <summary>The name it had.</summary>
        public string OldName { get; private set; }

        /// <summary>The name it has now.</summary>
        public string NewName { get; private set; }
    }

    /// <summary>A change done in a <see cref="DesignSession"/>.</summary>
    public sealed class SessionEditedEventArgs : EventArgs
    {
        /// <summary>The change described by <paramref name="what"/>.</summary>
        public SessionEditedEventArgs(string what) { What = what; }

        /// <summary>What was done, as the status bar shows it ("Renamed ok to okButton").</summary>
        public string What { get; private set; }
    }

    /// <summary>Where a handler of an event is in the code-behind.</summary>
    public sealed class HandlerReadyEventArgs : EventArgs
    {
        /// <summary>The handler <paramref name="handler"/> at <paramref name="line"/> of <paramref name="path"/>.</summary>
        public HandlerReadyEventArgs(string path, string handler, int line) { Path = path; Handler = handler; Line = line; }

        /// <summary>The code-behind.</summary>
        public string Path { get; private set; }

        /// <summary>The name of the method.</summary>
        public string Handler { get; private set; }

        /// <summary>The line the method starts at (1-based; 0 if it was not found).</summary>
        public int Line { get; private set; }
    }

    /// <summary>A file the designer is about to read and change; <see cref="Cancel"/> stops it.</summary>
    public sealed class BeforeWriteEventArgs : EventArgs
    {
        /// <summary>The file at <paramref name="path"/>.</summary>
        public BeforeWriteEventArgs(string path) { Path = path; }

        /// <summary>The file.</summary>
        public string Path { get; private set; }

        /// <summary>True to stop the change: the edit that asked for it fails as a whole.</summary>
        public bool Cancel { get; set; }
    }

    /// <summary>Something that may be wrong in a view: the control it is about and what.</summary>
    public sealed class DesignProblem
    {
        /// <summary>A problem of <paramref name="field"/> ("this" for the view).</summary>
        public DesignProblem(string field, string text) { Field = field; Text = text; }

        /// <summary>The field of the control.</summary>
        public string Field { get; private set; }

        /// <summary>What may be wrong, in words.</summary>
        public string Text { get; private set; }

        /// <inheritdoc/>
        public override string ToString() { return Text; }
    }

    /// <summary>A size to preview a view at (<see cref="DesignSession.PreviewSize"/>).</summary>
    public sealed class PixelSizeOverride
    {
        /// <summary><paramref name="width"/> × <paramref name="height"/> pixels of the view.</summary>
        public PixelSizeOverride(int width, int height) { Width = Math.Max(1, width); Height = Math.Max(1, height); }

        /// <summary>The width.</summary>
        public int Width { get; private set; }

        /// <summary>The height.</summary>
        public int Height { get; private set; }
    }
}
