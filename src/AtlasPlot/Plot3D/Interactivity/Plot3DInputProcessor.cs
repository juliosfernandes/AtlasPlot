using System.Collections.Generic;
using AtlasPlot.Plot3D.Interactivity.UserActionResponses;
using AtlasPlot.Interactivity.UserActions;
using AtlasPlot.Interactivity;

namespace AtlasPlot.Plot3D.Interactivity
{
    /// <summary>
    /// Receives <see cref="IUserAction"/>s from a control and dispatches them to the
    /// <see cref="UserActionResponses"/> (like ScottPlot's Plot3DInputProcessor). A response that returns
    /// <see cref="ResponseInfo.IsPrimary"/> receives all following actions until it releases.
    /// </summary>
    public class Plot3DInputProcessor
    {
        private readonly IPlotControl3D control;
        private IUserActionResponse primaryResponse;

        public Plot3DInputProcessor(IPlotControl3D control)
        {
            this.control = control;
            UserActionResponses = DefaultResponses();
        }

        public bool IsEnabled { get; set; } = true;
        public KeyboardState KeyState { get; } = new KeyboardState();
        public List<IUserActionResponse> UserActionResponses { get; private set; }

        /// <summary>
        /// Middle drag: pan. Right drag: rotate. Wheel: zoom at the cursor. The left button is left free for the
        /// application (selection, dragging data...): add, for example, <c>new SingleClickSelect(StandardMouseButtons.Left)</c>.
        /// </summary>
        public static List<IUserActionResponse> DefaultResponses()
        {
            return new List<IUserActionResponse>
            {
                new MouseDragPan(StandardMouseButtons.Middle),
                new MouseDragRotate(StandardMouseButtons.Right),
                new MouseWheelZoom(),
                new MouseMoveHover(),
                new KeyboardAutoscale(),
                new KeyboardAutoZoom(),
                new KeyboardViewPresets(),
                new KeyboardClearSelection(),
            };
        }

        /// <summary>Removes all responses (no interactivity) until defaults are restored.</summary>
        public void Disable() { IsEnabled = false; }

        public void Enable() { IsEnabled = true; }

        public void RestoreDefaults()
        {
            UserActionResponses = DefaultResponses();
            Reset();
        }

        public void Reset()
        {
            primaryResponse = null;
            KeyState.Reset();
            foreach (var r in UserActionResponses) r.ResetState(control.Plot);
        }

        public void Process(IUserAction action)
        {
            if (!IsEnabled) return;

            KeyState.Process(action);
            bool refresh = false;

            if (primaryResponse != null)
            {
                ResponseInfo info = primaryResponse.Execute(control.Plot, action, KeyState);
                refresh |= info.RefreshNeeded;
                if (!info.IsPrimary)
                {
                    // the others missed the actions handled exclusively by the primary (e.g. the mouse-up
                    // that ended a drag), so their half-started state is no longer valid
                    foreach (var r in UserActionResponses)
                        if (r != primaryResponse) r.ResetState(control.Plot);
                    primaryResponse = null;
                }
            }
            else
            {
                foreach (var response in UserActionResponses)
                {
                    ResponseInfo info = response.Execute(control.Plot, action, KeyState);
                    refresh |= info.RefreshNeeded;
                    if (info.IsPrimary)
                    {
                        primaryResponse = response;
                        break;
                    }
                    if (info.Handled) break;
                }
            }

            if (refresh) control.Refresh();
        }

        #region Helpers for controls

        public void ProcessMouseDown(Pixel pixel, MouseButton button)
        {
            if (button == StandardMouseButtons.Left) Process(new LeftMouseDown(pixel));
            else if (button == StandardMouseButtons.Right) Process(new RightMouseDown(pixel));
            else if (button == StandardMouseButtons.Middle) Process(new MiddleMouseDown(pixel));
        }

        public void ProcessMouseUp(Pixel pixel, MouseButton button)
        {
            if (button == StandardMouseButtons.Left) Process(new LeftMouseUp(pixel));
            else if (button == StandardMouseButtons.Right) Process(new RightMouseUp(pixel));
            else if (button == StandardMouseButtons.Middle) Process(new MiddleMouseUp(pixel));
        }

        public void ProcessMouseMove(Pixel pixel) { Process(new MouseMove(pixel)); }

        public void ProcessMouseLeave() { Process(new MouseLeave()); }

        /// <summary><paramref name="delta"/> &gt; 0 scrolls up (zoom in).</summary>
        public void ProcessMouseWheel(Pixel pixel, float delta)
        {
            if (delta > 0) Process(new MouseWheelUp(pixel));
            else if (delta < 0) Process(new MouseWheelDown(pixel));
        }

        public void ProcessKeyDown(Key key) { Process(new KeyDown(key)); }

        public void ProcessKeyUp(Key key) { Process(new KeyUp(key)); }

        /// <summary>Call when the control loses focus so stuck modifier keys are cleared.</summary>
        public void ProcessLostFocus()
        {
            KeyState.Reset();
            primaryResponse = null;
        }

        #endregion
    }
}
