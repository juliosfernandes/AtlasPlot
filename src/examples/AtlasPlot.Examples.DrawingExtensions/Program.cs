// Colors, images and fonts of Windows Forms in a figure, and the figure's icons and drawings in Windows Forms controls
// (the extension methods of AtlasPlot.WinForms.DrawingExtensions).
using System;
using System.Drawing;
using System.Windows.Forms;
using AtlasPlot.Icons;
using AtlasPlot.WinForms;
using Button = AtlasPlot.Controls.Button;

namespace AtlasPlot.Examples.DrawingExtensions
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            if (args.Length == 2 && args[0] == "--selftest") return SelfTest.Run(args[1]);
            Application.EnableVisualStyles();
            Application.Run(MakeWindow());
            return 0;
        }

        internal static Form MakeWindow()
        {
            var form = new Form { Text = "System.Drawing and AtlasPlot", Width = 900, Height = 520 };
            var control = new FigureControl { Dock = DockStyle.Fill };
            Figure figure = control.Figure;

            // the colors of Windows, and the form's font, in the plot
            Axes2D axes = figure.AddAxes2D();
            figure.Background = SystemColors.Control.ToScottPlotColor();
            axes.Plot.Add.Palette = ScottPlot.Palette.FromColors(
                new[] { Color.SteelBlue, Color.DarkOrange, Color.SeaGreen }.ToScottPlotColors());
            for (int i = 0; i < 3; i++) axes.Plot.Add.Signal(ScottPlot.Generate.Sin(200, 3 - i));
            axes.Plot.Title("In the font of the form");
            axes.Plot.Axes.Title.Label.SetFont(new Font(form.Font.FontFamily, 14, FontStyle.Italic));

            // a System.Drawing image (a resource of the project, say) on a button of the figure
            figure.Add(new Button(SystemIcons.Information.ToIconSource(), "About"), new FigureRect(0.8, 0.02, 0.16, 0.08));

            // an SVG icon of AtlasPlot on a ToolStrip, and the figure as a bitmap
            IconSource camera = IconSource.FromSvg("<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 24 24'>"
                + "<path d='M3 7h4l2-3h6l2 3h4v13H3z' fill='currentColor'/><circle cx='12' cy='13' r='4' fill='white'/></svg>");
            var tools = new ToolStrip();
            tools.Items.Add("Preview", camera.ToBitmap(16, 16, SystemColors.ControlText), (s, e) =>
            {
                using (Bitmap picture = figure.ToBitmap(640, 360))
                using (var preview = new Form { Text = "Preview", ClientSize = picture.Size, BackgroundImage = picture })
                    preview.ShowDialog(form);
            });

            form.Controls.Add(control);
            form.Controls.Add(tools);
            return form;
        }
    }
}
