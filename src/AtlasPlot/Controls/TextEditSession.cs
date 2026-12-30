using System;
using AtlasPlot.Interactivity;
using Color = ScottPlot.Color;
using PixelRect = ScottPlot.PixelRect;

namespace AtlasPlot.Controls
{
    /// <summary>
    /// A <see cref="TextBox"/> being edited by a native text box of the control that shows the figure (WinForms,
    /// Avalonia, the browser's input): the system's own editing (selection, input methods, copy and paste, a phone's
    /// keyboard and its corrections). <see cref="FigureHost.TextEditStarted"/> hands it to the control, which puts a
    /// borderless box over <see cref="Rect"/> in the field's font and colors, sends the text back with
    /// <see cref="SetText"/>, Enter with <see cref="Submit"/>, and calls <see cref="End"/> when its box loses the focus or
    /// Escape is pressed; <see cref="Ended"/> tells it to take its box away. Meanwhile the field draws only its box.
    /// </summary>
    public sealed class TextEditSession
    {
        private readonly FigureHost host;

        internal TextEditSession(TextBox field, FigureHost host)
        {
            Field = field;
            this.host = host;
            IsActive = true;
        }

        /// <summary>The field being edited.</summary>
        public TextBox Field { get; private set; }

        /// <summary>False once the editing ended.</summary>
        public bool IsActive { get; private set; }

        /// <summary>Raised when the editing ends (the control takes its box away).</summary>
        public event EventHandler Ended;

        /// <summary>The text when the editing started.</summary>
        public string Text { get { return Field.Text; } }

        /// <summary>Where the text goes, in figure pixels (it may move when the figure is resized).</summary>
        public PixelRect Rect { get { lock (host.Sync) return Field.TextRect; } }

        /// <summary>The font family (never null).</summary>
        public string FontName { get { return string.IsNullOrEmpty(Field.Style.FontName) ? ScottPlot.Fonts.Default : Field.Style.FontName; } }

        /// <summary>The text size, in figure pixels.</summary>
        public float FontSize { get { return Field.Style.FontSize; } }

        /// <summary>True for bold text.</summary>
        public bool Bold { get { return Field.Style.Bold; } }

        /// <summary>The text color.</summary>
        public Color TextColor { get { return Field.Style.TextColor; } }

        /// <summary>The field's background, for the box behind the text.</summary>
        public Color BackgroundColor { get { return Field.Style.FillColor; } }

        /// <summary>The caret position when the editing started (also the start of the selection).</summary>
        public int SelectionStart { get { return Math.Min(Field.CaretIndex, Field.SelectionAnchor); } }

        /// <summary>
        /// True for a password (<see cref="TextBox.PasswordChar"/>): the box hides it with <see cref="MaskChar"/>, lets it be
        /// neither copied nor cut (its menu too), and keeps it out of what it tells or writes anywhere else.
        /// </summary>
        public bool IsPassword { get { lock (host.Sync) return Field.IsPassword; } }

        /// <summary>The field's <see cref="TextBox.PasswordChar"/> ('\0': not a password), shown or not.</summary>
        public char PasswordChar { get { lock (host.Sync) return Field.PasswordChar; } }

        /// <summary>The field's <see cref="TextBox.RevealPassword"/>: a password shown as it is.</summary>
        public bool RevealPassword { get { lock (host.Sync) return Field.RevealPassword; } }

        /// <summary>
        /// The character that hides each one of the text now, '\0' to show it (not a password, or
        /// <see cref="TextBox.RevealPassword"/>). These may change while the box edits: <see cref="FieldChanged"/> tells it.
        /// </summary>
        public char MaskChar { get { lock (host.Sync) return Field.MaskChar; } }

        /// <summary>The length of the selection when the editing started.</summary>
        public int SelectionLength { get { return Math.Abs(Field.CaretIndex - Field.SelectionAnchor); } }

        /// <summary>The native box's text changed: the field takes it (and raises its TextChanged).</summary>
        public void SetText(string text)
        {
            if (!IsActive) return;
            string allowed;
            lock (host.Sync) allowed = Field.Allowed(text);   // the characters the field lets in, once composed
            applying = true;
            try { lock (host.Sync) Field.Text = allowed; }
            finally { applying = false; }
            if (allowed != text) OnFieldChanged();   // the box takes the text without what was left out
            host.RequestRedraw();
        }

        private bool applying;   // the field takes what the box typed: nothing to tell the box

        /// <summary>
        /// Raised when the program changed the field's text or selection while the native box edits it (a list that puts the
        /// next row in the field, say), or whether it hides a password: the box takes <see cref="Text"/>, <see cref="SelectionStart"/>,
        /// <see cref="SelectionLength"/>, <see cref="IsPassword"/> and <see cref="MaskChar"/> again. It may come on any thread, the lock of the figure held: the box is changed on its own thread later.
        /// </summary>
        public event EventHandler FieldChanged;

        internal void OnFieldChanged()
        {
            if (!IsActive || applying) return;
            EventHandler handler = FieldChanged;
            if (handler != null) handler(this, EventArgs.Empty);
        }

        /// <summary>Enter was pressed in the native box: the field raises Submitted.</summary>
        public void Submit()
        {
            if (!IsActive) return;
            lock (host.Sync) if (!Field.OnNativeKey(Key.Enter)) Field.RaiseSubmitted();
            host.RequestRedraw();
        }

        /// <summary>True when the field has a <see cref="FigureElement.ContextMenu"/>: the box shows it (<see cref="OpenContextMenu"/>), not its own menu.</summary>
        public bool HasContextMenu { get { lock (host.Sync) return Field.ContextMenu != null; } }

        /// <summary>A right click, the menu key or Shift+F10 in the native box: the field's ContextMenu opens below it.</summary>
        public void OpenContextMenu()
        {
            if (!IsActive) return;
            lock (host.Sync)
            {
                ContextMenu menu = Field.ContextMenu;
                if (menu == null || Field.Figure == null) return;
                menu.Open(Field, default(ScottPlot.Pixel), true);
            }
            host.RequestRedraw();
        }

        /// <summary>
        /// A key pressed in the native box with Ctrl or Alt (not both: AltGr types), or F1 to F12, that the box does not keep
        /// (Ctrl+C, V, X, A, Z, Y, the arrows, Home, End, Delete and the like it keeps): the command of the figure whose shortcut
        /// it is runs, after the field writes what was typed, as on leaving it. The box keeps the keyboard and the caret. True
        /// when a command ran: the box ignores the key.
        /// </summary>
        public bool Shortcut(Key key, Modifiers modifiers)
        {
            if (!IsActive) return false;
            bool ran;
            lock (host.Sync) ran = host.Input.RunShortcutWhileTyping(key, modifiers);
            if (ran) host.RequestRedraw();
            return ran;
        }

        /// <summary>
        /// A key the native box does not need (↑ and ↓ in a one-line box, Escape before <see cref="End"/>): the field may use it
        /// (a search box moves through its suggestions, a cell of a grid takes back what was typed). Returns true when it did, so the box can ignore the key.
        /// </summary>
        public bool SendKey(Key key)
        {
            if (!IsActive) return false;
            bool handled;
            lock (host.Sync) handled = Field.OnNativeKey(key);
            if (handled) host.RequestRedraw();
            return handled;
        }

        /// <summary>Tab (or Shift+Tab) in the native box: the focus moves to the next control. Returns false when there is none.</summary>
        public bool MoveFocus(bool forward)
        {
            if (!IsActive) return false;
            bool moved;
            lock (host.Sync) moved = host.Input.MoveFocus(forward);
            if (moved) End();
            return moved;
        }

        /// <summary>The editing ends (the native box lost the focus, or Escape): the field lets the keyboard go.</summary>
        public void End()
        {
            if (!IsActive) return;
            IsActive = false;
            lock (host.Sync)
            {
                Field.Session = null;
                if (host.Input.KeyboardFocus == Field) host.Input.KeyboardFocus = null;
                Field.RaiseLostFocus();
            }
            host.EndTextEditing(this);
            EventHandler handler = Ended;
            if (handler != null) handler(this, EventArgs.Empty);
            host.RequestRedraw();
        }
    }
}
