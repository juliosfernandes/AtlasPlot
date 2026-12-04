using System;
using Plot3D.Interactivity.UserActions;

namespace Plot3D.Interactivity.UserActionResponses
{
    /// <summary>
    /// Base for click-and-drag responses. The drag starts once the cursor moves more than
    /// <see cref="DragThresholdPx"/> from where the button went down; from then on the response is primary.
    /// </summary>
    public abstract class MouseDragResponseBase : IUserActionResponse
    {
        private bool pressed;
        private bool dragging;
        private Pixel start;
        private Pixel previous;

        protected MouseDragResponseBase(MouseButton button)
        {
            Button = button;
        }

        public MouseButton Button { get; private set; }

        /// <summary>If set, this key must be held when the button goes down for the drag to start.</summary>
        public Key RequiredKey { get; set; }

        public float DragThresholdPx { get; set; } = 3f;

        protected abstract void BeginDrag(Plot plot, Pixel start);

        protected abstract void Drag(Plot plot, Pixel start, Pixel previous, Pixel current);

        public ResponseInfo Execute(Plot plot, IUserAction userAction, KeyboardState keys)
        {
            var buttonAction = userAction as IMouseButtonAction;
            if (buttonAction != null && buttonAction.Button == Button)
            {
                if (buttonAction.IsPressed)
                {
                    pressed = RequiredKey == null || keys.IsPressed(RequiredKey);
                    dragging = false;
                    start = previous = buttonAction.Pixel;
                    return ResponseInfo.NoActionRequired;
                }

                bool wasDragging = dragging;
                pressed = dragging = false;
                return wasDragging ? ResponseInfo.Refresh : ResponseInfo.NoActionRequired; // releases primary
            }

            var move = userAction as MouseMove;
            if (move != null && pressed)
            {
                if (!dragging)
                {
                    if (move.Pixel.DistanceTo(start) < DragThresholdPx) return ResponseInfo.NoActionRequired;
                    dragging = true;
                    BeginDrag(plot, start);
                }
                Drag(plot, start, previous, move.Pixel);
                previous = move.Pixel;
                return ResponseInfo.RefreshPrimary;
            }

            return ResponseInfo.NoActionRequired;
        }

        public void ResetState(Plot plot)
        {
            pressed = false;
            dragging = false;
        }
    }

    /// <summary>Orbits the camera (azimuth/elevation) while dragging.</summary>
    public class MouseDragRotate : MouseDragResponseBase
    {
        private float azimuth0, elevation0;

        public MouseDragRotate(MouseButton button) : base(button) { }

        public float DegreesPerPixel { get; set; } = 0.4f;

        protected override void BeginDrag(Plot plot, Pixel start)
        {
            azimuth0 = plot.Camera.Azimuth;
            elevation0 = plot.Camera.Elevation;
        }

        protected override void Drag(Plot plot, Pixel start, Pixel previous, Pixel current)
        {
            plot.Camera.Azimuth = azimuth0 - (current.X - start.X) * DegreesPerPixel;
            plot.Camera.Elevation = elevation0 - (current.Y - start.Y) * DegreesPerPixel;
        }
    }

    /// <summary>Moves the camera target in the screen plane so the scene follows the cursor.</summary>
    public class MouseDragPan : MouseDragResponseBase
    {
        public MouseDragPan(MouseButton button) : base(button) { }

        protected override void BeginDrag(Plot plot, Pixel start) { }

        protected override void Drag(Plot plot, Pixel start, Pixel previous, Pixel current)
        {
            int height = plot.LastRender != null ? plot.LastRender.Size.Height : 600;
            plot.Camera.Pan(current.X - previous.X, current.Y - previous.Y, height);
        }
    }

    /// <summary>Zooms continuously while dragging vertically (down zooms out).</summary>
    public class MouseDragZoom : MouseDragResponseBase
    {
        public MouseDragZoom(MouseButton button) : base(button) { }

        public float Sensitivity { get; set; } = 0.01f;

        protected override void BeginDrag(Plot plot, Pixel start) { }

        protected override void Drag(Plot plot, Pixel start, Pixel previous, Pixel current)
        {
            plot.Camera.Zoom((float)Math.Exp((current.Y - previous.Y) * Sensitivity));
        }
    }
}
