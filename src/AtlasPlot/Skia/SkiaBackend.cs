using System;
using System.Collections.Generic;
using System.IO;
using SkiaSharp;
using Color = ScottPlot.Color;
using PixelRect = ScottPlot.PixelRect;

namespace AtlasPlot.Skia
{
    /// <summary>
    /// SkiaSharp backend: renders figures to any Skia canvas. The same drawing code produces the screen image, PNG
    /// files (raster) and SVG files (vector), so an exported SVG always matches what the figure shows.
    /// </summary>
    public static class SkiaBackend
    {
        private static readonly Dictionary<Type, Action<FigureElement, SKCanvas, PixelRect, SkiaRenderOptions>> renderers =
            new Dictionary<Type, Action<FigureElement, SKCanvas, PixelRect, SkiaRenderOptions>>();

        static SkiaBackend()
        {
            RegisterRenderer<Axes3D>(Plot3D.Axes3DRenderer.Render);
        }

        /// <summary>The version of the SkiaSharp assembly in use.</summary>
        public static string SkiaSharpVersion
        {
            get { return typeof(SKCanvas).Assembly.GetName().Version.ToString(); }
        }

        /// <summary>
        /// Loads the native Skia and HarfBuzz libraries that match the process (x86\, x64\ or arm64\ next to the
        /// executable) on .NET Framework. AtlasPlot calls it itself; call it before using SkiaSharp or ScottPlot directly.
        /// </summary>
        public static void EnsureNativeLibraries()
        {
            NativeSkia.EnsureLoaded();
        }

        /// <summary>
        /// Teaches the backend to draw figure elements of type <typeparamref name="T"/> (and types derived from it) that
        /// do not implement <see cref="ISkiaRenderable"/> themselves, such as your own axes or control types.
        /// </summary>
        public static void RegisterRenderer<T>(Action<T, SKCanvas, PixelRect, SkiaRenderOptions> render) where T : FigureElement
        {
            if (render == null) throw new ArgumentNullException(nameof(render));
            lock (renderers) renderers[typeof(T)] = (a, c, r, o) => render((T)a, c, r, o);
        }

        private static Action<FigureElement, SKCanvas, PixelRect, SkiaRenderOptions> FindRenderer(Type type)
        {
            lock (renderers)
            {
                for (Type t = type; t != null && t != typeof(object); t = t.BaseType)
                {
                    Action<FigureElement, SKCanvas, PixelRect, SkiaRenderOptions> render;
                    if (renderers.TryGetValue(t, out render)) return render;
                }
            }
            return null;
        }

        /// <summary>
        /// Draws a figure on a canvas, in a <paramref name="width"/> × <paramref name="height"/> pixel area: the
        /// background, the title, then every visible element (axes, controls, overlays) in z-order, each clipped to its
        /// rectangle.
        /// </summary>
        public static void Render(Figure figure, SKCanvas canvas, int width, int height, SkiaRenderOptions options = null)
        {
            NativeSkia.EnsureLoaded();
            // a property an element sets while it is drawn asks for no other frame
            figure.DeferInvalidated(true);
            try
            {
                DrawBackground(figure, canvas, width, height, true);
                DrawElements(canvas, figure.Layout(width, height), options);
                DrawErrorTip(canvas, figure, options);
            }
            finally { figure.DeferInvalidated(false); }
        }

        /// <summary>
        /// Draws part of a figure laid out by <see cref="Figure.Layout"/>, for hosts that compose the figure from layers
        /// (an OpenGL control draws its 3D axes on the GPU and the rest with Skia): the title when
        /// <paramref name="title"/> is true, then <paramref name="elements"/> in the order given. The figure's
        /// background is not drawn: the canvas keeps what it has (transparent for a layer).
        /// </summary>
        public static void RenderElements(Figure figure, SKCanvas canvas, int width, int height, IEnumerable<ElementLayout> elements,
                                          bool title, SkiaRenderOptions options = null)
        {
            NativeSkia.EnsureLoaded();
            figure.DeferInvalidated(true);
            try
            {
                DrawBackground(figure, canvas, width, height, false, title);
                DrawElements(canvas, elements, options);
            }
            finally { figure.DeferInvalidated(false); }
        }

        /// <summary>
        /// Draws a popup alone (<see cref="Figure.PopupArea"/>), in figure pixels: the host moves the canvas to the
        /// corner of the popup's window. What is not drawn stays transparent.
        /// </summary>
        internal static void RenderPopup(Figure figure, SKCanvas canvas, ElementLayout popup)
        {
            NativeSkia.EnsureLoaded();
            figure.DeferInvalidated(true);
            try { DrawElement(canvas, popup, new SkiaRenderOptions { Popups = true }, true); }
            finally { figure.DeferInvalidated(false); }
        }

        /// <summary>Draws the overlays (<see cref="IFrameOverlay"/>) of the last layout of <paramref name="figure"/>, each clipped to its element.</summary>
        internal static void RenderOverlays(Figure figure, SKCanvas canvas, SkiaRenderOptions options)
        {
            foreach (ElementLayout item in figure.LastLayout)
            {
                var overlay = item.Element as IFrameOverlay;
                if (overlay == null) continue;
                PixelRect r = item.Rect;
                canvas.Save();
                canvas.ClipRect(new SKRect(r.Left, r.Top, r.Right, r.Bottom));
                overlay.RenderOverlay(canvas, r, options);
                canvas.Restore();
            }
        }

        /// <summary>
        /// Draws again the part of the figure in <paramref name="region"/> (figure pixels), over a canvas that holds the
        /// last frame: the background and every element of <paramref name="layout"/> that reaches the region, clipped to
        /// it, replayed from <paramref name="pictures"/>: the elements that changed have no recording any more and are
        /// recorded as they are drawn now. Frosted elements are drawn directly, as their backdrop may have changed.
        /// </summary>
        internal static void RenderRegion(Figure figure, SKCanvas canvas, int width, int height, IReadOnlyList<ElementLayout> layout,
                                          SKRect region, SkiaRenderOptions options, ElementPictureCache pictures)
        {
            NativeSkia.EnsureLoaded();
            options = options ?? new SkiaRenderOptions();
            figure.DeferInvalidated(true);
            try
            {
                canvas.Save();
                canvas.ClipRect(region);
                DrawBackground(figure, canvas, width, height, true);
                foreach (ElementLayout item in layout)
                {
                    SKRect bounds = InkBounds(item);
                    if (bounds.IsEmpty || !bounds.IntersectsWith(region)) continue;
                    DrawThrough(canvas, item, bounds, layout, options, pictures);
                }
                DrawErrorTip(canvas, figure, options);
                canvas.Restore();
            }
            finally { figure.DeferInvalidated(false); }
        }

        /// <summary>
        /// Draws the whole figure as <see cref="Render"/> does, each element through a recording kept in
        /// <paramref name="pictures"/>: a later partial frame replays exactly what this frame shows. Frosted elements are
        /// drawn directly, as their backdrop may change.
        /// </summary>
        internal static void RenderRecorded(Figure figure, SKCanvas canvas, int width, int height, SkiaRenderOptions options, ElementPictureCache pictures)
        {
            NativeSkia.EnsureLoaded();
            options = options ?? new SkiaRenderOptions();
            figure.DeferInvalidated(true);
            try { DrawRecorded(figure, canvas, width, height, options, pictures); }
            finally { figure.DeferInvalidated(false); }
        }

        private static void DrawRecorded(Figure figure, SKCanvas canvas, int width, int height, SkiaRenderOptions options, ElementPictureCache pictures)
        {
            DrawBackground(figure, canvas, width, height, true);
            pictures.Clear();
            IReadOnlyList<ElementLayout> layout = figure.Layout(width, height);
            foreach (ElementLayout item in layout)
            {
                SKRect bounds = InkBounds(item);
                if (!bounds.IsEmpty) DrawThrough(canvas, item, bounds, layout, options, pictures);
            }
            DrawErrorTip(canvas, figure, options);
        }

        // the tip of an error (a field's, a cell's) over everything: not in a picture or an export
        private static void DrawErrorTip(SKCanvas canvas, Figure figure, SkiaRenderOptions options)
        {
            if (options != null && (options.Export || options.Vector)) return;
            Controls.ValidationPainter.DrawTips(canvas, figure);
        }

        /// <summary>
        /// Draws a layer of a figure (see <see cref="RenderElements"/>), or its part in <paramref name="region"/> (figure
        /// pixels), through <paramref name="pictures"/> as <see cref="RenderRegion"/> does. The canvas is transparent there.
        /// </summary>
        internal static void RenderLayer(Figure figure, SKCanvas canvas, int width, int height, IReadOnlyList<ElementLayout> elements, bool title,
                                         SkiaRenderOptions options, ElementPictureCache pictures, SKRect? region)
        {
            NativeSkia.EnsureLoaded();
            options = options ?? new SkiaRenderOptions();
            figure.DeferInvalidated(true);
            try
            {
                DrawBackground(figure, canvas, width, height, false, title);
                foreach (ElementLayout item in elements)
                {
                    SKRect bounds = InkBounds(item);
                    if (bounds.IsEmpty || (region.HasValue && !bounds.IntersectsWith(region.Value))) continue;
                    DrawThrough(canvas, item, bounds, elements, options, pictures);
                }
            }
            finally { figure.DeferInvalidated(false); }
        }

        // an element through its recording, so that it can be replayed when something over or under it changes; not a
        // frosted one (its backdrop may change), nor an axes that nothing overlaps: it would never be replayed, and the
        // recording of a dense plot takes memory
        private static void DrawThrough(SKCanvas canvas, ElementLayout item, SKRect bounds, IReadOnlyList<ElementLayout> among,
                                        SkiaRenderOptions options, ElementPictureCache pictures)
        {
            var frosted = item.Element as IBackdropBlur;
            if (pictures == null || (frosted != null && frosted.BackdropBlur > 0) || (item.Element is Axes && !IsOverlapped(item, bounds, among)))
                DrawElement(canvas, item, options, true);
            else pictures.Draw(canvas, item, bounds, c => DrawElement(c, item, options, true));
            if (pictures != null) pictures.Drawn(item.Element);
        }

        private static bool IsOverlapped(ElementLayout item, SKRect bounds, IReadOnlyList<ElementLayout> among)
        {
            foreach (ElementLayout other in among)
                if (other.Element != item.Element && InkBounds(other).IntersectsWith(bounds)) return true;
            return false;
        }

        /// <summary>All an element can draw on, in figure pixels: its rectangle grown by its ink, within its containers' viewport.</summary>
        internal static SKRect InkBounds(ElementLayout item)
        {
            PixelRect r = item.Rect, c = item.Clip;
            if (r.Width < 1 || r.Height < 1 || IsOutside(item)) return SKRect.Empty;
            float ink = Ink(item.Element);
            float band = item.Element.ErrorBandHeight;   // the messages of its errors below it
            var b = new SKRect(Math.Max(r.Left - ink, c.Left), Math.Max(r.Top - ink, c.Top), Math.Min(r.Right + ink, c.Right), Math.Min(r.Bottom + ink + band, c.Bottom));
            return b.Width > 0 && b.Height > 0 ? b : SKRect.Empty;
        }

        // in a window of its own, not in the figure's frame. The figure read once: another thread may take the element out
        // between two reads, and the second would be null
        private static bool IsOutside(ElementLayout item)
        {
            Figure figure = item.Element.Figure;
            return figure != null && figure.ShowsOutside(item.Element);
        }

        private static void DrawBackground(Figure figure, SKCanvas canvas, int width, int height, bool fill, bool title = true)
        {
            if (fill)
            {
                // replaces what the canvas had (BlendMode.Src): with a translucent background, blending over the last
                // frame would keep its text and lines, smeared, in a view that reuses its surface
                Color bg = figure.Background;
                using (var paint = new SKPaint { Color = new SKColor(bg.R, bg.G, bg.B, bg.A), Style = SKPaintStyle.Fill, BlendMode = SKBlendMode.Src })
                    canvas.DrawRect(SKRect.Create(width, height), paint);
            }
            if (title && !string.IsNullOrEmpty(figure.Title))
            {
                Color ink = figure.Theme != null && figure.Theme.StylesAxes ? figure.Theme.Text : new Color(0, 0, 0);
                PixelRect content = figure.ContentArea(width, height);
                using (var paint = new SKPaint { IsAntialias = true, Color = new SKColor(ink.R, ink.G, ink.B), TextSize = 22, TextAlign = SKTextAlign.Center })
                    canvas.DrawText(figure.Title, (content.Left + content.Right) / 2, content.Top + figure.Padding + figure.TitleHeight / 2 + 8, paint);
            }
        }

        private static void DrawElements(SKCanvas canvas, IEnumerable<ElementLayout> elements, SkiaRenderOptions options)
        {
            options = options ?? new SkiaRenderOptions();
            foreach (ElementLayout item in elements) DrawElement(canvas, item, options, true);
        }

        private static void DrawElement(SKCanvas canvas, ElementLayout item, SkiaRenderOptions options, bool backdrops)
        {
            PixelRect r = item.Rect;
            if (r.Width < 1 || r.Height < 1) return;
            if (options.Export && !item.Element.IsExportedWithContainers) return;
            if (!options.Popups && IsOutside(item)) return;
            int saved = canvas.Save();
            float ink = Ink(item.Element);   // room for a shadow or a focus ring
            canvas.ClipRect(new SKRect(r.Left - ink, r.Top - ink, r.Right + ink, r.Bottom + ink));
            PixelRect c = item.Clip;
            canvas.ClipRect(new SKRect(c.Left, c.Top, c.Right, c.Bottom));   // the viewport of its containers
            var frosted = item.Element as IBackdropBlur;
            if (backdrops && frosted != null && frosted.BackdropBlur > 0 && !options.Vector) DrawBackdrop(canvas, item.Element, frosted, options);
            int inside = canvas.Save();
            Figure figure = item.Element.Figure;
            try
            {
                var renderable = item.Element as ISkiaRenderable;
                Action<FigureElement, SKCanvas, PixelRect, SkiaRenderOptions> render;
                if (renderable != null) renderable.Render(canvas, r, options);
                else if ((render = FindRenderer(item.Element.GetType())) != null) render(item.Element, canvas, r, options);
                else if (item.Element is Axes) DrawPlaceholder(canvas, item.Element, r, item.Element.GetType().Name);
                if (figure != null) figure.OnRendered(item.Element);
            }
            catch (Exception e) when (figure != null)   // code of the application, in most cases: the others are drawn
            {
                canvas.RestoreToCount(saved + 1);
                figure.OnRenderFailed(item.Element, null, e);
                DrawPlaceholder(canvas, item.Element, r, FailureNote(item.Element, e));
            }
            canvas.RestoreToCount(inside);
            if (ShowsRing(item.Element) && !options.Vector && !options.Export) DrawFocusRing(canvas, item.Element, r);
            canvas.RestoreToCount(saved);
            // the errors of a control: its border, and its message below it (in the room it was given) or its icon
            var checkedControl = item.Element as Controls.Control;
            if (checkedControl != null && checkedControl.ValidationOrNull != null && !(checkedControl is Controls.ItemsControl && checkedControl.ValidationOrNull.Shown.Count == 0))
            {
                int around = canvas.Save();
                canvas.ClipRect(new SKRect(c.Left, c.Top, c.Right, c.Bottom));
                Controls.ValidationPainter.DrawField(canvas, checkedControl, r, item.Element.ErrorBandHeight);
                canvas.RestoreToCount(around);
            }
        }

        /// <summary>What is written where something could not be drawn.</summary>
        internal static string FailureNote(object what, Exception e)
        {
            string message = e.GetType().Name + (string.IsNullOrEmpty(e.Message) ? "" : ": " + e.Message.Split('\n')[0].Trim());
            return what.GetType().Name + " not drawn: " + (message.Length > 120 ? message.Substring(0, 117) + "..." : message);
        }

        /// <summary>
        /// Frosted glass: what lies below <paramref name="element"/> (every element under it in the figure, even the
        /// ones a GPU draws on another layer), drawn again off screen, blurred and clipped to its shapes. Its own
        /// translucent fill then goes on top. Not in vector output, where it would be a picture.
        /// </summary>
        private static void DrawBackdrop(SKCanvas canvas, FigureElement element, IBackdropBlur frosted, SkiaRenderOptions options)
        {
            Figure figure = element.Figure;
            if (figure == null) return;
            var below = new List<ElementLayout>();
            foreach (ElementLayout l in figure.LastLayout)
            {
                if (l.Element == element) break;
                below.Add(l);
            }
            float blur = frosted.BackdropBlur;
            Color bg = figure.Background;
            foreach (SKRoundRect shape in frosted.BackdropShapes)
            {
                SKRect b = shape.Rect;
                // room around the shape, so its edges blur what is beside them and not a transparent border
                var area = SKRectI.Round(new SKRect(b.Left - 2 * blur, b.Top - 2 * blur, b.Right + 2 * blur, b.Bottom + 2 * blur));
                if (area.Width < 1 || area.Height < 1) continue;
                using (SKSurface surface = SKSurface.Create(new SKImageInfo(area.Width, area.Height)))
                {
                    if (surface == null) continue;
                    SKCanvas c = surface.Canvas;
                    c.Clear(new SKColor(bg.R, bg.G, bg.B, 255));
                    c.Translate(-area.Left, -area.Top);
                    foreach (ElementLayout l in below)
                        if (l.Rect.Right > area.Left && l.Rect.Left < area.Right && l.Rect.Bottom > area.Top && l.Rect.Top < area.Bottom)
                            DrawElement(c, l, options, false);
                    using (SKImage image = surface.Snapshot())
                    using (var paint = new SKPaint { IsAntialias = true, ImageFilter = SKImageFilter.CreateBlur(blur, blur) })
                    {
                        canvas.Save();
                        canvas.ClipRoundRect(shape, SKClipOperation.Intersect, true);
                        canvas.DrawImage(image, area.Left, area.Top, paint);
                        canvas.Restore();
                    }
                }
            }
        }

        private const float RingRoom = 4;

        private static bool ShowsRing(FigureElement e)
        {
            Figure figure = e.Figure;   // once, as in IsOutside
            return e.Focusable && figure != null && figure.Input.KeyboardFocus == e && figure.Input.ShowsFocusRing;
        }

        private static float Ink(FigureElement e) { return Math.Max(ShowsRing(e) ? RingRoom : 0, e.InkOverflow); }

        // the ring around the control the keyboard is on
        private static void DrawFocusRing(SKCanvas canvas, FigureElement element, PixelRect rect)
        {
            PixelRect r = element.FocusRing(rect);
            if (r.Width < 1 || r.Height < 1) return;
            Figure figure = element.Figure;   // once, as in IsOutside
            Theme theme = figure != null ? figure.Theme : null;
            Color c = theme != null ? theme.Text : new Color(36, 36, 36);
            var around = new SKRect(r.Left - 2, r.Top - 2, r.Right + 2, r.Bottom + 2);
            float radius = Math.Min(5, around.Height / 2);
            using (var ring = new SKPaint { IsAntialias = true, Color = new SKColor(c.R, c.G, c.B), Style = SKPaintStyle.Stroke, StrokeWidth = 2 })
                canvas.DrawRoundRect(around, radius, radius, ring);
        }

        // an axes this backend cannot draw, or an element that failed: a frame with a text, so the layout stays visible
        private static void DrawPlaceholder(SKCanvas canvas, FigureElement element, PixelRect r, string note)
        {
            using (var frame = new SKPaint { IsAntialias = true, Color = new SKColor(160, 160, 160), Style = SKPaintStyle.Stroke, StrokeWidth = 1 })
                canvas.DrawRect(new SKRect(r.Left + 0.5f, r.Top + 0.5f, r.Right - 0.5f, r.Bottom - 0.5f), frame);
            using (var text = new SKPaint { IsAntialias = true, Color = new SKColor(120, 120, 120), TextSize = 13, TextAlign = SKTextAlign.Center })
                canvas.DrawText(note, r.Center.X, r.Center.Y, text);
        }
    }
}
