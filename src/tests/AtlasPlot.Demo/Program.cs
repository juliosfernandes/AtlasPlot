using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using AtlasPlot.Animations;
using AtlasPlot.Cookbook;
using AtlasPlot.WinForms;

namespace AtlasPlot.Demo
{
    internal static class Program
    {
        /// <summary>
        /// Opens the demo window: the demo figures and every cookbook recipe, interactive, drawn with OpenGL (or Skia).
        /// With a file name as argument it renders the demo figure to a PNG with Skia and exits instead (used by the CI
        /// to check that every assembly and the native Skia library load).
        /// </summary>
        [STAThread]
        private static int Main(string[] args)
        {
            if (args.Length > 0)
            {
                DemoFigures.SubplotsAndInsets().SavePng(args[0], 900, 650);

                // libs/ScottPlot loads and draws on its own too
                var plot = new ScottPlot.Plot();
                plot.Add.Signal(ScottPlot.Generate.Sin(51));
                plot.Title("ScottPlot " + typeof(ScottPlot.Plot).Assembly.GetName().Version);
                plot.SavePng(System.IO.Path.ChangeExtension(args[0], ".scottplot.png"), 640, 480);
                Console.WriteLine("SkiaSharp " + Skia.SkiaBackend.SkiaSharpVersion + ", AtlasPlot.OpenGL "
                    + typeof(OpenGL.GlFigureRenderer).Assembly.GetName().Version + ", wrote " + args[0]);
                return 0;
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new DemoForm());
            return 0;
        }
    }

    /// <summary>The figures of the demo window that are not cookbook recipes.</summary>
    internal static class DemoFigures
    {
        /// <summary>
        /// Subplots of every kind with insets both ways: a 2D signal with a 3D inset, a 3D surface with a 2D inset, and
        /// a race car lapping Interlagos with its player bar. Everything is interactive at once.
        /// </summary>
        public static Figure SubplotsAndInsets()
        {
            var figure = new Figure();
            GridSpec grid = figure.Grid(2, 2);

            Axes2D signal = figure.AddAxes2D(grid[0, 0]);
            double[] ys = SampleData.Sin(400, amplitude: 2);
            signal.Plot.Add.Signal(ys);
            signal.Plot.Title("2D signal, 3D inset");
            Axes3D sphere = figure.AddAxes3D(new InsetRect(signal, 0.58, 0.05, 0.4, 0.45));
            sphere.Plot.Add.Sphere(new Coordinates3D(0, 0, 0), 1, 32, 16).ShowEdges = false;
            sphere.Plot.Axes.Frameless();

            Axes3D surface = figure.AddAxes3D(grid[0, 1]);
            surface.Plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 40, 40).ShowEdges = false;
            surface.Plot.Title("3D surface, 2D inset");
            double[] xs = SampleData.Linspace(-3, 3, 121);
            Axes2D cut = figure.AddInset2D(surface, 0.64, 0.02, 0.34, 0.3);
            cut.Plot.Add.Scatter(xs, xs.Select(x => SampleData.Peaks(x, 0)).ToArray()).MarkerSize = 0;

            Axes3D track = figure.AddAxes3D(grid.Cell(1, 0, 1, 2));
            Animation animation = SampleAnimations.InterlagosLaps(track, RaceCircuit.Interlagos());
            var player = new AnimationPlayer(figure, animation) { Loop = true };
            figure.Add(new PlayerOverlay(player), grid.Cell(1, 0, 1, 2));
            player.Play();
            return figure;
        }
    }

    /// <summary>The demo window: a list of figures on the left, the figure on the right, the renderer below.</summary>
    internal sealed class DemoForm : Form
    {
        private readonly ListBox list = new ListBox { Dock = DockStyle.Left, Width = 300, IntegralHeight = false };
        private readonly StatusStrip status = new StatusStrip();
        private readonly ToolStripStatusLabel renderer = new ToolStripStatusLabel { Spring = true, TextAlign = ContentAlignment.MiddleLeft };
        private readonly ToolStripDropDownButton mode = new ToolStripDropDownButton("Renderer");
        private FigureControl control;
        private FigureRendering rendering = FigureRendering.Auto;

        public DemoForm()
        {
            Text = "AtlasPlot Demo";
            Width = 1300;
            Height = 850;
            StartPosition = FormStartPosition.CenterScreen;

            list.Items.Add(new Entry("Demo: subplots and insets", DemoFigures.SubplotsAndInsets));
            foreach (Recipe recipe in Recipes.All)
            {
                Recipe r = recipe;
                list.Items.Add(new Entry(r.Category.Title + " · " + r.Title, r.CreateFigure));
            }
            list.SelectedIndexChanged += (s, e) => Show((Entry)list.SelectedItem);

            foreach (FigureRendering value in new[] { FigureRendering.Auto, FigureRendering.OpenGL, FigureRendering.Skia })
            {
                FigureRendering v = value;
                mode.DropDownItems.Add(v.ToString(), null, (s, e) => { rendering = v; Show((Entry)list.SelectedItem); });
            }
            status.Items.Add(renderer);
            status.Items.Add(mode);

            Controls.Add(new Splitter { Dock = DockStyle.Left });
            Controls.Add(list);
            Controls.Add(status);
            list.SelectedIndex = 0;

            var timer = new Timer { Interval = 500 };
            timer.Tick += (s, e) => UpdateStatus();
            timer.Start();
        }

        private void Show(Entry entry)
        {
            if (entry == null) return;
            if (control == null || control.Rendering != rendering)
            {
                if (control != null) { Controls.Remove(control); control.Dispose(); }
                control = new FigureControl(rendering) { Dock = DockStyle.Fill };
                Controls.Add(control);
                control.BringToFront();
            }
            try { control.Figure = entry.Create(); }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, entry.Name); }
            UpdateStatus();
        }

        private void UpdateStatus()
        {
            if (control == null) return;
            renderer.Text = control.RendererInfo + (control.LastRenderError != null ? "  ·  " + control.LastRenderError.Message : "");
        }

        private sealed class Entry
        {
            public Entry(string name, Func<Figure> create) { Name = name; Create = create; }

            public string Name { get; private set; }
            public Func<Figure> Create { get; private set; }

            public override string ToString() { return Name; }
        }
    }
}
