using System;
using Pixel = ScottPlot.Pixel;

namespace AtlasPlot.Interactivity
{
    /// <summary>A low-level input event from a control: a mouse button, a mouse move, the wheel, a key.</summary>
    public interface IUserAction
    {
        /// <summary>A short text for logs and debugging, such as "Left mouse down (10, 20)".</summary>
        string Description { get; }

        /// <summary>When the action happened.</summary>
        DateTime DateTime { get; }
    }

    /// <summary>A mouse action, at a pixel.</summary>
    public interface IMouseAction : IUserAction
    {
        /// <summary>Where the mouse is, in figure pixels.</summary>
        Pixel Pixel { get; }
    }

    /// <summary>A mouse button pressed or released.</summary>
    public interface IMouseButtonAction : IMouseAction
    {
        /// <summary>The button.</summary>
        MouseButton Button { get; }

        /// <summary>True when the button went down, false when it went up.</summary>
        bool IsPressed { get; }
    }

    /// <summary>A key pressed or released.</summary>
    public interface IKeyboardAction : IUserAction
    {
        /// <summary>The key.</summary>
        Key Key { get; }
    }
}
