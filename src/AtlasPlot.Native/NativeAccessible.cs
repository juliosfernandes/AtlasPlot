using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using AtlasPlot.Automation;
using AtlasPlot.Interactivity;

namespace AtlasPlot.Native
{
    /// <summary>Active Accessibility's interface, which Windows' screen readers talk to (UI Automation too, through its bridge).</summary>
    [ComImport, Guid("618736e0-3c3d-11cf-810c-00aa00389b71"), InterfaceType(ComInterfaceType.InterfaceIsDual)]
    internal interface IAccessible
    {
        [return: MarshalAs(UnmanagedType.IDispatch)] object get_accParent();
        int get_accChildCount();
        [return: MarshalAs(UnmanagedType.IDispatch)] object get_accChild([MarshalAs(UnmanagedType.Struct)] object child);
        [return: MarshalAs(UnmanagedType.BStr)] string get_accName([MarshalAs(UnmanagedType.Struct)] object child);
        [return: MarshalAs(UnmanagedType.BStr)] string get_accValue([MarshalAs(UnmanagedType.Struct)] object child);
        [return: MarshalAs(UnmanagedType.BStr)] string get_accDescription([MarshalAs(UnmanagedType.Struct)] object child);
        [return: MarshalAs(UnmanagedType.Struct)] object get_accRole([MarshalAs(UnmanagedType.Struct)] object child);
        [return: MarshalAs(UnmanagedType.Struct)] object get_accState([MarshalAs(UnmanagedType.Struct)] object child);
        [return: MarshalAs(UnmanagedType.BStr)] string get_accHelp([MarshalAs(UnmanagedType.Struct)] object child);
        int get_accHelpTopic([MarshalAs(UnmanagedType.BStr)] out string helpFile, [MarshalAs(UnmanagedType.Struct)] object child);
        [return: MarshalAs(UnmanagedType.BStr)] string get_accKeyboardShortcut([MarshalAs(UnmanagedType.Struct)] object child);
        [return: MarshalAs(UnmanagedType.Struct)] object get_accFocus();
        [return: MarshalAs(UnmanagedType.Struct)] object get_accSelection();
        [return: MarshalAs(UnmanagedType.BStr)] string get_accDefaultAction([MarshalAs(UnmanagedType.Struct)] object child);
        void accSelect(int flags, [MarshalAs(UnmanagedType.Struct)] object child);
        void accLocation(out int left, out int top, out int width, out int height, [MarshalAs(UnmanagedType.Struct)] object child);
        [return: MarshalAs(UnmanagedType.Struct)] object accNavigate(int direction, [MarshalAs(UnmanagedType.Struct)] object start);
        [return: MarshalAs(UnmanagedType.Struct)] object accHitTest(int x, int y);
        void accDoDefaultAction([MarshalAs(UnmanagedType.Struct)] object child);
        void put_accName([MarshalAs(UnmanagedType.Struct)] object child, [MarshalAs(UnmanagedType.BStr)] string name);
        void put_accValue([MarshalAs(UnmanagedType.Struct)] object child, [MarshalAs(UnmanagedType.BStr)] string value);
    }

    /// <summary>
    /// The figure of a <see cref="FigureForm"/> for a screen reader: child 0 is the figure, and 1, 2, ... its elements as they were
    /// when the reader last counted them (or was told of one).
    /// </summary>
    [ComVisible(true), ClassInterface(ClassInterfaceType.None)]
    internal sealed class NativeAccessible : IAccessible
    {
        private const int ObjectClient = -4;   // OBJID_CLIENT
        private static Guid iid = typeof(IAccessible).GUID;

        [DllImport("oleacc.dll")] private static extern IntPtr LresultFromObject(ref Guid iid, IntPtr wParam, IntPtr unknown);
        [DllImport("oleacc.dll")] private static extern int CreateStdAccessibleObject(IntPtr window, int id, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out object accessible);
        [DllImport("user32.dll")] private static extern void NotifyWinEvent(uint what, IntPtr window, int id, int child);
        [DllImport("user32.dll")] private static extern bool ClientToScreen(IntPtr window, ref Win32.POINT point);

        private readonly IntPtr window;
        private readonly FigureHost host;
        private readonly Func<float> scale;
        private IReadOnlyList<AutomationPeer> peers = new AutomationPeer[0];
        private IAccessible standard;

        public NativeAccessible(IntPtr window, FigureHost host, Func<float> scale)
        {
            this.window = window;
            this.host = host;
            this.scale = scale;
            host.Automation.FocusChanged += p => Tell(0x8005, p);
            host.Automation.ValueChanged += p => Tell(p.GetIsChecked().HasValue || p.GetIsExpanded().HasValue ? 0x800Au : 0x800Eu, p);
            host.Automation.Announced += text =>
            {
                peers = host.Automation.Flat();
                for (int i = 0; i < peers.Count; i++) if (peers[i].GetAutomationControlType() == AutomationControlType.ToolTip) NotifyWinEvent(0x0002, window, ObjectClient, i + 1);
            };
        }

        /// <summary>The answer to WM_GETOBJECT, or null when it asks for something else (the window's frame).</summary>
        public IntPtr? Answer(IntPtr wParam, IntPtr lParam)
        {
            if (unchecked((int)lParam.ToInt64()) != ObjectClient) return null;
            IntPtr unknown = Marshal.GetIUnknownForObject(this);
            try { return LresultFromObject(ref iid, wParam, unknown); }
            finally { Marshal.Release(unknown); }
        }

        private void Tell(uint what, AutomationPeer peer)
        {
            if (peer == null) return;
            peers = host.Automation.Flat();
            int i = IndexOf(peer);
            if (i >= 0) NotifyWinEvent(what, window, ObjectClient, i + 1);
        }

        private int IndexOf(AutomationPeer peer)
        {
            for (int i = 0; i < peers.Count; i++) if (peers[i] == peer) return i;
            return -1;
        }

        // the element a child number stands for, or null: the figure itself
        private AutomationPeer At(object child)
        {
            int id = child is int ? (int)child : 0;
            if (id == 0) return null;
            if (id < 0 || id > peers.Count) throw new ArgumentException("no such child");   // E_INVALIDARG
            return peers[id - 1];
        }

        private T Ask<T>(object child, Func<AutomationPeer, T> ask, T figure)
        {
            AutomationPeer peer = At(child);
            return peer == null ? figure : host.Automation.Ask(() => ask(peer));
        }

        public object get_accParent()
        {
            if (standard == null)
            {
                object made;
                Guid id = iid;
                if (CreateStdAccessibleObject(window, ObjectClient, ref id, out made) != 0) return null;
                standard = made as IAccessible;
            }
            return standard == null ? null : standard.get_accParent();
        }

        public int get_accChildCount()
        {
            peers = host.Automation.Flat();
            return peers.Count;
        }

        public object get_accChild(object child) { return null; }   // they are numbers of this object, no objects of their own
        public string get_accName(object child) { return Ask(child, p => p.GetName(), host.Automation.Name); }
        public string get_accValue(object child) { return Ask(child, p => p.GetValue(), null); }
        public string get_accDescription(object child) { return Ask(child, p => p.GetHelpText(), null); }
        public string get_accHelp(object child) { return null; }
        public int get_accHelpTopic(out string helpFile, object child) { helpFile = null; return 0; }
        public string get_accKeyboardShortcut(object child) { return null; }
        public string get_accDefaultAction(object child) { return Ask(child, p => p.GetDefaultAction(), null); }
        public object get_accSelection() { return null; }
        public void put_accName(object child, string name) { }
        public void put_accValue(object child, string value) { AutomationPeer p = At(child); if (p != null) host.Automation.Act(() => p.SetValue(value)); }
        public void accDoDefaultAction(object child) { AutomationPeer p = At(child); if (p != null) host.Automation.Act(p.Invoke); }

        public object get_accFocus()
        {
            AutomationPeer focused = host.Automation.Focused;
            if (focused == null) return 0;
            peers = host.Automation.Flat();
            return IndexOf(focused) + 1;
        }

        public void accSelect(int flags, object child)
        {
            AutomationPeer p = At(child);
            if (p != null && (flags & 1) != 0) host.Automation.Act(() => { p.SetFocus(); return true; });
        }

        public object accNavigate(int direction, object start)
        {
            int id = start is int ? (int)start : 0;
            switch (direction)
            {
                case 2: case 4: case 5: id++; break;            // down, right, next
                case 1: case 3: case 6: id--; break;            // up, left, previous
                case 7: id = 1; break;                          // the first child
                case 8: id = peers.Count; break;                // the last one
                default: return null;
            }
            return id >= 1 && id <= peers.Count ? (object)id : null;
        }

        public void accLocation(out int left, out int top, out int width, out int height, object child)
        {
            float s = scale();
            ScottPlot.PixelRect r = Ask(child, p => p.GetBoundingRectangle(), new ScottPlot.PixelRect(0, host.Width, host.Height, 0));
            var corner = new Win32.POINT();
            ClientToScreen(window, ref corner);
            bool none = float.IsNaN(r.Left);
            left = corner.x + (none ? 0 : (int)Math.Round(r.Left * s));
            top = corner.y + (none ? 0 : (int)Math.Round(r.Top * s));
            width = none ? 0 : (int)Math.Round(r.Width * s);
            height = none ? 0 : (int)Math.Round(r.Height * s);
        }

        public object accHitTest(int x, int y)
        {
            peers = host.Automation.Flat();
            for (int i = peers.Count; i >= 0; i--)
            {
                int left, top, width, height;
                accLocation(out left, out top, out width, out height, i);
                if (x >= left && x < left + width && y >= top && y < top + height) return i;
            }
            return null;
        }

        public object get_accState(object child)
        {
            return Ask(child, p =>
            {
                int s = 0;
                bool? on = p.GetIsChecked(), open = p.GetIsExpanded();
                if (on == true) s |= 0x10;
                if (open.HasValue) s |= open.Value ? 0x200 : 0x400;
                if (!p.IsEnabled()) s |= 0x1;
                if (p.IsKeyboardFocusable()) s |= 0x100000;
                if (p.HasKeyboardFocus()) s |= 0x4;
                if (p.IsReadOnly && p.GetValue() != null) s |= 0x40;
                if (p.IsPassword) s |= 0x20000000;   // STATE_SYSTEM_PROTECTED
                return s;
            }, 0x100000);
        }

        public object get_accRole(object child)
        {
            return Ask(child, p => Role(p.GetAutomationControlType()), 0x14);
        }

        // the numbers of ROLE_SYSTEM_...
        private static int Role(AutomationControlType type)
        {
            switch (type)
            {
                case AutomationControlType.Button: return 0x2B;
                case AutomationControlType.Hyperlink: return 0x1E;
                case AutomationControlType.Calendar: case AutomationControlType.ComboBox: return 0x2E;
                case AutomationControlType.CheckBox: return 0x2C;
                case AutomationControlType.Edit: return 0x2A;
                case AutomationControlType.Group: return 0x14;
                case AutomationControlType.Image: return 0x11;
                case AutomationControlType.List: return 0x21;
                case AutomationControlType.Menu: return 0x2;
                case AutomationControlType.MenuItem: return 0xC;
                case AutomationControlType.ProgressBar: return 0x30;
                case AutomationControlType.RadioButton: return 0x2D;
                case AutomationControlType.Slider: return 0x33;
                case AutomationControlType.Spinner: return 0x34;
                case AutomationControlType.StatusBar: return 0x17;
                case AutomationControlType.TabItem: return 0x25;
                case AutomationControlType.Text: return 0x29;
                case AutomationControlType.TitleBar: return 0x1;
                case AutomationControlType.ToolBar: return 0x16;
                case AutomationControlType.ToolTip: return 0x8;
                case AutomationControlType.Tree: return 0x23;
                case AutomationControlType.Window: return 0x12;
                default: return 0xA;
            }
        }
    }
}
