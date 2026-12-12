using System;

namespace AtlasPlot.Plot3D.Interactivity.UserActions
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
}
