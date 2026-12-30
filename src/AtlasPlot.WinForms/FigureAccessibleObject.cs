using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using AtlasPlot.Automation;
using AtlasPlot.Interactivity;

namespace AtlasPlot.WinForms
{
    /// <summary>
    /// The figure for a screen reader: Windows asks the surface, the control that has the keyboard, for it. Its children are
    /// the elements of the figure, whose value and place are asked of them each time.
    /// </summary>
    internal sealed class FigureAccessibleObject : Control.ControlAccessibleObject
    {
        private readonly FigureHost host;
        private readonly Func<float> scale;
        private readonly Action<AccessibleEvents, int> notify;
        private readonly Control surface;
        private IReadOnlyList<AutomationPeer> peers = new AutomationPeer[0];

        public FigureAccessibleObject(Control surface, FigureHost host, Func<float> scale, Action<AccessibleEvents, int> notify) : base(surface)
        {
            this.surface = surface;
            this.host = host;
            this.scale = scale;
            this.notify = notify;
            host.Automation.FocusChanged += p => Tell(AccessibleEvents.Focus, p);
            host.Automation.ValueChanged += p => Tell(p.GetIsChecked().HasValue || p.GetIsExpanded().HasValue ? AccessibleEvents.StateChange : AccessibleEvents.ValueChange, p);
            host.Automation.Announced += text =>
            {
                if (surface.IsDisposed || !surface.IsHandleCreated) return;
                peers = host.Automation.Flat();
                for (int i = 0; i < peers.Count; i++) if (peers[i].GetAutomationControlType() == AutomationControlType.ToolTip) notify(AccessibleEvents.SystemAlert, i);
            };
        }

        private void Tell(AccessibleEvents what, AutomationPeer peer)
        {
            if (peer == null || surface.IsDisposed || !surface.IsHandleCreated) return;
            peers = host.Automation.Flat();
            int i = IndexOf(peer);
            if (i >= 0) notify(what, i);
        }

        private int IndexOf(AutomationPeer peer)
        {
            for (int i = 0; i < peers.Count; i++) if (peers[i] == peer) return i;
            return -1;
        }

        public override string Name { get { string own = surface.Parent == null ? null : surface.Parent.AccessibleName; return string.IsNullOrEmpty(own) ? host.Automation.Name : own; } set { } }

        public override AccessibleRole Role { get { return AccessibleRole.Grouping; } }

        public override int GetChildCount()
        {
            peers = host.Automation.Flat();
            return peers.Count;
        }

        public override AccessibleObject GetChild(int index)
        {
            return index >= 0 && index < peers.Count ? new Element(this, peers[index], index) : null;
        }

        public override AccessibleObject GetFocused()
        {
            if (!surface.Focused) return null;
            AutomationPeer focused = host.Automation.Focused;
            if (focused == null) return this;
            peers = host.Automation.Flat();
            return GetChild(IndexOf(focused)) ?? this;
        }

        public override AccessibleObject HitTest(int x, int y)
        {
            peers = host.Automation.Flat();
            for (int i = peers.Count - 1; i >= 0; i--)
                if (ToScreen(peers[i]).Contains(x, y)) return GetChild(i);
            return surface.RectangleToScreen(surface.ClientRectangle).Contains(x, y) ? this : null;
        }

        private Rectangle ToScreen(AutomationPeer peer)
        {
            ScottPlot.PixelRect r = peer.GetBoundingRectangle();
            float s = scale();
            if (float.IsNaN(r.Left) || surface.IsDisposed) return Rectangle.Empty;
            return surface.RectangleToScreen(Rectangle.Round(RectangleF.FromLTRB(r.Left * s, r.Top * s, r.Right * s, r.Bottom * s)));
        }

        private sealed class Element : AccessibleObject
        {
            private readonly FigureAccessibleObject owner;
            private readonly AutomationPeer peer;
            private readonly int index;

            public Element(FigureAccessibleObject owner, AutomationPeer peer, int index)
            {
                this.owner = owner;
                this.peer = peer;
                this.index = index;
            }

            private T Ask<T>(Func<T> ask) { return owner.host.Automation.Ask(ask); }

            public override AccessibleObject Parent { get { return owner; } }
            public override string Name { get { return Ask(peer.GetName); } set { } }
            public override string Description { get { return Ask(peer.GetHelpText); } }
            public override string DefaultAction { get { return Ask(peer.GetDefaultAction); } }
            public override void DoDefaultAction() { owner.host.Automation.Act(peer.Invoke); }
            public override Rectangle Bounds { get { return Ask(() => owner.ToScreen(peer)); } }
            public override AccessibleObject GetFocused() { return Ask(peer.HasKeyboardFocus) ? this : null; }

            public override string Value
            {
                get { return Ask(peer.GetValue); }
                set { owner.host.Automation.Act(() => peer.SetValue(value)); }
            }

            public override AccessibleObject Navigate(AccessibleNavigation direction)
            {
                switch (direction)
                {
                    case AccessibleNavigation.Next: case AccessibleNavigation.Down: case AccessibleNavigation.Right: return owner.GetChild(index + 1);
                    case AccessibleNavigation.Previous: case AccessibleNavigation.Up: case AccessibleNavigation.Left: return owner.GetChild(index - 1);
                    default: return null;
                }
            }

            public override void Select(AccessibleSelection flags)
            {
                if ((flags & AccessibleSelection.TakeFocus) == 0) return;
                owner.surface.Focus();
                owner.host.Automation.Act(() => { peer.SetFocus(); return true; });
            }

            public override AccessibleStates State
            {
                get
                {
                    return Ask(() =>
                    {
                        AccessibleStates s = AccessibleStates.None;
                        bool? on = peer.GetIsChecked(), open = peer.GetIsExpanded();
                        if (on == true) s |= AccessibleStates.Checked;
                        if (open.HasValue) s |= open.Value ? AccessibleStates.Expanded : AccessibleStates.Collapsed;
                        if (!peer.IsEnabled()) s |= AccessibleStates.Unavailable;
                        if (peer.IsKeyboardFocusable()) s |= AccessibleStates.Focusable;
                        if (peer.HasKeyboardFocus()) s |= AccessibleStates.Focused;
                        if (peer.IsReadOnly && peer.GetValue() != null) s |= AccessibleStates.ReadOnly;
                        if (peer.IsPassword) s |= AccessibleStates.Protected;
                        return s;
                    });
                }
            }

            public override AccessibleRole Role
            {
                get
                {
                    switch (Ask(peer.GetAutomationControlType))
                    {
                        case AutomationControlType.Button: return AccessibleRole.PushButton;
                        case AutomationControlType.Hyperlink: return AccessibleRole.Link;
                        case AutomationControlType.Calendar: case AutomationControlType.ComboBox: return AccessibleRole.DropList;
                        case AutomationControlType.CheckBox: return AccessibleRole.CheckButton;
                        case AutomationControlType.Edit: return AccessibleRole.Text;
                        case AutomationControlType.Group: return AccessibleRole.Grouping;
                        case AutomationControlType.Image: return AccessibleRole.Chart;
                        case AutomationControlType.List: return AccessibleRole.List;
                        case AutomationControlType.Menu: return AccessibleRole.MenuBar;
                        case AutomationControlType.MenuItem: return AccessibleRole.MenuItem;
                        case AutomationControlType.ProgressBar: return AccessibleRole.ProgressBar;
                        case AutomationControlType.RadioButton: return AccessibleRole.RadioButton;
                        case AutomationControlType.Slider: return AccessibleRole.Slider;
                        case AutomationControlType.Spinner: return AccessibleRole.SpinButton;
                        case AutomationControlType.StatusBar: return AccessibleRole.StatusBar;
                        case AutomationControlType.TabItem: return AccessibleRole.PageTab;
                        case AutomationControlType.Text: return AccessibleRole.StaticText;
                        case AutomationControlType.TitleBar: return AccessibleRole.TitleBar;
                        case AutomationControlType.ToolBar: return AccessibleRole.ToolBar;
                        case AutomationControlType.ToolTip: return AccessibleRole.Alert;
                        case AutomationControlType.Tree: return AccessibleRole.Outline;
                        case AutomationControlType.Window: return AccessibleRole.Dialog;
                        default: return AccessibleRole.Client;
                    }
                }
            }
        }
    }
}
