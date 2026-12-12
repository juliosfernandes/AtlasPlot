using System;

namespace AtlasPlot.Interactivity
{
    /// <summary>A low-level input event coming from a control (like ScottPlot's IUserAction).</summary>
    public interface IUserAction
    {
        string Description { get; }
        DateTime DateTime { get; }
    }

    public interface IMouseAction : IUserAction
    {
        Pixel Pixel { get; }
    }

    public interface IMouseButtonAction : IMouseAction
    {
        MouseButton Button { get; }
        bool IsPressed { get; }
    }

    public interface IKeyboardAction : IUserAction
    {
        Key Key { get; }
    }
}
