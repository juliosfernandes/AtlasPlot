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
            if (args.Length >= 2 && args[0] == "--selftest") return SelfTest.WindowTests.Run(args[1], args.Length > 2 ? args[2] : null);
            if (args.Length >= 3 && args[0] == "--screenshots") return SelfTest.Screenshots.Run(args[1], args[2], args.Length > 3 ? args[3] : null, args.Length > 4 ? args[4] : null);
            var form = new DesignerForm();
            if (args.Length > 0 && File.Exists(args[0])) form.View.Open(args[0]);
            else if (args.Length > 0 && File.Exists(CodeBehind.DesignerPathOf(args[0]))) form.View.Open(CodeBehind.DesignerPathOf(args[0]));
            Application.Run(form);
            return 0;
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
            figure.Figure.Padding = 0;
            figure.Figure.Theme = Fluent.Theme();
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
                case Keys.Control | Keys.C: if (typing) break; View.CopySelected(); return true;
                case Keys.Control | Keys.X: if (typing) break; View.CutSelected(); return true;
                case Keys.Control | Keys.V: if (typing) break; View.PasteHere(); return true;
                case Keys.Control | Keys.D: if (typing) break; View.DuplicateSelected(); return true;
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

        public string ClipboardText
        {
            get
            {
                try { return Clipboard.ContainsText() ? Clipboard.GetText() : null; }
                catch (Exception) { return null; }
            }
            set
            {
                try { if (value != null) Clipboard.SetText(value); }
                catch (Exception) { }
            }
        }

        public string AskFile(string title, string filter)
        {
            using (var d = new OpenFileDialog { Title = title, Filter = string.IsNullOrEmpty(filter) ? "All files|*.*" : filter + "|All files|*.*" })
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

        public string AskProject()
        {
            using (var d = new OpenFileDialog { Title = "Open a project", Filter = "C# projects (*.csproj)|*.csproj" })
                return d.ShowDialog(this) == DialogResult.OK ? d.FileName : null;
        }

        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential, CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        private struct SHFILEINFO
        {
            public IntPtr hIcon;
            public int iIcon;
            public uint dwAttributes;
            [System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.ByValTStr, SizeConst = 260)] public string szDisplayName;
            [System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.ByValTStr, SizeConst = 80)] public string szTypeName;
        }

        [System.Runtime.InteropServices.DllImport("shell32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        private static extern IntPtr SHGetFileInfo(string path, uint attributes, ref SHFILEINFO info, uint size, uint flags);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool DestroyIcon(IntPtr icon);

        // the small icon Windows shows for this kind of file (by its extension: the file need not exist), or for a folder
        public AtlasPlot.Icons.IconSource ShellIcon(string path, bool folder)
        {
            const uint GetIcon = 0x100, Small = 0x1, UseAttributes = 0x10, NormalFile = 0x80, FolderAttribute = 0x10;
            var info = new SHFILEINFO();
            IntPtr found = SHGetFileInfo(folder ? "folder" : Path.GetFileName(path), folder ? FolderAttribute : NormalFile, ref info, (uint)System.Runtime.InteropServices.Marshal.SizeOf(info), GetIcon | Small | UseAttributes);
            if (found == IntPtr.Zero || info.hIcon == IntPtr.Zero) return null;
            try
            {
                using (Icon icon = (Icon)System.Drawing.Icon.FromHandle(info.hIcon).Clone())
                using (Bitmap bitmap = icon.ToBitmap())
                    return bitmap.ToIconSource();
            }
            finally { DestroyIcon(info.hIcon); }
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
