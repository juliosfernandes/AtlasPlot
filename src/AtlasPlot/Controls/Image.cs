using System;
using AtlasPlot.Icons;
using AtlasPlot.Skia;
using SkiaSharp;
using Color = ScottPlot.Color;
using PixelRect = ScottPlot.PixelRect;

namespace AtlasPlot.Controls
{
    /// <summary>
    /// A picture in the figure, as Avalonia's Image: an SVG drawing, a PNG or JPEG, an embedded resource, or code that draws
    /// (<see cref="Source"/>), filling its room as <see cref="Stretch"/> and <see cref="StretchDirection"/> say. With no
    /// <see cref="FigureElement.Width"/> nor <see cref="FigureElement.Height"/> it is the size of its picture; with one of
    /// them, the other follows the picture's proportions. With no picture, or one that could not be read, it draws nothing
    /// and takes no room.
    /// </summary>
    public class Image : Control, ISkiaRenderable, IDesiredSize, IKeepsAspectRatio
    {
        /// <summary>An image with no picture yet.</summary>
        public Image() { }

        /// <summary>An image showing <paramref name="source"/>.</summary>
        public Image(IconSource source) { Source = source; }

        /// <summary>
        /// The picture: <see cref="IconSource.FromSvgFile"/>, <see cref="IconSource.FromResource"/>,
        /// <see cref="IconSource.FromStream"/>, <see cref="IconSource.FromImage"/> or <see cref="IconSource.FromDrawing"/>.
        /// It is not changed: the same icon can be shown by other controls.
        /// </summary>
        public IconSource Source { get { return source; } set { SetProperty(ref source, value); } }
        private IconSource source;

        /// <summary>
        /// How the picture fills the room of the image: <see cref="Icons.Stretch.Uniform"/> (the default) as large as fits,
        /// keeping its proportions. It is the image's, whatever the <see cref="IconSource.Stretch"/> of its source.
        /// </summary>
        public Stretch Stretch { get { return stretch; } set { SetProperty(ref stretch, value); } }
        private Stretch stretch = Stretch.Uniform;

        /// <summary>
        /// Whether the picture may be made larger than its own size, smaller, or both (the default), when
        /// <see cref="Stretch"/> scales it. A picture drawn by code has no own size and is scaled both ways.
        /// </summary>
        public StretchDirection StretchDirection { get { return direction; } set { SetProperty(ref direction, value); } }
        private StretchDirection direction = StretchDirection.Both;

        /// <inheritdoc/>
        protected override int DefaultZIndex { get { return 100; } }

        /// <inheritdoc/>
        internal override bool CanTakeFocus { get { return false; } }

        // a picture drawn by code (no size of its own) is this tall
        private const float DrawnHeight = 48;

        // the picture's own size, or empty when there is none to draw
        private SKSize PictureSize
        {
            get
            {
                IconSource s = Source;
                if (s == null) return SKSize.Empty;
                SKSize natural;
                float aspect;
                try
                {
                    if (s.IsEmpty) return SKSize.Empty;   // a picture that could not be read takes no room
                    natural = s.NaturalSize;
                    aspect = s.AspectRatio;
                }
                catch (Exception) { return SKSize.Empty; }
                if (natural.Width > 0 && natural.Height > 0) return natural;
                if (!(aspect > 0) || float.IsInfinity(aspect)) aspect = 1;
                return new SKSize(DrawnHeight * aspect, DrawnHeight);
            }
        }

        /// <inheritdoc/>
        public ScottPlot.PixelSize DesiredSize
        {
            get
            {
                SKSize size = PictureSize;
                return new ScottPlot.PixelSize(size.Width, size.Height);
            }
        }

        float IKeepsAspectRatio.WantedAspectRatio
        {
            get
            {
                SKSize size = PictureSize;
                // with one side set, Fill too takes the other from the picture (as Avalonia's)
                return size.Width > 0 && size.Height > 0 ? size.Width / size.Height : 0;
            }
        }

        /// <summary>
        /// Where the picture goes in <paramref name="room"/>, as <see cref="Stretch"/> and <see cref="StretchDirection"/>
        /// say; it can go past the room (<see cref="Icons.Stretch.UniformToFill"/>, or a large picture not made smaller),
        /// which cuts it. Empty with no picture.
        /// </summary>
        public PixelRect PictureRect(PixelRect room)
        {
            SKSize own = PictureSize;
            if (own.Width <= 0 || own.Height <= 0 || room.Width <= 0 || room.Height <= 0) return new PixelRect(room.Left, room.Left, room.Top, room.Top);
            float sx = room.Width / own.Width, sy = room.Height / own.Height;
            switch (Stretch)
            {
                case Stretch.None: sx = sy = 1; break;
                case Stretch.Uniform: sx = sy = Math.Min(sx, sy); break;
                case Stretch.UniformToFill: sx = sy = Math.Max(sx, sy); break;
            }
            if (Stretch != Stretch.None)
            {
                if (StretchDirection == StretchDirection.UpOnly) { sx = Math.Max(1, sx); sy = Math.Max(1, sy); }
                else if (StretchDirection == StretchDirection.DownOnly) { sx = Math.Min(1, sx); sy = Math.Min(1, sy); }
            }
            float w = own.Width * sx, h = own.Height * sy;
            float left = (room.Left + room.Right - w) / 2, top = (room.Top + room.Bottom - h) / 2;
            return new PixelRect(left, left + w, top + h, top);
        }

        /// <inheritdoc/>
        public void Render(SKCanvas canvas, PixelRect rect, SkiaRenderOptions options)
        {
            IconSource s = Source;
            if (s == null || rect.Width <= 0 || rect.Height <= 0) return;
            bool dark = Figure != null && Figure.Theme != null && Figure.Theme.IsDark;
            var ink = dark ? new Color(224, 224, 224) : new Color(33, 33, 33);
            var room = new SKRect(rect.Left, rect.Top, rect.Right, rect.Bottom);
            try
            {
                if (Stretch == Stretch.None && s.NaturalSize.Width > 0)
                {
                    // at its own size, on whole pixels of the screen (the icon does that), cut at the room
                    s.Draw(canvas, room, ink, true, Stretch.None);
                    return;
                }
                PixelRect p = PictureRect(rect);
                var picture = new SKRect(p.Left, p.Top, p.Right, p.Bottom);
                bool cut = picture.Left < room.Left - 0.01f || picture.Top < room.Top - 0.01f || picture.Right > room.Right + 0.01f || picture.Bottom > room.Bottom + 0.01f;
                if (cut) { canvas.Save(); canvas.ClipRect(room); }
                s.Draw(canvas, picture, ink, true, Stretch.Fill);
                if (cut) canvas.Restore();
            }
            catch (Exception) { }   // a picture that cannot be drawn leaves the image empty, not the figure
        }
    }
}
