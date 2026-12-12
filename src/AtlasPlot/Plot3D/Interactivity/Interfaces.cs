using System;

namespace AtlasPlot.Plot3D.Interactivity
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

    /// <summary>
    /// Turns user actions into changes to the plot (like ScottPlot's IUserActionResponse). Responses are
    /// stateful: e.g. a drag remembers where it started.
    /// </summary>
    public interface IUserActionResponse
    {
        ResponseInfo Execute(Plot plot, IUserAction userAction, KeyboardState keys);

        /// <summary>Forgets any in-progress interaction.</summary>
        void ResetState(Plot plot);
    }

    /// <summary>Result of <see cref="IUserActionResponse.Execute"/>.</summary>
    public struct ResponseInfo
    {
        /// <summary>The plot changed and must be redrawn.</summary>
        public bool RefreshNeeded;

        /// <summary>
        /// The response wants exclusive access to the next actions (e.g. during a drag). While true, the
        /// <see cref="UserInputProcessor"/> sends actions to this response only.
        /// </summary>
        public bool IsPrimary;

        /// <summary>The action is used up: the responses after this one in the list do not receive it.</summary>
        public bool Handled;

        public static readonly ResponseInfo NoActionRequired = new ResponseInfo();

        /// <summary>Redraw, and keep the action from the responses that come after this one.</summary>
        public static readonly ResponseInfo RefreshHandled = new ResponseInfo { RefreshNeeded = true, Handled = true };
        public static readonly ResponseInfo Refresh = new ResponseInfo { RefreshNeeded = true };
        public static readonly ResponseInfo RefreshPrimary = new ResponseInfo { RefreshNeeded = true, IsPrimary = true };
    }
}
