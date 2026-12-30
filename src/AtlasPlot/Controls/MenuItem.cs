using System;
using System.Collections.Generic;
using System.Linq;
using AtlasPlot.Interactivity;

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
        }

        private string text, shortcut;
        private bool isEnabled = true;
        private bool? isChecked;

        /// <summary>
        /// The command this item shows and runs, or null. Its text, shortcut, enabled and checked state are used where
        /// the item's own are not set, and choosing the item runs it.
        /// </summary>
        public FigureCommand Command
        {
            get { return command; }
            set { command = value; }
        }
        private FigureCommand command;

        // the picture of the command, for an item with none of its own: drawn as it is when the menu is drawn
        private Icons.IconSource commandIcon;
        private Action<SkiaSharp.SKCanvas, SkiaSharp.SKRect> commandDrawing;

        private Action<SkiaSharp.SKCanvas, SkiaSharp.SKRect> CommandDrawing
        {
            get
            {
                Icons.IconSource now = command != null ? command.Icon : null;
                if (now == null) return null;
                if (!ReferenceEquals(now, commandIcon)) { commandIcon = now; commandDrawing = now.ToDrawing(new ScottPlot.Color(64, 64, 64)); }
                return commandDrawing;
            }
        }

        /// <summary>The text shown.</summary>
        public string Header { get { return text ?? (Command != null ? Command.Text : null); } set { text = value; } }

        /// <summary>What the item does when chosen (with a <see cref="Command"/> and no action, the command runs).</summary>
        public Action OnClick { get; set; }

        /// <summary>
        /// True: choosing it leaves its menu open, as Avalonia's StaysOpenOnClick (a check box of a list of several choices);
        /// its <see cref="IsChecked"/> flips and its action runs at once.
        /// </summary>
        public bool StaysOpenOnClick { get; set; }

        // drawn as a check box (empty when not checked), and as one half checked (a dash): the choices of a combo box of several
        internal bool ShowsCheckBox;
        internal bool IsIndeterminate;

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
        public Action<SkiaSharp.SKCanvas, SkiaSharp.SKRect> Icon { get { return ownIcon ?? CommandDrawing; } set { ownIcon = value; } }
        private Action<SkiaSharp.SKCanvas, SkiaSharp.SKRect> ownIcon;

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
        internal Icons.IconSource IconSource { get { return ownIcon != null ? (ownIcon == sourceDrawing ? source : null) : CommandDrawing != null ? commandIcon : null; } }
        private Icons.IconSource source;
        private Action<SkiaSharp.SKCanvas, SkiaSharp.SKRect> sourceDrawing;

        /// <summary>
        /// The object its bindings read from (<see cref="Bind"/>) and that a command given as any <c>ICommand</c> acts on,
        /// as Avalonia's: when not set, that of the element whose <see cref="FigureElement.ContextMenu"/> opened it.
        /// </summary>
        public object DataContext
        {
            get { return dataContextSet ? dataContext : parentItem != null ? parentItem.DataContext : menu != null ? menu.DataContext : null; }
            set { dataContext = value; dataContextSet = true; }
        }
        private object dataContext;
        private bool dataContextSet;
        private ContextMenu menu;
        private MenuItem parentItem;   // the item whose submenu it is, while its menu is open
        private bool commandBound;     // its Command came from a binding: taken back when the menu closes

        /// <summary>What a command bound to it (an <c>ICommand</c> of the data context) is given when it runs and asked whether it can.</summary>
        public object CommandParameter { get; set; }

        private List<KeyValuePair<string, Binding>> bindings;
        private List<BindingExpression> bound;

        /// <summary>
        /// Ties its property <paramref name="property"/> ("Header", "IsEnabled", "IsChecked", "Command"...) to a value
        /// of its <see cref="DataContext"/>, read each time its menu opens and while it is open, as a binding of a control:
        /// <c>item.Bind("Command", new Binding("Save"))</c>. A <c>Command</c> bound to any <c>ICommand</c> runs it with
        /// <see cref="CommandParameter"/> and is enabled as it says. The values go one way, from the source (a check mark
        /// clicked is told by <see cref="Click"/>), and the source is the data context or <see cref="Binding.Source"/>.
        /// </summary>
        public void Bind(string property, Binding binding)
        {
            if (binding == null) throw new ArgumentNullException(nameof(binding));
            if (GetType().GetProperty(property ?? "") == null) throw new ArgumentException("MenuItem has no property " + property, nameof(property));
            if (bindings == null) bindings = new List<KeyValuePair<string, Binding>>();
            bindings.RemoveAll(b => b.Key == property);
            bindings.Add(new KeyValuePair<string, Binding>(property, binding));
        }

        /// <summary>The bindings made with <see cref="Bind"/>: each property and its binding.</summary>
        public IReadOnlyList<KeyValuePair<string, Binding>> Bindings
        {
            get { return (IReadOnlyList<KeyValuePair<string, Binding>>)bindings ?? new KeyValuePair<string, Binding>[0]; }
        }

        // its menu opened: the bindings read from the data context, for as long as it is open
        internal void Attach(ContextMenu opened, MenuItem parent = null)
        {
            Detach();
            menu = opened;
            parentItem = parent;
            if (bindings != null)
            {
                bound = new List<BindingExpression>();
                // the command last: it asks whether it can run with the parameter already bound
                foreach (KeyValuePair<string, Binding> b in bindings.OrderBy(x => x.Key == "Command" ? 1 : 0))
                {
                    Binding binding = b.Value.Copy();
                    object source = DataContext;
                    if (binding.Source == null && string.IsNullOrEmpty(binding.ElementName) && binding.RelativeSource == null && source != null) binding.Source = source;
                    if (binding.Mode == BindingMode.Default || binding.Mode == BindingMode.TwoWay || binding.Mode == BindingMode.OneWayToSource) binding.Mode = BindingMode.OneWay;
                    System.Reflection.PropertyInfo p = GetType().GetProperty(b.Key);
                    bound.Add(new BindingExpression(null, binding, p.Name == "Command" ? typeof(object) : p.PropertyType, () => p.GetValue(this, null), v => Set(p, v), null));
                }
            }
            if (items != null) foreach (MenuItem item in items) item.Attach(opened, this);
        }

        // its menu closed: the bindings let go of the data context, and of the commands they gave
        internal void Detach()
        {
            if (bound != null) foreach (BindingExpression e in bound) e.Dispose();
            bound = null;
            if (unhook != null) unhook();
            unhook = null;
            if (commandBound) { Command = null; commandBound = false; }
            menu = null;
            parentItem = null;
            if (items != null) foreach (MenuItem item in items) item.Detach();
        }

        private void Set(System.Reflection.PropertyInfo p, object value)
        {
            if (p.Name == "Command")
            {
                // any ICommand: run through a FigureCommand of its own, with the parameter
                var any = value as System.Windows.Input.ICommand;
                Command = value as FigureCommand ?? (any != null ? CommandOf(any) : null);
                commandBound = true;
                return;
            }
            object converted;
            if (value == null || p.PropertyType.IsInstanceOfType(value)) p.SetValue(this, value, null);
            else if (BindingOperations.TryConvert(value, p.PropertyType, System.Globalization.CultureInfo.CurrentCulture, out converted)) p.SetValue(this, converted, null);
        }

        private Action unhook;

        private FigureCommand CommandOf(System.Windows.Input.ICommand any)
        {
            var command = new FigureCommand(null, () => { if (any.CanExecute(CommandParameter)) any.Execute(CommandParameter); }) { CanExecute = any.CanExecute(CommandParameter) };
            EventHandler changed = (s, e) => command.CanExecute = any.CanExecute(CommandParameter);
            any.CanExecuteChanged += changed;
            if (unhook != null) unhook();
            unhook = () => any.CanExecuteChanged -= changed;
            return command;
        }

        /// <summary>Items of a submenu that opens beside this one (drawn menus): add to it to make this item a submenu.</summary>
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
