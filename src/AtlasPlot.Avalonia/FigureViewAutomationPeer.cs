using System;
using System.Collections.Generic;
using System.Linq;
using AtlasPlot.Interactivity;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.VisualTree;
using ElementPeer = AtlasPlot.Automation.AutomationPeer;
using ElementType = AtlasPlot.Automation.AutomationControlType;
using AutomationTree = AtlasPlot.Automation.AutomationTree;

namespace AtlasPlot.Avalonia
{
    /// <summary>
    /// The figure for a screen reader: its children are the elements of the figure. Avalonia tells readers of the focus of
    /// its own controls only, so the view itself says, as its value, which element of the figure has the keyboard.
    /// </summary>
    internal sealed class FigureViewAutomationPeer : ControlAutomationPeer, IValueProvider
    {
        private readonly FigureHost host;
        private readonly Dictionary<ElementPeer, Child> children = new Dictionary<ElementPeer, Child>();
        private string value = "";

        public FigureViewAutomationPeer(FigureView owner, FigureHost host) : base(owner)
        {
            this.host = host;
            host.Automation.FocusChanged += Read;
            host.Automation.ValueChanged += Read;
            host.Automation.Announced += Say;
        }

        private void Read(ElementPeer peer)
        {
            InvalidateChildren();   // what the figure shows may have changed with it
            Say(host.Automation.Ask(() => AutomationTree.Read(peer)));
        }

        private void Say(string text)
        {
            string before = value;
            value = text;
            if (before != text) RaisePropertyChangedEvent(ValuePatternIdentifiers.ValueProperty, before, text);
        }

        bool IValueProvider.IsReadOnly { get { return true; } }
        string IValueProvider.Value { get { return value; } }
        void IValueProvider.SetValue(string text) { }

        protected override AutomationControlType GetAutomationControlTypeCore() { return AutomationControlType.Group; }

        protected override string GetNameCore()
        {
            string own = base.GetNameCore();
            return string.IsNullOrEmpty(own) ? host.Automation.Name : own;
        }

        protected override IReadOnlyList<AutomationPeer> GetOrCreateChildrenCore() { return Children(host.Automation.Peers(), this); }

        private IReadOnlyList<AutomationPeer> Children(IReadOnlyList<ElementPeer> peers, AutomationPeer parent)
        {
            var result = new List<AutomationPeer>();
            foreach (ElementPeer peer in peers)
            {
                Child child;
                if (!children.TryGetValue(peer, out child)) children[peer] = child = new Child(this, peer, parent);
                result.Add(child);
            }
            // those of elements that went
            if (parent == this)
                foreach (ElementPeer gone in children.Keys.Where(p => p.Owner.Figure != host.Figure).ToList()) children.Remove(gone);
            return result;
        }

        // an element's rectangle in the window
        private Rect Bounds(ElementPeer peer)
        {
            ScottPlot.PixelRect r = peer.GetBoundingRectangle();
            var root = Owner.GetVisualRoot() as Visual;
            if (root == null || float.IsNaN(r.Left)) return default(Rect);
            Matrix? to = Owner.TransformToVisual(root);
            return to.HasValue ? new Rect(r.Left, r.Top, r.Width, r.Height).TransformToAABB(to.Value) : default(Rect);
        }

        private sealed class Child : AutomationPeer
        {
            private readonly FigureViewAutomationPeer view;
            private readonly ElementPeer peer;
            private readonly AutomationPeer parent;
            private IReadOnlyList<AutomationPeer> parts;

            public Child(FigureViewAutomationPeer view, ElementPeer peer, AutomationPeer parent)
            {
                this.view = view;
                this.peer = peer;
                this.parent = parent;
            }

            private AutomationTree Tree { get { return view.host.Automation; } }
            private T Ask<T>(Func<T> ask) { return Tree.Ask(ask); }

            protected override void BringIntoViewCore() { }
            protected override string GetAcceleratorKeyCore() { return null; }
            protected override string GetAccessKeyCore() { return null; }
            protected override string GetAutomationIdCore() { return peer.Owner.Name; }
            protected override Rect GetBoundingRectangleCore() { return Ask(() => view.Bounds(peer)); }
            protected override string GetClassNameCore() { return peer.Owner.GetType().Name; }
            protected override AutomationPeer GetLabeledByCore() { return null; }
            protected override string GetNameCore() { return Ask(peer.GetName); }
            protected override string GetHelpTextCore() { return Ask(peer.GetHelpText); }
            protected override AutomationPeer GetParentCore() { return parent; }
            protected override bool HasKeyboardFocusCore() { return Ask(peer.HasKeyboardFocus); }
            protected override bool IsContentElementCore() { return true; }
            protected override bool IsControlElementCore() { return true; }
            protected override bool IsEnabledCore() { return Ask(peer.IsEnabled); }
            protected override bool IsKeyboardFocusableCore() { return Ask(peer.IsKeyboardFocusable); }
            protected override void SetFocusCore() { view.Owner.Focus(); Tree.Act(() => { peer.SetFocus(); return true; }); }
            protected override bool ShowContextMenuCore() { return false; }
            protected override bool TrySetParent(AutomationPeer newParent) { return true; }

            protected override IReadOnlyList<AutomationPeer> GetOrCreateChildrenCore()
            {
                IReadOnlyList<ElementPeer> of = Ask(peer.GetChildren);
                if (parts == null || parts.Count != of.Count) parts = of.Select(p => (AutomationPeer)new Child(view, p, this)).ToArray();
                return parts;
            }

            protected override AutomationControlType GetAutomationControlTypeCore()
            {
                ElementType type = Ask(peer.GetAutomationControlType);
                AutomationControlType same;
                return Enum.TryParse(type.ToString(), out same) ? same : AutomationControlType.Custom;
            }

            // what a reader may do depends on the element
            protected override object GetProviderCore(Type type)
            {
                double v, min, max;
                if (type == typeof(IToggleProvider)) return Ask(peer.GetIsChecked).HasValue ? new Toggle(this) : null;
                if (type == typeof(IInvokeProvider)) return Ask(peer.GetDefaultAction) != null ? new Press(this) : null;
                if (type == typeof(IRangeValueProvider)) return Ask(() => peer.TryGetRange(out v, out min, out max)) ? new Range(this) : null;
                if (type == typeof(IValueProvider)) return Ask(peer.GetValue) != null ? new Value(this) : null;
                return null;
            }

            private void Invoke()
            {
                if (!Ask(peer.IsEnabled)) throw new ElementNotEnabledException();
                Tree.Act(peer.Invoke);
            }

            private sealed class Toggle : IToggleProvider
            {
                private readonly Child of;
                public Toggle(Child of) { this.of = of; }
                public ToggleState ToggleState { get { return of.Ask(of.peer.GetIsChecked) == true ? ToggleState.On : ToggleState.Off; } }
                void IToggleProvider.Toggle() { of.Invoke(); }
            }

            private sealed class Press : IInvokeProvider
            {
                private readonly Child of;
                public Press(Child of) { this.of = of; }
                public void Invoke() { of.Invoke(); }
            }

            private sealed class Value : IValueProvider
            {
                private readonly Child of;
                public Value(Child of) { this.of = of; }
                public bool IsReadOnly { get { return of.Ask(() => of.peer.IsReadOnly); } }
                string IValueProvider.Value { get { return of.Ask(of.peer.GetValue); } }
                public void SetValue(string text) { of.Tree.Act(() => of.peer.SetValue(text)); }
            }

            private sealed class Range : IRangeValueProvider
            {
                private readonly Child of;
                public Range(Child of) { this.of = of; }

                private double Get(int which)
                {
                    double value = 0, minimum = 0, maximum = 0;
                    of.Ask(() => of.peer.TryGetRange(out value, out minimum, out maximum));
                    return which == 0 ? value : which == 1 ? minimum : maximum;
                }

                public bool IsReadOnly { get { return of.Ask(() => of.peer.IsReadOnly); } }
                public double Value { get { return Get(0); } }
                public double Minimum { get { return Get(1); } }
                public double Maximum { get { return Get(2); } }
                public double SmallChange { get { return (Maximum - Minimum) / 100; } }
                public double LargeChange { get { return (Maximum - Minimum) / 10; } }
                public void SetValue(double value) { of.Tree.Act(() => of.peer.SetValue(value.ToString(System.Globalization.CultureInfo.CurrentCulture))); }
            }
        }
    }
}
