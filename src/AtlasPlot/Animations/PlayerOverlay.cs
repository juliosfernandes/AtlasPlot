using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AtlasPlot.Plot3D.Rendering;
using AtlasPlot.Interactivity;
using AtlasPlot.Interactivity.UserActions;
using AtlasPlot.Skia;
using SkiaSharp;
using Color = ScottPlot.Color;
using Colors = ScottPlot.Colors;
using Pixel = ScottPlot.Pixel;
using PixelRect = ScottPlot.PixelRect;
using PixelSize = ScottPlot.PixelSize;
using Alignment = ScottPlot.Alignment;
using LineStyle = ScottPlot.LineStyle;

namespace AtlasPlot.Animations
{
    /// <summary>Parts of the player's control bar (see <see cref="PlayerOverlay.ElementAt"/>).</summary>
    internal enum PlayerElement
    {
        /// <summary>Nothing.</summary>
        None,
        /// <summary>The scene, above the bar.</summary>
        Scene,
        /// <summary>The progress bar.</summary>
        Progress,
        /// <summary>The play / pause button.</summary>
        Play,
        /// <summary>The step back button.</summary>
        Back,
        /// <summary>The step forward button.</summary>
        Forward,
        /// <summary>The loop button.</summary>
        Loop,
        /// <summary>The speed button.</summary>
        Speed,
        /// <summary>The export button.</summary>
        Export,
        /// <summary>The full screen button.</summary>
        Fullscreen,

        /// <summary>The gear that opens the settings menu.</summary>
        Settings,

        /// <summary>Inside the open settings menu.</summary>
        Menu,
    }

    /// <summary>
    /// A video-player control bar over the whole figure, like YouTube's: progress bar with markers, play/pause,
    /// back/forward, loop, time, speed, export and fullscreen. It is a figure element: add it with
    /// <c>figure.Add(new PlayerOverlay(player))</c>. It takes the mouse and the player keys itself (space or K plays
    /// and pauses, J and L jump, the arrows step, Home and End go to the ends) and lets everything else through to the
    /// axes. While playing it hides after <see cref="AutoHideSeconds"/> without mouse movement; while paused it stays.
    /// <see cref="AnimationPlayer.Export"/> hides it while drawing the video's frames.
    /// </summary>
    public class PlayerOverlay : FigureElement, ISkiaRenderable, IInputElement
    {
        private DateTime lastActivity = DateTime.MinValue;
        private DateTime flashStart = DateTime.MinValue;
        private bool flashPlay;
        private bool lastDrawnVisible;
        private PixelSize lastSize;
        private readonly PlayerInput input;

        /// <summary>A control bar for <paramref name="player"/>, over the axes area of the figure.</summary>
        public PlayerOverlay(AnimationPlayer player)
        {
            Player = player ?? throw new ArgumentNullException(nameof(player));
            Placement = FigureRect.Full;
            IsExported = false;   // AnimationPlayer.Export draws it only when asked (includePlayerBar)
            input = new PlayerInput(this);
        }

        /// <summary>The player the bar controls.</summary>
        public AnimationPlayer Player { get; }

        /// <inheritdoc/>
        protected override int DefaultZOrder { get { return 900; } }

        /// <summary>A left click on the scene plays or pauses (default true; false leaves the click to the axes).</summary>
        public bool ClickToTogglePlay { get { return clickToTogglePlay; } set { SetProperty(ref clickToTogglePlay, value); } }
        private bool clickToTogglePlay = true;

        /// <summary>Seconds moved by J and L (default 10).</summary>
        public double LongStep { get { return longStep; } set { SetProperty(ref longStep, value); } }
        private double longStep = 10;

        /// <summary>Seconds moved by the arrow keys and the back/forward buttons (default 5).</summary>
        public double ShortStep { get { return shortStep; } set { SetProperty(ref shortStep, value); } }
        private double shortStep = 5;

        /// <inheritdoc/>
        public void Render(SKCanvas canvas, PixelRect rect, SkiaRenderOptions options)
        {
            canvas.Save();
            canvas.Translate(rect.Left, rect.Top);
            RenderBar(new OverlayPainter(canvas, new PixelSize((int)Math.Round(rect.Width), (int)Math.Round(rect.Height))));
            canvas.Restore();
        }

        /// <inheritdoc/>
        InputResult IInputElement.Execute(UserInputProcessor processor, IUserAction action)
        {
            return input.Execute(UserAction.Offset(action, -LastRect.Left, -LastRect.Top), processor.Keys);
        }

        /// <summary>Seconds without mouse movement before the bar hides while playing (default 2.5).</summary>
        public double AutoHideSeconds { get { return autoHideSeconds; } set { SetProperty(ref autoHideSeconds, value); } }
        private double autoHideSeconds = 2.5;

        /// <summary>Color of the played part of the progress bar and of the scrubber (default YouTube red).</summary>
        public Color AccentColor { get { return accentColor; } set { SetProperty(ref accentColor, value); } }
        private Color accentColor = new Color(255, 0, 0);

        /// <summary>Speeds the speed button cycles through.</summary>
        public double[] Speeds { get { return speeds; } set { SetProperty(ref speeds, value); } }
        private double[] speeds = { 0.25, 0.5, 1, 1.5, 2 };

        /// <summary>Shows the export button (it raises <see cref="ExportRequested"/>).</summary>
        public bool ShowExport { get { return showExport; } set { SetProperty(ref showExport, value); } }
        private bool showExport = true;

        /// <summary>Shows the speed button (hide it when the speed is in the settings menu).</summary>
        public bool ShowSpeed { get { return showSpeed; } set { SetProperty(ref showSpeed, value); } }
        private bool showSpeed = true;

        /// <summary>Shows the loop button (hide it when loop is in the settings menu).</summary>
        public bool ShowLoop { get { return showLoop; } set { SetProperty(ref showLoop, value); } }
        private bool showLoop = true;

        /// <summary>
        /// Shows the gear button that opens <see cref="SettingsMenu"/>, like YouTube's settings (default false).
        /// </summary>
        public bool ShowSettings { get { return showSettings; } set { SetProperty(ref showSettings, value); } }
        private bool showSettings;

        /// <summary>
        /// Rows of the settings menu: <see cref="MenuAction"/> (button), <see cref="MenuToggle"/> (on/off),
        /// <see cref="MenuChoice"/> (options on a page of their own), <see cref="MenuSubmenu"/> (a page of rows) and
        /// <see cref="MenuSeparator"/>. <see cref="PlayerMenuItems"/> has ready-made speed, loop and export rows.
        /// </summary>
        public List<PlayerMenuItem> SettingsMenu { get; } = new List<PlayerMenuItem>();

        /// <summary>Shows the fullscreen button (it raises <see cref="FullscreenRequested"/>).</summary>
        public bool ShowFullscreen { get { return showFullscreen; } set { SetProperty(ref showFullscreen, value); } }
        private bool showFullscreen = true;

        /// <summary>Shown instead of the time while a long task runs (an export: "Exporting… 43%"). Null: the time.</summary>
        public string Status { get { return status; } set { SetProperty(ref status, value); } }
        private string status;

        /// <summary>Raised by the export button.</summary>
        public event EventHandler ExportRequested;

        /// <summary>Raised by the fullscreen button, F, or Escape while <see cref="IsFullscreen"/>.</summary>
        public event EventHandler FullscreenRequested;

        /// <summary>Set by the host so the button shows the right icon and Escape leaves fullscreen.</summary>
        public bool IsFullscreen { get; internal set; }

        /// <summary>Element under the mouse (the host may show a hand cursor over buttons).</summary>
        internal PlayerElement Hover { get; set; }

        /// <summary>Mouse position while over the progress bar, for the time tooltip.</summary>
        internal float HoverX { get; set; }

        internal bool MouseInside { get; set; }

        /// <summary>True while the user drags the scrubber.</summary>
        internal bool IsScrubbing { get; set; }

        /// <summary>True when the bar is shown (paused, scrubbing, or the mouse moved recently).</summary>
        internal bool IsBarShown
        {
            get
            {
                if (!IsVisible) return false;
                if (Player.ExportFrameTime.HasValue) return true;
                if (!Player.IsPlaying || IsScrubbing || Status != null || IsMenuOpen) return true;
                return MouseInside && (DateTime.UtcNow - lastActivity).TotalSeconds < AutoHideSeconds;
            }
        }

        /// <summary>
        /// True when the overlay looks different from the last frame drawn (the bar appeared or hid, the play/pause
        /// flash is fading). The host polls it with <see cref="AnimationPlayer.Update"/>.
        /// </summary>
        internal bool NeedsRedraw()
        {
            return IsBarShown != lastDrawnVisible || FlashAlpha() > 0;
        }

        /// <summary>Records mouse movement (shows the bar).</summary>
        internal void NoteActivity()
        {
            lastActivity = DateTime.UtcNow;
        }

        /// <summary>Shows the big play or pause symbol in the middle for a moment.</summary>
        internal void Flash(bool play)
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
                if (e == PlayerElement.Loop && !ShowLoop) continue;
                yield return new KeyValuePair<PlayerElement, float>(e, x);
                x += ButtonSize;
            }
            float r = lastSize.Width - 8 - ButtonSize;
            if (ShowFullscreen) { yield return new KeyValuePair<PlayerElement, float>(PlayerElement.Fullscreen, r); r -= ButtonSize; }
            if (ShowSettings) { yield return new KeyValuePair<PlayerElement, float>(PlayerElement.Settings, r); r -= ButtonSize; }
            if (ShowExport) { yield return new KeyValuePair<PlayerElement, float>(PlayerElement.Export, r); r -= ButtonSize; }
            if (ShowSpeed) yield return new KeyValuePair<PlayerElement, float>(PlayerElement.Speed, r - 8);
        }

        private float TimeTextX { get { return 8 + (ShowLoop ? 4 : 3) * ButtonSize + 8; } }

        /// <summary>The element at a pixel (as of the last frame drawn).</summary>
        internal PlayerElement ElementAt(Pixel p)
        {
            if (lastSize.Width <= 0 || p.Y < 0 || p.X < 0 || p.X > lastSize.Width || p.Y > lastSize.Height) return PlayerElement.None;
            if (IsMenuOpen && menuPanel.Width > 0 && p.X >= menuPanel.Left && p.X <= menuPanel.Right && p.Y >= menuPanel.Top && p.Y <= menuPanel.Bottom)
                return PlayerElement.Menu;
            if (!IsBarShown || p.Y < lastSize.Height - BarHeight - 8) return PlayerElement.Scene;
            if (Math.Abs(p.Y - ProgressY) <= 7 && p.X >= ProgressLeft - 4 && p.X <= ProgressRight + 4) return PlayerElement.Progress;
            if (Math.Abs(p.Y - RowY) <= ButtonSize / 2)
                foreach (var b in Buttons())
                    if (p.X >= b.Value && p.X <= b.Value + (b.Key == PlayerElement.Speed ? ButtonSize + 8 : ButtonSize)) return b.Key;
            return PlayerElement.None;   // on the bar, between buttons: not the scene
        }

        /// <summary>Time in seconds under a pixel of the progress bar.</summary>
        internal double TimeAt(float x)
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

        private void RenderBar(OverlayPainter rp)
        {
            lastSize = rp.Size;
            bool shown = IsBarShown;
            lastDrawnVisible = shown;
            if (!IsVisible) return;

            var px = Matrix4x4.Identity;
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

            string text = Status ?? (FormatTime(Player.ShownTime) + " / " + FormatTime(Player.Duration));
            AnimationMarker marker = Status == null ? Player.Animation.MarkerAt(Player.ShownTime) : null;
            if (marker != null && marker.Label.Length > 0) text += "  •  " + marker.Label;
            rp.DrawText(text, new Pixel(TimeTextX, RowY), 13, Colors.White, Alignment.MiddleLeft);

            if (IsMenuOpen) DrawMenu(rp, px);
            else menuPanel = new PixelRect();
        }

        private void DrawProgress(OverlayPainter rp, Matrix4x4 px)
        {
            bool active = Hover == PlayerElement.Progress || IsScrubbing;
            float y = ProgressY, half = active ? 2.5f : 1.5f;
            float x0 = ProgressLeft, x1 = ProgressRight, xt = XAt(Player.ShownTime);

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

            if (active || !Player.ShownPlaying) Circle(rp, px, xt, y, active ? 7f : 5.5f, AccentColor);

            if (active && !IsScrubbing)
            {
                double t = TimeAt(HoverX);
                string tip = FormatTime(t);
                AnimationMarker near = Player.Animation.Markers.FirstOrDefault(m => Math.Abs(XAt(m.Time) - HoverX) <= 6);
                if (near == null) near = Player.Animation.MarkerAt(t);
                if (near != null && near.Label.Length > 0) tip = near.Label + "\n" + tip;
                float tx = Math.Max(30, Math.Min(rp.Size.Width - 30, HoverX));
                PixelSize size = rp.Graphics.MeasureText(tip, 12);
                rp.TextBox(tip, new Pixel(tx, y - 16), Alignment.LowerCenter, size, 12,
                    Colors.White, new Color(20, 20, 20, 220), null, 5);
            }
        }

        private void DrawButton(OverlayPainter rp, Matrix4x4 px, PlayerElement element, float left)
        {
            float cx = left + ButtonSize / 2, cy = RowY;
            bool hover = Hover == element;
            Color c = hover ? Colors.White : new Color(255, 255, 255, 225);
            switch (element)
            {
                case PlayerElement.Play:
                    if (Player.ShownPlaying)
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
                case PlayerElement.Settings:
                {
                    // gear: a ring with eight teeth (turned a little while the menu is open)
                    double turn = IsMenuOpen ? Math.PI / 8 : 0;
                    for (int k = 0; k < 8; k++)
                    {
                        double a = turn + k * Math.PI / 4, da = 0.22;
                        float r0 = 6.5f, r1 = 10f;
                        float ax = cx + (float)(r0 * Math.Cos(a - da)), ay = cy + (float)(r0 * Math.Sin(a - da));
                        float bx = cx + (float)(r1 * Math.Cos(a - da * 0.7)), by = cy + (float)(r1 * Math.Sin(a - da * 0.7));
                        float qx = cx + (float)(r1 * Math.Cos(a + da * 0.7)), qy = cy + (float)(r1 * Math.Sin(a + da * 0.7));
                        float dx = cx + (float)(r0 * Math.Cos(a + da)), dy = cy + (float)(r0 * Math.Sin(a + da));
                        Triangle(rp, px, ax, ay, bx, by, qx, qy, c);
                        Triangle(rp, px, ax, ay, qx, qy, dx, dy, c);
                    }
                    Ring(rp, px, cx, cy, 3.2f, 7.2f, c);
                    break;
                }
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

        private void DrawFlash(OverlayPainter rp, Matrix4x4 px)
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

        private static void Fill(OverlayPainter rp, Matrix4x4 px, float x0, float y0, float x1, float y1, Color color)
        {
            if (x1 <= x0 || y1 <= y0) return;
            rp.Primitives.Rect(x0, y0, x1, y1);
            rp.Primitives.DrawTriangles(rp, px, color, DepthMode.Disabled);
        }

        private static void Triangle(OverlayPainter rp, Matrix4x4 px, float ax, float ay, float bx, float by, float cx, float cy, Color color)
        {
            rp.Primitives.Vertex(ax, ay, 0); rp.Primitives.Vertex(bx, by, 0); rp.Primitives.Vertex(cx, cy, 0);
            rp.Primitives.DrawTriangles(rp, px, color, DepthMode.Disabled);
        }

        private static void Circle(OverlayPainter rp, Matrix4x4 px, float cx, float cy, float r, Color color)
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

        private static void Ring(OverlayPainter rp, Matrix4x4 px, float cx, float cy, float r0, float r1, Color color)
        {
            const int n = 24;
            for (int i = 0; i < n; i++)
            {
                double a0 = 2 * Math.PI * i / n, a1 = 2 * Math.PI * (i + 1) / n;
                float x00 = cx + (float)(r0 * Math.Cos(a0)), y00 = cy + (float)(r0 * Math.Sin(a0));
                float x01 = cx + (float)(r0 * Math.Cos(a1)), y01 = cy + (float)(r0 * Math.Sin(a1));
                float x10 = cx + (float)(r1 * Math.Cos(a0)), y10 = cy + (float)(r1 * Math.Sin(a0));
                float x11 = cx + (float)(r1 * Math.Cos(a1)), y11 = cy + (float)(r1 * Math.Sin(a1));
                rp.Primitives.Vertex(x00, y00, 0); rp.Primitives.Vertex(x10, y10, 0); rp.Primitives.Vertex(x11, y11, 0);
                rp.Primitives.Vertex(x00, y00, 0); rp.Primitives.Vertex(x11, y11, 0); rp.Primitives.Vertex(x01, y01, 0);
            }
            rp.Primitives.DrawTriangles(rp, px, color, DepthMode.Disabled);
        }

        private static void Arc(OverlayPainter rp, Matrix4x4 px, float cx, float cy, float r, double fromDeg, double toDeg, LineStyle style)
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

        #region Settings menu

        /// <summary>One page of the menu: the root, a submenu or the options of a choice.</summary>
        private sealed class MenuPage
        {
            public string Title;                 // null for the root page
            public List<PlayerMenuItem> Items;   // rows of a submenu or the root
            public MenuChoice Choice;            // set for the options page of a choice
        }

        /// <summary>A clickable row as drawn on the last frame.</summary>
        private struct MenuRow
        {
            public PixelRect Rect;
            public int Index;        // item or option index; -1 for the back header
            public bool Enabled;
        }

        private readonly List<MenuPage> pages = new List<MenuPage>();
        private readonly List<MenuRow> rows = new List<MenuRow>();
        private PixelRect menuPanel;
        private float menuScroll;

        private const float MenuRowHeight = 36, MenuSeparatorHeight = 9, MenuFont = 14, MenuPad = 16;

        /// <summary>True while the settings menu is open.</summary>
        internal bool IsMenuOpen { get { return pages.Count > 0; } }

        /// <summary>Row under the mouse (index into the visible rows), or -1.</summary>
        internal int MenuHover { get; set; } = -1;

        /// <summary>Opens the settings menu on its first page.</summary>
        public void OpenSettings()
        {
            pages.Clear();
            pages.Add(new MenuPage { Items = SettingsMenu });
            menuScroll = 0;
            MenuHover = -1;
        }

        /// <summary>Closes the settings menu.</summary>
        public void CloseSettings()
        {
            pages.Clear();
            MenuHover = -1;
        }

        /// <summary>Goes back one page; closes the menu on the first page.</summary>
        internal void MenuBack()
        {
            if (pages.Count > 0) pages.RemoveAt(pages.Count - 1);
            menuScroll = 0;
            MenuHover = -1;
        }

        /// <summary>
        /// Where <paramref name="item"/> is drawn in the open menu (last frame), for automation and tests. False if the
        /// menu is closed or the item is not on the current page.
        /// </summary>
        internal bool TryGetMenuItemBounds(PlayerMenuItem item, out PixelRect bounds)
        {
            bounds = new PixelRect();
            if (!IsMenuOpen || pages[pages.Count - 1].Items == null) return false;
            List<PlayerMenuItem> items = pages[pages.Count - 1].Items;
            foreach (MenuRow row in rows)
                if (row.Index >= 0 && row.Index < items.Count && ReferenceEquals(items[row.Index], item)) { bounds = row.Rect; return true; }
            return false;
        }

        /// <summary>Where option <paramref name="index"/> is drawn while a choice's page is open (last frame).</summary>
        internal bool TryGetMenuOptionBounds(int index, out PixelRect bounds)
        {
            bounds = new PixelRect();
            if (!IsMenuOpen || pages[pages.Count - 1].Choice == null) return false;
            foreach (MenuRow row in rows)
                if (row.Index == index) { bounds = row.Rect; return true; }
            return false;
        }

        /// <summary>Index into the drawn rows at a pixel, or -1.</summary>
        internal int MenuRowAt(Pixel p)
        {
            for (int i = 0; i < rows.Count; i++)
            {
                PixelRect r = rows[i].Rect;
                if (p.X >= r.Left && p.X <= r.Right && p.Y >= r.Top && p.Y < r.Bottom) return i;
            }
            return -1;
        }

        internal int MenuRowCount { get { return rows.Count; } }

        /// <summary>Scrolls a menu taller than the screen (positive: down).</summary>
        internal void MenuScroll(float pixels)
        {
            menuScroll = Math.Max(0, menuScroll + pixels);   // clamped when drawing
        }

        /// <summary>Clicks a drawn row. Returns true if the menu should close.</summary>
        internal bool ActivateRow(int rowIndex)
        {
            if (rowIndex < 0 || rowIndex >= rows.Count || !IsMenuOpen) return false;
            MenuRow row = rows[rowIndex];
            if (!row.Enabled) return false;
            MenuPage page = pages[pages.Count - 1];
            if (row.Index < 0) { MenuBack(); return false; }

            if (page.Choice != null)
            {
                page.Choice.SelectedIndex = row.Index;
                MenuBack();   // back to the page with the choice, like YouTube
                return false;
            }

            PlayerMenuItem item = page.Items[row.Index];
            var action = item as MenuAction;
            if (action != null)
            {
                if (action.CloseMenu) CloseSettings();
                action.Click();
                return action.CloseMenu;
            }
            var toggle = item as MenuToggle;
            if (toggle != null) { toggle.Value = !toggle.Value; return false; }
            var choice = item as MenuChoice;
            if (choice != null)
            {
                pages.Add(new MenuPage { Title = choice.Text, Choice = choice });
                menuScroll = 0;
                MenuHover = -1;
                return false;
            }
            var submenu = item as MenuSubmenu;
            if (submenu != null)
            {
                pages.Add(new MenuPage { Title = submenu.Text, Items = submenu.Items });
                menuScroll = 0;
                MenuHover = -1;
            }
            return false;
        }

        private void DrawMenu(OverlayPainter rp, Matrix4x4 px)
        {
            MenuPage page = pages[pages.Count - 1];
            rows.Clear();

            // what the page shows: (label, value, kind) per row
            var labels = new List<string>();
            var values = new List<string>();
            var enabled = new List<bool>();
            var indices = new List<int>();
            var kinds = new List<PlayerMenuItem>();
            var checks = new List<bool>();
            if (page.Choice != null)
            {
                int selected = page.Choice.SelectedIndex;
                for (int i = 0; i < page.Choice.Options.Count; i++)
                {
                    labels.Add(page.Choice.Options[i]); values.Add(null); enabled.Add(page.Choice.IsEnabled);
                    indices.Add(i); kinds.Add(null); checks.Add(i == selected);
                }
            }
            else
            {
                for (int i = 0; i < page.Items.Count; i++)
                {
                    PlayerMenuItem item = page.Items[i];
                    if (!item.IsVisible) continue;
                    labels.Add(item.Text); values.Add(item.ValueText); enabled.Add(item.IsEnabled && !(item is MenuSeparator));
                    indices.Add(i); kinds.Add(item); checks.Add(false);
                }
            }

            // size: the widest row, within the screen
            float width = 220;
            bool header = page.Title != null;
            if (header) width = Math.Max(width, rp.Graphics.MeasureText(page.Title, MenuFont).Width + 2 * MenuPad + 24);
            for (int i = 0; i < labels.Count; i++)
            {
                float w = rp.Graphics.MeasureText(labels[i], MenuFont).Width + 2 * MenuPad + 30;
                if (values[i] != null) w += rp.Graphics.MeasureText(values[i], MenuFont).Width + 24;
                if (kinds[i] is MenuToggle) w += 44;
                width = Math.Max(width, w);
            }
            width = Math.Min(width, rp.Size.Width - 16);

            float content = (header ? MenuRowHeight + MenuSeparatorHeight : 0) + 12;
            for (int i = 0; i < labels.Count; i++) content += kinds[i] is MenuSeparator ? MenuSeparatorHeight : MenuRowHeight;
            float bottom = ProgressY - 14;
            float maxHeight = Math.Max(MenuRowHeight * 2, bottom - 8);
            float height = Math.Min(content, maxHeight);
            menuScroll = Math.Max(0, Math.Min(menuScroll, content - height));

            // anchored above the gear, like YouTube
            float gearRight = lastSize.Width - 8;
            foreach (var b in Buttons()) if (b.Key == PlayerElement.Settings) gearRight = b.Value + ButtonSize;
            float right = Math.Min(rp.Size.Width - 8, gearRight + 8);
            float left = Math.Max(8, right - width);
            float top = bottom - height;
            menuPanel = PrimitiveExtensions.Edges(left, top, right, bottom);

            Fill(rp, px, left, top, right, bottom, new Color(28, 28, 28, 235));

            float y = top + 6 - menuScroll;
            if (header)
            {
                AddRow(rp, px, PrimitiveExtensions.Edges(left, y, right, y + MenuRowHeight), -1, true, top, bottom);
                if (Visible(y, top, bottom))
                {
                    Chevron(rp, px, left + MenuPad + 4, y + MenuRowHeight / 2, -1, Colors.White);
                    rp.DrawText(page.Title, new Pixel(left + MenuPad + 18, y + MenuRowHeight / 2), MenuFont, Colors.White, Alignment.MiddleLeft);
                }
                y += MenuRowHeight;
                if (Visible(y, top, bottom)) Fill(rp, px, left, y + 4, right, y + 5, new Color(255, 255, 255, 50));
                y += MenuSeparatorHeight;
            }

            for (int i = 0; i < labels.Count; i++)
            {
                PlayerMenuItem kind = kinds[i];
                if (kind is MenuSeparator)
                {
                    if (Visible(y, top, bottom)) Fill(rp, px, left + 8, y + 4, right - 8, y + 5, new Color(255, 255, 255, 50));
                    y += MenuSeparatorHeight;
                    continue;
                }

                AddRow(rp, px, PrimitiveExtensions.Edges(left, y, right, y + MenuRowHeight), indices[i], enabled[i], top, bottom);
                if (Visible(y, top, bottom))
                {
                    var c = enabled[i] ? Colors.White : new Color(255, 255, 255, 90);
                    float cy = y + MenuRowHeight / 2;
                    float textLeft = left + MenuPad;
                    if (page.Choice != null)
                    {
                        if (checks[i]) Check(rp, px, left + MenuPad + 5, cy, c);
                        textLeft += 22;
                    }
                    rp.DrawText(labels[i], new Pixel(textLeft, cy), MenuFont, c, Alignment.MiddleLeft);

                    float valueRight = right - MenuPad;
                    var toggle = kind as MenuToggle;
                    if (toggle != null) Switch(rp, px, valueRight - 32, cy, toggle.Value, enabled[i]);
                    else
                    {
                        if (kind != null && kind.OpensPage)
                        {
                            Chevron(rp, px, valueRight - 3, cy, 1, c);
                            valueRight -= 16;
                        }
                        if (values[i] != null)
                            rp.DrawText(values[i], new Pixel(valueRight, cy), MenuFont, enabled[i] ? new Color(255, 255, 255, 190) : c, Alignment.MiddleRight);
                    }
                }
                y += MenuRowHeight;
            }

            // scroll hints
            if (menuScroll > 0) Fill(rp, px, left, top, right, top + 2, new Color(255, 255, 255, 80));
            if (menuScroll < content - height - 0.5f) Fill(rp, px, left, bottom - 2, right, bottom, new Color(255, 255, 255, 80));
        }

        private static bool Visible(float y, float top, float bottom)
        {
            return y >= top - 0.5f && y + MenuRowHeight <= bottom + 0.5f;
        }

        private void AddRow(OverlayPainter rp, Matrix4x4 px, PixelRect rect, int index, bool enabled, float top, float bottom)
        {
            if (!Visible(rect.Top, top, bottom)) return;
            if (rows.Count == MenuHover && enabled) Fill(rp, px, rect.Left, rect.Top, rect.Right, rect.Bottom, new Color(255, 255, 255, 32));
            rows.Add(new MenuRow { Rect = rect, Index = index, Enabled = enabled });
        }

        private void Switch(OverlayPainter rp, Matrix4x4 px, float x, float cy, bool on, bool enabled)
        {
            byte a = enabled ? (byte)255 : (byte)110;
            Color track = on ? new Color(AccentColor.R, AccentColor.G, AccentColor.B, a) : new Color(110, 110, 110, a);
            Fill(rp, px, x + 6, cy - 6, x + 26, cy + 6, track);
            Circle(rp, px, x + 6, cy, 6, track);
            Circle(rp, px, x + 26, cy, 6, track);
            Circle(rp, px, on ? x + 26 : x + 6, cy, 8, new Color(255, 255, 255, a));
        }

        private static void Chevron(OverlayPainter rp, Matrix4x4 px, float x, float cy, int direction, Color color)
        {
            var style = new LineStyle { Color = color, Width = 2f };
            rp.Primitives.Line(x - 3 * direction, cy - 5, 0, x + 2 * direction, cy, 0);
            rp.Primitives.Line(x + 2 * direction, cy, 0, x - 3 * direction, cy + 5, 0);
            rp.Primitives.DrawLines(rp, px, style, DepthMode.Disabled);
        }

        private static void Check(OverlayPainter rp, Matrix4x4 px, float x, float cy, Color color)
        {
            var style = new LineStyle { Color = color, Width = 2.2f };
            rp.Primitives.Line(x - 5, cy, 0, x - 1, cy + 4, 0);
            rp.Primitives.Line(x - 1, cy + 4, 0, x + 6, cy - 5, 0);
            rp.Primitives.DrawLines(rp, px, style, DepthMode.Disabled);
        }

        #endregion

        /// <summary>"1:05" or "1:02:03".</summary>
        internal static string FormatTime(double seconds)
        {
            if (double.IsNaN(seconds) || seconds < 0) seconds = 0;
            int s = (int)Math.Floor(seconds + 1e-6);
            return s >= 3600 ? string.Format("{0}:{1:00}:{2:00}", s / 3600, s / 60 % 60, s % 60) : string.Format("{0}:{1:00}", s / 60, s % 60);
        }

        internal static string FormatSpeed(double speed)
        {
            return (Math.Abs(speed - Math.Round(speed)) < 1e-9 ? ((int)Math.Round(speed)).ToString() : speed.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)) + "x";
        }
    }

}
