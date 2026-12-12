using System.Collections.Generic;

namespace AtlasPlot.Interactivity
{
    /// <summary>A mouse button, identified by name (like ScottPlot's MouseButton).</summary>
    public sealed class MouseButton
    {
        public MouseButton(string name) { Name = name; }
        public string Name { get; private set; }
        public override string ToString() { return Name; }
    }

    public static class StandardMouseButtons
    {
        public static readonly MouseButton Left = new MouseButton("Left");
        public static readonly MouseButton Right = new MouseButton("Right");
        public static readonly MouseButton Middle = new MouseButton("Middle");
    }

    /// <summary>A keyboard key, identified by name (like ScottPlot's Key). Equality is by name.</summary>
    public sealed class Key
    {
        public Key(string name) { Name = name; }
        public string Name { get; private set; }

        public override bool Equals(object obj)
        {
            var other = obj as Key;
            return other != null && other.Name == Name;
        }

        public override int GetHashCode() { return Name.GetHashCode(); }
        public override string ToString() { return Name; }
    }

    public static class StandardKeys
    {
        public static readonly Key Shift = new Key("Shift");
        public static readonly Key Control = new Key("Control");
        public static readonly Key Alt = new Key("Alt");
        public static readonly Key Escape = new Key("Escape");
        public static readonly Key Home = new Key("Home");
        public static readonly Key Delete = new Key("Delete");
        public static readonly Key Unknown = new Key("Unknown");

        /// <summary>Key for a letter or digit, e.g. Character('A') or Character('1').</summary>
        public static Key Character(char c) { return new Key(char.ToUpperInvariant(c).ToString()); }
    }

    /// <summary>Tracks which keys are held down (like ScottPlot's KeyboardState).</summary>
    public class KeyboardState
    {
        private readonly HashSet<Key> pressed = new HashSet<Key>();

        public bool IsPressed(Key key) { return pressed.Contains(key); }

        public IEnumerable<Key> PressedKeys { get { return pressed; } }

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
