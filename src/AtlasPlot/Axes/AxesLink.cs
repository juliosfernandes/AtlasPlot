using System.Collections.Generic;

namespace AtlasPlot
{
    /// <summary>
    /// A group of axes that share something: the X or Y limits of 2D axes, or the view direction of 3D axes. Every
    /// axes of the group shows the same, whichever one the user moves (matplotlib's <c>sharex</c>/<c>sharey</c>).
    /// </summary>
    public sealed class AxesLink<T> where T : Axes
    {
        private readonly List<T> members = new List<T>();

        /// <summary>The axes in the group.</summary>
        public IReadOnlyList<T> Members { get { return members; } }

        /// <summary>False until the group's common state has been set, at the first render.</summary>
        internal bool Initialized { get; set; }

        internal void Add(T axes)
        {
            if (!members.Contains(axes)) members.Add(axes);
            Initialized = false;
        }

        internal void Remove(T axes)
        {
            members.Remove(axes);
        }

        /// <summary>Joins two groups (either may be null) into one that holds both axes.</summary>
        internal static AxesLink<T> Merge(AxesLink<T> a, AxesLink<T> b, T first, T second)
        {
            AxesLink<T> link = a ?? b ?? new AxesLink<T>();
            link.Add(first);
            link.Add(second);
            AxesLink<T> other = ReferenceEquals(link, a) ? b : a;
            if (other != null && !ReferenceEquals(other, link))
                foreach (T m in other.members) link.Add(m);
            return link;
        }
    }
}
