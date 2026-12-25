// Two views made with AtlasPlot.Designer, each a .Designer.cs written by the designer and a .cs of its code: MainView, a list
// of runs, holds SettingsView, the settings of the run selected. MainView is shown in a Windows Forms window.
using System;
using System.Drawing.Imaging;
using System.Windows.Forms;
using AtlasPlot.Examples.Designer.Views;
using AtlasPlot.WinForms;

namespace AtlasPlot.Examples.Designer
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            Application.EnableVisualStyles();
            var form = new Form { Text = "Views made in AtlasPlot.Designer", Width = 800, Height = 480 };
            var control = new FigureControl { Dock = DockStyle.Fill };
            control.Figure.Padding = 0;
            control.Figure.Content = new MainView();
            form.Controls.Add(control);
            if (args.Length == 2 && args[0] == "--selftest")
            {
                // a picture of the view, for the documentation
                form.Show();
                Application.DoEvents();
                using (var picture = control.Figure.ToBitmap(control.Width, control.Height)) picture.Save(args[1], ImageFormat.Png);
                return 0;
            }
            Application.Run(form);
            return 0;
        }
    }
}
