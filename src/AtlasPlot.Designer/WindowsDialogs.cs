using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using AtlasPlot.WinForms;

namespace AtlasPlot.Designer
{
    /// <summary>
    /// The dialogs of Windows and its clipboard, as the designer asks for them (<see cref="Ui.IDesignerWindow"/>): shared by
    /// the designer's own window and by the server a code editor talks to.
    /// </summary>
    internal sealed class WindowsDialogs
    {
        private readonly IWin32Window owner;

        /// <summary>Dialogs over <paramref name="owner"/> (null: over no window).</summary>
        public WindowsDialogs(IWin32Window owner) { this.owner = owner; }

        public string AskOpenFile()
        {
            using (var d = new OpenFileDialog { Title = "Open a view", Filter = "Views (*.Designer.cs;*.cs)|*.Designer.cs;*.cs|All files|*.*" })
                return d.ShowDialog(owner) == DialogResult.OK ? d.FileName : null;
        }

        public string ClipboardText
        {
            get
            {
                try { return Clipboard.ContainsText() ? Clipboard.GetText() : null; }
                catch (Exception) { return null; }
            }
        }

        /// <summary>
        /// Puts <paramref name="text"/> on the clipboard of Windows (tried again for about a second by Windows Forms): false,
        /// with the <paramref name="error"/>, when another program holds the clipboard all that time.
        /// </summary>
        public bool SetClipboardText(string text, out Exception error)
        {
            error = null;
            try
            {
                if (string.IsNullOrEmpty(text)) Clipboard.Clear();   // an empty value: the clipboard emptied, not "in use"
                else Clipboard.SetText(text);
                return true;
            }
            catch (Exception e) { error = e; return false; }
        }

        public string AskFile(string title, string filter)
        {
            using (var d = new OpenFileDialog { Title = title, Filter = string.IsNullOrEmpty(filter) ? "All files|*.*" : filter + "|All files|*.*" })
                return d.ShowDialog(owner) == DialogResult.OK ? d.FileName : null;
        }

        public string AskNewFile()
        {
            using (var d = new SaveFileDialog { Title = "A new view: the file of its code (MainView.cs)", Filter = "C# files (*.cs)|*.cs", FileName = "MainView.cs", OverwritePrompt = false })
                return d.ShowDialog(owner) == DialogResult.OK ? d.FileName : null;
        }

        public string AskFolder(string title, string current)
        {
            using (var d = new FolderBrowserDialog { Description = title, SelectedPath = current ?? "" })
                return d.ShowDialog(owner) == DialogResult.OK ? d.SelectedPath : null;
        }

        public string[] AskImages()
        {
            using (var d = new OpenFileDialog { Title = "An image for the icon", Filter = "Images (*.svg;*.png;*.jpg;*.ico)|*.svg;*.png;*.jpg;*.jpeg;*.ico;*.bmp;*.gif", Multiselect = false })
                return d.ShowDialog(owner) == DialogResult.OK ? d.FileNames : null;
        }

        public string AskProject()
        {
            using (var d = new OpenFileDialog { Title = "Open a project", Filter = "C# projects (*.csproj)|*.csproj" })
                return d.ShowDialog(owner) == DialogResult.OK ? d.FileName : null;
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
                return d.ShowDialog(owner) == DialogResult.OK ? d.FileName : null;
        }

        public bool? AskSaveChanges(string file)
        {
            DialogResult r = MessageBox.Show(owner, "Save the changes to " + file + "?", "AtlasPlot Designer", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
            return r == DialogResult.Cancel ? (bool?)null : r == DialogResult.Yes;
        }
    }
}
