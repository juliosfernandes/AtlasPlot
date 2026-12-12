using System.Collections.Generic;

namespace AtlasPlot.Interactivity
{
    /// <summary>A mouse button, identified by name: <see cref="Left"/>, <see cref="Right"/>, <see cref="Middle"/>.</summary>
    public sealed class MouseButton
    {
        public static readonly MouseButton Left = new MouseButton("Left");
        public static readonly MouseButton Right = new MouseButton("Right");
        public static readonly MouseButton Middle = new MouseButton("Middle");

        public MouseButton(string name) { Name = name; }

        public string Name { get; private set; }

        public override bool Equals(object obj)
        {
            var other = obj as MouseButton;
            return other != null && other.Name == Name;
        }

        public override int GetHashCode() { return Name.GetHashCode(); }
        public override string ToString() { return Name; }
    }

    /// <summary>A keyboard key, identified by name; equality is by name. Letters and digits: <see cref="Character"/>.</summary>
    public sealed class Key
    {
        public static readonly Key Shift = new Key("Shift");
        public static readonly Key Control = new Key("Control");
        public static readonly Key Alt = new Key("Alt");
        public static readonly Key Escape = new Key("Escape");
        public static readonly Key Enter = new Key("Enter");
        public static readonly Key Space = new Key("Space");
        public static readonly Key Home = new Key("Home");
        public static readonly Key Delete = new Key("Delete");
        public static readonly Key Back = new Key("Back");
        public static readonly Key Left = new Key("Left");
        public static readonly Key Right = new Key("Right");
        public static readonly Key Up = new Key("Up");
        public static readonly Key Down = new Key("Down");
        public static readonly Key Unknown = new Key("Unknown");

        public Key(string name) { Name = name; }

        public string Name { get; private set; }

        /// <summary>The key of a letter or digit, such as Character('A') or Character('1').</summary>
        public static Key Character(char c) { return new Key(char.ToUpperInvariant(c).ToString()); }

        /// <summary>Ctrl, Shift or Alt.</summary>
        public bool IsModifier { get { return Equals(Control) || Equals(Shift) || Equals(Alt); } }

        public override bool Equals(object obj)
        {
            var other = obj as Key;
            return other != null && other.Name == Name;
        }

        public override int GetHashCode() { return Name.GetHashCode(); }
        public override string ToString() { return Name; }
    }

    /// <summary>The modifier keys held with a gesture.</summary>
    [System.Flags]
    public enum Modifiers
    {
        None = 0,
        Control = 1,
        Shift = 2,
        Alt = 4,
    }

    /// <summary>Tracks which keys are held down.</summary>
    public class KeyboardState
    {
        private readonly HashSet<Key> pressed = new HashSet<Key>();

        public bool IsPressed(Key key) { return pressed.Contains(key); }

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
