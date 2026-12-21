using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Runtime.ExceptionServices;
using System.Threading;

namespace AtlasPlot.Native
{
    /// <summary>
    /// The message loop of native windows (<see cref="NativeForm"/>, <see cref="FigureForm"/>), with no Windows Forms:
    /// <see cref="Run(NativeForm)"/> shows a window and dispatches messages until it closes. Like WinForms'
    /// Application, it runs on the thread that called it (mark Main <c>[STAThread]</c>, which file dialogs and the
    /// clipboard want), and code from other threads gets back to it with <see cref="BeginInvoke"/> or
    /// <see cref="Invoke"/>; <c>await</c> in that thread comes back to it too (<see cref="SynchronizationContext"/>).
    /// </summary>
    public static class NativeApplication
    {
        private const uint WM_INVOKE = Win32.WM_APP + 1;
        private static readonly ConcurrentQueue<Action> queue = new ConcurrentQueue<Action>();
        private static int posted;
        private static IntPtr messageWindow;
        private static int uiThread;
        private static ExceptionDispatchInfo pending;
        private static readonly List<NativeForm> openForms = new List<NativeForm>();

        /// <summary>The windows open now, in the order they were created.</summary>
        public static IReadOnlyList<NativeForm> OpenForms { get { return openForms; } }

        /// <summary>
        /// Raised when code run by a window (a message, a timer, an invoked action) throws. Without a handler the
        /// exception leaves <see cref="Run(NativeForm)"/>; with one, the loop goes on.
        /// </summary>
        public static event EventHandler<ThreadExceptionEventArgs> ThreadException;

        /// <summary>True on the thread that runs the windows (the first one to create a window or call Run).</summary>
        public static bool IsUiThread { get { return uiThread == Thread.CurrentThread.ManagedThreadId; } }

        /// <summary>
        /// True (the default) for windows sharp on scaled screens (125%, 150%...): the program tells Windows it scales
        /// itself, per monitor, and the windows draw at the screen's resolution with everything as large as Windows
        /// scales the rest (<see cref="NativeForm.DpiScale"/>). False lets Windows stretch them, blurred. Set it before
        /// the first window; a manifest that says otherwise wins.
        /// </summary>
        public static bool HighDpi { get; set; } = true;

        private static void SetDpiAwareness()
        {
            if (!HighDpi) return;
            try { if (Win32.SetProcessDpiAwarenessContext(new IntPtr(-4))) return; }   // per monitor v2 (Windows 10 1703)
            catch (EntryPointNotFoundException) { }
            try { if (Win32.SetProcessDpiAwareness(2) == 0) return; }                   // per monitor (Windows 8.1)
            catch (DllNotFoundException) { }
            catch (EntryPointNotFoundException) { }
            try { Win32.SetProcessDPIAware(); }                                         // the system's (Vista)
            catch (EntryPointNotFoundException) { }
        }

        /// <summary>Shows <paramref name="mainForm"/> and runs the message loop until it is closed (or <see cref="Exit"/>).</summary>
        public static void Run(NativeForm mainForm)
        {
            if (mainForm == null) throw new ArgumentNullException(nameof(mainForm));
            EventHandler closed = null;
            closed = (s, e) => { mainForm.Closed -= closed; Win32.PostQuitMessage(0); };
            mainForm.Closed += closed;
            mainForm.Show();
            Run();
        }

        /// <summary>Runs the message loop until <see cref="Exit"/> is called (or the last window that asked for it closes).</summary>
        public static void Run()
        {
            Initialize();
            SynchronizationContext previous = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(new NativeSynchronizationContext());
            try
            {
                Win32.MSG msg;
                while (Win32.GetMessage(out msg, IntPtr.Zero, 0, 0) > 0)
                {
                    Win32.TranslateMessage(ref msg);
                    Win32.DispatchMessage(ref msg);
                    ThrowPending();
                }
            }
            finally
            {
                SynchronizationContext.SetSynchronizationContext(previous);
            }
        }

        /// <summary>Ends <see cref="Run()"/>; from any thread.</summary>
        public static void Exit()
        {
            if (IsUiThread) Win32.PostQuitMessage(0);
            else BeginInvoke(() => Win32.PostQuitMessage(0));
        }

        // a nested loop for a modal window: until done() or WM_QUIT (posted again for the outer loop)
        internal static void RunModal(Func<bool> done)
        {
            Win32.MSG msg;
            while (!done())
            {
                int got = Win32.GetMessage(out msg, IntPtr.Zero, 0, 0);
                if (got == 0) { Win32.PostQuitMessage((int)msg.wParam); return; }
                if (got < 0) return;
                Win32.TranslateMessage(ref msg);
                Win32.DispatchMessage(ref msg);
                ThrowPending();
            }
        }

        /// <summary>Handles the messages waiting now and returns (a long job on the window's thread can call it now and then).</summary>
        public static void DoEvents()
        {
            Initialize();
            Win32.MSG msg;
            while (Win32.PeekMessage(out msg, IntPtr.Zero, 0, 0, Win32.PM_REMOVE))
            {
                if (msg.message == Win32.WM_QUIT)
                {
                    Win32.PostQuitMessage((int)msg.wParam);   // for Run to see
                    break;
                }
                Win32.TranslateMessage(ref msg);
                Win32.DispatchMessage(ref msg);
                ThrowPending();
            }
        }

        /// <summary>Runs <paramref name="action"/> on the windows' thread, later; from any thread.</summary>
        public static void BeginInvoke(Action action)
        {
            if (action == null) return;
            queue.Enqueue(action);
            // (before the first window there is no message window yet: Initialize posts what waits)
            if (messageWindow != IntPtr.Zero && Interlocked.Exchange(ref posted, 1) == 0)
                Win32.PostMessage(messageWindow, WM_INVOKE, IntPtr.Zero, IntPtr.Zero);
        }

        /// <summary>Runs <paramref name="action"/> on the windows' thread and waits for it (at once on that thread).</summary>
        public static void Invoke(Action action)
        {
            if (action == null) return;
            if (IsUiThread || messageWindow == IntPtr.Zero) { action(); return; }
            Exception failure = null;
            using (var done = new ManualResetEventSlim())
            {
                BeginInvoke(() =>
                {
                    try { action(); }
                    catch (Exception ex) { failure = ex; }
                    finally { done.Set(); }
                });
                done.Wait();
            }
            if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();
        }

        // the thread that runs the windows, and the hidden window that receives the invoked actions
        internal static void Initialize()
        {
            if (messageWindow != IntPtr.Zero) return;
            uiThread = Thread.CurrentThread.ManagedThreadId;
            SetDpiAwareness();
            messageWindow = NativeForm.CreateMessageWindow(MessageWindowProc);
            if (!queue.IsEmpty) BeginInvoke(() => { });   // actions queued before the window existed
        }

        private static IntPtr MessageWindowProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
        {
            if (msg != WM_INVOKE) return Win32.DefWindowProc(hWnd, msg, wParam, lParam);
            Interlocked.Exchange(ref posted, 0);
            Action action;
            int count = queue.Count;   // the ones queued meanwhile wait for the next message: the loop stays responsive
            while (count-- > 0 && queue.TryDequeue(out action))
            {
                try { action(); }
                catch (Exception ex) { Report(ex); }
            }
            if (!queue.IsEmpty && Interlocked.Exchange(ref posted, 1) == 0) Win32.PostMessage(messageWindow, WM_INVOKE, IntPtr.Zero, IntPtr.Zero);
            return IntPtr.Zero;
        }

        internal static void Opened(NativeForm form) { openForms.Add(form); }

        internal static void Closed(NativeForm form) { openForms.Remove(form); }

        // an exception thrown in a window procedure cannot cross the native frames: it goes to ThreadException, or
        // leaves the message loop once the message is dispatched
        internal static void Report(Exception ex)
        {
            EventHandler<ThreadExceptionEventArgs> handler = ThreadException;
            if (handler != null) { handler(null, new ThreadExceptionEventArgs(ex)); return; }
            if (pending == null) pending = ExceptionDispatchInfo.Capture(ex);
        }

        private static void ThrowPending()
        {
            ExceptionDispatchInfo e = pending;
            if (e == null) return;
            pending = null;
            e.Throw();
        }

        private sealed class NativeSynchronizationContext : SynchronizationContext
        {
            public override void Post(SendOrPostCallback d, object state) { BeginInvoke(() => d(state)); }

            public override void Send(SendOrPostCallback d, object state) { Invoke(() => d(state)); }

            public override SynchronizationContext CreateCopy() { return this; }
        }
    }
}
