using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace AtlasPlot.Plot3D.Animations
{
    /// <summary>How a keyframe track moves from one keyframe to the next.</summary>
    public enum Easing
    {
        /// <summary>Constant speed.</summary>
        Linear,

        /// <summary>Starts and ends slowly (smoothstep).</summary>
        EaseInOut,

        /// <summary>Holds the value until the next keyframe, then jumps.</summary>
        Step,
    }

    /// <summary>A named instant of an animation, shown as a mark on the player's progress bar (like a chapter).</summary>
    public sealed class AnimationMarker
    {
        /// <summary>A marker at <paramref name="time"/> seconds, named <paramref name="label"/>.</summary>
        public AnimationMarker(double time, string label)
        {
            Time = time;
            Label = label ?? string.Empty;
        }

        /// <summary>Seconds from the start.</summary>
        public double Time { get; }

        /// <summary>The name shown for the marker.</summary>
        public string Label { get; }
    }

    /// <summary>Orientation and zoom of the camera at a keyframe.</summary>
    public struct CameraPose
    {
        /// <summary>A pose: azimuth and elevation in degrees, and a zoom factor (1: the fitted view).</summary>
        public CameraPose(double azimuth, double elevation, double zoom = 1)
        {
            Azimuth = azimuth;
            Elevation = elevation;
            Zoom = zoom;
        }

        /// <summary>Degrees around Z. Not wrapped: 0 to 360 is a full turn.</summary>
        public double Azimuth { get; }

        /// <summary>Degrees above the XY plane.</summary>
        public double Elevation { get; }

        /// <summary>Magnification relative to the camera distance when the animation starts (2 is twice as close).</summary>
        public double Zoom { get; }
    }

    /// <summary>Placement of a <see cref="Transform3D"/> at a keyframe.</summary>
    public struct TransformPose
    {
        /// <summary>A pose: translation, rotation and scale (null: 1 on every axis).</summary>
        public TransformPose(Coordinates3D translation, Quaternion rotation, Vector3? scale = null)
        {
            Translation = translation;
            Rotation = rotation;
            Scale = scale ?? Vector3.One;
        }

        /// <summary>From angles in degrees (see <see cref="Transform3D.SetRotation(double, double, double)"/>).</summary>
        public static TransformPose FromEuler(Coordinates3D translation, double roll, double pitch, double yaw, Vector3? scale = null)
        {
            return new TransformPose(translation, Transform3D.FromEuler(roll, pitch, yaw), scale);
        }

        /// <summary>Translation, in data units.</summary>
        public Coordinates3D Translation { get; }
        /// <summary>Rotation.</summary>
        public Quaternion Rotation { get; }
        /// <summary>Scale on each axis.</summary>
        public Vector3 Scale { get; }
    }

    /// <summary>One value of a track at one instant.</summary>
    public struct Keyframe<T>
    {
        /// <summary>A keyframe: <paramref name="value"/> at <paramref name="time"/> seconds, reached with <paramref name="easing"/>.</summary>
        public Keyframe(double time, T value, Easing easing)
        {
            Time = time;
            Value = value;
            Easing = easing;
        }

        /// <summary>Seconds from the start.</summary>
        public double Time { get; }
        /// <summary>The value at that time.</summary>
        public T Value { get; }

        /// <summary>How the track leaves this keyframe towards the next.</summary>
        public Easing Easing { get; }
    }

    /// <summary>Something an <see cref="Animation"/> sets at every instant.</summary>
    public abstract class AnimationTrack
    {
        /// <summary>Last instant the track defines (seconds).</summary>
        public abstract double EndTime { get; }

        /// <summary>Sets the plot as it is at <paramref name="time"/>.</summary>
        public abstract void Apply(Plot plot, double time);
    }

    /// <summary>
    /// Values at keyframes, interpolated in between and applied with a setter. Before the first keyframe the first
    /// value holds; after the last, the last value holds.
    /// </summary>
    public class KeyframeTrack<T> : AnimationTrack
    {
        private readonly List<Keyframe<T>> keys = new List<Keyframe<T>>();
        private readonly Func<T, T, double, T> interpolate;
        private readonly Action<Plot, T> setter;

        /// <summary>A track that blends values with <paramref name="interpolate"/> and applies them with <paramref name="setter"/>.</summary>
        public KeyframeTrack(Func<T, T, double, T> interpolate, Action<Plot, T> setter)
        {
            this.interpolate = interpolate ?? throw new ArgumentNullException(nameof(interpolate));
            this.setter = setter;
        }

        /// <summary>The keyframes, in time order.</summary>
        public IReadOnlyList<Keyframe<T>> Keys { get { return keys; } }

        /// <summary>Adds a keyframe (keyframes may be added in any order).</summary>
        public KeyframeTrack<T> Add(double time, T value, Easing easing = Easing.EaseInOut)
        {
            if (double.IsNaN(time) || double.IsInfinity(time) || time < 0) throw new ArgumentOutOfRangeException(nameof(time));
            var key = new Keyframe<T>(time, value, easing);
            int i = keys.FindIndex(k => k.Time > time);
            if (i < 0) keys.Add(key); else keys.Insert(i, key);
            return this;
        }

        /// <inheritdoc/>
        public override double EndTime { get { return keys.Count == 0 ? 0 : keys[keys.Count - 1].Time; } }

        /// <summary>The value at <paramref name="time"/>.</summary>
        public T Evaluate(double time)
        {
            if (keys.Count == 0) throw new InvalidOperationException("The track has no keyframes.");
            if (time <= keys[0].Time) return keys[0].Value;
            for (int i = 1; i < keys.Count; i++)
            {
                if (time > keys[i].Time) continue;
                Keyframe<T> a = keys[i - 1], b = keys[i];
                double span = b.Time - a.Time;
                double f = span > 0 ? (time - a.Time) / span : 1;
                switch (a.Easing)
                {
                    case Easing.Step: f = f < 1 ? 0 : 1; break;
                    case Easing.EaseInOut: f = f * f * (3 - 2 * f); break;
                }
                return interpolate(a.Value, b.Value, f);
            }
            return keys[keys.Count - 1].Value;
        }

        /// <inheritdoc/>
        public override void Apply(Plot plot, double time)
        {
            if (keys.Count > 0 && setter != null) setter(plot, Evaluate(time));
        }
    }

    /// <summary>
    /// A timeline that sets the plot at any instant: camera, transforms of bodies, any value through a setter, and
    /// free code per frame. Everything is a function of time, so a player can jump anywhere (seek, loop, scrub) and an
    /// exporter can render exact frames at a fixed rate. Play it with <see cref="AnimationPlayer"/>.
    /// </summary>
    /// <example>
    /// <code>
    /// var animation = new Animation();
    /// animation.Camera.Add(0, new CameraPose(-60, 30)).Add(10, new CameraPose(300, 20, 1.5));
    /// animation.Transform(aircraft.Transform)
    ///     .Add(0, TransformPose.FromEuler(new Coordinates3D(0, 0, 0), 0, 0, 0))
    ///     .Add(10, TransformPose.FromEuler(new Coordinates3D(5, 5, 2), -30, -10, 90));
    /// animation.Marker(4, "Turn");
    /// </code>
    /// </example>
    public class Animation
    {
        private KeyframeTrack<CameraPose> camera;
        private readonly List<Action<Plot, double>> frameActions = new List<Action<Plot, double>>();

        /// <summary>Length in seconds. Zero (the default) uses the last keyframe or marker.</summary>
        public double Duration { get; set; }

        /// <summary>Length actually used: <see cref="Duration"/>, or the last keyframe or marker.</summary>
        public double EffectiveDuration
        {
            get
            {
                if (Duration > 0) return Duration;
                double end = 0;
                foreach (var t in Tracks) end = Math.Max(end, t.EndTime);
                if (camera != null) end = Math.Max(end, camera.EndTime);
                foreach (var m in Markers) end = Math.Max(end, m.Time);
                return end;
            }
        }

        /// <summary>Tracks applied in order at every frame (transforms, values).</summary>
        public List<AnimationTrack> Tracks { get; } = new List<AnimationTrack>();

        /// <summary>Named instants, shown on the progress bar.</summary>
        public List<AnimationMarker> Markers { get; } = new List<AnimationMarker>();

        /// <summary>
        /// Camera keyframes. The player adds the user's own rotation and zoom on top, so the scene can be turned while
        /// it plays. Created on first use; an animation without camera keyframes leaves the camera to the user.
        /// </summary>
        public KeyframeTrack<CameraPose> Camera
        {
            get
            {
                if (camera == null)
                    camera = new KeyframeTrack<CameraPose>((a, b, f) => new CameraPose(
                        Lerp(a.Azimuth, b.Azimuth, f), Lerp(a.Elevation, b.Elevation, f),
                        Math.Exp(Lerp(Math.Log(a.Zoom), Math.Log(b.Zoom), f))), null);
                return camera;
            }
        }

        /// <summary>True when <see cref="Camera"/> has keyframes.</summary>
        public bool HasCamera { get { return camera != null && camera.Keys.Count > 0; } }

        /// <summary>Keyframes for a transform (translation and scale interpolated, rotation by slerp).</summary>
        public KeyframeTrack<TransformPose> Transform(Transform3D transform)
        {
            if (transform == null) throw new ArgumentNullException(nameof(transform));
            var track = new KeyframeTrack<TransformPose>(
                (a, b, f) => new TransformPose(
                    new Coordinates3D(Lerp(a.Translation.X, b.Translation.X, f), Lerp(a.Translation.Y, b.Translation.Y, f), Lerp(a.Translation.Z, b.Translation.Z, f)),
                    Transform3D.Interpolate(a.Rotation, b.Rotation, f),
                    Vector3.Lerp(a.Scale, b.Scale, (float)f)),
                (plot, pose) =>
                {
                    transform.Translation = pose.Translation;
                    transform.Rotation = pose.Rotation;
                    transform.Scale = pose.Scale;
                });
            Tracks.Add(track);
            return track;
        }

        /// <summary>Keyframes for any number (an opacity, a time step of your data...), applied with <paramref name="setter"/>.</summary>
        public KeyframeTrack<double> Value(Action<Plot, double> setter)
        {
            if (setter == null) throw new ArgumentNullException(nameof(setter));
            var track = new KeyframeTrack<double>(Lerp, setter);
            Tracks.Add(track);
            return track;
        }

        /// <summary>Code run at every frame with the time in seconds, after the tracks (to change data, for example).</summary>
        public Animation OnFrame(Action<Plot, double> action)
        {
            if (action == null) throw new ArgumentNullException(nameof(action));
            frameActions.Add(action);
            return this;
        }

        /// <summary>Adds a named instant.</summary>
        public Animation Marker(double time, string label)
        {
            Markers.Add(new AnimationMarker(time, label));
            Markers.Sort((a, b) => a.Time.CompareTo(b.Time));
            return this;
        }

        /// <summary>
        /// Sets tracks and frame code for <paramref name="time"/>. The camera is not set here: the player and the
        /// exporter combine it with the user's offset (see <see cref="AnimationPlayer"/>).
        /// </summary>
        public void ApplyContent(Plot plot, double time)
        {
            foreach (var track in Tracks) track.Apply(plot, time);
            foreach (var action in frameActions) action(plot, time);
        }

        private static double Lerp(double a, double b, double f) { return a + (b - a) * f; }

        /// <summary>The marker at or before <paramref name="time"/>, or null.</summary>
        public AnimationMarker MarkerAt(double time)
        {
            return Markers.LastOrDefault(m => m.Time <= time + 1e-9);
        }
    }
}
