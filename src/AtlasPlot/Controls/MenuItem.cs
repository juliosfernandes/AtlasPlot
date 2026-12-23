using System;
using System.Collections.Generic;
using AtlasPlot.Interactivity;
using AtlasPlot.Xml;

namespace AtlasPlot.Controls
{
    /// <summary>One item of a figure's context menu.</summary>
    public class MenuItem
    {
        /// <summary>An item to be filled in.</summary>
        public MenuItem() { }

        /// <summary>A menu item showing <paramref name="text"/> that runs <paramref name="onClick"/>.</summary>
        public MenuItem(string text, Action onClick = null)
        {
            Header = text;
            OnClick = onClick;
        }

        /// <summary>An item for <paramref name="command"/>: its text, icon, shortcut, state and action.</summary>
        public MenuItem(FigureCommand command)
        {
            Command = command;
            if (command != null && command.Icon != null) SetIcon(command.Icon);
        }

        private string text, shortcut;
        private bool isEnabled = true;
        private bool? isChecked;

        /// <summary>
        /// The command this item shows and runs, or null. Its text, shortcut, enabled and checked state are used where
        /// the item's own are not set, and choosing the item runs it.
        /// </summary>
        public FigureCommand Command { get; set; }

        /// <summary>The text shown.</summary>
        public string Header { get { return text ?? (Command != null ? Command.Text : null); } set { text = value; } }

        /// <summary>What the item does when chosen (with a <see cref="Command"/> and no action, the command runs).</summary>
        public Action OnClick { get; set; }

        /// <summary>Raised when the item is chosen, before <see cref="OnClick"/> or the command runs.</summary>
        public event EventHandler Click;

        /// <summary>False to show the item grayed out.</summary>
        public bool IsEnabled { get { return isEnabled && (Command == null || Command.CanExecute); } set { isEnabled = value; } }

        /// <summary>A key or shortcut shown at the right ("Ctrl+S"); only shown, it does not bind the key.</summary>
        public string InputGesture { get { return shortcut ?? (Command != null ? Command.Shortcut : null); } set { shortcut = value; } }

        /// <summary>
        /// Null: a plain item. True or false: an item with a check mark, which a drawn menu flips before
        /// <see cref="OnClick"/> runs.
        /// </summary>
        public bool? IsChecked
        {
            get { return Command != null && Command.IsChecked.HasValue ? Command.IsChecked : isChecked; }
            set { if (Command != null && Command.IsChecked.HasValue) Command.IsChecked = value; else isChecked = value; }
        }

        /// <summary>
        /// Chooses the item from code, as a native menu does: runs <see cref="OnClick"/>, or else the command (flipping
        /// its checked state).
        /// </summary>
        public void Invoke()
        {
            RaiseClick();
            if (OnClick != null) OnClick();
            else if (Command != null) Command.Run(false);
        }

        /// <summary>What choosing the item runs: <see cref="OnClick"/>, or the command (its check already flipped).</summary>
        internal Action Action
        {
            get
            {
                if (OnClick == null && Command == null && Click == null) return null;
                return () =>
                {
                    RaiseClick();
                    if (OnClick != null) OnClick();
                    else if (Command != null) Command.Run(true);
                };
            }
        }

        private void RaiseClick()
        {
            EventHandler handler = Click;
            if (handler != null) handler(this, EventArgs.Empty);
        }

        /// <summary>
        /// A picture drawn before the text in drawn menus (a colormap's gradient, a color, an icon): the canvas and the
        /// square to fill. Null: none. Native menus show no picture.
        /// </summary>
        public Action<SkiaSharp.SKCanvas, SkiaSharp.SKRect> Icon { get; set; }

        /// <summary>Width of the <see cref="Icon"/> in drawn menus, in pixels (0: a square).</summary>
        public float IconWidth { get; set; }

        /// <summary>
        /// Shows <paramref name="icon"/> (an SVG, an image or a drawing; see <see cref="Icons.IconSource"/>) before the
        /// text, in <paramref name="color"/> where its SVG says <c>currentColor</c> (default: dark gray); gray while the item
        /// is disabled. Returns this item.
        /// </summary>
        public MenuItem SetIcon(Icons.IconSource icon, ScottPlot.Color? color = null)
        {
            if (icon == null) { Icon = null; return this; }
            Icon = sourceDrawing = icon.ToDrawing(color ?? new ScottPlot.Color(64, 64, 64));
            source = icon;
            IconWidth = 0;
            return this;
        }

        /// <summary>The icon given to <see cref="SetIcon"/>, or null when <see cref="Icon"/> is another drawing.</summary>
        internal Icons.IconSource IconSource { get { return Icon != null && Icon == sourceDrawing ? source : null; } }
        private Icons.IconSource source;
        private Action<SkiaSharp.SKCanvas, SkiaSharp.SKRect> sourceDrawing;

        /// <summary>Items of a submenu that opens beside this one (drawn menus): add to it to make this item a submenu.</summary>
        [Content]
        public List<MenuItem> Items { get { return items ?? (items = new List<MenuItem>()); } set { items = value; } }
        private List<MenuItem> items;

        /// <summary>True when it has <see cref="Items"/>.</summary>
        public bool HasSubMenu { get { return items != null && items.Count > 0; } }

        /// <summary>True for a separator line (its text is "-").</summary>
        public bool IsSeparator { get { return string.IsNullOrEmpty(Header) || Header == "-"; } }

        /// <summary>A separator line between groups of items.</summary>
        public static MenuItem Separator() { return new Separator(); }

        /// <summary>An item with a check mark; <paramref name="changed"/> gets the new state.</summary>
        public static MenuItem Check(string text, bool isChecked, Action<bool> changed)
        {
            var item = new MenuItem(text, null) { IsChecked = isChecked };
            item.OnClick = () => { if (changed != null) changed(item.IsChecked == true); };
            return item;
        }

        /// <summary>An item that opens a submenu of <paramref name="items"/>.</summary>
        public static MenuItem Submenu(string text, params MenuItem[] items)
        {
            return new MenuItem(text, null) { Items = new List<MenuItem>(items) };
        }
    }

    /// <summary>A line between the items of a menu.</summary>
    public class Separator : MenuItem
    {
        /// <summary>A line.</summary>
        public Separator() : base("-") { }
    }
}
