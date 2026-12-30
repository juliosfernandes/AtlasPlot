using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using AtlasPlot.Controls;
using AtlasPlot.Designer.Code;
using AtlasPlot.Designer.Ui;

namespace AtlasPlot.Designer.SelfTest
{
    /// <summary>
    /// Tests of the designer's reading and writing of code, run by <c>AtlasPlot.Designer.exe --selftest</c>: a new view in a
    /// project made for the test, controls added, set, renamed and undone, icons from files and resources, and files
    /// written by hand read and written again without losing what the designer does not understand.
    /// </summary>
    public sealed partial class CodeTests
    {
        private readonly List<string> lines = new List<string>();
        private int failed;
        private bool native = true;

        /// <summary>The report, a line per check.</summary>
        public IReadOnlyList<string> Lines { get { return lines; } }

        /// <summary>The number of checks failed.</summary>
        public int Failed { get { return failed; } }

        /// <summary>False where Skia's native library is missing: icons are not made then.</summary>
        public bool WithNativeSkia { get { return native; } set { native = value; } }

        /// <summary>Each line of the report as it is made (null: none).</summary>
        public Action<string> Echo { get; set; }

        private void Check(bool ok, string what)
        {
            lines.Add((ok ? "ok    " : "FAIL  ") + what);
            if (Echo != null) Echo(lines[lines.Count - 1]);
            if (!ok) failed++;
        }

        private void Test(string name, Action test)
        {
            if (Echo != null) Echo("test  " + name);
            try { test(); }
            catch (Exception e)
            {
                lines.Add("FAIL  " + name + ": " + LiveTree.Message(e) + "\n" + e);
                failed++;
            }
        }

        /// <summary>Runs every test in a new folder under <paramref name="root"/>.</summary>
        public void Run(string root)
        {
            Test("literals and names", Literals);
            Test("evaluation", Evaluation);
            Test("a file written by hand", HandWritten);
            Test("a new view in a project", () => NewView(Path.Combine(root, "project")));
            Test("a view in another, drawn from its designer file", () => NestedView(Path.Combine(root, "project"), Path.Combine(root, "nested")));
            Test("the methods of a code-behind, read once", MethodsReadOnce);
            Test("the code of the user, saved by BeforeWrite, kept by undo and by a failed edit", () => UserCodeKept(Path.Combine(root, "user-code")));
            Test("a file busy for a moment, or for long, or unreadable when it is asked for", () => BusyFiles(Path.Combine(root, "busy")));
            Test("the tree of the project", () => Tree(Path.Combine(root, "project")));
            Test("attributes that guide the designer", () => Attributes(Path.Combine(root, "attributes")));
            Test("copy, paste, duplicate, several selected", () => CopyPaste(Path.Combine(root, "clipboard")));
            Test("the items of lists", () => Items(Path.Combine(root, "items")));
            Test("the columns of lists", () => Columns(Path.Combine(root, "columns")));
            Test("the palette of commands finds by letters in order", PaletteSearch);
            Test("the descriptions of the properties from their comments", XmlDescriptions);
            Test("a title bar added to a view", () => TitleBars(Path.Combine(root, "title-bar")));
            Test("the rows of a tree typed", () => TreeRows(Path.Combine(root, "tree-rows")));
            Test("controls made for an axes", () => LinkedToAxes(Path.Combine(root, "linked")));
            Test("several controls in a GroupBox", () => StackedChildren(Path.Combine(root, "stacked")));
            Test("the pages of a TabControl", () => TabPages(Path.Combine(root, "tab-pages")));
            Test("the views of the designer itself, open in the designer", OwnViews);
            Test("ribbons and menus", () => Ribbons(Path.Combine(root, "ribbons")));
            Test("a canvas", () => CanvasView(Path.Combine(root, "canvas")));
            Test("undo of a rename keeps the code-behind", () => UndoRename(Path.Combine(root, "undo-rename")));
            Test("a failing edit leaves nothing behind", () => FailingEdit(Path.Combine(root, "undo-failing")));
            Test("undo back to the state saved is not unsaved", () => UndoToSaved(Path.Combine(root, "undo-saved")));
            Test("a new view made without opening it", () => CreateWithoutOpening(Path.Combine(root, "create-view")));
            Test("two designers on one file of settings", () => SharedSettings(Path.Combine(root, "settings")));
            Test("the event of each edit, and the limit of undo", () => EditedEvents(Path.Combine(root, "edited")));
            Test("the event of a handler ready", () => HandlerEvents(Path.Combine(root, "handler-ready")));
            Test("asked before the code-behind and the project are changed", () => BeforeWriteCancel(Path.Combine(root, "before-write")));
            Test("rows and columns added and removed, the controls moved with them", () => GridLengths(Path.Combine(root, "grid-lengths")));
            Test("a form of Windows Forms made a view", WinForms);
            Test("the data of a view and bindings", () => Bindings(Path.Combine(root, "bindings")));
            Test("the list of what can be undone", () => History(Path.Combine(root, "history")));
            Test("views kept and shown again, with their changes and undo", () => Documents(Path.Combine(root, "documents")));
            Test("the problems of a view found", () => ProblemsFound(Path.Combine(root, "problems")));
            Test("a view made of controls", () => Extract(Path.Combine(root, "extract")));
            Test("axes: sample data, title, labels, scales, legend", () => Plots(Path.Combine(root, "plots")));
            Test("controls locked, in the header of the file", () => Locks(Path.Combine(root, "locks")));
            Test("several controls lined up, of one size, spaced", () => Format(Path.Combine(root, "format")));
            Test("how long the designer takes", Timing);
            Test("the encoding of the code-behind and of the project kept", () => Encodings(Path.Combine(root, "encodings")));
            Test("an undo of a rename that cannot write the code-behind is not lost", () => UndoLocked(Path.Combine(root, "undo-locked")));
            Test("an icon imported in an edit refused leaves nothing", () => IconRefused(Path.Combine(root, "icon-refused")));
            Test("new views made from templates", () => Templates(Path.Combine(root, "templates")));
            Test("a panel changed, controls put in a panel and taken out", () => ChangeAndWrap(Path.Combine(root, "change-wrap")));
            Test("the libraries a project refers to", () => References(Path.Combine(root, "references")));
            Test("icons of the toolbox from a folder", () => ToolboxIcons(Path.Combine(root, "icons"), Path.Combine(root, "project")));
            Test("an image: inserted, its picture, saved and read again, copied, pasted, undone", () => Pictures(Path.Combine(root, "pictures")));
            Test("controls of Windows Forms made the new controls (PictureBox, FlowLayoutPanel)", NewControlsImported);
            Test("the columns of a DataGridView made columns of their type", GridColumnsImported);
            Test("the Mask of a MaskedTextBox made a Pattern", MaskImported);
            Test("a LinkLabel made a HyperlinkButton", LinkLabelImported);
            Test("a LinkLabel with a part of its text as link made a TextBlock with a Hyperlink; a RichTextBox in the report", PartialLinkLabelImported);
            Test("formatted text: its pieces in the inspector and the editor, written, read again; an address that is none in Problems", () => FormattedText(Path.Combine(root, "formatted")));
            Test("a combo box of several choices: its rows in the inspector, written, read again", () => CombosOfSeveral(Path.Combine(root, "several")));
            Test("commands of the view: added, their shortcut and method, run by a button and a menu item, a shortcut twice and a command deleted in Problems, renamed, saved and read again", () => Commands(Path.Combine(root, "commands")));
            Test("a link: its address written as a Uri, edited as an address, saved and read again", () => Links(Path.Combine(root, "links")));
            Test("patterns in the designer: those ready, a wrong one in Problems", () => PatternsInDesigner(Path.Combine(root, "patterns")));
            Test("a WrapPanel: inserted with controls, saved and read again, copied, a panel changed to it, controls put in it", () => Wraps(Path.Combine(root, "wraps")));
            Test("a password field: its properties, a Text on it a problem, saved and read again, copied", () => Passwords(Path.Combine(root, "passwords")));
            Test("a context menu: added to a control, written, read again, undone, copied with it, renamed, deleted with it", () => ContextMenus(Path.Combine(root, "menus")));
            Test("AxesPolar: in the toolbox with the plots, its title and legend, saved and read again", () => PolarAxes(Path.Combine(root, "polar")));
            Test("ItemsSource in the designer: a collection of the data bound, the columns' properties, children, problems", () => ItemsSources(Path.Combine(root, "items-source")));
            Test("Typed columns in the designer: written and read, made from the data, edited, sample rows", () => TypedColumns(Path.Combine(root, "typed-columns")));
            Test("The editor of columns: Add from data, a type, a property and its options", () => TypedColumnsEditor(Path.Combine(root, "typed-columns-editor")));
            Test("a view made of controls with context menus: the menus go with them, copied when shared, and the view compiles", () => ExtractedMenus(Path.Combine(root, "extract-menus")));
        }

        private void Tree(string folder)
        {
            ProjectInfo project = ProjectInfo.Load(Path.Combine(folder, "Demo.csproj"));
            ProjectNode root = ProjectTree.Build(project);
            Check(root.Kind == ProjectNodeKind.Project && root.Name == "Demo.csproj", "the project at the top");
            ProjectNode views = root.Children.FirstOrDefault(c => c.Name == "Views");
            Check(views != null && views.Kind == ProjectNodeKind.Folder && root.Children.First(c => c.Kind != ProjectNodeKind.References).Kind == ProjectNodeKind.Folder, "its folders first");
            ProjectNode view = views != null ? views.Children.FirstOrDefault(c => c.Name == "MainView.cs") : null;
            Check(view != null && view.Kind == ProjectNodeKind.View && view.Children.Count == 1 && view.Children[0].Kind == ProjectNodeKind.Designer, "a view, its designer file under it");
            Check(root.SelfAndDescendants().Any(n => n.Kind == ProjectNodeKind.Image && n.Name == "open.svg"), "the images");
            project.AddFolder("Dialogs");
            Check(File.ReadAllText(project.Path).Contains(@"<Folder Include=""Dialogs\"" />") && Directory.Exists(Path.Combine(folder, "Dialogs")), "a new folder, listed in the project while it is empty");
            project.Reload();
            Check(ProjectTree.Build(project).Children.Any(c => c.Name == "Dialogs" && c.Kind == ProjectNodeKind.Folder), "and in the tree");
        }

        // another program holding a file of the view (an editor saving it, an antivirus): the designer waits a moment, then
        // gives up before writing anything; it never takes away a file that was there
        private void BusyFiles(string folder)
        {
            // the code-behind held while BeforeWrite answers, let go after `ms` milliseconds (on another thread)
            Func<string, int, DesignSession> session = (file, ms) =>
            {
                var t = new DesignSession();
                t.Open(file);
                string behind = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(file), "UndoView.cs"));
                t.BeforeWrite += (o, e) =>
                {
                    if (e.Path != behind) return;
                    var held = new FileStream(behind, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
                    new System.Threading.Thread(() => { System.Threading.Thread.Sleep(ms); held.Dispose(); }) { IsBackground = true }.Start();
                };
                return t;
            };

            // held 300 ms: the designer waits, and the rename goes through
            {
                string file = ProjectFiles(Path.Combine(folder, "short")), behind = Path.Combine(folder, "short", "UndoView.cs");
                DesignSession s = session(file, 300);
                string error = null;
                try { s.Rename(s.Doc.Find("ok"), "okButton"); }
                catch (Exception e) { error = e.GetType().Name + ": " + e.Message; }
                System.Threading.Thread.Sleep(400);
                Check(error == null && s.Doc.Find("okButton") != null && TextFile.Read(behind).Contains("this.okButton."), "the code-behind busy for 300 ms: the rename waits and goes through" + (error != null ? " (" + error + ")" : ""));
            }

            // held 3 s: the edit gives up, saying the file is in use, and nothing changes
            {
                string sub = Path.Combine(folder, "long"), file = ProjectFiles(sub), behind = Path.Combine(sub, "UndoView.cs"), csproj = Path.Combine(sub, "Demo.csproj");
                byte[] behindBytes = File.ReadAllBytes(behind), projectBytes = File.ReadAllBytes(csproj), designerBytes = File.ReadAllBytes(file);
                DesignSession s = session(file, 3000);
                string error = null;
                var clock = System.Diagnostics.Stopwatch.StartNew();
                try { s.SetHandler(s.Doc.Find("ok"), "Click", "ok_Click"); }
                catch (Exception e) { error = e.Message; }
                long waited = clock.ElapsedMilliseconds;
                System.Threading.Thread.Sleep(3200);
                Check(error != null && error.IndexOf("in use", StringComparison.OrdinalIgnoreCase) >= 0 && File.Exists(behind) && File.ReadAllBytes(behind).SequenceEqual(behindBytes)
                    && File.ReadAllBytes(csproj).SequenceEqual(projectBytes) && File.ReadAllBytes(file).SequenceEqual(designerBytes) && s.Doc.Find("ok").Events.Count == 0,
                    "the code-behind busy for 3 s: the edit gives up after " + waited + " ms (" + error + "), every file byte for byte as it was");
            }

            // held through the failure (FileShare.None), let go after it: the code-behind still there, byte for byte
            {
                string sub = Path.Combine(folder, "held"), file = ProjectFiles(sub), behind = Path.GetFullPath(Path.Combine(sub, "UndoView.cs"));
                byte[] before = File.ReadAllBytes(behind);
                var t = new DesignSession();
                t.Open(file);
                FileStream held = null;
                t.BeforeWrite += (o, e) => { if (e.Path == behind && held == null) held = new FileStream(behind, FileMode.Open, FileAccess.ReadWrite, FileShare.None); };
                bool failed = false;
                try { t.Rename(t.Doc.Find("ok"), "okButton"); }
                catch (Exception) { failed = true; }
                if (held != null) held.Dispose();
                Check(failed && File.Exists(behind) && File.ReadAllBytes(behind).SequenceEqual(before), "the code-behind held through the edit, let go after it fails: still there, byte for byte");
            }

            // the window that lost it: a copy asked for while the file could not be read, the file let go before the
            // edit gives the files back. Only a file that was not there may be taken away
            {
                string sub = Path.Combine(folder, "window"), file = ProjectFiles(sub), behind = Path.GetFullPath(Path.Combine(sub, "UndoView.cs"));
                byte[] before = File.ReadAllBytes(behind);
                var t = new DesignSession();
                t.Open(file);
                var flags = BindingFlags.NonPublic | BindingFlags.Instance;
                FieldInfo files = typeof(DesignSession).GetField("editFiles", flags);
                MethodInfo ask = typeof(DesignSession).GetMethod("AskBeforeWrite", flags), restore = typeof(DesignSession).GetMethod("RestoreFiles", flags);
                object copies = Activator.CreateInstance(files.FieldType, StringComparer.OrdinalIgnoreCase);
                files.SetValue(t, copies);
                string asked = null;
                using (new FileStream(behind, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                {
                    try { ask.Invoke(t, new object[] { behind }); asked = "accepted"; }
                    catch (TargetInvocationException e) { asked = e.InnerException.GetType().Name + ": " + e.InnerException.Message; }
                }
                files.SetValue(t, null);
                restore.Invoke(t, new[] { copies });
                Check(File.Exists(behind) && File.ReadAllBytes(behind).SequenceEqual(before) && asked.IndexOf("in use", StringComparison.OrdinalIgnoreCase) >= 0,
                    "a file that could not be read when asked for: the edit stops there (" + asked + "; there after: " + File.Exists(behind) + "); given back, the file is still there, byte for byte");
            }
        }

        // an editor that saves, when BeforeWrite asks, what the user wrote in the file and had not saved: that text stays
        // on disk whatever the designer undoes, does again or gives back after an edit that failed
        private void UserCodeKept(string folder)
        {
            Func<string, string> read = f => TextFile.Read(f);
            // a session whose BeforeWrite saves a note of the user in each file the first time it is asked for it
            Func<string, Dictionary<string, string>, Func<string, bool>, DesignSession> session = (file, notes, accept) =>
            {
                var t = new DesignSession();
                t.Open(file);
                t.BeforeWrite += (o, e) =>
                {
                    if (!accept(e.Path)) { e.Cancel = true; return; }
                    if (notes.ContainsKey(e.Path) || !File.Exists(e.Path)) return;   // a file to be made has no text of the user
                    string note = e.Path.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase) ? "<!-- a note of the user -->" : "// a note of the user";
                    notes[e.Path] = note;
                    string text = read(e.Path);
                    File.WriteAllText(e.Path, e.Path.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase) ? text.Replace("</Project>", "  " + note + "\r\n</Project>") : text + "\r\n" + note + "\r\n", new System.Text.UTF8Encoding(true));
                };
                return t;
            };

            // a rename, then undo; then again, with redo
            foreach (bool redo in new[] { false, true })
            {
                string sub = Path.Combine(folder, redo ? "rename-undo-redo" : "rename-undo");
                string file = ProjectFiles(sub), behind = Path.GetFullPath(Path.Combine(sub, "UndoView.cs"));
                var notes = new Dictionary<string, string>();
                DesignSession s = session(file, notes, p => true);
                s.Rename(s.Doc.Find("ok"), "okButton");
                Check(read(behind).Contains("// a note of the user") && read(behind).Contains("this.okButton."), (redo ? "rename, undo, redo" : "rename, undo") + ": the note saved by BeforeWrite, then the rename");
                s.Undo();
                bool afterUndo = read(behind).Contains("// a note of the user") && read(behind).Contains("this.ok.") && !read(behind).Contains("this.okButton.");
                if (!redo) { Check(afterUndo, "rename, undo: the note of the user still in the code-behind, the name back"); continue; }
                s.Redo();
                Check(afterUndo && read(behind).Contains("// a note of the user") && read(behind).Contains("this.okButton."), "rename, undo, redo: the note of the user still in the code-behind, renamed again");
            }

            // an edit that fails after its BeforeWrite were accepted: the project and the code-behind as the user saved them
            {
                string sub = Path.Combine(folder, "failed"), file = ProjectFiles(sub);
                string behind = Path.GetFullPath(Path.Combine(sub, "UndoView.cs")), csproj = Path.GetFullPath(Path.Combine(sub, "Demo.csproj"));
                var notes = new Dictionary<string, string>();
                DesignSession s = session(file, notes, p => true);
                // the code the user saved for the code-behind has a method not finished: the handler cannot go in, and the
                // edit fails after both files were accepted (the project already written)
                s.BeforeWrite += (o, e) =>
                {
                    if (e.Path != behind || read(behind).Contains("void Half()")) return;
                    string text = read(behind);
                    int open = text.IndexOf('{', text.IndexOf("class UndoView", StringComparison.Ordinal));
                    File.WriteAllText(behind, text.Insert(open + 1, "\r\n        void Half() { if (true) {\r\n"), new System.Text.UTF8Encoding(true));
                };
                bool failed = false;
                try { s.SetHandler(s.Doc.Find("ok"), "Click", "ok_Click"); }
                catch (InvalidOperationException) { failed = true; }
                Check(failed && read(csproj).Contains("<!-- a note of the user -->") && !read(csproj).Contains("UndoView.cs") && read(behind).Contains("// a note of the user") && read(behind).Contains("void Half()") && !read(behind).Contains("ok_Click"),
                    "an edit that fails after BeforeWrite: the notes of the user kept, the project without what the designer added (failed " + failed + ", project note " + read(csproj).Contains("<!-- a note of the user -->")
                    + ", project line " + read(csproj).Contains("UndoView.cs") + ", code note " + read(behind).Contains("// a note of the user") + ", handler " + read(behind).Contains("ok_Click") + ")");
            }

            // the project accepted, the code-behind refused: the project as the user saved it, the code-behind untouched
            {
                string sub = Path.Combine(folder, "refused"), file = ProjectFiles(sub);
                string behind = Path.GetFullPath(Path.Combine(sub, "UndoView.cs")), csproj = Path.GetFullPath(Path.Combine(sub, "Demo.csproj"));
                string behindBefore = read(behind);
                var notes = new Dictionary<string, string>();
                DesignSession s = session(file, notes, p => p != behind);
                bool failed = false;
                try { s.SetHandler(s.Doc.Find("ok"), "Click", "ok_Click"); }
                catch (OperationCanceledException) { failed = true; }
                Check(failed && read(csproj).Contains("<!-- a note of the user -->") && !read(csproj).Contains("UndoView.cs") && read(behind) == behindBefore,
                    "the .csproj accepted, the .cs refused: the note of the user in the project kept, without the designer's line; the .cs untouched");
            }

            // the code-behind accepted (made by the designer), the project refused: the code-behind it made taken away
            {
                string sub = Path.Combine(folder, "made"), file = ProjectFiles(sub);
                string behind = Path.GetFullPath(Path.Combine(sub, "UndoView.cs")), csproj = Path.GetFullPath(Path.Combine(sub, "Demo.csproj"));
                File.Delete(behind);
                string projectBefore = read(csproj);
                var notes = new Dictionary<string, string>();
                DesignSession s = session(file, notes, p => p != csproj);
                bool failed = false;
                try { s.SetHandler(s.Doc.Find("ok"), "Click", "ok_Click"); }
                catch (OperationCanceledException) { failed = true; }
                Check(failed && !File.Exists(behind) && read(csproj) == projectBefore, "the .cs accepted (made by the designer), the .csproj refused: the .cs made taken away, the project untouched");
            }
        }

        // the names found in one reading of the text: the same answers as the regular expression of each name
        private void MethodsReadOnce()
        {
            string text = "public partial class V : UserControl\n{\n    public V() { InitializeComponent(); }\n    private void ok_Click(object s, EventArgs e) { cancel_Click(s, e); }\n"
                + "    async Task<int> Load2 (int a) { return await Get(a); }\n    int[] Á_value(){ return null; }\n    // void commented_Click(\n    string s = name.Trim();\n    x y z(\n}\n";
            HashSet<string> names = CodeBehind.MethodNames(text);
            string[] asked = { "ok_Click", "cancel_Click", "Load2", "Á_value", "commented_Click", "Trim", "z", "y", "V", "InitializeComponent", "Get", "Click", "ok", "missing", "ok_Click ", "a.b" };
            var differ = new List<string>();
            foreach (string name in asked)
            {
                bool before = System.Text.RegularExpressions.Regex.IsMatch(text, @"\b[\w.<>\[\]?]+\s+" + System.Text.RegularExpressions.Regex.Escape(name) + @"\s*\(");
                if (CodeBehind.HasMethod(text, names, name) != before || CodeBehind.HasMethod(text, null, name) != before) differ.Add(name + (before ? " (there)" : " (not there)"));
            }
            Check(differ.Count == 0, "the methods found in one reading answer as the expression of each name" + (differ.Count > 0 ? ": not for " + string.Join(", ", differ) : ""));
        }

        private void NestedView(string project, string folder)
        {
            // a copy of the project of the new view, never built, with a second view
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
            foreach (string f in Directory.GetFiles(project, "*", SearchOption.AllDirectories))
            {
                string to = Path.Combine(folder, f.Substring(project.Length).TrimStart(Path.DirectorySeparatorChar));
                Directory.CreateDirectory(Path.GetDirectoryName(to));
                File.Copy(f, to);
            }
            File.WriteAllText(Path.Combine(folder, "Views", "PartView.cs"), "using AtlasPlot.Controls;\nnamespace Demo.Views { public partial class PartView : UserControl { public PartView() { InitializeComponent(); } public string Title { get; set; } } }");
            File.WriteAllText(Path.Combine(folder, "Views", "PartView.Designer.cs"), @"using AtlasPlot;
using AtlasPlot.Controls;

namespace Demo.Views
{
    partial class PartView
    {
        private StackPanel root;
        private Button inner;

        private void InitializeComponent()
        {
            this.root = new StackPanel();
            this.inner = new Button();

            // root
            this.root.Children.Add(this.inner);

            // inner
            this.inner.Content = ""Inside"";

            // PartView
            this.Padding = new Thickness(10f);
            this.Width = 200f;
            this.Content = this.root;
        }
    }
}");
            ProjectInfo info = ProjectInfo.Load(Path.Combine(folder, "Demo.csproj"));
            info.AddCompile(Path.Combine(folder, "Views", "PartView.cs"));
            info.AddCompile(Path.Combine(folder, "Views", "PartView.Designer.cs"), "PartView.cs");
            Check(info.Views().Any(v => v.FullName == "Demo.Views.PartView") && info.Views().Any(v => v.ClassName == "MainView"), "the views of the project, from their designer files");

            var s = new DesignSession();
            s.Open(Path.Combine(folder, "Views", "MainView.Designer.cs"));
            ToolboxEntry entry = s.Host.Toolbox(DesignerFile.Write(s.Doc), s.FilePath).FirstOrDefault(e => e.Name == "PartView");
            Check(entry != null && entry.IsProjectView && entry.Group == "Demo" && entry.Slot == null, "the toolbox offers the other view, not built");
            Check(!s.Host.Toolbox(DesignerFile.Write(s.Doc), s.FilePath).Any(e => e.Name == "MainView"), "not the view itself");
            if (entry == null) return;
            DesignNode part = s.Insert(entry, s.Doc.Root);
            NodeInfo found = s.Last.Node(part.Field);
            Check(s.Last.Error == null && found != null && found.IsProjectView && found.TypeName == "PartView" && found.Slot == null, "drawn from its designer file, though the project is not built: " + s.Last.Error + " " + string.Join("; ", part.Problems));
            Check(!DesignTypes.CanTake(part.Slot, 0), "nothing is dropped into it");
            Check(s.Describe(part, "Padding").ValueText == "10, 10, 10, 10" && s.Describe(part, "Width").ValueText == "200", "what it sets on itself, from its own file");
            s.SetValue(part, "Width", 260f);
            s.SetValue(part, "Margin", new Thickness(4));
            Check(s.Describe(part, "Width").ValueText == "260" && s.Describe(part, "Margin").ValueText == "4, 4, 4, 4" && s.Describe(part, "Padding").ValueText == "10, 10, 10, 10", "what this view sets on it, over what it sets on itself");
            s.SetCode(part, "Title", "\"Part\"");
            Check(part.Problems.Any(x => x.StartsWith("Title: a property of the code", StringComparison.Ordinal)) && s.Last.Error == null, "a property of its code: kept, not shown");
            Check(s.Last.Node(part.Field).Shown, "on the page");
            Check(s.Last.ViewFiles.Length == 1 && !s.ViewFilesChanged(), "the designer file of the view in it is watched");
            string partFile = Path.Combine(folder, "Views", "PartView.Designer.cs");
            File.WriteAllText(partFile, File.ReadAllText(partFile).Replace("new Thickness(10f)", "new Thickness(20f)"));
            File.SetLastWriteTimeUtc(partFile, DateTime.UtcNow.AddSeconds(5));
            Check(s.ViewFilesChanged(), "a change of it is seen");
            s.Rebuild();
            Check(!s.ViewFilesChanged() && s.Describe(part, "Padding").ValueText == "20, 20, 20, 20", "and drawn again");
        }

        // the windows and dialogs of the designer are views made with it: each opens with every control made, nothing
        // wrong, and is written again as it is
        /// <summary>A designer file of Windows Forms: a menu, a status strip, a split container, a table, anchored controls.</summary>
        internal static string WinFormsSample()
        {
            return @"namespace LegacyApp
{
    partial class Form1
    {
        private System.ComponentModel.IContainer components = null;

        private void InitializeComponent()
        {
            this.menuStrip1 = new System.Windows.Forms.MenuStrip();
            this.fileToolStripMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.exitToolStripMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.statusStrip1 = new System.Windows.Forms.StatusStrip();
            this.statusLabel = new System.Windows.Forms.ToolStripStatusLabel();
            this.split = new System.Windows.Forms.SplitContainer();
            this.table = new System.Windows.Forms.TableLayoutPanel();
            this.nameLabel = new System.Windows.Forms.Label();
            this.nameBox = new System.Windows.Forms.TextBox();
            this.methodBox = new System.Windows.Forms.ComboBox();
            this.steps = new System.Windows.Forms.NumericUpDown();
            this.runButton = new System.Windows.Forms.Button();
            this.browser = new System.Windows.Forms.WebBrowser();
            this.menuStrip1.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)(this.split)).BeginInit();
            this.split.Panel1.SuspendLayout();
            this.SuspendLayout();
            // 
            // menuStrip1
            // 
            this.menuStrip1.Items.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this.fileToolStripMenuItem});
            this.menuStrip1.Location = new System.Drawing.Point(0, 0);
            this.menuStrip1.Name = ""menuStrip1"";
            this.menuStrip1.Size = new System.Drawing.Size(800, 24);
            // 
            // fileToolStripMenuItem
            // 
            this.fileToolStripMenuItem.DropDownItems.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this.exitToolStripMenuItem});
            this.fileToolStripMenuItem.Name = ""fileToolStripMenuItem"";
            this.fileToolStripMenuItem.Text = ""&File"";
            // 
            // exitToolStripMenuItem
            // 
            this.exitToolStripMenuItem.Name = ""exitToolStripMenuItem"";
            this.exitToolStripMenuItem.Text = ""E&xit"";
            this.exitToolStripMenuItem.Click += new System.EventHandler(this.exitToolStripMenuItem_Click);
            // 
            // statusStrip1
            // 
            this.statusStrip1.Items.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this.statusLabel});
            this.statusStrip1.Location = new System.Drawing.Point(0, 428);
            this.statusStrip1.Size = new System.Drawing.Size(800, 22);
            // 
            // statusLabel
            // 
            this.statusLabel.Text = ""Ready"";
            // 
            // split
            // 
            this.split.Dock = System.Windows.Forms.DockStyle.Fill;
            this.split.Location = new System.Drawing.Point(0, 24);
            this.split.Size = new System.Drawing.Size(800, 404);
            this.split.SplitterDistance = 300;
            this.split.Panel1.Controls.Add(this.table);
            this.split.Panel2.Controls.Add(this.runButton);
            this.split.Panel2.Controls.Add(this.browser);
            // 
            // table
            // 
            this.table.ColumnCount = 2;
            this.table.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Absolute, 90F));
            this.table.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            this.table.Controls.Add(this.nameLabel, 0, 0);
            this.table.Controls.Add(this.nameBox, 1, 0);
            this.table.Controls.Add(this.methodBox, 1, 1);
            this.table.Controls.Add(this.steps, 1, 2);
            this.table.Dock = System.Windows.Forms.DockStyle.Fill;
            this.table.RowCount = 3;
            this.table.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.AutoSize));
            this.table.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.AutoSize));
            this.table.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 100F));
            this.table.Size = new System.Drawing.Size(300, 404);
            // 
            // nameLabel
            // 
            this.nameLabel.AutoSize = true;
            this.nameLabel.Text = ""Name"";
            // 
            // nameBox
            // 
            this.nameBox.Dock = System.Windows.Forms.DockStyle.Fill;
            this.nameBox.TabIndex = 1;
            this.nameBox.TextChanged += new System.EventHandler(this.nameBox_TextChanged);
            // 
            // methodBox
            // 
            this.methodBox.FormattingEnabled = true;
            this.methodBox.Items.AddRange(new object[] {
            ""Euler"",
            ""Runge-Kutta 4""});
            this.methodBox.SelectedIndex = 1;
            this.methodBox.SelectedIndexChanged += new System.EventHandler(this.methodBox_SelectedIndexChanged);
            // 
            // steps
            // 
            this.steps.DecimalPlaces = 2;
            this.steps.Maximum = new decimal(new int[] { 1000, 0, 0, 0 });
            this.steps.Value = new decimal(new int[] { 125, 0, 0, 131072 });
            // 
            // runButton
            // 
            this.runButton.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right)));
            this.runButton.Location = new System.Drawing.Point(400, 370);
            this.runButton.Size = new System.Drawing.Size(75, 23);
            this.runButton.Text = ""&Run"";
            this.runButton.UseVisualStyleBackColor = true;
            this.runButton.Click += new System.EventHandler(this.runButton_Click);
            this.runButton.MouseHover += new System.EventHandler(this.runButton_MouseHover);
            // 
            // browser
            // 
            this.browser.Location = new System.Drawing.Point(10, 10);
            this.browser.Size = new System.Drawing.Size(300, 200);
            // 
            // Form1
            // 
            this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 13F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.ClientSize = new System.Drawing.Size(800, 450);
            this.Controls.Add(this.split);
            this.Controls.Add(this.statusStrip1);
            this.Controls.Add(this.menuStrip1);
            this.MainMenuStrip = this.menuStrip1;
            this.Text = ""Legacy"";
            this.Load += new System.EventHandler(this.Form1_Load);
            this.menuStrip1.ResumeLayout(false);
            this.ResumeLayout(false);
            this.PerformLayout();
        }

        private System.Windows.Forms.MenuStrip menuStrip1;
    }
}
";
        }

        private void WinForms()
        {
            WinFormsImportResult r = WinFormsImport.Convert(WinFormsSample(), "Demo", "LegacyView");
            DesignDocument d = r.Document;
            string text = DesignerFile.Write(d);
            Check(text == DesignerFile.Write(DesignerFile.Read(text)) && d.DesignWidth == 800 && d.DesignHeight == 450 && r.Title == "Legacy", "a designer file as the designer writes it, the size of the form; its title kept aside");
            Check(d.Root.TypeName == "DockPanel" && d.Root.Children.Select(c => c.Field).SequenceEqual(new[] { "menuStrip1", "statusStrip1", "split" })
                && d.Find("menuStrip1").GetAttached("Dock") == "Dock.Top" && d.Find("statusStrip1").GetAttached("Dock") == "Dock.Bottom",
                "docked controls in a DockPanel, in the order Windows Forms docks them, the one that fills last");
            Check(d.Find("fileToolStripMenuItem").TypeName == "MenuItem" && d.Find("fileToolStripMenuItem").Get("Header") == "\"File\"" && d.Find("exitToolStripMenuItem").Parent == d.Find("fileToolStripMenuItem"),
                "the menu: items and submenus, the & left out");
            Check(d.Find("split").Get("ColumnDefinitions") == "new ColumnDefinitions(\"300,Auto,*\")" && d.Find("splitSplitter").TypeName == "GridSplitter", "a SplitContainer: a grid with a splitter, its distance kept");
            Check(d.Find("table").Get("ColumnDefinitions") == "new ColumnDefinitions(\"90,100*\")" && d.Find("table").Get("RowDefinitions") == "new RowDefinitions(\"Auto,Auto,100*\")"
                && d.Find("steps").GetAttached("Row") == "2" && d.Find("steps").GetAttached("Column") == "1", "a TableLayoutPanel: a grid of its styles, each control in its cell");
            Check(d.Find("runButton").GetAttached("Right") == "21d" && d.Find("runButton").GetAttached("Bottom") == "11d" && d.Find("runButton").GetAttached("Left") == null && d.Find("runButton").Get("Content") == "\"Run\"",
                "anchored at the bottom right: held by those edges of a canvas");
            Check(d.Find("steps").Get("Value") == "1.25d" && d.Find("steps").Get("FormatString") == "\"0.00\"" && d.Find("methodBox").Extra.Any(x => x.Contains("\"Runge-Kutta 4\"")) && d.Find("methodBox").Get("SelectedIndex") == "1",
                "values, decimals and items kept");
            Check(r.Events.Any(e => e[0] == "runButton" && e[1] == "Click" && e[2] == "runButton_Click") && r.Events.Any(e => e[0] == "methodBox" && e[1] == "SelectionChanged"),
                "the handlers of the events AtlasPlot has: " + string.Join(", ", r.Events.Select(e => e[0] + "." + e[1])));
            Check(r.Report.Any(x => x.Contains("WebBrowser")) && r.Report.Any(x => x.Contains("MouseHover")) && r.Report.Any(x => x.Contains("Form1_Load")) && d.Find("browser").Get("Text") == "\"[browser: WebBrowser]\"",
                "what has no equivalent is reported, a text marks its place: " + r.Report.Count + " lines");
        }

        /// <summary>A view of a grid with axes of 2D and of 3D, side by side.</summary>
        internal static string PlotFile(string folder)
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
            Directory.CreateDirectory(folder);
            string file = Path.Combine(folder, "PlotView.Designer.cs");
            File.WriteAllText(file, @"// <auto-generated>
// Written by AtlasPlot.Designer: changes made here are lost when the designer saves.
// Write the code of PlotView in PlotView.cs.
// DesignSize: 800 x 400
// </auto-generated>
using AtlasPlot;
using AtlasPlot.Controls;

namespace Demo
{
    partial class PlotView
    {
        private Grid root;
        private Axes2D signal;
        private Axes3D field;

        private void InitializeComponent()
        {
            this.root = new Grid();
            this.signal = new Axes2D();
            this.field = new Axes3D();

            // root
            this.root.ColumnDefinitions = new ColumnDefinitions(""*,*"");
            this.root.Children.Add(this.signal);
            this.root.Children.Add(this.field);

            // field
            Grid.SetColumn(this.field, 1);

            // PlotView
            this.Content = this.root;
        }
    }
}
");
            return file;
        }

        private void Bindings(string folder)
        {
            string file = UndoFiles(folder);
            var s = new DesignSession();
            s.Open(file);
            s.SetDataType(typeof(SampleModel).FullName);
            string[] props = s.DataProperties();
            Check(DesignerFile.Write(s.Doc).Contains("// DataType: AtlasPlot.Designer.SelfTest.SampleModel\r\n") && props.Contains("Name|String|true") && props.Contains("Amplitude|Double|true"),
                "the type of data of the view in the header, its properties known: " + string.Join(", ", props));
            s.Bind(s.Doc.Find("ok"), "IsEnabled", "Enabled");
            string text = DesignerFile.Write(s.Doc);
            Check(text.Contains("this.ok.Bind(\"IsEnabled\", new Binding(\"Enabled\"));") && s.BindingOf(s.Doc.Find("ok"), "IsEnabled") == "Enabled" && DesignerFile.Write(DesignerFile.Read(text)) == text && DesignerFile.Read(text).DataType == typeof(SampleModel).FullName,
                "a binding written and read back");
            s.Bind(s.Doc.Find("ok"), "IsEnabled", "Name");
            Check(s.BindingOf(s.Doc.Find("ok"), "IsEnabled") == "Name" && s.Doc.Find("ok").Extra.Count(x => x.Contains(".Bind(")) == 1, "bound again: in place");
            s.Bind(s.Doc.Find("cancel"), "IsVisible", "Missing");
            Check(s.FindProblems().Any(p => p.Field == "cancel" && p.Text.Contains("Missing")), "a binding to a property the data does not have is a problem");
            s.Bind(s.Doc.Find("ok"), "IsEnabled", null);
            Check(s.BindingOf(s.Doc.Find("ok"), "IsEnabled") == null, "unbound");
            if (WithNativeSkia) Check(s.Last.Error == null && s.Doc.Nodes.All(n => n.Problems.Count == 0), "drawn with its bindings: " + s.Last.Error + " " + string.Join("; ", s.Doc.Nodes.SelectMany(n => n.Problems)));
        }

        private void History(string folder)
        {
            var s = new DesignSession();
            s.Open(UndoFiles(folder));
            s.Rename(s.Doc.Find("ok"), "okButton");
            s.Rename(s.Doc.Find("cancel"), "cancelButton");
            s.SetLocked(new[] { s.Doc.Find("okButton") }, true);
            Check(s.UndoNames.Count == 3 && s.UndoNames[0].StartsWith("Locked") && s.UndoNames[2] == "Renamed ok to okButton", "what each change did, the last first: " + string.Join(" | ", s.UndoNames));
            s.UndoTimes(2);
            Check(s.Doc.Find("cancel") != null && s.Doc.Find("okButton") != null && s.RedoNames.Count == 2 && s.RedoNames[0] == "Renamed cancel to cancelButton", "two undone at once: " + string.Join(" | ", s.RedoNames));
            s.RedoTimes(2);
            Check(s.IsLocked(s.Doc.Find("okButton")) && !s.CanRedo, "and done again");
        }

        private void Documents(string folder)
        {
            string a = UndoFiles(Path.Combine(folder, "a")), b = GridFile(Path.Combine(folder, "b"));
            var s = new DesignSession();
            s.Open(a);
            s.Rename(s.Doc.Find("ok"), "okButton");
            s.Selected = s.Doc.Find("cancel");
            DesignSession.DocumentState first = s.SaveState();
            s.Open(b);
            Check(s.Doc.ClassName == "RowsView" && !s.IsDirty && !s.CanUndo, "another view opened in the session");
            s.Rename(s.Doc.Find("big"), "bigButton");
            DesignSession.DocumentState second = s.SaveState();
            s.RestoreState(first);
            Check(s.Doc.ClassName == "UndoView" && s.Doc.Find("okButton") != null && s.IsDirty && s.CanUndo && s.Selected != null && s.Selected.Field == "cancel" && s.FilePath == Path.GetFullPath(a),
                "the first shown again: its change, undo and selection as they were");
            s.Undo();
            Check(s.Doc.Find("ok") != null && !s.IsDirty, "its undo works");
            s.RestoreState(second);
            Check(s.Doc.Find("bigButton") != null && s.IsDirty && s.CanUndo, "the second as it was too");
            s.CloseDocument();
            Check(s.Doc == null && s.FilePath == null && !s.CanUndo, "none shown");
        }

        private void ProblemsFound(string folder)
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
            Directory.CreateDirectory(folder);
            string file = Path.Combine(folder, "FaultyView.Designer.cs");
            File.WriteAllText(file, @"// <auto-generated>
// Written by AtlasPlot.Designer: changes made here are lost when the designer saves.
// Write the code of FaultyView in FaultyView.cs.
// DesignSize: 400 x 300
// </auto-generated>
using AtlasPlot;
using AtlasPlot.Controls;
using AtlasPlot.Icons;

namespace Demo
{
    partial class FaultyView
    {
        private Grid root;
        private Button first;
        private Button second;
        private Button empty;

        private void InitializeComponent()
        {
            this.root = new Grid();
            this.first = new Button();
            this.second = new Button();
            this.empty = new Button();

            // root
            this.root.RowDefinitions = new RowDefinitions(""Auto,Auto"");
            this.root.Children.Add(this.first);
            this.root.Children.Add(this.second);
            this.root.Children.Add(this.empty);

            // first
            this.first.Content = ""First"";
            this.first.Click += this.first_Click;

            // second
            this.second.Content = ""Second"";
            this.second.Icon = IconSource.FromSvgFile(@""C:\Elsewhere\icon.svg"");

            // empty
            Grid.SetRow(this.empty, 1);

            // FaultyView
            this.Content = this.root;
        }
    }
}
");
            File.WriteAllText(Path.Combine(folder, "FaultyView.cs"), "namespace Demo\r\n{\r\n    public partial class FaultyView : AtlasPlot.Controls.UserControl\r\n    {\r\n        public FaultyView() { InitializeComponent(); }\r\n    }\r\n}\r\n");
            var s = new DesignSession();
            s.Open(file);
            List<DesignProblem> found = s.FindProblems();
            string all = string.Join(" | ", found.Select(p => p.Field + ": " + p.Text));
            Check(found.Any(p => p.Field == "first" && p.Text.Contains("first_Click") && p.Text.Contains("FaultyView.cs")), "a handler not in the code-behind: " + all);
            Check(found.Any(p => p.Field == "empty" && p.Text.Contains("no text nor icon")), "a button with no text nor icon");
            Check(found.Any(p => p.Field == "second" && p.Text.Contains("outside the project")), "an image outside the project");
            if (WithNativeSkia) Check(found.Any(p => p.Field == "second" && p.Text.Contains("same cell")), "two controls in the same cell");
        }

        private void Extract(string folder)
        {
            string file = ProjectFiles(folder), behind = Path.Combine(folder, "UndoView.cs");
            var s = new DesignSession();
            s.Open(file);
            s.SetHandler(s.Doc.Find("ok"), "Click", "ok_Click");
            string oldBehind = File.ReadAllText(behind);
            List<string> report = s.ExtractView(new[] { s.Doc.Find("ok"), s.Doc.Find("cancel") }, Path.Combine(folder, "ButtonsView.cs"));
            string made = Path.Combine(folder, "ButtonsView.Designer.cs"), madeBehind = Path.Combine(folder, "ButtonsView.cs");
            DesignDocument view = DesignerFile.Read(File.ReadAllText(made));
            Check(File.Exists(made) && view.Find("ok") != null && view.Find("cancel") != null && view.Root.Children.Count == 2 && view.Find("ok").Events.Any(e => e.Handler == "ok_Click"),
                "the new view holds the controls and their events");
            Check(File.ReadAllText(madeBehind).Contains("void ok_Click(") && File.ReadAllText(behind) == oldBehind, "the handler copied to its code-behind, the old one left where it was");
            Check(s.Doc.Root.Children.Count == 1 && s.Doc.Root.Children[0].TypeName == "ButtonsView" && s.Doc.Find("ok") == null && s.Selected == s.Doc.Root.Children[0],
                "an instance of it where they were: " + string.Join(", ", s.Doc.Root.Children.Select(c => c.Field + ":" + c.TypeName)));
            Check(report.Any(x => x.Contains("UndoView.cs uses ok")) && File.ReadAllText(Path.Combine(folder, "Demo.csproj")).Contains("ButtonsView.Designer.cs"), "what to look at by hand: the old code-behind uses ok; the files in the project");
            if (WithNativeSkia) Check(s.Last.Error == null && s.Doc.Nodes.All(n => n.Problems.Count == 0), "drawn from its designer file: " + s.Last.Error + " " + string.Join("; ", s.Doc.Nodes.SelectMany(n => n.Problems)));
            s.Undo();
            Check(s.Doc.Find("ok") != null && s.Doc.Root.Children.Count == 2, "undone: the controls back (the new view stays, as made)");
            bool refused = false;
            try { s.ExtractView(new[] { s.Doc.Find("ok") }, Path.Combine(folder, "ButtonsView.cs")); } catch (InvalidOperationException) { refused = true; }
            Check(refused, "a view of a name already there refused");
        }

        private void Plots(string folder)
        {
            var s = new DesignSession();
            s.Open(PlotFile(folder));
            DesignNode signal = s.Doc.Find("signal");
            s.SetPlotCall(signal, "Title", "Signal");
            s.SetPlotCall(signal, "XLabel", "Time (s)");
            s.SetPlotCall(signal, "ShowLegend", "", true);
            string text = DesignerFile.Write(s.Doc);
            Check(text.Contains("this.signal.Plot.Title(\"Signal\");") && text.Contains("this.signal.Plot.XLabel(\"Time (s)\");") && text.Contains("this.signal.Plot.ShowLegend();")
                && DesignerFile.Write(DesignerFile.Read(text)) == text, "the title, a label and the legend written: " + string.Join(" | ", signal.Extra));
            if (WithNativeSkia)
            {
                s.SetValue(signal, "YScale", AxisScaleType.Log10);
                Check(DesignerFile.Write(s.Doc).Contains("this.signal.YScale = AxisScaleType.Log10;"), "a log scale written");
            }
            Check(s.PlotText(signal, "Title") == "Signal" && s.PlotText(signal, "YLabel") == null && s.HasPlotCall(signal, "ShowLegend"), "and read back");
            s.SetPlotCall(signal, "Title", "Voltage");
            Check(DesignerFile.Write(s.Doc).Contains("Plot.Title(\"Voltage\")") && !DesignerFile.Write(s.Doc).Contains("\"Signal\""), "the title changed in place");
            s.SetPlotCall(signal, "Title", null);
            Check(!DesignerFile.Write(s.Doc).Contains("Plot.Title("), "taken away");
            if (WithNativeSkia) Check(s.Last.Error == null && s.Doc.Nodes.All(n => n.Problems.Count == 0), "drawn with sample data, nothing wrong: " + s.Last.Error + " " + string.Join("; ", s.Doc.Nodes.SelectMany(n => n.Problems)));
            while (s.CanUndo) s.Undo();
            Check(!DesignerFile.Write(s.Doc).Contains(".Plot.") && !DesignerFile.Write(s.Doc).Contains("Scatter"), "all undone: the file has no sample data, ever: " + string.Join(" | ", s.Doc.Find("signal").Extra));
        }

        private void Locks(string folder)
        {
            string file = UndoFiles(folder);
            var s = new DesignSession();
            s.Open(file);
            s.SetLocked(new[] { s.Doc.Find("ok") }, true);
            string text = DesignerFile.Write(s.Doc);
            Check(s.IsLocked(s.Doc.Find("ok")) && text.Contains("// Locked: ok\r\n") && s.IsDirty && DesignerFile.Read(text).Locked.Contains("ok") && DesignerFile.Write(DesignerFile.Read(text)) == text,
                "locked: a line of the header, read back");
            s.Rename(s.Doc.Find("ok"), "okButton");
            Check(DesignerFile.Write(s.Doc).Contains("// Locked: okButton"), "renamed: still locked");
            s.Undo();
            s.SetLocked(new[] { s.Doc.Find("ok") }, false);
            Check(!DesignerFile.Write(s.Doc).Contains("Locked:") && !s.IsLocked(s.Doc.Find("ok")), "unlocked: the line goes");
            s.Undo();
            Check(s.IsLocked(s.Doc.Find("ok")), "undone: locked again");
        }

        private void Format(string folder)
        {
            if (!WithNativeSkia) { lines.Add("skip  formatting needs the preview drawn"); return; }
            var s = new DesignSession();
            s.Open(CanvasFile(folder));
            ToolboxEntry button = s.Host.Toolbox(DesignerFile.Write(s.Doc), s.FilePath).First(x => x.Name == "Button");
            DesignNode third = s.Insert(button, s.Doc.Root, -1, -1, -1, 300, 150);
            DesignNode go = s.Doc.Find("go"), note = s.Doc.Find("note");
            Func<DesignNode, NodeInfo> info = n => s.Doc.Find(n.Field).Info;
            s.Selected = go;
            s.Align(new[] { third, go }, "Left");
            Check(Math.Abs(info(third).Left - info(go).Left) < 1 && s.Doc.Find(third.Field).GetAttached("Left") == "20d", "lined up on the left of the one selected: " + s.Doc.Find(third.Field).GetAttached("Left"));
            s.Align(new[] { go, note }, "Top");
            Check(Math.Abs(info(note).Top - info(go).Top) < 1 && s.Doc.Find("note").GetAttached("Top") == null, "lined up at the top, by the edge it is held by (the bottom): " + info(note).Top + " / " + info(go).Top);
            s.Undo();
            s.SameSize(new[] { go, s.Doc.Find(third.Field) }, true, true);
            Check(s.Doc.Find(third.Field).Get("Width") == "100f" && Math.Abs(info(third).Bottom - info(third).Top - (info(go).Bottom - info(go).Top)) < 1, "of the size of the one selected");
            s.Undo();
            s.Undo();
            s.PlaceInCanvas(s.Doc.Find(third.Field), 230, null, null, null);
            DesignNode extra = s.Insert(button, s.Doc.Root, -1, -1, -1, 120, 150);
            DesignNode[] three = { s.Doc.Find("go"), s.Doc.Find(third.Field), extra };
            s.Selected = three[0];
            s.SpaceEvenly(three, true);
            NodeInfo[] o = three.Select(info).OrderBy(i => i.Left).ToArray();
            Check(Math.Abs((o[1].Left - o[0].Right) - (o[2].Left - o[1].Right)) < 1.5, "three spaced evenly across: " + (o[1].Left - o[0].Right) + " / " + (o[2].Left - o[1].Right));
            // in a stack: the alignment of the panel
            var t = new DesignSession();
            t.Open(UndoFiles(Path.Combine(folder, "stack")));
            t.Selected = t.Doc.Find("ok");
            t.Align(new[] { t.Doc.Find("ok"), t.Doc.Find("cancel") }, "Right");
            Check(t.Doc.Find("cancel").Get("HorizontalAlignment") == "HorizontalAlignment.Right", "in a stack: aligned to the right");
            bool refused = false;
            try { t.SpaceEvenly(new[] { t.Doc.Find("ok"), t.Doc.Find("cancel") }, true); } catch (InvalidOperationException) { refused = true; }
            Check(refused, "spacing two in a stack refused");
        }

        // the time of what the user waits for: opening, an edit, a selection, an undo; and what an edit is made of
        private void Timing()
        {
            string ui = null;
            for (string dir = AppDomain.CurrentDomain.BaseDirectory; dir != null; dir = Path.GetDirectoryName(dir))
            {
                string candidate = Path.Combine(dir, "src", "AtlasPlot.Designer", "Ui");
                if (File.Exists(Path.Combine(candidate, "DesignerView.Designer.cs"))) { ui = candidate; break; }
            }
            var views = new List<string>();
            if (ui != null) views.Add(Path.Combine(ui, "DesignerView.Designer.cs"));
            string small = Path.Combine(Path.GetTempPath(), "AtlasPlot.Designer.SelfTest", "timing");
            views.Add(UndoFiles(small));
            foreach (string file in views)
            {
                var clock = System.Diagnostics.Stopwatch.StartNew();
                var s = new DesignSession();
                s.Open(file);
                double open = clock.Elapsed.TotalMilliseconds;
                DesignNode target = s.Doc.Nodes.FirstOrDefault(n => n.Info != null && n.Info.Kind == "Element" && n != s.Doc.Root) ?? s.Doc.Root;
                Func<Action, int, double[]> time = (what, times) =>
                {
                    var all = new List<double>();
                    for (int i = 0; i < times; i++) { clock.Restart(); what(); all.Add(clock.Elapsed.TotalMilliseconds); }
                    return new[] { all.Average(), all.Max() };
                };
                int k = 0;
                double[] edit = time(() => s.SetValue(target, "Width", 100f + k++), 8);
                double[] undo = time(() => s.Undo(), 8);
                DesignNode[] some = s.Doc.Nodes.Take(8).ToArray();
                int j = 0;
                double[] select = time(() => s.Selected = some[j++ % some.Length], 8);
                string text = DesignerFile.Write(s.Doc);
                double[] write = time(() => DesignerFile.Write(s.Doc), 8);
                double[] read = time(() => DesignerFile.Read(text), 8);
                var request = new PreviewRequest { DesignerText = text, DesignerPath = s.FilePath, Width = s.Doc.DesignWidth, Height = s.Doc.DesignHeight, Scale = 1, Selected = target.Field };
                double[] render = time(() => s.Host.Render(request), 8);
                double[] describe = time(() => s.Host.Describe(target.Field, s.FilePath), 8);
                lines.Add(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                    "time  {0} ({1} controls, {2}x{3}): open {4:0} ms; edit {5:0} (max {6:0}); undo {7:0}; select {8:0}; of an edit: render {9:0} (max {10:0}), describe {11:0}, write {12:0.0}, read {13:0.0}",
                    Path.GetFileName(file), s.Doc.Nodes.Count(), s.Doc.DesignWidth, s.Doc.DesignHeight, open, edit[0], edit[1], undo[0], select[0], render[0], render[1], describe[0], write[0], read[0]));
            }
        }

        private void OwnViews()
        {
            string ui = null;
            for (string dir = AppDomain.CurrentDomain.BaseDirectory; dir != null; dir = Path.GetDirectoryName(dir))
            {
                string candidate = Path.Combine(dir, "src", "AtlasPlot.Designer", "Ui");
                if (File.Exists(Path.Combine(candidate, "DesignerView.Designer.cs"))) { ui = candidate; break; }
                candidate = Path.Combine(dir, "Ui");
                if (File.Exists(Path.Combine(candidate, "DesignerView.Designer.cs"))) { ui = candidate; break; }
            }
            if (ui == null) { lines.Add("skip  the sources of the designer are not beside it"); return; }
            string[] files = Directory.GetFiles(ui, "*.Designer.cs");
            Check(files.Length >= 4, "the designer's own views: " + string.Join(", ", files.Select(Path.GetFileName)));
            foreach (string file in files)
            {
                var s = new DesignSession();
                s.Open(file);
                string name = Path.GetFileName(file);
                List<string> wrong = s.Doc.Nodes.SelectMany(n => n.Problems.Select(p => n.Field + ": " + p)).ToList();
                Check(s.Last.Error == null && s.Doc.Nodes.All(n => n.Info != null && n.Info.TypeFound) && wrong.Count == 0, name + " opens with every control made: " + s.Last.Error + " " + string.Join("; ", wrong));
                Check(DesignerFile.Write(s.Doc).Replace("\r\n", "\n") == File.ReadAllText(file).TrimStart('\uFEFF').Replace("\r\n", "\n"), name + " is written again as it is");
            }
        }

        /// <summary>A view whose root is a canvas: a button at (20, 10), a label held by the right and bottom edges.</summary>
        public static string CanvasFile(string folder)
        {
            Directory.CreateDirectory(folder);
            string file = Path.Combine(folder, "BoardView.Designer.cs");
            File.WriteAllText(file, @"// <auto-generated>
// Written by AtlasPlot.Designer: changes made here are lost when the designer saves.
// Write the code of BoardView in BoardView.cs.
// DesignSize: 600 x 400
// </auto-generated>
using AtlasPlot;
using AtlasPlot.Controls;

namespace Demo
{
    partial class BoardView
    {
        private Canvas root;
        private Button go;
        private TextBlock note;

        private void InitializeComponent()
        {
            this.root = new Canvas();
            this.go = new Button();
            this.note = new TextBlock();

            // root
            this.root.Children.Add(this.go);
            this.root.Children.Add(this.note);

            // go
            this.go.Content = ""Go"";
            this.go.Width = 100f;
            Canvas.SetLeft(this.go, 20d);
            Canvas.SetTop(this.go, 10d);

            // note
            this.note.Text = ""Bottom right"";
            Canvas.SetRight(this.note, 16d);
            Canvas.SetBottom(this.note, 12d);

            // BoardView
            this.Content = this.root;
        }
    }
}
");
            return file;
        }

        // a view with two buttons and a code-behind that names one of them
        /// <summary>A view whose root is a grid of an Auto row, a * row and an Auto row, a button in the first.</summary>
        internal static string GridFile(string folder)
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
            Directory.CreateDirectory(folder);
            string file = Path.Combine(folder, "RowsView.Designer.cs");
            File.WriteAllText(file, @"// <auto-generated>
// Written by AtlasPlot.Designer: changes made here are lost when the designer saves.
// Write the code of RowsView in RowsView.cs.
// DesignSize: 400 x 300
// </auto-generated>
using AtlasPlot;
using AtlasPlot.Controls;

namespace Demo
{
    partial class RowsView
    {
        private Grid root;
        private Button big;
        private TextBlock note;

        private void InitializeComponent()
        {
            this.root = new Grid();
            this.big = new Button();
            this.note = new TextBlock();

            // root
            this.root.RowDefinitions = new RowDefinitions(""Auto,*,Auto"");
            this.root.ColumnDefinitions = new ColumnDefinitions(""*,*"");
            this.root.Children.Add(this.big);
            this.root.Children.Add(this.note);

            // big
            this.big.Content = ""Big"";

            // note
            this.note.Text = ""Note"";
            Grid.SetRow(this.note, 1);

            // RowsView
            this.Content = this.root;
        }
    }
}
");
            return file;
        }

        // the files of UndoFiles in an old-style project that lists none of them
        internal static string ProjectFiles(string folder)
        {
            string file = UndoFiles(folder);
            File.WriteAllText(Path.Combine(folder, "Demo.csproj"), @"<?xml version=""1.0"" encoding=""utf-8""?>
<Project ToolsVersion=""15.0"" xmlns=""http://schemas.microsoft.com/developer/msbuild/2003"">
  <PropertyGroup>
    <RootNamespace>Demo</RootNamespace>
    <AssemblyName>Demo</AssemblyName>
  </PropertyGroup>
  <ItemGroup>
    <Compile Include=""Program.cs"" />
  </ItemGroup>
</Project>
");
            return file;
        }

        // the code page of Windows for western languages, where "ç" and "ã" are one byte each
        private static System.Text.Encoding Ansi1252()
        {
#if NETCORE
            System.Text.Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance);
#endif
            return System.Text.Encoding.GetEncoding(1252);
        }

        private void Encodings(string folder)
        {
            string file = ProjectFiles(folder), behind = Path.Combine(folder, "UndoView.cs"), csproj = Path.Combine(folder, "Demo.csproj");
            System.Text.Encoding ansi = Ansi1252();
            string code = File.ReadAllText(behind).Replace("this.ok.IsEnabled = true;", "this.ok.IsEnabled = true;   // ação: não mexer");
            string originalProject = File.ReadAllText(csproj);   // UndoView.cs not in it: a handler adds it
            var cases = new[]
            {
                new { Name = "Windows-1252", Encoding = ansi },
                new { Name = "UTF-8 with BOM", Encoding = (System.Text.Encoding)new System.Text.UTF8Encoding(true) },
                new { Name = "UTF-8 without BOM", Encoding = (System.Text.Encoding)new System.Text.UTF8Encoding(false) },
            };
            Func<System.Text.Encoding, string, byte[]> bytesOf = (e, t) => e.GetPreamble().Concat(e.GetBytes(t)).ToArray();
            foreach (var c in cases)
            {
                File.WriteAllBytes(behind, bytesOf(c.Encoding, code));
                var s = new DesignSession();
                s.Open(file);
                Func<string, bool> keeps = expected => File.ReadAllBytes(behind).SequenceEqual(bytesOf(c.Encoding, expected));
                s.SetHandler(s.Doc.Find("ok"), "Click", "ok_Click");
                string withHandler = c.Encoding.GetString(File.ReadAllBytes(behind).Skip(c.Encoding.GetPreamble().Length).ToArray());
                Check(withHandler.Contains("ação: não mexer") && withHandler.Contains("void ok_Click(") && keeps(withHandler), c.Name + ": a handler added, the accents and the encoding kept");
                s.Rename(s.Doc.Find("ok"), "okButton");
                string renamed = withHandler.Replace("this.ok.", "this.okButton.");
                Check(keeps(renamed), c.Name + ": renamed, the encoding kept");
                s.Undo();
                Check(keeps(withHandler), c.Name + ": the rename undone, the encoding kept");
                s.Redo();
                Check(keeps(renamed), c.Name + ": done again, the encoding kept");
                // after the user wrote in it: the rename backwards alone, in its encoding
                string written = renamed.Replace("private void ok_Click(", "private void Extra() { } // é\r\n        private void ok_Click(");
                File.WriteAllBytes(behind, bytesOf(c.Encoding, written));
                s.Undo();
                Check(keeps(written.Replace("this.okButton.", "this.ok.")), c.Name + ": undone after the user wrote in it, the encoding kept");
            }
            // a failed edit gives back the project byte for byte, its encoding and BOM too
            File.WriteAllBytes(behind, bytesOf(ansi, code));
            string projectText = originalProject.Replace("<RootNamespace>", "<!-- versão -->\r\n    <RootNamespace>");
            foreach (System.Text.Encoding e in new[] { ansi, new System.Text.UTF8Encoding(true) })
            {
                File.WriteAllBytes(csproj, bytesOf(e, projectText.Replace("utf-8", e is System.Text.UTF8Encoding ? "utf-8" : "windows-1252")));
                byte[] projectBytes = File.ReadAllBytes(csproj), behindBytes = File.ReadAllBytes(behind);
                var s = new DesignSession();
                s.Open(file);
                bool changedOnTheWay = false;
                s.BeforeWrite += (o, a) =>
                {
                    a.Cancel = a.Path == Path.GetFullPath(behind);
                    if (a.Cancel) changedOnTheWay = !File.ReadAllBytes(csproj).SequenceEqual(projectBytes);   // the project was written before
                };
                try { s.SetHandler(s.Doc.Find("cancel"), "Click", "cancel_Click"); } catch (OperationCanceledException) { }
                Check(File.ReadAllBytes(csproj).SequenceEqual(projectBytes) && File.ReadAllBytes(behind).SequenceEqual(behindBytes) && changedOnTheWay, "a failed edit: the project (" + e.WebName + ") and the code-behind as they were, byte for byte");
            }
        }

        private void UndoLocked(string folder)
        {
            string file = UndoFiles(folder), behind = Path.Combine(folder, "UndoView.cs");
            var s = new DesignSession();
            s.Open(file);
            s.Rename(s.Doc.Find("ok"), "okButton");
            string docText = DesignerFile.Write(s.Doc), behindText = File.ReadAllText(behind);
            Exception failed = null;
            using (new FileStream(behind, FileMode.Open, FileAccess.Read, FileShare.Read))   // another program has it open
            {
                try { s.Undo(); } catch (Exception e) { failed = e; }
            }
            if (failed == null && Environment.OSVersion.Platform != PlatformID.Win32NT)
            {
                Check(true, "(the file cannot be locked here: checked on Windows)");
                return;
            }
            Check(failed is IOException, "the undo fails while the code-behind is locked: " + (failed != null ? failed.GetType().Name : "no exception"));
            Check(DesignerFile.Write(s.Doc) == docText && File.ReadAllText(behind) == behindText && s.CanUndo && !s.CanRedo && s.Doc.Find("okButton") != null,
                "the document, undo, redo and the files as they were");
            s.Undo();
            Check(s.Doc.Find("ok") != null && !File.ReadAllText(behind).Contains("okButton") && s.CanRedo, "the file let go: the undo works");
        }

        private void IconRefused(string folder)
        {
            string file = ProjectFiles(folder), csproj = Path.Combine(folder, "Demo.csproj"), icons = Path.Combine(folder, "Icons");
            byte[] svg = System.Text.Encoding.UTF8.GetBytes("<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 16 16'><rect width='16' height='16'/></svg>");
            byte[] other = System.Text.Encoding.UTF8.GetBytes("<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 16 16'><circle cx='8' cy='8' r='8'/></svg>");
            string projectText = File.ReadAllText(csproj);
            var s = new DesignSession();
            s.Open(file);
            s.BeforeWrite += (o, a) => a.Cancel = true;
            Exception failed = null;
            try { s.ImportIcon(s.Doc.Find("ok"), "Icon", "star.svg", svg); } catch (Exception e) { failed = e; }
            Check(failed is OperationCanceledException && !File.Exists(Path.Combine(icons, "star.svg")) && !Directory.Exists(icons) && File.ReadAllText(csproj) == projectText && !s.CanUndo,
                "refused: no image copied, no folder made, the project as it was (" + (failed != null ? failed.GetType().Name : "no exception") + ")");
            // an image that was there stays, the same one or another of that name
            Directory.CreateDirectory(icons);
            File.WriteAllBytes(Path.Combine(icons, "star.svg"), svg);
            try { s.ImportIcon(s.Doc.Find("ok"), "Icon", "star.svg", svg); } catch (OperationCanceledException) { }
            try { s.ImportIcon(s.Doc.Find("ok"), "Icon", "star.svg", other); } catch (OperationCanceledException) { }
            Check(File.ReadAllBytes(Path.Combine(icons, "star.svg")).SequenceEqual(svg) && Directory.GetFiles(icons).Length == 1, "an image that was there is kept, and the other one (star2.svg) not left");
        }

        private void Templates(string folder)
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
            Directory.CreateDirectory(folder);
            var s = new DesignSession();
            foreach (string name in ViewTemplates.Names)
            {
                string cls = "T" + name.Replace(" ", "");
                string made = s.CreateView(Path.Combine(folder, cls + ".cs"), name);
                string text = File.ReadAllText(made);
                s.Open(made);
                Check(text == DesignerFile.Write(DesignerFile.Read(text)) && s.Doc.ClassName == cls && s.Doc.Root != null && !s.IsDirty && (WithNativeSkia ? s.Last.Error == null && s.Doc.Nodes.All(n => n.Problems.Count == 0) : true),
                    "the template " + name + ": written as the designer writes it, drawn: " + s.Last.Error + " " + string.Join("; ", s.Doc.Nodes.SelectMany(n => n.Problems)));
            }
            Check(File.ReadAllText(Path.Combine(folder, "TWindowwitharibbon.Designer.cs")).Contains("this.ribbon.Tabs.Add(this.homeTab);")
                && File.ReadAllText(Path.Combine(folder, "TDialog.Designer.cs")).Contains("this.okButton.Content = \"OK\";")
                && File.ReadAllText(Path.Combine(folder, "TStack.Designer.cs")).Contains("this.root = new StackPanel();"), "each has what it says");
            string window = File.ReadAllText(Path.Combine(folder, "TWindowwithatitlebar.Designer.cs")), dialog = File.ReadAllText(Path.Combine(folder, "TDialogwithatitlebar.Designer.cs"));
            Check(window.Contains("DockPanel.SetDock(this.titleBar, Dock.Top);") && window.Contains("this.titleBar.Title = \"TWindowwithatitlebar\";") && window.IndexOf("this.root.Children.Add(this.titleBar);", StringComparison.Ordinal) < window.IndexOf("this.root.Children.Add(this.ribbon);", StringComparison.Ordinal)
                && dialog.Contains("this.titleBar.ShowMaximize = false;") && dialog.Contains("this.body.Children.Add(this.buttons);"), "the templates with a title bar: the bar first, the dialog with only its close button");
            s.Open(Path.Combine(folder, "TDialogwithatitlebar.Designer.cs"));
            Check(s.HasTitleBar, "a view of that template has its title bar");
        }

        private void GridLengths(string folder)
        {
            string file = GridFile(folder);
            var s = new DesignSession();
            s.Open(file);
            DesignNode grid = s.Doc.Root;
            s.SetGridLengths(grid, true, new[] { "Auto", "Auto", "*", "Auto" }, insertedAt: 1);
            Check(grid.Get("RowDefinitions") == "new RowDefinitions(\"Auto,Auto,*,Auto\")" && s.Doc.Find("note").GetAttached("Row") == "2" && s.Doc.Find("big").GetAttached("Row") == null,
                "a row inserted: the controls below move down: " + grid.Get("RowDefinitions") + " note " + s.Doc.Find("note").GetAttached("Row"));
            s.SetAttached(s.Doc.Find("big"), "Grid", "RowSpan", "3");
            s.SetGridLengths(grid, true, new[] { "Auto", "*", "Auto" }, removedAt: 1);
            Check(s.Doc.Find("note").GetAttached("Row") == "1" && s.Doc.Find("big").GetAttached("RowSpan") == "2", "a row removed: they move up, a span over it shrinks");
            s.SetGridLengths(grid, false, new[] { "*", "120", "*" }, insertedAt: 1);
            Check(grid.Get("ColumnDefinitions") == "new ColumnDefinitions(\"*,120,*\")", "a column inserted");
            bool refused = false;
            try { s.SetGridLengths(grid, false, new[] { "wide" }); } catch (Exception) { refused = true; }
            Check(refused && grid.Get("ColumnDefinitions") == "new ColumnDefinitions(\"*,120,*\")", "a length that is not one refused");
            s.Undo();
            Check(grid.Get("ColumnDefinitions") == null || s.Doc.Root.Get("ColumnDefinitions") == "new ColumnDefinitions(\"*,*\")", "undone in one step");
        }

        private void ChangeAndWrap(string folder)
        {
            string file = UndoFiles(folder);
            var s = new DesignSession();
            s.Open(file);
            Func<string> text = () => DesignerFile.Write(s.Doc);
            Func<string, bool> roundTrip = t => DesignerFile.Write(DesignerFile.Read(t)) == t;
            string start = text();

            s.ChangeType(s.Doc.Root, typeof(Grid));
            Check(s.Doc.Root.TypeName == "Grid" && s.Doc.Root.Children.Count == 2 && text().Contains("this.root = new Grid();") && text().Contains("this.root.Children.Add(this.ok);") && roundTrip(text()),
                "the root changed to a Grid, its controls kept");
            s.SetAttached(s.Doc.Find("cancel"), "Grid", "Row", "1");
            s.ChangeType(s.Doc.Root, typeof(DockPanel));
            Check(s.Doc.Root.TypeName == "DockPanel" && s.Doc.Find("cancel").GetAttached("Row") == null && !text().Contains("Grid.SetRow"), "to a DockPanel: what was for the grid goes");
            bool refused = false;
            try { s.ChangeType(s.Doc.Root, typeof(Border)); } catch (InvalidOperationException) { refused = true; }
            Check(refused && s.Doc.Root.TypeName == "DockPanel", "not to a Border, which holds one control");

            DesignNode border = s.Wrap(new[] { s.Doc.Find("ok") }, typeof(Border));
            Check(border.Parent == s.Doc.Root && s.Doc.Root.Children.IndexOf(border) == 0 && s.Doc.Find("ok").Parent == border && text().Contains("this." + border.Field + ".Child = this.ok;") && s.Selected == border && roundTrip(text()),
                "a control put in a Border, where it was: " + border.Field);
            DesignNode stack = s.Wrap(new[] { border, s.Doc.Find("cancel") }, typeof(StackPanel));
            Check(stack.Children.Count == 2 && stack.Parent == s.Doc.Root && s.Doc.Root.Children.Count == 1, "two controls put in a StackPanel");
            DesignNode outer = s.Wrap(new[] { s.Doc.Root }, typeof(ScrollViewer));
            Check(s.Doc.Root == outer && outer.Children[0].Field == "root" && text().Contains("this.Content = this." + outer.Field + ";") && roundTrip(text()), "the root put in a ScrollViewer: it is the root now");

            s.Unwrap(outer);
            Check(s.Doc.Root.Field == "root" && text().Contains("this.Content = this.root;"), "the ScrollViewer removed: the root again");
            s.Unwrap(stack);
            s.Unwrap(border);
            Check(s.Doc.Root.Children.Select(c => c.Field).SequenceEqual(new[] { "ok", "cancel" }) && s.Doc.Find("ok").Parent == s.Doc.Root, "the panels removed, the controls where they were");
            while (s.CanUndo) s.Undo();
            Check(text() == DesignerFile.Write(DesignerFile.Read(start)), "all undone");
        }

        private void CreateWithoutOpening(string folder)
        {
            string file = ProjectFiles(folder);
            var s = new DesignSession();
            s.Open(file);
            s.SetValue(s.Doc.Find("ok"), "Width", 120f);
            int changed = 0, selection = 0;
            s.Changed += (o, e) => changed++;
            s.SelectionChanged += (o, e) => selection++;
            string made = s.CreateView(Path.Combine(folder, "Second.cs"));
            Check(made == Path.Combine(folder, "Second.Designer.cs") && File.Exists(made) && File.ReadAllText(Path.Combine(folder, "Second.cs")).Contains("class Second"), "the two files of the new view made");
            string csproj = File.ReadAllText(Path.Combine(folder, "Demo.csproj"));
            Check(csproj.Contains(@"<Compile Include=""Second.cs"" />") && csproj.Contains("<DependentUpon>Second.cs</DependentUpon>"), "and added to the project");
            Check(s.FilePath == Path.GetFullPath(file) && s.Doc.ClassName == "UndoView" && s.IsDirty && s.CanUndo && s.Doc.Find("ok").Get("Width") == "120f" && changed == 0 && selection == 0,
                "the view open stays open, unsaved, its undo kept");
            var other = new DesignSession();
            other.Open(made);
            Check(other.Doc.ClassName == "Second" && other.Doc.Namespace == "Demo" && !other.IsDirty, "the new view opens, saved");
        }

        private void SharedSettings(string folder)
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
            string file = Path.Combine(folder, "settings.txt");
            var a = new AtlasPlot.Designer.Ui.DesignerSettings(file);
            var b = new AtlasPlot.Designer.Ui.DesignerSettings(file);
            a.LightDesigner = true;
            b.HideLayoutLines = true;
            var c = new AtlasPlot.Designer.Ui.DesignerSettings(file);
            Check(c.LightDesigner && c.HideLayoutLines, "a change of one designer does not undo the other's");
            Check(b.LightDesigner, "and the other sees it when it writes");
            a.AddRecent(@"C:\one.Designer.cs");
            b.AddRecent(@"C:\two.Designer.cs");
            a.AddRecent(@"C:\three.Designer.cs");
            List<string> recent = new AtlasPlot.Designer.Ui.DesignerSettings(file).RecentFiles;
            Check(recent.SequenceEqual(new[] { @"C:\three.Designer.cs", @"C:\two.Designer.cs", @"C:\one.Designer.cs" }), "the recent files of both, newest first: " + string.Join(" ", recent));
            // at the same time: each writes its own key many times, neither is lost
            var t1 = new System.Threading.Thread(() => { for (int i = 0; i < 40; i++) a.IconFolder = @"C:\icons" + i; });
            var t2 = new System.Threading.Thread(() => { for (int i = 0; i < 40; i++) b.DarkPreview = i % 2 == 1; });
            t1.Start(); t2.Start(); t1.Join(); t2.Join();
            var d = new AtlasPlot.Designer.Ui.DesignerSettings(file);
            Check(d.IconFolder == @"C:\icons39" && d.DarkPreview && d.LightDesigner && d.HideLayoutLines && d.RecentFiles.Count == 3, "written at the same time, every key kept");
        }

        private void EditedEvents(string folder)
        {
            string file = UndoFiles(folder), behind = Path.Combine(folder, "UndoView.cs");
            var s = new DesignSession();
            var edited = new List<string>();
            bool rebuilt = false;
            s.Changed += (o, e) => rebuilt = true;
            s.Edited += (o, e) => { Check(rebuilt, "raised after the preview was made again"); edited.Add(e.What); };
            s.Open(file);
            Check(edited.Count == 0, "not raised by opening");
            rebuilt = false;
            s.SetValue(s.Doc.Find("ok"), "Width", 120f);
            Check(edited.Count == 1 && edited[0].Contains("Width"), "raised once by an edit, with its text: " + string.Join(" | ", edited));
            s.Undo();
            s.Redo();
            s.Selected = s.Doc.Find("cancel");
            s.SelectAll(new[] { s.Doc.Find("ok"), s.Doc.Find("cancel") });
            s.Scale = 2;
            s.Save();
            s.Reload();
            Check(edited.Count == 1, "not by undo, redo, the selection, the zoom, saving or reading again");
            s.BeforeWrite += (o, e) => e.Cancel = true;
            try { s.Rename(s.Doc.Find("ok"), "okButton"); } catch (OperationCanceledException) { }
            Check(edited.Count == 1 && s.Doc.Find("ok") != null, "not by an edit that failed");
            s.Open(file);
            s.UndoLimit = 3;
            for (int i = 0; i < 5; i++) s.SetValue(s.Doc.Find("ok"), "Width", 100f + i);
            int undone = 0;
            while (s.CanUndo) { s.Undo(); undone++; }
            Check(edited.Count == 6 && undone == 3 && s.Doc.Find("ok").Get("Width") == "101f", "the undo kept as long as UndoLimit asks: " + undone);
            s.UndoLimit = 0;
            for (int i = 0; i < 5; i++) s.SetValue(s.Doc.Find("ok"), "Width", 200f + i);
            undone = 0;
            while (s.CanUndo) { s.Undo(); undone++; }
            Check(undone == 5 && new DesignSession().UndoLimit == 200, "0: no limit; 200 by default");
        }

        private void HandlerEvents(string folder)
        {
            string file = UndoFiles(folder), behind = Path.Combine(folder, "UndoView.cs");
            var s = new DesignSession();
            s.Open(file);
            var ready = new List<HandlerReadyEventArgs>();
            s.HandlerReady += (o, e) => ready.Add(e);
            s.SetHandler(s.Doc.Find("ok"), "Click", "ok_Click");
            string[] lines = File.ReadAllLines(behind);
            Check(ready.Count == 1 && ready[0].Path == Path.GetFullPath(behind) && ready[0].Handler == "ok_Click" && ready[0].Line > 0 && lines[ready[0].Line - 1].Contains("void ok_Click("),
                "raised when a handler is made, at the line of its method: " + (ready.Count > 0 ? ready[0].Line : -1));
            Check(s.GoToHandler(s.Doc.Find("ok"), "Click") && ready.Count == 2 && ready[1].Line == ready[0].Line, "and when the user goes to it");
            Check(!s.GoToHandler(s.Doc.Find("cancel"), "Click") && ready.Count == 2, "not for an event with no handler");
            s.SetHandler(s.Doc.Find("cancel"), "Click", "ok_Click");
            Check(ready.Count == 3 && ready[2].Line == ready[0].Line && File.ReadAllLines(behind).Count(l => l.Contains("void ok_Click(")) == 1, "a handler that is there: the line of the method, not made again");
            s.Undo();
            Check(ready.Count == 3 && File.ReadAllText(behind).Contains("void ok_Click("), "not by undo, which leaves the method");
        }

        private void BeforeWriteCancel(string folder)
        {
            string file = ProjectFiles(folder), behind = Path.Combine(folder, "UndoView.cs"), csproj = Path.Combine(folder, "Demo.csproj");
            string behindText = File.ReadAllText(behind), projectText = File.ReadAllText(csproj);
            var s = new DesignSession();
            s.Open(file);
            string docText = DesignerFile.Write(s.Doc);
            var asked = new List<string>();
            Func<string, bool> refuse = p => false;
            s.BeforeWrite += (o, e) => { asked.Add(e.Path); e.Cancel = refuse(e.Path); };
            int edited = 0;
            s.Edited += (o, e) => edited++;
            Func<bool> asBefore = () => DesignerFile.Write(s.Doc) == docText && !s.CanUndo && !s.CanRedo && !s.IsDirty && edited == 0
                && File.ReadAllText(behind) == behindText && File.ReadAllText(csproj) == projectText;

            // the code-behind refused, after the project was changed: the project as it was too
            refuse = p => p == Path.GetFullPath(behind);
            Exception failed = null;
            try { s.SetHandler(s.Doc.Find("ok"), "Click", "ok_Click"); } catch (Exception e) { failed = e; }
            Check(failed is OperationCanceledException, "a handler refused: the edit fails (" + (failed != null ? failed.GetType().Name : "no exception") + ")");
            Check(asked.Contains(Path.GetFullPath(csproj)) && asked.Contains(Path.GetFullPath(behind)), "asked for the project and the code-behind");
            Check(asBefore() && s.Doc.Find("ok").Events.Count == 0, "document, undo and files as they were");

            // a code-behind to make, refused: not made
            File.Delete(behind);
            failed = null;
            try { s.SetHandler(s.Doc.Find("ok"), "Click", "ok_Click"); } catch (Exception e) { failed = e; }
            Check(failed is OperationCanceledException && !File.Exists(behind) && File.ReadAllText(csproj) == projectText && !s.CanUndo, "a code-behind to make, refused: not made");
            File.WriteAllText(behind, behindText);

            // allowed: done, as with no one asked
            refuse = p => false;
            asked.Clear();
            s.SetHandler(s.Doc.Find("ok"), "Click", "ok_Click");
            Check(File.ReadAllText(behind).Contains("void ok_Click(") && File.ReadAllText(csproj).Contains(@"<Compile Include=""UndoView.cs"" />") && s.CanUndo && edited == 1, "allowed: the handler made");

            // a rename: refused, nothing; its undo refused, still renamed
            refuse = p => true;
            failed = null;
            try { s.Rename(s.Doc.Find("ok"), "okButton"); } catch (Exception e) { failed = e; }
            Check(failed is OperationCanceledException && s.Doc.Find("ok") != null && !File.ReadAllText(behind).Contains("okButton"), "a rename refused: nothing renamed");
            refuse = p => false;
            s.Rename(s.Doc.Find("ok"), "okButton");
            refuse = p => true;
            failed = null;
            try { s.Undo(); } catch (Exception e) { failed = e; }
            Check(failed is OperationCanceledException && s.Doc.Find("okButton") != null && File.ReadAllText(behind).Contains("okButton") && s.CanUndo && !s.CanRedo, "its undo refused: still renamed in both files");
            refuse = p => false;
            s.Undo();
            Check(s.Doc.Find("ok") != null && !File.ReadAllText(behind).Contains("okButton"), "allowed: undone in both");

            // nobody asked: as before
            var plain = new DesignSession();
            plain.Open(file);
            plain.Rename(plain.Doc.Find("ok"), "okButton");
            Check(File.ReadAllText(behind).Contains("okButton"), "with no one on BeforeWrite, the files are changed at once");
        }

        internal static string UndoFiles(string folder)
        {
            if (Directory.Exists(folder))
            {
                foreach (string f in Directory.GetFiles(folder)) File.SetAttributes(f, FileAttributes.Normal);
                Directory.Delete(folder, true);
            }
            Directory.CreateDirectory(folder);
            string file = Path.Combine(folder, "UndoView.Designer.cs");
            File.WriteAllText(file, @"// <auto-generated>
// Written by AtlasPlot.Designer: changes made here are lost when the designer saves.
// Write the code of UndoView in UndoView.cs.
// DesignSize: 400 x 300
// </auto-generated>
using AtlasPlot;
using AtlasPlot.Controls;

namespace Demo
{
    partial class UndoView
    {
        private StackPanel root;
        private Button ok;
        private Button cancel;


        private void InitializeComponent()
        {
            this.root = new StackPanel();
            this.ok = new Button();
            this.cancel = new Button();

            // root
            this.root.Children.Add(this.ok);
            this.root.Children.Add(this.cancel);

            // ok
            this.ok.Content = ""OK"";

            // cancel
            this.cancel.Content = ""Cancel"";

            // UndoView
            this.Content = this.root;
        }
    }
}
");
            File.WriteAllText(Path.Combine(folder, "UndoView.cs"), "using AtlasPlot.Controls;\n\nnamespace Demo\n{\n    public partial class UndoView : UserControl\n    {\n        public UndoView()\n        {\n            InitializeComponent();\n            this.ok.IsEnabled = true;\n        }\n    }\n}\n");
            return file;
        }

        private void UndoRename(string folder)
        {
            string file = UndoFiles(folder), behind = Path.Combine(folder, "UndoView.cs");
            string original = File.ReadAllText(behind);
            var s = new DesignSession();
            s.Open(file);
            s.Rename(s.Doc.Find("ok"), "okButton");
            Check(File.ReadAllText(behind).Contains("this.okButton.IsEnabled"), "a rename renames in the code-behind");
            s.Undo();
            string after = File.ReadAllText(behind);
            Check(s.Doc.Find("ok") != null && after == original, "undone: the code-behind as it was, the same name in both files: " + (after.Contains("okButton") ? "the code-behind still says okButton" : "ok"));
            s.Redo();
            Check(s.Doc.Find("okButton") != null && File.ReadAllText(behind).Contains("this.okButton.IsEnabled"), "done again: renamed in both files");
            // the user writes in the code-behind after the rename: undo renames back without losing it
            File.WriteAllText(behind, File.ReadAllText(behind).Replace("    }\n}", "\n        private void Extra() { this.okButton.Focus(); }\n    }\n}"));
            s.Undo();
            after = File.ReadAllText(behind);
            Check(s.Doc.Find("ok") != null && after.Contains("this.ok.IsEnabled") && after.Contains("private void Extra() { this.ok.Focus(); }") && !after.Contains("okButton"), "undone after the code-behind changed: renamed back, what was written kept");
            s.Redo();
            after = File.ReadAllText(behind);
            Check(after.Contains("this.okButton.IsEnabled") && after.Contains("this.okButton.Focus()"), "and done again");
        }

        private void FailingEdit(string folder)
        {
            string file = UndoFiles(folder), behind = Path.Combine(folder, "UndoView.cs");
            var s = new DesignSession();
            s.Open(file);
            s.SetValue(s.Doc.Find("ok"), "Width", 120f);
            s.SelectAll(new[] { s.Doc.Find("ok"), s.Doc.Find("cancel") });
            bool dirty = s.IsDirty;
            string before = DesignerFile.Write(s.Doc);
            // the code-behind cannot be written (a folder of its name): the edit fails half way, the handler in the document
            string kept = File.ReadAllText(behind);
            File.Delete(behind);
            Directory.CreateDirectory(behind);
            Exception failed = null;
            try { s.SetHandler(s.Doc.Find("ok"), "Click", "ok_Click"); }
            catch (Exception e) { failed = e; }
            finally { Directory.Delete(behind); File.WriteAllText(behind, kept); }
            Check(failed != null, "the edit failed: " + (failed != null ? failed.GetType().Name : "it did not"));
            Check(DesignerFile.Write(s.Doc) == before && s.Doc.Find("ok").Events.Count == 0, "the document as before: " + (s.Doc.Find("ok").Events.Count > 0 ? "the handler is still in it" : "ok"));
            Check(s.IsDirty == dirty, "unsaved as before");
            IList<DesignNode> sel = s.Selection;
            Check(sel.Count == 2 && sel[0].Field == "ok" && sel[1].Field == "cancel" && sel.All(n => s.Doc.Nodes.Contains(n)), "the selection as before, of the nodes of the document");
            s.Undo();
            Check(s.Doc.Find("ok").Get("Width") == null, "one undo goes back before the last edit that was done: " + (s.Doc.Find("ok").Get("Width") != null ? "an undo was spent on the failed edit" : "ok"));
        }

        private void UndoToSaved(string folder)
        {
            string file = UndoFiles(folder);   // written by hand: two blank lines the designer does not write
            var s = new DesignSession();
            s.Open(file);
            Check(!s.IsDirty, "opened: saved");
            s.SetValue(s.Doc.Find("ok"), "Width", 120f);
            Check(s.IsDirty, "an edit: unsaved");
            s.Undo();
            Check(!s.IsDirty, "undone back to the file opened: saved");
            s.Redo();
            Check(s.IsDirty, "done again: unsaved");
            s.Save();
            Check(!s.IsDirty, "saved");
            s.Undo();
            Check(s.IsDirty, "undone past the save: unsaved");
            s.Redo();
            Check(!s.IsDirty, "done again up to the save: saved");
        }

        private void CanvasView(string folder)
        {
            string file = CanvasFile(folder);
            var s = new DesignSession();
            s.Open(file);
            Func<string, DesignNode> f = name => s.Doc.Find(name);
            Check(s.Last.Error == null && s.Doc.Nodes.All(n => n.Problems.Count == 0), "a canvas drawn: " + s.Last.Error + " " + string.Join("; ", s.Doc.Nodes.SelectMany(n => n.Problems)));
            NodeInfo root = f("root").Info, go = f("go").Info, note = f("note").Info;
            Check(Math.Abs(go.Left - root.Left - 20) < 1 && Math.Abs(go.Top - root.Top - 10) < 1 && Math.Abs(root.Right - note.Right - 16) < 1 && Math.Abs(root.Bottom - note.Bottom - 12) < 1, "each child at its distances to the edges");
            Check(DesignSession.CanvasName(f("root")) == "Canvas" && f("root").Slot == "Children", "a canvas is a panel");
            s.Selected = f("go");
            AttachedDescription left = s.Last.Attached.FirstOrDefault(a => a.Name == "Left"), right = s.Last.Attached.FirstOrDefault(a => a.Name == "Right");
            Check(left != null && left.Kind == PropertyKind.Double && left.ValueText == "20" && right != null && right.ValueText == "", "its edges in the inspector: held by the left (20), not by the right");
            s.PlaceInCanvas(f("go"), 40, null, double.NaN, null);
            Check(f("go").GetAttached("Left") == "40d" && f("go").GetAttached("Top") == "10d" && f("go").GetAttached("Right") == null, "placed again, in one step");
            s.PlaceInCanvas(f("go"), null, null, 30, null);
            Check(f("go").GetAttached("Right") == "30d", "held by the right edge too");
            s.Undo();
            s.Undo();
            Check(f("go").GetAttached("Left") == "20d", "undone");

            ToolboxEntry check = s.Host.Toolbox(DesignerFile.Write(s.Doc), s.FilePath).First(e => e.Name == "CheckBox");
            DesignNode added = s.Insert(check, f("root"), -1, -1, -1, 120, 200);
            Check(added.GetAttached("Left") == "120d" && added.GetAttached("Top") == "200d" && Math.Abs(added.Info.Left - root.Left - 120) < 1, "a control dropped on a canvas goes where it was dropped");
            s.Resize(f("note"), 150f, null, null, null, null, null, "Grid", null, null, 10, null);
            Check(f("note").Get("Width") == "150f" && f("note").GetAttached("Right") == "10d", "a resize in a canvas keeps the edges it is held by");
        }

        private void Ribbons(string folder)
        {
            Directory.CreateDirectory(folder);
            string file = Path.Combine(folder, "ShellView.Designer.cs");
            string text = @"// <auto-generated>
// Written by AtlasPlot.Designer: changes made here are lost when the designer saves.
// Write the code of ShellView in ShellView.cs.
// DesignSize: 800 x 400
// </auto-generated>
using AtlasPlot;
using AtlasPlot.Controls;

namespace Demo
{
    partial class ShellView
    {
        private DockPanel root;
        private Menu menu;
        private MenuItem fileItem;
        private MenuItem exitItem;
        private Ribbon ribbon;
        private RibbonTab homeTab;
        private RibbonGroup fileGroup;
        private RibbonButton openButton;
        private RibbonButton saveButton;
        private RibbonTab viewTab;
        private RibbonGroup zoomGroup;
        private TextBlock body;

        private void InitializeComponent()
        {
            this.root = new DockPanel();
            this.menu = new Menu();
            this.fileItem = new MenuItem();
            this.exitItem = new MenuItem();
            this.ribbon = new Ribbon();
            this.homeTab = new RibbonTab();
            this.fileGroup = new RibbonGroup();
            this.openButton = new RibbonButton();
            this.saveButton = new RibbonButton();
            this.viewTab = new RibbonTab();
            this.zoomGroup = new RibbonGroup();
            this.body = new TextBlock();

            // root
            this.root.Children.Add(this.menu);
            this.root.Children.Add(this.ribbon);
            this.root.Children.Add(this.body);

            // menu
            DockPanel.SetDock(this.menu, Dock.Top);
            this.menu.Items.Add(this.fileItem);

            // fileItem
            this.fileItem.Header = ""File"";
            this.fileItem.Items.Add(this.exitItem);

            // exitItem
            this.exitItem.Header = ""Exit"";

            // ribbon
            DockPanel.SetDock(this.ribbon, Dock.Top);
            this.ribbon.Tabs.Add(this.homeTab);
            this.ribbon.Tabs.Add(this.viewTab);

            // homeTab
            this.homeTab.Header = ""Home"";
            this.homeTab.Groups.Add(this.fileGroup);

            // fileGroup
            this.fileGroup.Header = ""File"";
            this.fileGroup.Items.Add(this.openButton);
            this.fileGroup.Items.Add(this.saveButton);

            // openButton
            this.openButton.Text = ""Open"";

            // saveButton
            this.saveButton.Text = ""Save"";
            this.saveButton.Size = RibbonItemSize.Medium;

            // viewTab
            this.viewTab.Header = ""View"";
            this.viewTab.Groups.Add(this.zoomGroup);

            // zoomGroup
            this.zoomGroup.Header = ""Zoom"";

            // body
            this.body.Text = ""The page"";

            // ShellView
            this.Content = this.root;
        }
    }
}
";
            File.WriteAllText(file, text);
            DesignDocument d = DesignerFile.Read(text);
            Check(d.Find("ribbon").Slot == "Tabs" && d.Find("homeTab").Slot == "Groups" && d.Find("fileGroup").Slot == "Items" && d.Find("fileItem").Slot == "Items"
                && d.Find("fileGroup").Children.Count == 2 && d.Find("fileItem").Children[0].Field == "exitItem", "the tabs, groups and items read as a tree");
            Check(DesignerFile.Write(d).Replace("\r\n", "\n") == text.Replace("\r\n", "\n"), "and written again as they were");

            var s = new DesignSession();
            s.Open(file);
            Func<string, DesignNode> f = name => s.Doc.Find(name);
            Check(s.Last.Error == null && s.Doc.Nodes.All(n => n.Problems.Count == 0), "drawn with nothing wrong: " + s.Last.Error + " " + string.Join("; ", s.Doc.Nodes.SelectMany(n => n.Problems)));
            Check(f("homeTab").Info.Kind == "RibbonTab" && f("homeTab").Info.Accepts == "RibbonGroup" && f("ribbon").Info.Accepts == "RibbonTab" && f("fileGroup").Info.Accepts == "RibbonItem" && f("fileItem").Info.Accepts == "MenuItem", "what each part is and holds");
            Check(f("openButton").Info.Shown && f("fileGroup").Info.Shown && f("homeTab").Info.Shown && f("fileItem").Info.Shown && !f("zoomGroup").Info.Shown,
                "where the parts are drawn: those of the tab shown, the titles of the tabs, the items of the menu bar");
            int redrawn = 0;
            EventHandler counted = (o, e) => redrawn++;
            s.Changed += counted;
            s.Selected = f("viewTab");
            Check(redrawn == 1 && f("zoomGroup").Info.Shown && !f("openButton").Info.Shown, "a tab selected on the page: the page drawn again on that tab, with no edit");
            s.Selected = f("body");
            Check(redrawn == 1 && f("zoomGroup").Info.Shown, "another control selected: the ribbon stays on that tab");
            s.Selected = f("homeTab");
            Check(redrawn == 2 && f("openButton").Info.Shown && !f("zoomGroup").Info.Shown, "the first tab selected again: shown again");
            s.Changed -= counted;
            s.Selected = f("zoomGroup");
            Check(f("zoomGroup").Info.Shown && !f("openButton").Info.Shown, "a group of another tab selected: the ribbon shows its tab: zoom " + f("zoomGroup").Info.Shown + " " + f("zoomGroup").Info.Left + "-" + f("zoomGroup").Info.Right + ", open " + f("openButton").Info.Shown + ", view tab " + f("viewTab").Info.Shown);

            ToolboxEntry[] box = s.Host.Toolbox(DesignerFile.Write(s.Doc), s.FilePath);
            ToolboxEntry button = box.FirstOrDefault(e => e.Name == "RibbonButton"), group = box.FirstOrDefault(e => e.Name == "RibbonGroup"), item = box.FirstOrDefault(e => e.Name == "MenuItem");
            Check(button != null && group != null && item != null && button.Group == "Ribbon and menus" && button.Kind == "RibbonItem" && group.Kind == "RibbonGroup", "the toolbox has the parts of ribbons and menus");
            DesignNode added = s.Insert(button, f("fileGroup"));
            Check(added.Field == "ribbonButton1" && added.Get("Text") == "\"ribbonButton1\"" && DesignerFile.Write(s.Doc).Contains("this.fileGroup.Items.Add(this.ribbonButton1);"), "a button added to a group shows its name");
            bool refused = false;
            try { s.Insert(button, f("ribbon")); } catch (InvalidOperationException) { refused = true; }
            Check(refused, "a ribbon takes tabs, not buttons");
            DesignNode newGroup = s.Insert(group, f("viewTab"));
            s.Move(added, newGroup);
            Check(newGroup.Children.Count == 1 && f("fileGroup").Children.Count == 2, "a button moved to another group");
            List<DesignNode> pasted = s.Paste(s.Copy(new[] { f("fileGroup") }), f("openButton"));
            Check(pasted.Count == 1 && pasted[0].Parent == f("homeTab") && pasted[0].Children.Count == 2, "a group pasted on a button goes in its tab: " + (pasted.Count > 0 && pasted[0].Parent != null ? pasted[0].Parent.Field : "nowhere"));
            DesignNode sub = s.Insert(item, f("fileItem"), 0);
            Check(f("fileItem").Children[0] == sub && sub.Get("Header") == "\"menuItem1\"", "an item in a menu");
        }

        private void TitleBars(string folder)
        {
            Directory.CreateDirectory(folder);
            string file = Path.Combine(folder, "BarView.Designer.cs");
            File.WriteAllText(file, @"using AtlasPlot;
using AtlasPlot.Controls;

namespace Demo
{
    partial class BarView
    {
        private Grid root;
        private Button ok;

        private void InitializeComponent()
        {
            this.root = new Grid();
            this.ok = new Button();

            // root
            this.root.Children.Add(this.ok);

            // ok
            this.ok.Content = ""OK"";

            // BarView
            this.Content = this.root;
        }
    }
}");
            var s = new DesignSession();
            s.Open(file);
            Check(!s.HasTitleBar, "no title bar at first");
            DesignNode bar = s.AddTitleBar();
            string written = DesignerFile.Write(s.Doc);
            DesignNode top = s.Doc.Root;
            Check(s.HasTitleBar && top.TypeName.EndsWith("DockPanel", StringComparison.Ordinal) && top.Children.Count == 2 && top.Children[0] == bar && top.Children[1].Field == "root", "a Grid root goes into a DockPanel below the bar");
            Check(written.Contains("DockPanel.SetDock(this." + bar.Field + ", Dock.Top);") && written.Contains("this." + bar.Field + ".Title = \"BarView\";") && written.Contains("this.Content = this." + top.Field + ";"), "docked at the top, titled with the view's name: " + written);
            // a control docked into the DockPanel, before the one that fills the rest (a drop near the edge of the root)
            DesignNode status = s.Insert(typeof(TextBlock), top, 1);
            s.Move(status, top, 1, "Bottom");
            written = DesignerFile.Write(s.Doc);
            Check(top.Children.Count == 3 && top.Children[1] == status && top.Children[2].Field == "root", "docked before the root, which still fills: " + string.Join(",", top.Children.Select(c => c.Field)));
            Check(written.Contains("DockPanel.SetDock(this." + status.Field + ", Dock.Bottom);"), "docked at the bottom: " + written);
            s.Undo();
            s.Undo();
            bool refused = false;
            try { s.AddTitleBar(); } catch (InvalidOperationException) { refused = true; }
            Check(refused, "one title bar is enough");
            s.Undo();
            Check(!s.HasTitleBar && s.Doc.Root.Field == "root", "one undo takes both away");
            Check(s.OtherTheme == null, "one theme drawn by default");
            s.BothThemes = true;
            s.Rebuild();
            Check(s.OtherTheme != null, "both themes: the other one drawn too");
            if (WithNativeSkia) Check(s.OtherTheme.Pixels != null && s.Last.Pixels != null && !s.OtherTheme.Pixels.SequenceEqual(s.Last.Pixels), "and it looks different");
            s.BothThemes = false;
            s.Rebuild();
            Check(s.OtherTheme == null, "and not any more");
        }

        private void XmlDescriptions()
        {
            var summary = System.Xml.Linq.XElement.Parse("<summary>\n  The text, as <see cref=\"P:AtlasPlot.Controls.TextBox.Text\"/> and <c>Run()</c>\n  say: <see langword=\"null\"/> for none.\n</summary>");
            Check(DesignTypes.PlainText(summary) == "The text, as TextBox.Text and Run() say: null for none.", "a summary as plain text: " + DesignTypes.PlainText(summary));
            string xml = System.IO.Path.ChangeExtension(typeof(AtlasPlot.Controls.TextBlock).Assembly.Location, ".xml");
            if (File.Exists(xml))
            {
                string d = DesignTypes.DescriptionOf(typeof(AtlasPlot.Controls.TextBlock).GetProperty("Text"));
                Check(!string.IsNullOrEmpty(d), "TextBlock.Text described by its comment: " + d);
                string inherited = DesignTypes.DescriptionOf(typeof(AtlasPlot.Controls.TextBlock).GetProperty("Margin"));
                Check(!string.IsNullOrEmpty(inherited), "Margin, from a type below, too: " + inherited);
            }
            else Check(true, "no AtlasPlot.xml here: the descriptions are not read");
        }

        private void PaletteSearch()
        {
            Check(CommandPalette.Score("Home: Save", "sav") > 0 && CommandPalette.Score("Home: Save", "xyz") < 0, "letters in it, or not");
            Check(CommandPalette.Score("Selection: Edit columns…", "ec") > 0 && CommandPalette.Score("Selection: Edit columns…", "ce") > 0 && CommandPalette.Score("Home: Save", "evas") < 0, "in order only");
            Check(CommandPalette.Score("Home: Save", "save") > CommandPalette.Score("Page: Preview size", "save"), "a word typed whole first");
            Check(CommandPalette.Score("Selection: Add title bar", "atb") > CommandPalette.Score("Page: Fit the table", "atb"), "the starts of words count more");
            Check(CommandPalette.Score("anything", "") == 0, "nothing typed: everything");
        }

        private void Columns(string folder)
        {
            ColumnSpec read = ColumnSpec.Read("this.list.Columns.Add(new DataGridColumn(\"Size, kB\", 90f, true) { MinWidth = 40f, IsReadOnly = true, IsVisible = false });");
            Check(read != null && read.Header == "Size, kB" && read.Width == 90 && read.AlignRight && read.MinWidth == 40 && read.IsReadOnly && !read.IsVisible && read.CanUserResize, "a column read from its statement");
            Check(read.Write("list") == "this.list.Columns.Add(new DataGridColumn(\"Size, kB\", 90f, true) { MinWidth = 40f, IsReadOnly = true, IsVisible = false })", "and written the same: " + read.Write("list"));
            ColumnSpec named = ColumnSpec.Read("this.list.Columns.Add(new AtlasPlot.Controls.DataGridColumn(\"Name\", alignRight: true))");
            Check(named != null && named.AlignRight && named.Width == 0, "named arguments");
            Check(ColumnSpec.Read("this.list.Columns.Add(this.MakeColumn())") == null && ColumnSpec.Read("this.list.Columns.Add(new DataGridColumn(\"A\") { Tag = 3 })") == null, "more than the designer reads: not read");
            Check(new ColumnSpec { Header = "Fill" }.Write("g") == "this.g.Columns.Add(new DataGridColumn(\"Fill\"))", "a filling column written short");

            Directory.CreateDirectory(folder);
            string file = Path.Combine(folder, "ColumnsView.Designer.cs");
            File.WriteAllText(file, @"using AtlasPlot;
using AtlasPlot.Controls;

namespace Demo
{
    partial class ColumnsView
    {
        private StackPanel root;
        private ListBox list;
        private TreeView tree;

        private void InitializeComponent()
        {
            this.root = new StackPanel();
            this.list = new ListBox();
            this.tree = new TreeView();

            // root
            this.root.Children.Add(this.list);
            this.root.Children.Add(this.tree);

            // list
            this.list.Columns.Add(new DataGridColumn(""Name"", 150f));
            this.list.Columns.Add(new DataGridColumn(""Value"", 80f, true));
            this.list.Items.Add(new ListBoxItem(""one""));
            this.list.Height = 120f;

            // tree
            this.tree.Height = 100f;

            // ColumnsView
            this.Content = this.root;
        }
    }
}");
            var s = new DesignSession();
            s.Open(file);
            DesignNode list = s.Doc.Find("list"), tree = s.Doc.Find("tree"), root = s.Doc.Find("root");
            Check(DesignSession.HasColumns(list) && DesignSession.HasColumns(tree) && !DesignSession.HasColumns(root), "lists and trees have columns, panels not");
            List<ColumnSpec> columns = s.ColumnsOf(list);
            Check(columns.Count == 2 && columns[1].Header == "Value" && columns[1].AlignRight && s.ColumnsAreSimple(list), "the columns written");
            columns.Add(new ColumnSpec { Header = "Unit", Width = 60, CanUserResize = false });
            columns.Reverse();
            s.SetColumns(list, columns);
            list = s.Doc.Find("list");
            string written = DesignerFile.Write(s.Doc);
            int unit = written.IndexOf("new DataGridColumn(\"Unit\", 60f) { CanUserResize = false }", StringComparison.Ordinal), name = written.IndexOf("\"Name\", 150f", StringComparison.Ordinal), item = written.IndexOf("Items.Add", StringComparison.Ordinal);
            Check(unit > 0 && unit < name && name < item, "written in their new order, where they were, before the items");
            s.SetColumnWidth(list, 2, 212.4f);
            Check(s.ColumnsOf(s.Doc.Find("list"))[2].Width == 212, "a width set from the line dragged");
            s.Undo();
            Check(s.ColumnsOf(s.Doc.Find("list"))[2].Width == 150, "and undone");
            s.SetColumns(s.Doc.Find("tree"), new[] { new ColumnSpec { Header = "Node", Width = 120 }, new ColumnSpec { Header = "Size" } });
            written = DesignerFile.Write(s.Doc);
            Check(written.Contains("this.tree.Columns.Add(new DataGridColumn(\"Size\"))"), "columns added to a tree that had none: " + written.Substring(Math.Max(0, written.IndexOf("// tree", StringComparison.Ordinal))));
            // the rows of a list of columns: a text and a value per column
            var description = new ItemsDescription { Kind = "ViewItems", ItemTypeCode = "ListBoxItem", Texts = new[] { "one" }, Headers = new[] { "Unit", "Value", "Name" } };
            s.SetRows(s.Doc.Find("list"), description, new[] { new[] { "two", "m", "2" }, new[] { "three", "", "" }, new[] { "four", "", "4" } });
            written = DesignerFile.Write(s.Doc);
            Check(written.Contains("this.list.Items.Add(new ListBoxItem(\"two\", \"m\", \"2\"));") && written.Contains("this.list.Items.Add(new ListBoxItem(\"three\"));")
                && written.Contains("this.list.Items.Add(new ListBoxItem(\"four\", \"\", \"4\"));") && !written.Contains("\"one\""), "rows written with their values, empty ones at the end left out");
            Check(s.ItemsAreTexts(s.Doc.Find("list")), "rows of texts and values are still texts");
            if (WithNativeSkia)
            {
                s.Selected = s.Doc.Find("list");
                ItemsDescription seen = s.Last.Items;
                Check(seen != null && seen.Headers != null && seen.Headers.Length == 3 && seen.Values.Length == 3 && seen.Values[0].SequenceEqual(new[] { "m", "2" }), "the preview gives the headers and the values of the rows");
            }
            if (WithNativeSkia)
            {
                s.Selected = s.Doc.Find("list");
                NodeInfo info = s.Doc.Find("list").Info;
                Check(info.ColumnHeaders != null && info.ColumnHeaders.Length == 6 && Math.Abs(info.ColumnHeaders[1] - info.ColumnHeaders[0] - 60) < 1 && info.HeaderBottom > info.HeaderTop, "the preview tells where the headers are: " + (info.ColumnHeaders == null ? "none" : string.Join(", ", info.ColumnHeaders)));
            }
        }

        private void TabPages(string folder)
        {
            Directory.CreateDirectory(folder);
            string file = Path.Combine(folder, "PagesView.Designer.cs");
            File.WriteAllText(file, @"using AtlasPlot;
using AtlasPlot.Controls;

namespace Demo
{
    partial class PagesView
    {
        private Grid root;

        private void InitializeComponent()
        {
            this.root = new Grid();

            // PagesView
            this.Content = this.root;
        }
    }
}");
            var s = new DesignSession();
            s.Open(file);
            s.Rebuild();
            if (s.Last.Error != null && !WithNativeSkia) { Check(true, "no native Skia here: the preview of the pages is not tried"); return; }
            DesignNode tabs = s.Insert(typeof(AtlasPlot.Controls.TabControl), s.Doc.Root);
            tabs = s.Doc.Find(tabs.Field);
            Check(tabs.Children.Count == 2 && tabs.Children[0].Field != tabs.Children[1].Field, "a TabControl comes with two pages: " + string.Join(",", tabs.Children.Select(c => c.Field)));
            DesignNode first = tabs.Children[0], second = tabs.Children[1];
            Check(!DesignTypes.Accepts(tabs, "Element", 2) && DesignTypes.Accepts(tabs, "TabItem", 2), "it holds pages, not controls");
            Check(DesignTypes.Accepts(first, "Element", 0), "a page holds a control");
            NodeInfo shown = s.Last.Node(first.Field), tab = s.Last.Node(second.Field);
            Check(shown != null && tab != null && shown.Shown && tab.Shown && tab.Bottom - tab.Top < shown.Bottom - shown.Top, "the first page shown; the second, its tab only");
            s.Selected = second;
            Check(s.Last.Node(second.Field).Bottom - s.Last.Node(second.Field).Top > s.Last.Node(first.Field).Bottom - s.Last.Node(first.Field).Top, "selected, the second page is shown");
            DesignNode button = s.Insert(typeof(AtlasPlot.Controls.Button), s.Doc.Find(second.Field));
            string written = DesignerFile.Write(s.Doc);
            Check(written.Contains("this." + tabs.Field + ".Children.Add(this." + second.Field + ");") && written.Contains("this." + second.Field + ".Header = \"Tab 2\";") && written.Contains(button.Field), "written: " + written);
            Check(s.Last.Node(button.Field) != null && s.Last.Node(button.Field).Shown, "what it holds is seen on its page");
            s.Selected = s.Doc.Find(first.Field);
            Check(!s.Last.Node(button.Field).Shown, "and not while another page is shown");
        }

        private void StackedChildren(string folder)
        {
            Directory.CreateDirectory(folder);
            string file = Path.Combine(folder, "BoxView.Designer.cs");
            File.WriteAllText(file, @"using AtlasPlot;
using AtlasPlot.Controls;

namespace Demo
{
    partial class BoxView
    {
        private GroupBox box;
        private Button one;

        private void InitializeComponent()
        {
            this.box = new GroupBox();
            this.one = new Button();

            // box
            this.box.Content = this.one;

            // BoxView
            this.Content = this.box;
        }
    }
}");
            var s = new DesignSession();
            s.Open(file);
            s.Rebuild();
            if (s.Last.Error != null && !WithNativeSkia) { Check(true, "no native Skia here: the GroupBox is not tried"); return; }
            DesignNode box = s.Doc.Find("box");
            Check(DesignTypes.Accepts(box, "Element", 1), "a GroupBox holding one control takes another");
            DesignNode two = s.Insert(typeof(AtlasPlot.Controls.CheckBox), box);
            string written = DesignerFile.Write(s.Doc);
            Check(written.Contains("this.box.Children.Add(this.one);") && written.Contains("this.box.Children.Add(this." + two.Field + ");") && !written.Contains("this.box.Content ="), "two controls: stacked, as its Children: " + written);
            Check(s.Last.Node(two.Field) != null && s.Last.Node(two.Field).Shown && s.Last.Node("one").Shown && s.Last.Node(two.Field).Top >= s.Last.Node("one").Bottom - 1, "one under the other");
            s.Undo();
            Check(DesignerFile.Write(s.Doc).Contains("this.box.Content = this.one;"), "one again: its Content, which fills it");
        }

        private void LinkedToAxes(string folder)
        {
            Directory.CreateDirectory(folder);
            string file = Path.Combine(folder, "PlotsView.Designer.cs");
            File.WriteAllText(file, @"using AtlasPlot;
using AtlasPlot.Controls;

namespace Demo
{
    partial class PlotsView
    {
        private Grid root;
        private StackPanel side;
        private Axes2D curves;
        private Axes3D surface;

        private void InitializeComponent()
        {
            this.root = new Grid();
            this.side = new StackPanel();
            this.curves = new Axes2D();
            this.surface = new Axes3D();

            // root
            this.root.Children.Add(this.side);
            this.root.Children.Add(this.curves);
            this.root.Children.Add(this.surface);

            // PlotsView
            this.Content = this.root;
        }
    }
}");
            Check(DesignTypes.AxesOf(typeof(AtlasPlot.Controls.ViewCube)) == typeof(Axes3D) && DesignTypes.AxesOf(typeof(AtlasPlot.Controls.LegendView)) == typeof(Axes) && DesignTypes.AxesOf(typeof(AtlasPlot.Controls.Button)) == null, "made for an axes: its type, from its constructor");
            Check(DesignTypes.Toolbox(new[] { typeof(FigureElement).Assembly }).Contains(typeof(AtlasPlot.Controls.ViewCube)), "the toolbox has them");
            var s = new DesignSession();
            s.Open(file);
            s.Doc.Find("side").Slot = "Children";   // as the preview says (it may not run here)
            Check(s.AxesFor("AtlasPlot.Axes3D").Select(n => n.Field).SequenceEqual(new[] { "surface" }) && s.AxesFor("AtlasPlot.Axes").Count == 2, "the axes a control can go with");
            DesignNode cube = s.Insert(typeof(AtlasPlot.Controls.ViewCube), s.Doc.Find("side"));
            Check(cube.ConstructorArguments == "this.surface" && s.LinkedAxes(cube) == s.Doc.Find("surface") && s.LinkedType(cube) == "AtlasPlot.Axes3D", "a ViewCube goes with the only Axes3D: " + cube.ConstructorArguments);
            string written = DesignerFile.Write(s.Doc);
            Check(written.Contains("this." + cube.Field + " = new ViewCube(this.surface);") && written.IndexOf("this.surface = new", StringComparison.Ordinal) < written.IndexOf("this." + cube.Field + " = new", StringComparison.Ordinal), "made after its axes, though before it in the tree: " + written);
            s.Selected = s.Doc.Find("curves");
            DesignNode legend = s.Insert(typeof(AtlasPlot.Controls.LegendView), s.Doc.Find("side"));
            Check(legend.ConstructorArguments == "this.curves", "a legend goes with the axes selected: " + legend.ConstructorArguments);
            s.LinkTo(legend, s.Doc.Find("surface"));
            Check(s.Doc.Find(legend.Field).ConstructorArguments == "this.surface", "another chosen");
            s.Undo();
            Check(s.Doc.Find(legend.Field).ConstructorArguments == "this.curves", "and undone");
            s.Rename(s.Doc.Find("surface"), "landscape");
            Check(s.Doc.Find(cube.Field).ConstructorArguments == "this.landscape", "the axes renamed: the ViewCube follows it");
            s.Delete(new[] { s.Doc.Find("landscape") });
            Check(s.FindProblems().Any(pr => pr.Field == cube.Field && pr.Text.Contains("not in the view")), "its axes gone: a problem says so");
            s.Undo();
            bool refused = false;
            var other = new DesignSession();
            other.Open(file);
            other.Doc.Find("side").Slot = "Children";
            other.Delete(new[] { other.Doc.Find("surface") });
            try { other.Insert(typeof(AtlasPlot.Controls.ViewCube), other.Doc.Find("side")); } catch (InvalidOperationException e) { refused = e.Message.Contains("Axes3D"); }
            Check(refused, "no Axes3D: a ViewCube is not made, and the message says what to put first");
        }

        private void TreeRows(string folder)
        {
            Directory.CreateDirectory(folder);
            string file = Path.Combine(folder, "TreeView1.Designer.cs");
            File.WriteAllText(file, @"using AtlasPlot;
using AtlasPlot.Controls;

namespace Demo
{
    partial class TreeView1
    {
        private StackPanel root;
        private TreeView tree;

        private void InitializeComponent()
        {
            this.root = new StackPanel();
            this.tree = new TreeView();

            // root
            this.root.Children.Add(this.tree);

            // TreeView1
            this.Content = this.root;
        }
    }
}");
            var rows = DesignerView.TreeRows("North\n  Sensor 1\n\tSensor 2\n      too deep\nSouth\r\n");
            Check(rows.Select(r => r.Key + r.Value).SequenceEqual(new[] { "0North", "1Sensor 1", "1Sensor 2", "3too deep", "0South" }), "lines typed: how deep, from the spaces (a Tab is two)");
            var s = new DesignSession();
            s.Open(file);
            DesignNode tree = s.Doc.Find("tree");
            s.Selected = tree;
            Check(s.Last.Items != null && s.Last.Items.Kind == "Tree" && s.Last.Items.Texts.Length == 0, "an empty tree: its rows can be edited");
            s.SetTree(tree, s.Last.Items, rows);
            tree = s.Doc.Find("tree");
            List<string> written = tree.Extra.Where(x => x.Contains(".Items.")).ToList();
            Check(written.Count == 2 && written[0] == "this.tree.Items.Add(new TreeViewItem(\"North\") { Items = { new TreeViewItem(\"Sensor 1\"), new TreeViewItem(\"Sensor 2\") { Items = { new TreeViewItem(\"too deep\") } } } })", "a row and those under it in one statement: " + string.Join(" | ", written));
            Check(s.ItemsAreTexts(tree), "rows of texts only");
            s.Selected = null;
            s.Selected = tree;
            ItemsDescription back = s.Last.Items;
            Check(back != null && back.Texts.SequenceEqual(new[] { "North", "Sensor 1", "Sensor 2", "too deep", "South" }) && back.Depths.SequenceEqual(new[] { 0, 1, 1, 2, 0 }), "the preview shows them: " + (back != null ? string.Join(",", back.Texts) : "none"));
            s.Save();
            var again = new DesignSession();
            again.Open(file);
            again.Selected = again.Doc.Find("tree");
            Check(again.Last.Items != null && again.Last.Items.Texts.Length == 5, "read again from the file");
        }

        private void Items(string folder)
        {
            Directory.CreateDirectory(folder);
            string file = Path.Combine(folder, "ListsView.Designer.cs");
            File.WriteAllText(file, @"using AtlasPlot;
using AtlasPlot.Controls;

namespace Demo
{
    partial class ListsView
    {
        private StackPanel root;
        private ComboBox box;
        private ListBox list;
        private ComboBox given;

        private void InitializeComponent()
        {
            this.root = new StackPanel();
            this.box = new ComboBox();
            this.list = new ListBox();
            this.given = new ComboBox(""x"", ""y"");

            // root
            this.root.Children.Add(this.box);
            this.root.Children.Add(this.list);
            this.root.Children.Add(this.given);

            // box
            this.box.Items.AddRange(new[] { ""a"", ""b"" });
            this.box.SelectedIndex = 1;

            // list
            this.list.Items.Add(new ListBoxItem(""one""));

            // ListsView
            this.Content = this.root;
        }
    }
}");
            var s = new DesignSession();
            s.Open(file);
            DesignNode box = s.Doc.Find("box");
            s.Selected = box;
            ItemsDescription items = s.Last.Items;
            Check(items != null && items.Kind == "Strings" && items.Texts.SequenceEqual(new[] { "a", "b" }) && s.ItemsAreTexts(box), "the texts of a ComboBox");
            s.SetItems(box, items, new[] { "a", "b", "c" });
            box = s.Doc.Find("box");
            int add = box.ExtraOrder.Where(kv => kv.Key.Contains("Items.AddRange")).Select(kv => kv.Value).Single();
            Check(box.Extra.Count(x => x.Contains(".Items.")) == 1 && box.Extra.Any(x => x == "this.box.Items.AddRange(new[] { \"a\", \"b\", \"c\" })"), "written again as one AddRange");
            Check(add < box.Properties.First(p => p.Name == "SelectedIndex").Order, "before SelectedIndex, which picks one of them");
            s.Selected = null;
            s.Selected = box;
            Check(s.Last.Items.Texts.Length == 3, "three items in the preview");

            DesignNode list = s.Doc.Find("list");
            s.Selected = list;
            Check(s.Last.Items != null && s.Last.Items.Kind == "ViewItems" && s.Last.Items.Texts.SequenceEqual(new[] { "one" }) && s.Last.Items.ItemTypeCode == "ListBoxItem", "the rows of a ListBox");
            s.SetItems(list, s.Last.Items, new[] { "two", "one" });
            list = s.Doc.Find("list");
            Check(list.Extra.Where(x => x.Contains(".Items.")).SequenceEqual(new[] { "this.list.Items.Add(new ListBoxItem(\"two\"))", "this.list.Items.Add(new ListBoxItem(\"one\"))" }), "a row each, in their order");
            list.AddExtra("this.list.Items.Add(this.MakeRow())");
            Check(!s.ItemsAreTexts(list), "items made by code are seen as more than texts");

            DesignNode given = s.Doc.Find("given");
            s.Selected = given;
            Check(s.Last.Items != null && s.Last.Items.Texts.SequenceEqual(new[] { "x", "y" }), "items given to the constructor: [" + (s.Last.Items != null ? string.Join("|", s.Last.Items.Texts) : "none") + "] args (" + given.ConstructorArguments + ") type " + given.TypeName + " " + string.Join("; ", given.Problems));
            s.SetItems(given, s.Last.Items, new[] { "x", "y", "z" });
            given = s.Doc.Find("given");
            Check(given.ConstructorArguments.Length == 0 && given.Extra.Any(x => x.Contains("AddRange(new[] { \"x\", \"y\", \"z\" })")), "move from the constructor to an AddRange");
        }

        private void CopyPaste(string folder)
        {
            Directory.CreateDirectory(folder);
            string file = Path.Combine(folder, "FormView.Designer.cs");
            File.WriteAllText(file, @"using AtlasPlot;
using AtlasPlot.Controls;

namespace Demo
{
    partial class FormView
    {
        private Grid root;
        private StackPanel panel;
        private Button ok;
        private TextBlock label;
        private StackPanel other;

        private void InitializeComponent()
        {
            this.root = new Grid();
            this.panel = new StackPanel();
            this.ok = new Button();
            this.label = new TextBlock();
            this.other = new StackPanel();

            // root
            this.root.Children.Add(this.panel);
            this.root.Children.Add(this.other);

            // panel
            this.panel.Children.Add(this.ok);
            this.panel.Children.Add(this.label);

            // ok
            this.ok.Content = ""OK"";
            this.ok.Margin = new Thickness(4f);
            this.ok.Tag = this.label;
            this.ok.Click += this.ok_Click;

            // label
            this.label.Text = ""Name"";

            // FormView
            this.Content = this.root;
        }
    }
}");
            var s = new DesignSession();
            s.Open(file);
            Func<string, DesignNode> f = name => s.Doc.Find(name);
            s.Selected = f("ok");
            s.ToggleSelected(f("label"));
            Check(s.Selection.Count == 2 && s.Selected == f("label") && s.Selection.Contains(f("ok")), "Ctrl+click: two selected, the last one in the inspector");
            s.ToggleSelected(f("root"));
            Check(s.Selection.Count == 1 && s.Selected == f("root"), "the root is selected alone");
            s.SelectAll(new[] { f("ok"), f("label") });

            string text = s.Copy(s.Selection);
            Check(DesignSession.IsCopied(text) && text.Contains("this.ok.Content") && !text.Contains("this.other"), "copied as code of their own");
            List<DesignNode> pasted = s.Paste(text, f("panel"));
            Check(pasted.Count == 2 && pasted[0].Field == "button1" && pasted[1].Field == "textBlock1" && f("panel").Children.Count == 4, "pasted with new names where the names are taken: " + string.Join(", ", pasted.Select(n => n.Field)));
            Check(pasted[0].Get("Content") == "\"OK\"" && pasted[0].Get("Tag") == "this.textBlock1" && pasted[0].Events.Any(e => e.Handler == "ok_Click"), "their properties, the code naming one another renamed, the handler kept in the same view");
            Check(s.Selection.Count == 2 && s.Selected == pasted[0], "the controls pasted are selected");

            string alone = s.Copy(new[] { f("ok") });
            DesignNode lone = s.Paste(alone, f("other"))[0];
            Check(lone.Get("Tag") == null && lone.Get("Content") == "\"OK\"", "a control copied without the one its code names: that code left out");

            s.Undo();
            s.Undo();
            Check(f("panel").Children.Count == 2 && f("button1") == null, "pastes undone");

            List<DesignNode> twins = s.Duplicate(new[] { f("panel") });
            Check(twins.Count == 1 && twins[0].Field == "stackPanel1" && f("root").Children.IndexOf(twins[0]) == 1 && twins[0].Children.Count == 2, "a duplicate after the original, with what is in it");
            s.Undo();

            s.SelectAll(new[] { f("ok"), f("label") });
            s.Move(s.Selection, f("other"));
            Check(f("other").Children.Count == 2 && f("panel").Children.Count == 0 && f("other").Children[0].Field == "ok", "several moved together, in their order");
            s.Undo();
            s.Delete(new[] { f("ok"), f("label") });
            Check(f("panel").Children.Count == 0 && f("ok") == null, "several deleted");
            s.Undo();
            Check(f("ok") != null && f("label") != null, "and back in one undo");

            // another view: the names are free there, the handlers are not its own
            string otherFile = Path.Combine(folder, "OtherView.Designer.cs");
            File.WriteAllText(otherFile, File.ReadAllText(file).Replace("FormView", "OtherView").Replace("this.panel.Children.Add(this.ok);", "").Replace("this.panel.Children.Add(this.label);", "")
                .Replace("private Button ok;", "").Replace("private TextBlock label;", "").Replace("this.ok = new Button();", "").Replace("this.label = new TextBlock();", "")
                .Replace("this.ok.Content = \"OK\";", "").Replace("this.ok.Margin = new Thickness(4f);", "").Replace("this.ok.Tag = this.label;", "").Replace("this.ok.Click += this.ok_Click;", "").Replace("this.label.Text = \"Name\";", ""));
            var s2 = new DesignSession();
            s2.Open(otherFile);
            List<DesignNode> there = s2.Paste(text, s2.Doc.Find("panel"));
            Check(there.Count == 2 && there[0].Field == "ok" && there[0].Events.Count == 0, "in another view: the names kept, the handlers of the other view left out");
        }

        private void Attributes(string folder)
        {
            ToolboxEntry entry = PreviewWorker.Entry(typeof(GuidedControl), new TypeResolver(new[] { "AtlasPlot.Controls" }, null));
            Check(entry.Group == "Guided" && entry.Caption == "Word" && entry.Description == "A control with attributes", "[ToolboxGroup], [DesignerCaption], [Description] of the class");
            Check(!DesignTypes.Toolbox(new[] { typeof(GuidedControl).Assembly }).Contains(typeof(HiddenControl)), "[ToolboxItem(false)]: not in the toolbox");
            Check(DesignTypes.Toolbox(new[] { typeof(GuidedControl).Assembly }).Contains(typeof(GuidedControl)), "the other is");

            Directory.CreateDirectory(folder);
            string file = Path.Combine(folder, "GuidedView.Designer.cs");
            File.WriteAllText(file, @"using AtlasPlot.Controls;
using AtlasPlot.Designer.SelfTest;

namespace Demo
{
    partial class GuidedView
    {
        private GuidedControl guided;

        private void InitializeComponent()
        {
            this.guided = new GuidedControl();

            // GuidedView
            this.Content = this.guided;
        }
    }
}");
            var s = new DesignSession();
            s.Open(file);
            DesignNode node = s.Doc.Find("guided");
            s.Selected = node;
            Func<string, PropertyDescription> p = name => s.Last.Properties.FirstOrDefault(x => x.Name == name);
            Check(p("Secret") == null && p("Internal") == null, "[Browsable(false)] and [DesignerSerializationVisibility(Hidden)]: not in the inspector");
            Check(p("Word") != null && p("Word").Category == "Words" && p("Word").Description == "What it says" && p("Word").DisplayName == "Shown word", "[Category], [Description], [DisplayName]");
            Check(p("Level") != null && p("Level").DefaultCode == "3", "[DefaultValue]: the default without making one: " + (p("Level") != null ? p("Level").DefaultCode : ""));
            Check(p("Notes") != null && p("Notes").Editor == "MultilineText" && p("DataFile") != null && p("DataFile").Editor == "FilePath" && p("DataFile").Filter == "CSV|*.csv", "[DesignerEditor]");
            Check(p("Width") != null && p("Width").Category == "Layout" && p("Background").Category == "Appearance", "the groups of AtlasPlot's own properties");
            Check(!s.Last.Events.Any(e => e.Name == "Hidden") && s.Last.Events.Any(e => e.Name == "Shown" && e.Description == "Raised when shown"), "events: [Browsable(false)] hidden, [Description] kept");
            s.SetCode(node, "Margin", "new Thickness(16f, 0f, 16f, 0f)");
            PropertyDescription margin = s.Describe(node, "Margin");
            Check(margin.FileCode == "new Thickness(16f, 0f, 16f, 0f)" && margin.ValueCode == "new Thickness(16f, 0f)" && !margin.IsOwnCode, "code written otherwise but meaning the same value: edited as a margin");
            s.SetCode(node, "Width", "this.guided.Height");
            Check(s.Describe(node, "Width").IsOwnCode, "code of its own (a member): edited as code");
            s.SetValue(node, "Level", 3);
            Check(node.Get("Level") == null, "the [DefaultValue] is not written");
            s.SetValue(node, "Level", 5);
            Check(node.Get("Level") == "5", "another value is");
        }

        private void References(string folder)
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
            Directory.CreateDirectory(Path.Combine(folder, "App", "libs"));
            Directory.CreateDirectory(Path.Combine(folder, "Lib"));
            File.WriteAllText(Path.Combine(folder, "Lib", "Lib.csproj"), @"<Project ToolsVersion=""15.0"" xmlns=""http://schemas.microsoft.com/developer/msbuild/2003"">
  <PropertyGroup><AssemblyName>Lib</AssemblyName><OutputPath>bin\Debug\</OutputPath></PropertyGroup>
</Project>");
            File.WriteAllText(Path.Combine(folder, "App", "App.csproj"), @"<Project ToolsVersion=""15.0"" xmlns=""http://schemas.microsoft.com/developer/msbuild/2003"">
  <PropertyGroup><AssemblyName>App</AssemblyName></PropertyGroup>
  <ItemGroup>
    <Reference Include=""Fake, Version=1.0.0.0, Culture=neutral"">
      <HintPath>libs\Fake.dll</HintPath>
    </Reference>
    <Reference Include=""Missing"">
      <HintPath>libs\Missing.dll</HintPath>
    </Reference>
    <Reference Include=""System.Drawing"" />
    <PackageReference Include=""Some.Package"" Version=""1.0.0"" />
  </ItemGroup>
  <ItemGroup>
    <ProjectReference Include=""..\Lib\Lib.csproj"">
      <Name>Lib</Name>
    </ProjectReference>
  </ItemGroup>
</Project>");
            byte[] uses = System.Text.Encoding.ASCII.GetBytes("MZ\0mscorlib\0AtlasPlot\0System\0");
            File.WriteAllBytes(Path.Combine(folder, "App", "libs", "Fake.dll"), uses);
            ProjectInfo app = ProjectInfo.Load(Path.Combine(folder, "App", "App.csproj"));
            List<ProjectReference> refs = app.References();
            Func<string, ProjectReference> named = n => refs.FirstOrDefault(r => r.Name == n);
            Check(refs.Count == 5, "five references read: " + string.Join(", ", refs.Select(r => r.Name)));
            Check(named("Fake") != null && named("Fake").Kind == ReferenceKind.Assembly && named("Fake").Path == Path.Combine(folder, "App", "libs", "Fake.dll"), "a DLL by its HintPath, its version cut off the name");
            Check(named("Missing") != null && named("Missing").Path == null && named("Missing").Problem.StartsWith("not found", StringComparison.Ordinal), "a DLL not there: " + (named("Missing") != null ? named("Missing").Problem : ""));
            Check(named("System.Drawing") != null && named("System.Drawing").Kind == ReferenceKind.Framework && named("System.Drawing").Path == null, "a library of .NET, not loaded");
            Check(named("Some.Package") != null && named("Some.Package").Kind == ReferenceKind.Package && named("Some.Package").Problem != null, "a package not in the build folder");
            Check(named("Lib") != null && named("Lib").Kind == ReferenceKind.Project && named("Lib").Problem == "not built", "a project not built");
            Directory.CreateDirectory(Path.Combine(folder, "Lib", "bin", "Debug"));
            File.WriteAllBytes(Path.Combine(folder, "Lib", "bin", "Debug", "Lib.dll"), uses);
            ProjectReference lib = app.References().First(r => r.Name == "Lib");
            Check(lib.Path == Path.Combine(folder, "Lib", "bin", "Debug", "Lib.dll") && lib.Problem == null, "once built, its build: " + lib.Path);
            List<string> files = app.BuildFiles();
            Check(files.Count == 2 && files.Contains(lib.Path) && files.Contains(named("Fake").Path), "the files the preview loads, to tell when one changed");
            Check(UserAssemblies.UsesAtlasPlot(uses) && !UserAssemblies.UsesAtlasPlot(System.Text.Encoding.ASCII.GetBytes("\0AtlasPlotX\0")), "a library that uses AtlasPlot, told without loading it");
            ProjectNode tree = ProjectTree.Build(app);
            ProjectNode node = tree.Children.FirstOrDefault();
            Check(node != null && node.Kind == ProjectNodeKind.References && node.Children.Count == 5 && node.Children.Any(c => c.Name == "Missing" && c.Detail.StartsWith("not found", StringComparison.Ordinal)), "the references first in the tree, with what is wrong");
            var host = new PreviewHost();
            Check(!host.IsStale(files), "the files noted");
            Check(!host.IsStale(files), "nothing changed");
            File.SetLastWriteTimeUtc(lib.Path, DateTime.UtcNow.AddSeconds(5));
            Check(host.IsStale(files), "a library written again: the preview is made again");
            Check(!host.IsStale(files), "once");
        }

        private void ToolboxIcons(string folder, string project)
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
            Directory.CreateDirectory(Path.Combine(folder, "Controls"));
            const string svg = "<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 16 16'><rect width='16' height='16'/></svg>";
            File.WriteAllText(Path.Combine(folder, "Controls", "Button_16x.svg"), svg);
            File.WriteAllText(Path.Combine(folder, "Controls", "Button_32x.png"), "");
            File.WriteAllText(Path.Combine(folder, "Label.svg"), svg);
            File.WriteAllText(Path.Combine(folder, "StackPanel.16.16.svg"), svg);
            var icons = new Ui.ToolboxIcons(folder);
            Check(icons.FileFor("Button") != null && icons.FileFor("Button").EndsWith("Button_16x.svg", StringComparison.Ordinal), "an icon by the name of its control, SVG first: " + icons.FileFor("Button"));
            Check(icons.FileFor("TextBlock") != null && icons.FileFor("TextBlock").EndsWith("Label.svg", StringComparison.Ordinal), "a control under another name in the library");
            Check(icons.FileFor("StackPanel") != null, "sizes in the name of the file");
            Check(icons.FileFor("Knob") == null, "none: the designer's own glyph");

            // the zip as downloaded, with a zip inside it
            string zip = Path.Combine(folder, "VS2026 Image Library.zip");
            using (var file = File.Create(zip))
            using (var outer = new System.IO.Compression.ZipArchive(file, System.IO.Compression.ZipArchiveMode.Create))
            {
                var inner = new MemoryStream();
                using (var z = new System.IO.Compression.ZipArchive(inner, System.IO.Compression.ZipArchiveMode.Create, true))
                    using (var w = new StreamWriter(z.CreateEntry("vector/ComboBox.svg").Open())) w.Write(svg);
                using (Stream e = outer.CreateEntry("Images/Controls.zip").Open()) e.Write(inner.ToArray(), 0, (int)inner.Length);
                using (var w = new StreamWriter(outer.CreateEntry("Images/Slider_16x.svg").Open())) w.Write(svg);
            }
            var fromZip = new Ui.ToolboxIcons(zip);
            Check(fromZip.FileFor("Slider") != null && fromZip.FileFor("ComboBox") != null, "icons read from the zip of the library, and from a zip inside it");
            if (native) Check(fromZip.For(typeof(Slider)) != null, "an icon made from the zip");

            // an icon of the library put in the project: copied to its Icons folder, embedded, and set
            List<Ui.LibraryIcon> found = fromZip.Search("slider");
            Check(found.Count == 1 && found[0].FileName == "Slider_16x.svg", "the library searched by name");
            Check(fromZip.Search("").Count == 2, "one icon per name");
            var s = new DesignSession();
            s.Open(Path.Combine(project, "Views", "MainView.Designer.cs"));
            DesignNode button = s.Doc.Find("openButton");
            string code = s.ImportIcon(button, "Icon", found[0].FileName, fromZip.Read(found[0].Key));
            Check(code == "IconSource.FromResource(typeof(MainView).Assembly, \"Demo.Icons.Slider_16x.svg\")" && File.Exists(Path.Combine(project, "Icons", "Slider_16x.svg")), "an icon of the library copied into the project: " + code);
            Check(File.ReadAllText(Path.Combine(project, "Demo.csproj")).Contains(@"<EmbeddedResource Include=""Icons\Slider_16x.svg"" />"), "and embedded");
            s.ImportIcon(button, "Icon", "Slider_16x.svg", fromZip.Read(found[0].Key));
            Check(!File.Exists(Path.Combine(project, "Icons", "Slider_16x2.svg")), "the same icon again: the same file");
            code = s.ImportIcon(button, "Icon", "Slider_16x.svg", System.Text.Encoding.UTF8.GetBytes(svg.Replace("16", "24")));
            Check(code.Contains("Slider_16x2.svg") && File.Exists(Path.Combine(project, "Icons", "Slider_16x2.svg")), "another icon of the same name: a new file");
        }

        private void Literals()
        {
            Check(CSharpText.Quote("a\"b\\c") == "@\"a\"\"b\\c\"", "a path is written verbatim");
            Check(CSharpText.Unquote("\"a\\n\\\"b\"") == "a\n\"b", "a literal is read with its escapes");
            Check(CSharpText.Unquote("@\"C:\\x\"\"y\"") == "C:\\x\"y", "a verbatim literal is read");
            List<string> s = CSharpText.Statements("a = \"x;y\"; // c;\n b(1, (2; 3)); /* ; */ c = 'x';");
            Check(s.Count == 3 && s[0] == "a = \"x;y\"" && s[2] == "c = 'x'", "statements are split outside strings, comments and parentheses: " + string.Join(" | ", s));
            Check(CSharpText.RenameIdentifier("this.b1.X = b1x + \"b1\"; // b1", "b1", "ok") == "this.ok.X = b1x + \"b1\"; // b1", "a rename leaves strings, comments and longer names");
        }

        private void Evaluation()
        {
            var names = new TypeResolver(new[] { "AtlasPlot", "AtlasPlot.Controls" }, new Dictionary<string, string> { { "Color", "ScottPlot.Color" } });
            var e = new CodeEvaluator(names);
            Check(Equals(e.Evaluate("1.5f * 2", typeof(float)), 3f), "arithmetic and conversions");
            Check(Equals(e.Evaluate("Orientation.Horizontal"), Orientation.Horizontal), "an enum value");
            Check(Equals(e.Evaluate("new Thickness(1, 2)"), new Thickness(1, 2, 1, 2)), "a struct made with arguments");
            var rows = (RowDefinitions)e.Evaluate("new RowDefinitions(\"Auto,*,120\")");
            Check(rows.Count == 3 && rows[2].Height.Value == 120, "rows of a grid");
            var c = (ScottPlot.Color)e.Evaluate("new Color(\"#2563EB\")");
            Check(CodeValues.ToCode(c, typeof(ScottPlot.Color), names) == "new Color(\"#2563EB\")", "a color through its alias, both ways");
            var b = (Button)e.Evaluate("new Button { Width = 80, IsEnabled = !true }");
            Check(b.Width == 80 && !b.IsEnabled, "an object initializer");
            Check(Equals(e.Evaluate("HorizontalAlignment.Left | HorizontalAlignment.Left"), HorizontalAlignment.Left), "| on enums");
            string err;
            object v;
            Check(!e.TryEvaluate("(s, a) => s.ToString()", null, out v, out err) && err.Contains("lambda"), "a lambda is refused, not run");
            Check(CodeValues.ToCode(new Thickness(4), typeof(Thickness), names) == "new Thickness(4f)", "a margin written short");
            Check(CodeValues.ToCode(2.5, typeof(double), names) == "2.5" && CodeValues.ToCode(3.0, typeof(double), names) == "3d", "doubles");
            Check(CodeValues.ToCode(GridLength.Auto, typeof(GridLength), names) == "GridLength.Auto", "a size of a row");
            var item = e.Evaluate("new ListBoxItem(\"Run 1\")") as ListBoxItem;
            Check(item != null && item.Text == "Run 1", "a constructor with params left empty");
            var arr = e.Evaluate("new[] { \"a\", \"b\" }") as string[];
            Check(arr != null && arr.Length == 2, "an array of the type of its items");

            // the statements kept run in the preview, in their order among the properties
            DesignDocument d = DesignerFile.Read("using AtlasPlot.Controls;\nnamespace N { partial class V { private ComboBox box; private void InitializeComponent() { this.box = new ComboBox(); this.box.Items.AddRange(new[] { \"x\", \"y\" }); this.box.SelectedIndex = 1; this.Content = this.box; } } }");
            new LiveTree(d, null).Build();
            var box = (ComboBox)d.Root.Live;
            Check(box.Items.Count == 2 && box.SelectedIndex == 1, "Items.AddRange runs before SelectedIndex in the preview");
        }

        private const string ByHand = @"// a file changed by hand
using AtlasPlot;
using AtlasPlot.Controls;
using Color = ScottPlot.Color;

namespace Demo.Views
{
    partial class Settings
    {
        private Grid grid;
        private TextBox name;
        private Button ok;
        internal CheckBox remember;
        private int counter = 3;

        private void InitializeComponent()
        {
            this.grid = new Grid();
            this.name = new TextBox { PlaceholderText = ""Your name"", Width = 200 };
            ok = new Button();
            this.remember = new CheckBox();
            // the grid
            this.grid.ColumnDefinitions = new ColumnDefinitions(""Auto,*"");
            this.grid.Children.Add(this.name);
            this.grid.Children.Add(ok);
            this.grid.Children.Add(this.remember);
            Grid.SetColumn(this.ok, 1);
            ok.Text = ""OK; really"";
            this.ok.Click += new System.EventHandler(this.OnOk);
            this.name.Bind(TextBox.TextProperty, ""Name"");
            this.remember.IsChecked = true;
            this.name.Items.AddRange(new[] { ""a"", ""b"" });
            this.name.SelectedIndex = 1;
            System.Diagnostics.Debug.WriteLine(""made"");
            this.Padding = new Thickness(12f);
            this.Content = this.grid;
        }

        private void Helper() { counter++; }
    }
}
";

        private void HandWritten()
        {
            DesignDocument doc = DesignerFile.Read(ByHand);
            Check(doc.ClassName == "Settings" && doc.Namespace == "Demo.Views", "the class and its namespace");
            Check(doc.Root != null && doc.Root.Field == "grid" && doc.Root.Children.Select(n => n.Field).SequenceEqual(new[] { "name", "ok", "remember" }), "the tree, from Children.Add in order");
            DesignNode name = doc.Find("name"), ok = doc.Find("ok"), remember = doc.Find("remember");
            Check(name.Get("PlaceholderText") == "\"Your name\"" && name.Get("Width") == "200", "an object initializer read as properties");
            Check(ok.Get("Text") == "\"OK; really\"" && ok.GetAttached("Column") == "1", "fields without this., and a ';' in a string");
            Check(ok.Events.Count == 1 && ok.Events[0].Handler == "OnOk", "a handler written with new EventHandler(...)");
            Check(name.Extra.Count == 2 && name.Extra[0].Contains("Bind"), "a binding kept as written");
            Check(doc.Extra.Count == 1 && doc.Extra[0].Contains("Debug.WriteLine"), "a statement about no control kept");
            Check(remember.Modifiers == "internal", "the modifiers of a field");
            Check(doc.View.Get("Padding") == "new Thickness(12f)", "a property of the view itself (this.Padding)");
            Check(doc.OtherMembers.Any(m => m.Contains("counter = 3")) && doc.OtherMembers.Any(m => m.Contains("Helper")), "other members kept");
            string once = DesignerFile.Write(doc);
            string twice = DesignerFile.Write(DesignerFile.Read(once));
            Check(once == twice, "written, read and written again: the same text");
            Check(once.Contains("this.name.Bind(TextBox.TextProperty, \"Name\");") && once.Contains("private void Helper()"), "what the designer does not understand is still there");
            Check(once.IndexOf("Items.AddRange", StringComparison.Ordinal) < once.IndexOf("this.name.SelectedIndex", StringComparison.Ordinal), "statements kept in their order among the properties (the items before the one selected)");
        }

        private void NewView(string folder)
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
            Directory.CreateDirectory(Path.Combine(folder, "Views"));
            Directory.CreateDirectory(Path.Combine(folder, "Icons"));
            File.WriteAllText(Path.Combine(folder, "Demo.csproj"), @"<?xml version=""1.0"" encoding=""utf-8""?>
<Project ToolsVersion=""15.0"" xmlns=""http://schemas.microsoft.com/developer/msbuild/2003"">
  <PropertyGroup>
    <RootNamespace>Demo</RootNamespace>
    <AssemblyName>Demo</AssemblyName>
  </PropertyGroup>
  <ItemGroup>
    <Compile Include=""Program.cs"" />
  </ItemGroup>
  <ItemGroup>
    <None Include=""Icons\open.svg"" />
  </ItemGroup>
</Project>
");
            File.WriteAllText(Path.Combine(folder, "Icons", "open.svg"), "<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 16 16'><rect x='2' y='2' width='12' height='12' fill='#2563EB'/></svg>");

            var s = new DesignSession();
            string file = Path.Combine(folder, "Views", "MainView.Designer.cs");
            s.New(file);
            Check(s.Doc.Namespace == "Demo.Views" && s.Doc.ClassName == "MainView", "a new view takes the namespace of its folder: " + s.Doc.Namespace);
            Check(File.Exists(Path.Combine(folder, "Views", "MainView.cs")) && File.ReadAllText(Path.Combine(folder, "Views", "MainView.cs")).Contains("InitializeComponent();"), "its code-behind is made");
            string csproj = File.ReadAllText(Path.Combine(folder, "Demo.csproj"));
            Check(csproj.Contains(@"<Compile Include=""Views\MainView.cs"" />") && csproj.Contains("<DependentUpon>MainView.cs</DependentUpon>"), "both files are added to the project, the designer file under the other");

            DesignNode stack = s.Insert(typeof(StackPanel), s.Doc.Root);
            DesignNode button = s.Insert(typeof(Button), stack);
            DesignNode label = s.Insert(typeof(TextBlock), stack, 0);
            Check(stack.Children[0] == label && stack.Children[1] == button, "a control put first");
            Check(button.Field == "button1" && button.Get("Content") == "\"button1\"", "a new button shows its name");
            Check(s.Last.Error == null && s.Last.Node(stack.Field) != null && s.Last.Node(stack.Field).Slot == "Children", "the preview follows: " + s.Last.Error);
            Check(s.SetValue(button, "Width", 120f) && button.Get("Width") == "120f", "a number set from the inspector");
            Check(s.SetValue(button, "Margin", new Thickness(4, 8)) && button.Get("Margin") == "new Thickness(4f, 8f)", "a margin");
            Check(s.SetValue(button, "Width", float.NaN) && button.Get("Width") == null, "back to its default: not written");
            Check(s.SetValue(s.Doc.View, "Padding", new Thickness(16)) && s.Doc.View.Get("Padding") == "new Thickness(16f)" && s.Describe(s.Doc.View, "Padding").ValueText == "16, 16, 16, 16", "the padding of the view itself, set from the inspector");
            Check(s.Last.Node("this") != null && s.Last.Node(s.Doc.Root.Field) != null, "the view holds the root");
            s.Resize(button, 140f, float.NaN);
            Check(button.Get("Width") == "140f" && button.Get("Height") == null, "a resize: a width, a height let go");
            s.Resize(button, float.NaN, null);
            Check(button.Get("Width") == null, "back to the width of its content");
            s.Resize(stack, null, null, column: 0, row: 1, columnSpan: 2, rowSpan: 1);
            Check(stack.GetAttached("Row") == "1" && stack.GetAttached("ColumnSpan") == "2" && stack.GetAttached("Column") == null && stack.GetAttached("RowSpan") == null, "cells and spans in a grid, the defaults not written");
            s.Undo();
            // undone: the document is read again, its nodes are new
            button = s.Doc.Find("button1");
            stack = s.Doc.Find("stackPanel1");
            label = s.Doc.Find("textBlock1");
            s.SetAttached(stack, s.Host.Describe(stack.Field, s.FilePath).Attached.First(a => a.Name == "Row"), "1");
            Check(stack.GetAttached("Row") == "1" && s.Host.Describe(stack.Field, s.FilePath).Attached.First(a => a.Name == "Row").ValueText == "1", "a row of the grid");
            int generation = s.Host.Generation;
            s.Host.Recycle();
            s.Rebuild();
            Check(s.Host.Generation == generation + 1 && s.Last.Node(stack.Field) != null, "the preview made again in a new domain");

            ProjectImage svg = s.Project.Images().FirstOrDefault(i => i.RelativePath == @"Icons\open.svg");
            Check(svg != null && svg.ResourceName == null, "an image of the project not embedded yet");
            string code = s.SetIcon(button, "Icon", svg);
            Check(code == "IconSource.FromResource(typeof(MainView).Assembly, \"Demo.Icons.open.svg\")", "an icon from a resource: " + code);
            csproj = File.ReadAllText(Path.Combine(folder, "Demo.csproj"));
            Check(csproj.Contains(@"<EmbeddedResource Include=""Icons\open.svg"" />") && !csproj.Contains(@"<None Include=""Icons\open.svg"""), "the image is embedded in the project");
            Check(s.Doc.Usings.Contains("using AtlasPlot.Icons;"), "the using of IconSource is added");
            if (native) Check(s.Describe(button, "Icon").ValueText == "(icon)", "the icon is shown before the project is built: " + string.Join("; ", button.Problems));

            int line = s.SetHandler(button, "Click", DesignSession.HandlerName(button, "Click"));
            string behind = File.ReadAllText(Path.Combine(folder, "Views", "MainView.cs"));
            Check(line > 0 && behind.Contains("private void button1_Click(object sender, ItemPointerEventArgs e)"), "a handler is added to the code-behind");
            Check(behind.Split('\n')[line - 1].Contains("button1_Click"), "at the line said");
            s.Rename(button, "openButton");
            behind = File.ReadAllText(Path.Combine(folder, "Views", "MainView.cs"));
            Check(s.Doc.Find("openButton") == button && button.Events[0].Handler == "button1_Click" && behind.Contains("button1_Click"), "a rename keeps the name of the handler");

            s.Delete(label);
            Check(stack.Children.Count == 1, "a control deleted");
            s.Undo();
            Check(s.Doc.Find("textBlock1") != null && s.Doc.Find("stackPanel1").Children.Count == 2, "and undone");
            s.Redo();
            Check(s.Doc.Find("textBlock1") == null, "and done again");
            s.Shift(s.Doc.Find("openButton"), -1);
            s.Save();

            string text = File.ReadAllText(file);
            DesignDocument again = DesignerFile.Read(text);
            Check(DesignerFile.Write(again) == text, "the saved file read and written again is the same");
            Check(text.Contains("this.openButton.Click += this.button1_Click;") && text.Contains("Grid.SetRow(this.stackPanel1, 1);"), "the saved file has the handler and the row");
            Check(text.Contains("this.Padding = new Thickness(16f);"), "and the padding of the view");
            var reopened = new DesignSession();
            reopened.Open(Path.Combine(folder, "Views", "MainView.cs"));
            Check(reopened.FilePath == file && reopened.Doc.Find("openButton") != null, "the code-behind opens its designer file");
            Check(!reopened.ChangedOnDisk(), "not changed on disk");
            File.AppendAllText(file, "\r\n// changed\r\n");
            Check(reopened.ChangedOnDisk(), "a change by another program is seen");
            if (native) Check(reopened.Doc.Nodes.All(n => n.Problems.Count == 0), "no problems: " + string.Join("; ", reopened.Doc.Nodes.SelectMany(n => n.Problems)));
        }
    }

    /// <summary>A control with the attributes the designer reads, for its self-test.</summary>
    [AtlasPlot.Design.ToolboxGroup("Guided")]
    [System.ComponentModel.Description("A control with attributes")]
    public class GuidedControl : Border
    {
        /// <summary>A text.</summary>
        [AtlasPlot.Design.DesignerCaption, System.ComponentModel.Category("Words"), System.ComponentModel.Description("What it says"), System.ComponentModel.DisplayName("Shown word")]
        public string Word { get; set; }

        /// <summary>A number whose default is said.</summary>
        [System.ComponentModel.DefaultValue(3)]
        public int Level { get; set; } = 3;

        /// <summary>Lines.</summary>
        [AtlasPlot.Design.DesignerEditor(AtlasPlot.Design.DesignerEditorKind.MultilineText)]
        public string Notes { get; set; }

        /// <summary>A file.</summary>
        [AtlasPlot.Design.DesignerEditor(AtlasPlot.Design.DesignerEditorKind.FilePath, Filter = "CSV|*.csv")]
        public string DataFile { get; set; }

        /// <summary>Hidden.</summary>
        [System.ComponentModel.Browsable(false)]
        public string Secret { get; set; }

        /// <summary>Never written.</summary>
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public string Internal { get; set; }

        /// <summary>Shown.</summary>
        [System.ComponentModel.Description("Raised when shown")]
        public event EventHandler Shown;

        /// <summary>Hidden.</summary>
        [System.ComponentModel.Browsable(false)]
        public event EventHandler Hidden;

        /// <summary>Raises both, so they are used.</summary>
        public void Raise() { if (Shown != null) Shown(this, EventArgs.Empty); if (Hidden != null) Hidden(this, EventArgs.Empty); }
    }

    /// <summary>A control kept out of the toolbox.</summary>
    [System.ComponentModel.ToolboxItem(false)]
    public class HiddenControl : Border
    {
    }

    /// <summary>The data of a view in the self-test of ItemsSource: a collection of runs.</summary>
    public class SampleRunsModel
    {
        /// <summary>The runs.</summary>
        public System.Collections.ObjectModel.ObservableCollection<SampleRunItem> Runs { get; } = new System.Collections.ObjectModel.ObservableCollection<SampleRunItem>();

        /// <summary>The run chosen.</summary>
        public SampleRunItem Chosen { get; set; }

        /// <summary>Studies, each with its runs: a tree of two classes.</summary>
        public System.Collections.Generic.List<SampleStudyItem> Studies { get; } = new System.Collections.Generic.List<SampleStudyItem>();
    }

    /// <summary>A study of runs, for the designer's tests of ItemsSource.</summary>
    public class SampleStudyItem
    {
        /// <summary>A title.</summary>
        public string Title { get; set; }

        /// <summary>Its runs.</summary>
        public System.Collections.Generic.List<SampleRunItem> Children { get; } = new System.Collections.Generic.List<SampleRunItem>();
    }

    /// <summary>A run, for the designer's tests of ItemsSource.</summary>
    public class SampleRunItem
    {
        /// <summary>A name.</summary>
        public string Name { get; set; }

        /// <summary>A count.</summary>
        public int Steps { get; set; }

        /// <summary>Runs made from it.</summary>
        public System.Collections.Generic.List<SampleRunItem> Children { get; } = new System.Collections.Generic.List<SampleRunItem>();

        /// <summary>Finished.</summary>
        public bool Done { get; set; }

        /// <summary>Looked at, or not yet said.</summary>
        public bool? Reviewed { get; set; }

        /// <summary>How fast.</summary>
        public SampleSpeed Speed { get; set; }

        /// <summary>When it started.</summary>
        public System.DateTime Started { get; set; }
    }

    /// <summary>How fast a run is, for the designer's tests of the typed columns.</summary>
    public enum SampleSpeed
    {
        /// <summary>Slow.</summary>
        Slow,
        /// <summary>Fast.</summary>
        Fast,
    }

    /// <summary>The data of a view in the self-test of bindings.</summary>
    public class SampleModel
    {
        /// <summary>A name.</summary>
        public string Name { get; set; }

        /// <summary>A number.</summary>
        public double Amplitude { get; set; }

        /// <summary>A switch.</summary>
        public bool Enabled { get; set; }
    }
}
