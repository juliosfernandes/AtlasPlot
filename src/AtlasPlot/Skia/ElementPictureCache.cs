using System;
using System.Collections.Generic;
using SkiaSharp;
using PixelRect = ScottPlot.PixelRect;

namespace AtlasPlot.Skia
{
    /// <summary>
    /// What each element drew, recorded (an <see cref="SKPicture"/>) as a full frame drew it, and replayed while the
    /// element does not change: an axes under a button whose hover changed is not drawn again, its
    /// drawing commands are played back, and Skia skips those outside the region being redrawn.
    /// </summary>
    internal sealed class ElementPictureCache : IDisposable
    {
        private sealed class Entry
        {
            public SKPicture Picture;
            public PixelRect Rect, Clip;
        }

        private readonly Dictionary<FigureElement, Entry> entries = new Dictionary<FigureElement, Entry>();

        // the view each axes had when it was drawn (Axes.ViewStamp)
        private Dictionary<Axes, long> stamps = new Dictionary<Axes, long>();
        private Dictionary<Axes, long> before = new Dictionary<Axes, long>();   // those of the frame before the last Clear
        private readonly HashSet<Axes> unsettled = new HashSet<Axes>();

        /// <summary><paramref name="element"/> was just drawn, recorded or not: an axes with the view it has now.</summary>
        public void Drawn(FigureElement element)
        {
            var axes = element as Axes;
            if (axes == null) return;
            long now = axes.ViewStamp, last;
            if (axes is Axes2D && !((stamps.TryGetValue(axes, out last) || before.TryGetValue(axes, out last)) && last == now)) unsettled.Add(axes);
            else unsettled.Remove(axes);
            stamps[axes] = now;
        }

        /// <summary>
        /// Adds the 2D axes drawn only once since their limits changed: ScottPlot measures the margins of new tick labels as it
        /// draws them, so the next frame, whatever asks for it, draws them again in their final place.
        /// </summary>
        public void AddUnsettled(ICollection<FigureElement> changed)
        {
            foreach (Axes axes in unsettled) changed.Add(axes);
        }

        /// <summary>
        /// Adds to <paramref name="changed"/> the axes whose view (limits, camera) is not the one they were drawn with: moved
        /// by code, or linked to the one the user moved. Returns true if there were any.
        /// </summary>
        public bool AddMoved(ICollection<FigureElement> changed)
        {
            bool any = false;
            foreach (KeyValuePair<Axes, long> pair in stamps)
                if (pair.Key.ViewStamp != pair.Value) { changed.Add(pair.Key); any = true; }
            return any;
        }

        /// <summary>How many recordings were made and replayed since it was made (for tests and measurements).</summary>
        public int Recorded { get; private set; }

        /// <summary>How many recordings were replayed.</summary>
        public int Replayed { get; private set; }

        /// <summary>
        /// Draws <paramref name="item"/> with <paramref name="draw"/>, through its recording: made now if there is none
        /// for its rectangle, replayed otherwise. <paramref name="bounds"/> is all it can cover.
        /// </summary>
        public void Draw(SKCanvas canvas, ElementLayout item, SKRect bounds, Action<SKCanvas> draw)
        {
            Entry entry;
            if (!entries.TryGetValue(item.Element, out entry) || !Same(entry.Rect, item.Rect) || !Same(entry.Clip, item.Clip))
            {
                if (entry != null) entry.Picture.Dispose();
                entry = new Entry { Rect = item.Rect, Clip = item.Clip, Picture = Record(canvas, bounds, draw) };
                entries[item.Element] = entry;
                Recorded++;
            }
            else Replayed++;
            canvas.DrawPicture(entry.Picture);
        }

        [ThreadStatic] private static SKMatrix? played;   // while recording: the matrix of the canvas the recording is made for

        /// <summary>
        /// The matrix from a canvas to the pixels of the screen, for what is placed on whole pixels: a canvas that records an
        /// element does not know the scale it is played at.
        /// </summary>
        internal static SKMatrix ToDevice(SKCanvas canvas)
        {
            return played.HasValue ? SKMatrix.Concat(played.Value, canvas.TotalMatrix) : canvas.TotalMatrix;
        }

        private static SKPicture Record(SKCanvas target, SKRect bounds, Action<SKCanvas> draw)
        {
            SKMatrix? before = played;
            played = target.TotalMatrix;
            try { return Record(bounds, draw); }
            finally { played = before; }
        }

        private static SKPicture Record(SKRect bounds, Action<SKCanvas> draw)
        {
            using (var recorder = new SKPictureRecorder())
            {
                SKCanvas canvas = recorder.BeginRecording(bounds);
                draw(canvas);
                return recorder.EndRecording();
            }
        }

        internal static bool Same(PixelRect a, PixelRect b)
        {
            return a.Left == b.Left && a.Right == b.Right && a.Top == b.Top && a.Bottom == b.Bottom;
        }

        /// <summary>Drops the recording of <paramref name="element"/>, which changed.</summary>
        public void Forget(FigureElement element)
        {
            Entry entry;
            if (!entries.TryGetValue(element, out entry)) return;
            entry.Picture.Dispose();
            entries.Remove(element);
        }

        /// <summary>Drops every recording: after a frame that drew everything, any element may have changed.</summary>
        public void Clear()
        {
            foreach (Entry entry in entries.Values) entry.Picture.Dispose();
            entries.Clear();
            unsettled.Clear();
            if (stamps.Count == 0) return;
            Dictionary<Axes, long> last = stamps;
            stamps = before;
            stamps.Clear();
            before = last;
        }

        public void Dispose() { Clear(); }
    }
}
