// AtlasPlot.Designer: a designer of views made of AtlasPlot's controls. It reads and writes the designer file of a view
// (MainView.Designer.cs: a partial class with InitializeComponent), shows the view live, and adds handlers to the
// code-behind (MainView.cs). Open it on a file: AtlasPlot.Designer.exe Views\MainView.cs, or from Visual Studio with
// Tools > External Tools (Arguments: "$(ItemPath)").
using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using AtlasPlot.Designer.Code;
using AtlasPlot.Designer.Ui;
using AtlasPlot.WinForms;

namespace AtlasPlot.Designer
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            // the native Skia of the designer, before the code of a view makes any icon or measures any text
            System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(typeof(AtlasPlot.Icons.IconSource).TypeHandle);
            LiveTree.ResxValue = ResxValue;
            if (args.Length >= 2 && args[0] == "--selftest") return SelfTest.WindowTests.Run(args[1], args.Length > 2 ? args[2] : null);
            if (args.Length >= 3 && args[0] == "--screenshots") return SelfTest.Screenshots.Run(args[1], args[2], args.Length > 3 ? args[3] : null);
            var form = new DesignerForm();
            if (args.Length > 0 && File.Exists(args[0])) form.View.Open(args[0]);
            else if (args.Length > 0 && File.Exists(CodeBehind.DesignerPathOf(args[0]))) form.View.Open(CodeBehind.DesignerPathOf(args[0]));
            Application.Run(form);
            return 0;
        }

        /// <summary>The project of the view open, for Properties.Resources while the project is not built.</summary>
        internal static Func<ProjectInfo> CurrentProject { get; set; }

        // an image, an icon or a text of Properties\Resources.resx, read from its file
        private static object ResxValue(string name)
        {
            ProjectInfo project = CurrentProject != null ? CurrentProject() : null;
            string file;
            if (project == null || !project.ResxFiles().TryGetValue(name, out file) || !File.Exists(file)) return null;
            string ext = Path.GetExtension(file).ToLowerInvariant();
            if (ext == ".ico") return new Icon(file);
            if (ProjectInfo.IsImage(file))
                using (var memory = new MemoryStream(File.ReadAllBytes(file)))
                using (Image image = Image.FromStream(memory))
                    return new Bitmap(image);   // not tied to the file or the stream
            return File.ReadAllText(file);
        }
    }

    /// <summary>The window of the designer: a figure holding the <see cref="DesignerView"/>, the dialogs and the shortcuts.</summary>
    internal sealed class DesignerForm : Form, IDesignerWindow
    {
        private readonly FigureControl figure = new FigureControl { Dock = DockStyle.Fill };
        private readonly Timer poll = new Timer { Interval = 1000 };

        public DesignerForm()
        {
            Text = "AtlasPlot Designer";
            Width = 1400;
            Height = 900;
            StartPosition = FormStartPosition.CenterScreen;
            KeyPreview = true;
            View = new DesignerView(this, new DesignerSettings());
            Program.CurrentProject = () => View.Session.Project;
            figure.Figure.Padding = 0;
            figure.Figure.Content = View;
            figure.Figure.Input.ContextMenuRequested += (s, e) => e.Handled = true;
            Controls.Add(figure);
            poll.Tick += (s, e) => { if (ContainsFocus) View.Poll(); };
            poll.Start();
            Activated += (s, e) => View.Poll();   // back from Visual Studio: a new build, a file changed
        }

        public DesignerView View { get; private set; }

        public FigureControl FigureControl { get { return figure; } }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!View.AskToSave()) e.Cancel = true;
            base.OnFormClosing(e);
        }

        // the shortcuts of the menu; Delete and Esc only when no text box has the keyboard
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            bool typing = View.IsTyping;
            switch (keyData)
            {
                case Keys.Control | Keys.S: View.Save(); return true;
                case Keys.Control | Keys.O: View.OpenFile(); return true;
                case Keys.Control | Keys.N: View.NewFile(); return true;
                case Keys.F5: View.Poll(); return true;
                case Keys.Control | Keys.Z: if (typing) break; View.Undo(); return true;
                case Keys.Control | Keys.Y: if (typing) break; View.Redo(); return true;
                case Keys.Delete: if (typing) break; View.DeleteSelected(); return true;
                case Keys.Alt | Keys.Up: View.Session.Shift(View.Session.Selected, -1); return true;
                case Keys.Alt | Keys.Down: View.Session.Shift(View.Session.Selected, 1); return true;
                case Keys.Escape:
                    if (typing || View.Session.Selected == null || View.Session.Selected.Parent == null) break;
                    View.Session.Selected = View.Session.Selected.Parent;
                    return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        public string AskOpenFile()
        {
            using (var d = new OpenFileDialog { Title = "Open a view", Filter = "Views (*.Designer.cs;*.cs)|*.Designer.cs;*.cs|All files|*.*" })
                return d.ShowDialog(this) == DialogResult.OK ? d.FileName : null;
        }

        public string AskNewFile()
        {
            using (var d = new SaveFileDialog { Title = "A new view: the file of its code (MainView.cs)", Filter = "C# files (*.cs)|*.cs", FileName = "MainView.cs", OverwritePrompt = false })
                return d.ShowDialog(this) == DialogResult.OK ? d.FileName : null;
        }

        public string AskFolder(string title, string current)
        {
            using (var d = new FolderBrowserDialog { Description = title, SelectedPath = current ?? "" })
                return d.ShowDialog(this) == DialogResult.OK ? d.SelectedPath : null;
        }

        public string[] AskImages()
        {
            using (var d = new OpenFileDialog { Title = "An image for the icon", Filter = "Images (*.svg;*.png;*.jpg;*.ico)|*.svg;*.png;*.jpg;*.jpeg;*.ico;*.bmp;*.gif", Multiselect = false })
                return d.ShowDialog(this) == DialogResult.OK ? d.FileNames : null;
        }

        public string AskZip(string title)
        {
            using (var d = new OpenFileDialog { Title = title, Filter = "Zip files (*.zip)|*.zip" })
                return d.ShowDialog(this) == DialogResult.OK ? d.FileName : null;
        }

        public bool? AskSaveChanges(string file)
        {
            DialogResult r = MessageBox.Show(this, "Save the changes to " + file + "?", "AtlasPlot Designer", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
            return r == DialogResult.Cancel ? (bool?)null : r == DialogResult.Yes;
        }

        public void SetTitle(string title) { if (Text != title) Text = title; }

        public void Exit() { Close(); }
    }
}
