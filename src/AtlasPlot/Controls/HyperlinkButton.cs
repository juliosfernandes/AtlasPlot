using System;
using AtlasPlot.Interactivity;
using AtlasPlot.Skia;
using SkiaSharp;
using Color = ScottPlot.Color;
using PixelRect = ScottPlot.PixelRect;

namespace AtlasPlot.Controls
{
    /// <summary>
    /// A link, as Avalonia's HyperlinkButton: underlined text in the theme's <see cref="Theme.Link"/> color, a light fill under
    /// the mouse. A click (the mouse, a finger, Enter, Space, a screen reader) raises <see cref="Button.Click"/>, runs its
    /// <see cref="Button.Command"/>, and opens <see cref="NavigateUri"/> (then marks it <see cref="IsVisited"/>) in the browser or
    /// the mail program, as the control that shows the figure opens links (an Avalonia view: its launcher; a page: a new
    /// tab). Only an http, https or mailto address opens; any other only raises Click.
    /// </summary>
    public class HyperlinkButton : Button
    {
        /// <summary>A link with no text.</summary>
        public HyperlinkButton() : this("") { }

        /// <summary>A link showing <paramref name="text"/> that opens <paramref name="navigateUri"/> (null: only Click).</summary>
        public HyperlinkButton(string text, Uri navigateUri = null) : base(text)
        {
            WithTheme(() => Style = LinkStyle(false, null));
            this.navigateUri = navigateUri;
        }

        /// <summary>The address it opens: http, https or mailto (any other only raises Click); null: none.</summary>
        public Uri NavigateUri { get { return navigateUri; } set { SetProperty(ref navigateUri, value); } }
        private Uri navigateUri;

        /// <summary>True once its address was opened (or set from code): drawn in the color of a link already visited.</summary>
        public bool IsVisited { get { return isVisited; } set { SetProperty(ref isVisited, value); } }
        private bool isVisited;

        /// <summary>True for an address a link opens by itself: an absolute http, https or mailto address.</summary>
        public static bool Opens(Uri uri)
        {
            if (uri == null || !uri.IsAbsoluteUri) return false;
            string scheme = uri.Scheme;
            return scheme == Uri.UriSchemeHttp || scheme == Uri.UriSchemeHttps || scheme == Uri.UriSchemeMailto;
        }

        /// <inheritdoc/>
        protected override void OnClick()
        {
            base.OnClick();
            // visited once opened, as in Avalonia: an address it does not open leaves it as it was
            if (Opens(navigateUri) && Figure != null && Figure.LaunchUri(navigateUri)) IsVisited = true;
        }

        /// <summary>The look of a link: no fill or border, a light fill under the mouse, text in <paramref name="link"/> (null: the default blue).</summary>
        internal static ControlStyle LinkStyle(bool dark, Color? link)
        {
            Color c = link ?? DefaultLink(dark);
            Color clear = new Color(0, 0, 0, 0);
            return new ControlStyle
            {
                FillColor = clear, HoverFillColor = dark ? new Color(255, 255, 255, 15) : new Color(0, 0, 0, 10),
                PressedFillColor = dark ? new Color(255, 255, 255, 10) : new Color(0, 0, 0, 6), DisabledFillColor = clear,
                TextColor = c, DisabledTextColor = dark ? new Color(92, 92, 92) : new Color(189, 189, 189),
                BorderColor = clear, HoverBorderColor = clear, BorderWidth = 0, FieldLineColor = clear,
                PaddingX = 6, PaddingY = 4,
            };
        }

        /// <summary>The blue of links of the presets (Fluent's accent text).</summary>
        internal static Color DefaultLink(bool dark) { return dark ? new Color(96, 205, 255) : new Color(0, 95, 184); }

        /// <summary>A link already visited: the color of the link toward purple.</summary>
        internal static Color VisitedColor(Color link, bool dark)
        {
            Color purple = dark ? new Color(204, 153, 255) : new Color(110, 40, 140);
            return new Color((byte)((link.R + purple.R) / 2), (byte)((link.G + purple.G) / 2), (byte)((link.B + purple.B) / 2), link.A);
        }

        /// <inheritdoc/>
        public override void Render(SKCanvas canvas, PixelRect rect, SkiaRenderOptions options)
        {
            ControlStyle style = Style;
            bool dark = Figure != null && Figure.Theme != null && Figure.Theme.IsDark;
            if (isVisited)
            {
                style = style.Clone();
                style.TextColor = VisitedColor(style.TextColor, dark);
            }
            ControlState state = ControlPainter.StateOf(IsEnabled, IsPressed, IsPointerOver && !options.Vector);
            string text = ShownContent;
            Icons.IconSource icon = ShownIcon;
            ControlPainter.Draw(canvas, rect, style, state, text, icon, IconSize, IconPlacement);
            if (string.IsNullOrEmpty(text)) return;
            // the line under the text, where the painter put it
            using (SKPaint paint = ControlPainter.Text(style.FontName, style.FontSize, style.Bold, IsEnabled ? style.TextColor : style.DisabledTextColor))
            {
                float tw = paint.MeasureText(text);
                SKFontMetrics m = paint.FontMetrics;
                float th = m.Descent - m.Ascent;
                float mid = (rect.Left + rect.Right) / 2, midY = (rect.Top + rect.Bottom) / 2, tx = mid, tcy = midY;
                if (icon != null && IconSize > 0)
                {
                    float iw = IconSize * (icon.AspectRatio > 0 ? icon.AspectRatio : 1), gap = Math.Max(4, style.FontSize * 0.4f);
                    if (IconPlacement == Icons.IconPlacement.Left) tx = mid - (iw + gap + tw) / 2 + iw + gap + tw / 2;
                    else if (IconPlacement == Icons.IconPlacement.Right) tx = mid - (iw + gap + tw) / 2 + tw / 2;
                    else if (IconPlacement == Icons.IconPlacement.Top) tcy = midY - (IconSize + gap + th) / 2 + IconSize + gap + th / 2;
                    else tcy = midY - (IconSize + gap + th) / 2 + th / 2;
                }
                float baseline = tcy - (m.Ascent + m.Descent) / 2;
                float y = (float)Math.Round(baseline + Math.Max(1.5f, m.Descent * 0.45f)) + 0.5f;
                float left = Math.Max(rect.Left + 1, tx - tw / 2), right = Math.Min(rect.Right - 1, tx + tw / 2);
                using (SKPaint line = ControlPainter.Stroke(IsEnabled ? style.TextColor : style.DisabledTextColor, 1))
                    canvas.DrawLine(left, y, right, y, line);
            }
        }
    }
}
