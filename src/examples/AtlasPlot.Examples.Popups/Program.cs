// A small Windows Forms window whose figure opens its lists and menus past the window's edges, as native ones do
// (FigureControl.AllowPopupsOutside): a combo box at the bottom of the figure, and the context menu of a right click.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using AtlasPlot.WinForms;
using ComboBox = AtlasPlot.Controls.ComboBox;
using ContextMenu = AtlasPlot.Controls.ContextMenu;
using MenuItem = AtlasPlot.Controls.MenuItem;

namespace AtlasPlot.Examples.Popups
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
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
            FigureControl control;
            ComboBox colors;
            Application.Run(MakeWindow(FigureRendering.Auto, out control, out colors));
            return 0;
        }

        private static Form MakeWindow(FigureRendering rendering, out FigureControl figureControl, out ComboBox colors)
        {
            var form = new Form { Text = "Popups past the window", ClientSize = new Size(380, 220) };
            var control = new FigureControl(rendering) { Dock = DockStyle.Fill, AllowPopupsOutside = true };
            Axes2D axes = control.Figure.Add(new Axes2D(), new FigureRect(0, 0, 1, 0.8));
            var signal = axes.Plot.Add.Signal(ScottPlot.Generate.Sin(200, 3));

            // a list longer than the room under it: it opens over what is below the window
            var names = new[] { "Blue", "Orange", "Green", "Red", "Purple", "Brown", "Pink", "Gray", "Olive", "Cyan" };
            var color = new ComboBox(names);
            color.SelectionChanged += (s, e) =>
            {
                signal.Color = new ScottPlot.Palettes.Category10().GetColor(color.SelectedIndex);
                axes.Invalidate();
            };
            control.Figure.Add(color, AnchorPlacement.BottomLeft(110, 28));

            // a right click: submenus open past the right edge
            control.Figure.Input.ContextMenuRequested += (s, menu) => menu.Items.Add(
                MenuItem.Submenu("Line width", new MenuItem("Thin", () => SetWidth(axes, signal, 1)), new MenuItem("Thick", () => SetWidth(axes, signal, 4))));

            form.Controls.Add(control);
            figureControl = control;
            colors = color;
            return form;
        }

        private static void SetWidth(Axes2D axes, ScottPlot.Plottables.Signal signal, float width)
        {
            signal.LineWidth = width;
            axes.Invalidate();
        }

        // the window on the screen: where the popups are, clicks in them, what closes them
        private static int SelfTest(string output, FigureRendering rendering)
        {
            var text = new StringBuilder();
            int failed = 0;
            Action<bool, string> check = (ok, what) => { text.AppendLine((ok ? "ok    " : "FAIL  ") + what); if (!ok) failed++; };
            FigureControl control;
            ComboBox colors;
            Form form = MakeWindow(rendering, out control, out colors);
            var other = new Button { Text = "Another control", Dock = DockStyle.Top };
            form.Controls.Add(other);
            form.StartPosition = FormStartPosition.Manual;
            Rectangle screen = Screen.PrimaryScreen.WorkingArea;
            form.Location = new Point(screen.Left + 60, screen.Top + 60);
            form.Show();
            Pump(1000);
            check(control.IsOpenGL == (rendering == FigureRendering.OpenGL), "drawn with " + control.RendererInfo);
            Func<Form> popup = () => Application.OpenForms.Cast<Form>().FirstOrDefault(f => f != form && f.Visible);

            colors.IsDropDownOpen = true;
            Pump(500);
            Form list = popup();
            check(list != null, "the list of the combo box is a window of its own");
            check(list != null && list.Bottom > form.Bottom + 50 && screen.Contains(list.Bounds), "it reaches past the form, on the screen: " + (list == null ? "" : list.Bounds + ", the form " + form.Bounds));
            ContextMenu menu = OpenMenu(control);
            Point pink = OnScreen(control, menu.ItemRect("Pink"));
            check(pink.Y > form.Bottom, "Pink is below the form: " + pink);
            check(HasInk(menu, control, "Pink"), "its text is drawn there");
            SaveScreen(form, Path.ChangeExtension(output, ".list.png"));
            if (list != null) Click(list, pink);
            Pump(500);
            check(colors.SelectedItem == "Pink", "a click there chooses it: " + colors.SelectedItem);
            check(!colors.IsDropDownOpen && popup() == null, "and closes the list");

            colors.IsDropDownOpen = true;
            Pump(400);
            form.Left += 25;
            Pump(300);
            check(!colors.IsDropDownOpen && popup() == null, "closed when the form moves");

            colors.IsDropDownOpen = true;
            Pump(400);
            Click(other, other.PointToScreen(new Point(20, 10)));
            Pump(300);
            check(!colors.IsDropDownOpen && popup() == null, "closed by a click on another control");

            form.Top = screen.Bottom - form.Height;
            Pump(300);
            colors.IsDropDownOpen = true;
            Pump(500);
            list = popup();
            check(list != null && screen.Contains(list.Bounds) && list.Top < form.Top, "at the bottom of the screen it opens above: " + (list == null ? "" : list.Bounds.ToString()));
            colors.IsDropDownOpen = false;
            Pump(300);
            check(popup() == null, "closed from code");

            form.Location = new Point(screen.Left + 60, screen.Top + 60);
            Pump(300);
            Control surface = control.Controls[0];
            Point at = surface.PointToScreen(new Point(surface.Width - 30, 60));
            Post(surface, 0x0204, at);   // the right button down and up
            Post(surface, 0x0205, at);
            Pump(500);
            menu = OpenMenu(control);
            check(menu != null && popup() != null && popup().Right > form.Right, "the context menu opens past the right edge");
            if (menu != null && popup() != null)
            {
                Point submenu = OnScreen(control, menu.ItemRect("Line width"));
                Post(popup(), 0x0200, submenu);
                Pump(400);
                check(menu.ItemRect("Thick").Width > 0 && screen.Contains(OnScreen(control, menu.ItemRect("Thick"))), "and its submenu beside it");
                SaveScreen(form, Path.ChangeExtension(output, ".menu.png"));
            }

            control.AllowPopupsOutside = false;
            Pump(300);
            check(popup() == null && OpenMenu(control) == null, "turned off: closed");
            colors.IsDropDownOpen = true;
            Pump(400);
            check(colors.IsDropDownOpen && popup() == null, "then the list opens in the figure");
            check(control.LastRenderError == null, "no frame failed: " + control.LastRenderError);
            form.Close();

            text.AppendLine(failed == 0 ? "self test: all passed" : "self test: " + failed + " failed");
            File.WriteAllText(output, text.ToString());
            return failed == 0 ? 0 : 1;
        }

        private static ContextMenu OpenMenu(FigureControl control) { return control.Figure.Elements.OfType<ContextMenu>().FirstOrDefault(); }

        private static Point OnScreen(FigureControl control, ScottPlot.PixelRect r)
        {
            return control.Controls[0].PointToScreen(new Point((int)(r.Left + r.Right) / 2, (int)(r.Top + r.Bottom) / 2));
        }

        // whether the screen shows more than one color along an item of the menu
        private static bool HasInk(ContextMenu menu, FigureControl control, string item)
        {
            ScottPlot.PixelRect r = menu.ItemRect(item);
            Point corner = control.Controls[0].PointToScreen(new Point((int)r.Left, (int)r.Top));
            using (Bitmap picture = Capture(new Rectangle(corner.X, corner.Y, (int)r.Width, (int)r.Height)))
            {
                var seen = new HashSet<int>();
                for (int y = 4; y < picture.Height - 4; y++)
                    for (int x = 4; x < picture.Width - 4; x++) seen.Add(picture.GetPixel(x, y).ToArgb());
                return seen.Count > 4 && seen.Count < 400;
            }
        }

        private static void Click(Control window, Point screen)
        {
            Post(window, 0x0200, screen);
            Post(window, 0x0201, screen);
            Post(window, 0x0202, screen);
        }

        private static void Post(Control window, int message, Point screen)
        {
            Point p = window.PointToClient(screen);
            PostMessage(window.Handle, message, message == 0x0201 ? (IntPtr)1 : message == 0x0204 ? (IntPtr)2 : IntPtr.Zero, (IntPtr)((p.Y << 16) | (p.X & 0xFFFF)));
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

        private static void SaveScreen(Form form, string path)
        {
            Rectangle r = Rectangle.Inflate(form.Bounds, 60, 0);
            r.Height += 260;
            r.Width += 160;
            using (Bitmap picture = Capture(r)) picture.Save(path, System.Drawing.Imaging.ImageFormat.Png);
        }

        // BitBlt with CAPTUREBLT: the layered windows are in the picture too
        private static Bitmap Capture(Rectangle r)
        {
            var picture = new Bitmap(r.Width, r.Height);
            using (Graphics g = Graphics.FromImage(picture))
            {
                IntPtr target = g.GetHdc();
                IntPtr screen = GetDC(IntPtr.Zero);
                BitBlt(target, 0, 0, r.Width, r.Height, screen, r.X, r.Y, 0x00CC0020 | 0x40000000);
                ReleaseDC(IntPtr.Zero, screen);
                g.ReleaseHdc(target);
            }
            return picture;
        }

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
