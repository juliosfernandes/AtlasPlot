using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using AtlasPlot.Controls;
using AtlasPlot.Designer.Code;
using AtlasPlot.Designer.Ui;
using AtlasPlot.Interactivity;

namespace AtlasPlot.Designer.SelfTest
{
    /// <summary>
    /// Tests of the designer run inside another program: a view hosted by a window that is not the designer's, files in
    /// the encoding Windows gives them, the typing in progress kept by a save.
    /// </summary>
    internal sealed class EmbeddingTests
    {
        private readonly List<string> lines = new List<string>();
        private int failed;

        /// <summary>The lines of the report: "ok" or "FAIL" and what was checked.</summary>
        public IList<string> Lines { get { return lines; } }

        /// <summary>The number of checks that failed.</summary>
        public int Failed { get { return failed; } }

        /// <summary>Each line of the report as it is made (null: none).</summary>
        public Action<string> Echo { get; set; }

        /// <summary>False where Skia cannot draw (the page has no controls drawn to type on).</summary>
        public bool WithNativeSkia { get; set; } = true;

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
                if (Echo != null) Echo(lines[lines.Count - 1]);
                failed++;
            }
        }

        /// <summary>Runs every test in a new folder under <paramref name="root"/>.</summary>
        public void Run(string root)
        {
            Test("a designer file in the ANSI code page", () => AnsiFile(Path.Combine(root, "ansi")));
            Test("Ctrl+S while a text is typed", () => SaveWhileTyping(Path.Combine(root, "typing")));
            Test("one view alone (SingleDocument)", () => SingleView(Path.Combine(root, "single")));
            Test("Undo, Redo and Save done by the window", () => CommandsOfTheWindow(Path.Combine(root, "commands")));
            Test("a file changed by another program, left to the window", () => ChangedFile(Path.Combine(root, "changed")));
            Test("a text not saved put back (Restore)", () => Restore(Path.Combine(root, "restore")));
            Test("the internals of the library seen by the designer", Internals);
            Test("the colors of the designer from its window (a code editor's theme)", () => WindowTheme(Path.Combine(root, "window-theme")));
            Test("the colors from the window: the buttons of the inspector and the icons as in a designer made in them", () => WindowThemeLook(Path.Combine(root, "window-theme-look")));
            Test("the colors from the window wait while the name or a property is typed", () => WindowThemeWhileTyping(Path.Combine(root, "window-theme-typing")));
            Test("a picture dropped on an image, or double clicked in the project, is its Source", () => PictureOfImage(Path.Combine(root, "image-source")));
            Test("a polar axes on the page: drawn with its sample, the tasks of its title and legend", () => PolarOnPage(Path.Combine(root, "polar-page")));
            Test("a context menu: its task, in the outline inside its control, shown open below it with its items on the page", () => ContextMenuOnPage(Path.Combine(root, "context-menu")));
            Test("a drop in a WrapPanel: between two controls, at the end of a line where it wraps, and a control dragged to the front", () => WrapDrops(Path.Combine(root, "wrap-drops")));
            Test("a clipboard another program holds: nothing cut, the copy before kept", () => BusyClipboard(Path.Combine(root, "clipboard-busy")));
            Test("cut in a view, pasted in another", () => CutIntoAnotherView(Path.Combine(root, "clipboard-views")));
            Test("the outline made again: its branches folded and its scrolling kept", () => OutlineKept(Path.Combine(root, "outline-kept")));
            Test("the page drawn at another zoom: the outline, the inspector and the code left as they are", () => ZoomRedraw(Path.Combine(root, "outline-zoom")));
            Test("the control selected inside a folded branch: the branch stays folded", () => SelectedInFolded(Path.Combine(root, "outline-selected")));
            Test("a new build and another zoom in the same poll: everything made again", () => BuildAndZoom(Path.Combine(root, "build-zoom")));
            Test("a control inserted or pasted: its line shown in the outline", () => NewLineShown(Path.Combine(root, "outline-new")));
            Test("Alt with a shortcut of the designer: no key tips when it is let go", () => AltShortcutNoKeyTips(Path.Combine(root, "alt-keytips")));
        }

        // a window of another program: it takes Undo, Redo and Save itself when Takes, and notes what it was asked
        internal sealed class HostWindow : IDesignerWindow
        {
            public readonly List<string> Commands = new List<string>();
            public readonly List<string> Opened = new List<string>();
            public bool Takes = true;
            public bool OpenView(string path) { Opened.Add(path); return true; }
            public string AskOpenFile() { return null; }
            public string AskNewFile() { return null; }
            public string AskFolder(string title, string current) { return null; }
            public string[] AskImages() { return null; }
            public string AskProject() { return null; }
            public AtlasPlot.Icons.IconSource ShellIcon(string path, bool folder) { return null; }
            public string AskFile(string title, string filter) { return null; }
            // the clipboard of the system: when Busy, another program holds it, and it keeps what it had
            public bool Busy;
            public int Writes;
            public string Clipboard;
            public string ClipboardText { get { return Clipboard; } }
            public bool SetClipboardText(string text) { Writes++; if (Busy) return false; Clipboard = text; return true; }
            public string AskZip(string title) { return null; }
            public bool? AskSaveChanges(string file) { return false; }
            public void SetTitle(string title) { }
            public void Exit() { }
            public bool RunDocumentCommand(DocumentCommand command, int count) { Commands.Add(command + " " + count); return Takes; }
        }

        // the clipboard held by another program: a cut deletes nothing, a copy and a cut say why, the designer's copy before
        // (on the clipboard of the system and its own) is what Ctrl+V pastes
        private void BusyClipboard(string folder)
        {
            string file = CodeTests.ProjectFiles(folder);
            var window = new HostWindow { Takes = false };
            Figure figure;
            DesignerView view = Hosted(window, folder, out figure);
            Check(view.Open(file), "the view open");
            DesignSession s = view.Session;
            s.Selected = s.Doc.Find("ok");
            Press(view, 'C', KeyModifiers.Control);
            string before = window.Clipboard;
            Check(DesignSession.IsCopied(before) && s.Clipboard == before, "ok copied: on the clipboard of the system and the designer's");

            window.Busy = true;
            int undos = s.UndoNames.Count;
            s.Selected = s.Doc.Find("cancel");
            Press(view, 'X', KeyModifiers.Control);
            string said = view.StatusText ?? "";
            Check(s.Doc.Find("cancel") != null && s.UndoNames.Count == undos, "Ctrl+X with the clipboard held: cancel not deleted, no step to undo (" + (s.Doc.Find("cancel") != null ? "there" : "DELETED") + ", " + (s.UndoNames.Count - undos) + " more)");
            Check(said.IndexOf("in use by another program", StringComparison.OrdinalIgnoreCase) >= 0, "and the status bar says the clipboard is in use: " + said);
            Check(s.Clipboard == before, "the designer's copy is still ok, not cancel");

            Press(view, 'C', KeyModifiers.Control);
            said = view.StatusText ?? "";
            Check(said.IndexOf("in use by another program", StringComparison.OrdinalIgnoreCase) >= 0 && s.Clipboard == before && s.UndoNames.Count == undos,
                "Ctrl+C with the clipboard held: said (" + said + "), the copy before kept, no step to undo");

            window.Busy = false;
            s.Selected = s.Doc.Root;
            var had = new HashSet<string>(s.Doc.Nodes.Select(n => n.Field));
            string okContent = s.Doc.Find("ok").Get("Content"), cancelContent = s.Doc.Find("cancel").Get("Content");
            Press(view, 'V', KeyModifiers.Control);
            List<DesignNode> pasted = s.Doc.Nodes.Where(n => !had.Contains(n.Field)).ToList();
            Check(pasted.Count == 1 && pasted[0].Get("Content") == okContent && okContent != cancelContent,
                "Ctrl+V pastes the copy before (ok), not cancel: " + string.Join(", ", pasted.Select(n => n.Field + " " + n.Get("Content"))) + " (" + view.StatusText + ")");

            // the other copies: Copy Path, Copy Relative Path and the copy of the inspector say so too
            window.Busy = true;
            int writes = window.Writes;
            var copyPath = view.TabMenu(0).FirstOrDefault(m => m.Header == "Copy Path");
            if (copyPath != null) copyPath.OnClick();
            said = view.StatusText ?? "";
            Check(copyPath != null && window.Writes == writes + 1 && said.IndexOf("in use by another program", StringComparison.OrdinalIgnoreCase) >= 0, "Copy Path with the clipboard held: said (" + said + ")");

            // an empty value copied (a cell of the inspector with nothing in it): no word of a clipboard in use
            window.Busy = false;
            view.ToClipboard("");
            said = view.StatusText ?? "";
            Check(said.IndexOf("in use", StringComparison.OrdinalIgnoreCase) < 0, "an empty value copied: not said to be in use (" + said + ")");
        }

        // the usual case: cut in a view, pasted in another (in VS Code, two tabs, two processes: only the clipboard of the
        // system goes from one to the other)
        private void CutIntoAnotherView(string folder)
        {
            string first = CodeTests.ProjectFiles(Path.Combine(folder, "a")), second = CodeTests.ProjectFiles(Path.Combine(folder, "b"));
            var window = new HostWindow { Takes = false };
            Figure f1, f2;
            DesignerView a = Hosted(window, Path.Combine(folder, "a"), out f1), b = Hosted(window, Path.Combine(folder, "b"), out f2);
            Check(a.Open(first) && b.Open(second), "two views open, in two designers");
            b.Session.Selected = b.Session.Doc.Find("cancel");
            b.Session.Delete(b.Session.Selection);   // a place free for the control cut in the other
            a.Session.Selected = a.Session.Doc.Find("cancel");
            Press(a, 'X', KeyModifiers.Control);
            Check(a.Session.Doc.Find("cancel") == null && DesignSession.IsCopied(window.Clipboard), "Ctrl+X in the first: cancel gone, on the clipboard (" + a.StatusText + ")");
            b.Session.Selected = b.Session.Doc.Root;
            Press(b, 'V', KeyModifiers.Control);
            Check(b.Session.Doc.Find("cancel") != null, "Ctrl+V in the second: cancel there (" + b.StatusText + ")");
        }

        private static ViewItem OutlineLine(DesignerView view, string field) { return FindLine(view.Outline.Items, field); }

        private static ViewItem FindLine(IEnumerable<ViewItem> items, string field)
        {
            foreach (ViewItem i in items)
            {
                var d = i.Tag as DesignNode;
                if (d != null && d.Field == field) return i;
                ViewItem inner = FindLine(i.Items, field);
                if (inner != null) return inner;
            }
            return null;
        }

        private static bool Folded(DesignerView view, string field)
        {
            var t = OutlineLine(view, field) as TreeViewItem;
            return t != null && !t.IsExpanded;
        }

        // a panel with a few controls in it, and enough controls under it for the outline to scroll
        private static string Crowd(DesignSession s)
        {
            DesignNode panel = s.Insert(typeof(StackPanel), s.Doc.Root);
            s.Insert(typeof(Button), panel);
            s.Insert(typeof(Button), panel);
            for (int i = 0; i < 24; i++) s.Insert(typeof(CheckBox), s.Doc.Root);
            return panel.Field;
        }

        // a branch folded, the outline scrolled: an edit, a rename and its undo, another view shown and back keep both
        private void OutlineKept(string folder)
        {
            string first = CodeTests.ProjectFiles(Path.Combine(folder, "a")), second = CodeTests.ProjectFiles(Path.Combine(folder, "b"));
            var window = new HostWindow { Takes = false };
            Figure figure;
            DesignerView view = Hosted(window, Path.Combine(folder, "a"), out figure);
            Check(view.Open(first), "the view open");
            DesignSession s = view.Session;
            string panel = Crowd(s);
            Layout(figure);
            var line = OutlineLine(view, panel) as TreeViewItem;
            line.IsExpanded = false;
            view.Outline.ScrollOffset = 60;
            Layout(figure);
            float scrolled = view.Outline.ScrollOffset;
            s.Selected = s.Doc.Find("cancel");
            Check(scrolled > 0, "the outline scrolled (" + scrolled + ")");

            s.SetValue(s.Doc.Find("ok"), "Content", "\"Sim\"");
            Layout(figure);
            Check(Folded(view, panel), "an edit: " + panel + " still folded in the outline");
            Check(Math.Abs(view.Outline.ScrollOffset - scrolled) < 1, "an edit: the outline as far scrolled (" + view.Outline.ScrollOffset + ", was " + scrolled + ")");
            Check(s.Selected != null && s.Selected.Field == "cancel" && view.Outline.SelectedItem != null && ((DesignNode)view.Outline.SelectedItem.Tag).Field == "cancel", "an edit: cancel still selected, in the outline too");

            s.Rename(s.Doc.Find(panel), "painel");
            Layout(figure);
            Check(Folded(view, "painel"), "a rename: the panel folded under its new name");
            s.Undo();
            Layout(figure);
            Check(Folded(view, panel), "the rename undone: folded under its old name");
            s.Redo();
            Layout(figure);
            Check(Folded(view, "painel"), "redone: folded under the new name again");

            // another view, in another tab: its outline its own; back, this one as it was left
            float here = view.Outline.ScrollOffset;
            Check(view.Open(second), "a second view open");
            Layout(figure);
            Check(!view.Session.Doc.Nodes.Any(n => Folded(view, n.Field)), "the second view: nothing folded in its outline");
            Check(view.Open(first), "back to the first");
            Layout(figure);
            Check(Folded(view, "painel") && Math.Abs(view.Outline.ScrollOffset - here) < 1, "the first view: still folded and as far scrolled (" + view.Outline.ScrollOffset + ", was " + here + ")");
        }

        // a redraw at another scale draws the page again and nothing else
        private void ZoomRedraw(string folder)
        {
            string file = CodeTests.ProjectFiles(folder);
            var window = new HostWindow { Takes = false };
            Figure figure;
            DesignerView view = Hosted(window, folder, out figure);
            Check(view.Open(file), "the view open");
            DesignSession s = view.Session;
            string panel = Crowd(s);
            s.Selected = s.Doc.Find("ok");
            Layout(figure);
            var line = OutlineLine(view, panel) as TreeViewItem;
            line.IsExpanded = false;
            ViewItem root = OutlineLine(view, s.Doc.Root.Field);
            int filled = view.ViewsFilled;
            PreviewResult before = s.Last;
            s.Redraw(s.Scale * 1.5f);
            Layout(figure);
            Check(ReferenceEquals(OutlineLine(view, s.Doc.Root.Field), root) && view.Outline.ItemRect(root).Width > 0, "the outline not made again: the root's line the same, in its place");
            Check(Folded(view, panel), "and " + panel + " still folded");
            Check(view.ViewsFilled == filled, "the outline, the inspector and the code not filled again (" + (view.ViewsFilled - filled) + " times)");
            Check(!ReferenceEquals(s.Last, before) && ReferenceEquals(view.Canvas.ShownPreview, s.Last), "the page drawn again, at the new scale (" + (s.Last != null ? s.Last.PixelWidth + " pixels wide" : "none") + ")");
        }

        // the outline made again with the same selection inside a folded branch: nothing opened, nothing scrolled; another
        // control selected (as a click on the page, Tab or the search box do) opens its branch
        private void SelectedInFolded(string folder)
        {
            string first = CodeTests.ProjectFiles(Path.Combine(folder, "a")), second = CodeTests.ProjectFiles(Path.Combine(folder, "b"));
            var window = new HostWindow { Takes = false };
            Figure figure;
            DesignerView view = Hosted(window, Path.Combine(folder, "a"), out figure);
            Check(view.Open(first), "the view open");
            DesignSession s = view.Session;
            string panel = Crowd(s);
            string[] inside = s.Doc.Find(panel).Children.Select(c => c.Field).ToArray();
            s.Selected = s.Doc.Find(inside[0]);
            Layout(figure);
            ((TreeViewItem)OutlineLine(view, panel)).IsExpanded = false;
            view.Outline.ScrollOffset = 60;
            Layout(figure);
            float scrolled = view.Outline.ScrollOffset;
            Func<string, string[], bool> kept = (what, selected) =>
            {
                Layout(figure);
                bool folded = Folded(view, panel), still = Math.Abs(view.Outline.ScrollOffset - scrolled) < 1;
                string[] now = s.Selection.Select(n => n.Field).ToArray();
                bool same = now.Length == selected.Length && !now.Except(selected).Any();
                Check(folded && still && same, what + ": " + panel + (folded ? " folded" : " OPENED") + ", scrolled " + view.Outline.ScrollOffset + " (was " + scrolled + "), selected " + string.Join(", ", now));
                return folded;
            };
            s.SetValue(s.Doc.Find(inside[0]), "Content", "\"Um\"");
            kept("a property of " + inside[0] + " edited", new[] { inside[0] });
            s.Undo();
            kept("undone", new[] { inside[0] });
            s.Redo();
            kept("redone", new[] { inside[0] });
            s.SelectAll(new[] { s.Doc.Find(inside[0]), s.Doc.Find(inside[1]) });
            Layout(figure);
            ((TreeViewItem)OutlineLine(view, panel)).IsExpanded = false;
            view.Outline.ScrollOffset = scrolled;
            Layout(figure);
            s.SetValue(s.Doc.Find(inside[1]), "Content", "\"Dois\"");
            kept("two selected, one edited", inside);
            Check(view.Open(second), "another view shown");
            Layout(figure);
            Check(view.Open(first), "and back");
            kept("back from the other view", inside);

            // another control of the branch selected, as a click on the page does: the branch opens to show it
            s.Selected = s.Doc.Find(inside[1]);
            Layout(figure);
            Check(!Folded(view, panel), "another control selected in the branch: " + panel + " opened to show it");
        }

        // a line in sight in the outline: in its rows, not scrolled away nor under a folded branch
        private static bool InSight(DesignerView view, string field)
        {
            ViewItem line = OutlineLine(view, field);
            if (line == null) return false;
            ScottPlot.PixelRect r = view.Outline.ItemRect(line), o = view.Outline.LastRect;
            float top = Math.Min(r.Top, r.Bottom), bottom = Math.Max(r.Top, r.Bottom), oTop = Math.Min(o.Top, o.Bottom), oBottom = Math.Max(o.Top, o.Bottom);
            return r.Width > 0 && bottom - top > 0 && top >= oTop - 1 && bottom <= oBottom + 1;
        }

        // a control inserted or pasted at the end of a long list, or into a folded branch, is selected: the outline scrolls
        // to its line and opens the branch over it, as for any other new selection
        private void NewLineShown(string folder)
        {
            string file = CodeTests.ProjectFiles(folder);
            var window = new HostWindow { Takes = false };
            Figure figure;
            DesignerView view = Hosted(window, folder, out figure);
            Check(view.Open(file), "the view open");
            DesignSession s = view.Session;
            string panel = Crowd(s);
            s.Selected = s.Doc.Find("ok");
            Layout(figure);
            Func<string, string, string> check = (what, field) =>
            {
                Layout(figure);
                bool selected = s.Selected != null && s.Selected.Field == field;
                Check(selected && InSight(view, field), what + ": " + field + (selected ? " selected" : " NOT selected") + ", its line " + (InSight(view, field) ? "in sight" : "NOT in sight") + " (scrolled " + view.Outline.ScrollOffset + ")");
                return field;
            };
            Action top = () => { s.Selected = s.Doc.Find("ok"); Layout(figure); view.Outline.ScrollOffset = 0; Layout(figure); };
            Action fold = () => { ((TreeViewItem)OutlineLine(view, panel)).IsExpanded = false; Layout(figure); };

            top();
            check("a check box inserted at the end", s.Insert(typeof(CheckBox), s.Doc.Root).Field);
            top();
            fold();
            check("a button inserted into the folded panel", s.Insert(typeof(Button), s.Doc.Find(panel)).Field);
            string copied = s.Copy(new[] { s.Doc.Find("cancel") });
            top();
            s.Paste(copied, s.Doc.Root, -1);
            check("cancel pasted at the end", s.Selected != null ? s.Selected.Field : "nothing");
            top();
            fold();
            s.Paste(copied, s.Doc.Find(panel), -1);
            check("cancel pasted into the folded panel", s.Selected != null ? s.Selected.Field : "nothing");

            // a rename is not a new selection, nor an edit of the same one: the outline left where it is
            string renamed = s.Selected.Field;
            fold();
            view.Outline.ScrollOffset = 0;
            Layout(figure);
            s.Rename(s.Doc.Find(renamed), "colado");
            Layout(figure);
            Check(Folded(view, panel) && view.Outline.ScrollOffset < 1, "a rename of the control selected: the panel still folded, the outline not scrolled (" + view.Outline.ScrollOffset + ")");
        }

        // Alt+Up moves the control selected; the Alt let go after it shows no key tips (the window gave the key to the
        // designer, the ribbon never saw it). Alt alone still shows them
        private void AltShortcutNoKeyTips(string folder)
        {
            string file = CodeTests.ProjectFiles(folder);
            var window = new HostWindow { Takes = false };
            Figure figure;
            DesignerView view = Hosted(window, folder, out figure);
            Check(view.Open(file), "the view open");
            DesignSession s = view.Session;
            s.Selected = s.Doc.Find("cancel");
            figure.Input.Process(new AtlasPlot.Interactivity.UserActions.KeyDown(Key.Alt));
            bool moved = view.HandleShortcut(Key.Up, KeyModifiers.Alt);
            figure.Input.Process(new AtlasPlot.Interactivity.UserActions.KeyUp(Key.Alt));
            Check(moved && s.Doc.Root.Children[0].Field == "cancel", "Alt+Up: cancel moved up (" + string.Join(", ", s.Doc.Root.Children.Select(c => c.Field)) + ")");
            Check(!view.Ribbon.ShowKeyTips, "the Alt let go after Alt+Up: no key tips");
            figure.Input.Process(new AtlasPlot.Interactivity.UserActions.KeyDown(Key.Alt));
            figure.Input.Process(new AtlasPlot.Interactivity.UserActions.KeyUp(Key.Alt));
            Check(view.Ribbon.ShowKeyTips, "Alt alone: the key tips shown");
            view.Ribbon.ShowKeyTips = false;
        }

        // the build of the project written again and the zoom changed before the same poll: the toolbox, the outline and the
        // inspector made again, at the new scale
        private void BuildAndZoom(string folder)
        {
            string file = CodeTests.ProjectFiles(folder);
            var window = new HostWindow { Takes = false };
            Figure figure;
            DesignerView view = Hosted(window, folder, out figure);
            Check(view.Open(file), "the view open");
            DesignSession s = view.Session;
            s.Selected = s.Doc.Find("ok");
            Layout(figure);
            int filled = view.ViewsFilled, toolbox = view.ToolboxFilled;
            float scale = s.Scale;
            string bin = Path.Combine(folder, "bin", "Debug");
            Directory.CreateDirectory(bin);
            File.Copy(typeof(EmbeddingTests).Assembly.Location, Path.Combine(bin, "Demo.dll"), true);   // a build of the project
            view.Canvas.Zoom = scale * 1.5f;
            Layout(figure);   // the canvas asks for the new scale
            view.Poll();
            Layout(figure);
            Check(Math.Abs(s.Scale - scale * 1.5f) < 0.01f, "the page at the new scale (" + s.Scale + ")");
            Check(view.ToolboxFilled > toolbox, "the toolbox filled again from the new build (" + (view.ToolboxFilled - toolbox) + " times)");
            Check(view.ViewsFilled > filled, "the outline, the inspector and the code filled again (" + (view.ViewsFilled - filled) + " times)");
            Check(view.StatusText != null && view.StatusText.IndexOf("build", StringComparison.OrdinalIgnoreCase) >= 0, "the status bar says the build was loaded again: " + view.StatusText);
        }

        // the window gives the designer its colors (VS Code's theme): the view, its undo, its changes and the text being typed
        // are left as they are, the settings of the designer alone too
        private void WindowTheme(string folder)
        {
            string file = CodeTests.ProjectFiles(folder);
            var window = new HostWindow { Takes = false };
            Figure figure;
            string settingsFile = Path.Combine(folder, "settings.txt");
            DesignerView view = Hosted(window, folder, out figure);
            Check(view.Open(file), "the view open");
            DesignSession s = view.Session;
            Layout(figure);
            bool mine = Fluent.Dark;
            string settingsBefore = File.Exists(settingsFile) ? File.ReadAllText(settingsFile) : "";
            int undos = s.UndoNames.Count;
            bool dirty = s.IsDirty;
            string text = DesignerFile.Write(s.Doc);
            bool typing = view.Canvas.BeginTextEdit(s.Doc.Find("ok"));
            if (typing) view.Canvas.TextEditor.Text = "Meio";
            view.WindowDark = !mine;
            Layout(figure);
            Check(Fluent.Dark == !mine && figure.Theme != null, "the designer in the colors its window gave (" + (Fluent.Dark ? "dark" : "light") + ")");
            Check(s.UndoNames.Count == undos && s.IsDirty == dirty && DesignerFile.Write(s.Doc) == text, "the view as it was: no step to undo, not changed");
            if (typing)
            {
                Check(view.Canvas.TextEditor != null && view.Canvas.TextEditor.Text == "Meio", "the text being typed on the page still there");
                view.Canvas.TextEditor.Text = "Meio texto";
                view.Canvas.FinishTextEdit(true);
                Check(s.Doc.Find("ok").Get("Content") == "\"Meio texto\"", "and goes on: " + s.Doc.Find("ok").Get("Content"));
            }
            else if (WithNativeSkia) Check(false, "a text typed on the page (F2)");
            string settingsAfter = File.Exists(settingsFile) ? File.ReadAllText(settingsFile) : "";
            Check(settingsAfter == settingsBefore, "the settings of the designer alone not written");
            view.WindowDark = null;
            Check(Fluent.Dark == mine, "given back to the designer's own choice");
        }

        private void WrapDrops(string folder)
        {
            string file = CodeTests.ProjectFiles(folder);
            Figure figure;
            DesignerView view = Hosted(new HostWindow { Takes = false }, folder, out figure);
            Check(view.Open(file), "the view open");
            DesignSession s = view.Session;
            DesignNode wrap = s.Insert(typeof(WrapPanel), s.Doc.Root, 0);
            s.SetValue(wrap, "Width", 250f);
            var items = new List<DesignNode>();
            for (int i = 0; i < 5; i++)
            {
                DesignNode b = s.Insert(typeof(Button), wrap);
                s.SetValue(b, "Width", 100f);
                s.SetValue(b, "Height", 30f);
                items.Add(b);
            }
            Layout(figure);
            Layout(figure);
            DesignCanvas canvas = view.Canvas;
            Func<DesignNode, ScottPlot.PixelRect> rect = n => canvas.RectOf(n);
            ScottPlot.PixelRect r0 = rect(items[0]), r1 = rect(items[1]), r2 = rect(items[2]);
            Check(r2.Top > r1.Bottom - 1 && Math.Abs(r2.Left - r0.Left) < 1, "two in a line, the third on the next");
            Func<float, float, DesignNode, DropTarget> at = (x, y, moving) => canvas.DropAt(new ScottPlot.Pixel(x, y), moving);
            DropTarget between = at(r1.Left + 5, (r1.Top + r1.Bottom) / 2, null);
            Check(between != null && between.Parent == wrap && between.Index == 1 && Math.Abs(between.Mark.Left - r1.Left) < 6 && between.Mark.Height > 0,
                "between the first two: before the second, a line at its left " + (between == null ? "" : between.Index + " " + between.Mark));
            DropTarget end = at(r1.Right - 5, (r1.Top + r1.Bottom) / 2, null);
            Check(end != null && end.Index == 2 && Math.Abs(end.Mark.Left - r1.Right) < 6 && end.Mark.Bottom <= r2.Top + 1,
                "at the end of the first line, where it wraps: after the second, the line along the first line " + (end == null ? "" : end.Index + " " + end.Mark));
            DropTarget next = at(r2.Left + 5, (r2.Top + r2.Bottom) / 2, null);
            Check(next != null && next.Index == 2 && next.Mark.Top >= r1.Bottom - 1, "at the start of the second line: the same place, its line on the second line");
            ScottPlot.PixelRect last = rect(items[4]);
            DropTarget front = at(r0.Left + 5, (r0.Top + r0.Bottom) / 2, items[4]);
            Check(front != null && front.Parent == wrap && front.Index == 0, "the last dragged to before the first");
            if (front != null) s.Move(items[4], front.Parent, front.Index);
            Check(wrap.Children[0] == items[4] && last.Width > 0, "moved first");

            // one control a line: all start at the same left, each on its own line
            Func<int, ScottPlot.PixelRect> kid = i => rect(wrap.Children[i]);
            Func<ScottPlot.PixelRect, float> midY = r => (r.Top + r.Bottom) / 2, midX = r => (r.Left + r.Right) / 2;
            s.SetValue(wrap, "Width", 120f);
            Layout(figure);
            Layout(figure);
            DropTarget t = at(kid(1).Left + 5, midY(kid(1)), null);
            Check(t != null && t.Index == 1 && t.Mark.Top >= kid(0).Bottom - 1, "one a line: before the second, on its line " + (t == null ? "" : t.Index + " " + t.Mark));
            t = at(kid(1).Right - 5, midY(kid(1)), null);
            Check(t != null && t.Index == 2, "one a line: after the second " + (t == null ? "" : t.Index.ToString()));
            s.SetValue(wrap, "Orientation", Orientation.Vertical);
            s.SetValue(wrap, "Width", 600f);
            s.SetValue(wrap, "Height", 50f);
            Layout(figure);
            Layout(figure);
            Check(kid(1).Left >= kid(0).Right - 1 && Math.Abs(kid(1).Top - kid(0).Top) < 1, "down, one a column");
            t = at(midX(kid(1)), kid(1).Top + 5, null);
            Check(t != null && t.Index == 1, "one a column: above the second " + (t == null ? "" : t.Index.ToString()));
            t = at(midX(kid(1)), kid(1).Bottom - 5, null);
            Check(t != null && t.Index == 2, "one a column: below the second " + (t == null ? "" : t.Index.ToString()));
            // margins: one on a new line starts right of the first, one lower on the same line
            s.SetValue(wrap, "Orientation", Orientation.Horizontal);
            s.SetValue(wrap, "Width", 250f);
            s.SetValue(wrap, "Height", 300f);
            s.SetValue(wrap.Children[1], "Margin", new Thickness(60, 0, 0, 0));
            s.SetValue(wrap.Children[2], "Width", 80f);
            s.SetValue(wrap.Children[2], "Margin", new Thickness(0, 10, 0, 0));
            Layout(figure);
            Layout(figure);
            Check(kid(1).Top >= kid(0).Bottom - 1 && kid(1).Left > kid(0).Left + 50 && kid(2).Left >= kid(1).Right - 1, "margins: the second on a new line, right of the first; the third beside it");
            t = at(kid(1).Left + 5, midY(kid(1)), null);
            Check(t != null && t.Index == 1, "margins: before the second " + (t == null ? "" : t.Index.ToString()));
            t = at(kid(2).Left + 5, midY(kid(2)), null);
            Check(t != null && t.Index == 2, "margins: between the second and the third " + (t == null ? "" : t.Index.ToString()));
            t = at(kid(0).Right - 5, midY(kid(0)), null);
            Check(t != null && t.Index == 1 && t.Mark.Bottom <= kid(1).Top + 1, "margins: at the end of the first line " + (t == null ? "" : t.Index + " " + t.Mark));
        }

        private void PolarOnPage(string folder)
        {
            string file = CodeTests.ProjectFiles(folder);
            Figure figure;
            DesignerView view = Hosted(new HostWindow { Takes = false }, folder, out figure);
            Check(view.Open(file), "the view open");
            DesignSession s = view.Session;
            DesignNode polar = s.Insert(typeof(AxesPolar), s.Doc.Root);
            s.SetValue(polar, "Height", 200f);
            Layout(figure);
            Layout(figure);
            ScottPlot.PixelRect r = view.Canvas.RectOf(polar);
            Check(r.Width > 50 && r.Height > 50 && polar.Info != null && polar.Info.TypeName == "AxesPolar", "drawn on the page: " + r);
            List<string> tasks = view.MenuOf(polar, false).Select(i => i.Header).ToList();
            Check(tasks.Contains("Title…") && tasks.Contains("Legend") && !tasks.Contains("X label…") && !tasks.Any(t => t != null && t.StartsWith("Log scale", StringComparison.Ordinal)),
                "its tasks: title and legend: " + string.Join(", ", tasks));
            view.MenuOf(polar, false).First(i => i.Header == "Legend").Invoke();
            Check(s.HasPlotCall(polar, "ShowLegend") && !DesignerFile.Write(s.Doc).Contains("sample"), "the legend on, the sample not written");
        }

        private void ContextMenuOnPage(string folder)
        {
            string file = CodeTests.ProjectFiles(folder);
            Figure figure;
            DesignerView view = Hosted(new HostWindow { Takes = false }, folder, out figure);
            Check(view.Open(file), "the view open");
            DesignSession s = view.Session;
            DesignNode ok = s.Doc.Find("ok");
            s.Selected = ok;
            Layout(figure);
            MenuItem task = view.MenuOf(ok, false).FirstOrDefault(i => i.Header == "Add context menu");
            Check(task != null, "the task Add context menu");
            if (task == null) return;
            task.Invoke();
            Layout(figure);
            Layout(figure);
            DesignNode menu = s.ContextMenuOf(ok);
            Check(menu != null && s.Selected == menu.Children[0], "added, its item selected");
            if (menu == null) return;
            Func<IEnumerable<ViewItem>, IEnumerable<ViewItem>> all = null;
            all = items => items.SelectMany(i => new[] { i }.Concat(all(i.Items)));
            ViewItem okLine = all(view.Outline.Items).FirstOrDefault(i => i.Tag == ok);
            Check(okLine != null && okLine.Items.Any(i => i.Tag == menu) && !view.Outline.Items.Any(i => i.Tag == menu), "in the outline inside ok, not at the top");
            DesignCanvas canvas = view.Canvas;
            ScottPlot.PixelRect okRect = canvas.RectOf(ok), itemRect = canvas.RectOf(menu.Children[0]);
            Check(itemRect.Width > 0 && itemRect.Top >= okRect.Bottom - 2 && Math.Abs(itemRect.Left - okRect.Left) < 40,
                "shown open below ok, its item on the page: " + itemRect + " under " + okRect);
            view.MenuOf(menu, false).First(i => i.Header == "Add item").Invoke();
            Layout(figure);
            Layout(figure);
            Check(menu.Children.Count == 2 && canvas.RectOf(menu.Children[1]).Top >= itemRect.Bottom - 1, "an item added below the first");
            s.Selected = ok;
            Layout(figure);
            Layout(figure);
            Check(canvas.RectOf(menu.Children[0]).Width == 0, "closed when its control is selected");
        }

        private void PictureOfImage(string folder)
        {
            string file = CodeTests.ProjectFiles(folder);
            string svg = Path.Combine(folder, "sun.svg");
            File.WriteAllText(svg, "<svg xmlns='http://www.w3.org/2000/svg' width='32' height='24'><circle cx='16' cy='12' r='8' fill='orange'/></svg>");
            Figure figure;
            DesignerView view = Hosted(new HostWindow { Takes = false }, folder, out figure);
            Check(view.Open(file), "the view open");
            DesignSession s = view.Session;
            DesignNode image = s.Insert(typeof(AtlasPlot.Controls.Image), s.Doc.Root);
            view.SetIconFromFile(image, svg);
            Check(image.Get("Source") != null && image.Get("Source").Contains("sun.svg") && image.Get("Icon") == null, "dropped on it: its Source " + image.Get("Source"));
            s.Undo();
            image = s.Doc.Find(image.Field);   // an undo makes the nodes again
            Check(image.Get("Source") == null, "undone");
            s.Selected = image;
            view.OpenProjectItem(new ProjectNode { Name = "sun.svg", Kind = ProjectNodeKind.Image, FullPath = svg, RelativePath = "sun.svg" });
            Check(image.Get("Source") != null && image.Get("Source").Contains("sun.svg"), "double clicked in the project: its Source; said " + view.StatusText);
            DesignNode button = s.Doc.Find("ok");
            view.SetIconFromFile(button, svg);
            Check(button.Get("Icon") != null && button.Get("Source") == null, "a button keeps its Icon");
        }

        private static string Svg(AtlasPlot.Icons.IconSource icon)
        {
            var svg = icon as AtlasPlot.Icons.SvgIcon;
            return svg != null ? svg.Svg : icon == null ? "none" : icon.GetType().Name;
        }

        // made dark then given light by its window, and made light then given dark: the buttons of the inspector (with the
        // tab of the events shown), their icons and those of the breadcrumbs are those of a designer made in the new colors
        private void WindowThemeLook(string folder)
        {
            foreach (bool madeDark in new[] { true, false })
            {
                string sub = Path.Combine(folder, madeDark ? "dark" : "light");
                string file = CodeTests.ProjectFiles(sub);
                var view = new DesignerView(new HostWindow { Takes = false }, new DesignerSettings(Path.Combine(sub, "settings.txt")) { LightDesigner = !madeDark });
                var figure = new Figure { Content = view };
                Layout(figure);
                Check(view.Open(file), "the view open");
                DesignSession s = view.Session;
                s.Selected = s.Doc.Find("ok");
                view.Inspector.ShowsEvents = true;
                Layout(figure);
                string from = madeDark ? "made dark, given light" : "made light, given dark";
                Check(Fluent.Dark == madeDark, from + ": made in its colors");
                view.WindowDark = !madeDark;
                Layout(figure);
                Check(Fluent.Dark == !madeDark, from + ": in the new colors");
                var fresh = new PropertyGrid { ByName = view.Inspector.ByName, OnlySet = view.Inspector.OnlySet, ShowsEvents = view.Inspector.ShowsEvents };
                Button[] now = view.Inspector.ToolButtons, made = fresh.ToolButtons;
                var wrong = new List<string>();
                for (int i = 0; i < now.Length; i++)
                {
                    if (!now[i].Style.FillColor.Equals(made[i].Style.FillColor) || !now[i].Style.BorderColor.Equals(made[i].Style.BorderColor)
                        || !now[i].Style.HoverFillColor.Equals(made[i].Style.HoverFillColor) || !now[i].Style.TextColor.Equals(made[i].Style.TextColor))
                        wrong.Add(now[i].ToolTip + " (style)");
                    if (Svg(now[i].Icon) != Svg(made[i].Icon)) wrong.Add(now[i].ToolTip + " (icon)");
                }
                Check(wrong.Count == 0, from + ": the buttons of the inspector as in a designer made so" + (wrong.Count > 0 ? ": " + string.Join(", ", wrong) : ""));
                Crumb last = view.Breadcrumbs.Crumbs.LastOrDefault();
                Check(last != null && Svg(last.Icon) == Svg(Fluent.ControlIcon("Button")), from + ": the icon of the breadcrumbs");
                view.Inspector.ShowsEvents = false;
            }
        }

        // the window gives other colors while the name, then a property, is typed: they wait; the text, the caret and the
        // keyboard stay, nothing is written; once the field is left the colors come
        private void WindowThemeWhileTyping(string folder)
        {
            string file = CodeTests.ProjectFiles(folder);
            Figure figure;
            DesignerView view = Hosted(new HostWindow { Takes = false }, folder, out figure);
            Check(view.Open(file), "the view open");
            DesignSession s = view.Session;
            s.Selected = s.Doc.Find("ok");
            Layout(figure);
            string saved = TextFile.Read(file);
            int undos = s.UndoNames.Count;
            foreach (string what in new[] { "name", "Content" })
            {
                TextBox box = what == "name" ? view.NameBox : view.Inspector.EditorOf("Content");
                if (box == null) { Check(false, "the text box of " + what); continue; }
                string before = box.Text;
                box.Focus();
                box.Text = before + "Meio";
                box.CaretIndex = 2;
                bool mine = Fluent.Dark;
                view.WindowDark = !mine;
                Layout(figure);
                TextBox still = what == "name" ? view.NameBox : view.Inspector.EditorOf("Content");
                Check(Fluent.Dark == mine && view.LookWaits, what + " typed: the colors wait");
                Check(still == box && box.Text == before + "Meio" && box.CaretIndex == 2 && box.IsFocused,
                    what + " typed: the text, the caret and the keyboard stay (\"" + box.Text + "\", caret " + box.CaretIndex + ", focused " + box.IsFocused + ", same box " + (still == box) + ")");
                Check(TextFile.Read(file) == saved && !s.IsDirty && s.UndoNames.Count == undos && s.Doc.Find("ok") != null, what + " typed: nothing written");
                box.Text = before;   // left as it was: nothing to write
                figure.Input.KeyboardFocus = null;
                Layout(figure);
                Check(Fluent.Dark == !mine && !view.LookWaits, what + " left: the colors come");
                Check(TextFile.Read(file) == saved && !s.IsDirty, what + " left as it was: still nothing written");
            }
        }

        // a designer view in a figure of its own, as another program shows it, laid out at the size of a window
        private static DesignerView Hosted(IDesignerWindow window, string folder, out Figure figure)
        {
            var view = new DesignerView(window, new DesignerSettings(Path.Combine(folder, "settings.txt")));
            figure = new Figure { Content = view };
            Layout(figure);
            return view;
        }

        private static void Layout(Figure figure)
        {
            try { using (figure.GetImage(1200, 800, 1)) { } }
            catch (Exception) { }   // no native Skia: the elements are still there, not drawn
        }

        private static bool Press(DesignerView view, Key key, KeyModifiers modifiers) { return view.HandleShortcut(key, modifiers); }

        private static bool Press(DesignerView view, char letter, KeyModifiers modifiers) { return view.HandleShortcut(Key.Character(letter), modifiers); }

        // 1. a designer file Windows wrote in its ANSI code page, with accents: read as they are, saved in UTF-8 with BOM
        private void AnsiFile(string folder)
        {
            string file = CodeTests.ProjectFiles(folder), behind = Path.Combine(folder, "UndoView.cs");
            Encoding ansi = TextFile.Ansi;
            File.WriteAllBytes(file, ansi.GetBytes(File.ReadAllText(file).Replace("\"OK\"", "\"Configuração\"")));
            File.WriteAllBytes(behind, ansi.GetBytes(File.ReadAllText(behind) + "\n// Observação: não mexer\n"));

            var s = new DesignSession();
            s.Open(file);
            string content = s.Doc.Find("ok").Get("Content");
            Check(content == "\"Configuração\"", "a designer file in the ANSI code page: its accents read as they are (" + content + ")");
            Check(!s.ChangedOnDisk(), "and not seen as changed by another program");
            s.SetValue(s.Doc.Find("cancel"), "Content", "Cancelar");
            s.Save();
            byte[] saved = File.ReadAllBytes(file);
            string text = new UTF8Encoding(false, false).GetString(saved, 3, saved.Length - 3);
            Check(saved.Length > 3 && saved[0] == 0xEF && saved[1] == 0xBB && saved[2] == 0xBF && text.Contains("\"Configuração\"") && !text.Contains("\uFFFD"),
                "saved in UTF-8 with BOM, the accents kept");
            File.WriteAllBytes(file, ansi.GetBytes(TextFile.Read(file).Replace("\"Cancelar\"", "\"Não\"")));
            Check(s.ChangedOnDisk(), "the file written again in ANSI by another program: seen as changed");
            s.Reload();
            Check(s.Doc.Find("cancel").Get("Content") == "\"Não\"" && !s.ChangedOnDisk(), "and read again with its accents: " + s.Doc.Find("cancel").Get("Content"));

            // a view in another: its own designer file, in ANSI, drawn with its accents
            string part = Path.Combine(folder, "PartView.Designer.cs");
            File.WriteAllBytes(part, ansi.GetBytes("using AtlasPlot;\nusing AtlasPlot.Controls;\n\nnamespace Demo\n{\n    partial class PartView\n    {\n        private Button inner;\n\n        private void InitializeComponent()\n        {\n            this.inner = new Button();\n\n            // inner\n            this.inner.Content = \"Ação\";\n\n            // PartView\n            this.Content = this.inner;\n        }\n    }\n}\n"));
            File.WriteAllText(Path.Combine(folder, "PartView.cs"), "using AtlasPlot.Controls;\nnamespace Demo { public partial class PartView : UserControl { public PartView() { InitializeComponent(); } } }");
            ProjectInfo project = ProjectInfo.Load(Path.Combine(folder, "Demo.csproj"));
            project.AddCompile(Path.Combine(folder, "PartView.cs"));
            project.AddCompile(part, "PartView.cs");
            project = ProjectInfo.Load(Path.Combine(folder, "Demo.csproj"));
            DesignDocument outer = DesignerFile.Read(TextFile.Read(file));
            var node = new DesignNode { Field = "part1", TypeName = "PartView" };
            outer.Root.Children.Add(node);
            node.Parent = outer.Root;
            new LiveTree(outer, project).Build();
            var inner = node.Live is UserControl ? ((UserControl)node.Live).Content as Button : null;
            Check(inner != null && Equals(inner.Content, "Ação"), "a view in another, read from its ANSI designer file with its accents: " + (inner != null ? inner.Content : node.Live));

            // the tab of the code-behind
            var window = new HostWindow { Takes = false };
            Figure figure;
            DesignerView view = Hosted(window, folder, out figure);
            Check(view.Open(file), "the view open in a designer hosted by another program");
            view.ShowCode(2);
            string shown = view.CodeShown ?? "";
            Check(shown.Contains("// Observação: não mexer"), "the tab of the code-behind shows its accents");
            view.ShowCode(0);
        }

        // 2. Ctrl+S while a text is typed: on the page over a control, then in a field of the designer; both saved
        private void SaveWhileTyping(string folder)
        {
            string file = CodeTests.ProjectFiles(folder);
            var window = new HostWindow { Takes = false };
            Figure figure;
            DesignerView view = Hosted(window, folder, out figure);
            Check(view.Open(file), "the view open");
            DesignSession s = view.Session;
            Layout(figure);
            DesignNode ok = s.Doc.Find("ok");
            if (view.Canvas.BeginTextEdit(ok))
            {
                view.Canvas.TextEditor.Text = "Typed";
                Press(view, 's', KeyModifiers.Control);
                Check(TextFile.Read(file).Contains("this.ok.Content = \"Typed\";") && !s.IsDirty, "Ctrl+S while a text is typed on the page: the text is in the file");
            }
            else if (WithNativeSkia) Check(false, "the text of the button typed on the page (F2)");
            view.Canvas.FinishTextEdit(false);   // the field below is tried alone
            s.Selected = s.Doc.Find("cancel");
            Press(view, new Key("F2"), KeyModifiers.Shift);
            Layout(figure);
            if (!(figure.Input.KeyboardFocus is TextBox)) { Press(view, new Key("F2"), KeyModifiers.Shift); Layout(figure); }
            var name = figure.Input.KeyboardFocus as TextBox;
            Check(name != null && name.Text == "cancel", "Shift+F2: the name of the control has the keyboard ("
                + (figure.Input.KeyboardFocus != null ? figure.Input.KeyboardFocus.GetType().Name : "nothing") + (name != null ? " \"" + name.Text + "\"" : "") + "; selected " + (s.Selected != null ? s.Selected.Field : "none") + ")");
            if (name == null) return;
            name.Text = "cancelButton";
            Press(view, 's', KeyModifiers.Control);
            Check(TextFile.Read(file).Contains("private Button cancelButton;") && !s.IsDirty, "Ctrl+S while the name is typed: the new name is in the file");

            // another view shown while a text is typed on the page: the text stays in the first view
            string second = s.CreateView(Path.Combine(folder, "Second.cs"));
            Layout(figure);
            if (view.Canvas.BeginTextEdit(s.Doc.Find("ok")))
            {
                view.Canvas.TextEditor.Text = "Kept";
                Check(view.Open(second) && s.FilePath == Path.GetFullPath(second), "another view opened while a text is typed");
                view.ShowView(0);
                Check(s.Doc.Find("ok").Get("Content") == "\"Kept\"" && s.IsDirty, "the text typed stayed in the first view: " + s.Doc.Find("ok").Get("Content"));
                view.CloseView(1);
            }
            else if (WithNativeSkia) Check(false, "the text of the button typed on the page again");
            // CommitEdits by the window: the name typed is written
            Press(view, new Key("F2"), KeyModifiers.Shift);
            Layout(figure);
            name = figure.Input.KeyboardFocus as TextBox;
            if (name != null && s.Selected != null)
            {
                string field = s.Selected.Field;
                name.Text = field + "2";
                view.CommitEdits();
                Check(s.Doc.Find(field + "2") != null && figure.Input.KeyboardFocus == null, "CommitEdits: the name typed written, the field left");
            }
            else Check(false, "Shift+F2 again: the name has the keyboard");
        }

        // 3. one view alone: no tabs (the play and the breadcrumbs stay), the keys of the tabs left to the window, no Go to
        // nor Close in the palette, a second view refused
        private void SingleView(string folder)
        {
            string file = CodeTests.ProjectFiles(folder);
            var window = new HostWindow { Takes = false };
            Figure figure;
            DesignerView view = Hosted(window, folder, out figure);
            Check(!view.SingleDocument, "SingleDocument: false by default");
            view.SingleDocument = true;
            Check(view.Open(file), "the view open");
            DesignSession s = view.Session;
            s.Selected = s.Doc.Find("ok");
            Layout(figure);
            Check(!view.DocumentTabs.IsVisible && view.StripPlay.IsVisible && view.Breadcrumbs.IsVisible && view.Breadcrumbs.Crumbs.Count > 1,
                "no tabs over the page; the play that tries the view and the breadcrumbs are there");
            var keys = new[]
            {
                new { Name = "Ctrl+W", Key = Key.Character('W'), Mods = KeyModifiers.Control },
                new { Name = "Ctrl+F4", Key = new Key("F4"), Mods = KeyModifiers.Control },
                new { Name = "Ctrl+Tab", Key = new Key("Tab"), Mods = KeyModifiers.Control },
                new { Name = "Ctrl+Shift+Tab", Key = new Key("Tab"), Mods = KeyModifiers.Control | KeyModifiers.Shift },
                new { Name = "Ctrl+PageUp", Key = new Key("PageUp"), Mods = KeyModifiers.Control },
                new { Name = "Ctrl+PageDown", Key = new Key("PageDown"), Mods = KeyModifiers.Control },
            };
            foreach (var k in keys)
                Check(!view.HandleShortcut(k.Key, k.Mods) && s.FilePath == Path.GetFullPath(file), k.Name + ": not the designer's, the view still open");
            List<PaletteCommand> commands = view.Commands();
            Check(!commands.Any(c => c.Category == "View" && (c.Name.StartsWith("Go to ", StringComparison.Ordinal) || c.Name == "Close")) && commands.Any(c => c.Name == "Find a control"),
                "the palette offers neither Go to nor Close");
            string second = s.CreateView(Path.Combine(folder, "Second.cs"));
            s.SetValue(s.Doc.Find("ok"), "Width", 90f);
            Check(!view.Open(second) && s.FilePath == Path.GetFullPath(file) && s.IsDirty && s.CanUndo && view.DocumentTabs.Items.Count == 1,
                "a second view refused, the one open as it was");
            Check(view.Open(file), "the view open opened again");
            bool threw = false;
            view.SingleDocument = false;
            Check(view.DocumentTabs.IsVisible && view.Open(second) && view.DocumentTabs.Items.Count == 2, "SingleDocument false: the tabs back, a second view opened");
            try { view.SingleDocument = true; } catch (InvalidOperationException) { threw = true; }
            Check(threw && !view.SingleDocument, "not one view alone while two are open");
            Check(view.HandleShortcut(new Key("Tab"), KeyModifiers.Control) && s.FilePath == Path.GetFullPath(file), "with tabs, Ctrl+Tab is the designer's");
        }

        // 4. Undo, Redo and Save through the window: the ribbon, the palette, the keys and the lists of Undo and Redo
        private void CommandsOfTheWindow(string folder)
        {
            string file = CodeTests.ProjectFiles(folder);
            var window = new HostWindow();
            Figure figure;
            DesignerView view = Hosted(window, folder, out figure);
            Check(view.Open(file), "the view open");
            DesignSession s = view.Session;
            string saved = TextFile.Read(file);
            s.SetValue(s.Doc.Find("ok"), "Width", 90f);
            s.SetValue(s.Doc.Find("ok"), "Width", 100f);
            s.SetValue(s.Doc.Find("cancel"), "Width", 110f);
            Func<string> state = () => DesignerFile.Write(s.Doc);
            string edited = state();
            RibbonButton undo = view.Ribbon.Tabs.SelectMany(t => t.Groups).SelectMany(g => g.Items).OfType<RibbonButton>().First(b => b.Text == "Undo");
            RibbonButton redo = view.Ribbon.Tabs.SelectMany(t => t.Groups).SelectMany(g => g.Items).OfType<RibbonButton>().First(b => b.Text == "Redo");

            Press(view, 'z', KeyModifiers.Control);
            Press(view, 'y', KeyModifiers.Control);
            Press(view, 's', KeyModifiers.Control);
            Check(window.Commands.SequenceEqual(new[] { "Undo 1", "Redo 1", "Save 1" }), "Ctrl+Z, Ctrl+Y, Ctrl+S: asked of the window (" + string.Join(", ", window.Commands) + ")");
            window.Commands.Clear();
            undo.PerformClick();
            Check(undo.Items.Count >= 3, "the list of Undo has the three changes");
            if (undo.Items.Count >= 3) undo.Items[2].Invoke();
            view.Commands().First(c => c.Name == "Undo").Run();
            view.Commands().First(c => c.Name.StartsWith("Undo: ", StringComparison.Ordinal)).Run();
            view.Commands().First(c => c.Name == "Save").Run();
            Check(window.Commands.SequenceEqual(new[] { "Undo 1", "Undo 3", "Undo 1", "Undo 1", "Save 1" }), "the ribbon, its list (3 steps) and the palette: asked of the window (" + string.Join(", ", window.Commands) + ")");
            Check(state() == edited && s.CanUndo && !s.CanRedo && s.IsDirty && TextFile.Read(file) == saved, "the window took them: the view did nothing");

            // the window does them with the session, which acts at once
            s.UndoTimes(2);
            Check(s.CanRedo && redo.Items.Count == 2, "Session.UndoTimes acts without the window; the list of Redo has 2 steps");
            window.Commands.Clear();
            if (redo.Items.Count == 2) redo.Items[1].Invoke();
            redo.PerformClick();
            Check(window.Commands.SequenceEqual(new[] { "Redo 2", "Redo 1" }) && s.CanRedo, "the list of Redo and its button: asked of the window (" + string.Join(", ", window.Commands) + ")");
            s.RedoTimes(2);
            s.Save();
            Check(state() == edited && !s.IsDirty && TextFile.Read(file) != saved && window.Commands.Count == 2, "Session.Redo and Session.Save act without the window");

            // a window that lets the view do them, as the designer's own window does
            window.Takes = false;
            window.Commands.Clear();
            Press(view, 'z', KeyModifiers.Control);
            Check(s.CanRedo && s.IsDirty, "the window does not take Undo: the view undoes");
            Press(view, 'y', KeyModifiers.Control);
            Check(state() == edited && !s.IsDirty, "nor Redo: the view does it again");
            s.SetValue(s.Doc.Find("ok"), "Width", 120f);
            Press(view, 's', KeyModifiers.Control);
            Check(!s.IsDirty && TextFile.Read(file).Contains("120f") && window.Commands.SequenceEqual(new[] { "Undo 1", "Redo 1", "Save 1" }), "nor Save: the view saves");
        }

        // 5. a file changed by another program, the window told once for each change and the view not read again
        private void ChangedFile(string folder)
        {
            string file = CodeTests.ProjectFiles(folder);
            var window = new HostWindow { Takes = false };
            Figure figure;
            DesignerView view = Hosted(window, folder, out figure);
            Check(view.ReloadsChangedFile, "ReloadsChangedFile: true by default");
            view.ReloadsChangedFile = false;
            int told = 0;
            view.FileChanged += (o, e) => told++;
            Check(view.Open(file), "the view open");
            DesignSession s = view.Session;
            view.Poll();
            Check(told == 0, "not told while nothing changed");
            File.WriteAllText(file, TextFile.Read(file).Replace("\"OK\"", "\"Outside\""));
            view.Poll();
            view.Poll();
            Check(told == 1 && s.Doc.Find("ok").Get("Content") == "\"OK\"", "told once, the view not read again");
            File.WriteAllText(file, TextFile.Read(file).Replace("\"Outside\"", "\"Again\""));
            view.Poll();
            Check(told == 2, "a second change: told again");
            s.Reload();
            view.Poll();
            Check(told == 2 && s.Doc.Find("ok").Get("Content") == "\"Again\"", "read again by the window: nothing more");
            view.ReloadsChangedFile = true;
            File.WriteAllText(file, TextFile.Read(file).Replace("\"Again\"", "\"Third\""));
            view.Poll();
            Check(told == 2 && s.Doc.Find("ok").Get("Content") == "\"Third\"", "ReloadsChangedFile true: read again by the view, as before");
        }

        // 6. a text not saved put back: the undo and redo empty, changed when it differs from the file
        private void Restore(string folder)
        {
            string file = CodeTests.ProjectFiles(folder);
            var s = new DesignSession();
            s.Open(file);
            string original = TextFile.Read(file);
            s.SetValue(s.Doc.Find("ok"), "Width", 90f);
            s.Undo();
            Check(s.CanUndo == false && s.CanRedo, "a change undone: something to redo");
            s.SetValue(s.Doc.Find("cancel"), "Width", 80f);
            string kept = original.Replace("\"OK\"", "\"Kept\"");
            s.Restore(kept);
            Check(s.Doc.Find("ok").Get("Content") == "\"Kept\"" && s.Doc.Find("cancel").Get("Width") == null, "Restore: the text put in place of the view");
            Check(!s.CanUndo && !s.CanRedo && s.IsDirty, "the undo and the redo emptied, the view changed");
            Check(TextFile.Read(file) == original, "the file not written");
            s.Restore(original);
            Check(!s.IsDirty && s.Doc.Find("ok").Get("Content") == "\"OK\"", "the text of the file put back: not changed");
            s.Restore(kept);
            string before = DesignerFile.Write(s.Doc);
            bool threw = false;
            try { s.Restore("this is not the code of a view"); }
            catch (Exception) { threw = true; }
            Check(threw && DesignerFile.Write(s.Doc) == before && s.IsDirty, "a text that cannot be read: the exception goes on, nothing changed");
        }

        // 7. the designer sees the internals of AtlasPlot (its FigureHost)
        private void Internals()
        {
            var host = new FigureHost(new Figure());   // an internal constructor
            Check(host.Width > 0 && host.Input != null, "the internals of FigureHost reached from the designer");
        }
    }
}
