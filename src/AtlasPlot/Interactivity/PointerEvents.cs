using System;
using Pixel = ScottPlot.Pixel;

namespace AtlasPlot.Interactivity
{
    /// <summary>The modifier keys held during an input event, as Avalonia names them.</summary>
    [Flags]
    public enum KeyModifiers
    {
        /// <summary>None.</summary>
        None = 0,
        /// <summary>Alt.</summary>
        Alt = 1,
        /// <summary>Control.</summary>
        Control = 2,
        /// <summary>Shift.</summary>
        Shift = 4,
        /// <summary>The Windows or Command key.</summary>
        Meta = 8,
    }

    /// <summary>What a pointer is.</summary>
    public enum PointerType
    {
        /// <summary>A mouse.</summary>
        Mouse,
        /// <summary>A finger.</summary>
        Touch,
        /// <summary>A pen.</summary>
        Pen,
    }

    /// <summary>The device behind a pointer event.</summary>
    public sealed class Pointer
    {
        internal static readonly Pointer Mouse = new Pointer(0, PointerType.Mouse);
        internal static readonly Pointer Touch = new Pointer(1, PointerType.Touch);

        internal Pointer(int id, PointerType type)
        {
            Id = id;
            Type = type;
        }

        /// <summary>An id for the device.</summary>
        public int Id { get; private set; }

        /// <summary>A mouse, a finger or a pen.</summary>
        public PointerType Type { get; private set; }
    }

    /// <summary>The buttons held at a pointer event.</summary>
    public sealed class PointerPointProperties
    {
        internal PointerPointProperties(bool left, bool right, bool middle)
        {
            IsLeftButtonPressed = left;
            IsRightButtonPressed = right;
            IsMiddleButtonPressed = middle;
        }

        /// <summary>True while the left button (or a finger) is down.</summary>
        public bool IsLeftButtonPressed { get; private set; }

        /// <summary>True while the right button is down.</summary>
        public bool IsRightButtonPressed { get; private set; }

        /// <summary>True while the middle button is down.</summary>
        public bool IsMiddleButtonPressed { get; private set; }
    }

    /// <summary>Where a pointer is and which of its buttons are held.</summary>
    public sealed class PointerPoint
    {
        internal PointerPoint(Pointer pointer, Pixel position, PointerPointProperties properties)
        {
            Pointer = pointer;
            Position = position;
            Properties = properties;
        }

        /// <summary>The device.</summary>
        public Pointer Pointer { get; private set; }

        /// <summary>The position, relative to the element asked for.</summary>
        public Pixel Position { get; private set; }

        /// <summary>The buttons held.</summary>
        public PointerPointProperties Properties { get; private set; }
    }

    /// <summary>
    /// A pointer moved (<see cref="FigureElement.PointerMoved"/>), and the base of the press and release events. As in
    /// Avalonia: <see cref="GetPosition"/>, <see cref="GetCurrentPoint"/>, <see cref="KeyModifiers"/>, <see cref="Pointer"/>.
    /// </summary>
    public class PointerEventArgs : RoutedEventArgs
    {
        internal PointerEventArgs(RoutedEvent routedEvent, FigureElement source, UserInputProcessor input, Pointer pointer, Pixel pixel,
                                  KeyModifiers modifiers, PointerPointProperties properties, DateTime timestamp)
            : base(routedEvent, source)
        {
            Input = input;
            Pointer = pointer;
            Pixel = pixel;
            KeyModifiers = modifiers;
            Properties = properties;
            Timestamp = timestamp;
        }

        internal UserInputProcessor Input { get; private set; }

        /// <summary>The position in the figure (pixels from its top left corner).</summary>
        internal Pixel Pixel { get; private set; }

        internal PointerPointProperties Properties { get; private set; }

        /// <summary>The device.</summary>
        public Pointer Pointer { get; private set; }

        /// <summary>The modifier keys held.</summary>
        public KeyModifiers KeyModifiers { get; private set; }

        /// <summary>When it happened.</summary>
        public DateTime Timestamp { get; private set; }

        /// <summary>The position relative to the top left corner of <paramref name="relativeTo"/>, or of the figure when null.</summary>
        public Pixel GetPosition(FigureElement relativeTo)
        {
            if (relativeTo == null) return Pixel;
            return new Pixel(Pixel.X - relativeTo.LastRect.Left, Pixel.Y - relativeTo.LastRect.Top);
        }

        /// <summary>The position relative to <paramref name="relativeTo"/>, with the buttons held.</summary>
        public PointerPoint GetCurrentPoint(FigureElement relativeTo)
        {
            return new PointerPoint(Pointer, GetPosition(relativeTo), Properties);
        }

        internal static KeyModifiers From(Modifiers modifiers)
        {
            KeyModifiers k = KeyModifiers.None;
            if ((modifiers & Modifiers.Control) != 0) k |= KeyModifiers.Control;
            if ((modifiers & Modifiers.Shift) != 0) k |= KeyModifiers.Shift;
            if ((modifiers & Modifiers.Alt) != 0) k |= KeyModifiers.Alt;
            return k;
        }
    }

    /// <summary>A button went down (<see cref="FigureElement.PointerPressed"/>).</summary>
    public class PointerPressedEventArgs : PointerEventArgs
    {
        internal PointerPressedEventArgs(FigureElement source, UserInputProcessor input, Pointer pointer, Pixel pixel, KeyModifiers modifiers,
                                         PointerPointProperties properties, DateTime timestamp, int clickCount)
            : base(FigureElement.PointerPressedEvent, source, input, pointer, pixel, modifiers, properties, timestamp)
        {
            ClickCount = clickCount;
        }

        /// <summary>1 for a click, 2 for the second click of a double click, and so on.</summary>
        public int ClickCount { get; private set; }
    }

    /// <summary>A button went up (<see cref="FigureElement.PointerReleased"/>).</summary>
    public class PointerReleasedEventArgs : PointerEventArgs
    {
        internal PointerReleasedEventArgs(FigureElement source, UserInputProcessor input, Pointer pointer, Pixel pixel, KeyModifiers modifiers,
                                          PointerPointProperties properties, DateTime timestamp, MouseButton button)
            : base(FigureElement.PointerReleasedEvent, source, input, pointer, pixel, modifiers, properties, timestamp)
        {
            InitialPressMouseButton = button;
        }

        /// <summary>The button that went up.</summary>
        public MouseButton InitialPressMouseButton { get; private set; }
    }
}
