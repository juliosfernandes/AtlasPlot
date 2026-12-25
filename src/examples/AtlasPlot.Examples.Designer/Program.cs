// A view made with AtlasPlot.Designer (Views\SettingsView.Designer.cs, written by the designer, and
// Views\SettingsView.cs, the code of the view), shown in a Windows Forms window.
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
            var form = new Form { Text = "A view made in AtlasPlot.Designer", Width = 560, Height = 380 };
            var control = new FigureControl { Dock = DockStyle.Fill };
            control.Figure.Padding = 0;
            control.Figure.Content = new SettingsView();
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
