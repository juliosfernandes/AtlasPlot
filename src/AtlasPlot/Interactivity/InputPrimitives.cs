using System.Collections.Generic;

namespace AtlasPlot.Interactivity
{
    /// <summary>A mouse button, identified by name: <see cref="Left"/>, <see cref="Right"/>, <see cref="Middle"/>.</summary>
    public sealed class MouseButton
    {
        /// <summary>The left button.</summary>
        public static readonly MouseButton Left = new MouseButton("Left");
        /// <summary>The right button.</summary>
        public static readonly MouseButton Right = new MouseButton("Right");
        /// <summary>The middle button (the wheel pressed).</summary>
        public static readonly MouseButton Middle = new MouseButton("Middle");

        /// <summary>A button named <paramref name="name"/>; buttons with the same name are equal.</summary>
        public MouseButton(string name) { Name = name; }

        /// <summary>The button's name.</summary>
        public string Name { get; private set; }

        /// <inheritdoc/>
        public override bool Equals(object obj)
        {
            var other = obj as MouseButton;
            return other != null && other.Name == Name;
        }

        /// <inheritdoc/>
        public override int GetHashCode() { return Name.GetHashCode(); }
        /// <inheritdoc/>
        public override string ToString() { return Name; }
    }

    /// <summary>A keyboard key, identified by name; equality is by name. Letters and digits: <see cref="Character"/>.</summary>
    public sealed class Key
    {
        /// <summary>Either Shift key.</summary>
        public static readonly Key Shift = new Key("Shift");
        /// <summary>Either Ctrl key.</summary>
        public static readonly Key Control = new Key("Control");
        /// <summary>Either Alt key.</summary>
        public static readonly Key Alt = new Key("Alt");
        /// <summary>Esc.</summary>
        public static readonly Key Escape = new Key("Escape");
        /// <summary>Enter.</summary>
        public static readonly Key Enter = new Key("Enter");
        /// <summary>The space bar.</summary>
        public static readonly Key Space = new Key("Space");
        /// <summary>Home.</summary>
        public static readonly Key Home = new Key("Home");
        /// <summary>End.</summary>
        public static readonly Key End = new Key("End");
        /// <summary>Delete.</summary>
        public static readonly Key Delete = new Key("Delete");
        /// <summary>Backspace.</summary>
        public static readonly Key Back = new Key("Back");
        /// <summary>The left arrow.</summary>
        public static readonly Key Left = new Key("Left");
        /// <summary>The right arrow.</summary>
        public static readonly Key Right = new Key("Right");
        /// <summary>The up arrow.</summary>
        public static readonly Key Up = new Key("Up");
        /// <summary>The down arrow.</summary>
        public static readonly Key Down = new Key("Down");
        /// <summary>A key the control could not name.</summary>
        public static readonly Key Unknown = new Key("Unknown");
        /// <summary>The menu key (the one with a menu on it, near the right Ctrl): opens the context menu.</summary>
        public static readonly Key Apps = new Key("Apps");

        /// <summary>A key named <paramref name="name"/>; keys with the same name are equal.</summary>
        public Key(string name) { Name = name; }

        /// <summary>The key's name ("A", "1", "Delete"...).</summary>
        public string Name { get; private set; }

        /// <summary>The key of a letter or digit, such as Character('A') or Character('1').</summary>
        public static Key Character(char c) { return new Key(char.ToUpperInvariant(c).ToString()); }

        /// <summary>Ctrl, Shift or Alt.</summary>
        public bool IsModifier { get { return Equals(Control) || Equals(Shift) || Equals(Alt); } }

        /// <inheritdoc/>
        public override bool Equals(object obj)
        {
            var other = obj as Key;
            return other != null && other.Name == Name;
        }

        /// <inheritdoc/>
        public override int GetHashCode() { return Name.GetHashCode(); }
        /// <inheritdoc/>
        public override string ToString() { return Name; }
    }

    /// <summary>The modifier keys held with a gesture.</summary>
    [System.Flags]
    public enum Modifiers
    {
        /// <summary>No modifier.</summary>
        None = 0,
        /// <summary>Ctrl.</summary>
        Control = 1,
        /// <summary>Shift.</summary>
        Shift = 2,
        /// <summary>Alt.</summary>
        Alt = 4,
    }

    /// <summary>Tracks which keys are held down.</summary>
    public class KeyboardState
    {
        private readonly HashSet<Key> pressed = new HashSet<Key>();

        /// <summary>True while <paramref name="key"/> is held down.</summary>
        public bool IsPressed(Key key) { return pressed.Contains(key); }

        /// <summary>The keys held down now.</summary>
        public IEnumerable<Key> PressedKeys { get { return pressed; } }

        /// <summary>The modifier keys held now.</summary>
        public Modifiers Modifiers
        {
            get
            {
                Modifiers m = Modifiers.None;
                if (IsPressed(Key.Control)) m |= Modifiers.Control;
                if (IsPressed(Key.Shift)) m |= Modifiers.Shift;
                if (IsPressed(Key.Alt)) m |= Modifiers.Alt;
                return m;
            }
        }

        // the modifiers a mouse event says are held: they count even when their key presses went elsewhere (the view
        // got the focus after Shift was pressed, a page had it)
        internal void SetModifiers(bool shift, bool control, bool alt)
        {
            if (shift) pressed.Add(Key.Shift); else pressed.Remove(Key.Shift);
            if (control) pressed.Add(Key.Control); else pressed.Remove(Key.Control);
            if (alt) pressed.Add(Key.Alt); else pressed.Remove(Key.Alt);
        }

        /// <summary>Updates the state from a key action; other actions are ignored.</summary>
        public void Process(IUserAction action)
        {
            var down = action as UserActions.KeyDown;
            if (down != null) pressed.Add(down.Key);
            var up = action as UserActions.KeyUp;
            if (up != null) pressed.Remove(up.Key);
        }

        /// <summary>Clears all keys (e.g. when the control loses focus).</summary>
        public void Reset() { pressed.Clear(); }
    }
}
