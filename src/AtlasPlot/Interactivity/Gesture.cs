using System;
using System.Text;

namespace AtlasPlot.Interactivity
{
    /// <summary>The kinds of gesture a binding can use.</summary>
    public enum GestureKind
    {
        /// <summary>A button pressed and released without moving.</summary>
        Click,

        /// <summary>A second click soon after the first, at the same place.</summary>
        DoubleClick,

        /// <summary>A button pressed and moved past a few pixels.</summary>
        Drag,

        /// <summary>The wheel, either way (<see cref="FigureActionEventArgs.Factor"/> says which).</summary>
        Wheel,

        /// <summary>A key pressed.</summary>
        Key,

        /// <summary>The mouse moved with no button held.</summary>
        Move,
    }

    /// <summary>
    /// A mouse or keyboard gesture, with the modifier keys held: the left side of a binding
    /// (<see cref="InputBindings.Bind"/>). Modifiers must match exactly: <c>Gesture.Drag(MouseButton.Left)</c> is a left drag
    /// with no modifier, <c>Gesture.Drag(MouseButton.Left, Modifiers.Control)</c> one with Ctrl.
    /// </summary>
    public sealed class Gesture : IEquatable<Gesture>
    {
        private Gesture(GestureKind kind, MouseButton button, Key key, Modifiers modifiers)
        {
            Kind = kind;
            Button = button;
            Key = key;
            Modifiers = modifiers;
        }

        /// <summary>What kind of gesture this is.</summary>
        public GestureKind Kind { get; private set; }

        /// <summary>The button of a click, double click or drag; null otherwise.</summary>
        public MouseButton Button { get; private set; }

        /// <summary>The key of a key gesture; null otherwise.</summary>
        public Key Key { get; private set; }

        /// <summary>The modifier keys that must be held.</summary>
        public Modifiers Modifiers { get; private set; }

        /// <summary>A click of <paramref name="button"/>, with <paramref name="modifiers"/> held.</summary>
        public static Gesture Click(MouseButton button, Modifiers modifiers = Modifiers.None)
        {
            return new Gesture(GestureKind.Click, button, null, modifiers);
        }

        /// <summary>A double click of <paramref name="button"/>, with <paramref name="modifiers"/> held.</summary>
        public static Gesture DoubleClick(MouseButton button, Modifiers modifiers = Modifiers.None)
        {
            return new Gesture(GestureKind.DoubleClick, button, null, modifiers);
        }

        /// <summary>A drag with <paramref name="button"/> held, with <paramref name="modifiers"/> held.</summary>
        public static Gesture Drag(MouseButton button, Modifiers modifiers = Modifiers.None)
        {
            return new Gesture(GestureKind.Drag, button, null, modifiers);
        }

        /// <summary>The wheel, either way, with <paramref name="modifiers"/> held.</summary>
        public static Gesture Wheel(Modifiers modifiers = Modifiers.None)
        {
            return new Gesture(GestureKind.Wheel, null, null, modifiers);
        }

        /// <summary><paramref name="key"/> pressed, with <paramref name="modifiers"/> held.</summary>
        public static Gesture KeyPress(Key key, Modifiers modifiers = Modifiers.None)
        {
            if (key == null) throw new ArgumentNullException(nameof(key));
            return new Gesture(GestureKind.Key, null, key, modifiers);
        }

        /// <summary>A letter or digit key, such as <c>Gesture.KeyPress('A')</c>.</summary>
        public static Gesture KeyPress(char character, Modifiers modifiers = Modifiers.None)
        {
            return KeyPress(Interactivity.Key.Character(character), modifiers);
        }

        /// <summary>Moving the mouse with no button held. Without a binding for the modifiers held, the one without modifiers is used.</summary>
        public static Gesture Move(Modifiers modifiers = Modifiers.None)
        {
            return new Gesture(GestureKind.Move, null, null, modifiers);
        }

        /// <summary>The same gesture with other modifier keys.</summary>
        public Gesture With(Modifiers modifiers)
        {
            return new Gesture(Kind, Button, Key, modifiers);
        }

        /// <inheritdoc/>
        public bool Equals(Gesture other)
        {
            return other != null && other.Kind == Kind && Equals(other.Button, Button) && Equals(other.Key, Key) && other.Modifiers == Modifiers;
        }

        /// <inheritdoc/>
        public override bool Equals(object obj) { return Equals(obj as Gesture); }

        /// <inheritdoc/>
        public override int GetHashCode()
        {
            int h = (int)Kind * 397 ^ (int)Modifiers;
            if (Button != null) h = h * 31 ^ Button.GetHashCode();
            if (Key != null) h = h * 31 ^ Key.GetHashCode();
            return h;
        }

        /// <summary>Such as "Ctrl+Left drag", "Wheel", "Delete key".</summary>
        public override string ToString()
        {
            var s = new StringBuilder();
            if ((Modifiers & Modifiers.Control) != 0) s.Append("Ctrl+");
            if ((Modifiers & Modifiers.Shift) != 0) s.Append("Shift+");
            if ((Modifiers & Modifiers.Alt) != 0) s.Append("Alt+");
            switch (Kind)
            {
                case GestureKind.Click: s.Append(Button).Append(" click"); break;
                case GestureKind.DoubleClick: s.Append(Button).Append(" double click"); break;
                case GestureKind.Drag: s.Append(Button).Append(" drag"); break;
                case GestureKind.Wheel: s.Append("Wheel"); break;
                case GestureKind.Key: s.Append(Key).Append(" key"); break;
                default: s.Append("Mouse move"); break;
            }
            return s.ToString();
        }
    }
}
