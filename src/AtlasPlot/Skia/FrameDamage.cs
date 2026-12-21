using System.Collections.Generic;

namespace AtlasPlot.Skia
{
    /// <summary>What changed in a figure since the last frame: all of it, nothing, or some elements.</summary>
    internal sealed class FrameDamage
    {
        /// <summary>Anything may have changed: the frame draws the whole figure.</summary>
        public static readonly FrameDamage All = new FrameDamage(true, null);

        /// <summary>Nothing changed (only overlays, such as a caret, may be drawn again).</summary>
        public static readonly FrameDamage None = new FrameDamage(false, null);

        /// <summary>Only <paramref name="elements"/> changed.</summary>
        public FrameDamage(HashSet<FigureElement> elements) : this(false, elements) { }

        private FrameDamage(bool all, HashSet<FigureElement> elements)
        {
            IsAll = all;
            Elements = elements ?? new HashSet<FigureElement>();
        }

        /// <summary>True when the whole figure must be drawn.</summary>
        public bool IsAll { get; private set; }

        /// <summary>The elements that changed, when not <see cref="IsAll"/>.</summary>
        public HashSet<FigureElement> Elements { get; private set; }

        /// <summary>True when nothing changed.</summary>
        public bool IsEmpty { get { return !IsAll && Elements.Count == 0; } }
    }
}
