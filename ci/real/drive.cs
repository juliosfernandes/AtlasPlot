// real input and screen captures for the extension's test with a person's keyboard and mouse
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

static class Drive
{
    [StructLayout(LayoutKind.Sequential)] struct MOUSEINPUT { public int dx, dy; public uint mouseData, dwFlags, time; public IntPtr dwExtraInfo; }
    [StructLayout(LayoutKind.Sequential)] struct KEYBDINPUT { public ushort wVk, wScan; public uint dwFlags, time; public IntPtr dwExtraInfo; }
    [StructLayout(LayoutKind.Explicit)] struct INPUTUNION { [FieldOffset(0)] public MOUSEINPUT mi; [FieldOffset(0)] public KEYBDINPUT ki; }
    [StructLayout(LayoutKind.Sequential)] struct INPUT { public uint type; public INPUTUNION u; }
    [StructLayout(LayoutKind.Sequential)] struct RECT { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll", SetLastError = true)] static extern uint SendInput(uint n, INPUT[] inputs, int size);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int cmd);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int hh, uint flags);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] static extern bool AttachThreadInput(uint a, uint b, bool attach);
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr LoadKeyboardLayout(string id, uint flags);
    [DllImport("user32.dll")] static extern IntPtr GetKeyboardLayout(uint thread);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, uint msg, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern int GetSystemMetrics(int i);
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc f, IntPtr l);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    delegate bool EnumProc(IntPtr h, IntPtr l);
    [DllImport("user32.dll")] static extern IntPtr GetDesktopWindow();
    [DllImport("user32.dll")] static extern IntPtr OpenInputDesktop(uint flags, bool inherit, uint access);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct DEVMODE
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmDeviceName;
        public short dmSpecVersion, dmDriverVersion, dmSize, dmDriverExtra; public int dmFields;
        public int dmPositionX, dmPositionY, dmDisplayOrientation, dmDisplayFixedOutput;
        public short dmColor, dmDuplex, dmYResolution, dmTTOption, dmCollate;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmFormName;
        public short dmLogPixels; public int dmBitsPerPel, dmPelsWidth, dmPelsHeight, dmDisplayFlags, dmDisplayFrequency;
        public int dmICMMethod, dmICMIntent, dmMediaType, dmDitherType, dmReserved1, dmReserved2, dmPanningWidth, dmPanningHeight;
    }
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int ChangeDisplaySettings(ref DEVMODE m, int flags);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplaySettings(string dev, int mode, ref DEVMODE m);
    [DllImport("user32.dll")] static extern int ToUnicodeEx(uint vk, uint scan, byte[] state, StringBuilder buf, int n, uint flags, IntPtr hkl);
    [DllImport("user32.dll")] static extern uint MapVirtualKeyEx(uint code, uint type, IntPtr hkl);

    [DllImport("kernel32.dll")] static extern void GetSystemTimePreciseAsFileTime(out long t);
    [DllImport("winmm.dll")] static extern uint timeBeginPeriod(uint p);
    static double Epoch() { long t; GetSystemTimePreciseAsFileTime(out t); return (t - 116444736000000000L) / 10000.0; }
    static IntPtr FindTitled(string part)
    {
        IntPtr found = IntPtr.Zero;
        EnumWindows((h, l) => { if (found == IntPtr.Zero && Title(h).IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0 && !Proc(h).StartsWith("Code#")) found = h; return true; }, IntPtr.Zero);
        return found;
    }

    // the bytes of a region, as fast as GDI gives them
    static byte[] Bytes(Rectangle r, out int stride)
    {
        using (Bitmap b = Grab(r))
        {
            var d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb);
            stride = d.Stride; var bytes = new byte[d.Stride * b.Height]; Marshal.Copy(d.Scan0, bytes, 0, bytes.Length); b.UnlockBits(d);
            return bytes;
        }
    }
    static long HashOf(byte[] bytes) { long h = 1469598103934665603; foreach (byte x in bytes) h = (h ^ x) * 1099511628211; return h; }
    // where the pixels of a color are (within tol): their centre and how many
    static double[] Centre(byte[] bytes, int stride, int w, int h, int[] c, int tol)
    {
        double sx = 0, sy = 0; int n = 0;
        for (int y = 0; y < h; y++) { int row = y * stride; for (int x = 0; x < w; x++) { int i = row + x * 3; if (Math.Abs(bytes[i + 2] - c[0]) <= tol && Math.Abs(bytes[i + 1] - c[1]) <= tol && Math.Abs(bytes[i] - c[2]) <= tol) { sx += x; sy += y; n++; } } }
        return n == 0 ? new double[] { double.NaN, double.NaN, 0 } : new double[] { sx / n, sy / n, n };
    }
    static void Wait(Stopwatch w, double ms) { while (w.Elapsed.TotalMilliseconds < ms) { if (ms - w.Elapsed.TotalMilliseconds > 2) Thread.Sleep(1); else Thread.SpinWait(50); } }

    static string Title(IntPtr h) { var s = new StringBuilder(512); GetWindowText(h, s, 512); return s.ToString(); }
    static string Class(IntPtr h) { var s = new StringBuilder(256); GetClassName(h, s, 256); return s.ToString(); }
    static string Proc(IntPtr h) { uint pid; GetWindowThreadProcessId(h, out pid); try { return Process.GetProcessById((int)pid).ProcessName + "#" + pid; } catch { return "?#" + pid; } }

    static IntPtr Code()
    {
        IntPtr found = IntPtr.Zero; int best = 0;
        EnumWindows((h, l) =>
        {
            if (!IsWindowVisible(h)) return true;
            string t = Title(h);
            if (Proc(h).StartsWith("Code#") && t.Length > 0) { RECT r; GetWindowRect(h, out r); int a = (r.Right - r.Left) * (r.Bottom - r.Top); if (a > best) { best = a; found = h; } }
            return true;
        }, IntPtr.Zero);
        return found;
    }

    static void Front(IntPtr h)
    {
        uint pid; uint target = GetWindowThreadProcessId(h, out pid), fg = GetWindowThreadProcessId(GetForegroundWindow(), out pid), me = GetCurrentThreadId();
        Key(0x38, false, false); Key(0x38, false, true);   // an Alt pressed: the foreground may be changed
        AttachThreadInput(me, fg, true); AttachThreadInput(me, target, true);
        ShowWindow(h, 9); SetForegroundWindow(h);
        AttachThreadInput(me, fg, false); AttachThreadInput(me, target, false);
        Thread.Sleep(300);
    }

    static void Send(INPUT i) { var a = new[] { i }; if (SendInput(1, a, Marshal.SizeOf(typeof(INPUT))) != 1) Console.WriteLine("SendInput failed: " + Marshal.GetLastWin32Error()); }

    static void Key(ushort scan, bool extended, bool up)
    {
        var i = new INPUT { type = 1 };
        i.u.ki = new KEYBDINPUT { wScan = scan, dwFlags = 0x0008 | (extended ? 0x0001u : 0) | (up ? 0x0002u : 0) };
        Send(i);
    }

    static void Mouse(int x, int y, uint flags)
    {
        int w = GetSystemMetrics(0), h = GetSystemMetrics(1);
        var i = new INPUT { type = 0 };
        i.u.mi = new MOUSEINPUT { dx = (int)Math.Round(x * 65535.0 / (w - 1)), dy = (int)Math.Round(y * 65535.0 / (h - 1)), dwFlags = 0x0001 | 0x8000 | flags };
        Send(i);
    }

    // "d1D t25 u1D dE038": down, tap, up of scan codes in hex, E for the extended ones; "w100" waits 100 ms
    static void Keys(string spec)
    {
        foreach (string t in spec.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
        {
            if (t[0] == 'w') { Thread.Sleep(int.Parse(t.Substring(1))); continue; }
            bool ext = t.Length > 1 && t[1] == 'E';
            ushort sc = Convert.ToUInt16(t.Substring(ext ? 2 : 1), 16);
            if (t[0] == 'd' || t[0] == 't') { Key(sc, ext, false); Thread.Sleep(25); }
            if (t[0] == 'u' || t[0] == 't') { Key(sc, ext, true); Thread.Sleep(25); }
        }
    }

    static Bitmap Grab(Rectangle r) { var b = new Bitmap(r.Width, r.Height, PixelFormat.Format24bppRgb); using (var g = Graphics.FromImage(b)) g.CopyFromScreen(r.Left, r.Top, 0, 0, r.Size); return b; }
    static Rectangle Screen() { return new Rectangle(0, 0, GetSystemMetrics(0), GetSystemMetrics(1)); }

    static long Hash(Bitmap b)
    {
        var d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb);
        var bytes = new byte[d.Stride * b.Height]; Marshal.Copy(d.Scan0, bytes, 0, bytes.Length); b.UnlockBits(d);
        long h = 1469598103934665603; foreach (byte x in bytes) h = (h ^ x) * 1099511628211; return h;
    }

    static long Light(Bitmap b)
    {
        long n = 0;
        for (int y = 0; y < b.Height; y++) for (int x = 0; x < b.Width; x++) { Color c = b.GetPixel(x, y); n += c.R + c.G + c.B; }
        return n;
    }

    static void B64(string file, int width)
    {
        using (var src = new Bitmap(file))
        {
            int w = Math.Min(width, src.Width), h = src.Height * w / src.Width;
            using (var b = new Bitmap(src, w, h)) using (var ms = new MemoryStream())
            {
                var enc = ImageCodecInfo.GetImageEncoders().First(e => e.MimeType == "image/jpeg");
                var ps = new EncoderParameters(1); ps.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 70L);
                b.Save(ms, enc, ps);
                Console.WriteLine("B64BEGIN " + Path.GetFileName(file));
                string s = Convert.ToBase64String(ms.ToArray());
                for (int i = 0; i < s.Length; i += 4000) Console.WriteLine("B64 " + s.Substring(i, Math.Min(4000, s.Length - i)));
                Console.WriteLine("B64END");
            }
        }
    }

    static int Main(string[] a)
    {
        SetProcessDPIAware();
        IntPtr code = Code();
        switch (a[0])
        {
            case "info":
                Console.WriteLine("screen " + GetSystemMetrics(0) + "x" + GetSystemMetrics(1) + "; input desktop " + (OpenInputDesktop(0, false, 0x0100) != IntPtr.Zero ? "open" : "NOT open (" + Marshal.GetLastWin32Error() + ")"));
                Console.WriteLine("session " + Process.GetCurrentProcess().SessionId + "; user interactive " + Environment.UserInteractive);
                goto case "fg";
            case "fg":
                IntPtr f = GetForegroundWindow();
                Console.WriteLine("foreground: \"" + Title(f) + "\" class " + Class(f) + " process " + Proc(f));
                if (code != IntPtr.Zero) { RECT r; GetWindowRect(code, out r); Console.WriteLine("vscode: \"" + Title(code) + "\" at " + r.Left + "," + r.Top + " " + (r.Right - r.Left) + "x" + (r.Bottom - r.Top)); }
                else Console.WriteLine("vscode: not found");
                return 0;
            case "front": Front(code); goto case "fg";
            case "all":   // every top-level window of a process, shown or not
                EnumWindows((h, l) => { if (Proc(h).StartsWith(a[1] + "#")) { RECT r; GetWindowRect(h, out r); Console.WriteLine("window " + (IsWindowVisible(h) ? "shown" : "hidden") + " \"" + Title(h) + "\" " + Class(h) + " " + r.Left + "," + r.Top + " " + (r.Right - r.Left) + "x" + (r.Bottom - r.Top)); } return true; }, IntPtr.Zero);
                return 0;
            case "windows":
                EnumWindows((h, l) => { if (IsWindowVisible(h) && Title(h).Length > 0) { RECT r; GetWindowRect(h, out r); Console.WriteLine("window \"" + Title(h) + "\" " + Class(h) + " " + Proc(h) + " " + r.Left + "," + r.Top + " " + (r.Right - r.Left) + "x" + (r.Bottom - r.Top)); } return true; }, IntPtr.Zero);
                return 0;
            case "keys": Keys(a[1]); return 0;
            case "hash":   // the hash of a region (to tell whether a key changed what is shown)
            { int st; Console.WriteLine("hash " + HashOf(Bytes(new Rectangle(int.Parse(a[1]), int.Parse(a[2]), int.Parse(a[3]), int.Parse(a[4])), out st)).ToString("X")); return 0; }
            case "rect":   // the rectangle of the first window whose title has the text (not VS Code's)
            { IntPtr h = FindTitled(a[1]); RECT r; GetWindowRect(h, out r); Console.WriteLine("rect " + r.Left + " " + r.Top + " " + r.Right + " " + r.Bottom + " " + (h == IntPtr.Zero ? "none" : Title(h))); return 0; }
            case "grabtime":   // how long a capture of the region takes, alone
            {
                var r = new Rectangle(int.Parse(a[1]), int.Parse(a[2]), int.Parse(a[3]), int.Parse(a[4])); var t = new List<double>(); int st;
                for (int i = 0; i < 60; i++) { var w = Stopwatch.StartNew(); var b = Bytes(r, out st); HashOf(b); t.Add(w.Elapsed.TotalMilliseconds); }
                t.Sort(); Console.WriteLine("capture of " + r.Width + "x" + r.Height + " with its hash: median " + t[30].ToString("0.0") + " ms, p95 " + t[56].ToString("0.0") + " ms");
                return 0;
            }
            case "drag2":   // drag x1 y1 x2 y2 steps rx ry rw rh csv: each move waits for a still picture, then the time to a change
            {
                timeBeginPeriod(1);
                int x1 = int.Parse(a[1]), y1 = int.Parse(a[2]), x2 = int.Parse(a[3]), y2 = int.Parse(a[4]), steps = int.Parse(a[5]);
                var region = new Rectangle(int.Parse(a[6]), int.Parse(a[7]), int.Parse(a[8]), int.Parse(a[9])); int st;
                Mouse(x1, y1, 0); Thread.Sleep(200); Mouse(x1, y1, 0x0002); Thread.Sleep(400);
                var times = new List<double>(); var lines = new List<string>();
                for (int i = 1; i <= steps; i++)
                {
                    // still: no change for 150 ms (at most 1.5 s)
                    long last = HashOf(Bytes(region, out st)); var still = Stopwatch.StartNew(); var all = Stopwatch.StartNew();
                    while (still.ElapsedMilliseconds < 150 && all.ElapsedMilliseconds < 1500) { long h = HashOf(Bytes(region, out st)); if (h != last) { last = h; still.Restart(); } }
                    int x = x1 + (x2 - x1) * i / steps, y = y1 + (y2 - y1) * i / steps;
                    var w = Stopwatch.StartNew(); double sent = Epoch();
                    Mouse(x, y, 0);
                    double ms = -1;
                    while (w.ElapsedMilliseconds < 1000) { long h = HashOf(Bytes(region, out st)); if (h != last) { ms = w.Elapsed.TotalMilliseconds; break; } }
                    times.Add(ms); lines.Add(sent.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture) + "," + ms.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture));
                }
                Mouse(x2, y2, 0x0004);
                if (a.Length > 10) File.WriteAllLines(a[10], lines);
                var ok = times.Where(t => t >= 0).OrderBy(t => t).ToList();
                Console.WriteLine("drag2: " + steps + " moves, " + ok.Count + " drawn" + (ok.Count > 0 ? "; median " + ok[ok.Count / 2].ToString("0") + " ms, p95 " + ok[Math.Min(ok.Count - 1, (int)Math.Ceiling(ok.Count * 0.95) - 1)].ToString("0") + " ms, max " + ok.Last().ToString("0") + " ms" : ""));
                Console.WriteLine("drag2 times: " + string.Join(" ", times.Select(t => t.ToString("0"))));
                return 0;
            }
            case "natural":   // natural x1 y1 dist rx ry rw rh color csvprefix: 125 moves a second, dist pixels in 1 s and back, eased
            {
                timeBeginPeriod(1);
                int x1 = int.Parse(a[1]), y1 = int.Parse(a[2]), dist = int.Parse(a[3]);
                var region = new Rectangle(int.Parse(a[4]), int.Parse(a[5]), int.Parse(a[6]), int.Parse(a[7])); string prefix = a[9]; int st;
                Mouse(x1, y1, 0); Thread.Sleep(300);
                int[] color;
                if (a[8] == "auto")
                {
                    // the accent blue of the selection frame, as it is on the screen now
                    var b0 = Bytes(region, out st); long r = 0, g = 0, bl = 0, n = 0;
                    for (int i = 0; i + 2 < b0.Length; i += 3) { int B = b0[i], G = b0[i + 1], R = b0[i + 2]; if (B > 170 && R < 90 && G > 80 && G < 190) { r += R; g += G; bl += B; n++; } }
                    color = n > 0 ? new[] { (int)(r / n), (int)(g / n), (int)(bl / n) } : new[] { 0, 120, 215 };
                    Console.WriteLine("natural: the selection's color " + string.Join(",", color) + " (" + n + " pixels)");
                }
                else color = a[8].Split(',').Select(int.Parse).ToArray();
                Mouse(x1, y1, 0x0002); Thread.Sleep(400);
                var caps = new List<string>(); bool stop = false; double moveEnd = 0;
                var w = Stopwatch.StartNew(); double t0 = Epoch();
                var th = new Thread(() =>
                {
                    long last = 0; int st2;
                    while (!stop)
                    {
                        double t = w.Elapsed.TotalMilliseconds; var b = Bytes(region, out st2); long h = HashOf(b);
                        var c = Centre(b, st2, region.Width, region.Height, color, 40);
                        caps.Add(t.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + "," + (h != last ? 1 : 0) + "," + c[0].ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + "," + c[1].ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + "," + c[2]);
                        last = h;
                    }
                });
                th.Start(); Thread.Sleep(150);
                var moves = new List<string>(); double start = w.Elapsed.TotalMilliseconds;
                for (int i = 0; i <= 250; i++)
                {
                    double t = i * 8.0, u = t <= 1000 ? t / 1000 : 2 - t / 1000; double e = u * u * (3 - 2 * u);
                    int x = x1 + (int)Math.Round(dist * e);
                    Wait(w, start + t);
                    double at = w.Elapsed.TotalMilliseconds; Mouse(x, y1, 0);
                    moves.Add(at.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + "," + x + "," + y1);
                    if (a.Length > 10 && (i == 62 || i == 125 || i == 188)) using (Bitmap shot = Grab(Screen())) shot.Save(prefix + "-at" + i + ".png", ImageFormat.Png);   // the screen during the drag
                }
                moveEnd = w.Elapsed.TotalMilliseconds;
                Thread.Sleep(1200); stop = true; th.Join();
                Mouse(x1, y1, 0x0004);
                File.WriteAllLines(prefix + "-moves.csv", new[] { "t0," + t0.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture) + ",start," + start.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + ",end," + moveEnd.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + ",rx," + region.Left + ",ry," + region.Top }.Concat(moves));
                File.WriteAllLines(prefix + "-caps.csv", caps);
                Console.WriteLine("natural: " + moves.Count + " moves in " + (moveEnd - start).ToString("0") + " ms, " + caps.Count + " captures");
                return 0;
            }
            case "close":   // closes the visible windows whose title has the text
            {
                var found = new List<IntPtr>();
                EnumWindows((h, l) => { if (IsWindowVisible(h) && Title(h).IndexOf(a[1], StringComparison.OrdinalIgnoreCase) >= 0) found.Add(h); return true; }, IntPtr.Zero);
                foreach (IntPtr h in found) { Console.WriteLine("closing \"" + Title(h) + "\" " + Proc(h)); PostMessage(h, 0x0010, IntPtr.Zero, IntPtr.Zero); }
                Thread.Sleep(500);
                return 0;
            }
            case "place": ShowWindow(code, 9); SetWindowPos(code, IntPtr.Zero, int.Parse(a[1]), int.Parse(a[2]), int.Parse(a[3]), int.Parse(a[4]), 0x0040); Thread.Sleep(500); goto case "fg";
            case "type":   // letters, digits and spaces, by the scan codes of their keys (the same in US and ABNT2)
            {
                const string row = "qwertyuiop", row2 = "asdfghjkl", row3 = "zxcvbnm";
                foreach (char ch in a[1])
                {
                    char c = char.ToLowerInvariant(ch); ushort sc;
                    if (c == ' ') sc = 0x39;
                    else if (row.IndexOf(c) >= 0) sc = (ushort)(0x10 + row.IndexOf(c));
                    else if (row2.IndexOf(c) >= 0) sc = (ushort)(0x1E + row2.IndexOf(c));
                    else if (row3.IndexOf(c) >= 0) sc = (ushort)(0x2C + row3.IndexOf(c));
                    else if (c >= '1' && c <= '9') sc = (ushort)(0x02 + (c - '1'));
                    else if (c == '0') sc = 0x0B;
                    else continue;
                    bool shift = char.IsUpper(ch);
                    if (shift) Key(0x2A, false, false);
                    Key(sc, false, false); Thread.Sleep(15); Key(sc, false, true); Thread.Sleep(15);
                    if (shift) Key(0x2A, false, true);
                }
                return 0;
            }
            case "res":
            {
                var m = new DEVMODE { dmSize = (short)Marshal.SizeOf(typeof(DEVMODE)) };
                EnumDisplaySettings(null, -1, ref m);
                m.dmPelsWidth = int.Parse(a[1]); m.dmPelsHeight = int.Parse(a[2]); m.dmFields = 0x80000 | 0x100000;
                Console.WriteLine("resolution " + a[1] + "x" + a[2] + ": " + ChangeDisplaySettings(ref m, 0) + " (0: done); now " + GetSystemMetrics(0) + "x" + GetSystemMetrics(1));
                return 0;
            }
            case "chars":   // what the scan codes give in the keyboard layout of VS Code's window
            {
                uint pid; IntPtr hkl = GetKeyboardLayout(GetWindowThreadProcessId(code, out pid));
                var sb = new StringBuilder();
                foreach (string t in a[1].Split(','))
                {
                    uint sc = Convert.ToUInt32(t, 16); uint vk = MapVirtualKeyEx(sc, 1, hkl);
                    var buf = new StringBuilder(8); int n = ToUnicodeEx(vk, sc, new byte[256], buf, 8, 0, hkl);
                    if (n < 0) ToUnicodeEx(vk, sc, new byte[256], buf, 8, 0, hkl);   // a dead key: cleared
                    sb.Append(t + "=" + (n < 0 ? "dead " : "") + buf.ToString().Substring(0, Math.Max(0, Math.Min(Math.Abs(n), buf.Length))) + "  ");
                }
                Console.WriteLine("layout " + hkl.ToString("X") + ": " + sb);
                return 0;
            }
            case "move": Mouse(int.Parse(a[1]), int.Parse(a[2]), 0); return 0;
            case "slowclick":   // a click held 200 ms, the pointer still 300 ms before
                Mouse(int.Parse(a[1]), int.Parse(a[2]), 0); Thread.Sleep(300);
                Mouse(int.Parse(a[1]), int.Parse(a[2]), 0x0002); Thread.Sleep(200); Mouse(int.Parse(a[1]), int.Parse(a[2]), 0x0004);
                return 0;
            case "click":
                Mouse(int.Parse(a[1]), int.Parse(a[2]), 0); Thread.Sleep(60);
                Mouse(int.Parse(a[1]), int.Parse(a[2]), 0x0002); Thread.Sleep(60); Mouse(int.Parse(a[1]), int.Parse(a[2]), 0x0004);
                return 0;
            case "shot":
            {
                Rectangle r = a.Length > 5 ? new Rectangle(int.Parse(a[2]), int.Parse(a[3]), int.Parse(a[4]), int.Parse(a[5])) : Screen();
                using (Bitmap b = Grab(r)) b.Save(a[1], ImageFormat.Png);
                return 0;
            }
            case "zoom":   // a part of the screen, enlarged (for a phone)
            {
                var r = new Rectangle(int.Parse(a[2]), int.Parse(a[3]), int.Parse(a[4]), int.Parse(a[5])); int k = int.Parse(a[6]);
                using (Bitmap b = Grab(r)) using (var big = new Bitmap(r.Width * k, r.Height * k)) using (var g = Graphics.FromImage(big))
                {
                    g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor; g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half;
                    g.DrawImage(b, 0, 0, big.Width, big.Height); big.Save(a[1], ImageFormat.Png);
                }
                return 0;
            }
            case "b64": B64(a[1], int.Parse(a[2])); return 0;
            case "layout":
            {
                IntPtr hkl = LoadKeyboardLayout(a[1], 0x00000001);
                PostMessage(code, 0x0050, IntPtr.Zero, hkl);   // WM_INPUTLANGCHANGEREQUEST
                Thread.Sleep(500);
                uint pid; uint t = GetWindowThreadProcessId(code, out pid);
                IntPtr fgw = GetForegroundWindow(); uint tf = GetWindowThreadProcessId(fgw, out pid);
                Console.WriteLine("layout asked " + a[1] + " (hkl " + hkl.ToString("X") + "); vscode thread " + GetKeyboardLayout(t).ToString("X") + "; foreground thread " + GetKeyboardLayout(tf).ToString("X"));
                return 0;
            }
            case "drag":   // drag x1 y1 x2 y2 steps rx ry rw rh: the time from each move to a change of the region, in ms
            {
                int x1 = int.Parse(a[1]), y1 = int.Parse(a[2]), x2 = int.Parse(a[3]), y2 = int.Parse(a[4]), steps = int.Parse(a[5]);
                var region = new Rectangle(int.Parse(a[6]), int.Parse(a[7]), int.Parse(a[8]), int.Parse(a[9]));
                Mouse(x1, y1, 0); Thread.Sleep(200); Mouse(x1, y1, 0x0002); Thread.Sleep(300);
                var times = new List<double>();
                long last; using (Bitmap b = Grab(region)) last = Hash(b);
                for (int i = 1; i <= steps; i++)
                {
                    int x = x1 + (x2 - x1) * i / steps, y = y1 + (y2 - y1) * i / steps;
                    var w = Stopwatch.StartNew();
                    Mouse(x, y, 0);
                    double ms = -1;
                    while (w.ElapsedMilliseconds < 1000)
                    {
                        long h; using (Bitmap b = Grab(region)) h = Hash(b);
                        if (h != last) { last = h; ms = w.Elapsed.TotalMilliseconds; break; }
                    }
                    times.Add(ms);
                    Thread.Sleep(Math.Max(0, 80 - (int)w.ElapsedMilliseconds));
                }
                Mouse(x2, y2, 0x0004);
                var ok = times.Where(t => t >= 0).OrderBy(t => t).ToList();
                Console.WriteLine("drag: " + steps + " moves, " + ok.Count + " drawn, " + (steps - ok.Count) + " with no change in 1 s");
                if (ok.Count > 0) Console.WriteLine("drag latency: median " + ok[ok.Count / 2].ToString("0") + " ms, p95 " + ok[Math.Min(ok.Count - 1, (int)Math.Ceiling(ok.Count * 0.95) - 1)].ToString("0") + " ms, max " + ok.Last().ToString("0") + " ms");
                Console.WriteLine("drag times: " + string.Join(" ", times.Select(t => t.ToString("0"))));
                return 0;
            }
            case "blink":   // blink rx ry rw rh seconds: when the region changes (the caret on, off), in ms from the start
            {
                var region = new Rectangle(int.Parse(a[1]), int.Parse(a[2]), int.Parse(a[3]), int.Parse(a[4]));
                double seconds = double.Parse(a[5], System.Globalization.CultureInfo.InvariantCulture);
                var w = Stopwatch.StartNew(); var marks = new List<string>(); long? before = null;
                while (w.Elapsed.TotalSeconds < seconds)
                {
                    long light; using (Bitmap b = Grab(region)) light = Light(b);
                    if (before == null || Math.Abs(light - before.Value) > 1500) { marks.Add(w.ElapsedMilliseconds + ":" + light); before = light; }
                    Thread.Sleep(10);
                }
                Console.WriteLine("blink: " + string.Join(" ", marks));
                return 0;
            }
        }
        Console.WriteLine("unknown " + a[0]);
        return 1;
    }
}
