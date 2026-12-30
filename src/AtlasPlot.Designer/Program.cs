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
            // for a code editor (VS Code): no window, the frames and the input through a named pipe (Server/Channel.cs)
            if (args.Length >= 2 && args[0] == "--vscode") Environment.Exit(Server.DesignerServer.Run(args[1]));
            if (args.Length >= 2 && args[0] == "--vscode-selftest") return SelfTest.ServerTests.Run(args[1], args.Length > 2 ? args[2] : null);
            if (args.Length >= 2 && args[0] == "--selftest") return SelfTest.WindowTests.Run(args[1], args.Length > 2 ? args[2] : null);
            if (args.Length >= 4 && args[0] == "--usability") return SelfTest.Usability.Run(args[1], args[2], args[3], args.Length >= 5 ? args[4] : null);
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
        private readonly TitleBarHost bar = new TitleBarHost();   // AtlasPlot's own title bar: Windows' is white in the dark
        private readonly Timer poll = new Timer { Interval = 1000 };
        private readonly WindowsDialogs dialogs;

        public DesignerForm()
        {
            Text = "AtlasPlot Designer";
            // the file has a drawing for each size: Windows takes the small one for the window, the large for the taskbar
            using (Stream icon = typeof(DesignerForm).Assembly.GetManifestResourceStream("AtlasPlot.Designer.atlasplot.ico")) Icon = new Icon(icon);
            bar.TitleBar.Icon = AtlasPlot.Icons.IconSource.FromResource(typeof(DesignerForm).Assembly, "AtlasPlot.Designer.atlasplot-icon-16.svg");   // sharp at any DPI
            Width = 1400;
            Height = 900;
            StartPosition = FormStartPosition.CenterScreen;
            KeyPreview = true;
            dialogs = new WindowsDialogs(this);
            View = new DesignerView(this, new DesignerSettings());
            figure.Figure.Padding = 0;
            figure.Figure.Theme = Fluent.Theme();
            figure.Figure.Content = View;
            figure.Figure.Input.ContextMenuRequested += (s, e) => e.Handled = true;
            bar.TitleBar.Style = Fluent.TitleBar();
            View.LookChanged += (s, e) => { bar.TitleBar.Style = Fluent.TitleBar(); bar.Invalidate(); };
            Controls.Add(bar);      // the first: above the ribbon
            Controls.Add(figure);
            poll.Tick += (s, e) => { if (ContainsFocus) View.Poll(); };
            poll.Start();
            Activated += (s, e) => View.Poll();   // back from Visual Studio: a new build, a file changed
        }

        public DesignerView View { get; private set; }

        public FigureControl FigureControl { get { return figure; } }

        /// <summary>The title bar of the window (AtlasPlot's, in the colors of the designer).</summary>
        public TitleBarHost TitleBarHost { get { return bar; } }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!View.AskToSave()) e.Cancel = true;
            base.OnFormClosing(e);
        }

        // the shortcuts of the menu; Delete and Esc only when no text box has the keyboard
        // the shortcuts are the view's: the key is only turned into AtlasPlot's
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (View.HandleShortcut(ToKey(keyData & Keys.KeyCode), ModifiersOf(keyData))) return true;
            return base.ProcessCmdKey(ref msg, keyData);
        }

        /// <summary>The modifiers held with a key of Windows Forms.</summary>
        internal static AtlasPlot.Interactivity.KeyModifiers ModifiersOf(Keys keyData)
        {
            var m = AtlasPlot.Interactivity.KeyModifiers.None;
            if ((keyData & Keys.Control) != 0) m |= AtlasPlot.Interactivity.KeyModifiers.Control;
            if ((keyData & Keys.Shift) != 0) m |= AtlasPlot.Interactivity.KeyModifiers.Shift;
            if ((keyData & Keys.Alt) != 0) m |= AtlasPlot.Interactivity.KeyModifiers.Alt;
            return m;
        }

        /// <summary>A key of Windows Forms as AtlasPlot names it: letters and digits as Key.Character, F5 as "F5".</summary>
        internal static AtlasPlot.Interactivity.Key ToKey(Keys code)
        {
            switch (code)
            {
                case Keys.Escape: return AtlasPlot.Interactivity.Key.Escape;
                case Keys.Enter: return AtlasPlot.Interactivity.Key.Enter;
                case Keys.Space: return AtlasPlot.Interactivity.Key.Space;
                case Keys.Home: return AtlasPlot.Interactivity.Key.Home;
                case Keys.End: return AtlasPlot.Interactivity.Key.End;
                case Keys.Delete: return AtlasPlot.Interactivity.Key.Delete;
                case Keys.Back: return AtlasPlot.Interactivity.Key.Back;
                case Keys.Left: return AtlasPlot.Interactivity.Key.Left;
                case Keys.Right: return AtlasPlot.Interactivity.Key.Right;
                case Keys.Up: return AtlasPlot.Interactivity.Key.Up;
                case Keys.Down: return AtlasPlot.Interactivity.Key.Down;
            }
            if (code >= Keys.A && code <= Keys.Z) return AtlasPlot.Interactivity.Key.Character((char)('A' + (code - Keys.A)));
            if (code >= Keys.D0 && code <= Keys.D9) return AtlasPlot.Interactivity.Key.Character((char)('0' + (code - Keys.D0)));
            return new AtlasPlot.Interactivity.Key(code.ToString());
        }

        // the designer's own window: the view opens in place of the one shown
        public bool OpenView(string path) { return View.Open(path); }

        public string AskOpenFile() { return dialogs.AskOpenFile(); }

        public string ClipboardText { get { return dialogs.ClipboardText; } }

        public bool SetClipboardText(string text) { Exception error; return dialogs.SetClipboardText(text, out error); }

        public string AskFile(string title, string filter) { return dialogs.AskFile(title, filter); }

        public string AskNewFile() { return dialogs.AskNewFile(); }

        public string AskFolder(string title, string current) { return dialogs.AskFolder(title, current); }

        public string[] AskImages() { return dialogs.AskImages(); }

        public string AskProject() { return dialogs.AskProject(); }

        public AtlasPlot.Icons.IconSource ShellIcon(string path, bool folder) { return dialogs.ShellIcon(path, folder); }

        public string AskZip(string title) { return dialogs.AskZip(title); }

        public bool? AskSaveChanges(string file) { return dialogs.AskSaveChanges(file); }

        public void SetTitle(string title) { if (Text != title) Text = title; }

        public void Exit() { Close(); }

        // the designer's own window lets the view undo, redo and save
        public bool RunDocumentCommand(DocumentCommand command, int count) { return false; }
    }
}
