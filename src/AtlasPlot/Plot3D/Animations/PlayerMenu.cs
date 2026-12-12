using System;
using System.Collections.Generic;
using System.Linq;

namespace AtlasPlot.Plot3D.Animations
{
    /// <summary>
    /// An entry of the player's settings menu (the gear on the control bar, see
    /// <see cref="PlayerOverlay.SettingsMenu"/>). The menu reads the values when it draws, so it always shows the
    /// current state.
    /// </summary>
    public abstract class PlayerMenuItem
    {
        /// <summary>An item showing <paramref name="text"/>.</summary>
        protected PlayerMenuItem(string text)
        {
            Text = text ?? string.Empty;
        }

        /// <summary>Label on the left of the row.</summary>
        public string Text { get; set; }

        /// <summary>Greyed out and not clickable when false.</summary>
        public bool IsEnabled { get; set; } = true;

        /// <summary>Hidden when false.</summary>
        public bool IsVisible { get; set; } = true;

        /// <summary>Text on the right of the row (the current value), or null.</summary>
        internal virtual string ValueText { get { return null; } }

        /// <summary>True when the row opens a page (shows ›).</summary>
        internal virtual bool OpensPage { get { return false; } }
    }

    /// <summary>A button: runs an action when clicked (and closes the menu, unless <see cref="CloseMenu"/> is false).</summary>
    public class MenuAction : PlayerMenuItem
    {
        private readonly Action onClick;

        /// <summary>An item showing <paramref name="text"/> that runs <paramref name="onClick"/>.</summary>
        public MenuAction(string text, Action onClick) : base(text)
        {
            this.onClick = onClick ?? throw new ArgumentNullException(nameof(onClick));
        }

        /// <summary>Closes the menu after the click (default true).</summary>
        public bool CloseMenu { get; set; } = true;

        internal void Click() { onClick(); }
    }

    /// <summary>An on/off switch.</summary>
    public class MenuToggle : PlayerMenuItem
    {
        private readonly Func<bool> getValue;
        private readonly Action<bool> setValue;

        /// <summary>An on/off item.</summary>
        /// <param name="text">The text shown.</param>
        /// <param name="getValue">Reads the current state (called when drawing).</param>
        /// <param name="setValue">Applies a new state.</param>
        public MenuToggle(string text, Func<bool> getValue, Action<bool> setValue) : base(text)
        {
            this.getValue = getValue ?? throw new ArgumentNullException(nameof(getValue));
            this.setValue = setValue ?? throw new ArgumentNullException(nameof(setValue));
        }

        /// <summary>The state: reading calls the getter, setting calls the setter.</summary>
        public bool Value
        {
            get { return getValue(); }
            set { setValue(value); }
        }
    }

    /// <summary>
    /// A choice among options, like a combo box: the row shows the current option, and a click opens a page that
    /// lists them all with a check mark on the current one.
    /// </summary>
    public class MenuChoice : PlayerMenuItem
    {
        private readonly Func<int> getIndex;
        private readonly Action<int> setIndex;

        /// <summary>An item that picks one of several options.</summary>
        /// <param name="text">The text shown.</param>
        /// <param name="options">Labels of the options.</param>
        /// <param name="getIndex">Reads the index of the current option (called when drawing).</param>
        /// <param name="setIndex">Applies the chosen option.</param>
        public MenuChoice(string text, IEnumerable<string> options, Func<int> getIndex, Action<int> setIndex) : base(text)
        {
            Options = (options ?? throw new ArgumentNullException(nameof(options))).ToList();
            this.getIndex = getIndex ?? throw new ArgumentNullException(nameof(getIndex));
            this.setIndex = setIndex ?? throw new ArgumentNullException(nameof(setIndex));
        }

        /// <summary>A choice that keeps its own selection: <paramref name="onChange"/> is called with the new index.</summary>
        public MenuChoice(string text, IEnumerable<string> options, int selected, Action<int> onChange)
            : this(text, options, null, null, selected, onChange)
        {
        }

        private int ownIndex;

        private MenuChoice(string text, IEnumerable<string> options, Func<int> get, Action<int> set, int selected, Action<int> onChange)
            : base(text)
        {
            Options = (options ?? throw new ArgumentNullException(nameof(options))).ToList();
            ownIndex = selected;
            getIndex = () => ownIndex;
            setIndex = i => { ownIndex = i; onChange?.Invoke(i); };
        }

        /// <summary>The options shown.</summary>
        public List<string> Options { get; }

        /// <summary>The index of the chosen option.</summary>
        public int SelectedIndex
        {
            get { return getIndex(); }
            set { setIndex(value); }
        }

        internal override string ValueText
        {
            get
            {
                int i = SelectedIndex;
                return i >= 0 && i < Options.Count ? Options[i] : string.Empty;
            }
        }

        internal override bool OpensPage { get { return true; } }
    }

    /// <summary>A row that opens a page with more items.</summary>
    public class MenuSubmenu : PlayerMenuItem
    {
        /// <summary>A submenu showing <paramref name="text"/> that opens <paramref name="items"/>.</summary>
        public MenuSubmenu(string text, IEnumerable<PlayerMenuItem> items = null) : base(text)
        {
            Items = items != null ? items.ToList() : new List<PlayerMenuItem>();
        }

        /// <summary>The items of the submenu.</summary>
        public List<PlayerMenuItem> Items { get; }

        /// <summary>Optional text on the right of the row (a summary of the page).</summary>
        public Func<string> Summary { get; set; }

        internal override string ValueText { get { return Summary?.Invoke(); } }

        internal override bool OpensPage { get { return true; } }
    }

    /// <summary>A thin line between groups of rows.</summary>
    public class MenuSeparator : PlayerMenuItem
    {
        /// <summary>A line between groups of items.</summary>
        public MenuSeparator() : base(string.Empty)
        {
        }
    }

    /// <summary>Ready-made settings for the player's own features.</summary>
    public static class PlayerMenuItems
    {
        /// <summary>"Speed" with the overlay's <see cref="PlayerOverlay.Speeds"/> (or <paramref name="speeds"/>).</summary>
        public static MenuChoice Speed(PlayerOverlay overlay, double[] speeds = null, string text = "Speed")
        {
            double[] list = speeds ?? overlay.Speeds;
            AnimationPlayer player = overlay.Player;
            return new MenuChoice(text, list.Select(s => s == 1 ? "Normal" : PlayerOverlay.FormatSpeed(s)),
                () => Array.FindIndex(list, s => Math.Abs(s - player.Speed) < 1e-9),
                i => player.Speed = list[i]);
        }

        /// <summary>"Loop" on/off.</summary>
        public static MenuToggle Loop(AnimationPlayer player, string text = "Loop")
        {
            return new MenuToggle(text, () => player.Loop, v => player.Loop = v);
        }

        /// <summary>"Export…": raises the overlay's export request.</summary>
        public static MenuAction Export(PlayerOverlay overlay, string text = "Export…")
        {
            return new MenuAction(text, overlay.RaiseExport);
        }
    }
}
