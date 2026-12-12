using System;

namespace AtlasPlot.Interactivity.UserActions
{
    public abstract class MouseButtonActionBase : IMouseButtonAction
    {
        protected MouseButtonActionBase(Pixel pixel, MouseButton button, bool isPressed)
        {
            Pixel = pixel;
            Button = button;
            IsPressed = isPressed;
            DateTime = DateTime.Now;
        }

        public Pixel Pixel { get; private set; }
        public MouseButton Button { get; private set; }
        public bool IsPressed { get; private set; }
        public DateTime DateTime { get; private set; }
        public string Description { get { return Button + (IsPressed ? " mouse down" : " mouse up") + " " + Pixel; } }
    }

    public class LeftMouseDown : MouseButtonActionBase { public LeftMouseDown(Pixel pixel) : base(pixel, StandardMouseButtons.Left, true) { } }
    public class LeftMouseUp : MouseButtonActionBase { public LeftMouseUp(Pixel pixel) : base(pixel, StandardMouseButtons.Left, false) { } }
    public class RightMouseDown : MouseButtonActionBase { public RightMouseDown(Pixel pixel) : base(pixel, StandardMouseButtons.Right, true) { } }
    public class RightMouseUp : MouseButtonActionBase { public RightMouseUp(Pixel pixel) : base(pixel, StandardMouseButtons.Right, false) { } }
    public class MiddleMouseDown : MouseButtonActionBase { public MiddleMouseDown(Pixel pixel) : base(pixel, StandardMouseButtons.Middle, true) { } }
    public class MiddleMouseUp : MouseButtonActionBase { public MiddleMouseUp(Pixel pixel) : base(pixel, StandardMouseButtons.Middle, false) { } }

    public class MouseMove : IMouseAction
    {
        public MouseMove(Pixel pixel) { Pixel = pixel; DateTime = DateTime.Now; }
        public Pixel Pixel { get; private set; }
        public DateTime DateTime { get; private set; }
        public string Description { get { return "mouse move " + Pixel; } }
    }

    /// <summary>The cursor left the control.</summary>
    public class MouseLeave : IUserAction
    {
        public MouseLeave() { DateTime = DateTime.Now; }
        public DateTime DateTime { get; private set; }
        public string Description { get { return "mouse leave"; } }
    }

    public class MouseWheelUp : IMouseAction
    {
        public MouseWheelUp(Pixel pixel) { Pixel = pixel; DateTime = DateTime.Now; }
        public Pixel Pixel { get; private set; }
        public DateTime DateTime { get; private set; }
        public string Description { get { return "mouse wheel up " + Pixel; } }
    }

    public class MouseWheelDown : IMouseAction
    {
        public MouseWheelDown(Pixel pixel) { Pixel = pixel; DateTime = DateTime.Now; }
        public Pixel Pixel { get; private set; }
        public DateTime DateTime { get; private set; }
        public string Description { get { return "mouse wheel down " + Pixel; } }
    }

    public class KeyDown : IKeyboardAction
    {
        public KeyDown(Key key) { Key = key; DateTime = DateTime.Now; }
        public Key Key { get; private set; }
        public DateTime DateTime { get; private set; }
        public string Description { get { return "key down " + Key; } }
    }

    public class KeyUp : IKeyboardAction
    {
        public KeyUp(Key key) { Key = key; DateTime = DateTime.Now; }
        public Key Key { get; private set; }
        public DateTime DateTime { get; private set; }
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
            var p = new Pixel(mouse.Pixel.X + dx, mouse.Pixel.Y + dy);
            if (action is LeftMouseDown) return new LeftMouseDown(p);
            if (action is LeftMouseUp) return new LeftMouseUp(p);
            if (action is RightMouseDown) return new RightMouseDown(p);
            if (action is RightMouseUp) return new RightMouseUp(p);
            if (action is MiddleMouseDown) return new MiddleMouseDown(p);
            if (action is MiddleMouseUp) return new MiddleMouseUp(p);
            if (action is MouseMove) return new MouseMove(p);
            if (action is MouseWheelUp) return new MouseWheelUp(p);
            if (action is MouseWheelDown) return new MouseWheelDown(p);
            return action;
        }
    }
}
