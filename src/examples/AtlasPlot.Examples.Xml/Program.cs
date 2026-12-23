// A window whose figure is written in XML (MainWindow.axml, with a control of its own in Header.axml), compiled with
// the project: see the AtlasPlotXml items and the import of AtlasPlot.Xml.targets in the .csproj.
using System;
using System.IO;
using System.Text;
using System.Windows.Forms;
using AtlasPlot.WinForms;

namespace AtlasPlot.Examples.Xml
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            if (args.Length == 2 && args[0] == "--selftest") return SelfTest(args[1]);
            Application.EnableVisualStyles();
            var form = new Form { Text = "A figure written in XML", Width = 1000, Height = 560 };
            form.Controls.Add(new FigureControl { Dock = DockStyle.Fill, Figure = new MainWindow() });
            Application.Run(form);
            return 0;
        }

        // the page without a window: what the XML said, then a picture of it
        private static int SelfTest(string output)
        {
            var text = new StringBuilder();
            int failed = 0;
            Action<bool, string> check = (ok, what) => { text.AppendLine((ok ? "ok    " : "FAIL  ") + what); if (!ok) failed++; };
            var window = new MainWindow();
            var header = (Header)((Controls.StackPanel)((Controls.DockPanel)window.Content).Children[0]).Children[0];
            check(window.nameBox.Text == "Signal", "two-way binding shown: " + window.nameBox.Text);
            check(header.Text == "Signal: Signal", "a control of the project, with its binding: " + header.Text);
            window.nameBox.Text = "Pressure";
            check(window.Settings.Name == "Pressure", "two-way binding written: " + window.Settings.Name);
            window.amplitude.Value = 3;
            check(window.Settings.Amplitude == 3, "slider bound: " + window.Settings.Amplitude);
            window.reset.PerformClick();
            check(window.Settings.Amplitude == 1 && window.nameBox.Text == "Signal", "Click handler of the code-behind");
            string png = Path.ChangeExtension(output, ".png");
            window.SavePng(png, 900, 500);
            check(new FileInfo(png).Length > 1000, "drawn to " + png);
            text.AppendLine(failed == 0 ? "self test: all passed" : "self test: " + failed + " failed");
            File.WriteAllText(output, text.ToString());
            return failed == 0 ? 0 : 1;
        }
    }
}
