using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using AtlasPlot.Plot3D;
using SkiaSharp;

namespace AtlasPlot.Animations
{
    /// <summary>
    /// Plays an <see cref="Animation"/> on a figure: a clock (real time × <see cref="Speed"/>), play, pause, seek,
    /// loop and frame steps. The host calls <see cref="Update"/> regularly (a ~16 ms timer) and redraws the figure
    /// when it returns true. Each animated 3D camera is the animation's camera plus the user's own rotation and zoom,
    /// so the scene can be turned while it plays; <see cref="ResetCameraOffset"/> returns to the animation's views.
    /// <see cref="Export"/> writes the whole figure as a video.
    /// </summary>
    public class AnimationPlayer
    {
        private readonly Stopwatch clock = new Stopwatch();
        private double anchor;        // animation time when the clock was (re)started
        private double time;
        private double speed = 1;
        private readonly Dictionary<Axes3D, CameraBase> bases = new Dictionary<Axes3D, CameraBase>();
        private bool applied;

        // the camera an animation set last, to find what the user changed since
        private sealed class CameraBase
        {
            public bool HasBase;
            public float Azimuth, Elevation, Distance, ReferenceDistance;
        }

        /// <summary>A player of <paramref name="animation"/> on <paramref name="figure"/>, paused at the start.</summary>
        public AnimationPlayer(Figure figure, Animation animation)
        {
            Figure = figure ?? throw new ArgumentNullException(nameof(figure));
            Animation = animation ?? throw new ArgumentNullException(nameof(animation));
        }

        /// <summary>The figure the animation changes.</summary>
        public Figure Figure { get; }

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
            bases.Clear();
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
        /// the figure changed and must be redrawn.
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

        /// <summary>Sets the figure as it is at the current time.</summary>
        public void Apply()
        {
            ApplyAt(time);
            applied = true;
            TimeChanged?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>
        /// Sets the figure as it is at <paramref name="seconds"/> without moving the player (exports use it): tracks
        /// and frame code, and each animated camera plus the user's offset.
        /// </summary>
        public void ApplyAt(double seconds)
        {
            foreach (KeyValuePair<Axes3D, KeyframeTrack<CameraPose>> camera in Animation.Cameras)
                ApplyCamera(camera.Key, camera.Value, seconds);
            Animation.ApplyContent(seconds);
        }

        /// <summary>Drops the user's rotation and zoom: every animated camera goes back to the animation's view.</summary>
        public void ResetCameraOffset()
        {
            foreach (KeyValuePair<Axes3D, CameraBase> entry in bases)
            {
                if (!entry.Value.HasBase) continue;
                Camera camera = entry.Key.Plot.Camera;
                camera.Azimuth = entry.Value.Azimuth;
                camera.Elevation = entry.Value.Elevation;
                camera.Distance = entry.Value.Distance;
            }
        }

        /// <summary>
        /// Writes the whole figure as a video of <paramref name="width"/> × <paramref name="height"/> pixels at
        /// <see cref="FrameRate"/>: MP4 (H.264) or GIF, by the file extension (see <see cref="VideoWriter.Create"/>).
        /// Player bars in the figure are hidden while the frames are drawn. <paramref name="progress"/> gets the
        /// fraction done (0 to 1). The player's time is left as it was.
        /// </summary>
        public void Export(string path, int width, int height, Action<double> progress = null)
        {
            VideoWriter.FrameSize(path, ref width, ref height);
            List<PlayerOverlay> bars = Figure.Elements.OfType<PlayerOverlay>().Where(o => o.IsVisible).ToList();
            foreach (PlayerOverlay bar in bars) bar.IsVisible = false;
            try
            {
                double fps = Math.Max(1, FrameRate);
                int frames = Math.Max(1, (int)Math.Ceiling(Duration * fps) + 1);
                var info = new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Unpremul);
                var rgba = new byte[width * height * 4];
                using (VideoWriter writer = VideoWriter.Create(path, width, height, fps))
                {
                    for (int i = 0; i < frames; i++)
                    {
                        ApplyAt(Math.Min(Duration, i / fps));
                        using (SKImage image = Figure.GetImage(width, height))
                        {
                            var handle = System.Runtime.InteropServices.GCHandle.Alloc(rgba, System.Runtime.InteropServices.GCHandleType.Pinned);
                            try { image.ReadPixels(info, handle.AddrOfPinnedObject(), width * 4, 0, 0); }
                            finally { handle.Free(); }
                        }
                        writer.AddFrame(rgba);
                        if (progress != null) progress((i + 1.0) / frames);
                    }
                }
            }
            finally
            {
                foreach (PlayerOverlay bar in bars) bar.IsVisible = true;
                ApplyAt(time);
            }
        }

        private void ApplyCamera(Axes3D axes, KeyframeTrack<CameraPose> track, double seconds)
        {
            if (track.Keys.Count == 0) return;
            CameraBase b;
            if (!bases.TryGetValue(axes, out b)) bases[axes] = b = new CameraBase();
            Camera camera = axes.Plot.Camera;
            if (b.ReferenceDistance <= 0) b.ReferenceDistance = camera.Distance;

            // what the user changed since the last frame we set
            float offAzimuth = 0, offElevation = 0, zoomRatio = 1;
            if (b.HasBase)
            {
                offAzimuth = camera.Azimuth - b.Azimuth;
                offElevation = camera.Elevation - b.Elevation;
                zoomRatio = b.Distance > 0 ? camera.Distance / b.Distance : 1;
            }

            CameraPose pose = track.Evaluate(seconds);
            b.Azimuth = (float)pose.Azimuth;
            b.Elevation = (float)pose.Elevation;
            b.Distance = b.ReferenceDistance / (float)Math.Max(1e-3, pose.Zoom);
            b.HasBase = true;

            lock (axes.Plot.Sync)
            {
                camera.Azimuth = b.Azimuth + offAzimuth;
                camera.Elevation = b.Elevation + offElevation;
                camera.Distance = b.Distance * zoomRatio;
            }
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
