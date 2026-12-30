using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using AtlasPlot.Animations;
using AtlasPlot.Cookbook;
using AtlasPlot.WinForms;
using FigureInspector = AtlasPlot.Controls.FigureInspector;

namespace AtlasPlot.Demo
{
    internal static class Program
    {
        /// <summary>
        /// Opens the demo window: the demo figures and every cookbook recipe, interactive, drawn with OpenGL (or Skia).
        /// <c>--bench out.txt</c> times the redraws with OpenGL and Skia on this machine (see <see cref="Bench"/>).
        /// With a file name as argument it renders the first figure to a PNG with Skia and exits instead (used by the CI
        /// to check that every assembly and the native Skia library load).
        /// </summary>
        [STAThread]
        private static int Main(string[] args)
        {
            if (args.Length > 0 && args[0] == "--smoke") return Smoke.Run(args);
            if (args.Length > 0 && args[0] == "--bench") return Bench.Run(args);
            if (args.Length > 0 && args[0] == "--native") return NativeDemo.Run(args);
            if (args.Length > 0 && args[0] == "--native-smoke") return NativeDemo.Smoke(args);
            if (args.Length > 0 && args[0] == "--native-resize-profile") return NativeDemo.ResizeProfile(args);
            if (args.Length > 0)
            {
                Recipes.All.First(r => r.Slug == "layout-insets-both-ways").CreateFigure().SavePng(args[0], 900, 650);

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

    /// <summary>
    /// The CI's check of the window: <c>--smoke out.png [Auto|OpenGL|Skia]</c> opens the demo window on the first
    /// figure (paused), waits for it to be drawn, captures the control from the screen into out.png, compares it with
    /// the figure drawn by Skia into an image of the same size, and writes the renderer, the last error and the
    /// difference to out.txt. Exit code 1 if the control failed or the capture is far from the Skia image.
    /// </summary>
    internal static partial class Smoke
    {
        public static int Run(string[] args)
        {
            string path = args.Length > 1 ? args[1] : "smoke.png";
            var rendering = args.Length > 2 ? (FigureRendering)Enum.Parse(typeof(FigureRendering), args[2]) : FigureRendering.Auto;
            Application.EnableVisualStyles();
            var form = new DemoForm(rendering, play: false);
            // all of it on the screen, or the capture has black where the window is off it
            Rectangle area = Screen.PrimaryScreen.WorkingArea;
            form.StartPosition = FormStartPosition.Manual;
            form.Bounds = new Rectangle(area.Left, area.Top, Math.Min(1000, area.Width), Math.Min(700, area.Height));
            int result = 1;
            var timer = new Timer { Interval = 3000 };
            timer.Tick += (s, e) =>
            {
                timer.Stop();
                try
                {
                    result = Check(form.View, path);
                    // opened, closed and opened again: it must work every time
                    form.OpenInspector().FindForm().Close();
                    Application.DoEvents();
                    FigureControl inspector = form.OpenInspector();
                    inspector.Refresh();
                    Application.DoEvents();
                    System.IO.File.AppendAllText(System.IO.Path.ChangeExtension(path, ".txt"),
                        "inspector: " + inspector.FrameCount + " frames, last error: " + (inspector.LastRenderError == null ? "none" : inspector.LastRenderError.ToString()) + "\r\n");
                    if (inspector.FrameCount == 0 || inspector.LastRenderError != null) result = 1;
                }
                catch (Exception ex) { System.IO.File.WriteAllText(System.IO.Path.ChangeExtension(path, ".txt"), "smoke test failed: " + ex); }
                form.Close();
            };
            form.Shown += (s, e) => timer.Start();
            Application.Run(form);
            return result;
        }

        private static int Check(FigureControl control, string path)
        {
            int w = control.ClientSize.Width, h = control.ClientSize.Height;
            control.Refresh();
            Application.DoEvents();
            using (var screen = new Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(screen))
                    g.CopyFromScreen(control.PointToScreen(Point.Empty), Point.Empty, new Size(w, h));
                screen.Save(path, System.Drawing.Imaging.ImageFormat.Png);
                double difference;
                using (SkiaSharp.SKImage image = control.Figure.GetImage(w, h))
                using (SkiaSharp.SKBitmap skia = SkiaSharp.SKBitmap.FromImage(image))
                {
                    long sum = 0;
                    for (int y = 0; y < h; y++)
                        for (int x = 0; x < w; x++)
                        {
                            System.Drawing.Color a = screen.GetPixel(x, y);
                            SkiaSharp.SKColor b = skia.GetPixel(x, y);
                            sum += Math.Abs(a.R - b.Red) + Math.Abs(a.G - b.Green) + Math.Abs(a.B - b.Blue);
                        }
                    difference = sum / (w * h * 3.0);
                }
                // a WinExe has no console: the report goes next to the capture
                System.IO.File.WriteAllText(System.IO.Path.ChangeExtension(path, ".txt"),
                    "renderer: " + control.RendererInfo + "\r\n"
                    + "last error: " + (control.LastRenderError == null ? "none" : control.LastRenderError.Message) + "\r\n"
                    + "fallback: " + (control.FallbackReason ?? "none") + "\r\n"
                    + string.Format(System.Globalization.CultureInfo.InvariantCulture,
                        "{0} x {1}, differs from the Skia image by {2:0.0} (mean per channel, 0-255)", w, h, difference) + "\r\n");
                bool fellBack = control.LastRenderError != null && !control.IsOpenGL;
                bool failed = control.LastRenderError != null && !fellBack;
                return failed || difference > 12 ? 1 : 0;
            }
        }
    }

    /// <summary>The property inspector of the demo, in a window of its own.</summary>
    internal sealed class InspectorForm : Form
    {
        public InspectorForm()
        {
            Text = "AtlasPlot · Properties";
            ShowInTaskbar = false;
            FormBorderStyle = FormBorderStyle.SizableToolWindow;
            View = new FigureControl { Dock = DockStyle.Fill };
            Controls.Add(View);
        }

        public FigureControl View { get; private set; }

        /// <summary>Shows what is in <paramref name="figure"/>.</summary>
        public void Inspect(Figure figure) { View.Figure = FigureInspector.CreateFigure(figure); }
    }

    /// <summary>The demo window: a list of figures on the left, the figure on the right, the renderer below.</summary>
    internal sealed class DemoForm : Form
    {
        private readonly ListBox list = new ListBox { Dock = DockStyle.Left, Width = 300, IntegralHeight = false };
        private readonly StatusStrip status = new StatusStrip();
        private readonly ToolStripStatusLabel renderer = new ToolStripStatusLabel { Spring = true, TextAlign = ContentAlignment.MiddleLeft };
        private readonly ToolStripDropDownButton mode = new ToolStripDropDownButton("Renderer");
        private readonly ToolStripButton properties = new ToolStripButton("⚙ Properties") { ToolTipText = "Open the property inspector" };
        private readonly TrackBar dpi = new TrackBar { Minimum = 10, Maximum = 50, Value = 20, TickFrequency = 5, AutoSize = false, Width = 140, Height = 22 };   // steps of 5%
        private readonly ToolStripStatusLabel dpiText = new ToolStripStatusLabel("DPI 100%");
        private InspectorForm inspectorForm;

        /// <summary>
        /// The property inspector, in a window of its own (not a dialog: the demo stays usable beside it). Made when
        /// first opened, and again after it was closed.
        /// </summary>
        public FigureControl OpenInspector()
        {
            if (inspectorForm == null || inspectorForm.IsDisposed)
            {
                inspectorForm = new InspectorForm();
                inspectorForm.FormClosed += (s, e) => inspectorForm = null;
                // beside the demo window, on the right, when there is room
                Rectangle screen = Screen.FromControl(this).WorkingArea;
                inspectorForm.StartPosition = FormStartPosition.Manual;
                inspectorForm.Bounds = new Rectangle(Math.Min(Right, screen.Right - 420), Top, 420, Math.Min(Height, screen.Height));
                inspectorForm.Show(this);   // owned: it stays above the demo and closes with it
            }
            else
            {
                if (inspectorForm.WindowState == FormWindowState.Minimized) inspectorForm.WindowState = FormWindowState.Normal;
                inspectorForm.Activate();
            }
            inspectorForm.Inspect(control == null ? null : control.Figure);
            return inspectorForm.View;
        }
        private FigureControl control;

        /// <summary>The control showing the figure.</summary>
        public FigureControl View { get { return control; } }
        private FigureRendering rendering;

        public DemoForm() : this(FigureRendering.Auto, true) { }

        /// <summary>The window drawing with <paramref name="rendering"/>; the first figure plays if <paramref name="play"/>.</summary>
        public DemoForm(FigureRendering rendering, bool play)
        {
            this.rendering = rendering;
            Text = "AtlasPlot Demo";
            // the file has a drawing for each size: Windows takes the small one for the window, the large for the taskbar
            using (System.IO.Stream icon = typeof(DemoForm).Assembly.GetManifestResourceStream("AtlasPlot.Demo.atlasplot.ico")) Icon = new Icon(icon);
            Width = 1300;
            Height = 850;
            StartPosition = FormStartPosition.CenterScreen;

            // first the figure with subplots and insets of every kind, playing; then every recipe
            Recipe start = Recipes.All.First(r => r.Slug == "layout-insets-both-ways");
            list.Items.Add(new Entry("Demo: subplots and insets", () => play ? Playing(start.CreateFigure()) : start.CreateFigure()));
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
            // the figure as on a screen of another scale
            dpi.ValueChanged += (s, e) =>
            {
                dpiText.Text = "DPI " + dpi.Value * 5 + "%";
                if (control != null) control.DpiScale = dpi.Value / 20f;
            };
            status.Items.Add(dpiText);
            status.Items.Add(new ToolStripControlHost(dpi));
            status.Items.Add(properties);
            status.Items.Add(mode);
            properties.Click += (s, e) => OpenInspector();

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
                control = new FigureControl(rendering) { Dock = DockStyle.Fill, DpiScale = dpi.Value / 20f };
                Controls.Add(control);
                control.BringToFront();
            }
            try { control.Figure = entry.Create(); }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, entry.Name); }
            if (inspectorForm != null)
            {
                // the open inspector follows the figure shown
                inspectorForm.Inspect(control.Figure);
            }
            UpdateStatus();
        }

        private static Figure Playing(Figure figure)
        {
            foreach (PlayerOverlay overlay in figure.Elements.OfType<PlayerOverlay>()) overlay.Player.Play();
            return figure;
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
