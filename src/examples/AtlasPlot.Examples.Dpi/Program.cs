// A Windows Forms window as screens of other scales show it: a ribbon (RibbonHost), a panel of controls (ControlHost),
// and a figure with 2D and 3D axes. They follow the scale of the screen the window is on (DpiScaleMode.Automatic), or the
// slider at the bottom (DpiScaleMode.Manual).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using AtlasPlot.Controls;
using AtlasPlot.WinForms;
using Button = AtlasPlot.Controls.Button;
using ComboBox = AtlasPlot.Controls.ComboBox;
using ContextMenu = AtlasPlot.Controls.ContextMenu;
using Control = System.Windows.Forms.Control;
using FigureCommand = AtlasPlot.Interactivity.FigureCommand;
using MenuItem = AtlasPlot.Controls.MenuItem;
using Orientation = AtlasPlot.Controls.Orientation;

namespace AtlasPlot.Examples.Dpi
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            // before the first window: Windows tells the program the scale of each screen, instead of stretching its windows
            try { SetProcessDpiAwarenessContext((IntPtr)(-4)); }   // per monitor, version 2
            catch (EntryPointNotFoundException) { }                // before Windows 10 1703
            Application.EnableVisualStyles();
            if (args.Length == 3 && args[0] == "--selftest")
            {
                try { return SelfTest(args[1], (FigureRendering)Enum.Parse(typeof(FigureRendering), args[2])); }
                catch (Exception ex)
                {
                    File.WriteAllText(args[1], "FAIL  " + ex);
                    return 1;
                }
            }
            Application.Run(new Window(FigureRendering.Auto));
            return 0;
        }

        private sealed class Window : Form
        {
            public readonly FigureControl View;
            public readonly RibbonHost RibbonHost = new RibbonHost();
            public readonly ControlHost Side, Bottom;
            public readonly ComboBox Pattern = new ComboBox("Solid", "Dashed", "Dotted") { SelectedIndex = 0, ToolTip = "The pattern of the line" };
            public readonly Slider Scale = new Slider("DPI scale", 75, 250, 100) { TickFrequency = 5, ValueFormat = "0' %'", Width = 400 };
            public readonly ToggleSwitch Automatic = new ToggleSwitch("Automatic", true);
            public readonly ToggleSwitch GrowWindow = new ToggleSwitch("Resize the window too");
            private SizeF size;   // the client area, before rounding
            private float scale = 1;
            private bool following;

            public Window(FigureRendering rendering)
            {
                Text = "A window at any DPI";
                ClientSize = new Size(1000, 600);

                // the figure: 2D and 3D axes side by side
                View = new FigureControl(rendering) { Dock = DockStyle.Fill, AllowPopupsOutside = true };
                GridSpec cells = View.Figure.Grid(1, 2);
                Axes2D axes = View.Figure.AddAxes2D(cells[0, 0]);
                var line = axes.Plot.Add.ScatterLine(ScottPlot.Generate.Consecutive(200), ScottPlot.Generate.Sin(200, 3));
                line.LineWidth = 2;
                axes.Plot.Title("Signal");
                axes.Plot.XLabel("Sample");
                Axes3D surface = View.Figure.AddAxes3D(cells[0, 1]);
                surface.Plot.Add.Function((x, y) => 3 * Math.Sin(x) * Math.Cos(y), -3, 3, -3, 3, 40, 40);

                // the ribbon
                RibbonTab home = RibbonHost.Ribbon.AddTab("Home");
                RibbonGroup view = home.AddGroup("View");
                view.AddLarge(new FigureCommand("Fit", () => { axes.Plot.Axes.AutoScale(); axes.Invalidate(); }));
                view.AddMedium(new FigureCommand("Zoom in", () => { axes.Plot.Axes.ZoomIn(1.25, 1.25); axes.Invalidate(); }));
                view.AddMedium(new FigureCommand("Zoom out", () => { axes.Plot.Axes.ZoomOut(1.25, 1.25); axes.Invalidate(); }));
                view.AddMedium(FigureCommand.Toggle("Grid", true, on => { axes.Plot.Grid.IsVisible = on; axes.Invalidate(); }));
                RibbonGroup width = home.AddGroup("Line");
                width.AddDropDown("Width", null, RibbonItemSize.Large,
                    new MenuItem("Thin", () => { line.LineWidth = 1; axes.Invalidate(); }),
                    new MenuItem("Medium", () => { line.LineWidth = 3; axes.Invalidate(); }),
                    new MenuItem("Thick", () => { line.LineWidth = 6; axes.Invalidate(); }));

                // the panel: it scrolls when the scale leaves it too little room
                var panel = new ScrollViewer { PreferredWidth = 210 };
                panel.Style.ShadowColor = ScottPlot.Colors.Transparent;   // flat, along the edge of the window
                Pattern.SelectionChanged += (s, e) =>
                {
                    line.LinePattern = new[] { ScottPlot.LinePattern.Solid, ScottPlot.LinePattern.Dashed, ScottPlot.LinePattern.Dotted }[Pattern.SelectedIndex];
                    axes.Invalidate();
                };
                var color = new ColorPicker(null, line.Color);
                color.ColorChanged += (s, e) => { line.Color = color.Color; axes.Invalidate(); };
                panel.Add(new TextBlock("Line"));
                panel.Add(Pattern);
                panel.Add(color);
                panel.Add(new TextBlock("Report"));
                panel.Add(new AtlasPlot.Controls.TextBox("Title"));
                panel.Add(new CalendarDatePicker(new DateTime(2026, 3, 14)));
                panel.Add(new ToggleSwitch("Include the figure", true));
                panel.Add(new Button("Create"));
                Side = new ControlHost(panel) { Dock = DockStyle.Left };

                // the mode, and the scale of the manual one
                var bar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 20, Margin = 4 };
                bar.Children.Add(Automatic);
                bar.Children.Add(Scale);
                bar.Children.Add(GrowWindow);
                Bottom = new ControlHost(bar) { Dock = DockStyle.Bottom };
                Automatic.IsCheckedChanged += (s, e) =>
                {
                    if (Automatic.IsChecked != true) { ApplyScale((float)Scale.Value / 100); return; }
                    foreach (FigureControl control in Scaled) control.DpiScaleMode = DpiScaleMode.Automatic;
                    scale = View.DpiScale;
                };
                Scale.ValueChanged += (s, e) =>
                {
                    if (following) return;
                    if (Automatic.IsChecked == true) Automatic.IsChecked = false;   // a scale by hand: the mode is manual
                    else ApplyScale((float)Scale.Value / 100);
                };
                View.DpiScaleChanged += (s, e) =>
                {
                    // the slider shows the scale of the screen
                    if (View.DpiScaleMode != DpiScaleMode.Automatic) return;
                    following = true;
                    Scale.Value = Math.Round(View.DpiScale * 100);
                    following = false;
                    scale = View.DpiScale;
                };

                Controls.Add(View);
                Controls.Add(Side);
                Controls.Add(RibbonHost);
                Controls.Add(Bottom);
            }

            // the slider's own host is always automatic, so it stays under the mouse
            private FigureControl[] Scaled { get { return new[] { View, RibbonHost, Side }; } }

            protected override void OnLoad(EventArgs e)
            {
                base.OnLoad(e);
                ClientSize = new Size((int)(ClientSize.Width * View.DpiScale), (int)(ClientSize.Height * View.DpiScale));   // the size given is at 100%
            }

            // the window came to a screen of another scale: Windows says where it should be, as large to the eye
            protected override void WndProc(ref Message m)
            {
                const int WM_DPICHANGED = 0x02E0;
                base.WndProc(ref m);
                if (m.Msg != WM_DPICHANGED) return;
                var to = (Rect)Marshal.PtrToStructure(m.LParam, typeof(Rect));
                Bounds = Rectangle.FromLTRB(to.Left, to.Top, to.Right, to.Bottom);
            }

            private struct Rect { public int Left, Top, Right, Bottom; }

            /// <summary>The scale Windows gives the window.</summary>
            public float DeviceScale { get { using (Graphics g = CreateGraphics()) return g.DpiX / 96; } }

            // by hand
            private void ApplyScale(float value)
            {
                foreach (FigureControl control in Scaled) control.DpiScale = value;
                if (GrowWindow.IsChecked == true && WindowState == FormWindowState.Normal)
                {
                    if (Size.Round(size) != ClientSize) size = ClientSize;   // resized by hand
                    size = new SizeF(size.Width * value / scale, size.Height * value / scale);
                    ClientSize = Size.Round(size);
                }
                scale = value;
            }
        }

        // the window on the screen at several scales: sizes, the mouse, what opens
        private static int SelfTest(string output, FigureRendering rendering)
        {
            var text = new StringBuilder();
            int failed = 0;
            Action<bool, string> check = (ok, what) => { text.AppendLine((ok ? "ok    " : "FAIL  ") + what); if (!ok) failed++; };
            var form = new Window(rendering) { StartPosition = FormStartPosition.Manual, Location = Screen.PrimaryScreen.WorkingArea.Location };
            form.Show();
            Pump(1000);
            check(form.View.IsOpenGL == (rendering == FigureRendering.OpenGL), "drawn with " + form.View.RendererInfo);
            check(form.View.DpiScaleMode == DpiScaleMode.Automatic && form.View.DpiScale == form.DeviceScale, "automatic at first, the scale of the screen: " + form.View.DpiScale);
            int ribbon = form.RibbonHost.Height, side = form.Side.Width, bottom = form.Bottom.Height;
            foreach (int percent in new[] { 100, 150, 200, 75 })
            {
                float scale = percent / 100f;
                form.Scale.Value = percent;
                Pump(700);
                check(Math.Abs(form.RibbonHost.Height - ribbon * scale) <= 2 && Math.Abs(form.Side.Width - side * scale) <= 2 && form.Bottom.Height == bottom,
                      percent + "%: ribbon " + form.RibbonHost.Height + ", panel " + form.Side.Width + ", slider " + form.Bottom.Height);
                Size size = form.View.Controls[0].ClientSize;
                float right = form.View.Figure.Elements.OfType<Axes3D>().First().LastRect.Right;   // the axes end 8 pixels before the figure does
                check(Math.Abs(right + 8 - size.Width / scale) <= 2 && form.View.Top == form.RibbonHost.Bottom, "the figure is laid out at 100%: " + (right + 8) + " wide for " + size);
                SaveScreen(form, Path.ChangeExtension(output, "." + percent + ".png"));

                // the mouse, at the place the scale puts the box: opens its list, and a choice in it
                form.Pattern.SelectedIndex = 0;
                Click(form.Side.Controls[0], OnScreen(form.Side, form.Pattern.LastRect));
                Pump(400);
                Form list = Popup(form);
                ContextMenu menu = form.Side.Figure.Elements.OfType<ContextMenu>().FirstOrDefault();
                check(list != null && menu != null, "a click opens the list");
                if (list == null || menu == null) continue;
                ScottPlot.PixelRect item = menu.ItemRect("Dotted");
                check(list.Height > 3 * item.Height * scale && list.Height < 3 * item.Height * scale + 90 * scale, "at the same scale: " + list.Size);
                if (percent == 150) SaveScreen(form, Path.ChangeExtension(output, ".list.png"));
                Click(list, OnScreen(form.Side, item));
                Pump(300);
                check(form.Pattern.SelectedItem == "Dotted" && Popup(form) == null, "and a click chooses: " + form.Pattern.SelectedItem);
            }

            check(form.View.DpiScaleMode == DpiScaleMode.Manual && form.Automatic.IsChecked == false, "the slider makes it manual");
            form.Automatic.IsChecked = true;
            Pump(300);
            check(form.View.DpiScaleMode == DpiScaleMode.Automatic && form.View.DpiScale == form.DeviceScale && form.RibbonHost.Height == ribbon, "the switch goes back to the screen's: " + form.View.DpiScale);

            // a control on a screen whose scale changes
            var moving = new OtherScreen { Dock = DockStyle.Bottom, Height = 60 };
            int raised = 0;
            moving.DpiScaleChanged += (s, e) => raised++;
            form.Controls.Add(moving);
            Pump(200);
            moving.Screen = 1.75f;
            Pump(200);
            check(moving.DpiScale == 1.75f && raised >= 1, "it follows a screen at 175%: " + moving.DpiScale);
            moving.DpiScale = 1.25f;
            moving.Screen = 2;
            Pump(200);
            check(moving.DpiScale == 1.25f, "manual, it stays: " + moving.DpiScale);
            moving.DpiScaleMode = DpiScaleMode.Automatic;
            check(moving.DpiScale == 2, "automatic again, the screen's at once: " + moving.DpiScale);
            form.Controls.Remove(moving);
            moving.Dispose();

            form.Scale.Value = 100;
            form.ClientSize = new Size(700, 420);   // room on the screen to grow
            form.GrowWindow.IsChecked = true;
            Size before = form.ClientSize;
            form.Scale.Value = 120;
            Pump(500);
            check(Math.Abs(form.ClientSize.Width - before.Width * 1.2) <= 2, "the window grows too: " + before + " to " + form.ClientSize);

            foreach (FigureControl control in new FigureControl[] { form.View, form.RibbonHost, form.Side, form.Bottom })
                if (control.LastRenderError != null) check(false, "a frame failed: " + control.LastRenderError);
            form.Close();
            text.AppendLine(failed == 0 ? "self test: all passed" : "self test: " + failed + " failed");
            File.WriteAllText(output, text.ToString());
            return failed == 0 ? 0 : 1;
        }

        // stands for a control whose window goes from screen to screen
        private sealed class OtherScreen : FigureControl
        {
            public float Screen = 1;

            public OtherScreen() : base(FigureRendering.Skia) { }

            protected override float GetScreenDpiScale() { return Screen; }
        }

        private static Form Popup(Form form) { return Application.OpenForms.Cast<Form>().FirstOrDefault(f => f != form && f.Visible); }

        private static Point OnScreen(FigureControl control, ScottPlot.PixelRect r)
        {
            float s = control.DpiScale;
            return control.Controls[0].PointToScreen(new Point((int)((r.Left + r.Right) / 2 * s), (int)((r.Top + r.Bottom) / 2 * s)));
        }

        private static void Click(Control window, Point screen)
        {
            Point p = window.PointToClient(screen);
            var at = (IntPtr)((p.Y << 16) | (p.X & 0xFFFF));
            PostMessage(window.Handle, 0x0200, IntPtr.Zero, at);
            PostMessage(window.Handle, 0x0201, (IntPtr)1, at);
            PostMessage(window.Handle, 0x0202, IntPtr.Zero, at);
        }

        private static void Pump(int milliseconds)
        {
            DateTime end = DateTime.Now.AddMilliseconds(milliseconds);
            while (DateTime.Now < end)
            {
                Application.DoEvents();
                Thread.Sleep(10);
            }
        }

        // BitBlt with CAPTUREBLT: the layered windows are in the picture too
        private static void SaveScreen(Form form, string path)
        {
            Rectangle r = form.Bounds;
            using (var picture = new Bitmap(r.Width, r.Height))
            {
                using (Graphics g = Graphics.FromImage(picture))
                {
                    IntPtr target = g.GetHdc();
                    IntPtr screen = GetDC(IntPtr.Zero);
                    BitBlt(target, 0, 0, r.Width, r.Height, screen, r.X, r.Y, 0x00CC0020 | 0x40000000);
                    ReleaseDC(IntPtr.Zero, screen);
                    g.ReleaseHdc(target);
                }
                picture.Save(path, System.Drawing.Imaging.ImageFormat.Png);
            }
        }

        [DllImport("user32.dll")]
        private static extern bool SetProcessDpiAwarenessContext(IntPtr context);

        [DllImport("user32.dll")]
        private static extern bool PostMessage(IntPtr window, int message, IntPtr w, IntPtr l);

        [DllImport("gdi32.dll")]
        private static extern bool BitBlt(IntPtr dest, int x, int y, int width, int height, IntPtr source, int sx, int sy, int operation);

        [DllImport("user32.dll")]
        private static extern IntPtr GetDC(IntPtr window);

        [DllImport("user32.dll")]
        private static extern int ReleaseDC(IntPtr window, IntPtr dc);
    }
}
