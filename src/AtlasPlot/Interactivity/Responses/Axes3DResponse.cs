using AtlasPlot.Interactivity.UserActions;
using AtlasPlot.Plot3D;
using PixelRect = ScottPlot.PixelRect;

namespace AtlasPlot.Interactivity.Responses
{
    /// <summary>
    /// Base for a gesture of one 3D axes, written in the 3D engine's terms: it receives the mouse in the axes'
    /// viewport pixels (the pixels of <see cref="Plot.HitTest"/> and <see cref="IAxes3D.TryGetPixel"/>) and the
    /// <see cref="Plot"/> to act on. Insert it in <see cref="UserInputProcessor.Responses"/>, before the defaults it
    /// should take actions from.
    /// </summary>
    public abstract class Axes3DResponse : IFigureResponse
    {
        /// <summary>A gesture of <paramref name="axes"/>.</summary>
        protected Axes3DResponse(Axes3D axes)
        {
            Axes = axes;
        }

        /// <summary>The axes this gesture belongs to.</summary>
        public Axes3D Axes { get; private set; }

        /// <inheritdoc/>
        public InputResult Execute(UserInputProcessor input, IUserAction action)
        {
            if (!Axes.EnsureScene()) return InputResult.None;
            PixelRect rect = Axes.LastRect;
            return Execute(Axes.Plot, UserAction.Offset(action, -rect.Left, -rect.Top), input.Keys);
        }

        /// <summary>
        /// Handles <paramref name="action"/>, whose pixel (if any) is in viewport pixels. The pointer can be outside the
        /// axes: check the pixel against the viewport when it matters.
        /// </summary>
        protected abstract InputResult Execute(Plot plot, IUserAction action, KeyboardState keys);

        /// <inheritdoc/>
        public void Reset(UserInputProcessor input)
        {
            Reset(Axes.Plot);
        }

        /// <summary>Forgets any gesture in progress (another response took the mouse, or the processor was reset).</summary>
        protected virtual void Reset(Plot plot)
        {
        }
    }
}
