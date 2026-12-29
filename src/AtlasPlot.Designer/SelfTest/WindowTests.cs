using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using AtlasPlot.Controls;
using AtlasPlot.Designer.Code;
using AtlasPlot.Designer.Ui;
using AtlasPlot.Interactivity.UserActions;
using AtlasPlot.WinForms;
using Button = AtlasPlot.Controls.Button;
using TreeView = AtlasPlot.Controls.TreeView;
using MenuItem = AtlasPlot.Controls.MenuItem;
using TabControl = AtlasPlot.Controls.TabControl;
using Pixel = ScottPlot.Pixel;
using PixelRect = ScottPlot.PixelRect;

namespace AtlasPlot.Designer.SelfTest
{
    /// <summary>
    /// <c>AtlasPlot.Designer.exe --selftest report.txt [screenshot.png]</c>: the tests of the code, then the window on the
    /// view they made: clicks on the page select, the inspector follows, a double click adds a handler, a drop adds a
    /// control; a picture of the window is saved.
    /// </summary>
    internal static partial class WindowTests
    {
        private static readonly List<string> Lines = new List<string>();
        private static int failed;

        private static string progress;   // each check written at once too, to see where a test that hangs stopped

        private static void Note(string what)
        {
            if (progress != null) try { File.AppendAllText(progress, "note  " + what + Environment.NewLine); } catch (IOException) { }
        }

        private static void Check(bool ok, string what)
        {
            Lines.Add((ok ? "ok    " : "FAIL  ") + what);
            if (!ok) failed++;
            if (progress != null) try { File.AppendAllText(progress, Lines[Lines.Count - 1] + Environment.NewLine); } catch (IOException) { }
        }

        // a window that only notes what the view asks of it: another program hosting the designer
        private sealed class NotingWindow : IDesignerWindow
        {
            public readonly List<string> Opened = new List<string>();
            public int AskedToSave;
            public string OpenPath, NewPath;
            public bool OpenView(string path) { Opened.Add(path); return true; }
            public string AskOpenFile() { return OpenPath; }
            public string AskNewFile() { return NewPath; }
            public string AskFolder(string title, string current) { return null; }
            public string[] AskImages() { return null; }
            public string AskProject() { return null; }
            public AtlasPlot.Icons.IconSource ShellIcon(string path, bool folder) { return null; }
            public string AskFile(string title, string filter) { return null; }
            public string ClipboardText { get; set; }
            public bool SetClipboardText(string text) { ClipboardText = text; return true; }
            public string AskZip(string title) { return null; }
            public bool? AskSaveChanges(string file) { AskedToSave++; return null; }
            public void SetTitle(string title) { }
            public void Exit() { }
            public bool RunDocumentCommand(DocumentCommand command, int count) { return false; }
        }

        private static void OpenThroughTheWindow(string folder)
        {
            string file = CodeTests.ProjectFiles(folder);
            var window = new NotingWindow();
            var view = new DesignerView(window, new DesignerSettings(Path.Combine(folder, "settings.txt")));
            Check(view.Open(file), "a view open in a designer of another window");
            DesignSession s = view.Session;
            s.SetValue(s.Doc.Find("ok"), "Width", 120f);
            window.NewPath = Path.Combine(folder, "Second.cs");
            view.NewFile();
            string second = Path.Combine(folder, "Second.Designer.cs");
            Check(File.Exists(second) && window.Opened.Count == 1 && window.Opened[0] == second, "New view: the files made, the window asked to open it");
            Check(window.AskedToSave == 0 && s.FilePath == Path.GetFullPath(file) && s.IsDirty && s.CanUndo, "the view shown kept, not asked to save");
            view.NewFile();
            Check(window.Opened.Count == 2 && window.Opened[1] == second, "a view that is there: only opened");
            window.OpenPath = second;
            view.OpenFile();
            Check(window.Opened.Count == 3 && window.Opened[2] == second && s.FilePath == Path.GetFullPath(file), "Open: through the window");
            view.ShowLeft(1);
            var root = (ProjectNode)view.ProjectTreeView.Items[0].Tag;
            Check(view.NewViewIn(root, "Third") && window.Opened.Count == 4 && window.Opened[3] == Path.Combine(folder, "Third.Designer.cs") && s.FilePath == Path.GetFullPath(file) && window.AskedToSave == 0,
                "a view made in the tree: through the window, the one shown kept");
            Check(File.ReadAllText(Path.Combine(folder, "Demo.csproj")).Contains(@"Third.Designer.cs"), "and in the project");
        }

        private static IEnumerable<ViewItem> Flatten(ViewItem item)
        {
            yield return item;
            foreach (ViewItem c in item.Items) foreach (ViewItem d in Flatten(c)) yield return d;
        }

        private static Pixel Center(PixelRect r) { return new Pixel((r.Left + r.Right) / 2, (r.Top + r.Bottom) / 2); }

        private static void Click(Figure figure, Pixel at, bool right)
        {
            figure.Input.Process(new MouseMove(at));
            if (right) { figure.Input.Process(new RightMouseDown(at)); figure.Input.Process(new RightMouseUp(at)); }
            else { figure.Input.Process(new LeftMouseDown(at)); figure.Input.Process(new LeftMouseUp(at)); }
        }

        // the arrow of tasks clicked, then the item of its menu named so; false if either is missing
        private static bool Invoke(DesignerView view, Figure figure, PixelRect arrow, string header)
        {
            if (arrow.Width <= 0) return false;
            Click(figure, new Pixel((arrow.Left + arrow.Right) / 2, (arrow.Top + arrow.Bottom) / 2), false);
            MenuItem item = view.OpenMenu != null ? view.OpenMenu.Items.FirstOrDefault(i => i.Header == header) : null;
            if (item == null) return false;
            item.Invoke();
            if (view.OpenMenu != null && view.OpenMenu.IsOpen) view.OpenMenu.Close();
            return true;
        }

        // a form of Windows Forms imported: a view made and opened, its handlers in the new code-behind, drawn
        private static void ImportedForm(DesignerView view, Action layout, string folder)
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
            Directory.CreateDirectory(folder);
            string source = Path.Combine(folder, "Form1.Designer.cs");
            File.WriteAllText(source, CodeTests.WinFormsSample());
            Check(view.ImportWinForms(source, Path.Combine(folder, "LegacyView.cs")), "a form of Windows Forms imported");
            DesignSession s = view.Session;
            layout();
            string behind = File.ReadAllText(Path.Combine(folder, "LegacyView.cs"));
            Check(s.Doc.ClassName == "LegacyView" && !s.IsDirty && behind.Contains("void runButton_Click(") && behind.Contains("void methodBox_SelectedIndexChanged(") && File.ReadAllText(s.FilePath).Contains("this.runButton.Click += this.runButton_Click;"),
                "opened, its handlers written in the new code-behind, saved");
            Check(s.Last.Error == null && s.Doc.Nodes.All(n => n.Problems.Count == 0), "drawn with nothing wrong: " + s.Last.Error + " " + string.Join("; ", s.Doc.Nodes.SelectMany(n => n.Problems)));
            Check(view.LastImportReport.Any(x => x.Contains("WebBrowser")), "the report lists what has no equivalent");
        }

        public static int Run(string report, string screenshot)
        {
            progress = report + ".progress";
            try { File.Delete(progress); } catch (IOException) { }
            string root = Path.Combine(Path.GetTempPath(), "AtlasPlot.Designer.SelfTest");
            try
            {
                var code = new CodeTests { Echo = line => { if (progress != null) try { File.AppendAllText(progress, line + Environment.NewLine); } catch (IOException) { } } };
                code.Run(root);
                Lines.AddRange(code.Lines);
                failed += code.Failed;
                Window(Path.Combine(root, "project", "Views", "MainView.Designer.cs"), screenshot);
                OpenThroughTheWindow(Path.Combine(root, "open-view"));
                AllButtons(Path.Combine(root, "buttons"), false);
                AllButtons(Path.Combine(root, "buttons-single"), true);
                var embedding = new EmbeddingTests { Echo = code.Echo };
                embedding.Run(Path.Combine(root, "embedding"));
                Lines.AddRange(embedding.Lines);
                failed += embedding.Failed;
            }
            catch (Exception e)
            {
                Lines.Add("FAIL  " + e);
                failed++;
            }
            Lines.Add(failed == 0 ? "designer: all passed" : "designer: " + failed + " failed");
            File.WriteAllLines(report, Lines);
            return failed == 0 ? 0 : 1;
        }

        private static void Window(string file, string screenshot)
        {
            // the view of the code tests, with a text block more
            File.WriteAllText(file, File.ReadAllText(file).Replace("\r\n// changed\r\n", ""));
            var form = new DesignerForm { Width = 1400, Height = 860 };
            form.Show();
            Application.DoEvents();
            DesignerView view = form.View;
            Check(view.Open(file), "the window opens the view");
            Figure figure = form.FigureControl.Figure;
            // AtlasPlot's title bar, in the colors of the designer, dark or light
            bool wasDark = Fluent.Dark;
            Check(form.Controls.Contains(form.TitleBarHost) && !form.TitleBarHost.UseNativeTitleBar && form.TitleBarHost.TitleBar.Style.FillColor.Equals(Fluent.Window), "the window has AtlasPlot's title bar, of the designer's colors");
            form.View.SetDarkDesigner(!wasDark);
            Check(form.TitleBarHost.TitleBar.Style.FillColor.Equals(Fluent.Window) && Fluent.Dark != wasDark, "and it follows the designer turned " + (wasDark ? "light" : "dark"));
            form.View.SetDarkDesigner(wasDark);
            Action layout = () =>
            {
                using (Bitmap b = figure.ToBitmap(form.FigureControl.Width, form.FigureControl.Height)) { }
            };
            layout();
            DesignSession s = view.Session;
            Check(view.Outline.Items.Count == 1 && view.Outline.Items[0].Tag == s.Doc.View && view.Outline.Items[0].Items[0].Tag == s.Doc.Root, "the outline shows the view, then its tree");
            Check(view.Toolbox.Items.Any(g => g.Text == "Layout") && view.Toolbox.Items.SelectMany(g => g.Items).Any(i => i.Text == "Button"), "the toolbox has the panels and the controls");

            DesignNode button = s.Doc.Find("openButton");
            PixelRect r = view.Canvas.RectOf(button);
            Check(r.Width > 0, "the button is on the page");
            var center = new Pixel((r.Left + r.Right) / 2, (r.Top + r.Bottom) / 2);
            figure.Input.Process(new MouseMove(center));
            figure.Input.Process(new LeftMouseDown(center));
            figure.Input.Process(new LeftMouseUp(center));
            Check(s.Selected == button, "a click on the page selects the control under it");
            Check(view.Inspector.Properties.Any(p => p.Name == "Content" && p.ValueText == "button1"), "the inspector shows it: " + string.Join(", ", view.Inspector.Properties.Select(p => p.Name + "=" + p.ValueText)));
            Check(s.Last.Properties.Any(p => p.Name == "Icon" && p.ValueText == "(icon)"), "its icon, an embedded resource of the project not built, is shown");
            Check(s.Host.IsIsolated, "the preview runs in an AppDomain of its own");

            // the handle at the bottom right of the button, dragged 30 pixels to the right: its width
            Pixel corner = DesignCanvas.HandlePoint(r, 4);
            Check(view.Canvas.HandleAt(corner) == 4, "a handle of the control selected");
            string step = "move to the handle";
            try
            {
                figure.Input.Process(new MouseMove(corner));
                step = "press on it";
                figure.Input.Process(new LeftMouseDown(corner));
                step = "drag";
                figure.Input.Process(new MouseMove(new Pixel(corner.X + 30, corner.Y)));
                step = "release";
                figure.Input.Process(new LeftMouseUp(new Pixel(corner.X + 30, corner.Y)));
            }
            catch (Exception x) { Check(false, "the resize failed at " + step + ": " + x); }
            float expected = (float)Math.Round((r.Width + 30) / view.Canvas.Scale);
            float width;
            string widthCode = button.Get("Width");
            Check(widthCode != null && float.TryParse(widthCode.TrimEnd('f'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out width) && Math.Abs(width - expected) <= 2 + 2 / view.Canvas.Scale,
                "a handle dragged sets the width: " + widthCode + " (about " + expected + "f)");
            Check(s.Selected == button && button.Get("Height") == null, "only the width; still selected");
            s.Undo();
            layout();
            button = s.Doc.Find("openButton");   // undone: the document is read again
            Check(button.Get("Width") == null, "undone in one step");
            // the page itself, from its corner
            s.Selected = s.Doc.View;
            layout();
            int designWidth = s.Doc.DesignWidth, designHeight = s.Doc.DesignHeight;
            Pixel pageCorner = DesignCanvas.HandlePoint(view.Canvas.Page, 4);
            figure.Input.Process(new MouseMove(pageCorner));
            figure.Input.Process(new LeftMouseDown(pageCorner));
            figure.Input.Process(new MouseMove(new Pixel(pageCorner.X + 40, pageCorner.Y + 20)));
            figure.Input.Process(new LeftMouseUp(new Pixel(pageCorner.X + 40, pageCorner.Y + 20)));
            Check(s.Doc.DesignWidth > designWidth && s.Doc.DesignHeight > designHeight, "the corner of the page makes the design size larger: " + s.Doc.DesignWidth + " x " + s.Doc.DesignHeight);
            s.Undo();
            button = s.Doc.Find("openButton");
            // the editor of rows and columns: one added, made 120 pixels, moved up
            List<string> sizes = null;
            ListEditor sizesEditor = ListEditor.Show(figure, "Rows", null, ListEditorKind.GridLengths, new[] { "Auto", "*" }, l => sizes = l);
            sizesEditor.Press("Add");
            sizesEditor.Type("Pixels", 120);
            sizesEditor.SelectAt(0);
            sizesEditor.Press("Down");
            sizesEditor.Dialog.Close("OK");
            Check(sizes != null && string.Join(",", sizes) == "120,Auto,*", "the editor of rows: " + (sizes != null ? string.Join(",", sizes) : "not closed"));
            List<string> texts = null;
            ListEditor textsEditor = ListEditor.Show(figure, "Items", null, ListEditorKind.Texts, new[] { "a" }, l => texts = l);
            textsEditor.Press("Add");
            textsEditor.Type("b");
            textsEditor.Dialog.Close("Cancel");
            Check(texts == null && textsEditor.Items.SequenceEqual(new[] { "a", "b" }), "the editor of items: a text typed; Cancel changes nothing");
            List<ColumnSpec> edited = null;
            ListEditor columnsEditor = ListEditor.ShowColumns(figure, null, new[] { new ColumnSpec { Header = "Name", Width = 150 } }, l => edited = l);
            columnsEditor.Press("Add");
            columnsEditor.Type("Size");
            columnsEditor.SetColumn(80, 40, true, true, false, false);
            columnsEditor.Press("Up");
            columnsEditor.Dialog.Close("OK");
            Check(edited != null && edited.Count == 2 && edited[0].Header == "Size" && edited[0].Width == 80 && edited[0].MinWidth == 40 && edited[0].AlignRight && edited[0].IsReadOnly && !edited[0].CanUserResize && !edited[0].IsVisible
                && edited[1].Header == "Name" && edited[1].Width == 150, "the editor of columns: one added, set, moved up");
            List<string[]> rowsEdited = null;
            ListEditor rowsEditor = ListEditor.ShowRows(figure, null, new[] { "Name", "Value", "Unit" }, new[] { new[] { "Speed", "4" } }, l => rowsEdited = l);
            rowsEditor.TypeCell(1, "m/s");
            rowsEditor.Press("Add");
            rowsEditor.Type("Height");
            rowsEditor.TypeCell(0, "12");
            rowsEditor.Dialog.Close("OK");
            Check(rowsEdited != null && rowsEdited.Count == 2 && rowsEdited[0].SequenceEqual(new[] { "Speed", "4", "m/s" }) && rowsEdited[1].SequenceEqual(new[] { "Height", "12", "" }),
                "the editor of rows: a value typed, a row added: " + (rowsEdited == null ? "not closed" : string.Join(" | ", rowsEdited.Select(row => string.Join(",", row)))));

            // copied through the clipboard of Windows, pasted after it in its stack, then undone
            s.Selected = button;
            view.CopySelected();
            view.PasteHere();
            DesignNode copyOf = s.Selected;
            Check(copyOf != null && copyOf != button && copyOf.Parent == button.Parent && copyOf.Parent.Children.IndexOf(copyOf) == copyOf.Parent.Children.IndexOf(button) + 1,
                "Ctrl+C, Ctrl+V: a copy after the button: " + (copyOf != null ? copyOf.Field : "none") + " " + s.Status);
            s.Undo();
            button = s.Doc.Find("openButton");
            s.Selected = button;
            layout();
            r = view.Canvas.RectOf(button);
            center = new Pixel((r.Left + r.Right) / 2, (r.Top + r.Bottom) / 2);

            // a drop from the toolbox, as the canvas works it out: into the stack, after the button
            DesignNode stack = s.Doc.Find("stackPanel1");
            DropTarget target = view.Canvas.DropAt(new Pixel(center.X, r.Bottom + 2));
            Check(target != null && target.Parent == stack, "a drop under the button goes into its stack");
            if (target != null) s.Insert(typeof(Slider), target.Parent, target.Index);
            layout();
            Check(stack.Children.Count == 2 && stack.Children[1].TypeName == "Slider", "a slider added after the button");

            // a double click on the button: its handler (there already)
            s.Selected = null;
            r = view.Canvas.RectOf(button);
            center = new Pixel((r.Left + r.Right) / 2, (r.Top + r.Bottom) / 2);
            figure.Input.Process(new LeftMouseDown(center));
            figure.Input.Process(new LeftMouseUp(center));
            figure.Input.Process(new LeftMouseDown(center));
            figure.Input.Process(new LeftMouseUp(center));
            Check(button.Events.Count == 1, "a double click goes to its Click handler, already there");

            // a drag of the slider to before the button, as the canvas works out where it goes (the drag itself is an OLE
            // drag of Windows, which waits for the real mouse)
            DesignNode slider = stack.Children[1];
            DropTarget back = view.Canvas.DropAt(new Pixel(center.X, r.Top + 2), slider);
            Check(back != null && back.Parent == stack && back.Index == 0, "the slider dragged above the button goes first in the stack");
            if (back != null) s.Move(slider, back.Parent, back.Index);
            layout();
            Check(stack.Children[0] == slider, "moved");

            // the picker of icons with the Visual Studio library (the zip of the code tests)
            string had = new DesignerSettings().IconFolder;
            view.SetIconFolder(Path.Combine(Path.GetTempPath(), "AtlasPlot.Designer.SelfTest", "icons", "VS2026 Image Library.zip"));
            view.ShowIconPicker(button, "Icon");
            IconPickerParts picker = view.IconPicker;
            Check(picker.Source.Items.Count == 2, "the picker offers the Visual Studio library");
            picker.Source.SelectedIndex = 1;
            picker.Filter.Text = "combo";
            Check(picker.List.Items.Count == 1 && picker.List.Items[0].Text == "ComboBox.svg", "the library searched in the picker");
            picker.List.Select(picker.List.Items[0]);
            picker.Dialog.Close("Use");
            Check(button.Get("Icon") != null && button.Get("Icon").Contains("Icons.ComboBox.svg"), "an icon of the library chosen: copied, embedded and set");
            view.SetIconFolder(had);

            s.Selected = button;
            view.ShowPage(false);
            view.ShowCode(1);
            Check(view.CodeShown != null && view.CodeShown.Contains("this.openButton.Click += this.button1_Click;"), "the code of the designer file, as it will be saved");
            view.ShowCode(2);
            Check(view.CodeShown != null && view.CodeShown.Contains("private void button1_Click("), "the code-behind");
            view.ShowCode(1);
            view.Save();
            Check(!s.IsDirty && File.ReadAllText(file).Contains("new Slider()"), "saved");
            // the tree of the project: a folder and a view made in it
            view.ShowLeft(1);
            TreeView tree = view.ProjectTreeView;
            Check(tree.Items.Count == 1 && ((ProjectNode)tree.Items[0].Tag).Kind == ProjectNodeKind.Project, "the tree of the project");
            var root = (ProjectNode)tree.Items[0].Tag;
            ProjectNode dialogs = root.Children.FirstOrDefault(c => c.Name == "Dialogs");
            if (dialogs == null && view.NewFolderIn(root, "Dialogs")) dialogs = ((ProjectNode)tree.Items[0].Tag).Children.FirstOrDefault(c => c.Name == "Dialogs");
            Check(dialogs != null, "a folder made from the tree");
            if (dialogs != null)
            {
                string about = Path.Combine(dialogs.FullPath, "AboutView.cs");
                if (File.Exists(about)) { File.Delete(about); File.Delete(CodeBehind.DesignerPathOf(about)); }
                Check(view.NewViewIn(dialogs, "AboutView"), "a view made in it");
                Check(s.Doc.ClassName == "AboutView" && s.Doc.Namespace == "Demo.Dialogs" && File.Exists(about), "open, in the namespace of its folder");
                var after = (ProjectNode)tree.Items[0].Tag;
                Check(after.SelfAndDescendants().Any(n => n.Name == "AboutView.cs" && n.Kind == ProjectNodeKind.View), "and in the tree, as a view");
                Check(File.ReadAllText(Path.Combine(Path.GetDirectoryName(file), "..", "Demo.csproj")).Contains(@"Dialogs\AboutView.Designer.cs"), "and in the project");
                view.Open(file);
            }
            // the shortcuts: the window only turns its keys into AtlasPlot's, the view decides
            Check(DesignerForm.ToKey(Keys.F5).Name == "F5" && DesignerForm.ToKey(Keys.Z).Equals(AtlasPlot.Interactivity.Key.Character('Z')) && DesignerForm.ToKey(Keys.Delete).Equals(AtlasPlot.Interactivity.Key.Delete)
                && DesignerForm.ModifiersOf(Keys.Control | Keys.Z) == AtlasPlot.Interactivity.KeyModifiers.Control && DesignerForm.ModifiersOf(Keys.Alt | Keys.Up) == AtlasPlot.Interactivity.KeyModifiers.Alt,
                "the keys of Windows Forms as AtlasPlot names them");
            DesignNode keyed = s.Doc.Find("openButton");
            s.Selected = keyed;
            int siblings = keyed.Parent.Children.Count;
            Check(view.HandleShortcut(AtlasPlot.Interactivity.Key.Character('D'), AtlasPlot.Interactivity.KeyModifiers.Control) && s.Doc.Find("openButton").Parent.Children.Count == siblings + 1, "Ctrl+D duplicates");
            Check(view.HandleShortcut(AtlasPlot.Interactivity.Key.Character('Z'), AtlasPlot.Interactivity.KeyModifiers.Control) && s.Doc.Find("openButton").Parent.Children.Count == siblings && !s.IsDirty, "Ctrl+Z undoes it, back to the file as saved");
            s.Selected = s.Doc.Find("openButton");
            Check(view.HandleShortcut(AtlasPlot.Interactivity.Key.Escape, AtlasPlot.Interactivity.KeyModifiers.None) && s.Selected == s.Doc.Find("openButton").Parent, "Esc selects the panel above");
            Check(!view.HandleShortcut(AtlasPlot.Interactivity.Key.Character('Q'), AtlasPlot.Interactivity.KeyModifiers.Control) && !view.HandleShortcut(AtlasPlot.Interactivity.Key.Character('Z'), AtlasPlot.Interactivity.KeyModifiers.Shift), "other keys are not taken");
            if (s.IsDirty) s.Save();

            // a canvas on the page: a drag moves the control in it, a handle sizes it and keeps its edges
            string board = CodeTests.CanvasFile(Path.Combine(Path.GetTempPath(), "AtlasPlot.Designer.SelfTest", "board"));
            Check(view.Open(board), "a view with a canvas opens");
            view.ShowCode(0);   // the page, not the code
            view.ShowLeft(0);
            layout();
            DesignNode go = s.Doc.Find("go");
            view.Canvas.Snaps = false;   // where it is let go exactly; the guides are checked below
            PixelRect gr = view.Canvas.RectOf(go);
            var grab = new Pixel((gr.Left + gr.Right) / 2, (gr.Top + gr.Bottom) / 2);
            figure.Input.Process(new MouseMove(grab));
            figure.Input.Process(new LeftMouseDown(grab));
            figure.Input.Process(new MouseMove(new Pixel(grab.X + 20, grab.Y + 5)));
            figure.Input.Process(new MouseMove(new Pixel(grab.X + 40, grab.Y + 30)));
            figure.Input.Process(new LeftMouseUp(new Pixel(grab.X + 40, grab.Y + 30)));
            double gl, gt;
            bool parsed = double.TryParse((go.GetAttached("Left") ?? "").TrimEnd('d'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out gl)
                & double.TryParse((go.GetAttached("Top") ?? "").TrimEnd('d'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out gt);
            Check(parsed && Math.Abs(gl - (20 + 40 / view.Canvas.Scale)) <= 2 && Math.Abs(gt - (10 + 30 / view.Canvas.Scale)) <= 2,
                "dragged in its canvas: placed where it was let go: " + go.GetAttached("Left") + ", " + go.GetAttached("Top"));
            Check(s.Selected == go && go.Parent == s.Doc.Root, "still in the canvas, selected");
            DesignNode note = s.Doc.Find("note");
            s.Selected = note;
            layout();
            PixelRect nr = view.Canvas.RectOf(note);
            Pixel west = DesignCanvas.HandlePoint(nr, 7);
            Check(view.Canvas.HandleAt(west) == 7, "the left handle of the note: " + view.Canvas.HandleAt(west) + " at " + west.X + "," + west.Y + " of " + nr.Left + "-" + nr.Right + " x " + nr.Top + "-" + nr.Bottom);
            figure.Input.Process(new MouseMove(west));
            figure.Input.Process(new LeftMouseDown(west));
            figure.Input.Process(new MouseMove(new Pixel(west.X - 30, west.Y)));
            figure.Input.Process(new LeftMouseUp(new Pixel(west.X - 30, west.Y)));
            Check(note.Get("Width") != null && note.GetAttached("Right") == "16d" && note.GetAttached("Left") == null, "its left handle widens it, held by the right edge as before: " + note.Get("Width") + " " + note.GetAttached("Right") + " / " + s.Status);
            // the guides: let go a few pixels off the left edge of the note, the control snaps to it
            view.Canvas.Snaps = true;
            s.Selected = s.Doc.Find("go");
            layout();
            PixelRect goRect = view.Canvas.RectOf(s.Doc.Find("go")), noteRect = view.Canvas.RectOf(s.Doc.Find("note"));
            var hold = new Pixel((goRect.Left + goRect.Right) / 2, (goRect.Top + goRect.Bottom) / 2);
            var letGo = new Pixel(hold.X + (noteRect.Left - goRect.Left) + 3, hold.Y + 40);
            figure.Input.Process(new MouseMove(hold));
            figure.Input.Process(new LeftMouseDown(hold));
            figure.Input.Process(new MouseMove(new Pixel(hold.X + 10, hold.Y + 10)));
            figure.Input.Process(new MouseMove(letGo));
            figure.Input.Process(new LeftMouseUp(letGo));
            layout();
            PixelRect snapped = view.Canvas.RectOf(s.Doc.Find("go"));
            Check(Math.Abs(snapped.Left - noteRect.Left) < 1.5f, "let go 3 pixels off the left of another: it snaps to it: " + snapped.Left + " / " + noteRect.Left);
            s.Undo();
            layout();

            // a tool of the toolbox chosen, then a click on the page: placed there
            ToolboxEntry buttonTool = s.Host.Toolbox(DesignerFile.Write(s.Doc), s.FilePath).First(t => t.Name == "Button");
            int before = s.Doc.Root.Children.Count;
            view.Canvas.ArmedTool = buttonTool;
            PixelRect pageRect = view.Canvas.Page;
            var spot = new Pixel(pageRect.Left + pageRect.Width * 0.8f, pageRect.Top + pageRect.Height * 0.8f);
            Click(figure, spot, false);
            Check(s.Doc.Root.Children.Count == before + 1 && s.Selected != null && s.Selected.TypeName.EndsWith("Button") && view.Canvas.ArmedTool == null && s.Selected.GetAttached("Left") != null,
                "a Button chosen in the toolbox, then a click on the page: placed where clicked, the tool let go: " + (s.Selected != null ? s.Selected.Field + " " + s.Selected.GetAttached("Left") : "none"));
            s.Undo();
            layout();

            // what is under the mouse, in the status bar
            layout();
            PixelRect goNow = view.Canvas.RectOf(s.Doc.Find("go"));
            figure.Input.Process(new MouseMove(new Pixel((goNow.Left + goNow.Right) / 2, (goNow.Top + goNow.Bottom) / 2)));
            Check((view.Canvas.PointerInfo ?? "").StartsWith("go (Button)") && view.Status.Items.Contains(view.Canvas.PointerInfo), "the status bar tells what is under the mouse: " + view.Canvas.PointerInfo);

            // the order of Tab: a click on each control in turn
            string beforeTabs = DesignerFile.Write(s.Doc);
            DesignNode second = s.Insert(buttonTool, s.Doc.Root, -1, -1, -1, 200, 200);
            layout();
            view.SetTabOrder(true);
            layout();
            PixelRect sr = view.Canvas.RectOf(s.Doc.Find(second.Field)), gr2 = view.Canvas.RectOf(s.Doc.Find("go"));
            Click(figure, new Pixel((sr.Left + sr.Right) / 2, (sr.Top + sr.Bottom) / 2), false);
            Click(figure, new Pixel((gr2.Left + gr2.Right) / 2, (gr2.Top + gr2.Bottom) / 2), false);
            Check(s.Doc.Find("go").Get("TabIndex") == "1" && s.Doc.Find(second.Field).Get("TabIndex") == null && view.Canvas.NextTabIndex == 2 && s.Doc.Find("go").Info.TabIndex == 1,
                "tab order: the controls clicked take turns 0, 1: " + s.Doc.Find("go").Get("TabIndex"));
            Check(view.HandleShortcut(AtlasPlot.Interactivity.Key.Escape, AtlasPlot.Interactivity.KeyModifiers.None) && !view.Canvas.ShowsTabOrder, "Esc ends it");
            while (s.CanUndo && DesignerFile.Write(s.Doc) != beforeTabs) s.Undo();
            layout();

            // a control locked: no handles, a drag does not move it
            s.Selected = s.Doc.Find("go");
            s.SetLocked(new[] { s.Doc.Find("go") }, true);
            layout();
            PixelRect lockedRect = view.Canvas.RectOf(s.Doc.Find("go"));
            string leftLocked = s.Doc.Find("go").GetAttached("Left");
            Check(view.Canvas.HandleAt(DesignCanvas.HandlePoint(lockedRect, 4)) < 0, "locked: no handles");
            var grabLocked = new Pixel((lockedRect.Left + lockedRect.Right) / 2, (lockedRect.Top + lockedRect.Bottom) / 2);
            figure.Input.Process(new MouseMove(grabLocked));
            figure.Input.Process(new LeftMouseDown(grabLocked));
            figure.Input.Process(new MouseMove(new Pixel(grabLocked.X + 20, grabLocked.Y + 20)));
            figure.Input.Process(new MouseMove(new Pixel(grabLocked.X + 40, grabLocked.Y + 40)));
            figure.Input.Process(new LeftMouseUp(new Pixel(grabLocked.X + 40, grabLocked.Y + 40)));
            Check(s.Doc.Find("go").GetAttached("Left") == leftLocked && s.Selected == s.Doc.Find("go"), "locked: a drag does not move it, it is still selected");
            Check(view.MenuOf(s.Doc.Find("go"), true).Any(i => i.Header == "Unlock"), "the menu unlocks it");
            s.Selected = s.Doc.Find("go");
            MenuItem eventsTask = view.MenuOf(s.Doc.Find("go"), false).FirstOrDefault(i => i.Header == "Events");
            Check(eventsTask != null && eventsTask.Items.Count > 2 && eventsTask.Items[0].Header == "Click", "the tasks list the events, Click first: " + (eventsTask == null ? "none" : string.Join(", ", eventsTask.Items.Select(i => i.Header))));
            s.SetLocked(new[] { s.Doc.Find("go") }, false);
            layout();

            // the arrows move a control of a canvas: one pixel, ten with Shift
            s.Selected = s.Doc.Find("go");
            layout();
            string leftBefore = s.Doc.Find("go").GetAttached("Left");
            view.HandleShortcut(AtlasPlot.Interactivity.Key.Right, AtlasPlot.Interactivity.KeyModifiers.None);
            view.HandleShortcut(AtlasPlot.Interactivity.Key.Down, AtlasPlot.Interactivity.KeyModifiers.Shift);
            double l0, l1, t1;
            double.TryParse((leftBefore ?? "0").TrimEnd('d'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out l0);
            double.TryParse((s.Doc.Find("go").GetAttached("Left") ?? "").TrimEnd('d'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out l1);
            double.TryParse((s.Doc.Find("go").GetAttached("Top") ?? "").TrimEnd('d'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out t1);
            Check(Math.Abs(l1 - l0 - 1) < 0.6 && Math.Abs(t1 - gt - 10) < 0.6, "the arrows move it in its canvas: " + leftBefore + " → " + s.Doc.Find("go").GetAttached("Left") + ", top " + s.Doc.Find("go").GetAttached("Top"));
            // the inspector: searched, the properties set only, one put back to its default
            s.Selected = s.Doc.Find("note");
            layout();
            AtlasPlot.Designer.Ui.PropertyGrid grid = view.Inspector;
            grid.Filter = "wid";
            Check(grid.Properties.Length > 0 && grid.Properties.All(p => (p.DisplayName ?? p.Name).IndexOf("wid", StringComparison.OrdinalIgnoreCase) >= 0 || p.Name.IndexOf("wid", StringComparison.OrdinalIgnoreCase) >= 0 || (p.Category ?? "").IndexOf("wid", StringComparison.OrdinalIgnoreCase) >= 0),
                "the inspector searched: " + string.Join(", ", grid.Properties.Select(p => p.Name)));
            grid.Filter = "";
            grid.OnlySet = true;
            Check(grid.Properties.Length > 0 && grid.Properties.All(p => p.FileCode != null), "the properties set only: " + string.Join(", ", grid.Properties.Select(p => p.Name)));
            PropertyDescription widthProperty = grid.Properties.FirstOrDefault(p => p.Name == "Width");
            Check(widthProperty != null && grid.Reset(widthProperty) && s.Doc.Find("note").Get("Width") == null, "Width put back to its default: " + s.Doc.Find("note").Get("Width"));
            s.Undo();
            grid.OnlySet = false;
            grid.ByName = true;
            string[] names = grid.Properties.Select(x => x.DisplayName ?? x.Name).ToArray();
            Check(names.SequenceEqual(names.OrderBy(x => x, StringComparer.OrdinalIgnoreCase)), "A-Z: the properties by name");
            grid.ByName = false;
            PropertyDescription margin = grid.Properties.FirstOrDefault(x => x.Kind == PropertyKind.Thickness);
            PropertyDescription color = grid.Properties.FirstOrDefault(x => x.Kind == PropertyKind.Color);
            Check(margin != null && grid.Editor(margin) is AtlasPlot.Controls.TextBox, "a margin typed in one cell");
            if (margin != null)
            {
                view.ShowPage(false);
                grid.ToggleExpanded(margin.Name);
                layout();
                Check(grid.TableRows.Count(tr => tr.Property != null && tr.Property.Name == margin.Name && tr.Side >= 0) == 4 && grid.TableRows.First(tr => tr.Property != null && tr.Property.Name == margin.Name).Expanded, "its arrow opens its four sides, a row each");
                grid.ToggleExpanded(margin.Name);
                layout();
                Check(grid.TableRows.Count(tr => tr.Property != null && tr.Property.Name == margin.Name && tr.Side >= 0) == 0, "and closes them");
                Check(AtlasPlot.Designer.Ui.PropertyGrid.Sides("8, 4").SequenceEqual(new[] { "8", "4", "8", "4" }) && AtlasPlot.Designer.Ui.PropertyGrid.Sides("6").All(x => x == "6"), "one, two or four numbers read as four sides");
            }
            Check(color != null && grid.Editor(color) is ColorPicker, "a color with a color picker: " + (color != null ? color.Name : "none"));
            // the table as Visual Studio's: a group folds, a click on a name selects its row, a double click flips a choice
            view.ShowPage(false);
            layout();
            PropertyDescription groupedProperty = grid.Properties.FirstOrDefault(x => x.Category != null && x.Category != "Misc");
            if (groupedProperty != null)
            {
                Check(grid.RowRect(groupedProperty).Height == AtlasPlot.Designer.Ui.PropertyGrid.RowHeight, "a property in a row of 22");
                grid.ToggleGroup(groupedProperty.Category);
                layout();
                Check(grid.RowRect(groupedProperty).Height == 0 && grid.Collapsed.Contains(groupedProperty.Category), "its group folded: its rows hidden");
                grid.ToggleGroup(groupedProperty.Category);
                layout();
                Check(grid.RowRect(groupedProperty).Height > 0, "and open again");
                PixelRect nameCell = grid.RowRect(groupedProperty);
                var onName = new Pixel(nameCell.Left + AtlasPlot.Designer.Ui.PropertyGrid.Gutter + 10, (nameCell.Top + nameCell.Bottom) / 2);
                figure.Input.Process(new MouseMove(onName));
                figure.Input.Process(new LeftMouseDown(onName));
                figure.Input.Process(new LeftMouseUp(onName));
                Check(grid.SelectedProperty != null && grid.SelectedProperty.Name == groupedProperty.Name, "a click on its name selects the row: " + (grid.SelectedProperty == null ? "none" : grid.SelectedProperty.Name));
                PropertyDescription marginShown = grid.Properties.FirstOrDefault(x => x.Name == "Margin");
                if (marginShown != null) { grid.Filter = "Margin"; grid.ToggleExpanded("Margin"); layout(); }
                if (screenshot != null)
                    using (Bitmap shot = figure.ToBitmap(form.FigureControl.Width, form.FigureControl.Height))
                        shot.Save(Path.Combine(Path.GetDirectoryName(screenshot), "designer-properties.png"), ImageFormat.Png);
                if (marginShown != null) { grid.Filter = ""; grid.ToggleExpanded("Margin"); layout(); }
            }
            // the values its panel keeps, in the table: a band of the canvas, a row per edge, empty when not held
            Check(grid.Extras.Any(x => x.Name == "Right" && x.IsSet && x.Group.StartsWith("Canvas", StringComparison.Ordinal)) && grid.Extras.Any(x => x.Name == "Left" && !x.IsSet)
                && grid.TableRows.Any(tr => tr.Group != null && tr.Group.StartsWith("Canvas", StringComparison.Ordinal)), "the edges of its canvas as rows of the table: " + string.Join(", ", grid.Extras.Select(x => x.Group + "." + x.Name + (x.IsSet ? "*" : ""))));
            // the events in the same table, by group, as Visual Studio's button with the lightning shows them
            view.ShowPage(true);
            layout();
            Check(grid.ShowsEvents && grid.TableRows.Any(tr => tr.Group == "Focus") && grid.EventRowRect("GotFocus").Height == AtlasPlot.Designer.Ui.PropertyGrid.RowHeight, "the events in the table, by group: " + string.Join(", ", grid.TableRows.Where(tr => tr.Group != null).Select(tr => tr.Group)));
            Check(AtlasPlot.Designer.Ui.PropertyGrid.EventGroup("PointerPressed") == "Mouse" && AtlasPlot.Designer.Ui.PropertyGrid.EventGroup("KeyDown") == "Keyboard" && AtlasPlot.Designer.Ui.PropertyGrid.EventGroup("TextChanged") == "Property changed", "the groups of the events");
            view.ShowPage(false);
            layout();
            Check(!grid.ShowsEvents && grid.Properties.Length > 0, "and the properties again");
            // the same by the mouse: a click on the lightning shows the events in the table, the name and the bar stay;
            // another control selected keeps the events; a click on the wrench brings the properties back
            Click(figure, Center(grid.EventsButton.LastRect), false);
            layout();
            Check(grid.ShowsEvents && grid.EventRowRect("GotFocus").Height > 0, "a click on Events (the lightning): the events in the table");
            Check(view.InspectorInSight, "a click on Events: the name of the control, the bar and the description still in sight");
            DesignNode next = s.Doc.Find("go") ?? s.Doc.Root;
            s.Selected = next;
            layout();
            Check(grid.ShowsEvents && view.InspectorInSight && view.NameBox.Text == next.Field, "another control selected: its events, the name " + view.NameBox.Text);
            s.Selected = s.Doc.Find("note");
            layout();
            Click(figure, Center(grid.PropertiesButton.LastRect), false);
            layout();
            Check(!grid.ShowsEvents && grid.Properties.Length > 0 && view.InspectorInSight, "a click on the wrench: the properties again");
            PropertyDescription flag = grid.Properties.FirstOrDefault(x => x.Kind == PropertyKind.Bool && x.Name == "IsEnabled") ?? grid.Properties.FirstOrDefault(x => x.Kind == PropertyKind.Bool);
            if (flag != null)
            {
                string flagBefore = flag.ValueText;
                Check(grid.NextValue(flag) && (s.Doc.Find("note").Get(flag.Name) ?? "") == (flagBefore == "True" ? "false" : "true"), "a double click on the name of " + flag.Name + " flips it: " + s.Doc.Find("note").Get(flag.Name));
                s.Undo();
            }
            if (screenshot != null)
                using (Bitmap shot = figure.ToBitmap(form.FigureControl.Width, form.FigureControl.Height))
                    shot.Save(Path.Combine(Path.GetDirectoryName(screenshot), "designer-board.png"), ImageFormat.Png);
            s.Save();

            // a grid of Auto rows: the bottom handle of a control in one makes it taller (the row follows), not spanned
            string rows = CodeTests.GridFile(Path.Combine(Path.GetTempPath(), "AtlasPlot.Designer.SelfTest", "rows"));
            Check(view.Open(rows), "a view with Auto rows opens");
            layout();
            DesignNode big = s.Doc.Find("big");
            s.Selected = big;
            layout();
            float rowBefore = s.Doc.Root.Info.GridRows[1] - s.Doc.Root.Info.GridRows[0];
            PixelRect br = view.Canvas.RectOf(big);
            Pixel south = DesignCanvas.HandlePoint(br, 5);
            figure.Input.Process(new MouseMove(south));
            figure.Input.Process(new LeftMouseDown(south));
            figure.Input.Process(new MouseMove(new Pixel(south.X, south.Y + 40)));
            figure.Input.Process(new LeftMouseUp(new Pixel(south.X, south.Y + 40)));
            layout();
            float rowAfter = s.Doc.Root.Info.GridRows[1] - s.Doc.Root.Info.GridRows[0];
            Check(big.Get("Height") != null && big.GetAttached("RowSpan") == null && rowAfter > rowBefore + 20,
                "in an Auto row the bottom handle sets the height, the row grows: " + big.Get("Height") + " span " + big.GetAttached("RowSpan") + ", row " + rowBefore + " → " + rowAfter + " / " + s.Status);
            // the line between two rows dragged: that row gets a height
            s.Selected = big;
            layout();
            NodeInfo gi = s.Doc.Root.Info;
            var lineAt = new Pixel(view.Canvas.Page.Left + (gi.Left + (gi.Right - gi.Left) * 0.75f) * view.Canvas.Scale, view.Canvas.Page.Top + gi.GridRows[1] * view.Canvas.Scale);
            GridDivider d = view.Canvas.DividerAt(lineAt);
            Check(d != null && d.Row && d.Index == 0 && d.Grid == s.Doc.Root, "the line under the first row is found: " + (d != null ? d.Index.ToString() : "none"));
            figure.Input.Process(new MouseMove(lineAt));
            figure.Input.Process(new LeftMouseDown(lineAt));
            figure.Input.Process(new MouseMove(new Pixel(lineAt.X, lineAt.Y + 30)));
            figure.Input.Process(new LeftMouseUp(new Pixel(lineAt.X, lineAt.Y + 30)));
            string rowExpected = Math.Round(rowAfter + 30 / view.Canvas.Scale).ToString(System.Globalization.CultureInfo.InvariantCulture);
            string written = s.Doc.Root.Get("RowDefinitions") ?? "";
            Check(written.Contains("\"" + rowExpected + ",*,Auto\"") || written.Contains("\"" + (int.Parse(rowExpected) - 1) + ",*,Auto\"") || written.Contains("\"" + (int.Parse(rowExpected) + 1) + ",*,Auto\""),
                "dragged: the row gets a height, the others kept: " + written + " (about " + rowExpected + ") / " + s.Status + " / divider " + (view.Canvas.DividerAt(lineAt) != null));
            s.Undo();
            Check((s.Doc.Root.Get("RowDefinitions") ?? "").Contains("\"Auto,*,Auto\""), "and undone");
            // the line between two headers of a list dragged on the page: the column gets its width
            string columnsFolder = Path.Combine(Path.GetTempPath(), "AtlasPlot.Designer.SelfTest", "columns-drag");
            Directory.CreateDirectory(columnsFolder);
            string columnsFile = Path.Combine(columnsFolder, "HeadersView.Designer.cs");
            File.WriteAllText(columnsFile, "using AtlasPlot;\nusing AtlasPlot.Controls;\n\nnamespace Demo\n{\n    partial class HeadersView\n    {\n        private ListBox list;\n\n"
                + "        private void InitializeComponent()\n        {\n            this.list = new ListBox();\n\n            // list\n"
                + "            this.list.Columns.Add(new DataGridColumn(\"Name\", 150f));\n            this.list.Columns.Add(new DataGridColumn(\"Value\", 90f, true));\n"
                + "            this.list.Items.Add(new ListBoxItem(\"one\", \"1\"));\n\n            // HeadersView\n            this.Content = this.list;\n        }\n    }\n}\n");
            Check(view.Open(columnsFile), "a view with a list of columns opens");
            layout();
            s.Selected = s.Doc.Find("list");
            layout();
            NodeInfo li = s.Doc.Find("list").Info;
            if (li.ColumnHeaders == null) Check(false, "the preview tells where the headers are");
            else
            {
                var headerLine = new Pixel(view.Canvas.Page.Left + li.ColumnHeaders[1] * view.Canvas.Scale, view.Canvas.Page.Top + (li.HeaderTop + li.HeaderBottom) / 2 * view.Canvas.Scale);
                GridDivider hd = view.Canvas.DividerAt(headerLine);
                Check(hd != null && hd.ListColumn && hd.Index == 0, "the line after the first header is found");
                figure.Input.Process(new MouseMove(headerLine));
                figure.Input.Process(new LeftMouseDown(headerLine));
                figure.Input.Process(new MouseMove(new Pixel(headerLine.X + 25 * view.Canvas.Scale, headerLine.Y)));
                figure.Input.Process(new MouseMove(new Pixel(headerLine.X + 50 * view.Canvas.Scale, headerLine.Y)));
                figure.Input.Process(new LeftMouseUp(new Pixel(headerLine.X + 50 * view.Canvas.Scale, headerLine.Y)));
                float w = s.ColumnsOf(s.Doc.Find("list"))[0].Width;
                Check(Math.Abs(w - 200) <= 6, "dragged 50 pixels: the column is about 200 wide: " + w + " / " + s.Status);
            }
            s.Save();
            view.CloseView(view.ShownView);
            Check(view.Open(rows), "back to the view of rows");
            layout();
            // the page previewed at another size: the design size and the file stay
            string rowsText = File.ReadAllText(s.FilePath);
            view.SetPreviewSize(2);
            layout();
            Check(s.PageWidth == 800 && s.PageHeight == 600 && s.Doc.DesignWidth == 400 && Math.Abs(s.Doc.Root.Info.Right - s.Doc.Root.Info.Left - 800) < 1,
                "previewed at 800 × 600: the view laid out there, its design size kept: " + (s.Doc.Root.Info.Right - s.Doc.Root.Info.Left));
            Check(view.Canvas.HandleAt(DesignCanvas.HandlePoint(view.Canvas.Page, 4)) < 0 || s.Selected != s.Doc.View, "no handles on the page while previewing");
            view.SetPreviewSize(0);
            layout();
            Check(s.PageWidth == 400 && File.ReadAllText(s.FilePath) == rowsText, "back to the design size, the file as it was");

            // the ruler of the grid: a row made a share, a column added
            s.Selected = s.Doc.Find("big");
            layout();
            List<GridRulerHit> ruler = view.Canvas.RulerParts();
            GridRulerHit firstRow = ruler.FirstOrDefault(h => h.Row && h.Index == 0), plusColumn = ruler.FirstOrDefault(h => !h.Row && h.Index < 0);
            Check(firstRow != null && plusColumn != null && firstRow.Text == "Auto" && ruler.Count(h => !h.Row && h.Index >= 0) == 2, "the ruler of the grid: " + string.Join(" ", ruler.Select(h => (h.Row ? "r" : "c") + h.Index + "=" + h.Text)));
            if (firstRow != null)
            {
                Click(figure, new Pixel((firstRow.Rect.Left + firstRow.Rect.Right) / 2, (firstRow.Rect.Top + firstRow.Rect.Bottom) / 2), false);
                MenuItem share = view.OpenMenu != null ? view.OpenMenu.Items.FirstOrDefault(i => i.Header != null && i.Header.StartsWith("*", StringComparison.Ordinal)) : null;
                Check(share != null && view.OpenMenu.Items.Any(i => i.Header == "Insert a row above") && view.OpenMenu.Items.Any(i => i.Header == "Remove this row"), "a row of the ruler: its lengths, insert, remove");
                if (share != null) share.Invoke();
                if (view.OpenMenu != null && view.OpenMenu.IsOpen) view.OpenMenu.Close();
                Check((s.Doc.Root.Get("RowDefinitions") ?? "").Contains("\"*,*,Auto\""), "the first row made a share: " + s.Doc.Root.Get("RowDefinitions"));
                s.Undo();
            }
            if (plusColumn != null)
            {
                s.Selected = s.Doc.Find("big");
                layout();
                plusColumn = view.Canvas.RulerParts().First(h => !h.Row && h.Index < 0);
                Click(figure, new Pixel((plusColumn.Rect.Left + plusColumn.Rect.Right) / 2, (plusColumn.Rect.Top + plusColumn.Rect.Bottom) / 2), false);
                MenuItem more = view.OpenMenu != null ? view.OpenMenu.Items.FirstOrDefault(i => i.Header == "One more column: *") : null;
                if (more != null) more.Invoke();
                if (view.OpenMenu != null && view.OpenMenu.IsOpen) view.OpenMenu.Close();
                Check((s.Doc.Root.Get("ColumnDefinitions") ?? "").Contains("\"*,*,*\""), "the + of the columns: one more: " + s.Doc.Root.Get("ColumnDefinitions"));
                s.Undo();
            }
            if (screenshot != null)
            {
                s.Selected = s.Doc.Find("big");
                layout();
                using (Bitmap shot = figure.ToBitmap(form.FigureControl.Width, form.FigureControl.Height))
                    shot.Save(Path.Combine(Path.GetDirectoryName(screenshot), "designer-grid.png"), ImageFormat.Png);
            }
            // the arrow of tasks of the grid: a row added
            s.Selected = s.Doc.Root;
            layout();
            Check(Invoke(view, figure, view.Canvas.TaskArrowRect(), "Add row") && (s.Doc.Root.Get("RowDefinitions") ?? "").Contains("\"Auto,*,Auto,Auto\""), "the tasks of a grid: Add row: " + s.Doc.Root.Get("RowDefinitions"));
            s.Save();

            // tabs: two views open at once, each with its changes
            string tabA = CodeTests.UndoFiles(Path.Combine(Path.GetTempPath(), "AtlasPlot.Designer.SelfTest", "tabs-a"));
            string tabB = CodeTests.GridFile(Path.Combine(Path.GetTempPath(), "AtlasPlot.Designer.SelfTest", "tabs-b"));
            Check(view.Open(tabA) && view.Open(tabB), "two views opened");
            int ia = view.OpenViews.IndexOf(Path.GetFullPath(tabA)), ib = view.OpenViews.IndexOf(Path.GetFullPath(tabB));
            Check(ia >= 0 && ib >= 0 && view.ShownView == ib && view.Session.FilePath == Path.GetFullPath(tabB), "each in a tab, the last shown");
            view.Session.Rename(view.Session.Doc.Find("big"), "bigButton");
            view.ShowView(ia);
            Check(view.Session.FilePath == Path.GetFullPath(tabA) && !view.Session.IsDirty && view.Session.Doc.Find("ok") != null, "the first shown, as it was");
            view.ShowView(ib);
            Check(view.Session.Doc.Find("bigButton") != null && view.Session.IsDirty && view.Session.CanUndo, "the second shown again with its change and undo");
            // the tabs, as an editor of code has them: a dot on the one changed, a click shows one, a drag moves it
            layout();
            TabControl strip = view.DocumentTabs;
            Func<int, TabItem> pageOf = i => (TabItem)strip.Items[i];
            Check(strip.Items.Count == view.OpenViews.Count && pageOf(ib).IsModified && !pageOf(ia).IsModified && strip.SelectedIndex == ib && pageOf(ia).CanClose, "the tab of the view changed has a dot, the one shown is selected: " + strip.Items.Count + " tabs, " + string.Join(", ", strip.Items.Cast<TabItem>().Select(t => t.Header + (t.IsModified ? "●" : ""))) + ", selected " + strip.SelectedIndex + ", ia " + ia + ", ib " + ib + ", dirty " + view.Session.IsDirty);
            Check(strip.Style.Flat && strip.LastRect.Height <= 36, "the TabControl of the library, as the strip alone of an editor of code");
            PixelRect firstTab = strip.TabRect(strip.Items[ia]);
            var firstMiddle = new Pixel((firstTab.Left + firstTab.Right) / 2, (firstTab.Top + firstTab.Bottom) / 2);
            figure.Input.Process(new MouseMove(firstMiddle));
            figure.Input.Process(new LeftMouseDown(firstMiddle));
            figure.Input.Process(new LeftMouseUp(firstMiddle));
            Check(view.ShownView == ia && strip.SelectedIndex == ia, "a click on a tab shows its view");
            PixelRect other = strip.TabRect(strip.Items[ib]);
            var otherMiddle = new Pixel((other.Left + other.Right) / 2, (other.Top + other.Bottom) / 2);
            figure.Input.Process(new MouseMove(otherMiddle));
            figure.Input.Process(new LeftMouseDown(otherMiddle));
            figure.Input.Process(new MouseMove(new Pixel(otherMiddle.X - 30, otherMiddle.Y)));
            figure.Input.Process(new MouseMove(new Pixel(firstTab.Left + 4, otherMiddle.Y)));
            figure.Input.Process(new LeftMouseUp(new Pixel(firstTab.Left + 4, otherMiddle.Y)));
            int placeOfA = ia;
            Check(view.OpenViews.IndexOf(Path.GetFullPath(tabB)) == placeOfA && view.OpenViews.IndexOf(Path.GetFullPath(tabA)) == placeOfA + 1 && view.Session.FilePath == Path.GetFullPath(tabB), "a tab dragged before the other: it is first, and shown: " + string.Join(", ", view.OpenViews.Select(Path.GetFileName)) + ", shown " + view.ShownView + ", strip " + strip.LastRect.Left + "-" + strip.LastRect.Right + " tab0 " + strip.TabRect(strip.Items[0]).Left + "-" + strip.TabRect(strip.Items[0]).Right + " tab1 " + strip.TabRect(strip.Items[1]).Left + "-" + strip.TabRect(strip.Items[1]).Right);
            ia = view.OpenViews.IndexOf(Path.GetFullPath(tabA));
            ib = view.OpenViews.IndexOf(Path.GetFullPath(tabB));
            Check(strip.Items.Cast<TabItem>().Count(t => t.Header == "RowsView") < 2 || strip.Items.Cast<TabItem>().Where(t => t.Header == "RowsView").All(t => !string.IsNullOrEmpty(t.Description)), "two tabs of one name show their folders");
            RunResult tried = view.TryView();
            Check(tried != null && tried.Shown && !tried.FromBuild && view.Session.Host.RunWindows == 1, "F5: the view in a window, from the designer file (it has no build): " + (tried == null ? "nothing" : tried.Message));
            view.HandleShortcut(new AtlasPlot.Interactivity.Key("F5"), AtlasPlot.Interactivity.KeyModifiers.Shift);
            Check(view.Session.Host.RunWindows == 0, "Shift+F5 closes it");
            // the palette of commands: Ctrl+Shift+P, letters typed, Up and Down, Enter runs, Escape closes
            Check(view.HandleShortcut(AtlasPlot.Interactivity.Key.Character('P'), AtlasPlot.Interactivity.KeyModifiers.Control | AtlasPlot.Interactivity.KeyModifiers.Shift) && view.Palette != null, "Ctrl+Shift+P opens the palette");
            CommandPalette pal = view.Palette;
            Check(pal.Found.Any(c => c.Category == "Home" && c.Name == "Save" && c.Shortcut == "Ctrl+S") && pal.Found.Any(c => c.Category == "View" && c.Name.StartsWith("Go to ", StringComparison.Ordinal)), "the buttons of the ribbon and the views open in it");
            pal.Text = "layout lines";
            Check(pal.Selected != null && pal.Selected.Name.IndexOf("Layout lines", StringComparison.OrdinalIgnoreCase) >= 0, "found by its name: " + (pal.Selected == null ? "none" : pal.Selected.Title));
            pal.Text = "go to";
            PaletteCommand firstGo = pal.Selected;
            view.HandleShortcut(new AtlasPlot.Interactivity.Key("Down"), AtlasPlot.Interactivity.KeyModifiers.None);
            Check(pal.Found.Count < 2 || pal.Selected != firstGo, "Down chooses the next");
            string goingTo = pal.Selected.Name.Substring("Go to ".Length);
            view.HandleShortcut(new AtlasPlot.Interactivity.Key("Return"), AtlasPlot.Interactivity.KeyModifiers.None);
            Check(view.Palette == null && ((TabItem)view.DocumentTabs.Items[view.ShownView]).Header == goingTo, "Enter runs it and closes the palette: " + goingTo);
            view.OpenPalette();
            view.HandleShortcut(AtlasPlot.Interactivity.Key.Escape, AtlasPlot.Interactivity.KeyModifiers.None);
            Check(view.Palette == null, "Escape closes it");
            view.ShowView(view.OpenViews.IndexOf(Path.GetFullPath(tabB)));   // back to the view changed, which the steps after undo and close
            // the breadcrumbs: the way to the control selected; the menu of a part goes to a control of its level
            DesignNode deep = view.Session.Doc.Nodes.LastOrDefault(x => x.Parent != null && x.Parent != view.Session.Doc.View) ?? view.Session.Doc.Nodes.Last();
            view.Session.Selected = deep;
            var way = new List<string>();
            for (DesignNode n = deep; n != null && n != view.Session.Doc.View; n = n.Parent) way.Insert(0, n.Field);
            way.Insert(0, view.Session.Doc.ClassName);
            Check(view.Breadcrumbs.Crumbs.Select(c => c.Text).SequenceEqual(way), "the breadcrumbs show the way: " + string.Join(" > ", view.Breadcrumbs.Crumbs.Select(c => c.Text)));
            List<MenuItem> level = view.CrumbItems(view.Breadcrumbs.Crumbs.Count - 1);
            Check(level.Any(m => m.IsChecked == true && m.Header == deep.Field), "the menu of the last part has its level, itself checked");
            List<MenuItem> crumbLevel = view.CrumbItems(1);
            MenuItem crumbChoice = crumbLevel.FirstOrDefault(m => !m.IsSeparator);
            if (crumbChoice != null) crumbChoice.Invoke();
            Check(crumbChoice == null || view.Session.Selected.Field == crumbChoice.Header, "a choice in it selects that control");
            int shownBefore = view.ShownView;
            Check(view.HandleShortcut(new AtlasPlot.Interactivity.Key("PageDown"), AtlasPlot.Interactivity.KeyModifiers.Control) && view.ShownView == (shownBefore + 1) % view.OpenViews.Count
                && view.HandleShortcut(new AtlasPlot.Interactivity.Key("PageUp"), AtlasPlot.Interactivity.KeyModifiers.Control) && view.ShownView == shownBefore, "Ctrl+PageDown and Ctrl+PageUp go through the tabs");
            Check(view.StripPlay.PlayRect().Width > 0 && view.StripPlay.PlayRect().Left >= strip.LastRect.Right - 1, "the play at the right end of the strip, which tries the view");
            // the cross of a tab, through the TabControl: the designer closes the view (asking to save it), the tab goes with it
            PixelRect cross = strip.CloseRect(strip.Items[ia]);
            Check(cross.Width > 0, "the tab shown, or under the mouse, has a cross");
            PixelRect hovered = strip.TabRect(strip.Items[ia]);
            figure.Input.Process(new MouseMove(new Pixel((hovered.Left + hovered.Right) / 2, (hovered.Top + hovered.Bottom) / 2)));
            if (screenshot != null)
                using (Bitmap shot = figure.ToBitmap(form.FigureControl.Width, form.FigureControl.Height))
                    shot.Save(Path.Combine(Path.GetDirectoryName(screenshot), "designer-tabs.png"), ImageFormat.Png);
            view.Session.Undo();
            Check(view.CloseView(view.ShownView) && !view.OpenViews.Contains(Path.GetFullPath(tabB)) && view.Session.Doc != null, "a tab closed (nothing to save), another shown");
            Check(view.CloseView(view.OpenViews.IndexOf(Path.GetFullPath(tabA))), "and the other");
            s = view.Session;

            // a group of controls saved in the toolbox, put in another place, taken out
            view.Open(CodeTests.UndoFiles(Path.Combine(Path.GetTempPath(), "AtlasPlot.Designer.SelfTest", "snippets")));
            s = view.Session;
            layout();
            Check(view.SaveInToolbox(new[] { s.Doc.Find("ok"), s.Doc.Find("cancel") }, "SelfTest buttons"), "saved in the toolbox");
            ToolboxEntry mine = view.ToolboxShown.FirstOrDefault(t => t.Name == "SelfTest buttons");
            Check(mine != null && mine.Group == "Mine" && mine.Snippet != null, "in the group Mine");
            int count = s.Doc.Root.Children.Count;
            view.Canvas.ArmedTool = mine;
            PixelRect pageNow = view.Canvas.Page;
            Click(figure, new Pixel(pageNow.Left + pageNow.Width / 2, pageNow.Bottom - 5), false);
            Check(s.Doc.Root.Children.Count == count + 2 && view.Canvas.ArmedTool == null, "placed by a click: both controls pasted: " + s.Doc.Root.Children.Count);
            view.RemoveFromToolbox("SelfTest buttons");
            Check(!view.ToolboxShown.Any(t => t.Name == "SelfTest buttons"), "taken out of the toolbox");
            // the history of Undo, the outline found, Tab and Enter
            Check(s.UndoNames.Count > 0 && s.UndoNames[0].StartsWith("Pasted"), "the list of Undo: " + string.Join(" | ", s.UndoNames.Take(3)));
            s.Undo();
            Check(view.HandleShortcut(AtlasPlot.Interactivity.Key.Character('F'), AtlasPlot.Interactivity.KeyModifiers.Control) && view.IsTyping, "Ctrl+F: the box that finds a control");
            view.OutlineFilter.Text = "canc";
            layout();
            Check(view.Outline.Items.Count == 1 && view.Outline.Items[0].Tag == s.Doc.Find("cancel"), "the outline shows the controls found: " + string.Join(", ", view.Outline.Items.Select(i => i.Text)));
            view.OutlineFilter.Text = "";
            figure.Input.KeyboardFocus = null;
            s.Selected = s.Doc.Find("ok");
            Check(view.HandleShortcut(new AtlasPlot.Interactivity.Key("Tab"), AtlasPlot.Interactivity.KeyModifiers.None) && s.Selected == s.Doc.Find("cancel"), "Tab: the next control of the panel");
            view.HandleShortcut(new AtlasPlot.Interactivity.Key("Tab"), AtlasPlot.Interactivity.KeyModifiers.Shift);
            Check(s.Selected == s.Doc.Find("ok"), "Shift+Tab: the one before");
            s.Selected = s.Doc.Root;
            Check(view.HandleShortcut(AtlasPlot.Interactivity.Key.Enter, AtlasPlot.Interactivity.KeyModifiers.None) && s.Selected == s.Doc.Root.Children[0], "Enter: the first control inside");
            if (s.IsDirty) s.Save();

            // the tab Problems: what may be wrong, a click selects the control
            Check(view.Open(Path.Combine(Path.GetTempPath(), "AtlasPlot.Designer.SelfTest", "problems", "FaultyView.Designer.cs")), "a view with problems opens");
            s = view.Session;
            layout();
            view.ShowLeft(2);
            layout();
            ViewItem sameCell = view.ProblemList.Items.FirstOrDefault(i => i.Tag is DesignProblem && ((DesignProblem)i.Tag).Text.Contains("same cell"));
            Check(view.Problems.Count >= 4 && sameCell != null, "the tab Problems lists them: " + string.Join(" | ", view.Problems.Select(p => p.Text)));
            if (sameCell != null) view.ProblemList.SelectedItem = sameCell;
            Check(s.Selected != null && s.Selected.Field == "second", "a click on one selects its control");
            view.ShowLeft(0);

            // axes: sample data on the page, the title typed in place from the tasks
            Check(view.Open(CodeTests.PlotFile(Path.Combine(Path.GetTempPath(), "AtlasPlot.Designer.SelfTest", "plotview"))), "a view with axes opens");
            s = view.Session;
            s.Selected = s.Doc.Find("signal");
            layout();
            MenuItem titleTask = view.MenuOf(s.Doc.Find("signal"), false).FirstOrDefault(i => i.Header == "Title…");
            Check(titleTask != null && view.MenuOf(s.Doc.Find("signal"), false).Any(i => i.Header == "Log scale X") && view.MenuOf(s.Doc.Find("field"), false).Any(i => i.Header == "Title…"), "the tasks of axes: title, labels, scales");
            if (titleTask != null) titleTask.Invoke();
            Check(view.Canvas.TextEditNode == s.Doc.Find("signal"), "the title typed on the page");
            view.Canvas.TextEditor.Text = "Signal";
            view.Canvas.FinishTextEdit(true);
            s.SetPlotCall(s.Doc.Find("signal"), "ShowLegend", "", true);
            layout();
            Check(s.PlotText(s.Doc.Find("signal"), "Title") == "Signal" && s.Last.Error == null, "written: " + s.PlotText(s.Doc.Find("signal"), "Title"));
            if (screenshot != null)
                using (Bitmap shot = figure.ToBitmap(form.FigureControl.Width, form.FigureControl.Height))
                    shot.Save(Path.Combine(Path.GetDirectoryName(screenshot), "designer-plot.png"), ImageFormat.Png);
            s.Save();

            ImportedForm(view, layout, Path.Combine(Path.GetTempPath(), "AtlasPlot.Designer.SelfTest", "winforms"));
            if (view.OpenMenu != null && view.OpenMenu.IsOpen) view.OpenMenu.Close();
            foreach (Dialog popup in figure.Elements.OfType<Dialog>().ToList()) popup.Close();   // the report of the import

            // a ribbon: the "+" adds a tab, the arrow of a group adds buttons, a right click deletes
            string shell = Path.Combine(Path.GetTempPath(), "AtlasPlot.Designer.SelfTest", "ribbons", "ShellView.Designer.cs");
            Check(view.Open(shell), "the view with a ribbon opens");
            layout();
            DesignNode ribbonNode = s.Doc.Find("ribbon");
            int tabs = ribbonNode.Children.Count;
            s.Selected = s.Doc.Find("body");
            layout();
            PixelRect hidden = view.Canvas.AddTabRect(ribbonNode);
            Check(hidden.Width > 0 && view.Canvas.AddTabAt(new Pixel((hidden.Left + hidden.Right) / 2, (hidden.Top + hidden.Bottom) / 2)) == null, "the + of a ribbon only while the ribbon or a part of it is selected");
            s.Selected = ribbonNode;
            layout();
            PixelRect plus = view.Canvas.AddTabRect(ribbonNode);
            Click(figure, new Pixel((plus.Left + plus.Right) / 2, (plus.Top + plus.Bottom) / 2), false);
            layout();
            Check(plus.Width > 0 && ribbonNode.Children.Count == tabs + 1 && s.Selected != null && s.Selected.Info != null && s.Selected.Info.Kind == "RibbonTab", "the + after the tabs adds a tab, selected: " + ribbonNode.Children.Count);
            s.Undo();
            s.Selected = s.Doc.Find("fileGroup");
            layout();
            int inGroup = s.Doc.Find("fileGroup").Children.Count;
            PixelRect arrow = view.Canvas.TaskArrowRect();
            Check(arrow.Width > 0, "the arrow of the tasks of a group selected");
            Click(figure, new Pixel((arrow.Left + arrow.Right) / 2, (arrow.Top + arrow.Bottom) / 2), false);
            Check(view.OpenMenu != null && new[] { "Add large button", "Add medium button", "Add small button", "Add split button" }.All(h => view.OpenMenu.Items.Any(i => i.Header == h)),
                "its tasks: buttons of each size: " + (view.OpenMenu != null ? string.Join(", ", view.OpenMenu.Items.Select(i => i.Header)) : "no menu"));
            if (view.OpenMenu != null) view.OpenMenu.Items.First(i => i.Header == "Add small button").Invoke();
            DesignNode small = s.Doc.Find("fileGroup").Children.LastOrDefault();
            Check(s.Doc.Find("fileGroup").Children.Count == inGroup + 1 && small != null && small.Get("Size") == "RibbonItemSize.Small", "a small button added: " + (small != null ? small.Get("Size") : "none"));
            if (view.OpenMenu != null && view.OpenMenu.IsOpen) view.OpenMenu.Close();
            layout();
            PixelRect openRect = view.Canvas.RectOf(s.Doc.Find("openButton"));
            Click(figure, new Pixel((openRect.Left + openRect.Right) / 2, (openRect.Top + openRect.Bottom) / 2), true);
            Check(view.OpenMenu != null && view.OpenMenu.Items.Any(i => i.Header == "Delete") && view.OpenMenu.Items.Any(i => i.Header == "Copy") && s.Selected == s.Doc.Find("openButton"), "a right click: the control selected, a menu with Delete");
            if (view.OpenMenu != null) view.OpenMenu.Items.First(i => i.Header == "Delete").Invoke();
            Check(s.Doc.Find("openButton") == null, "Delete removes it");
            s.Undo();
            s.Undo();
            if (view.OpenMenu != null && view.OpenMenu.IsOpen) view.OpenMenu.Close();
            s.Selected = s.Doc.Find("viewTab");
            layout();
            Check(s.Doc.Find("zoomGroup").Info.Shown && !s.Doc.Find("openButton").Info.Shown, "a tab selected in the outline or on the page: its groups shown");
            // a right click in the outline: the same menu
            view.ShowLeft(0);
            layout();
            ViewItem bodyItem = null;
            foreach (ViewItem top in view.Outline.Items) foreach (ViewItem i in Flatten(top)) if (i.Tag == s.Doc.Find("body")) bodyItem = i;
            PixelRect bodyLine = bodyItem != null ? view.Outline.ItemRect(bodyItem) : default(PixelRect);
            if (bodyLine.Width > 0) Click(figure, new Pixel((bodyLine.Left + bodyLine.Right) / 2, (bodyLine.Top + bodyLine.Bottom) / 2), true);
            Check(bodyLine.Width > 0 && s.Selected == s.Doc.Find("body") && view.OpenMenu != null && view.OpenMenu.Items.Any(i => i.Header == "Delete"), "a right click in the outline: selected, the menu with Delete: line " + bodyLine.Width + " at " + bodyLine.Left + "," + bodyLine.Top + ", selected " + (s.Selected != null ? s.Selected.Field : "none") + ", menu " + (view.OpenMenu != null) + ", node at " + (view.OutlineNodeAt(new Pixel((bodyLine.Left + bodyLine.Right) / 2, (bodyLine.Top + bodyLine.Bottom) / 2)) ?? s.Doc.View).Field + ", visible " + view.Outline.IsVisible);
            Check(view.OpenMenu != null && view.OpenMenu.Items.Any(i => i.Header == "Horizontal alignment") && view.OpenMenu.Items.Any(i => i.Header == "Put in"), "and alignment, put in a panel");
            MenuItem centerItem = view.OpenMenu != null ? view.OpenMenu.Items.First(i => i.Header == "Horizontal alignment").Items.FirstOrDefault(i => i.Header == "Center") : null;
            if (centerItem != null) centerItem.Invoke();
            Check(s.Doc.Find("body").Get("HorizontalAlignment") == "HorizontalAlignment.Center", "centered: " + s.Doc.Find("body").Get("HorizontalAlignment"));
            if (view.OpenMenu != null && view.OpenMenu.IsOpen) view.OpenMenu.Close();
            Note("menu closed");
            s.Undo();
            Note("undone");
            // F2: the text typed on the page; Esc gives it up; Shift+F2: the name
            s.Selected = s.Doc.Find("body");
            Note("selected");
            layout();
            Note("laid out");
            bool f2 = view.HandleShortcut(new AtlasPlot.Interactivity.Key("F2"), AtlasPlot.Interactivity.KeyModifiers.None);
            Note("F2 handled");
            Check(f2 && view.Canvas.TextEditNode == s.Doc.Find("body") && view.IsTyping, "F2: the text of the control typed on the page");
            view.Canvas.TextEditor.Text = "Hello";
            view.Canvas.FinishTextEdit(true);
            Check(s.Doc.Find("body").Get("Text") == "\"Hello\"" && view.Canvas.TextEditNode == null, "Enter writes it: " + s.Doc.Find("body").Get("Text"));
            view.HandleShortcut(new AtlasPlot.Interactivity.Key("F2"), AtlasPlot.Interactivity.KeyModifiers.None);
            view.Canvas.TextEditor.Text = "Not this";
            Check(view.HandleShortcut(AtlasPlot.Interactivity.Key.Escape, AtlasPlot.Interactivity.KeyModifiers.None) && view.Canvas.TextEditNode == null && s.Doc.Find("body").Get("Text") == "\"Hello\"", "Esc gives it up");
            s.Undo();
            figure.Input.KeyboardFocus = null;
            Check(view.HandleShortcut(new AtlasPlot.Interactivity.Key("F2"), AtlasPlot.Interactivity.KeyModifiers.Shift) && view.IsTyping && view.Canvas.TextEditNode == null, "Shift+F2: the box of the name has the keyboard");
            figure.Input.KeyboardFocus = null;
            // a double click on a tab, which has no event: its text typed in place
            s.Selected = s.Doc.Find("homeTab");
            layout();
            PixelRect tabRect = view.Canvas.RectOf(s.Doc.Find("homeTab"));
            var tabAt = new Pixel((tabRect.Left + tabRect.Right) / 2, (tabRect.Top + tabRect.Bottom) / 2);
            figure.Input.Process(new MouseMove(tabAt));
            figure.Input.Process(new LeftMouseDown(tabAt)); figure.Input.Process(new LeftMouseUp(tabAt));
            figure.Input.Process(new LeftMouseDown(tabAt)); figure.Input.Process(new LeftMouseUp(tabAt));
            Check(view.Canvas.TextEditNode == s.Doc.Find("homeTab"), "a double click on a tab: its header typed in place");
            view.Canvas.FinishTextEdit(false);
            figure.Input.KeyboardFocus = null;
            if (s.IsDirty) s.Save();
            view.Open(file);
            view.ShowLeft(0);
            layout();
            if (screenshot != null)
                using (Bitmap shot = figure.ToBitmap(form.FigureControl.Width, form.FigureControl.Height))
                    shot.Save(screenshot, ImageFormat.Png);
            TestWindow.End(form);
        }
    }
}
