using System;
using AtlasPlot.Interactivity.Responses;
using AtlasPlot.Interactivity.UserActions;
using AtlasPlot.Interactivity;

namespace AtlasPlot.Plot3D.Animations
{
    /// <summary>
    /// Mouse and keyboard for a <see cref="PlayerOverlay"/>. Put it first in
    /// <see cref="UserInputProcessor.Responses"/>: it takes what happens on the control bar and the player
    /// keys, and lets everything else through to pan, rotate and zoom.
    /// <list type="bullet">
    /// <item>Bar: click or drag the progress bar to scrub; buttons as shown.</item>
    /// <item>Scene: a left click plays or pauses (<see cref="ClickToTogglePlay"/>); a double click returns the camera to the animation's view.</item>
    /// <item>Keys: Space or K play/pause, J/L ±10 s, Left/Right ±5 s, comma/period one frame, Home/End, 0–9 jump to 0–90%, F fullscreen, Escape leaves fullscreen.</item>
    /// </list>
    /// </summary>
    public class PlayerInputResponse : Axes3DResponse
    {
        private bool wasPlayingBeforeScrub;
        private PlayerElement pressed = PlayerElement.None;
        private Pixel sceneDown;
        private DateTime sceneDownTime, lastSceneClick = DateTime.MinValue;
        private bool sceneDownValid;
        private int pressedRow = -1;        // menu row pressed (activated on release)
        private bool menuSwallow;           // a click outside the open menu: closes it, nothing else

        /// <summary>The mouse and keyboard of <paramref name="overlay"/>, on <paramref name="axes"/>.</summary>
        public PlayerInputResponse(Axes3D axes, PlayerOverlay overlay) : base(axes)
        {
            Overlay = overlay ?? throw new ArgumentNullException(nameof(overlay));
        }

        /// <summary>The player overlay this response controls.</summary>
        public PlayerOverlay Overlay { get; }

        private AnimationPlayer Player { get { return Overlay.Player; } }

        /// <summary>A left click on the scene plays or pauses, like a video (default true).</summary>
        public bool ClickToTogglePlay { get; set; } = true;

        /// <summary>Seconds moved by J and L (default 10).</summary>
        public double LongStep { get; set; } = 10;

        /// <summary>Seconds moved by the arrow keys and the back/forward buttons (default 5).</summary>
        public double ShortStep { get; set; } = 5;

        /// <inheritdoc/>
        protected override InputResult Execute(Plot plot, IUserAction userAction, KeyboardState keys)
        {
            if (!Overlay.IsVisible) return InputResult.None;

            var move = userAction as MouseMove;
            if (move != null) return OnMove(move.Pixel);

            if (userAction is MouseLeave)
            {
                Overlay.MouseInside = false;
                bool changed = Overlay.Hover != PlayerElement.None;
                Overlay.Hover = PlayerElement.None;
                return changed ? InputResult.Redraw : InputResult.None;
            }

            var button = userAction as IMouseButtonAction;
            if (button != null && Overlay.IsMenuOpen && button.Button != MouseButton.Left && button.IsPressed
                && Overlay.ElementAt(button.Pixel) != PlayerElement.Menu)
            {
                Overlay.CloseSettings();   // any click outside closes the menu; rotate and pan still start
                return InputResult.Redraw;
            }
            if (button != null && button.Button == MouseButton.Left)
                return button.IsPressed ? OnDown(button.Pixel) : OnUp(button.Pixel);

            if (Overlay.IsMenuOpen && (userAction is MouseWheelUp || userAction is MouseWheelDown))
            {
                Pixel wp = userAction is MouseWheelUp ? ((MouseWheelUp)userAction).Pixel : ((MouseWheelDown)userAction).Pixel;
                if (Overlay.ElementAt(wp) == PlayerElement.Menu)
                {
                    Overlay.MenuScroll(userAction is MouseWheelUp ? -36 : 36);
                    return InputResult.Done;
                }
            }

            var key = userAction as KeyDown;
            if (key != null) return OnKey(key.Key);

            return InputResult.None;
        }

        private InputResult OnMove(Pixel p)
        {
            Overlay.MouseInside = true;
            bool wasShown = Overlay.IsBarShown;
            Overlay.NoteActivity();

            if (Overlay.IsScrubbing)
            {
                Overlay.HoverX = p.X;
                Player.Seek(Overlay.TimeAt(p.X));
                return InputResult.Primary;
            }
            if (pressed != PlayerElement.None || pressedRow >= 0 || menuSwallow) return InputResult.Primary;

            if (Overlay.IsMenuOpen && Overlay.ElementAt(p) == PlayerElement.Menu)
            {
                int row = Overlay.MenuRowAt(p);
                bool changedRow = row != Overlay.MenuHover;
                Overlay.MenuHover = row;
                Overlay.Hover = PlayerElement.Menu;
                return changedRow ? InputResult.Done : new InputResult { Handled = true };
            }
            if (Overlay.IsMenuOpen && Overlay.MenuHover >= 0) Overlay.MenuHover = -1;

            PlayerElement before = Overlay.Hover;
            Overlay.Hover = Overlay.ElementAt(p);
            Overlay.HoverX = p.X;
            bool onBar = Overlay.Hover != PlayerElement.Scene && Overlay.Hover != PlayerElement.None;
            bool redraw = !wasShown || before != Overlay.Hover || Overlay.Hover == PlayerElement.Progress;
            if (sceneDownValid && Distance(p, sceneDown) > 4) sceneDownValid = false;   // a drag, not a click
            if (onBar) return redraw ? InputResult.Done : new InputResult { Handled = true };
            return redraw ? InputResult.Redraw : InputResult.None;
        }

        private InputResult OnDown(Pixel p)
        {
            Overlay.NoteActivity();
            PlayerElement element = Overlay.ElementAt(p);
            if (Overlay.IsMenuOpen)
            {
                if (element == PlayerElement.Menu)
                {
                    pressedRow = Overlay.MenuRowAt(p);
                    return InputResult.Primary;
                }
                if (element != PlayerElement.Settings)
                {
                    Overlay.CloseSettings();   // a click outside closes the menu and does nothing else
                    menuSwallow = true;
                    return InputResult.Primary;
                }
            }
            if (element == PlayerElement.Scene || element == PlayerElement.None && !Overlay.IsBarShown)
            {
                sceneDown = p;
                sceneDownTime = DateTime.UtcNow;
                sceneDownValid = true;
                return InputResult.None;   // pan, rotate, selection... still get it
            }

            if (element == PlayerElement.Progress)
            {
                wasPlayingBeforeScrub = Player.IsPlaying;
                Player.Pause();
                Overlay.IsScrubbing = true;
                Overlay.HoverX = p.X;
                Player.Seek(Overlay.TimeAt(p.X));
                return InputResult.Primary;
            }

            pressed = element;
            return InputResult.Primary;   // the bar takes the click: nothing below reacts
        }

        private InputResult OnUp(Pixel p)
        {
            if (menuSwallow)
            {
                menuSwallow = false;
                return InputResult.Redraw;
            }
            if (pressedRow >= 0)
            {
                int row = pressedRow;
                pressedRow = -1;
                if (Overlay.MenuRowAt(p) == row)
                {
                    Overlay.ActivateRow(row);
                    Overlay.MenuHover = Overlay.IsMenuOpen ? Overlay.MenuRowAt(p) : -1;
                }
                return InputResult.Redraw;
            }

            if (Overlay.IsScrubbing)
            {
                Overlay.IsScrubbing = false;
                if (wasPlayingBeforeScrub) Player.Play();
                return InputResult.Redraw;
            }

            if (pressed != PlayerElement.None)
            {
                PlayerElement element = pressed;
                pressed = PlayerElement.None;
                if (Overlay.ElementAt(p) == element) Activate(element);
                return InputResult.Redraw;
            }

            if (sceneDownValid && ClickToTogglePlay && (DateTime.UtcNow - sceneDownTime).TotalSeconds < 0.4)
            {
                sceneDownValid = false;
                DateTime now = DateTime.UtcNow;
                if ((now - lastSceneClick).TotalSeconds < 0.35)
                {
                    // double click: undo the first click's toggle and go back to the animation's view
                    lastSceneClick = DateTime.MinValue;
                    Toggle();
                    Player.ResetCameraOffset();
                    return InputResult.Redraw;
                }
                lastSceneClick = now;
                Toggle();
                return InputResult.Redraw;
            }
            sceneDownValid = false;
            return InputResult.None;
        }

        private InputResult OnKey(Key key)
        {
            Overlay.NoteActivity();
            if (Overlay.IsMenuOpen)
            {
                int count = Overlay.MenuRowCount;
                switch (key.Name)
                {
                    case "Escape":
                    case "Left": Overlay.MenuBack(); break;
                    case "Up": Overlay.MenuHover = count == 0 ? -1 : (Overlay.MenuHover <= 0 ? count - 1 : Overlay.MenuHover - 1); break;
                    case "Down": Overlay.MenuHover = count == 0 ? -1 : (Overlay.MenuHover + 1) % count; break;
                    case "Return":
                    case "Enter":
                    case "Space":
                    case "Right": Overlay.ActivateRow(Overlay.MenuHover); break;
                }
                return InputResult.Done;   // the menu has the keyboard while open
            }
            switch (key.Name)
            {
                case "Space":
                case "K": Toggle(); break;
                case "J": Player.SeekRelative(-LongStep); break;
                case "L": Player.SeekRelative(LongStep); break;
                case "Left": Player.SeekRelative(-ShortStep); break;
                case "Right": Player.SeekRelative(ShortStep); break;
                case "Oemcomma": Player.StepFrame(-1); break;
                case "OemPeriod": Player.StepFrame(1); break;
                case "Home": Player.Seek(0); break;
                case "End": Player.Seek(Player.Duration); break;
                case "F": Overlay.RaiseFullscreen(); break;
                case "Escape":
                    if (!Overlay.IsFullscreen) return InputResult.None;
                    Overlay.RaiseFullscreen();
                    break;
                default:
                    if (key.Name.Length == 1 && key.Name[0] >= '0' && key.Name[0] <= '9')
                    {
                        Player.Seek(Player.Duration * (key.Name[0] - '0') / 10.0);
                        break;
                    }
                    return InputResult.None;
            }
            return InputResult.Done;   // the view-preset keys (0-3, F, Home) do not also fire
        }

        private void Activate(PlayerElement element)
        {
            switch (element)
            {
                case PlayerElement.Play: Toggle(); break;
                case PlayerElement.Back: Player.SeekRelative(-ShortStep); break;
                case PlayerElement.Forward: Player.SeekRelative(ShortStep); break;
                case PlayerElement.Loop: Player.Loop = !Player.Loop; break;
                case PlayerElement.Speed:
                {
                    double[] speeds = Overlay.Speeds;
                    if (speeds == null || speeds.Length == 0) break;
                    int i = Array.FindIndex(speeds, s => s > Player.Speed + 1e-9);
                    Player.Speed = speeds[i < 0 ? 0 : i];
                    break;
                }
                case PlayerElement.Export: Overlay.RaiseExport(); break;
                case PlayerElement.Settings:
                    if (Overlay.IsMenuOpen) Overlay.CloseSettings(); else Overlay.OpenSettings();
                    break;
                case PlayerElement.Fullscreen: Overlay.RaiseFullscreen(); break;
            }
        }

        private void Toggle()
        {
            Player.TogglePlay();
            Overlay.Flash(Player.IsPlaying);
        }

        private static float Distance(Pixel a, Pixel b)
        {
            float dx = a.X - b.X, dy = a.Y - b.Y;
            return (float)Math.Sqrt(dx * dx + dy * dy);
        }

        /// <inheritdoc/>
        protected override void Reset(Plot plot)
        {
            pressed = PlayerElement.None;
            sceneDownValid = false;
            pressedRow = -1;
            menuSwallow = false;
            if (Overlay.IsScrubbing)
            {
                Overlay.IsScrubbing = false;
                if (wasPlayingBeforeScrub) Player.Play();
            }
        }
    }
}
