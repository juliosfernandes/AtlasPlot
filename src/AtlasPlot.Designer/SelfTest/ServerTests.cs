using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.IO.Pipes;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using AtlasPlot.Designer.Code;
using AtlasPlot.Designer.Server;

namespace AtlasPlot.Designer.SelfTest
{
    /// <summary>
    /// <c>AtlasPlot.Designer.exe --vscode-selftest report.txt ExampleProjectFolder</c>: plays the code editor. It creates the
    /// pipe, starts this exe with --vscode on a copy of the example's SettingsView, and checks everything through messages
    /// alone: frames put together from their rectangles, a click and an edit, undo, redo, save, Ctrl+Z, accents, a handler
    /// with beforeWrite, a file changed on disk, open with a text, no frame before the ack, and the end of the process.
    /// </summary>
    internal static class ServerTests
    {
        private static readonly List<string> Lines = new List<string>();
        private static int failed;
        private const int W = 1400, H = 860;

        private static string progress;   // each line written at once too: what a test that hangs reached

        private static void Add(string line)
        {
            Lines.Add(line);
            if (progress != null) try { File.AppendAllText(progress, line + Environment.NewLine); } catch (IOException) { }
        }

        private static void Check(bool ok, string what)
        {
            Add((ok ? "ok    " : "FAIL  ") + what);
            if (!ok) failed++;
        }

        private static void Note(string what) { Add("note  " + what); }

        // when the editor takes the keyboard back after a window of F5 closed: only if a window of the designer was in front
        private static void Refocus()
        {
            var elsewhere = new Server.RefocusWatch();
            elsewhere.Tick(1, false);   // the window of F5 open, the person in the terminal of VS Code
            Check(!elsewhere.Tick(0, false), "a window of F5 closed by a new build while the keyboard was elsewhere: no refocus");
            var front = new Server.RefocusWatch();
            front.Tick(1, true);        // the window of F5 in front
            bool first = front.Tick(0, false), again = front.Tick(0, false);
            Check(first && !again, "a window of F5 in front, closed: one refocus (" + first + ", then " + again + ")");
        }

        public static int Run(string report, string example)
        {
            Process exe = null;
            var stderr = new StringBuilder();
            var total = Stopwatch.StartNew();
            progress = report;
            try { File.Delete(report); } catch (IOException) { }
            try
            {
                if (example == null || !Directory.Exists(example)) throw new ArgumentException("the folder of the example project is needed: " + example);
                Refocus();
                string folder = Path.Combine(Path.GetTempPath(), "AtlasPlot.Designer.ServerTest");
                if (Directory.Exists(folder)) Directory.Delete(folder, true);
                Copy(example, folder);
                string file = Path.Combine(folder, "Views", "SettingsView.Designer.cs"), behind = Path.Combine(folder, "Views", "SettingsView.cs");
                string name = "AtlasPlot.Designer.Test." + Guid.NewGuid().ToString("N");
                using (var pipe = new NamedPipeServerStream(name, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous))
                {
                    var start = new ProcessStartInfo(typeof(ServerTests).Assembly.Location, "--vscode " + name)
                    {
                        UseShellExecute = false, RedirectStandardError = true, RedirectStandardOutput = true, CreateNoWindow = true,
                    };
                    exe = Process.Start(start);
                    exe.ErrorDataReceived += (s, e) => { if (e.Data != null) lock (stderr) stderr.AppendLine(e.Data); };
                    exe.BeginErrorReadLine();
                    var stdout = exe.StandardOutput.ReadToEndAsync();
                    Task connect = Task.Run(() => pipe.WaitForConnection());
                    if (!connect.Wait(30000)) throw new TimeoutException("the exe did not connect to the pipe");
                    var peer = new Peer(pipe);
                    Steps(peer, file, behind);
                    // the end: the pipe closed, the process ends
                    peer.Close();
                    bool ended = exe.WaitForExit(5000);
                    Check(ended, "the pipe closed: the process ended in " + (ended ? "less than 5 s, code " + exe.ExitCode : "more than 5 s"));
                    if (!ended) { try { exe.Kill(); } catch (Exception) { } }
                    else Check(stdout.Wait(1000) && stdout.Result.Length == 0, "nothing written to stdout");
                }
            }
            catch (Exception e)
            {
                Add("FAIL  " + e);
                failed++;
                if (exe != null && !exe.HasExited) try { exe.Kill(); } catch (Exception) { }
            }
            lock (stderr)
            {
                if (stderr.Length > 0) Add("stderr of the exe:\n" + stderr.ToString().TrimEnd());
                Check(stderr.ToString().IndexOf("unknown type", StringComparison.Ordinal) < 0 && stderr.ToString().IndexOf("a mouse of kind", StringComparison.Ordinal) < 0, "every message known to the exe (no unknown type nor kind on stderr)");
            }
            Add("server: " + (failed == 0 ? "all passed" : failed + " failed") + ", " + total.Elapsed.TotalSeconds.ToString("0.0") + " s");
            progress = null;
            File.WriteAllLines(report, Lines);
            return failed == 0 ? 0 : 1;
        }

        private static void Copy(string from, string to)
        {
            Directory.CreateDirectory(to);
            foreach (string f in Directory.GetFiles(from)) File.Copy(f, Path.Combine(to, Path.GetFileName(f)));
            foreach (string d in Directory.GetDirectories(from))
                if (!string.Equals(Path.GetFileName(d), "obj", StringComparison.OrdinalIgnoreCase)) Copy(d, Path.Combine(to, Path.GetFileName(d)));
        }

        private static string Normal(string text) { return (text ?? "").Replace("\r\n", "\n"); }

        private static void Steps(Peer peer, string file, string behind)
        {
            // hello, open and a complete frame
            Dictionary<string, object> hello = peer.Pump(10000, m => true);
            Check(hello != null && Json.Str(hello, "type") == "hello" && Json.Num(hello, "protocol") == 1, "the first message is hello, protocol 1 (" + (hello != null ? Json.Write(hello) : "none") + ")");
            Dictionary<string, object> open = peer.Request("open", new Dictionary<string, object> { { "path", file }, { "width", W }, { "height", H }, { "scale", 1 } }, 60000);
            Check(open != null && Json.Bool(open, "ok") && string.Equals(Json.Str(open, "path"), file, StringComparison.OrdinalIgnoreCase), "open: the view open (" + (open != null ? Json.Write(open) : "no reply") + ")");
            Dictionary<string, object> first = peer.Pump(20000, m => Json.Str(m, "type") == "frame");
            Check(first != null && Json.Num(first, "x") == 0 && Json.Num(first, "y") == 0 && Json.Num(first, "width") == W && Json.Num(first, "height") == H && Json.Num(first, "figureWidth") == W,
                "the first frame is complete: " + (first != null ? Json.Write(first) : "none"));
            // the problems of the tab Problems, sent once the view is open (none here), and the state saying no dialog is open
            Dictionary<string, object> problems = peer.Events.FirstOrDefault(m => Json.Str(m, "type") == "problems") ?? peer.Pump(5000, m => Json.Str(m, "type") == "problems");
            Check(problems != null && string.Equals(Json.Str(problems, "path"), file, StringComparison.OrdinalIgnoreCase) && problems["problems"] is List<object>,
                "problems: the list of the tab Problems sent with the path (" + (problems != null ? Json.Write(problems) : "none") + ")");
            if (!peer.State.ContainsKey("dialog")) peer.Pump(5000, m => Json.Str(m, "type") == "state");
            Check(peer.State != null && peer.State.ContainsKey("dialog") && peer.State["dialog"] == null, "the state says no dialog is open (" + Json.Write(peer.State) + ")");

            // the controls found by the status bar, under the mouse; the frames put together from their rectangles
            Dictionary<string, List<ScottPlot.Pixel>> found = peer.Scan(W, H);
            Note("found under the mouse: " + string.Join(", ", found.Select(f => f.Key + " ×" + f.Value.Count)));
            int partial = peer.Frames;
            Func<string, ScottPlot.Pixel?> at = n => found.ContainsKey(n) ? new ScottPlot.Pixel(found[n].Average(p => p.X), found[n].Average(p => p.Y)) : (ScottPlot.Pixel?)null;
            ScottPlot.Pixel? save = at("saveButton"), cancel = at("cancelButton");
            // controls with no handler yet (the buttons of the example have theirs)
            string acceptedName = new[] { "methodBox", "nameBox", "stepsBox" }.FirstOrDefault(found.ContainsKey);
            string refusedName = new[] { "saveResults", "stepsBox", "nameBox" }.FirstOrDefault(n => n != acceptedName && found.ContainsKey(n));
            Check(save != null && cancel != null && acceptedName != null && refusedName != null, "the buttons and two fields found on the page by the status bar");
            peer.CompareNext = true;
            peer.Send("refresh");
            Dictionary<string, object> again = peer.Pump(10000, m => Json.Str(m, "type") == "frame");
            Check(again != null && Json.Num(again, "width") == W && Json.Num(again, "height") == H && peer.SameAsBefore == true,
                "the image put together from " + partial + " frames (the rectangles that changed) is the image of a refresh" + (peer.SameAsBefore == false ? ": " + peer.Differ + " pixels differ" : ""));
            if (save == null || cancel == null || acceptedName == null || refusedName == null) return;

            // a click on a control, its text typed with accents
            peer.Click(save.Value);
            peer.Key("F2");
            Check(peer.Pump(3000, m => Json.Str(m, "type") == "state" && Json.Bool(m, "typing")) != null || Json.Bool(peer.State, "typing"), "a click on the button Save, F2: a field has the keyboard (state typing)");
            peer.Send("text", new Dictionary<string, object> { { "text", "Salvar ação" } });
            peer.Key("Enter");
            Dictionary<string, object> edited = peer.Pump(5000, m => Json.Str(m, "type") == "edited");
            string text = peer.Text();
            Check(edited != null && text.Contains("this.saveButton.Content = \"Salvar ação\";"), "the text typed with accents, Enter: edited (" + Json.Str(edited, "what") + ") and in the designer file");

            // undo, redo, save
            Dictionary<string, object> r = peer.Request("undo");
            Check(Json.Bool(r, "ok") && peer.Text().Contains("this.saveButton.Content = \"Save\";"), "undo: the text as it was");
            r = peer.Request("redo");
            Check(Json.Bool(r, "ok") && peer.Text().Contains("\"Salvar ação\""), "redo: the text typed again");
            r = peer.Request("save");
            text = peer.Text();
            Check(Json.Bool(r, "ok") && Normal(TextFile.Read(file)) == Normal(text) && !Json.Bool(peer.State, "dirty"), "save: the file is the text of the view, not dirty");
            int undone = 0;
            while (undone < 20 && Json.Bool(r = peer.Request("undo"), "ok")) undone++;
            Check(!Json.Bool(r, "ok") && Json.Str(r, "error") != null, "undo with nothing left: ok false (" + Json.Str(r, "error") + "), after " + undone);
            for (int i = 0; i < undone; i++) peer.Request("redo");
            Check(Normal(peer.Text()) == Normal(text), "redo of all of it: the text saved again");

            // getText while a text is typed (an editor's backup): the typing goes on, the whole text is kept
            peer.Key("Escape");
            peer.Click(save.Value);
            peer.Key("F2");
            peer.Pump(3000, m => Json.Str(m, "type") == "state" && Json.Bool(m, "typing"));
            peer.Send("text", new Dictionary<string, object> { { "text", "Meta" } });
            string middle = peer.Text();
            bool stillTyping = Json.Bool(peer.State, "typing");
            peer.Send("text", new Dictionary<string, object> { { "text", "de" } });
            peer.Key("Enter");
            peer.Pump(5000, m => Json.Str(m, "type") == "edited");
            Check(stillTyping && !middle.Contains("\"Meta\"") && peer.Text().Contains("this.saveButton.Content = \"Metade\";"),
                "getText while a text is typed: the field keeps the keyboard, the text before it, the whole text after Enter");
            r = peer.Request("getText", new Dictionary<string, object> { { "commit", true } });
            Check(Json.Bool(r, "ok"), "getText with commit");
            peer.Request("undo");
            text = peer.Text();

            // Ctrl+Z on the page: asked of the editor; in a field: the field's own
            peer.Key("Escape");
            peer.Events.Clear();
            peer.Key("z", ctrl: true);
            Dictionary<string, object> command = peer.Pump(3000, m => Json.Str(m, "type") == "command");
            Check(command != null && Json.Str(command, "command") == "undo" && Json.Num(command, "count") == 1 && Normal(peer.Text()) == Normal(text), "Ctrl+Z on the page: command undo 1 to the editor, the view unchanged");
            peer.Key("F2");
            peer.Pump(3000, m => Json.Str(m, "type") == "state" && Json.Bool(m, "typing"));
            peer.Send("text", new Dictionary<string, object> { { "text", "xyz" } });
            peer.Events.Clear();
            peer.Key("z", ctrl: true);
            command = peer.Pump(1000, m => Json.Str(m, "type") == "command");
            bool typing = Json.Bool(peer.State, "typing");
            peer.Key("Escape");
            peer.Pump(2000, m => Json.Str(m, "type") == "state" && !Json.Bool(m, "typing"));
            Check(command == null && typing && Normal(peer.Text()) == Normal(text), "Ctrl+Z in a field: no command, the field kept it; Esc: the view unchanged");

            // a handler: beforeWrite accepted, then refused
            peer.AcceptWrites = true;
            peer.WritesAsked.Clear();
            peer.DoubleClick(at(acceptedName).Value);
            Dictionary<string, object> code = peer.Pump(10000, m => Json.Str(m, "type") == "openCode");
            Check(peer.WritesAsked.Count > 0 && code != null && Json.Num(code, "line") > 0 && TextFile.Read(behind).Contains(acceptedName + "_") && peer.Text().Contains("+= this." + acceptedName + "_"),
                "a double click on " + acceptedName + ": beforeWrite " + peer.WritesAsked.Count + " (accepted), openCode line " + Json.Num(code, "line") + ", the handler in the code-behind and the view");
            peer.DoubleClick(cancel.Value);
            code = peer.Pump(10000, m => Json.Str(m, "type") == "openCode");
            Check(code != null && Json.Num(code, "line") > 0, "a double click on Cancel, whose handler is there: openCode line " + Json.Num(code, "line"));
            peer.AcceptWrites = false;
            peer.WritesAsked.Clear();
            string behindBefore = TextFile.Read(behind), viewBefore = peer.Text();
            peer.DoubleClick(at(refusedName).Value);
            code = peer.Pump(3000, m => Json.Str(m, "type") == "openCode");
            Check(peer.WritesAsked.Count > 0 && code == null && TextFile.Read(behind) == behindBefore && Normal(peer.Text()) == Normal(viewBefore),
                "a double click on " + refusedName + ": beforeWrite " + peer.WritesAsked.Count + " (refused), no openCode, the code-behind and the view as they were");
            peer.AcceptWrites = true;

            // the file changed by another program, reload, open with a text
            peer.Events.Clear();
            File.WriteAllText(file, TextFile.Read(file).Replace("\"Salvar ação\"", "\"Fora\""), new UTF8Encoding(true));
            Dictionary<string, object> changed = peer.Pump(5000, m => Json.Str(m, "type") == "changedOnDisk");
            Check(changed != null && !peer.Text().Contains("\"Fora\""), "the file changed by another program: changedOnDisk, the view not read again");
            r = peer.Request("reload");
            Check(Json.Bool(r, "ok") && peer.Text().Contains("this.saveButton.Content = \"Fora\";"), "reload: the change read");
            string given = peer.Text().Replace("\"Fora\"", "\"Por texto\"");
            r = peer.Request("open", new Dictionary<string, object> { { "path", file }, { "text", given }, { "width", W }, { "height", H }, { "scale", 1 } }, 30000);
            peer.Pump(2000, m => Json.Str(m, "type") == "state" && Json.Bool(m, "dirty"));
            Check(Json.Bool(r, "ok") && peer.Text().Contains("\"Por texto\"") && Json.Bool(peer.State, "dirty"), "open with a text: the text in place of the file, dirty");

            // no new frame before the ack
            peer.Pump(500, m => false);
            peer.AutoAck = false;
            peer.Move(save.Value);
            peer.Move(cancel.Value);
            Dictionary<string, object> held = peer.Pump(3000, m => Json.Str(m, "type") == "frame");
            int before = peer.Frames;
            for (int i = 0; i <= 10; i++) { peer.Move(i % 2 == 0 ? save.Value : cancel.Value); Thread.Sleep(30); }   // ends over Save: not the frame held
            peer.Pump(800, m => false);
            int during = peer.Frames - before;
            if (held != null) peer.Send("ack", new Dictionary<string, object> { { "frame", Json.Num(held, "frame") } });
            Dictionary<string, object> next = peer.Pump(3000, m => Json.Str(m, "type") == "frame");
            Check(held != null && during == 0 && next != null, "a frame not acked: no other for 0.8 s while the mouse moved (" + during + "); after the ack, the next one");
            peer.AutoAck = true;
            if (next != null) peer.Send("ack", new Dictionary<string, object> { { "frame", Json.Num(next, "frame") } });

            // a refresh while a frame waits for its ack (the tab was hidden): the wait ends, a complete frame comes, and the
            // ack of the frame before, coming late, is left out
            peer.Pump(500, m => false);
            peer.AutoAck = false;
            peer.Move(cancel.Value);
            held = peer.Pump(3000, m => Json.Str(m, "type") == "frame");
            peer.Send("refresh");
            Dictionary<string, object> whole = peer.Pump(3000, m => Json.Str(m, "type") == "frame");
            Check(held != null && whole != null && Json.Num(whole, "width") == W && Json.Num(whole, "height") == H, "a refresh while a frame waits for its ack: a complete frame at once");
            if (held != null) peer.Send("ack", new Dictionary<string, object> { { "frame", Json.Num(held, "frame") } });
            before = peer.Frames;
            peer.Move(save.Value);
            peer.Pump(800, m => false);
            during = peer.Frames - before;
            if (whole != null) peer.Send("ack", new Dictionary<string, object> { { "frame", Json.Num(whole, "frame") } });
            next = peer.Pump(3000, m => Json.Str(m, "type") == "frame");
            Check(whole != null && during == 0 && next != null, "the late ack of the frame before the refresh is left out (" + during + " frames); the ack of the refresh lets the next come");
            peer.AutoAck = true;
            if (next != null) peer.Send("ack", new Dictionary<string, object> { { "frame", Json.Num(next, "frame") } });

            // the mouse leaves the view: a row of the toolbox loses its hover
            peer.Move(new ScottPlot.Pixel(100, 300));
            peer.Pump(800, m => false);
            peer.Send("mouse", new Dictionary<string, object> { { "kind", "leave" } });
            Dictionary<string, object> left = peer.Pump(3000, m => Json.Str(m, "type") == "frame");
            Check(left != null, "mouse leave: the row of the toolbox under the mouse drawn again without its hover");

            // the view loses the keyboard (focus false: Input.Reset), then has it again: a click still works
            peer.Send("focus", new Dictionary<string, object> { { "focused", false } });
            peer.Send("focus", new Dictionary<string, object> { { "focused", true } });
            peer.Click(save.Value);
            peer.Key("F2");
            bool typed = peer.Pump(3000, m => Json.Str(m, "type") == "state" && Json.Bool(m, "typing")) != null || Json.Bool(peer.State, "typing");
            peer.Key("Escape");
            Check(typed, "focus false then true: the input reset, a click and F2 work after it");
        }

        // the editor's side of the pipe
        private sealed class Peer
        {
            private readonly NamedPipeServerStream pipe;
            private readonly Channel channel;
            private readonly BlockingCollection<Message> inbox = new BlockingCollection<Message>();
            private int nextId;
            private int[] image;
            private int iw, ih;

            public Dictionary<string, object> State = new Dictionary<string, object>();
            public readonly List<Dictionary<string, object>> Events = new List<Dictionary<string, object>>();
            public readonly List<string> WritesAsked = new List<string>();
            public bool AutoAck = true, AcceptWrites = true, CompareNext;
            public bool? SameAsBefore;
            public int Differ, Frames;

            public Peer(NamedPipeServerStream pipe)
            {
                this.pipe = pipe;
                channel = new Channel(pipe);
                var reader = new Thread(() =>
                {
                    try { Message m; while ((m = channel.Read()) != null) inbox.Add(m); }
                    catch (Exception) { }
                    inbox.CompleteAdding();
                }) { IsBackground = true };
                reader.Start();
            }

            public void Close() { pipe.Dispose(); }

            public void Send(string type, Dictionary<string, object> fields = null)
            {
                var o = new Dictionary<string, object> { { "type", type } };
                if (fields != null) foreach (KeyValuePair<string, object> f in fields) o[f.Key] = f.Value;
                channel.Write(Json.Write(o));
            }

            public Dictionary<string, object> Request(string type, Dictionary<string, object> fields = null, int timeout = 15000)
            {
                int id = ++nextId;
                var o = new Dictionary<string, object> { { "id", id } };
                if (fields != null) foreach (KeyValuePair<string, object> f in fields) o[f.Key] = f.Value;
                Send(type, o);
                Dictionary<string, object> r = Pump(timeout, m => Json.Str(m, "type") == "reply" && Json.Num(m, "id") == id);
                if (r == null) throw new TimeoutException("no reply to " + type + " in " + timeout + " ms; the last state: " + Json.Write(State) + "; events: " + string.Join(" ", Events.Select(e => Json.Str(e, "type"))) + "; frames " + Frames);
                return r;
            }

            public string Text()
            {
                Dictionary<string, object> r = Request("getText");
                return Json.Str(r, "text") ?? "";
            }

            // the messages that come, handled, until one is what is waited for (null: the time ran out)
            public Dictionary<string, object> Pump(int ms, Func<Dictionary<string, object>, bool> until)
            {
                var clock = Stopwatch.StartNew();
                while (true)
                {
                    int left = ms - (int)clock.ElapsedMilliseconds;
                    if (left < 0) return null;
                    Message m;
                    try { if (!inbox.TryTake(out m, left)) return null; }
                    catch (InvalidOperationException) { return null; }
                    var o = Json.Parse(m.Json) as Dictionary<string, object>;
                    Handle(o, m.Binary);
                    if (until(o)) return o;
                }
            }

            private void Handle(Dictionary<string, object> o, byte[] binary)
            {
                switch (Json.Str(o, "type"))
                {
                    case "frame":
                        Frames++;
                        int x = (int)Json.Num(o, "x"), y = (int)Json.Num(o, "y"), w = (int)Json.Num(o, "width"), h = (int)Json.Num(o, "height");
                        int fw = (int)Json.Num(o, "figureWidth"), fh = (int)Json.Num(o, "figureHeight");
                        if (image == null || fw != iw || fh != ih) { image = new int[fw * fh]; iw = fw; ih = fh; }
                        int[] before = CompareNext ? (int[])image.Clone() : null;
                        var pixels = new byte[w * h * 4];
                        using (var z = new DeflateStream(new MemoryStream(binary), CompressionMode.Decompress))
                        {
                            int got = 0, n;
                            while (got < pixels.Length && (n = z.Read(pixels, got, pixels.Length - got)) > 0) got += n;
                        }
                        for (int row = 0; row < h; row++) Buffer.BlockCopy(pixels, row * w * 4, image, ((y + row) * iw + x) * 4, w * 4);
                        if (before != null)
                        {
                            CompareNext = false;
                            Differ = 0;
                            for (int i = 0; i < image.Length; i++) if (image[i] != before[i]) Differ++;
                            SameAsBefore = Differ == 0;
                        }
                        if (AutoAck) Send("ack", new Dictionary<string, object> { { "frame", Json.Num(o, "frame") } });
                        break;
                    case "beforeWrite":
                        WritesAsked.Add(Json.Str(o, "path"));
                        channel.Write(Json.Write(new Dictionary<string, object> { { "type", "reply" }, { "id", o["id"] }, { "ok", AcceptWrites }, { "error", AcceptWrites ? null : "refused by the test" } }));
                        break;
                    case "state": State = o; break;
                    default: Events.Add(o); break;
                }
            }

            public void Move(ScottPlot.Pixel p) { Send("mouse", new Dictionary<string, object> { { "kind", "move" }, { "x", p.X }, { "y", p.Y }, { "button", 0 } }); }

            public void Click(ScottPlot.Pixel p)
            {
                Move(p);
                foreach (string kind in new[] { "down", "up" }) Send("mouse", new Dictionary<string, object> { { "kind", kind }, { "x", p.X }, { "y", p.Y }, { "button", 0 } });
                Text();   // done before what follows is looked at
            }

            public void DoubleClick(ScottPlot.Pixel p)
            {
                Move(p);
                foreach (string kind in new[] { "down", "up", "down", "up" }) Send("mouse", new Dictionary<string, object> { { "kind", kind }, { "x", p.X }, { "y", p.Y }, { "button", 0 } });
            }

            public void Key(string key, bool ctrl = false, bool shift = false)
            {
                foreach (string kind in new[] { "down", "up" }) Send("key", new Dictionary<string, object> { { "kind", kind }, { "key", key }, { "ctrl", ctrl }, { "shift", shift }, { "alt", false } });
            }

            private static readonly Regex Under = new Regex(@"(\S+) \(([^)]+)\)   -?\d+ × -?\d+   at -?\d+, -?\d+");

            // what the status bar says is under the mouse at each point of a grid: coarse, then fine where the page is
            public Dictionary<string, List<ScottPlot.Pixel>> Scan(int w, int h)
            {
                var found = new Dictionary<string, List<ScottPlot.Pixel>>();
                float left = w, top = h, right = 0, bottom = 0;
                Action<float, float> probe = (x, y) =>
                {
                    Move(new ScottPlot.Pixel(x, y));
                    Text();   // a barrier: the state of the move came before the reply
                    Match m = Under.Match(Json.Str(State, "status") ?? "");
                    if (!m.Success) return;
                    string name = m.Groups[1].Value;
                    if (!found.ContainsKey(name)) found[name] = new List<ScottPlot.Pixel>();
                    found[name].Add(new ScottPlot.Pixel(x, y));
                    left = Math.Min(left, x); top = Math.Min(top, y); right = Math.Max(right, x); bottom = Math.Max(bottom, y);
                };
                for (float y = 20; y < h; y += 40) for (float x = 20; x < w; x += 40) probe(x, y);
                if (right <= left) return found;
                found.Clear();
                for (float y = Math.Max(2, top - 40); y <= Math.Min(h - 2, bottom + 40); y += 8)
                    for (float x = Math.Max(2, left - 40); x <= Math.Min(w - 2, right + 40); x += 8) probe(x, y);
                return found;
            }
        }
    }
}
