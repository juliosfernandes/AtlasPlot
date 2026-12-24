using System;
using System.Collections.Generic;
using AtlasPlot.Overlays;
using SkiaSharp;
using PixelRect = ScottPlot.PixelRect;

namespace AtlasPlot.Skia
{
    /// <summary>
    /// Where the elements of the last frame were, and what a frame must draw again since: shared by the Skia controls
    /// (<see cref="SkiaFrameCache"/>) and the OpenGL renderer. It keeps rectangles, no pixels.
    /// </summary>
    internal sealed class KeptLayout
    {
        private struct Placed
        {
            public FigureElement Element;
            public PixelRect Rect, Clip;
            public float Ink;
            public SKRect Bounds;
        }

        private const int MaxRegions = 8;
        private static readonly Placed[] None = new Placed[0];
        private Placed[] kept = None;

        /// <summary>Remembers the places of a frame.</summary>
        public void Keep(IReadOnlyList<ElementLayout> layout)
        {
            if (kept.Length != layout.Count) kept = new Placed[layout.Count];
            for (int i = 0; i < kept.Length; i++) kept[i] = Place(layout[i]);
        }

        /// <summary>Forgets them.</summary>
        public void Clear() { kept = None; }

        private static Placed Place(ElementLayout l)
        {
            return new Placed { Element = l.Element, Rect = l.Rect, Clip = l.Clip, Ink = l.Element.InkOverflow, Bounds = SkiaBackend.InkBounds(l) };
        }

        /// <summary>
        /// True if <paramref name="layout"/> has the same elements in the same order and places as the kept one: else what
        /// moved must be drawn everywhere. Only the rectangle of a mouse drag may move: it goes to
        /// <paramref name="changed"/>, and where it was to <paramref name="left"/>.
        /// </summary>
        public bool Matches(IReadOnlyList<ElementLayout> layout, HashSet<FigureElement> changed, Dictionary<FigureElement, SKRect> left)
        {
            if (layout.Count != kept.Length) return false;
            for (int i = 0; i < kept.Length; i++)
            {
                Placed now = Place(layout[i]);
                if (now.Element != kept[i].Element) return false;
                if (now.Ink == kept[i].Ink && ElementPictureCache.Same(now.Rect, kept[i].Rect) && ElementPictureCache.Same(now.Clip, kept[i].Clip)) continue;
                if (!(now.Element is RectangleOverlay)) return false;
                changed.Add(now.Element);
                left[now.Element] = kept[i].Bounds;
            }
            return true;
        }

        /// <summary>Adds the frosted elements whose backdrop shows an element of <paramref name="changed"/> below them.</summary>
        public static void AddFrosted(IReadOnlyList<ElementLayout> layout, HashSet<FigureElement> changed)
        {
            if (changed.Count == 0) return;
            for (int i = 0; i < layout.Count; i++)
            {
                var frosted = layout[i].Element as IBackdropBlur;
                if (frosted == null || frosted.BackdropBlur <= 0 || changed.Contains(layout[i].Element)) continue;
                SKRect seen = SkiaBackend.InkBounds(layout[i]);
                if (seen.IsEmpty) continue;
                float room = 5 * frosted.BackdropBlur;   // the area blurred (2), and what the blur reaches in it (3)
                seen.Inflate(room, room);
                for (int k = 0; k < i; k++)
                    if (changed.Contains(layout[k].Element) && SkiaBackend.InkBounds(layout[k]).IntersectsWith(seen)) { changed.Add(layout[i].Element); break; }
            }
        }

        /// <summary>
        /// The device pixels to draw again in a raster of <paramref name="width"/> × <paramref name="height"/> that shows
        /// <paramref name="elements"/>, <paramref name="sx"/> × <paramref name="sy"/> device pixels per figure pixel: where the
        /// changed ones are and were. The regions do not overlap, and there are few of them.
        /// </summary>
        public static List<SKRectI> Regions(IReadOnlyList<ElementLayout> elements, HashSet<FigureElement> changed, Dictionary<FigureElement, SKRect> left,
                                            float sx, float sy, int width, int height)
        {
            var regions = new List<SKRectI>();
            foreach (ElementLayout item in elements)
            {
                if (!changed.Contains(item.Element)) continue;
                AddRegion(regions, SkiaBackend.InkBounds(item), sx, sy, width, height);
                SKRect before;
                if (left.TryGetValue(item.Element, out before)) AddRegion(regions, before, sx, sy, width, height);
            }
            while (regions.Count > MaxRegions) MergeClosest(regions);
            return regions;
        }

        private static void AddRegion(List<SKRectI> regions, SKRect b, float sx, float sy, int width, int height)
        {
            if (b.IsEmpty) return;
            Add(regions, new SKRectI(Math.Max(0, (int)Math.Floor(b.Left * sx) - 1), Math.Max(0, (int)Math.Floor(b.Top * sy) - 1),
                                     Math.Min(width, (int)Math.Ceiling(b.Right * sx) + 1), Math.Min(height, (int)Math.Ceiling(b.Bottom * sy) + 1)));
        }

        // joined with those it overlaps, so that nothing is drawn twice
        private static void Add(List<SKRectI> regions, SKRectI r)
        {
            if (r.Right <= r.Left || r.Bottom <= r.Top) return;
            for (int i = 0; i < regions.Count; i++)
            {
                SKRectI o = regions[i];
                if (o.Left >= r.Right || o.Right <= r.Left || o.Top >= r.Bottom || o.Bottom <= r.Top) continue;
                regions.RemoveAt(i);
                r = Union(o, r);
                i = -1;   // it is larger now: look at the others again
            }
            regions.Add(r);
        }

        private static void MergeClosest(List<SKRectI> regions)
        {
            int a = 0, b = 1;
            long least = long.MaxValue;
            for (int i = 0; i < regions.Count; i++)
                for (int k = i + 1; k < regions.Count; k++)
                {
                    long extra = Area(Union(regions[i], regions[k])) - Area(regions[i]) - Area(regions[k]);
                    if (extra < least) { least = extra; a = i; b = k; }
                }
            SKRectI joined = Union(regions[a], regions[b]);
            regions.RemoveAt(b);
            regions.RemoveAt(a);
            Add(regions, joined);
        }

        private static SKRectI Union(SKRectI a, SKRectI b)
        {
            return new SKRectI(Math.Min(a.Left, b.Left), Math.Min(a.Top, b.Top), Math.Max(a.Right, b.Right), Math.Max(a.Bottom, b.Bottom));
        }

        private static long Area(SKRectI r) { return (long)(r.Right - r.Left) * (r.Bottom - r.Top); }
    }
}
