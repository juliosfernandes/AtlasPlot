using System;
using System.Diagnostics;

namespace AtlasPlot.Plot3D.Animations
{
    /// <summary>
    /// Plays an <see cref="Animation"/> on a plot: a clock (real time × <see cref="Speed"/>), play, pause, seek,
    /// loop and frame steps. The host calls <see cref="Update"/> regularly (a ~16 ms timer) and redraws when it
    /// returns true. The camera is the animation's camera plus the user's own rotation and zoom, so the scene can be
    /// turned while it plays; <see cref="ResetCameraOffset"/> returns to the animation's view.
    /// </summary>
    public class AnimationPlayer
    {
        private readonly Stopwatch clock = new Stopwatch();
        private double anchor;        // animation time when the clock was (re)started
        private double time;
        private double speed = 1;
        private bool hasBase;
        private float baseAzimuth, baseElevation, baseDistance;
        private float referenceDistance;
        private bool applied;

        /// <summary>A player of <paramref name="animation"/> on <paramref name="plot"/>, paused at the start.</summary>
        public AnimationPlayer(Plot plot, Animation animation)
        {
            Plot = plot ?? throw new ArgumentNullException(nameof(plot));
            Animation = animation ?? throw new ArgumentNullException(nameof(animation));
        }

        /// <summary>The plot the animation changes.</summary>
        public Plot Plot { get; }

        /// <summary>The animation played.</summary>
        public Animation Animation { get; private set; }

        /// <summary>Current time in seconds.</summary>
        public double Time { get { return time; } }

        /// <summary>Length of the animation in seconds.</summary>
        public double Duration { get { return Animation.EffectiveDuration; } }

        /// <summary>True while playing.</summary>
        public bool IsPlaying { get; private set; }

        /// <summary>Starts again from the beginning at the end (default false: stops at the end).</summary>
        public bool Loop { get; set; }

        /// <summary>Playback rate: 1 is real time, 0.5 half speed, 2 double.</summary>
        public double Speed
        {
            get { return speed; }
            set
            {
                if (!(value > 0) || double.IsInfinity(value)) throw new ArgumentOutOfRangeException(nameof(value));
                time = ClockTime();
                speed = value;
                Restart();
            }
        }

        /// <summary>Frames per second used by <see cref="StepFrame"/> and by exports (default 30).</summary>
        public double FrameRate { get; set; } = 30;

        /// <summary>Raised when the time changes (playing, seeking).</summary>
        public event EventHandler TimeChanged;

        /// <summary>Raised on play and pause.</summary>
        public event EventHandler PlayStateChanged;

        /// <summary>Replaces the animation and goes back to the start.</summary>
        public void Load(Animation animation)
        {
            Animation = animation ?? throw new ArgumentNullException(nameof(animation));
            hasBase = false;
            applied = false;
            Pause();
            Seek(0);
        }

        /// <summary>Plays from the current time.</summary>
        public void Play()
        {
            if (IsPlaying) return;
            if (time >= Duration - 1e-9) time = 0;   // replay from the start, like a video at its end
            IsPlaying = true;
            Restart();
            PlayStateChanged?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>Pauses at the current time.</summary>
        public void Pause()
        {
            if (!IsPlaying) return;
            time = ClockTime();
            IsPlaying = false;
            clock.Stop();
            PlayStateChanged?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>Plays if paused, pauses if playing.</summary>
        public void TogglePlay()
        {
            if (IsPlaying) Pause(); else Play();
        }

        /// <summary>Jumps to <paramref name="seconds"/> (clamped to the animation) and applies it.</summary>
        public void Seek(double seconds)
        {
            time = Math.Max(0, Math.Min(Duration, seconds));
            Restart();
            Apply();
        }

        /// <summary>Moves by <paramref name="seconds"/> (negative goes back).</summary>
        public void SeekRelative(double seconds)
        {
            Seek(ClockTime() + seconds);
        }

        /// <summary>Pauses and moves by whole frames of <see cref="FrameRate"/>.</summary>
        public void StepFrame(int frames)
        {
            Pause();
            double frame = 1.0 / Math.Max(1, FrameRate);
            Seek(Math.Round(time / frame + frames) * frame);
        }

        /// <summary>
        /// Advances the clock and applies the animation if playing (or if nothing was applied yet). Returns true when
        /// the plot changed and must be redrawn.
        /// </summary>
        public bool Update()
        {
            if (!IsPlaying)
            {
                if (applied) return false;
                Apply();
                return true;
            }

            double t = ClockTime();
            double duration = Duration;
            if (t >= duration)
            {
                if (Loop && duration > 0)
                {
                    t %= duration;
                    time = t;
                    Restart();
                }
                else
                {
                    time = duration;
                    IsPlaying = false;
                    clock.Stop();
                    Apply();
                    PlayStateChanged?.Invoke(this, EventArgs.Empty);
                    return true;
                }
            }
            time = t;
            Apply();
            return true;
        }

        /// <summary>Sets the plot as it is at the current time.</summary>
        public void Apply()
        {
            ApplyAt(time);
            applied = true;
            TimeChanged?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>
        /// Sets the plot as it is at <paramref name="seconds"/> without moving the player (exports use it): tracks and
        /// frame code, and the animation's camera plus the user's offset.
        /// </summary>
        public void ApplyAt(double seconds)
        {
            lock (Plot.Sync)
            {
                ApplyCamera(seconds);
                Animation.ApplyContent(Plot, seconds);
            }
        }

        /// <summary>Drops the user's rotation and zoom: the camera goes back to the animation's view.</summary>
        public void ResetCameraOffset()
        {
            if (!hasBase) return;
            Camera camera = Plot.Camera;
            camera.Azimuth = baseAzimuth;
            camera.Elevation = baseElevation;
            camera.Distance = baseDistance;
        }

        private void ApplyCamera(double seconds)
        {
            if (!Animation.HasCamera) return;
            Camera camera = Plot.Camera;
            if (referenceDistance <= 0) referenceDistance = camera.Distance;

            // what the user changed since the last frame we set
            float offAzimuth = 0, offElevation = 0, zoomRatio = 1;
            if (hasBase)
            {
                offAzimuth = camera.Azimuth - baseAzimuth;
                offElevation = camera.Elevation - baseElevation;
                zoomRatio = baseDistance > 0 ? camera.Distance / baseDistance : 1;
            }

            CameraPose pose = Animation.Camera.Evaluate(seconds);
            baseAzimuth = (float)pose.Azimuth;
            baseElevation = (float)pose.Elevation;
            baseDistance = referenceDistance / (float)Math.Max(1e-3, pose.Zoom);
            hasBase = true;

            camera.Azimuth = baseAzimuth + offAzimuth;
            camera.Elevation = baseElevation + offElevation;
            camera.Distance = baseDistance * zoomRatio;
        }

        private double ClockTime()
        {
            return IsPlaying ? anchor + clock.Elapsed.TotalSeconds * speed : time;
        }

        /// <summary>Restarts the clock from <see cref="time"/>.</summary>
        private void Restart()
        {
            anchor = time;
            clock.Reset();
            if (IsPlaying) clock.Start();
        }
    }
}
