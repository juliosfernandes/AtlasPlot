using System;
using System.Collections.Generic;
using AtlasPlot.Animations;
using UA = AtlasPlot.Interactivity.UserActions;
using Pixel = ScottPlot.Pixel;

namespace AtlasPlot.Interactivity
{
    /// <summary>
    /// Fingers on a touch screen turned into the figure's mouse gestures, for the controls that get touches (the
    /// browser, a native window): a tap clicks, a long press is the right click (the context menu), a drag moves what it
    /// starts on (an object, a slider) or else rotates a 3D axes and pans the others, two fingers spread or closed zoom
    /// at their middle (one wheel notch at a time), two fingers moving together pan, a two-finger tap is the middle
    /// click (autoscale). Buttons and player bars under a finger take it as the left button; a tap on a hidden player
    /// bar only shows it. A finger let go while it rotates or pans keeps the view going (inertia), slowing down, until
    /// it stops or another finger touches; the control calls <see cref="Tick"/> on its timer for that.
    /// </summary>
    internal sealed class TouchGestures
    {
        private readonly FigureHost host;

        public TouchGestures(FigureHost host) { this.host = host; }

        // an action made from a finger: the pointer events say so (a list scrolls with a finger, drags with the mouse)
        private void SendTouch(IUserAction action)
        {
            if (host.Input != null) host.Input.IsTouch = true;
            try { host.Send(action); }
            finally { if (host.Input != null) host.Input.IsTouch = false; }
        }


        // what one or two fingers are doing
        private enum TouchMode { None, Pending, Left, Rotate, Pan, Pinch, Done }

        private readonly Dictionary<long, Pixel> touches = new Dictionary<long, Pixel>();
        private TouchMode touchMode;
        private Pixel touchStart, touchLast;
        private DateTime touchStartTime;
        private bool revealOnly;            // a tap on a hidden player bar only shows it
        private float pinchDistance;        // distance at the last zoom step
        private Pixel pinchStart, pinchLast;
        private bool pinchPanning;
        private DateTime pinchTime;
        private bool pinchZoomed;

        private const float TouchSlop = 8;       // pixels a finger may move and still tap
        private const double LongPress = 0.5;    // seconds

        /// <summary>A finger touches the figure at <paramref name="p"/> (<paramref name="id"/> tells the fingers apart).</summary>
        public void Down(long id, Pixel p)
        {
            StopCoasting();   // a finger stops a view still moving
            touches[id] = p;

            if (touches.Count == 1)
            {
                velocityX = velocityY = 0;
                lastMoveTime = default(DateTime);
                touchStart = touchLast = p;
                touchStartTime = DateTime.UtcNow;
                revealOnly = false;
                if (OnControl(p, out revealOnly))
                {
                    touchMode = TouchMode.Left;   // the player's bar, a button: the finger is the left button
                    SendTouch(new UA.MouseMove(p));
                    SendTouch(new UA.LeftMouseDown(p));
                }
                else touchMode = TouchMode.Pending;   // a tap, a long press or a drag: decided by what follows
                return;
            }

            if (touches.Count == 2)
            {
                EndSingle(touchLast);
                touchMode = TouchMode.Pinch;
                Pixel a, b2;
                TwoFingers(out a, out b2);
                pinchStart = pinchLast = Mid(a, b2);
                pinchDistance = Math.Max(1, Distance(a, b2));
                pinchPanning = false;
                pinchZoomed = false;
                pinchTime = DateTime.UtcNow;
            }
        }

        /// <summary>A finger moves to <paramref name="p"/>.</summary>
        public void Move(long id, Pixel p)
        {
            if (!touches.ContainsKey(id)) return;
            touches[id] = p;

            switch (touchMode)
            {
                case TouchMode.Pending:
                    if (Distance(p, touchStart) <= TouchSlop) return;
                    SendTouch(new UA.MouseMove(touchStart));
                    if (TakesLeftDrag(touchStart)) touchMode = TouchMode.Left;
                    else
                    {
                        // a drag of the view: rotate a 3D axes (unless its rotation is unbound), pan the others, as the
                        // right and middle buttons do
                        Axes axes = host.Figure.AxesAt(touchStart);
                        touchMode = axes is IRotatable && RotateBound() ? TouchMode.Rotate : TouchMode.Pan;
                        if (touchMode == TouchMode.Rotate) SendTouch(new UA.RightMouseDown(touchStart));
                        else SendTouch(new UA.MiddleMouseDown(touchStart));
                    }
                    SendTouch(new UA.MouseMove(p));
                    break;
                case TouchMode.Rotate:
                case TouchMode.Pan:
                    Track(p);
                    SendTouch(new UA.MouseMove(p));
                    break;
                case TouchMode.Left:
                    SendTouch(new UA.MouseMove(p));
                    break;
                case TouchMode.Pinch:
                    if (touches.Count < 2) return;
                    Pixel a, b2;
                    TwoFingers(out a, out b2);
                    Pixel mid = Mid(a, b2);
                    float d = Math.Max(1, Distance(a, b2));
                    // two fingers moving together pan (the middle button); started late so a pure pinch is no click
                    if (!pinchPanning && Distance(mid, pinchStart) > TouchSlop)
                    {
                        pinchPanning = true;
                        SendTouch(new UA.MouseMove(pinchStart));
                        SendTouch(new UA.MiddleMouseDown(pinchStart));
                    }
                    if (pinchPanning) SendTouch(new UA.MouseMove(mid));
                    // spreading or closing them zooms at their middle, one wheel notch at a time
                    double step = Math.Max(1.01, host.Input.WheelZoomFactor);
                    while (d / pinchDistance > step) { SendTouch(new UA.MouseWheelUp(mid)); pinchDistance *= (float)step; pinchZoomed = true; }
                    while (pinchDistance / d > step) { SendTouch(new UA.MouseWheelDown(mid)); pinchDistance /= (float)step; pinchZoomed = true; }
                    pinchLast = mid;
                    break;
            }
            touchLast = p;
        }

        /// <summary>A finger leaves the figure (or the touch is cancelled) at <paramref name="p"/>.</summary>
        public void Up(long id, Pixel p)
        {
            if (!touches.ContainsKey(id)) return;
            touches.Remove(id);

            if (touchMode == TouchMode.Pinch)
            {
                if (touches.Count > 0) return;   // wait for the last finger
                if (pinchPanning) SendTouch(new UA.MiddleMouseUp(pinchLast));
                else if (!pinchZoomed && (DateTime.UtcNow - pinchTime).TotalSeconds < 0.3)
                {
                    // a two-finger tap: the middle click (autoscale)
                    SendTouch(new UA.MouseMove(pinchStart));
                    SendTouch(new UA.MiddleMouseDown(pinchStart));
                    SendTouch(new UA.MiddleMouseUp(pinchStart));
                }
                touchMode = TouchMode.None;
                return;
            }

            if (touches.Count > 0) return;
            if (touchMode == TouchMode.Pending)
            {
                SendTouch(new UA.MouseMove(touchStart));   // shows the player's bar, hovers what is under the finger
                if (!revealOnly)
                {
                    SendTouch(new UA.LeftMouseDown(touchStart));
                    SendTouch(new UA.LeftMouseUp(touchStart));
                }
            }
            else if ((touchMode == TouchMode.Rotate || touchMode == TouchMode.Pan) && Inertia && StartCoasting(p)) return;
            else EndSingle(p);
            touchMode = TouchMode.None;
        }

        /// <summary>
        /// Presses the left button where a finger starts to drag, and keeps it when something takes it: a response or an
        /// element (moving an object, a vertex, a slider) or a draggable item under the finger (DragItem). Otherwise
        /// the press is undone, and the finger moves the view.
        /// </summary>
        private bool TakesLeftDrag(Pixel start)
        {
            SendTouch(new UA.LeftMouseDown(start));
            lock (host.Sync)
            {
                UserInputProcessor input = host.Input;
                if (input.IsHeld) return true;
                // a drag mode other than Pan (an axes toolbar's zoom or select): the finger draws its rectangle
                FigureIntent mode = input.DragMode;
                if (mode != null && mode != FigureIntent.Pan && host.Figure.AxesAt(start) != null) return true;
                Axes axes = host.Figure.AxesAt(start);
                bool dragItem = false;
                foreach (Gesture g in input.Bindings.GesturesFor(FigureIntent.DragItem))
                    if (g.Equals(Gesture.Drag(MouseButton.Left))) dragItem = true;
                if (dragItem && axes != null && axes.HitTest(start, HitTestPurpose.Drag) != null) return true;
                input.Reset();   // nobody wanted the press: forget it (no click, no rectangle)
                return false;
            }
        }

        // the right drag still rotates (a recipe can unbind it, e.g. to lock the view of a map)
        private bool RotateBound()
        {
            lock (host.Sync)
                foreach (Gesture g in host.Input.Bindings.GesturesFor(FigureIntent.Rotate))
                    if (g.Equals(Gesture.Drag(MouseButton.Right))) return true;
            return false;
        }

        /// <summary>Releases the button the single finger was holding.</summary>
        private void EndSingle(Pixel p)
        {
            switch (touchMode)
            {
                case TouchMode.Left: SendTouch(new UA.LeftMouseUp(p)); break;
                case TouchMode.Rotate: SendTouch(new UA.RightMouseUp(p)); break;
                case TouchMode.Pan: SendTouch(new UA.MiddleMouseUp(p)); break;
            }
            touchMode = TouchMode.None;
        }

        /// <summary>
        /// A finger held still is the right click (the context menu): call it often (on the control's timer). True when
        /// it just did, for the control to answer (a vibration).
        /// </summary>
        /// <summary>
        /// True (the default) for a view that keeps rotating or panning after a quick swipe, slowing down.
        /// </summary>
        public bool Inertia { get; set; } = true;

        // the finger's speed (pixels a second, smoothed) while it rotates or pans, and the view going on after it
        private float velocityX, velocityY;
        private DateTime lastMoveTime;
        private bool coasting;
        private TouchMode coastMode;
        private float coastX, coastY;
        private DateTime coastTime;

        private const float CoastStart = 250;      // pixels a second: slower swipes stop where the finger leaves
        private const float CoastStop = 20;
        private const double CoastHalfLife = 0.18; // seconds for the speed to halve

        private void Track(Pixel p)
        {
            DateTime now = DateTime.UtcNow;
            double dt = (now - lastMoveTime).TotalSeconds;
            if (lastMoveTime != default(DateTime) && dt > 0.001 && dt < 0.2)
            {
                float vx = (float)((p.X - touchLast.X) / dt), vy = (float)((p.Y - touchLast.Y) / dt);
                velocityX = 0.6f * vx + 0.4f * velocityX;
                velocityY = 0.6f * vy + 0.4f * velocityY;
            }
            else velocityX = velocityY = 0;
            lastMoveTime = now;
        }

        // the finger left while moving fast: the button stays down and Tick moves the mouse on
        private bool StartCoasting(Pixel p)
        {
            bool recent = (DateTime.UtcNow - lastMoveTime).TotalSeconds < 0.08;   // a finger that stopped before leaving does not throw
            if (!recent || Math.Sqrt(velocityX * velocityX + velocityY * velocityY) < CoastStart) return false;
            coasting = true;
            coastMode = touchMode;
            coastX = p.X;
            coastY = p.Y;
            coastTime = DateTime.UtcNow;
            touchMode = TouchMode.None;
            return true;
        }

        /// <summary>True while the view goes on after a swipe.</summary>
        public bool IsCoasting { get { return coasting; } }

        /// <summary>Moves a view that goes on after a swipe; call it often (on the control's timer).</summary>
        public void Tick()
        {
            if (!coasting) return;
            DateTime now = DateTime.UtcNow;
            double dt = Math.Min(0.1, (now - coastTime).TotalSeconds);
            coastTime = now;
            float decay = (float)Math.Pow(0.5, dt / CoastHalfLife);
            velocityX *= decay;
            velocityY *= decay;
            coastX += (float)(velocityX * dt);
            coastY += (float)(velocityY * dt);
            SendTouch(new UA.MouseMove(new Pixel(coastX, coastY)));
            if (Math.Sqrt(velocityX * velocityX + velocityY * velocityY) < CoastStop) StopCoasting();
        }

        private void StopCoasting()
        {
            if (!coasting) return;
            coasting = false;
            var at = new Pixel(coastX, coastY);
            if (coastMode == TouchMode.Rotate) SendTouch(new UA.RightMouseUp(at));
            else SendTouch(new UA.MiddleMouseUp(at));
            velocityX = velocityY = 0;
        }

        public bool CheckLongPress()
        {
            if (touchMode != TouchMode.Pending || touches.Count != 1) return false;
            if ((DateTime.UtcNow - touchStartTime).TotalSeconds < LongPress) return false;
            touchMode = TouchMode.Done;
            SendTouch(new UA.MouseMove(touchStart));
            SendTouch(new UA.RightMouseDown(touchStart));
            SendTouch(new UA.RightMouseUp(touchStart));
            return true;
        }

        /// <summary>True while a finger is on the figure.</summary>
        public bool IsActive { get { return touches.Count > 0; } }

        /// <summary>
        /// True when the finger is on something that takes clicks and drags itself: a player's control bar or menu,
        /// a button. A hidden player bar under the finger is only revealed by a tap (<paramref name="reveal"/>).
        /// </summary>
        private bool OnControl(Pixel p, out bool reveal)
        {
            reveal = false;
            FigureElement element = host.Figure.ElementAt(p);
            var player = element as PlayerOverlay;
            if (player != null)
            {
                if (!player.IsBarShown && player.Player.IsPlaying)
                {
                    reveal = true;
                    return false;
                }
                PlayerElement part = player.ElementAt(new Pixel(p.X - player.LastRect.Left, p.Y - player.LastRect.Top));
                return part != PlayerElement.Scene;
            }
            return element is IInputElement;
        }

        private void TwoFingers(out Pixel a, out Pixel b)
        {
            a = b = new Pixel();
            int i = 0;
            foreach (Pixel t in touches.Values)
            {
                if (i == 0) a = t; else if (i == 1) b = t;
                i++;
            }
        }

        private static Pixel Mid(Pixel a, Pixel b) { return new Pixel((a.X + b.X) / 2, (a.Y + b.Y) / 2); }

        private static float Distance(Pixel a, Pixel b)
        {
            float dx = a.X - b.X, dy = a.Y - b.Y;
            return (float)Math.Sqrt(dx * dx + dy * dy);
        }
    }
}
