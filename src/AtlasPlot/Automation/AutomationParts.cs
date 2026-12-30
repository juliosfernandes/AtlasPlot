using System;
using System.Collections.Generic;
using System.Linq;
using AtlasPlot.Controls;
using AtlasPlot.Interactivity;
using PixelRect = ScottPlot.PixelRect;

namespace AtlasPlot.Automation
{
    /// <summary>The parts of the elements that draw several things to press: each one with its name and what it does.</summary>
    internal static class AutomationParts
    {
        private static readonly AutomationPeer[] None = new AutomationPeer[0];

        private sealed class Part : AutomationPeer
        {
            private readonly AutomationControlType type;
            private readonly string name, help;
            private readonly Func<bool?> isChecked;
            private readonly Func<bool> isEnabled;
            private readonly Action act;
            private readonly PixelRect? rect;

            public Part(FigureElement owner, AutomationControlType type, string name, Action act, Func<bool?> isChecked = null, Func<bool> isEnabled = null, string help = null, PixelRect? rect = null)
                : base(owner)
            {
                this.type = type;
                this.name = name;
                this.act = act;
                this.isChecked = isChecked;
                this.isEnabled = isEnabled;
                this.help = help;
                this.rect = rect;
            }

            public override AutomationControlType GetAutomationControlType() { return type; }
            internal override string PartName { get { return name; } }
            protected override string GetHelpTextCore() { return help; }
            public override string GetValue() { return null; }
            public override bool? GetIsChecked() { return isChecked == null ? null : isChecked(); }
            public override bool? GetIsExpanded() { return null; }
            public override bool TryGetRange(out double value, out double minimum, out double maximum) { value = minimum = maximum = 0; return false; }
            public override bool IsReadOnly { get { return true; } }
            public override string GetDefaultAction() { return act == null ? null : Localization.Get("Press"); }
            public override bool IsEnabled() { return base.IsEnabled() && (isEnabled == null || isEnabled()); }
            public override bool IsKeyboardFocusable() { return false; }
            public override bool HasKeyboardFocus() { return false; }
            public override PixelRect GetBoundingRectangle() { return rect ?? base.GetBoundingRectangle(); }
            public override IReadOnlyList<AutomationPeer> GetChildren() { return None; }

            public override bool Invoke()
            {
                if (act == null || !IsEnabled()) return false;
                act();
                return true;
            }
        }

        public static IReadOnlyList<AutomationPeer> Of(FigureElement e)
        {
            var radios = e as RadioGroup;
            if (radios != null) return Options(e, radios.Items, () => radios.SelectedIndex, i => radios.SelectedIndex = i);
            var segments = e as SegmentedControl;
            if (segments != null) return Options(e, segments.Items, () => segments.SelectedIndex, i => segments.SelectedIndex = i);
            var chips = e as ChipGroup;
            if (chips != null) return chips.Chips.Select(c => (AutomationPeer)new Part(e, AutomationControlType.CheckBox, c.Text, null, () => c.IsSelected)).ToArray();
            var menu = e as Menu;
            if (menu != null) return menu.Items.Where(m => m != null && !m.IsSeparator).Select((m, i) => Entry(e, m, () =>
            {
                if (m.HasSubMenu) menu.OpenMenu(menu.Items.IndexOf(m)); else m.Invoke();
            })).ToArray();
            var context = e as ContextMenu;
            if (context != null) return context.Items.Where(m => m != null && !m.IsSeparator).Select(m => Entry(e, m, () =>
            {
                if (m.HasSubMenu) return;
                context.Close();
                m.Invoke();
            }, context.ItemRect(m.Header))).ToArray();
            var toolbar = e as AxesToolbar;
            if (toolbar != null) return toolbar.AutomationButtons().Select(b => (AutomationPeer)new Part(e, AutomationControlType.Button, b.Value, () => toolbar.Press(b.Key))).ToArray();
            var dialog = e as Dialog;
            if (dialog != null) return dialog.Buttons.Select(b => (AutomationPeer)new Part(e, AutomationControlType.Button, b, () => dialog.Close(b))).ToArray();
            var tabs = e as TabControl;
            if (tabs != null) return tabs.Items.Where(p => p.IsVisible).Select(p => (AutomationPeer)new Part(e, AutomationControlType.TabItem, TabControl.HeaderOf(p), () => tabs.SelectedItem = p,
                () => tabs.SelectedItem == p, () => !(p is TabItem) || ((TabItem)p).IsEnabled, null, tabs.TabRect(p))).ToArray();
            var block = e as TextBlock;
            if (block != null)
            {
                // each link as a link, where it was drawn (its first line)
                var rects = block.LinkRects.GroupBy(r => r.Key).ToDictionary(g => g.Key, g => g.First().Value);
                return block.LinkList.Select(link =>
                {
                    SkiaSharp.SKRect r;
                    PixelRect? where = rects.TryGetValue(link, out r) ? new PixelRect(r.Left, r.Right, r.Bottom, r.Top) : (PixelRect?)null;
                    return (AutomationPeer)new Part(e, AutomationControlType.Hyperlink, link.PlainText, () => block.Open(link), null, () => block.IsEnabled,
                        link.NavigateUri == null ? null : link.NavigateUri.OriginalString, where);
                }).ToArray();
            }
            var ribbon = e as Ribbon;
            return ribbon != null ? Of(ribbon) : None;
        }

        private static AutomationPeer Entry(FigureElement e, MenuItem m, Action act, PixelRect? rect = null)
        {
            return new Part(e, AutomationControlType.MenuItem, m.Header, act, () => m.IsChecked, () => m.IsEnabled, m.InputGesture, rect);
        }

        private static AutomationPeer[] Options(FigureElement e, List<string> items, Func<int> selected, Action<int> select)
        {
            return items.Select((text, i) => (AutomationPeer)new Part(e, AutomationControlType.RadioButton, text, () => select(i), () => selected() == i)).ToArray();
        }

        private static IReadOnlyList<AutomationPeer> Of(Ribbon ribbon)
        {
            var parts = new List<AutomationPeer>();
            foreach (RibbonTab tab in ribbon.Tabs)
            {
                RibbonTab t = tab;
                if (t.IsShown) parts.Add(new Part(ribbon, AutomationControlType.TabItem, t.Header, () => ribbon.SelectedIndex = ribbon.Tabs.IndexOf(t), () => ribbon.SelectedTab == t));
            }
            if (ribbon.SelectedTab == null) return parts;
            foreach (RibbonGroup group in ribbon.SelectedTab.Groups)
                foreach (RibbonItem item in group.Items)
                {
                    if (!item.IsVisible) continue;
                    RibbonItem i = item;
                    string help = string.IsNullOrEmpty(i.ToolTip) ? group.Header : group.Header + ". " + i.ToolTip;
                    var button = i as RibbonButton;
                    var gallery = i as RibbonGallery;
                    if (button != null)
                        parts.Add(new Part(ribbon, AutomationControlType.Button, button.Text, button.PerformClick, () => button.IsToggle ? button.IsChecked : (bool?)null, () => button.IsEnabled, help));
                    else if (gallery != null)
                        foreach (RibbonGalleryItem choice in gallery.Items)
                        {
                            RibbonGalleryItem c = choice;
                            parts.Add(new Part(ribbon, AutomationControlType.RadioButton, c.Text, () => { if (c.IsButton) c.PerformClick(); else gallery.SelectedIndex = gallery.Items.IndexOf(c); },
                                () => gallery.SelectedItem == c, () => gallery.IsEnabled && c.IsEnabled, string.IsNullOrEmpty(gallery.Text) ? help : gallery.Text));
                        }
                }
            return parts;
        }
    }

    /// <summary>
    /// What a screen reader sees of a figure, for the control that shows it: the elements to tell of, in the order they were
    /// added, and what changed since it last looked.
    /// </summary>
    internal sealed class AutomationTree
    {
        private readonly FigureHost host;
        private AutomationPeer focused;
        private string state = "", messages = "";
        private Figure of;

        public AutomationTree(FigureHost host) { this.host = host; }

        private object Sync { get { return host.Sync; } }

        /// <summary>The keyboard is on another element (null: on none).</summary>
        public event Action<AutomationPeer> FocusChanged;

        /// <summary>The value or the state of the element with the keyboard changed.</summary>
        public event Action<AutomationPeer> ValueChanged;

        /// <summary>A message appeared (a toast) that is to be read without going to it.</summary>
        public event Action<string> Announced;

        /// <summary>The figure's title, or what its control is.</summary>
        public string Name { get { string title = host.Figure.Title; return string.IsNullOrEmpty(title) ? Localization.Get("Figure") : title; } }

        /// <summary>The elements a reader is told of, those shown now.</summary>
        public IReadOnlyList<AutomationPeer> Peers()
        {
            lock (Sync)
                return host.Figure.LastLayout.Where(l => l.Rect.Width >= 1 && l.Rect.Height >= 1).OrderBy(l => l.Index).Select(l => l.Element.AutomationPeer)
                    .Where(p => p.GetAutomationControlType() != AutomationControlType.None).ToArray();
        }

        /// <summary>The same with the parts of each element after it.</summary>
        public IReadOnlyList<AutomationPeer> Flat()
        {
            lock (Sync) return Peers().SelectMany(p => new[] { p }.Concat(p.GetChildren())).ToArray();
        }

        /// <summary>The peer of the element with the keyboard, or null.</summary>
        public AutomationPeer Focused
        {
            get
            {
                var element = host.Input.KeyboardFocus as FigureElement;
                AutomationPeer peer = element == null ? null : element.AutomationPeer;
                return peer == null || peer.GetAutomationControlType() == AutomationControlType.None ? null : peer;
            }
        }

        /// <summary>Calls <paramref name="ask"/> while nothing else changes the figure (a reader asks at any time, some from another thread).</summary>
        public T Ask<T>(Func<T> ask) { lock (Sync) return ask(); }

        /// <summary>Acts on an element for a reader, then draws the figure.</summary>
        public bool Act(Func<bool> act)
        {
            bool done;
            lock (Sync) done = act();
            if (done) host.RequestRedraw();
            return done;
        }

        /// <summary>"name, value, on, unavailable": what is read of an element, in a line.</summary>
        public static string Read(AutomationPeer peer)
        {
            if (peer == null) return "";
            bool? on = peer.GetIsChecked(), open = peer.GetIsExpanded();
            return string.Join(", ", new[]
            {
                peer.GetName(), Localization.Get(Kind(peer.GetAutomationControlType())), peer.GetValue(), on.HasValue ? Localization.Get(on.Value ? "on" : "off") : null,
                open.HasValue ? Localization.Get(open.Value ? "open" : "closed") : null, peer.IsEnabled() ? null : Localization.Get("unavailable"), peer.GetHelpText(),
            }.Where(s => !string.IsNullOrEmpty(s)));
        }

        private static string Kind(AutomationControlType type)
        {
            switch (type)
            {
                case AutomationControlType.Text: case AutomationControlType.Custom: return null;
                case AutomationControlType.CheckBox: return "check box";
                case AutomationControlType.ComboBox: return "combo box";
                case AutomationControlType.Edit: return "text field";
                case AutomationControlType.Image: return "chart";
                case AutomationControlType.MenuItem: return "menu item";
                case AutomationControlType.ProgressBar: return "progress bar";
                case AutomationControlType.RadioButton: return "radio button";
                case AutomationControlType.Spinner: return "number field";
                case AutomationControlType.StatusBar: return "status bar";
                case AutomationControlType.TabItem: return "tab";
                case AutomationControlType.TitleBar: return "title bar";
                case AutomationControlType.ToolBar: return "toolbar";
                case AutomationControlType.ToolTip: return "message";
                case AutomationControlType.Window: return "dialog";
                case AutomationControlType.Hyperlink: return "link";
                default: return type.ToString().ToLowerInvariant();
            }
        }

        /// <summary>Raises the events for what changed since the last call; on the host's timer.</summary>
        public void Watch()
        {
            if (FocusChanged == null && ValueChanged == null && Announced == null) return;
            AutomationPeer now;
            string read, shown;
            bool moved, changed;
            lock (Sync)
            {
                if (of != host.Figure) { of = host.Figure; messages = ""; }
                now = Focused;
                bool? on = now == null ? null : now.GetIsChecked(), open = now == null ? null : now.GetIsExpanded();
                read = now == null ? "" : now.GetValue() + "\n" + on + open;
                shown = string.Join(". ", host.Figure.Elements.OfType<Toasts>().SelectMany(t => t.Shown).Select(t => t.Message));
                // the errors of the element with the keyboard, read as they appear
                string errors = now == null ? null : AutomationPeer.ErrorsOf(now.Owner);
                if (!string.IsNullOrEmpty(errors)) shown = shown.Length == 0 ? errors : shown + ". " + errors;
                moved = now != focused;
                changed = !moved && now != null && read != state;
                focused = now;
                state = read;
            }
            if (moved && FocusChanged != null) FocusChanged(now);
            if (changed && ValueChanged != null) ValueChanged(now);
            if (shown == messages) return;
            messages = shown;
            if (shown.Length > 0 && Announced != null) Announced(shown);
        }
    }
}
