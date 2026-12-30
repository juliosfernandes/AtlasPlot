using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.IO.Pipes;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using AtlasPlot.Designer.Code;
using AtlasPlot.Designer.Ui;
using AtlasPlot.Interactivity;
using AtlasPlot.Interactivity.UserActions;
using AtlasPlot.Skia;
using SkiaSharp;
using Pixel = ScottPlot.Pixel;

namespace AtlasPlot.Designer.Server
{
    /// <summary>
    /// <c>AtlasPlot.Designer.exe --vscode &lt;pipe&gt;</c>: the designer with no window, for a code editor that shows its
    /// frames and sends it the mouse and the keys (the protocol is described in Channel.cs). One thread reads the pipe;
    /// everything that touches the figure runs on the thread of the interface (STA, the message loop of Windows Forms, a
    /// WindowsFormsSynchronizationContext: a drag awaits).
    /// </summary>
    internal sealed class DesignerServer : IDesignerWindow
    {
        private readonly Channel channel;
        private readonly DialogOwner owner = new DialogOwner();
        private readonly WindowsDialogs dialogs;
        private SynchronizationContext ui;
        private Figure figure;
        private FigureHost host;
        private DesignerView view;

        // the messages read, waiting for the thread of the interface
        private readonly List<Dictionary<string, object>> queue = new List<Dictionary<string, object>>();
        private bool drainPosted, draining;
        private volatile bool closed;

        // a beforeWrite waiting for its reply
        private readonly object waiting = new object();
        private string waitingId;
        private bool? waitingAnswer;
        private int nextId;

        // the frames
        private readonly SkiaFrameCache cache = new SkiaFrameCache();
        private int width, height;
        private float scale = 1;
        private int pw, ph;
        private int[] cur, sent;
        private GCHandle pin;
        private SKSurface target;
        private bool wanted, full, awaitingAck;
        private int frameNumber;

        // the state last sent
        private string lastState;

        private DesignerServer(Stream pipe)
        {
            channel = new Channel(pipe);
            dialogs = new WindowsDialogs(owner);
        }

        /// <summary>Connects to the pipe named <paramref name="pipeName"/> and serves until it closes. Run on an STA thread.</summary>
        public static int Run(string pipeName)
        {
            var pipe = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, PipeOptions.Asynchronous);   // overlapped: a read waiting does not hold a write back
            try { pipe.Connect(15000); }
            catch (Exception e) { Console.Error.WriteLine("AtlasPlot.Designer: no pipe " + pipeName + ": " + e.Message); return 2; }
            int code;
            try { code = new DesignerServer(pipe).Serve(); }
            catch (Exception e) { Console.Error.WriteLine("AtlasPlot.Designer: " + e); code = 1; }
            try { pipe.Dispose(); } catch (Exception) { }
            return code;
        }

        private int Serve()
        {
            var context = new WindowsFormsSynchronizationContext();
            SynchronizationContext.SetSynchronizationContext(context);
            ui = context;
            figure = new Figure { Padding = 0, Theme = Fluent.Theme() };
            view = new DesignerView(this, new DesignerSettings()) { SingleDocument = true, ReloadsChangedFile = false };
            figure.Content = view;
            figure.Input.ContextMenuRequested += (s, e) => e.Handled = true;
            host = new FigureHost(figure);
            host.SetClipboard(
                text => { try { if (!string.IsNullOrEmpty(text)) Clipboard.SetText(text.Replace("\n", Environment.NewLine)); } catch (ExternalException) { } },
                received => { try { received(Clipboard.GetText()); } catch (ExternalException) { } });
            host.RedrawRequested += (s, e) => wanted = true;
            DesignSession session = view.Session;
            session.UndoLimit = 0;
            session.Edited += (s, e) => Send(new Dictionary<string, object> { { "type", "edited" }, { "what", e.What } });
            session.HandlerReady += (s, e) => Send(new Dictionary<string, object> { { "type", "openCode" }, { "path", e.Path }, { "line", e.Line } });
            session.BeforeWrite += (s, e) => { if (!AskBeforeWrite(e.Path)) e.Cancel = true; };
            view.FileChanged += (s, e) => Send(new Dictionary<string, object> { { "type", "changedOnDisk" } });
            view.ActionFailed += (s, e) => Console.Error.WriteLine("AtlasPlot.Designer: an action failed: " + e.Exception);
            // a dialog or a window of F5 closed: the editor gives the keyboard back to the tab (Windows gives it the window only)
            owner.Closed += (s, e) => Send(new Dictionary<string, object> { { "type", "refocus" } });
            TextFile.Retried -= LogBusy;   // once, however many servers run in this process (the self-test)
            TextFile.Retried += LogBusy;

            Send(new Dictionary<string, object> { { "type", "hello" }, { "protocol", 1 }, { "version", typeof(DesignerServer).Assembly.GetName().Version.ToString() } });
            var reader = new Thread(ReadLoop) { IsBackground = true, Name = "AtlasPlot.Designer pipe" };
            reader.Start();
            using (var tick = new System.Windows.Forms.Timer { Interval = 15 })
            using (var poll = new System.Windows.Forms.Timer { Interval = 1000 })
            {
                var watch = new RefocusWatch();
                tick.Tick += (s, e) =>
                {
                    if (closed) return;
                    try
                    {
                        host.Tick(); Frame(); SendState();
                        if (watch.Tick(view.Session.Host.RunWindows, Code.WindowFront.IsMine())) Send(new Dictionary<string, object> { { "type", "refocus" } });
                    }
                    catch (Exception x) { Console.Error.WriteLine("AtlasPlot.Designer: " + x); }
                };
                poll.Tick += (s, e) => { if (closed) return; try { if (view.Session.Doc != null) view.Poll(); } catch (Exception x) { Console.Error.WriteLine("AtlasPlot.Designer: " + x); } };
                tick.Start();
                poll.Start();
                Application.Run();
            }
            try { view.Session.Host.CloseRunWindows(); } catch (Exception) { }
            owner.Dispose();
            return 0;
        }

        #region The pipe

        private void ReadLoop()
        {
            try
            {
                while (true)
                {
                    Message m = channel.Read();
                    if (m == null) break;
                    Dictionary<string, object> o = null;
                    try { o = Json.Parse(m.Json) as Dictionary<string, object>; }
                    catch (FormatException e) { Console.Error.WriteLine("AtlasPlot.Designer: not JSON: " + e.Message); continue; }
                    if (o == null || Json.Str(o, "type") == null)
                    {
                        if (o != null && o.ContainsKey("id")) Reply(o, false, "a message with no type");
                        else Console.Error.WriteLine("AtlasPlot.Designer: a message with no type");
                        continue;
                    }
                    if (m.Binary.Length > 0) Console.Error.WriteLine("AtlasPlot.Designer: a binary part sent with " + Json.Str(o, "type") + ": left out");
                    // the reply a beforeWrite waits for: given to it at once (the thread of the interface is waiting)
                    if (Json.Str(o, "type") == "reply")
                    {
                        lock (waiting)
                        {
                            if (waitingId != null && IdOf(o) == waitingId) { waitingAnswer = Json.Bool(o, "ok"); Monitor.PulseAll(waiting); }
                        }
                        continue;
                    }
                    lock (queue)
                    {
                        queue.Add(o);
                        if (drainPosted) continue;
                        drainPosted = true;
                    }
                    ui.Post(_ => Drain(), null);
                }
            }
            catch (InvalidDataException e) { Console.Error.WriteLine("AtlasPlot.Designer: " + e.Message + ": the connection ends"); }
            catch (IOException) { }
            catch (ObjectDisposedException) { }
            catch (Exception e) { Console.Error.WriteLine("AtlasPlot.Designer: " + e); }
            closed = true;
            lock (waiting) Monitor.PulseAll(waiting);   // a beforeWrite waiting: the edit is cancelled
            ui.Post(_ => Application.ExitThread(), null);
        }

        private static string IdOf(Dictionary<string, object> o)
        {
            object id;
            return o.TryGetValue("id", out id) && id != null ? Convert.ToString(id, System.Globalization.CultureInfo.InvariantCulture) : null;
        }

        private void Send(Dictionary<string, object> o, byte[] binary = null)
        {
            if (closed) return;
            try { channel.Write(Json.Write(o), binary); }
            catch (Exception e) when (e is IOException || e is ObjectDisposedException || e is InvalidOperationException) { closed = true; }
        }

        private void Reply(Dictionary<string, object> request, bool ok, string error, Dictionary<string, object> fields = null)
        {
            var o = new Dictionary<string, object> { { "type", "reply" }, { "id", request.ContainsKey("id") ? request["id"] : null }, { "ok", ok }, { "error", ok ? null : error ?? "failed" } };
            if (fields != null) foreach (KeyValuePair<string, object> f in fields) o[f.Key] = f.Value;
            Send(o);
        }

        // asks the editor and waits on the thread of the interface; the reading thread gives the answer
        private bool AskBeforeWrite(string path)
        {
            if (closed) return false;
            string id;
            lock (waiting)
            {
                id = "w" + (++nextId);
                waitingId = id;
                waitingAnswer = null;
            }
            Send(new Dictionary<string, object> { { "type", "beforeWrite" }, { "id", id }, { "path", path } });
            lock (waiting)
            {
                while (waitingAnswer == null && !closed) Monitor.Wait(waiting);
                bool ok = waitingAnswer == true && !closed;
                waitingId = null;
                waitingAnswer = null;
                return ok;
            }
        }

        #endregion

        #region The messages

        // on the thread of the interface: the messages read, a move followed by another left out
        private void Drain()
        {
            if (draining) return;   // a nested message loop (a dialog): the outer one goes on
            draining = true;
            try
            {
                while (true)
                {
                    List<Dictionary<string, object>> batch;
                    lock (queue)
                    {
                        if (queue.Count == 0) { drainPosted = false; break; }
                        batch = new List<Dictionary<string, object>>(queue);
                        queue.Clear();
                    }
                    for (int i = 0; i < batch.Count && !closed; i++)
                    {
                        if (IsMove(batch[i]) && i + 1 < batch.Count && IsMove(batch[i + 1])) continue;
                        Handle(batch[i]);
                        SendState();
                    }
                }
            }
            finally { draining = false; }
            if (!closed) { Frame(); SendState(); }
        }

        private static bool IsMove(Dictionary<string, object> o)
        {
            return Json.Str(o, "type") == "mouse" && Json.Str(o, "kind") == "move";
        }

        private void Handle(Dictionary<string, object> o)
        {
            string type = Json.Str(o, "type");
            bool request = o.ContainsKey("id");
            try
            {
                DesignSession s = view.Session;
                switch (type)
                {
                    case "open": Open(o); return;
                    case "resize": Resize((int)Json.Num(o, "width"), (int)Json.Num(o, "height"), (float)Json.Num(o, "scale", 1)); return;
                    case "refresh": full = true; awaitingAck = false; return;   // the tab may have gone without an ack: a late one is left out (another number)
                    case "focus": if (!Json.Bool(o, "focused")) host.Input.Reset(); return;   // as FigureControl on LostFocus
                    case "ack": if ((int)Json.Num(o, "frame", -1) == frameNumber) awaitingAck = false; return;
                    case "mouse": Mouse(o); return;
                    case "wheel": Wheel(o); return;
                    case "key": KeyOf(o); return;
                    case "text": { string t = Json.Str(o, "text"); if (!string.IsNullOrEmpty(t)) host.Send(new TextInput(t)); return; }
                    case "palette": view.OpenPalette(); return;
                    case "look": view.WindowDark = Json.Str(o, "theme") == "dark" ? true : Json.Str(o, "theme") == "light" ? (bool?)false : null; return;
                    case "undo":
                        if (!s.CanUndo) { Reply(o, false, "nothing to undo"); return; }
                        s.Undo();
                        Reply(o, true, null);
                        return;
                    case "redo":
                        if (!s.CanRedo) { Reply(o, false, "nothing to redo"); return; }
                        s.Redo();
                        Reply(o, true, null);
                        return;
                    case "save":
                        if (s.Doc == null) { Reply(o, false, "no view open"); return; }
                        view.CommitEdits();
                        s.Save();
                        Reply(o, true, null);
                        return;
                    case "reload":
                        if (s.Doc == null) { Reply(o, false, "no view open"); return; }
                        s.Reload();
                        Reply(o, true, null);
                        return;
                    case "getText":
                        if (s.Doc == null) { Reply(o, false, "no view open"); return; }
                        if (Json.Bool(o, "commit")) view.CommitEdits();   // else the typing goes on untouched (a backup)
                        Reply(o, true, null, new Dictionary<string, object> { { "text", DesignerFile.Write(s.Doc) } });
                        return;
                }
                if (request) Reply(o, false, "unknown type " + type);
                else Console.Error.WriteLine("AtlasPlot.Designer: unknown type " + type);
            }
            catch (Exception e)
            {
                if (request) Reply(o, false, LiveTree.Message(e));
                else Console.Error.WriteLine("AtlasPlot.Designer: " + type + ": " + e.Message);
            }
        }

        private void Open(Dictionary<string, object> o)
        {
            string path = Json.Str(o, "path"), text = Json.Str(o, "text");
            if (string.IsNullOrEmpty(path)) { Reply(o, false, "no path"); return; }
            Resize((int)Json.Num(o, "width", width > 0 ? width : 1280), (int)Json.Num(o, "height", height > 0 ? height : 800), (float)Json.Num(o, "scale", 1));
            if (!view.Open(path)) { Reply(o, false, view.StatusText); return; }
            if (text != null) view.Session.Restore(text);   // a text that cannot be read: the view stays as read, the reply says why
            full = true;
            Reply(o, true, null, new Dictionary<string, object> { { "path", view.Session.FilePath } });
        }

        private void Resize(int w, int h, float s)
        {
            w = Math.Max(1, Math.Min(10000, w));
            h = Math.Max(1, Math.Min(10000, h));
            s = Math.Max(0.5f, Math.Min(5, s));
            full = true;
            if (w == width && h == height && s == scale && target != null) return;
            width = w;
            height = h;
            scale = s;
            host.SetSize(w, h);
            int nw = Math.Max(1, (int)Math.Ceiling(w * s)), nh = Math.Max(1, (int)Math.Ceiling(h * s));
            if (target != null) { target.Dispose(); pin.Free(); }
            pw = nw;
            ph = nh;
            cur = new int[pw * ph];
            sent = new int[pw * ph];
            pin = GCHandle.Alloc(cur, GCHandleType.Pinned);
            target = SKSurface.Create(new SKImageInfo(pw, ph, SKColorType.Rgba8888, SKAlphaType.Premul), pin.AddrOfPinnedObject(), pw * 4);
        }

        private void Mouse(Dictionary<string, object> o)
        {
            var p = new Pixel((float)Json.Num(o, "x"), (float)Json.Num(o, "y"));
            int button = (int)Json.Num(o, "button");
            string kind = Json.Str(o, "kind");
            IUserAction a = null;
            if (kind == "move") a = new MouseMove(p);
            else if (kind == "leave") a = new MouseLeave();
            else if (kind == "down") a = button == 1 ? new MiddleMouseDown(p) : button == 2 ? (IUserAction)new RightMouseDown(p) : new LeftMouseDown(p);
            else if (kind == "up") a = button == 1 ? new MiddleMouseUp(p) : button == 2 ? (IUserAction)new RightMouseUp(p) : new LeftMouseUp(p);
            if (a == null) { Console.Error.WriteLine("AtlasPlot.Designer: a mouse of kind " + kind); return; }
            host.Send(a, Json.Bool(o, "shift"), Json.Bool(o, "ctrl"), Json.Bool(o, "alt"));
        }

        private void Wheel(Dictionary<string, object> o)
        {
            var p = new Pixel((float)Json.Num(o, "x"), (float)Json.Num(o, "y"));
            double delta = Json.Num(o, "delta");
            if (delta == 0) return;
            host.Send(delta < 0 ? (IUserAction)new MouseWheelUp(p) : new MouseWheelDown(p), Json.Bool(o, "shift"), Json.Bool(o, "ctrl"), Json.Bool(o, "alt"));
        }

        private void KeyOf(Dictionary<string, object> o)
        {
            Key key = ToKey(Json.Str(o, "key"));
            bool shift = Json.Bool(o, "shift"), ctrl = Json.Bool(o, "ctrl"), alt = Json.Bool(o, "alt");
            if (Json.Str(o, "kind") == "up") { host.Send(new KeyUp(key), shift, ctrl, alt); return; }
            var modifiers = KeyModifiers.None;
            if (shift) modifiers |= KeyModifiers.Shift;
            if (ctrl) modifiers |= KeyModifiers.Control;
            if (alt) modifiers |= KeyModifiers.Alt;
            if (view.HandleShortcut(key, modifiers)) return;
            host.Send(new KeyDown(key), shift, ctrl, alt);
        }

        // the name of event.key in a browser as AtlasPlot names the key: as AtlasPlot.Blazor's FigureView turns it
        internal static Key ToKey(string key)
        {
            switch (key)
            {
                case "Shift": return Key.Shift;
                case "Control": return Key.Control;
                case "Alt": return Key.Alt;
                case "Escape": return Key.Escape;
                case "Enter": return Key.Enter;
                case " ": return Key.Space;
                case "Home": return Key.Home;
                case "Delete": return Key.Delete;
                case "Backspace": return Key.Back;
                case "ArrowLeft": return Key.Left;
                case "ArrowRight": return Key.Right;
                case "ArrowUp": return Key.Up;
                case "ArrowDown": return Key.Down;
            }
            if (!string.IsNullOrEmpty(key) && key.Length == 1 && char.IsLetterOrDigit(key[0])) return Key.Character(key[0]);
            return new Key(key ?? "Unknown");
        }

        #endregion

        #region Frames and state

        // a file another program held for a moment, tried again: written to the stderr, as the editor keeps it in its log
        private static void LogBusy(string path, int tries, bool gaveUp)
        {
            Console.Error.WriteLine("AtlasPlot.Designer: " + path + " was busy: " + (gaveUp ? "given up after " + tries + " tries" : "done at try " + tries));
        }

        // a frame, when one is wanted and the last was shown: only the rectangle that changed since the last sent
        private void Frame()
        {
            if (target == null || awaitingAck || closed || !(wanted || full)) return;
            wanted = false;   // before drawing: a redraw asked while drawing makes another frame
            host.PrepareFrame();
            SKCanvas c = target.Canvas;
            c.ResetMatrix();
            c.Scale(scale);
            cache.Render(host, c, width, height, scale);
            c.Flush();
            SKRectI r = full ? new SKRectI(0, 0, pw, ph) : Changed();
            full = false;
            if (r.Width <= 0 || r.Height <= 0) return;
            for (int y = r.Top; y < r.Bottom; y++) Array.Copy(cur, y * pw + r.Left, sent, y * pw + r.Left, r.Width);
            byte[] packed = Deflate(r);
            frameNumber++;
            awaitingAck = true;
            Send(new Dictionary<string, object>
            {
                { "type", "frame" }, { "frame", frameNumber }, { "x", r.Left }, { "y", r.Top }, { "width", r.Width }, { "height", r.Height },
                { "figureWidth", pw }, { "figureHeight", ph },
            }, packed);
        }

        private SKRectI Changed()
        {
            int top = -1, bottom = -1;
            for (int y = 0; y < ph && top < 0; y++) if (RowDiffers(y)) top = y;
            if (top < 0) return SKRectI.Empty;
            for (int y = ph - 1; y >= top && bottom < 0; y--) if (RowDiffers(y)) bottom = y;
            int left = pw, right = -1;
            for (int y = top; y <= bottom; y++)
            {
                int row = y * pw;
                for (int x = 0; x < left; x++) if (cur[row + x] != sent[row + x]) { left = x; break; }
                for (int x = pw - 1; x > right; x--) if (cur[row + x] != sent[row + x]) { right = x; break; }
            }
            return new SKRectI(left, top, right + 1, bottom + 1);
        }

        private bool RowDiffers(int y)
        {
            int row = y * pw;
            for (int x = 0; x < pw; x++) if (cur[row + x] != sent[row + x]) return true;
            return false;
        }

        private byte[] Deflate(SKRectI r)
        {
            var bytes = new byte[r.Width * r.Height * 4];
            for (int y = 0; y < r.Height; y++) Buffer.BlockCopy(cur, ((r.Top + y) * pw + r.Left) * 4, bytes, y * r.Width * 4, r.Width * 4);
            using (var ms = new MemoryStream())
            {
                using (var z = new DeflateStream(ms, CompressionLevel.Fastest, true)) z.Write(bytes, 0, bytes.Length);
                return ms.ToArray();
            }
        }

        private void SendState()
        {
            if (closed || view == null) return;
            string cursor = figure.Input.Cursor.ToString(), status = view.StatusText ?? "";
            bool typing = view.IsTyping, dirty = view.Session.Doc != null && view.Session.IsDirty;
            // the dialog of the designer open on the page (the editor of the columns, of formatted text…), null: none
            AtlasPlot.Controls.Dialog open = figure.Elements.OfType<AtlasPlot.Controls.Dialog>().LastOrDefault(d => d.IsOpen);
            string dialog = open == null ? null : open.Title ?? "";
            SendProblems();
            string now = cursor + "\n" + typing + "\n" + dirty + "\n" + status + "\n" + (dialog == null ? "\u0001" : "=" + dialog);
            if (now == lastState) return;
            lastState = now;
            Send(new Dictionary<string, object> { { "type", "state" }, { "cursor", cursor }, { "typing", typing }, { "status", status }, { "dirty", dirty }, { "dialog", dialog } });
        }

        private string lastProblems;
        private int lastProblemStamp = -1;
        private object lastProblemDoc;

        // what the tab Problems lists, each with its control and the line of the designer file where it is made, sent when it
        // changes: the editor shows them among its own problems
        private void SendProblems()
        {
            if (view.Session.Doc == null) return;
            List<DesignProblem> problems = view.Problems;
            // worked out again after each change: a control added above one with a problem moves its line
            int stamp = view.Session.UndoNames.Count * 100003 + view.Session.RedoNames.Count;
            string key = string.Join("\n", problems.Select(p => p.Field + "\t" + p.Text));
            if (key == lastProblems && stamp == lastProblemStamp && view.Session.Doc == lastProblemDoc) return;
            lastProblemStamp = stamp;
            lastProblemDoc = view.Session.Doc;
            string text = problems.Count == 0 ? "" : DesignerFile.Write(view.Session.Doc);
            var list = new List<object>();
            foreach (DesignProblem p in problems)
                list.Add(new Dictionary<string, object> { { "field", p.Field }, { "text", p.Text }, { "line", LineOf(text, p.Field) } });
            string now = key + "\n" + string.Join(",", list.Select(x => ((Dictionary<string, object>)x)["line"]));
            if (now == lastProblems) return;
            lastProblems = now;
            Send(new Dictionary<string, object> { { "type", "problems" }, { "path", view.Session.FilePath }, { "problems", list } });
        }

        // the line (from 1) where the control is made: "this.field = new", else its first line, else the class
        internal static int LineOf(string text, string field)
        {
            string[] lines = text.Replace("\r\n", "\n").Split('\n');
            string made = "this." + field + " = new ", any = "this." + field;
            for (int i = 0; i < lines.Length; i++) if (lines[i].Contains(made)) return i + 1;
            for (int i = 0; i < lines.Length; i++) if (lines[i].Contains(any + ".") || lines[i].Contains(any + " ")) return i + 1;
            for (int i = 0; i < lines.Length; i++) if (lines[i].Contains("partial class")) return i + 1;
            return 1;
        }

        #endregion

        #region IDesignerWindow

        public bool OpenView(string path)
        {
            Send(new Dictionary<string, object> { { "type", "openView" }, { "path", path } });
            return true;
        }

        public bool RunDocumentCommand(DocumentCommand command, int count)
        {
            Send(new Dictionary<string, object> { { "type", "command" }, { "command", command.ToString().ToLowerInvariant() }, { "count", count } });
            return true;
        }

        public string AskOpenFile() { return owner.Ask(dialogs.AskOpenFile); }

        public string AskNewFile() { return owner.Ask(dialogs.AskNewFile); }

        public string AskFolder(string title, string current) { return owner.Ask(() => dialogs.AskFolder(title, current)); }

        public string[] AskImages() { return owner.Ask(dialogs.AskImages); }

        public string AskProject() { return owner.Ask(dialogs.AskProject); }

        public AtlasPlot.Icons.IconSource ShellIcon(string path, bool folder) { return dialogs.ShellIcon(path, folder); }

        public string AskFile(string title, string filter) { return owner.Ask(() => dialogs.AskFile(title, filter)); }

        public string ClipboardText { get { return dialogs.ClipboardText; } }

        // a clipboard another program holds: said in the status bar by the view, and in the log of the editor
        public bool SetClipboardText(string text)
        {
            Exception error;
            if (dialogs.SetClipboardText(text, out error)) return true;
            Console.Error.WriteLine("AtlasPlot.Designer: the clipboard could not be written: " + error);
            return false;
        }

        public string AskZip(string title) { return owner.Ask(() => dialogs.AskZip(title)); }

        public bool? AskSaveChanges(string file) { return owner.Ask(() => dialogs.AskSaveChanges(file)); }

        public void SetTitle(string title) { }

        public void Exit() { }

        #endregion
    }
}
