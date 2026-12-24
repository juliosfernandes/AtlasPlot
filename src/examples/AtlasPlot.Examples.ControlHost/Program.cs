// Controls of AtlasPlot among those of a Windows Forms window (ControlHost): each as large as it wants, in a
// TableLayoutPanel beside native labels, and their lists, calendar, colors and tooltips open past the window.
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
using Orientation = AtlasPlot.Controls.Orientation;

namespace AtlasPlot.Examples.ControlHost
{
    using ControlHost = AtlasPlot.WinForms.ControlHost;

    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            Application.EnableVisualStyles();
            var window = new Window();
            if (args.Length == 2 && args[0] == "--selftest")
            {
                try { return SelfTest(window, args[1]); }
                catch (Exception ex)
                {
                    File.WriteAllText(args[1], "FAIL  " + ex);
                    return 1;
                }
            }
            Application.Run(window);
            return 0;
        }

        private sealed class Window : Form
        {
            public readonly ComboBox Material = new ComboBox("Oak", "Maple", "Walnut", "Cherry", "Pine", "Cedar") { SelectedIndex = 0, ToolTip = "The wood of the table" };
            public readonly CalendarDatePicker Delivery = new CalendarDatePicker(new DateTime(2026, 3, 14)) { CustomDateFormatString = "yyyy-MM-dd" };
            public readonly ColorPicker Finish = new ColorPicker(null, new ScottPlot.Color(180, 120, 60));
            public readonly Button Order = new Button("Order");
            public readonly System.Windows.Forms.TextBox Notes = new System.Windows.Forms.TextBox { Dock = DockStyle.Fill };
            public readonly TableLayoutPanel Table = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Padding = new System.Windows.Forms.Padding(8) };
            public readonly ControlHost Toolbar;

            public Window()
            {
                Text = "Controls in a form";
                ClientSize = new Size(300, 340);

                // one control of AtlasPlot beside each native label
                AddRow("Material", new ControlHost(Material));
                AddRow("Delivery", new ControlHost(Delivery));
                AddRow("Finish", new ControlHost(Finish));
                AddRow("Notes", Notes);
                AddRow("", new ControlHost(Order));
                Order.Click += (s, e) => Order.Content = "Order " + Material.SelectedItem;   // the button, and its host, get wider

                // a whole toolbar in one host, docked
                var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
                buttons.Children.Add(new Button("New"));
                buttons.Children.Add(new Button("Open"));
                Toolbar = new ControlHost(buttons) { Dock = DockStyle.Top };

                Controls.Add(Table);
                Controls.Add(Toolbar);
            }

            private void AddRow(string label, Control control)
            {
                Table.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left });
                Table.Controls.Add(control);
            }

            public ControlHost HostOf(FigureElement content) { return Table.Controls.OfType<ControlHost>().First(h => h.Content == content); }
        }

        // the window on the screen: the sizes, what opens past it, the keyboard
        private static int SelfTest(Window form, string output)
        {
            var text = new StringBuilder();
            int failed = 0;
            Action<bool, string> check = (ok, what) => { text.AppendLine((ok ? "ok    " : "FAIL  ") + what); if (!ok) failed++; };
            form.StartPosition = FormStartPosition.Manual;
            Rectangle screen = Screen.PrimaryScreen.WorkingArea;
            form.Location = new Point(screen.Left + 60, screen.Top + 40);
            form.Show();
            form.Activate();
            Pump(800);
            Func<Form> popup = () => Application.OpenForms.Cast<Form>().FirstOrDefault(f => f != form && f.Visible);

            ControlHost material = form.HostOf(form.Material), order = form.HostOf(form.Order), delivery = form.HostOf(form.Delivery), finish = form.HostOf(form.Finish);
            check(material.Width >= form.Material.DesiredSize.Width && material.Width < form.Material.DesiredSize.Width + 60 && material.Height < 70, "as large as the combo box wants: " + material.Size);
            check(form.Toolbar.Width == form.ClientSize.Width && form.Toolbar.Height < 70 && form.Table.Top == form.Toolbar.Bottom, "the toolbar docked, as tall as its buttons: " + form.Toolbar.Size);
            check(PixelAt(material, new Point(1, 1)) == form.BackColor.ToArgb(), "over the color of the form");
            SaveScreen(form, Path.ChangeExtension(output, ".form.png"));

            form.Material.IsDropDownOpen = true;
            Pump(400);
            check(popup() != null && popup().Bottom > material.PointToScreen(new Point(0, material.Height)).Y + 100, "its list opens past it");
            ContextMenu menu = material.Figure.Elements.OfType<ContextMenu>().First();
            Click(popup(), OnScreen(material, menu.ItemRect("Walnut")));
            Pump(300);
            check(form.Material.SelectedItem == "Walnut" && popup() == null, "a click there chooses: " + form.Material.SelectedItem);

            form.Delivery.IsDropDownOpen = true;
            Pump(400);
            Form calendar = popup();
            check(calendar != null && calendar.Bottom > form.Bottom && screen.Contains(calendar.Bounds), "the calendar reaches past the form: " + (calendar == null ? "" : calendar.Bounds + ", the form " + form.Bounds));
            SaveScreen(form, Path.ChangeExtension(output, ".calendar.png"));
            if (calendar != null) Click(calendar, OnScreen(delivery, delivery.Figure.Elements.OfType<Calendar>().First().LastRect));
            Pump(300);
            check(!form.Delivery.IsDropDownOpen && popup() == null && form.Delivery.SelectedDate != new DateTime(2026, 3, 14), "a click on a day chooses it: " + form.Delivery.SelectedDate);

            form.Finish.Open();
            Pump(400);
            check(popup() != null && popup().Bottom > form.Bottom, "the color panel reaches past the form");
            string before = form.Finish.Color.ToHex();
            ScottPlot.PixelRect panel = finish.Figure.Elements.OfType<ColorView>().First().LastRect;
            if (popup() != null) Click(popup(), OnScreen(finish, new ScottPlot.PixelRect(panel.Left + 90, panel.Left + 100, panel.Top + 60, panel.Top + 50)));
            Pump(300);
            check(form.Finish.IsDropDownOpen && popup() != null && form.Finish.Color.ToHex() != before, "a click there chooses a color: " + form.Finish.Color.ToHex());
            SaveScreen(form, Path.ChangeExtension(output, ".color.png"));
            Click(form.Notes, form.Notes.PointToScreen(new Point(5, 5)));
            Pump(300);
            check(!form.Finish.IsDropDownOpen && popup() == null, "closed by a click on a native control");

            // a tooltip, with the real mouse on the box
            Cursor.Position = material.PointToScreen(new Point(material.Width / 2 - 4, material.Height / 2));
            Pump(100);
            Cursor.Position = material.PointToScreen(new Point(material.Width / 2, material.Height / 2 + 2));
            Pump(1300);
            check(popup() != null && !material.RectangleToScreen(material.ClientRectangle).Contains(popup().Bounds), "a tooltip opens past the control: " + material.Figure.Tooltips().ShownText);
            SaveScreen(form, Path.ChangeExtension(output, ".tooltip.png"));
            Cursor.Position = new Point(screen.Right - 5, screen.Bottom - 5);
            Pump(400);
            check(popup() == null, "and goes away with the mouse");

            Size size = order.Size;
            Click(order.Controls[0], order.PointToScreen(new Point(order.Width / 2, order.Height / 2)));
            Pump(500);
            check(order.Width > size.Width + 20 && order.Height == size.Height, "the host follows its content: " + size + " to " + order.Size);

            // Tab: through the form, in and out of the hosts
            form.ActiveControl = material;
            Pump(100);
            Tab(material);
            check(form.ActiveControl == delivery && form.Delivery.IsFocused, "Tab goes to the next host: " + Name(form));
            Tab(delivery);
            Tab(finish);
            check(form.ActiveControl == form.Notes, "and from a host to a native control: " + Name(form));
            form.ActiveControl = form.Toolbar;
            Tab(form.Toolbar);
            check(form.ActiveControl == form.Toolbar, "in a toolbar, to its next button first: " + Name(form));

            order.Enabled = false;
            check(!form.Order.IsEnabled, "a disabled host disables its control");
            order.Enabled = true;
            check(form.Order.IsEnabled, "and enables it again");

            foreach (ControlHost host in new[] { material, delivery, finish, order, form.Toolbar })
                if (host.LastRenderError != null) check(false, "a frame failed: " + host.LastRenderError);
            form.Close();
            text.AppendLine(failed == 0 ? "self test: all passed" : "self test: " + failed + " failed");
            File.WriteAllText(output, text.ToString());
            return failed == 0 ? 0 : 1;
        }

        private static string Name(Form form)
        {
            var host = form.ActiveControl as ControlHost;
            return host != null ? "the host of " + host.Content : form.ActiveControl + "";
        }

        private static void Tab(ControlHost host)
        {
            PostMessage(host.Controls[0].Handle, 0x0100, (IntPtr)Keys.Tab, IntPtr.Zero);
            Pump(150);
        }

        private static Point OnScreen(ControlHost host, ScottPlot.PixelRect r)
        {
            return host.Controls[0].PointToScreen(new Point((int)(r.Left + r.Right) / 2, (int)(r.Top + r.Bottom) / 2));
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

        private static int PixelAt(Control control, Point p)
        {
            using (Bitmap picture = Capture(new Rectangle(control.PointToScreen(p), new Size(1, 1)))) return picture.GetPixel(0, 0).ToArgb();
        }

        private static void SaveScreen(Form form, string path)
        {
            Rectangle r = Rectangle.Inflate(form.Bounds, 20, 10);
            r.Height += 260;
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
