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
            public string ClipboardText { get; set; }
            public string AskZip(string title) { return null; }
            public bool? AskSaveChanges(string file) { return false; }
            public void SetTitle(string title) { }
            public void Exit() { }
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
        }
    }
}
