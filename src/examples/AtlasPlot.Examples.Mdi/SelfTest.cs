using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using AtlasPlot.Controls;
using Control = System.Windows.Forms.Control;

namespace AtlasPlot.Examples.Mdi
{
    /// <summary>The windows on the screen: their captions, borders, states and the mouse on the title bars.</summary>
    internal static class SelfTest
    {
        private static readonly StringBuilder Text = new StringBuilder();
        private static int failed;

        public static int Run(string output)
        {
            try { Check(output); }
            catch (Exception ex) { Is(false, ex.ToString()); }
            Text.AppendLine(failed == 0 ? "self test: all passed" : "self test: " + failed + " failed");
            File.WriteAllText(output, Text.ToString());
            return failed == 0 ? 0 : 1;
        }

        private static void Is(bool ok, string what)
        {
            Text.AppendLine((ok ? "ok    " : "FAIL  ") + what);
            if (!ok) failed++;
        }

        private static void Check(string output)
        {
            var main = new MainForm { StartPosition = FormStartPosition.Manual, Location = new Point(20, 20), Size = new Size(900, 600) };
            main.Show();
            Pump(1200);
            var one = (ChildForm)main.MdiChildren[0];
            var two = (ChildForm)main.MdiChildren[1];
            one.Location = new Point(10, 10);
            two.Location = new Point(200, 90);
            Pump(500);
            Save(main, output, "windows");

            // the main window
            Is(Caption(main) == 0 && main.Bar.Top == 0, "the main window: no caption above its client area (" + Caption(main) + "), the bar first in it");
            Is(main.Controls.OfType<WinForms.RibbonHost>().Single().Top == main.Bar.Height, "the ribbon added after the bar is under it");
            Is(main.Bar.TitleBar.Title == main.Text, "its title is the form's text");
            main.Text = "Renamed";
            Is(main.Bar.TitleBar.Title == "Renamed", "and follows it");
            Rectangle normal = main.Bounds;
            Rectangle area = Screen.FromControl(main).WorkingArea;
            main.Bar.TitleBar.PerformClick(TitleBarButton.Maximize);
            Pump(700);
            Rectangle client = main.RectangleToScreen(main.ClientRectangle);
            Is(main.WindowState == FormWindowState.Maximized && client == area, "maximized, it fills the working area: " + client + " of " + area);
            main.Bar.TitleBar.PerformClick(TitleBarButton.Maximize);
            Pump(700);
            Is(main.Bounds == normal, "restored where it was: " + main.Bounds + ", " + normal);

            // a child
            Is(!HasCaption(one) && Caption(one) < 12, "an MDI child: no caption, only its border (" + Caption(one) + ")");
            Is(one.Bar.Visible && one.Bar.Height == 32 && one.FormBorderStyle == FormBorderStyle.Sizable, "the bar in its place, the form still sizable");
            one.Activate();
            Pump(300);
            Is(one.Bar.TitleBar.IsActive && !two.Bar.TitleBar.IsActive, "the active child's bar says so");
            two.Activate();
            Pump(300);
            Is(!one.Bar.TitleBar.IsActive && two.Bar.TitleBar.IsActive, "and the other's when it is activated");
            normal = two.Bounds;
            two.Bar.TitleBar.PerformClick(TitleBarButton.Maximize);
            Pump(700);
            Control mdi = main.Controls.OfType<MdiClient>().Single();
            Rectangle inside = mdi.RectangleToScreen(mdi.ClientRectangle);
            client = two.RectangleToScreen(two.ClientRectangle);
            Is(two.WindowState == FormWindowState.Maximized && client == inside, "maximized, it fills the parent: " + client + " of " + inside);
            Is(two.Bar.Visible && !HasCaption(two), "with its bar, to restore it");
            Save(main, output, "maximized");
            two.Bar.TitleBar.PerformClick(TitleBarButton.Maximize);
            Pump(700);
            Is(two.Bounds == normal && !HasCaption(two), "restored where it was: " + two.Bounds + ", " + normal);
            two.Bar.TitleBar.PerformClick(TitleBarButton.Minimize);
            Pump(700);
            Rectangle small = Bounds(two);
            Is(two.WindowState == FormWindowState.Minimized && !HasCaption(two) && small.Size == SystemInformation.MinimizedWindowSize, "minimized, it is a small bar of ours: " + small);
            one.Bar.TitleBar.PerformClick(TitleBarButton.Minimize);
            Pump(500);
            inside = mdi.RectangleToScreen(mdi.ClientRectangle);
            Is(!Bounds(one).IntersectsWith(Bounds(two)) && inside.Contains(Bounds(one)) && inside.Contains(Bounds(two)), "two of them side by side in the parent: " + Bounds(one) + ", " + Bounds(two) + " in " + inside);
            Save(main, output, "minimized");
            main.Height += 40;
            Pump(500);
            inside = mdi.RectangleToScreen(mdi.ClientRectangle);
            Is(Math.Abs(Bounds(two).Bottom - inside.Bottom) < 5 && Math.Abs(Bounds(one).Bottom - inside.Bottom) < 5 && !Bounds(one).IntersectsWith(Bounds(two)), "they follow the bottom of the parent: " + Bounds(one) + ", " + Bounds(two) + " in " + inside);
            main.Height -= 40;
            Pump(500);
            small = Bounds(one);
            Drag(new Point(small.Left + 50, small.Top + 16), 30, -60);
            Is(Bounds(one).Location == new Point(small.Left + 30, small.Top - 60), "dragged: " + small + " to " + Bounds(one));
            small = Bounds(one);
            Click(new Point(small.Right - 55, small.Top + 16));
            Is(one.WindowState == FormWindowState.Normal, "its first button restores it: " + one.WindowState);
            small = Bounds(two);
            Click(new Point(small.Right - 33, small.Top + 16));
            inside = mdi.RectangleToScreen(mdi.ClientRectangle);
            client = two.RectangleToScreen(two.ClientRectangle);
            Is(two.WindowState == FormWindowState.Maximized && client == inside && !HasCaption(two), "the second maximizes it, inside the parent: " + client + " of " + inside);
            Is(two.Bar.Top == 0 && two.Bar.RectangleToScreen(two.Bar.ClientRectangle).Top == inside.Top, "its bar whole, under the ribbon");
            Save(main, output, "minimized-maximized");
            main.UseNativeBars(true);
            Pump(400);
            inside = mdi.RectangleToScreen(mdi.ClientRectangle);
            client = two.RectangleToScreen(two.ClientRectangle);
            Is(client == inside, "with Windows' title bars it fills the parent too: " + client + " of " + inside);
            main.UseNativeBars(false);
            Pump(400);
            inside = mdi.RectangleToScreen(mdi.ClientRectangle);
            client = two.RectangleToScreen(two.ClientRectangle);
            Is(client == inside, "and back: " + client);
            two.WindowState = FormWindowState.Minimized;
            Pump(500);
            main.UseNativeBars(true);
            Pump(400);
            Is(HasCaption(two) && Bounds(two).Size == SystemInformation.MinimizedWindowSize, "minimized, Windows' small bar: " + Bounds(two));
            main.UseNativeBars(false);
            Pump(400);
            Is(!HasCaption(two) && Bounds(two).Size == SystemInformation.MinimizedWindowSize, "and ours: " + Bounds(two));
            two.WindowState = FormWindowState.Normal;
            Pump(700);
            Is(two.Bounds == normal && !HasCaption(two), "restored where it was: " + two.Bounds + ", " + normal);
            two.MinimizeBox = false;
            Pump(200);
            Is(!two.Bar.TitleBar.ShowMinimize && !HasCaption(two), "a form without the minimize box has no such button");
            two.MinimizeBox = true;

            // the mouse
            Drag(two.Bar.PointToScreen(new Point(120, 16)), 40, 30);
            Is(two.Location == new Point(normal.X + 40, normal.Y + 30), "a child dragged by its bar: " + normal.Location + " to " + two.Location);
            int height = two.Height, bottom = two.Bottom;
            Drag(two.PointToScreen(new Point(200, -4)), 0, -20);
            Is(two.Height == height + 20 && two.Bottom == bottom, "and resized from its top border: " + height + " to " + two.Height);
            normal = main.Bounds;
            Drag(main.Bar.PointToScreen(new Point(300, 16)), 30, 20);
            Is(main.Location == new Point(normal.X + 30, normal.Y + 20), "the main window dragged by its bar: " + normal.Location + " to " + main.Location);
            normal = main.Bounds;
            Drag(main.Bar.PointToScreen(new Point(300, 1)), 0, 20);
            Is(main.Bottom == normal.Bottom && main.Top == normal.Top + 20, "and resized from its top edge: " + normal + " to " + main.Bounds);

            // Windows' bars, and back
            main.UseNativeBars(true);
            Pump(500);
            Is(Caption(main) > 20 && Caption(one) > 20 && HasCaption(one) && !main.Bar.Visible && !one.Bar.Visible, "Windows' title bars: " + Caption(main) + ", " + Caption(one));
            Save(main, output, "native");
            main.UseNativeBars(false);
            Pump(500);
            Is(Caption(main) == 0 && !HasCaption(one) && main.Bar.Visible && one.Bar.Visible, "and back");
            one.Controls.Remove(one.Bar);
            Pump(300);
            Is(HasCaption(one) && Caption(one) > 20, "removing the control gives the form its title bar back");

            two.Bar.TitleBar.PerformClick(TitleBarButton.Close);
            Pump(300);
            Is(main.MdiChildren.Length == 1, "the close button closes the child");
            main.Close();
        }

        private static Rectangle Bounds(Form form)
        {
            Rect r;
            GetWindowRect(form.Handle, out r);
            return Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom);
        }

        private static void Click(Point at)
        {
            SetCursorPos(at.X, at.Y);
            Pump(200);
            mouse_event(2, 0, 0, 0, IntPtr.Zero);
            Pump(100);
            mouse_event(4, 0, 0, 0, IntPtr.Zero);
            Pump(700);
        }

        // from the top of the window to its client area
        private static int Caption(Form form)
        {
            Rect r;
            GetWindowRect(form.Handle, out r);
            return form.PointToScreen(Point.Empty).Y - r.Top;
        }

        private static bool HasCaption(Form form) { return (GetWindowLong(form.Handle, -16) & 0xC00000) == 0xC00000; }

        // Windows moves a window in a loop of its own: the mouse moves in another thread
        private static void Drag(Point from, int dx, int dy)
        {
            var mouse = new Thread(() =>
            {
                SetCursorPos(from.X, from.Y);
                Thread.Sleep(200);
                mouse_event(2, 0, 0, 0, IntPtr.Zero);
                Thread.Sleep(300);
                for (int i = 1; i <= 10; i++)
                {
                    SetCursorPos(from.X + dx * i / 10, from.Y + dy * i / 10);
                    Thread.Sleep(30);
                }
                Thread.Sleep(200);
                mouse_event(4, 0, 0, 0, IntPtr.Zero);
            });
            mouse.Start();
            Pump(1700);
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

        private static void Save(Form form, string output, string name)
        {
            using (var picture = new Bitmap(form.Width, form.Height))
            {
                using (Graphics g = Graphics.FromImage(picture)) g.CopyFromScreen(form.Location, Point.Empty, form.Size);
                picture.Save(Path.ChangeExtension(output, "." + name + ".png"), ImageFormat.Png);
            }
        }

        private struct Rect { public int Left, Top, Right, Bottom; }

        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hWnd, out Rect rect);
        [DllImport("user32.dll")] private static extern int GetWindowLong(IntPtr hWnd, int index);
        [DllImport("user32.dll")] private static extern bool SetCursorPos(int x, int y);
        [DllImport("user32.dll")] private static extern void mouse_event(int flags, int dx, int dy, int data, IntPtr extra);
    }
}
