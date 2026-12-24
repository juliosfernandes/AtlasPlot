using System;
using Pixel = ScottPlot.Pixel;

namespace AtlasPlot.Interactivity.UserActions
{
    /// <summary>Base of the mouse button actions.</summary>
    public abstract class MouseButtonActionBase : IMouseButtonAction
    {
        /// <summary>A button action at <paramref name="pixel"/>.</summary>
        protected MouseButtonActionBase(Pixel pixel, MouseButton button, bool isPressed)
        {
            Pixel = pixel;
            Button = button;
            IsPressed = isPressed;
            DateTime = DateTime.Now;
        }

        /// <inheritdoc/>
        public Pixel Pixel { get; private set; }
        /// <inheritdoc/>
        public MouseButton Button { get; private set; }
        /// <inheritdoc/>
        public bool IsPressed { get; private set; }
        /// <inheritdoc/>
        public DateTime DateTime { get; private set; }
        /// <inheritdoc/>
        public string Description { get { return Button + (IsPressed ? " mouse down" : " mouse up") + " " + Pixel; } }
    }

    /// <summary>The left button pressed.</summary>
    public class LeftMouseDown : MouseButtonActionBase
    {
        /// <summary>The left button pressed at <paramref name="pixel"/> (figure pixels).</summary>
        public LeftMouseDown(Pixel pixel) : base(pixel, MouseButton.Left, true) { }
    }
    /// <summary>The left button released.</summary>
    public class LeftMouseUp : MouseButtonActionBase
    {
        /// <summary>The left button released at <paramref name="pixel"/> (figure pixels).</summary>
        public LeftMouseUp(Pixel pixel) : base(pixel, MouseButton.Left, false) { }
    }
    /// <summary>The right button pressed.</summary>
    public class RightMouseDown : MouseButtonActionBase
    {
        /// <summary>The right button pressed at <paramref name="pixel"/> (figure pixels).</summary>
        public RightMouseDown(Pixel pixel) : base(pixel, MouseButton.Right, true) { }
    }
    /// <summary>The right button released.</summary>
    public class RightMouseUp : MouseButtonActionBase
    {
        /// <summary>The right button released at <paramref name="pixel"/> (figure pixels).</summary>
        public RightMouseUp(Pixel pixel) : base(pixel, MouseButton.Right, false) { }
    }
    /// <summary>The middle button pressed.</summary>
    public class MiddleMouseDown : MouseButtonActionBase
    {
        /// <summary>The middle button pressed at <paramref name="pixel"/> (figure pixels).</summary>
        public MiddleMouseDown(Pixel pixel) : base(pixel, MouseButton.Middle, true) { }
    }
    /// <summary>The middle button released.</summary>
    public class MiddleMouseUp : MouseButtonActionBase
    {
        /// <summary>The middle button released at <paramref name="pixel"/> (figure pixels).</summary>
        public MiddleMouseUp(Pixel pixel) : base(pixel, MouseButton.Middle, false) { }
    }

    /// <summary>The mouse moved.</summary>
    public class MouseMove : IMouseAction
    {
        /// <summary>The mouse moved to <paramref name="pixel"/> (figure pixels).</summary>
        public MouseMove(Pixel pixel) { Pixel = pixel; DateTime = DateTime.Now; }
        /// <inheritdoc/>
        public Pixel Pixel { get; private set; }
        /// <inheritdoc/>
        public DateTime DateTime { get; private set; }
        /// <inheritdoc/>
        public string Description { get { return "mouse move " + Pixel; } }
    }

    /// <summary>The cursor left the control.</summary>
    public class MouseLeave : IUserAction
    {
        /// <summary>The cursor left the control.</summary>
        public MouseLeave() { DateTime = DateTime.Now; }
        /// <inheritdoc/>
        public DateTime DateTime { get; private set; }
        /// <inheritdoc/>
        public string Description { get { return "mouse leave"; } }
    }

    /// <summary>The wheel turned up (away from the user).</summary>
    public class MouseWheelUp : IMouseAction
    {
        /// <summary>The wheel turned up with the mouse at <paramref name="pixel"/>.</summary>
        public MouseWheelUp(Pixel pixel) { Pixel = pixel; DateTime = DateTime.Now; }
        /// <inheritdoc/>
        public Pixel Pixel { get; private set; }
        /// <inheritdoc/>
        public DateTime DateTime { get; private set; }
        /// <inheritdoc/>
        public string Description { get { return "mouse wheel up " + Pixel; } }
    }

    /// <summary>The wheel turned down (toward the user).</summary>
    public class MouseWheelDown : IMouseAction
    {
        /// <summary>The wheel turned down with the mouse at <paramref name="pixel"/>.</summary>
        public MouseWheelDown(Pixel pixel) { Pixel = pixel; DateTime = DateTime.Now; }
        /// <inheritdoc/>
        public Pixel Pixel { get; private set; }
        /// <inheritdoc/>
        public DateTime DateTime { get; private set; }
        /// <inheritdoc/>
        public string Description { get { return "mouse wheel down " + Pixel; } }
    }

    /// <summary>The wheel (or two fingers on a touchpad) turned sideways, to the left.</summary>
    public class MouseWheelLeft : IMouseAction
    {
        /// <summary>The wheel turned to the left with the mouse at <paramref name="pixel"/>.</summary>
        public MouseWheelLeft(Pixel pixel) { Pixel = pixel; DateTime = DateTime.Now; }
        /// <inheritdoc/>
        public Pixel Pixel { get; private set; }
        /// <inheritdoc/>
        public DateTime DateTime { get; private set; }
        /// <inheritdoc/>
        public string Description { get { return "mouse wheel left " + Pixel; } }
    }

    /// <summary>The wheel (or two fingers on a touchpad) turned sideways, to the right.</summary>
    public class MouseWheelRight : IMouseAction
    {
        /// <summary>The wheel turned to the right with the mouse at <paramref name="pixel"/>.</summary>
        public MouseWheelRight(Pixel pixel) { Pixel = pixel; DateTime = DateTime.Now; }
        /// <inheritdoc/>
        public Pixel Pixel { get; private set; }
        /// <inheritdoc/>
        public DateTime DateTime { get; private set; }
        /// <inheritdoc/>
        public string Description { get { return "mouse wheel right " + Pixel; } }
    }

    /// <summary>A key pressed.</summary>
    public class KeyDown : IKeyboardAction
    {
        /// <summary><paramref name="key"/> pressed.</summary>
        public KeyDown(Key key) { Key = key; DateTime = DateTime.Now; }
        /// <inheritdoc/>
        public Key Key { get; private set; }
        /// <inheritdoc/>
        public DateTime DateTime { get; private set; }
        /// <inheritdoc/>
        public string Description { get { return "key down " + Key; } }
    }

    /// <summary>A key released.</summary>
    public class KeyUp : IKeyboardAction
    {
        /// <summary><paramref name="key"/> released.</summary>
        public KeyUp(Key key) { Key = key; DateTime = DateTime.Now; }
        /// <inheritdoc/>
        public Key Key { get; private set; }
        /// <inheritdoc/>
        public DateTime DateTime { get; private set; }
        /// <inheritdoc/>
        public string Description { get { return "key up " + Key; } }
    }

    /// <summary>Helpers for user actions.</summary>
    public static class UserAction
    {
        /// <summary>
        /// The same action with its pixel moved by (<paramref name="dx"/>, <paramref name="dy"/>), for a response that
        /// works in another pixel space (a 3D axes' viewport, for example). Actions without a pixel are returned as they are.
        /// </summary>
        public static IUserAction Offset(IUserAction action, float dx, float dy)
        {
            var mouse = action as IMouseAction;
            if (mouse == null) return action;
            return At(action, new Pixel(mouse.Pixel.X + dx, mouse.Pixel.Y + dy));
        }

        /// <summary>The same mouse action at <paramref name="p"/>; an action without a pixel is returned as it is.</summary>
        internal static IUserAction At(IUserAction action, Pixel p)
        {
            if (action is LeftMouseDown) return new LeftMouseDown(p);
            if (action is LeftMouseUp) return new LeftMouseUp(p);
            if (action is RightMouseDown) return new RightMouseDown(p);
            if (action is RightMouseUp) return new RightMouseUp(p);
            if (action is MiddleMouseDown) return new MiddleMouseDown(p);
            if (action is MiddleMouseUp) return new MiddleMouseUp(p);
            if (action is MouseMove) return new MouseMove(p);
            if (action is MouseWheelUp) return new MouseWheelUp(p);
            if (action is MouseWheelDown) return new MouseWheelDown(p);
            if (action is MouseWheelLeft) return new MouseWheelLeft(p);
            if (action is MouseWheelRight) return new MouseWheelRight(p);
            return action;
        }
    }

    /// <summary>
    /// Text typed (one or more characters, after the keyboard layout and dead keys did their work): what a text box
    /// inserts. Controls send it besides the key presses.
    /// </summary>
    public class TextInput : IUserAction
    {
        /// <summary><paramref name="text"/> typed.</summary>
        public TextInput(string text) { Text = text ?? ""; DateTime = DateTime.Now; }
        /// <summary>The characters typed.</summary>
        public string Text { get; private set; }
        /// <inheritdoc/>
        public DateTime DateTime { get; private set; }
        /// <inheritdoc/>
        public string Description { get { return "text \"" + Text + "\""; } }
    }
}
