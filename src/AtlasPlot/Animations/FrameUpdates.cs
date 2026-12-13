using System;

namespace AtlasPlot.Animations
{
    /// <summary>
    /// Code that the controls run right before each frame they draw (<see cref="Figure.FrameUpdates"/>): a simulation,
    /// a game, anything that moves with time without an <see cref="AnimationPlayer"/>. While one returns true the
    /// controls keep drawing frames; when all return false they draw only when something asks (input, a player).
    /// Image files and videos are drawn without calling it.
    /// </summary>
    public interface IFrameUpdate
    {
        /// <summary>
        /// Moves things to <paramref name="time"/> (seconds of a steady clock: take differences, not the value).
        /// Returns true while more frames are needed.
        /// </summary>
        bool Update(double time);
    }

    /// <summary>An <see cref="IFrameUpdate"/> made of a function (see <see cref="FrameUpdateExtensions.OnEachFrame"/>).</summary>
    public sealed class FrameUpdate : IFrameUpdate
    {
        private readonly Func<double, bool> step;

        /// <summary>Runs <paramref name="step"/> before each frame (see <see cref="IFrameUpdate.Update"/>).</summary>
        public FrameUpdate(Func<double, bool> step)
        {
            if (step == null) throw new ArgumentNullException(nameof(step));
            this.step = step;
        }

        /// <inheritdoc/>
        public bool Update(double time) { return step(time); }
    }

    /// <summary>Adding frame updates to a figure.</summary>
    public static class FrameUpdateExtensions
    {
        /// <summary>
        /// Runs <paramref name="step"/> before each frame a control draws, with the time in seconds; it returns true
        /// while it needs more frames. Returns the update, to remove it from <see cref="Figure.FrameUpdates"/>.
        /// </summary>
        public static IFrameUpdate OnEachFrame(this Figure figure, Func<double, bool> step)
        {
            var update = new FrameUpdate(step);
            figure.FrameUpdates.Add(update);
            return update;
        }
    }
}
