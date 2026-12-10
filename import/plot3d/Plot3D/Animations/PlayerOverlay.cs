using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Plot3D.Rendering;

namespace Plot3D.Animations
{
    /// <summary>Parts of the player's control bar (see <see cref="PlayerOverlay.ElementAt"/>).</summary>
    public enum PlayerElement
    {
        None,
        Scene,
        Progress,
        Play,
        Back,
        Forward,
        Loop,
        Speed,
        Export,
        Fullscreen,
    }

    /// <summary>
    /// A video-player control bar drawn over the scene, like YouTube's: progress bar with markers, play/pause,
    /// back/forward, loop, time, speed, export and fullscreen. It is a plottable drawn last in screen pixels, so it
    /// works in every backend and needs no window controls over the OpenGL surface. While playing it hides after
    /// <see cref="AutoHideSeconds"/> without mouse movement; while paused it stays. <see cref="PlayerInputResponse"/>
    /// turns clicks and keys into player commands. Hide it (IsVisible = false) while exporting frames. Add it to
    /// <see cref="Plot.Overlays"/>, the screen layer drawn over everything.
    /// </summary>
    public class PlayerOverlay : IPlottable3D, IRenderLast
    {
        private DateTime lastActivity = DateTime.MinValue;
        private DateTime flashStart = DateTime.MinValue;
        private bool flashPlay;
        private bool lastDrawnVisible;
        private PixelSize lastSize;

        public PlayerOverlay(AnimationPlayer player)
        {
            Player = player ?? throw new ArgumentNullException(nameof(player));
        }

        public AnimationPlayer Player { get; }

        public bool IsVisible { get; set; } = true;
        public IAxes3D Axes { get; set; } = new Axes3D();
        public IEnumerable<LegendItem> LegendItems { get { return Enumerable.Empty<LegendItem>(); } }
        public AxisLimits3D GetAxisLimits() { return AxisLimits3D.NoLimits; }
        public void Render(RenderPack rp) { }

        /// <summary>Seconds without mouse movement before the bar hides while playing (default 2.5).</summary>
        public double AutoHideSeconds { get; set; } = 2.5;

        /// <summary>Color of the played part of the progress bar and of the scrubber (default YouTube red).</summary>
        public Color AccentColor { get; set; } = new Color(255, 0, 0);

        /// <summary>Speeds the speed button cycles through.</summary>
        public double[] Speeds { get; set; } = { 0.25, 0.5, 1, 1.5, 2 };

        /// <summary>Shows the export button (it raises <see cref="ExportRequested"/>).</summary>
        public bool ShowExport { get; set; } = true;

        /// <summary>Shows the fullscreen button (it raises <see cref="FullscreenRequested"/>).</summary>
        public bool ShowFullscreen { get; set; } = true;

        /// <summary>Shown instead of the time while a long task runs (an export: "Exporting… 43%"). Null: the time.</summary>
        public string Status { get; set; }

        /// <summary>Raised by the export button.</summary>
        public event EventHandler ExportRequested;

        /// <summary>Raised by the fullscreen button, F, or Escape while <see cref="IsFullscreen"/>.</summary>
        public event EventHandler FullscreenRequested;

        /// <summary>Set by the host so the button shows the right icon and Escape leaves fullscreen.</summary>
        public bool IsFullscreen { get; set; }

        /// <summary>Element under the mouse (the host may show a hand cursor over buttons).</summary>
        public PlayerElement Hover { get; internal set; }

        /// <summary>Mouse position while over the progress bar, for the time tooltip.</summary>
        internal float HoverX { get; set; }

        internal bool MouseInside { get; set; }

        /// <summary>True while the user drags the scrubber.</summary>
        public bool IsScrubbing { get; internal set; }

        /// <summary>True when the bar is shown (paused, scrubbing, or the mouse moved recently).</summary>
        public bool IsBarShown
        {
            get
            {
                if (!IsVisible) return false;
                if (!Player.IsPlaying || IsScrubbing || Status != null) return true;
                return MouseInside && (DateTime.UtcNow - lastActivity).TotalSeconds < AutoHideSeconds;
            }
        }

        /// <summary>
        /// True when the overlay looks different from the last frame drawn (the bar appeared or hid, the play/pause
        /// flash is fading). The host polls it with <see cref="AnimationPlayer.Update"/>.
        /// </summary>
        public bool NeedsRedraw()
        {
            return IsBarShown != lastDrawnVisible || FlashAlpha() > 0;
        }

        /// <summary>Records mouse movement (shows the bar).</summary>
        public void NoteActivity()
        {
            lastActivity = DateTime.UtcNow;
        }

        /// <summary>Shows the big play or pause symbol in the middle for a moment.</summary>
        public void Flash(bool play)
        {
            flashPlay = play;
            flashStart = DateTime.UtcNow;
        }

        internal void RaiseExport() { ExportRequested?.Invoke(this, EventArgs.Empty); }

        internal void RaiseFullscreen() { FullscreenRequested?.Invoke(this, EventArgs.Empty); }

        #region Layout

        private const float BarHeight = 48, ButtonSize = 36, ProgressMargin = 12;

        private float ProgressY { get { return lastSize.Height - BarHeight + 2; } }
        private float RowY { get { return lastSize.Height - BarHeight / 2 + 6; } }
        private float ProgressLeft { get { return ProgressMargin; } }
        private float ProgressRight { get { return lastSize.Width - ProgressMargin; } }

        /// <summary>Buttons in order, with their left edge.</summary>
        private IEnumerable<KeyValuePair<PlayerElement, float>> Buttons()
        {
            float x = 8;
            foreach (var e in new[] { PlayerElement.Play, PlayerElement.Back, PlayerElement.Forward, PlayerElement.Loop })
            {
                yield return new KeyValuePair<PlayerElement, float>(e, x);
                x += ButtonSize;
            }
            float r = lastSize.Width - 8 - ButtonSize;
            if (ShowFullscreen) { yield return new KeyValuePair<PlayerElement, float>(PlayerElement.Fullscreen, r); r -= ButtonSize; }
            if (ShowExport) { yield return new KeyValuePair<PlayerElement, float>(PlayerElement.Export, r); r -= ButtonSize; }
            yield return new KeyValuePair<PlayerElement, float>(PlayerElement.Speed, r - 8);
        }

        private float TimeTextX { get { return 8 + 4 * ButtonSize + 8; } }

        /// <summary>The element at a pixel (as of the last frame drawn).</summary>
        public PlayerElement ElementAt(Pixel p)
        {
            if (lastSize.Width <= 0 || p.Y < 0 || p.X < 0 || p.X > lastSize.Width || p.Y > lastSize.Height) return PlayerElement.None;
            if (!IsBarShown || p.Y < lastSize.Height - BarHeight - 8) return PlayerElement.Scene;
            if (Math.Abs(p.Y - ProgressY) <= 7 && p.X >= ProgressLeft - 4 && p.X <= ProgressRight + 4) return PlayerElement.Progress;
            if (Math.Abs(p.Y - RowY) <= ButtonSize / 2)
                foreach (var b in Buttons())
                    if (p.X >= b.Value && p.X <= b.Value + (b.Key == PlayerElement.Speed ? ButtonSize + 8 : ButtonSize)) return b.Key;
            return PlayerElement.None;   // on the bar, between buttons: not the scene
        }

        /// <summary>Time in seconds under a pixel of the progress bar.</summary>
        public double TimeAt(float x)
        {
            double f = (x - ProgressLeft) / Math.Max(1, ProgressRight - ProgressLeft);
            return Math.Max(0, Math.Min(1, f)) * Player.Duration;
        }

        private float XAt(double time)
        {
            double d = Player.Duration;
            double f = d > 0 ? time / d : 0;
            return ProgressLeft + (float)(Math.Max(0, Math.Min(1, f)) * (ProgressRight - ProgressLeft));
        }

        #endregion

        #region Drawing

        public void RenderLast(RenderPack rp)
        {
            lastSize = rp.Size;
            bool shown = IsBarShown;
            lastDrawnVisible = shown;
            if (!IsVisible) return;

            var px = PrimitiveRenderer.PixelProjection(rp.Size);
            DrawFlash(rp, px);
            if (!shown) return;

            float w = rp.Size.Width, h = rp.Size.Height;

            // dark gradient behind the bar, so white icons read on any scene
            const int bands = 32;
            float top = h - BarHeight - 60;
            for (int i = 0; i < bands; i++)
            {
                float y0 = top + (h - top) * i / bands, y1 = top + (h - top) * (i + 1) / bands;
                double f = (i + 0.5) / bands;
                Fill(rp, px, 0, y0, w, y1, new Color(0, 0, 0, (byte)(170 * f * f)));
            }

            DrawProgress(rp, px);
            foreach (var b in Buttons()) DrawButton(rp, px, b.Key, b.Value);

            string text = Status ?? (FormatTime(Player.Time) + " / " + FormatTime(Player.Duration));
            AnimationMarker marker = Status == null ? Player.Animation.MarkerAt(Player.Time) : null;
            if (marker != null && marker.Label.Length > 0) text += "  •  " + marker.Label;
            rp.DrawText(text, new Pixel(TimeTextX, RowY), 13, Colors.White, Alignment.MiddleLeft);
        }

        private void DrawProgress(RenderPack rp, Matrix4x4 px)
        {
            bool active = Hover == PlayerElement.Progress || IsScrubbing;
            float y = ProgressY, half = active ? 2.5f : 1.5f;
            float x0 = ProgressLeft, x1 = ProgressRight, xt = XAt(Player.Time);

            Fill(rp, px, x0, y - half, x1, y + half, new Color(0, 0, 0, 60));
            Fill(rp, px, x0, y - half, x1, y + half, new Color(255, 255, 255, 80));
            if (active) Fill(rp, px, x0, y - half, Math.Max(x0, Math.Min(x1, HoverX)), y + half, new Color(255, 255, 255, 110));
            Fill(rp, px, x0, y - half, xt, y + half, AccentColor);

            // markers: small gaps, like chapters
            foreach (var m in Player.Animation.Markers)
            {
                float xm = XAt(m.Time);
                if (xm > x0 + 2 && xm < x1 - 2) Fill(rp, px, xm - 1, y - half, xm + 1, y + half, new Color(0, 0, 0, 160));
            }

            if (active || !Player.IsPlaying) Circle(rp, px, xt, y, active ? 7f : 5.5f, AccentColor);

            if (active && !IsScrubbing)
            {
                double t = TimeAt(HoverX);
                string tip = FormatTime(t);
                AnimationMarker near = Player.Animation.Markers.FirstOrDefault(m => Math.Abs(XAt(m.Time) - HoverX) <= 6);
                if (near == null) near = Player.Animation.MarkerAt(t);
                if (near != null && near.Label.Length > 0) tip = near.Label + "\n" + tip;
                float tx = Math.Max(30, Math.Min(rp.Size.Width - 30, HoverX));
                PixelSize size = rp.Graphics.MeasureText(tip, 12);
                Plottables.TextBox.Draw(rp, tip, new Pixel(tx, y - 16), Alignment.LowerCenter, size, 12,
                    Colors.White, new Color(20, 20, 20, 220), null, 5);
            }
        }

        private void DrawButton(RenderPack rp, Matrix4x4 px, PlayerElement element, float left)
        {
            float cx = left + ButtonSize / 2, cy = RowY;
            bool hover = Hover == element;
            Color c = hover ? Colors.White : new Color(255, 255, 255, 225);
            switch (element)
            {
                case PlayerElement.Play:
                    if (Player.IsPlaying)
                    {
                        Fill(rp, px, cx - 7, cy - 8, cx - 2, cy + 8, c);
                        Fill(rp, px, cx + 2, cy - 8, cx + 7, cy + 8, c);
                    }
                    else Triangle(rp, px, cx - 6, cy - 9, cx + 9, cy, cx - 6, cy + 9, c);
                    break;
                case PlayerElement.Back:
                    Triangle(rp, px, cx, cy - 7, cx, cy + 7, cx - 8, cy, c);
                    Triangle(rp, px, cx + 8, cy - 7, cx + 8, cy + 7, cx, cy, c);
                    break;
                case PlayerElement.Forward:
                    Triangle(rp, px, cx - 8, cy - 7, cx - 8, cy + 7, cx, cy, c);
                    Triangle(rp, px, cx, cy - 7, cx, cy + 7, cx + 8, cy, c);
                    break;
                case PlayerElement.Loop:
                {
                    Color lc = Player.Loop ? AccentColor : c;
                    var style = new LineStyle { Color = lc, Width = 2f };
                    // a rounded loop: two arcs with arrow heads
                    Arc(rp, px, cx, cy, 7.5f, 200, 340, style);
                    Arc(rp, px, cx, cy, 7.5f, 20, 160, style);
                    Triangle(rp, px, cx + 4, cy - 10, cx + 10, cy - 5, cx + 3, cy - 3, lc);
                    Triangle(rp, px, cx - 4, cy + 10, cx - 10, cy + 5, cx - 3, cy + 3, lc);
                    break;
                }
                case PlayerElement.Speed:
                    rp.DrawText(FormatSpeed(Player.Speed), new Pixel(left + (ButtonSize + 8) / 2, cy), 13, c, Alignment.MiddleCenter);
                    break;
                case PlayerElement.Export:
                    Fill(rp, px, cx - 1.5f, cy - 9, cx + 1.5f, cy + 1, c);
                    Triangle(rp, px, cx - 6, cy - 1, cx + 6, cy - 1, cx, cy + 6, c);
                    Fill(rp, px, cx - 8, cy + 8, cx + 8, cy + 10, c);
                    break;
                case PlayerElement.Fullscreen:
                {
                    var style = new LineStyle { Color = c, Width = 2.5f };
                    float a = IsFullscreen ? 3 : 8, b = IsFullscreen ? 8 : 3;   // corners point in when fullscreen
                    for (int sx = -1; sx <= 1; sx += 2)
                        for (int sy = -1; sy <= 1; sy += 2)
                        {
                            rp.Primitives.Line(cx + sx * a, cy + sy * 8, 0, cx + sx * a, cy + sy * b, 0);
                            rp.Primitives.Line(cx + sx * 8, cy + sy * a, 0, cx + sx * b, cy + sy * a, 0);
                        }
                    rp.Primitives.DrawLines(rp, px, style, DepthMode.Disabled);
                    break;
                }
            }
        }

        private double FlashAlpha()
        {
            double age = (DateTime.UtcNow - flashStart).TotalSeconds;
            return age < 0.6 ? 1 - age / 0.6 : 0;
        }

        private void DrawFlash(RenderPack rp, Matrix4x4 px)
        {
            double a = FlashAlpha();
            if (a <= 0) return;
            float cx = rp.Size.Width / 2f, cy = rp.Size.Height / 2f;
            double grow = 1 + 0.3 * (1 - a);
            float r = (float)(34 * grow);
            Circle(rp, px, cx, cy, r, new Color(0, 0, 0, (byte)(140 * a)));
            var c = new Color(255, 255, 255, (byte)(255 * a));
            float s = (float)(13 * grow);
            if (flashPlay) Triangle(rp, px, cx - s * 0.7f, cy - s, cx + s, cy, cx - s * 0.7f, cy + s, c);
            else
            {
                Fill(rp, px, cx - s * 0.8f, cy - s, cx - s * 0.25f, cy + s, c);
                Fill(rp, px, cx + s * 0.25f, cy - s, cx + s * 0.8f, cy + s, c);
            }
        }

        private static void Fill(RenderPack rp, Matrix4x4 px, float x0, float y0, float x1, float y1, Color color)
        {
            if (x1 <= x0 || y1 <= y0) return;
            rp.Primitives.Rect(x0, y0, x1, y1);
            rp.Primitives.DrawTriangles(rp, px, color, DepthMode.Disabled);
        }

        private static void Triangle(RenderPack rp, Matrix4x4 px, float ax, float ay, float bx, float by, float cx, float cy, Color color)
        {
            rp.Primitives.Vertex(ax, ay, 0); rp.Primitives.Vertex(bx, by, 0); rp.Primitives.Vertex(cx, cy, 0);
            rp.Primitives.DrawTriangles(rp, px, color, DepthMode.Disabled);
        }

        private static void Circle(RenderPack rp, Matrix4x4 px, float cx, float cy, float r, Color color)
        {
            const int n = 24;
            for (int i = 0; i < n; i++)
            {
                double a0 = 2 * Math.PI * i / n, a1 = 2 * Math.PI * (i + 1) / n;
                rp.Primitives.Vertex(cx, cy, 0);
                rp.Primitives.Vertex(cx + r * Math.Cos(a0), cy + r * Math.Sin(a0), 0);
                rp.Primitives.Vertex(cx + r * Math.Cos(a1), cy + r * Math.Sin(a1), 0);
            }
            rp.Primitives.DrawTriangles(rp, px, color, DepthMode.Disabled);
        }

        private static void Arc(RenderPack rp, Matrix4x4 px, float cx, float cy, float r, double fromDeg, double toDeg, LineStyle style)
        {
            const int n = 10;
            for (int i = 0; i < n; i++)
            {
                double a0 = (fromDeg + (toDeg - fromDeg) * i / n) * Math.PI / 180, a1 = (fromDeg + (toDeg - fromDeg) * (i + 1) / n) * Math.PI / 180;
                rp.Primitives.Line(cx + r * Math.Cos(a0), cy + r * Math.Sin(a0), 0, cx + r * Math.Cos(a1), cy + r * Math.Sin(a1), 0);
            }
            rp.Primitives.DrawLines(rp, px, style, DepthMode.Disabled);
        }

        #endregion

        /// <summary>"1:05" or "1:02:03".</summary>
        public static string FormatTime(double seconds)
        {
            if (double.IsNaN(seconds) || seconds < 0) seconds = 0;
            int s = (int)Math.Floor(seconds + 1e-6);
            return s >= 3600 ? string.Format("{0}:{1:00}:{2:00}", s / 3600, s / 60 % 60, s % 60) : string.Format("{0}:{1:00}", s / 60, s % 60);
        }

        private static string FormatSpeed(double speed)
        {
            return (Math.Abs(speed - Math.Round(speed)) < 1e-9 ? ((int)Math.Round(speed)).ToString() : speed.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)) + "x";
        }
    }

}
