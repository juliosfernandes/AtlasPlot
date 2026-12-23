// An MDI application whose windows, the parent and its children, have AtlasPlot's title bar in place of Windows'
// (TitleBarHost), and a ribbon. "Windows' title bars" in the ribbon switches between the two.
using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using AtlasPlot.Controls;
using AtlasPlot.WinForms;
using FigureCommand = AtlasPlot.Interactivity.FigureCommand;

namespace AtlasPlot.Examples.Mdi
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            Application.EnableVisualStyles();
            if (args.Length == 2 && args[0] == "--selftest") return SelfTest.Run(args[1]);
            Application.Run(new MainForm());
            return 0;
        }
    }

    internal sealed class MainForm : Form
    {
        private bool nativeBars;

        public readonly TitleBarHost Bar = new TitleBarHost();

        public MainForm()
        {
            Text = "An MDI application";
            Size = new Size(1000, 680);
            IsMdiContainer = true;
            Bar.TitleBar.Style = TitleBarStyle.Accent();
            Controls.Add(Bar);

            var ribbon = new RibbonHost();
            RibbonTab home = ribbon.Ribbon.AddTab("Home");
            RibbonGroup windows = home.AddGroup("Windows");
            windows.AddLarge(new FigureCommand("New", () => AddChild()));
            windows.AddMedium(new FigureCommand("Cascade", () => LayoutMdi(MdiLayout.Cascade)));
            windows.AddMedium(new FigureCommand("Side by side", () => LayoutMdi(MdiLayout.TileVertical)));
            home.AddGroup("Title bars").AddMedium(FigureCommand.Toggle("Windows' title bars", false, UseNativeBars));
            Controls.Add(ribbon);   // under the title bar, which stays the first

            AddChild();
            AddChild();
        }

        public ChildForm AddChild()
        {
            var child = new ChildForm("Signal " + (MdiChildren.Length + 1)) { MdiParent = this };
            child.Bar.UseNativeTitleBar = nativeBars;
            child.Show();
            return child;
        }

        public void UseNativeBars(bool use)
        {
            nativeBars = use;
            Bar.UseNativeTitleBar = use;
            foreach (ChildForm child in MdiChildren.OfType<ChildForm>()) child.Bar.UseNativeTitleBar = use;
        }
    }

    internal sealed class ChildForm : Form
    {
        public readonly TitleBarHost Bar = new TitleBarHost();

        public ChildForm(string title)
        {
            Text = title;
            Size = new Size(460, 320);
            var figure = new FigureControl { Dock = DockStyle.Fill };
            figure.Figure.AddAxes2D().Plot.Add.Signal(ScottPlot.Generate.Sin(200, 3));
            Controls.Add(figure);
            Controls.Add(Bar);   // that is all it takes
        }
    }
}
