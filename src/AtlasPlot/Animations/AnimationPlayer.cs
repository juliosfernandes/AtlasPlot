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
            public double Azimuth, Elevation, Distance, ReferenceDistance;
            public System.Numerics.Vector3 Target, ReferenceTarget;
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

        // while a video is exported with its player bars, the bars show the frame being written, playing
        internal double? ExportFrameTime { get; private set; }
        internal double ShownTime { get { return ExportFrameTime ?? time; } }
        internal bool ShownPlaying { get { return ExportFrameTime.HasValue || IsPlaying; } }

        /// <summary>Starts again from the beginning at the end (default false: stops at the end).</summary>
        public bool Loop { get; set; }

        /// <summary>
        /// How many times larger each frame of a video export is drawn before it is scaled down (default 1). 2 smooths
        /// thin lines and small text a little more, at four times the drawing time.
        /// </summary>
        public int ExportSupersampling { get; set; } = 1;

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
        internal bool Update()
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

        /// <summary>
        /// Sets the figure again as it is at the current <see cref="Time"/> (after changing the animation, say). To go
        /// to another time, use <see cref="Seek"/>.
        /// </summary>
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
        internal void ApplyAt(double seconds)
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
                camera.Target = entry.Value.Target;
            }
        }

        /// <summary>
        /// Writes the whole figure as a video of <paramref name="width"/> × <paramref name="height"/> pixels at
        /// <see cref="FrameRate"/> (a GIF at 25 frames a second at most): MP4 (H.264, with Media Foundation on Windows, else
        /// ffmpeg) or GIF, by the file extension. The video plays at <see cref="Speed"/>: at 2 it lasts half the
        /// animation and has half the frames.
        /// Elements that are not exported (<see cref="FigureElement.IsExported"/>) are left out of the frames, as the
        /// player bars are by default; with <paramref name="includePlayerBar"/> true the bars are drawn in every frame,
        /// playing, at the frame's time (a video that shows the player, for documentation). <paramref name="progress"/> gets the fraction done (0 to 1). The player's time is left as it was.
        /// The frames are drawn on a background thread: leave the figure alone until the task completes. In a control,
        /// use its ExportAnimationAsync, which keeps the control from drawing meanwhile.
        /// </summary>
        public System.Threading.Tasks.Task ExportAsync(string path, int width, int height, Action<double> progress = null, bool includePlayerBar = false)
        {
            return System.Threading.Tasks.Task.Run(() => Export(path, width, height, progress, includePlayerBar));
        }

        // the export itself, on the caller's thread (FigureHost runs it on its own background task)
        internal void Export(string path, int width, int height, Action<double> progress = null, bool includePlayerBar = false, ExportStats stats = null,
            Func<Figure, int, int, IExportFrameRenderer> rendererFactory = null, bool concurrent = true)
        {
            if (!concurrent)
            {
                foreach (double done in ExportSteps(path, width, height, includePlayerBar, stats, rendererFactory))
                    if (progress != null) progress(done);
                return;
            }
            VideoWriter.FrameSize(path, ref width, ref height);
            // the bars are not exported (IsExported), unless asked for
            List<PlayerOverlay> bars = includePlayerBar
                ? Figure.Elements.OfType<PlayerOverlay>().Where(o => !o.IsExported).ToList() : new List<PlayerOverlay>();
            foreach (PlayerOverlay bar in bars) bar.IsExported = true;
            try
            {
                double fps = Math.Max(1, FrameRate);
                // a GIF cannot show more than 50 frames a second (2 hundredths each) and gets large fast: 25 at most
                if (string.Equals(System.IO.Path.GetExtension(path), ".gif", StringComparison.OrdinalIgnoreCase)) fps = Math.Min(fps, 25);
                // the video plays at the player's speed: twice as fast is half as long, with half the frames to draw
                double speed = Speed > 0 ? Speed : 1;
                int frames = Math.Max(1, (int)Math.Ceiling(Duration / speed * fps) + 1);
                // the 3D views take their export size (the axes' rectangles, then a first frame) before the cameras are fitted
                Figure.Layout(width, height);
                ApplyAt(0);
                using (Figure.GetImage(width, height, 1)) { }
                RefitCameras();
                var clock = System.Diagnostics.Stopwatch.StartNew();
                using (VideoWriter writer = VideoWriter.Create(path, width, height, fps))
                using (IExportFrameRenderer renderer = CreateRenderer(rendererFactory, width, height))
                {
                    if (stats != null) { stats.Encoder = writer.GetType().Name + ", " + renderer.Name; stats.Width = width; stats.Height = height; stats.FrameRate = fps; }
                    SKColorType format = writer.PixelFormat;
                    // the frames are drawn here and encoded on another thread meanwhile, through a few buffers
                    var free = new System.Collections.Concurrent.BlockingCollection<byte[]>();
                    var drawn = new System.Collections.Concurrent.BlockingCollection<byte[]>();
                    for (int b = 0; b < 3; b++) free.Add(new byte[width * height * 4]);
                    Exception encodeError = null;
                    var encoder = System.Threading.Tasks.Task.Factory.StartNew(() =>
                    {
                        try
                        {
                            foreach (byte[] frame in drawn.GetConsumingEnumerable())
                            {
                                long e0 = clock.ElapsedTicks;
                                writer.AddFrame(frame);
                                if (stats != null) System.Threading.Interlocked.Add(ref stats.Encode, clock.ElapsedTicks - e0);
                                free.Add(frame);
                            }
                        }
                        catch (Exception ex)
                        {
                            encodeError = ex;
                            free.CompleteAdding();   // the drawing loop stops waiting for buffers
                        }
                    }, System.Threading.Tasks.TaskCreationOptions.LongRunning);
                    try
                    {
                        for (int i = 0; i < frames && encodeError == null; i++)
                        {
                            long t0 = clock.ElapsedTicks;
                            byte[] buffer;
                            if (!free.TryTake(out buffer, System.Threading.Timeout.Infinite)) break;
                            long t1 = clock.ElapsedTicks;
                            double t = Math.Min(Duration, i * speed / fps);
                            ApplyAt(t);
                            if (includePlayerBar) ExportFrameTime = t;
                            long t2 = clock.ElapsedTicks;
                            renderer.Render(buffer, format);
                            if (stats != null) { stats.Wait += t1 - t0; stats.Prepare += t2 - t1; stats.Render += clock.ElapsedTicks - t2; stats.Frames++; }
                            drawn.Add(buffer);
                            if (progress != null) progress((i + 1.0) / frames);
                        }
                    }
                    finally
                    {
                        drawn.CompleteAdding();
                        encoder.Wait();
                    }
                    if (encodeError != null) throw new InvalidOperationException("The video could not be encoded: " + encodeError.Message, encodeError);
                    if (stats != null) stats.Wall = clock.ElapsedTicks;
                }
            }
            finally
            {
                if (stats != null && System.IO.File.Exists(path)) stats.Bytes = new System.IO.FileInfo(path).Length;
                foreach (PlayerOverlay bar in bars) bar.IsExported = false;
                ExportFrameTime = null;
                ApplyAt(time);
            }
        }

        /// <summary>
        /// The export one frame at a time, on one thread (a browser): each step draws and encodes a frame and gives the
        /// part done (0 to 1), so the caller can let the page breathe between frames. <paramref name="maxFrameRate"/>
        /// caps the frame rate (0: <see cref="FrameRate"/>). <paramref name="writerFactory"/> makes the encoder from
        /// the size and frame rate (by default the one of <paramref name="path"/>'s extension). Run it to the end, or
        /// dispose it to stop.
        /// </summary>
        internal IEnumerable<double> ExportSteps(string path, int width, int height, bool includePlayerBar = false, ExportStats stats = null,
            Func<Figure, int, int, IExportFrameRenderer> rendererFactory = null, double maxFrameRate = 0,
            Func<int, int, double, VideoWriter> writerFactory = null)
        {
            VideoWriter.FrameSize(path, ref width, ref height);
            List<PlayerOverlay> bars = includePlayerBar
                ? Figure.Elements.OfType<PlayerOverlay>().Where(o => !o.IsExported).ToList() : new List<PlayerOverlay>();
            foreach (PlayerOverlay bar in bars) bar.IsExported = true;
            double time = Time;
            try
            {
                double fps = Math.Max(1, FrameRate);
                if (string.Equals(System.IO.Path.GetExtension(path), ".gif", StringComparison.OrdinalIgnoreCase)) fps = Math.Min(fps, 25);
                if (maxFrameRate > 0) fps = Math.Min(fps, maxFrameRate);
                double speed = Speed > 0 ? Speed : 1;
                int frames = Math.Max(1, (int)Math.Ceiling(Duration / speed * fps) + 1);
                Figure.Layout(width, height);
                ApplyAt(0);
                using (Figure.GetImage(width, height, 1)) { }
                RefitCameras();
                var clock = System.Diagnostics.Stopwatch.StartNew();
                using (VideoWriter writer = writerFactory != null ? writerFactory(width, height, fps) : VideoWriter.Create(path, width, height, fps))
                using (IExportFrameRenderer renderer = CreateRenderer(rendererFactory, width, height))
                {
                    if (stats != null) { stats.Encoder = writer.GetType().Name + ", " + renderer.Name; stats.Width = width; stats.Height = height; stats.FrameRate = fps; }
                    SKColorType format = writer.PixelFormat;
                    var pixels = new byte[width * height * 4];
                    for (int i = 0; i < frames; i++)
                    {
                        long s0 = clock.ElapsedTicks;
                        double t = Math.Min(Duration, i * speed / fps);
                        ApplyAt(t);
                        if (includePlayerBar) ExportFrameTime = t;
                        long s1 = clock.ElapsedTicks;
                        renderer.Render(pixels, format);
                        long s2 = clock.ElapsedTicks;
                        writer.AddFrame(pixels);
                        if (stats != null) { stats.Prepare += s1 - s0; stats.Render += s2 - s1; stats.Encode += clock.ElapsedTicks - s2; stats.Frames++; }
                        yield return (i + 1.0) / frames;
                    }
                    if (stats != null) stats.Wall = clock.ElapsedTicks;
                }
            }
            finally
            {
                if (stats != null && System.IO.File.Exists(path)) stats.Bytes = new System.IO.FileInfo(path).Length;
                foreach (PlayerOverlay bar in bars) bar.IsExported = false;
                ExportFrameTime = null;
                ApplyAt(time);
            }
        }

        // the control's renderer (a GPU) when it gives one and it starts; otherwise Skia
        private IExportFrameRenderer CreateRenderer(Func<Figure, int, int, IExportFrameRenderer> factory, int width, int height)
        {
            if (factory != null)
            {
                try
                {
                    IExportFrameRenderer renderer = factory(Figure, width, height);
                    if (renderer != null) return renderer;
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Trace.WriteLine("AtlasPlot: the export draws with Skia, its renderer did not start: " + ex.Message);
                }
            }
            return new FigureExport.FrameRenderer(Figure, width, height, ExportSupersampling);
        }

        private void ApplyCamera(Axes3D axes, KeyframeTrack<CameraPose> track, double seconds)
        {
            if (track.Keys.Count == 0) return;
            CameraBase b;
            if (!bases.TryGetValue(axes, out b)) bases[axes] = b = new CameraBase();
            Camera camera = axes.Plot.Camera;
            CameraPose pose = track.Evaluate(seconds);
            if (axes.Plot.LastRender == null) PrepareScene(axes);
            if (b.ReferenceDistance <= 0)
            {
                if (axes.AutoZoomOnRender)
                {
                    // zoom 1 is the fitted view, for the orientation the animation starts with
                    CameraPose start = track.Evaluate(track.Keys[0].Time);
                    camera.Azimuth = start.Azimuth;
                    camera.Elevation = start.Elevation;
                    axes.Plot.AutoZoom(ViewAspect(axes));
                    axes.AutoZoomOnRender = false;
                }
                b.ReferenceDistance = camera.Distance;
                b.ReferenceTarget = camera.Target;
            }

            // what the user changed since the last frame we set
            double offAzimuth = 0, offElevation = 0, zoomRatio = 1;
            System.Numerics.Vector3 offTarget = System.Numerics.Vector3.Zero;
            if (b.HasBase)
            {
                offAzimuth = camera.Azimuth - b.Azimuth;
                offElevation = camera.Elevation - b.Elevation;
                zoomRatio = b.Distance > 0 ? camera.Distance / b.Distance : 1;
                offTarget = camera.Target - b.Target;
            }

            b.Azimuth = (float)pose.Azimuth;
            b.Elevation = (float)pose.Elevation;
            b.Distance = b.ReferenceDistance / Math.Max(1e-3, pose.Zoom);
            b.Target = pose.Target.HasValue ? TargetToWorld(axes, pose.Target.Value) : b.ReferenceTarget;
            b.HasBase = true;

            lock (axes.Plot.Sync)
            {
                camera.Azimuth = b.Azimuth + offAzimuth;
                camera.Elevation = b.Elevation + offElevation;
                camera.Distance = b.Distance * zoomRatio;
                camera.Target = b.Target + offTarget;
            }
        }

        private static System.Numerics.Vector3 TargetToWorld(Axes3D axes, Coordinates3D target)
        {
            if (axes.Plot.Axes.HasUnsetAxes) axes.Plot.Axes.AutoScaleUnset();
            return axes.Plot.Axes.Primary.GetWorldPosition(target);
        }

        // the fit and the targets need the scene of a frame (the axis box and its scale): before the first frame, draw
        // one, at the axes' size in the last layout, else in a 640 × 480 figure
        private void PrepareScene(Axes3D axes)
        {
            if (axes.LastRect.Width < 1 || axes.LastRect.Height < 1) Figure.Layout(640, 480);
            int w = Math.Max(1, (int)Math.Round(axes.LastRect.Width)), h = Math.Max(1, (int)Math.Round(axes.LastRect.Height));
            axes.Plot.RenderScreen(new Skia.Plot3D.SkiaBackend3D(), w, h);
        }

        // width / height of the axes' 3D view: the last frame, else the axes' place in the last layout, else 4:3
        private static float ViewAspect(Axes3D axes)
        {
            if (axes.Plot.LastRender != null) return axes.Plot.LastRender.Size.AspectRatio();
            if (axes.LastRect.Width >= 1 && axes.LastRect.Height >= 1) return axes.LastRect.Width / axes.LastRect.Height;
            return 4f / 3f;
        }

        // the export has its own size: fit the animated cameras to it again, keeping the user's offsets
        private void RefitCameras()
        {
            foreach (KeyValuePair<Axes3D, CameraBase> entry in bases)
            {
                Axes3D axes = entry.Key;
                CameraBase b = entry.Value;
                KeyframeTrack<CameraPose> track;
                if (!b.HasBase || !Animation.Cameras.TryGetValue(axes, out track) || track.Keys.Count == 0) continue;
                Camera camera = axes.Plot.Camera;
                double az = camera.Azimuth, el = camera.Elevation, distance = camera.Distance;
                System.Numerics.Vector3 target = camera.Target;
                CameraPose start = track.Evaluate(track.Keys[0].Time);
                camera.Azimuth = start.Azimuth;
                camera.Elevation = start.Elevation;
                axes.Plot.AutoZoom(ViewAspect(axes));
                double k = b.ReferenceDistance > 0 ? camera.Distance / b.ReferenceDistance : 1;
                b.ReferenceDistance = camera.Distance;
                b.Distance *= k;
                camera.Azimuth = az;
                camera.Elevation = el;
                camera.Distance = distance * k;
                camera.Target = target;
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
