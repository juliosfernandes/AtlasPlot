using System;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using AtlasPlot.Cookbook;
using AtlasPlot.Native;

namespace AtlasPlot.Demo
{
    /// <summary>
    /// A recipe in a native window (AtlasPlot.Native: Win32 alone, no Windows Forms):
    /// <c>--native [recipe-slug] [nativebar] [skia|opengl]</c> opens it, with Windows' title bar instead of the figure's
    /// and the renderer when asked, the renderer and the time of the frames in its title;
    /// <c>--native-smoke out.png [Auto|OpenGL|Skia]</c> is the CI's check of the native window.
    /// </summary>
    internal static class NativeDemo
    {
        private const string Start = "layout-insets-both-ways";

        public static int Run(string[] args)
        {
            string slug = args.Length > 1 ? args[1] : Start;
            Recipe recipe = Recipes.All.FirstOrDefault(r => r.Slug == slug) ?? Recipes.All.First(r => r.Slug == Start);
            NativeRendering rendering = args.Contains("skia") ? NativeRendering.Skia : args.Contains("opengl") ? NativeRendering.OpenGL : NativeRendering.Auto;
            var form = new FigureForm("AtlasPlot · " + recipe.Title, 1100, 760, recipe.CreateFigure(), rendering);
            if (args.Contains("nativebar")) form.UseNativeTitleBar();
            string title = "AtlasPlot · " + recipe.Title + " · " + form.RendererInfo;
            form.Text = title;
            // the time of the frames, twice a second: the slowest of the last half second and the last one
            NativeApplication.BeginInvoke(async () =>
            {
                long frames = 0;
                while (!form.IsDisposed)
                {
                    await Task.Delay(500);
                    if (form.IsDisposed) break;
                    long drawn = form.FrameCount - frames;
                    frames = form.FrameCount;
                    form.Text = title + string.Format(System.Globalization.CultureInfo.InvariantCulture, " · {0} frames/s · last {1:0.0} ms",
                        drawn * 2, form.LastFrameMilliseconds);
                }
            });
            NativeApplication.Run(form);
            return 0;
        }

        [DllImport("user32.dll")]
        private static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool IsWindowEnabled(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);

        [DllImport("user32.dll")]
        private static extern void mouse_event(uint flags, int dx, int dy, uint data, UIntPtr extra);

        [DllImport("user32.dll")]
        private static extern bool SetCursorPos(int x, int y);

        [DllImport("user32.dll")]
        private static extern bool SystemParametersInfo(uint action, uint param, ref int value, uint winIni);

        [DllImport("user32.dll", EntryPoint = "SystemParametersInfo")]
        private static extern bool SystemParametersInfoSet(uint action, uint param, IntPtr value, uint winIni);

        [DllImport("kernel32.dll")]
        private static extern IntPtr GlobalAlloc(uint flags, UIntPtr bytes);

        [DllImport("kernel32.dll")]
        private static extern IntPtr GlobalLock(IntPtr mem);

        [DllImport("kernel32.dll")]
        private static extern bool GlobalUnlock(IntPtr mem);

        // an HDROP as the Explorer makes it: DROPFILES (20 bytes, wide names) and the paths, each ending with a zero
        private static IntPtr MakeDrop(int x, int y, params string[] paths)
        {
            string names = string.Join("\0", paths) + "\0\0";
            byte[] text = System.Text.Encoding.Unicode.GetBytes(names);
            IntPtr mem = GlobalAlloc(0x42, new UIntPtr((uint)(20 + text.Length)));   // GMEM_MOVEABLE | GMEM_ZEROINIT
            IntPtr p = GlobalLock(mem);
            Marshal.WriteInt32(p, 0, 20);
            Marshal.WriteInt32(p, 4, x);
            Marshal.WriteInt32(p, 8, y);
            Marshal.WriteInt32(p, 16, 1);
            Marshal.Copy(text, 0, IntPtr.Add(p, 20), text.Length);
            GlobalUnlock(mem);
            return mem;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string className, string title);

        private static IntPtr At(int x, int y) { return new IntPtr((y << 16) | (x & 0xFFFF)); }

        /// <summary>
        /// Opens the first demo figure in a FigureForm, then, from an async method that must come back to the window's
        /// thread: moves the mouse over it and right-clicks (the figure's menu must open, Escape closes it), focuses a
        /// text field (the RichEdit editor must appear, take typed text to the field, submit it with Enter and go with
        /// Escape), captures the
        /// window from the screen into out.png and compares it with the figure drawn by Skia, and closes. The report
        /// goes to out.txt; exit code 1 when something failed.
        /// </summary>
        public static int Smoke(string[] args)
        {
            string path = args.Length > 1 ? args[1] : "native.png";
            string report = System.IO.Path.ChangeExtension(path, ".txt");
            Recipe recipe = Recipes.All.First(r => r.Slug == Start);
            var rendering = args.Length > 2 ? (NativeRendering)Enum.Parse(typeof(NativeRendering), args[2]) : NativeRendering.Auto;
            Figure figure = recipe.CreateFigure();
            var field = new Controls.TextBox("Name", "abc");
            bool submitted = false;
            field.Submitted += (s, e) => submitted = true;
            figure.Add(field, new FigureRect(0.02, 0.92, 0.25, 0.06));
            var form = new FigureForm("AtlasPlot · native smoke test", 1000, 700, figure, rendering);
            form.Icon = Icons.IconSource.FromSvg("<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 24 24'><circle cx='12' cy='12' r='10' fill='#2563eb'/></svg>");
            form.Bounds = new NativeRect(0, 0, 1000, 700);
            int result = 1;
            string text = "";
            NativeApplication.BeginInvoke(async () =>
            {
                try
                {
                    await Task.Delay(2500);
                    if (!NativeApplication.IsUiThread) throw new InvalidOperationException("await did not come back to the window's thread");
                    // as it opened, before any resize: sharp, the same as Skia's image
                    double startDifference = Compare(form, System.IO.Path.ChangeExtension(path, ".start.png"));
                    int w = form.ClientWidth, h = form.ClientHeight;
                    const uint WM_MOUSEMOVE = 0x200, WM_RBUTTONDOWN = 0x204, WM_RBUTTONUP = 0x205, WM_KEYDOWN = 0x100, WM_KEYUP = 0x101;
                    PostMessage(form.Handle, WM_MOUSEMOVE, IntPtr.Zero, At(w / 2, h / 2));
                    PostMessage(form.Handle, WM_RBUTTONDOWN, new IntPtr(2), At(w / 2, h / 2));
                    PostMessage(form.Handle, WM_RBUTTONUP, IntPtr.Zero, At(w / 2, h / 2));
                    await Task.Delay(300);
                    bool menu = form.Figure.Elements.OfType<Controls.ContextMenu>().Any();
                    PostMessage(form.Handle, WM_KEYDOWN, new IntPtr(0x1B), IntPtr.Zero);
                    PostMessage(form.Handle, WM_KEYUP, new IntPtr(0x1B), IntPtr.Zero);
                    PostMessage(form.Handle, 0x2A3, IntPtr.Zero, IntPtr.Zero);   // WM_MOUSELEAVE
                    await Task.Delay(500);
                    bool menuClosed = !form.Figure.Elements.OfType<Controls.ContextMenu>().Any();

                    // the text editor: focused from code, typed into, submitted
                    field.Focus();
                    await Task.Delay(300);
                    IntPtr edit = FindWindowEx(form.Handle, IntPtr.Zero, "RICHEDIT50W", null);
                    if (edit != IntPtr.Zero)
                    {
                        const uint EM_SETSEL = 0xB1, WM_CHAR = 0x102;
                        PostMessage(edit, EM_SETSEL, new IntPtr(3), new IntPtr(3));
                        foreach (char c in "-déf") PostMessage(edit, WM_CHAR, new IntPtr(c), IntPtr.Zero);
                        await Task.Delay(200);
                    }
                    string typed = field.Text;
                    if (edit != IntPtr.Zero) PostMessage(edit, WM_KEYDOWN, new IntPtr(0x0D), IntPtr.Zero);   // Enter submits, the editing goes on
                    await Task.Delay(200);
                    if (edit != IntPtr.Zero) PostMessage(edit, WM_KEYDOWN, new IntPtr(0x1B), IntPtr.Zero);   // Escape ends it
                    await Task.Delay(300);
                    bool editorGone = FindWindowEx(form.Handle, IntPtr.Zero, "RICHEDIT50W", null) == IntPtr.Zero;

                    // a modal window over the figure: it answers OK, and the figure's window takes input again
                    var dialog = new NativeForm("Dialog", 320, 200);
                    NativeApplication.BeginInvoke(async () => { await Task.Delay(300); dialog.DialogResult = NativeDialogResult.OK; });
                    NativeDialogResult answer = dialog.ShowDialog(form);
                    bool ownerEnabled = IsWindowEnabled(form.Handle);

                    // files dropped from the Explorer
                    string[] dropped = null;
                    form.AllowFileDrop = true;
                    form.FilesDropped += (s, e) => dropped = e.Paths;
                    PostMessage(form.Handle, 0x233, MakeDrop(100, 100, @"C:\data\readings.csv", @"C:\data\part.stl"), IntPtr.Zero);   // WM_DROPFILES
                    await Task.Delay(200);
                    bool dropOk = dropped != null && dropped.Length == 2 && dropped[1] == @"C:\data\part.stl";

                    // an image copied, then Ctrl+V pressed on the keyboard
                    int pastedWidth = 0;
                    form.Pasted += (s, e) => { if (e.Image != null) pastedWidth = e.Image.Width; };
                    using (SkiaSharp.SKImage copied = form.Figure.GetImage(123, 45)) NativeDialogs.CopyImage(form, copied);
                    form.Activate();
                    keybd_event(0x11, 0, 0, UIntPtr.Zero);
                    keybd_event(0x56, 0, 0, UIntPtr.Zero);
                    keybd_event(0x56, 0, 2, UIntPtr.Zero);
                    keybd_event(0x11, 0, 2, UIntPtr.Zero);
                    await Task.Delay(400);

                    // drawn smaller and stretched (as MaxLayerScale does on a 4K screen), and vsync on and off
                    long framesBefore = form.FrameCount;
                    form.MaxLayerScale = 0.5f;
                    form.VSync = true;
                    form.Redraw();
                    await Task.Delay(300);
                    bool stretchedOk = form.FrameCount > framesBefore && form.LastRenderError == null;
                    form.VSync = false;
                    form.MaxLayerScale = 2;
                    form.Redraw();
                    await Task.Delay(200);
                    // a border dragged with the mouse: Windows' sizing loop; the window must paint as it goes
                    // (with "show window contents while dragging", which a server may have off: then Windows draws an
                    // outline and sizes the window once at the end)
                    int fullDrag = 0;
                    SystemParametersInfo(0x26, 0, ref fullDrag, 0);   // SPI_GETDRAGFULLWINDOWS
                    if (fullDrag == 0) SystemParametersInfoSet(0x25, 1, IntPtr.Zero, 0);   // SPI_SETDRAGFULLWINDOWS, for this session
                    int sizes = 0;
                    EventHandler countSizes = (s, e) => sizes++;
                    form.Resize += countSizes;
                    NativeRect before = form.Bounds;
                    long framesAtStart = form.FrameCount;
                    var clock = System.Diagnostics.Stopwatch.StartNew();
                    int cx = before.X + before.Width - 3, cy = before.Y + before.Height - 3;   // the bottom right corner
                    SetCursorPos(cx, cy);
                    await Task.Delay(100);
                    mouse_event(0x2, 0, 0, 0, UIntPtr.Zero);   // left down: Windows starts sizing
                    for (int i = 1; i <= 40; i++)
                    {
                        SetCursorPos(cx - 6 * i, cy - 4 * i);
                        mouse_event(0x1, 0, 0, 0, UIntPtr.Zero);   // a move
                        await Task.Delay(25);
                    }
                    mouse_event(0x4, 0, 0, 0, UIntPtr.Zero);   // left up
                    await Task.Delay(300);
                    long resizeFrames = form.FrameCount - framesAtStart;
                    double frameMs = form.LastFrameMilliseconds;
                    form.Resize -= countSizes;
                    NativeRect after = form.Bounds;
                    double resizeSeconds = clock.Elapsed.TotalSeconds;
                    bool resized = after.Width < before.Width - 100;
                    form.Bounds = before;
                    await Task.Delay(500);

                    // a translucent background over a red window: the screen must show through (blue at half over red:
                    // purple), with Skia and OpenGL; and the shadow outside the border (shown only where Windows' effects are on)
                    // (inside a 1024 × 768 screen, the CI's)
                    // behind: a Windows Forms window whose background image is red (the native window sees any window)
                    var image = new Bitmap(64, 64);
                    using (Graphics g = Graphics.FromImage(image)) g.Clear(Color.FromArgb(220, 30, 30));
                    var back = new System.Windows.Forms.Form
                    {
                        Text = "behind (Windows Forms)", BackgroundImage = image, BackgroundImageLayout = System.Windows.Forms.ImageLayout.Tile,
                        StartPosition = System.Windows.Forms.FormStartPosition.Manual, Bounds = new Rectangle(0, 0, 1000, 740),
                    };
                    back.Show();
                    form.Bounds = new NativeRect(80, 80, 700, 480);
                    form.Activate();
                    Figure original = form.Figure;
                    form.Figure = new Figure { Background = new ScottPlot.Color(30, 30, 220, 128) };
                    await Task.Delay(800);
                    NativeRect at = form.PointToScreen(form.ClientWidth / 2, form.ClientHeight / 2);
                    Color through = ScreenPixel(at.X, at.Y);
                    NativeRect outer = form.Bounds;
                    Color shadowPixel = ScreenPixel(outer.X + outer.Width + 3, outer.Y + outer.Height / 2);
                    bool translucentOk = form.IsTranslucent && through.R > 80 && through.R < 180 && through.G < 80 && through.B > 70 && through.B < 180;

                    // the same with an axes on the right half, after a pan inside it and after the window is moved by its
                    // title bar, both with the mouse: the left half (the figure's background) must still show the red window
                    Figure translucent = form.Figure;
                    Axes2D panned = translucent.AddAxes2D(new FigureRect(0.5, 0.1, 0.45, 0.8));
                    panned.Plot.Add.Signal(ScottPlot.Generate.Sin(100));
                    form.Redraw();
                    await Task.Delay(500);
                    Func<Color> left = () => { NativeRect p = form.PointToScreen(form.ClientWidth / 5, form.ClientHeight / 2); return ScreenPixel(p.X, p.Y); };
                    Func<Color, bool> purple = c => c.R > 80 && c.R < 180 && c.G < 80 && c.B > 70 && c.B < 180;
                    Color beforePan = left();
                    NativeRect a0 = form.PointToScreen((int)(form.ClientWidth * 0.72), form.ClientHeight / 2);
                    await Drag(a0.X, a0.Y, a0.X - 120, a0.Y + 40);
                    await Task.Delay(400);
                    Color afterPan = left();
                    NativeRect bar = form.PointToScreen(form.ClientWidth / 3, 12);   // the figure's title bar
                    await Drag(bar.X, bar.Y, bar.X + 60, bar.Y + 30);
                    await Task.Delay(400);
                    Color afterMove = left();
                    bool interactionOk = purple(beforePan) && purple(afterPan) && purple(afterMove);
                    form.Figure = original;
                    back.Close();
                    image.Dispose();
                    form.Bounds = new NativeRect(0, 0, 1000, 700);
                    await Task.Delay(600);

                    double difference = Compare(form, path);
                    text = "renderer: " + form.RendererInfo + "\r\n"
                        + "fallback: " + (form.FallbackReason ?? "none") + "\r\n"
                        + "frames: " + form.FrameCount + "\r\n"
                        + "last error: " + (form.LastRenderError == null ? "none" : form.LastRenderError.Message) + "\r\n"
                        + "context menu opened: " + menu + ", closed by Escape: " + menuClosed + "\r\n"
                        + "modal dialog: " + answer + ", owner enabled after: " + ownerEnabled + "\r\n"
                        + "DPI scale: " + form.DpiScale + "\r\n"
                        + string.Format(System.Globalization.CultureInfo.InvariantCulture, "as opened: differs from the Skia image by {0:0.0}", startDifference) + "\r\n"
                        + string.Format(System.Globalization.CultureInfo.InvariantCulture, "resize by the mouse: {0} -> {1} wide, {5} sizes, {2} frames in {3:0.0} s{4} (full window drag was {6})",
                            before.Width, after.Width, resizeFrames, resizeSeconds, resized ? "" : " (NOT resized)", sizes, fullDrag != 0 ? "on" : "off") + string.Format(System.Globalization.CultureInfo.InvariantCulture, ", the last frame {0:0.0} ms", frameMs) + "\r\n"
                        + "translucent background over red: " + through + (translucentOk ? "" : " (NOT see-through)") + "\r\n"
                        + "translucent, left half: before " + beforePan + ", after a pan " + afterPan + ", after moving the window " + afterMove
                            + (interactionOk ? "" : " (NOT see-through)") + "\r\n"
                        + "just outside the border (shadow over red): " + shadowPixel + "\r\n"
                        + "files dropped: " + (dropped == null ? "none" : string.Join(", ", dropped)) + "\r\n"
                        + "pasted image width: " + pastedWidth + " (123 expected)\r\n"
                        + "drawn at half size and stretched, vsync on: " + (stretchedOk ? "ok" : "FAILED") + "\r\n"
                        + "text editor: " + (edit != IntPtr.Zero ? "shown" : "NOT shown") + ", field after typing: \"" + typed + "\", submitted by Enter: " + submitted + ", gone after Escape: " + editorGone + "\r\n"
                        + string.Format(System.Globalization.CultureInfo.InvariantCulture,
                            "{0} x {1}, differs from the Skia image by {2:0.0} (mean per channel, 0-255)", w, h, difference) + "\r\n";
                    bool fellBack = rendering == NativeRendering.OpenGL && !form.IsOpenGL;
                    result = form.FrameCount > 0 && form.LastRenderError == null && !fellBack && menu && menuClosed
                        && edit != IntPtr.Zero && typed == "abc-déf" && submitted && editorGone && answer == NativeDialogResult.OK && ownerEnabled && dropOk && pastedWidth == 123 && stretchedOk && resized && resizeFrames >= 15 && startDifference <= 12 && translucentOk && interactionOk && difference <= 12 ? 0 : 1;
                }
                catch (Exception ex) { text += "smoke test failed: " + ex; }
                System.IO.File.WriteAllText(report, text);
                form.Close();
            });
            NativeApplication.Run(form);
            return result;
        }

        /// <summary>
        /// Where a resize's time goes: a 2D and a 3D recipe, with Skia and with OpenGL, each window's corner dragged fast
        /// with the real mouse (300 steps back and forth, 8 ms apart, after a pause), with the window's stats, the garbage collections and
        /// the time Windows took outside the window's own work. The report goes to out.txt.
        /// </summary>
        public static int ResizeProfile(string[] args)
        {
            string report = args.Length > 1 ? args[1] : "resize-profile.txt";
            var text = new System.Text.StringBuilder();
            int full = 0;
            SystemParametersInfo(0x26, 0, ref full, 0);
            if (full == 0) SystemParametersInfoSet(0x25, 1, IntPtr.Zero, 0);   // show window contents while dragging
            NativeApplication.BeginInvoke(async () =>
            {
                try
                {
                    foreach (string slug in new[] { Start, "3d-surfaces-jet-with-edges" })
                        foreach (NativeRendering rendering in new[] { NativeRendering.Skia, NativeRendering.OpenGL })
                        {
                            Recipe recipe = Recipes.All.First(r => r.Slug == slug);
                            var form = new FigureForm(slug, 900, 640, recipe.CreateFigure(), rendering);
                            form.Bounds = new NativeRect(0, 0, 900, 640);
                            form.Show();
                            await Task.Delay(1500);
                            form.Stats.Reset();
                            int g0 = GC.CollectionCount(0), g1 = GC.CollectionCount(1), g2 = GC.CollectionCount(2);
                            long managedBefore = GC.GetTotalMemory(false);
                            long privateBefore = System.Diagnostics.Process.GetCurrentProcess().PrivateMemorySize64;
                            var clock = System.Diagnostics.Stopwatch.StartNew();
                            int cx = 900 - 3, cy = 640 - 3;
                            SetCursorPos(cx, cy);
                            mouse_event(0x1, 0, 0, 0, UIntPtr.Zero);
                            await Task.Delay(150);
                            mouse_event(0x2, 0, 0, 0, UIntPtr.Zero);
                            // a long drag, back and forth: does it slow down as it goes?
                            for (int i = 1; i <= 300; i++)
                            {
                                int k = (i / 60) % 2 == 0 ? i % 60 : 60 - i % 60;
                                SetCursorPos(cx - 5 * k, cy - 3 * k);
                                mouse_event(0x1, 0, 0, 0, UIntPtr.Zero);
                                await Task.Delay(8);
                            }
                            mouse_event(0x4, 0, 0, 0, UIntPtr.Zero);
                            double wall = clock.Elapsed.TotalMilliseconds;
                            await Task.Delay(300);
                            NativeFrameStats st = form.Stats;
                            var times = st.FrameTimes;
                            Func<int, int, string> mean = (from, count) =>
                            {
                                var part = times.Skip(from).Take(count).ToList();
                                return part.Count == 0 ? "-" : string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0:0.0}/{1:0.0}", part.Average(), part.Max());
                            };
                            int n = times.Count, tenth = Math.Max(1, n / 10);
                            string trend = string.Format(System.Globalization.CultureInfo.InvariantCulture,
                                "frame ms (mean/max) first tenth {0}, middle {1}, last tenth {2}; managed memory {3:0.0} -> {4:0.0} MB, private {5:0} -> {6:0} MB",
                                mean(0, tenth), mean(n / 2 - tenth / 2, tenth), mean(n - tenth, tenth),
                                managedBefore / 1048576.0, GC.GetTotalMemory(false) / 1048576.0,
                                privateBefore / 1048576.0, System.Diagnostics.Process.GetCurrentProcess().PrivateMemorySize64 / 1048576.0);
                            double own = st.ResizeMs + st.PrepareMs + st.DrawMs + st.PresentMs;
                            text.AppendLine(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                                "{0} · {1}: {2:0} ms for the drag; {3}; the window's own work {4:0} ms, the rest (Windows, the waits) {5:0} ms; GC {6}/{7}/{8}",
                                slug, form.RendererInfo, wall, st, own, wall - own,
                                GC.CollectionCount(0) - g0, GC.CollectionCount(1) - g1, GC.CollectionCount(2) - g2));
                            text.AppendLine("    " + trend);
                            form.Close();
                            await Task.Delay(300);
                        }
                }
                catch (Exception ex) { text.AppendLine("profile failed: " + ex); }
                System.IO.File.WriteAllText(report, text.ToString());
                NativeApplication.Exit();
            });
            NativeApplication.Run();
            return 0;
        }

        // a left drag with the real mouse, in steps
        private static async Task Drag(int x0, int y0, int x1, int y1)
        {
            SetCursorPos(x0, y0);
            mouse_event(0x1, 0, 0, 0, UIntPtr.Zero);
            await Task.Delay(100);
            mouse_event(0x2, 0, 0, 0, UIntPtr.Zero);
            for (int i = 1; i <= 15; i++)
            {
                SetCursorPos(x0 + (x1 - x0) * i / 15, y0 + (y1 - y0) * i / 15);
                mouse_event(0x1, 0, 0, 0, UIntPtr.Zero);
                await Task.Delay(30);
            }
            mouse_event(0x4, 0, 0, 0, UIntPtr.Zero);
        }

        private static Color ScreenPixel(int x, int y)
        {
            using (var bitmap = new Bitmap(1, 1, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(bitmap)) g.CopyFromScreen(new Point(x, y), Point.Empty, new Size(1, 1));
                return bitmap.GetPixel(0, 0);
            }
        }

        private static double Compare(FigureForm form, string path)
        {
            int w = form.ClientWidth, h = form.ClientHeight;
            NativeRect origin = form.PointToScreen(0, 0);
            using (var screen = new Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(screen))
                    g.CopyFromScreen(new Point(origin.X, origin.Y), Point.Empty, new Size(w, h));
                screen.Save(path, System.Drawing.Imaging.ImageFormat.Png);
                using (SkiaSharp.SKImage image = form.Figure.GetImage(w, h))
                using (SkiaSharp.SKBitmap skia = SkiaSharp.SKBitmap.FromImage(image))
                {
                    long sum = 0;
                    for (int y = 0; y < h; y++)
                        for (int x = 0; x < w; x++)
                        {
                            Color a = screen.GetPixel(x, y);
                            SkiaSharp.SKColor b = skia.GetPixel(x, y);
                            sum += Math.Abs(a.R - b.Red) + Math.Abs(a.G - b.Green) + Math.Abs(a.B - b.Blue);
                        }
                    return sum / (w * h * 3.0);
                }
            }
        }
    }
}
