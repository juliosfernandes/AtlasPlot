using System;
using AtlasPlot.Controls;
using AtlasPlot.Icons;

namespace AtlasPlot.Interactivity
{
    /// <summary>
    /// Something the user can do, described once and shown in many places, as Office's commands (it is an <c>ICommand</c>, as those of
    /// WPF and Avalonia): a ribbon button, a menu item (<see cref="Controls.MenuItem.Command"/>), a quick access button and a
    /// keyboard shortcut all run the same command, are disabled together (<see cref="CanExecute"/>) and show the same
    /// checked state (<see cref="IsChecked"/>).
    /// </summary>
    public class FigureCommand : System.Windows.Input.ICommand
    {
        private bool canExecute = true;
        private bool? isChecked;
        private string text;

        /// <summary>A command with no text that does nothing yet: set <see cref="Text"/> and <see cref="Execute"/> (what a designer makes).</summary>
        public FigureCommand() : this(null) { }

        /// <summary>A command showing <paramref name="text"/> that runs <paramref name="execute"/>.</summary>
        public FigureCommand(string text, Action execute = null, IconSource icon = null)
        {
            this.text = text;
            Execute = execute;
            Icon = icon;
        }

        /// <summary>A command with a checked state that flips when it runs; <paramref name="toggled"/> gets the new state.</summary>
        public static FigureCommand Toggle(string text, bool isChecked, Action<bool> toggled, IconSource icon = null)
        {
            var command = new FigureCommand(text, null, icon) { isChecked = isChecked };
            command.Execute = () => { if (toggled != null) toggled(command.IsChecked == true); };
            return command;
        }

        /// <summary>The text shown on buttons and menu items.</summary>
        public string Text { get { return text; } set { text = value; OnChanged(); } }

        /// <summary>The picture shown on buttons and menu items, or null.</summary>
        public IconSource Icon { get; set; }

        /// <summary>A longer description, shown in tooltips under the text, or null.</summary>
        public string Description { get; set; }

        /// <summary>
        /// The keys that run it, as "Ctrl+S", "Ctrl+Shift+Z" or "F5", or null. A <see cref="Controls.Ribbon"/> binds the
        /// shortcuts of its commands; menus show them at the right of their items.
        /// </summary>
        public string Shortcut { get; set; }

        /// <summary>What it does.</summary>
        public Action Execute { get; set; }

        /// <summary>False while it cannot run: its buttons and items are grayed out.</summary>
        public bool CanExecute { get { return canExecute; } set { if (canExecute == value) return; canExecute = value; OnChanged(); } }

        /// <summary>Null: a plain command. True or false: a command with an on/off state, which flips when it runs.</summary>
        public bool? IsChecked { get { return isChecked; } set { if (isChecked == value) return; isChecked = value; OnChanged(); } }

        /// <summary>Raised when the text, the enabled or the checked state changes.</summary>
        public event EventHandler Changed;

        bool System.Windows.Input.ICommand.CanExecute(object parameter) { return CanExecute; }

        void System.Windows.Input.ICommand.Execute(object parameter) { Run(); }

        event EventHandler System.Windows.Input.ICommand.CanExecuteChanged { add { Changed += value; } remove { Changed -= value; } }

        /// <summary>
        /// Runs the command if it can run, first flipping <see cref="IsChecked"/> unless <paramref name="alreadyFlipped"/>
        /// (a drawn menu flips its check mark itself). Returns whether it ran.
        /// </summary>
        public bool Run(bool alreadyFlipped = false)
        {
            if (!CanExecute) return false;
            if (!alreadyFlipped && isChecked.HasValue) IsChecked = !isChecked.Value;
            if (Execute != null) Execute();
            return true;
        }

        /// <summary>Raises <see cref="Changed"/>.</summary>
        protected void OnChanged()
        {
            EventHandler handler = Changed;
            if (handler != null) handler(this, EventArgs.Empty);
        }

        /// <summary>Whether <paramref name="key"/> pressed with <paramref name="modifiers"/> is this command's <see cref="Shortcut"/>.</summary>
        public bool Matches(Key key, Modifiers modifiers)
        {
            if (string.IsNullOrEmpty(Shortcut) || key == null) return false;
            string[] parts = Shortcut.Split('+');
            bool ctrl = false, shift = false, alt = false;
            for (int i = 0; i < parts.Length - 1; i++)
            {
                string p = parts[i].Trim().ToLowerInvariant();
                if (p == "ctrl" || p == "control") ctrl = true;
                else if (p == "shift") shift = true;
                else if (p == "alt") alt = true;
            }
            string name = parts[parts.Length - 1].Trim();
            return string.Equals(name, key.Name, StringComparison.OrdinalIgnoreCase)
                && ctrl == ((modifiers & Modifiers.Control) != 0)
                && shift == ((modifiers & Modifiers.Shift) != 0)
                && alt == ((modifiers & Modifiers.Alt) != 0);
        }
    }
}
