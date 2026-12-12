using System;
using AtlasPlot.Interactivity.UserActions;
using AtlasPlot.Interactivity;

namespace AtlasPlot.Plot3D.Interactivity.UserActionResponses
{
    /// <summary>Wheel up zooms in, wheel down zooms out, keeping the point under the cursor fixed.</summary>
    public class MouseWheelZoom : IUserActionResponse
    {
        public float ZoomFactor { get; set; } = 1.15f;

        public ResponseInfo Execute(Plot plot, IUserAction userAction, KeyboardState keys)
        {
            var up = userAction as MouseWheelUp;
            if (up != null) { plot.ZoomAt(up.Pixel, 1f / ZoomFactor); return ResponseInfo.Refresh; }
            var down = userAction as MouseWheelDown;
            if (down != null) { plot.ZoomAt(down.Pixel, ZoomFactor); return ResponseInfo.Refresh; }
            return ResponseInfo.NoActionRequired;
        }

        public void ResetState(Plot plot) { }
    }

    /// <summary>Double click: auto-scale the axes to the data and auto-zoom the camera.</summary>
    public class DoubleClickAutoScale : IUserActionResponse
    {
        private DateTime lastDown = DateTime.MinValue;
        private Pixel lastPixel;

        public DoubleClickAutoScale(MouseButton button) { Button = button; }

        public MouseButton Button { get; private set; }
        public TimeSpan MaxInterval { get; set; } = TimeSpan.FromMilliseconds(400);
        public float MaxDistancePx { get; set; } = 5f;

        public ResponseInfo Execute(Plot plot, IUserAction userAction, KeyboardState keys)
        {
            var down = userAction as IMouseButtonAction;
            if (down == null || !down.IsPressed || down.Button != Button) return ResponseInfo.NoActionRequired;

            bool isDouble = down.DateTime - lastDown <= MaxInterval && down.Pixel.DistanceTo(lastPixel) <= MaxDistancePx;
            lastDown = isDouble ? DateTime.MinValue : down.DateTime;
            lastPixel = down.Pixel;
            if (!isDouble) return ResponseInfo.NoActionRequired;

            plot.AutoScale();
            plot.AutoZoom();
            return ResponseInfo.Refresh;
        }

        public void ResetState(Plot plot) { lastDown = DateTime.MinValue; }
    }

    /// <summary>
    /// Click (press and release without dragging) selects the nearest <see cref="ISelectable3D"/> element;
    /// holding Control adds to / toggles in the selection. Clicking empty space clears it.
    /// </summary>
    public class SingleClickSelect : IUserActionResponse
    {
        private bool pressed;
        private Pixel downPixel;

        public SingleClickSelect(MouseButton button) { Button = button; }

        public MouseButton Button { get; private set; }
        public float MaxMovePx { get; set; } = 3f;
        public float TolerancePx { get; set; } = 8f;
        public Key AdditiveKey { get; set; } = StandardKeys.Control;

        public ResponseInfo Execute(Plot plot, IUserAction userAction, KeyboardState keys)
        {
            var action = userAction as IMouseButtonAction;
            if (action == null || action.Button != Button) return ResponseInfo.NoActionRequired;

            if (action.IsPressed)
            {
                pressed = true;
                downPixel = action.Pixel;
                return ResponseInfo.NoActionRequired;
            }

            if (!pressed) return ResponseInfo.NoActionRequired;
            pressed = false;
            if (action.Pixel.DistanceTo(downPixel) > MaxMovePx) return ResponseInfo.NoActionRequired;

            plot.SelectAt(action.Pixel, keys.IsPressed(AdditiveKey), TolerancePx);
            return ResponseInfo.Refresh;
        }

        public void ResetState(Plot plot) { pressed = false; }
    }

    /// <summary>
    /// Hover: on mouse move (outside drags) calls <see cref="Plot.HoverAt"/>, which hit-tests the
    /// <see cref="IHitTestable3D"/> plottables accepted by <see cref="Filter"/> and stores the result in
    /// <see cref="Plot.CurrentHover"/>. A redraw is requested only when the hovered element changes; each plottable
    /// decides in its Render how (or whether) to highlight itself. Pressing a button or leaving the control clears it.
    /// </summary>
    public class MouseMoveHover : IUserActionResponse
    {
        private DateTime lastHitTest = DateTime.MinValue;

        public float TolerancePx { get; set; } = 8f;

        /// <summary>Which plottables take part in hovering (null = every visible IHitTestable3D).</summary>
        public Func<IPlottable3D, bool> Filter { get; set; }

        /// <summary>Minimum time between hit tests (0 = every mouse move). Raise it for very large meshes.</summary>
        public int MinIntervalMs { get; set; }

        public ResponseInfo Execute(Plot plot, IUserAction userAction, KeyboardState keys)
        {
            var move = userAction as MouseMove;
            if (move != null)
            {
                if (MinIntervalMs > 0 && (move.DateTime - lastHitTest).TotalMilliseconds < MinIntervalMs)
                    return ResponseInfo.NoActionRequired;
                lastHitTest = move.DateTime;
                return plot.HoverAt(move.Pixel, TolerancePx, Filter) ? ResponseInfo.Refresh : ResponseInfo.NoActionRequired;
            }

            var button = userAction as IMouseButtonAction;
            if (userAction is MouseLeave || (button != null && button.IsPressed))
                return plot.ClearHover() ? ResponseInfo.Refresh : ResponseInfo.NoActionRequired;

            return ResponseInfo.NoActionRequired;
        }

        public void ResetState(Plot plot) { lastHitTest = DateTime.MinValue; }
    }

    /// <summary>Base for responses triggered by a single key press.</summary>
    public abstract class KeyPressResponseBase : IUserActionResponse
    {
        public ResponseInfo Execute(Plot plot, IUserAction userAction, KeyboardState keys)
        {
            var down = userAction as KeyDown;
            if (down == null) return ResponseInfo.NoActionRequired;
            return OnKeyDown(plot, down.Key, keys) ? ResponseInfo.Refresh : ResponseInfo.NoActionRequired;
        }

        /// <summary>Return true if the key was handled and the plot must be redrawn.</summary>
        protected abstract bool OnKeyDown(Plot plot, Key key, KeyboardState keys);

        public void ResetState(Plot plot) { }
    }

    /// <summary>A: auto-scale the axes to the data.</summary>
    public class KeyboardAutoscale : KeyPressResponseBase
    {
        public Key Key { get; set; } = StandardKeys.Character('A');

        protected override bool OnKeyDown(Plot plot, Key key, KeyboardState keys)
        {
            if (!key.Equals(Key)) return false;
            plot.AutoScale();
            return true;
        }
    }

    /// <summary>F: auto-zoom (fit the axis box in view, keeping the rotation).</summary>
    public class KeyboardAutoZoom : KeyPressResponseBase
    {
        public Key Key { get; set; } = StandardKeys.Character('F');

        protected override bool OnKeyDown(Plot plot, Key key, KeyboardState keys)
        {
            if (!key.Equals(Key)) return false;
            plot.AutoZoom();
            return true;
        }
    }

    /// <summary>0 isometric, 1 XY, 2 XZ, 3 YZ, R/Home reset view, P toggle perspective/orthographic.</summary>
    public class KeyboardViewPresets : KeyPressResponseBase
    {
        protected override bool OnKeyDown(Plot plot, Key key, KeyboardState keys)
        {
            switch (key.Name)
            {
                case "0": plot.SetView(ViewPreset.Isometric); return true;
                case "1": plot.SetView(ViewPreset.XY); return true;
                case "2": plot.SetView(ViewPreset.XZ); return true;
                case "3": plot.SetView(ViewPreset.YZ); return true;
                case "R":
                case "Home": plot.ResetView(); return true;
                case "P": plot.Camera.Orthographic = !plot.Camera.Orthographic; return true;
                default: return false;
            }
        }
    }

    /// <summary>Escape: clear the selection.</summary>
    public class KeyboardClearSelection : KeyPressResponseBase
    {
        protected override bool OnKeyDown(Plot plot, Key key, KeyboardState keys)
        {
            if (!key.Equals(StandardKeys.Escape)) return false;
            plot.ClearSelection();
            return true;
        }
    }
}
