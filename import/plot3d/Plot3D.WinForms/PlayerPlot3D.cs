using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using Plot3D.Animations;
using P3 = Plot3D;

namespace Plot3D.WinForms
{
    /// <summary>
    /// A <see cref="ControlPlot3D"/> with a video-player control bar drawn over the scene, like YouTube's: play,
    /// pause, scrub, back/forward, loop, speed, export to GIF or video, and fullscreen. Pan, rotate and zoom keep
    /// working while it plays. Give it an <see cref="Animation"/> with <see cref="Load"/>.
    /// </summary>
    [ToolboxItem(true)]
    public class PlayerPlot3D : UserControl
    {
        private readonly ControlPlot3D plotControl;
        private readonly Timer timer = new Timer { Interval = 15 };
        private PlayerInputResponse input;

        // export in progress
        private VideoWriter writer;
        private int exportFrame, exportFrames, exportWidth, exportHeight;
        private double exportFps, exportSpeed, resumeTime;
        private string exportPath;
        private bool resumePlaying;

        // fullscreen
        private Form fullscreenForm;
        private Control homeParent;
        private int homeIndex;
        private DockStyle homeDock;
        private Rectangle homeBounds;

        public PlayerPlot3D()
        {
            plotControl = new ControlPlot3D { Dock = DockStyle.Fill };
            Controls.Add(plotControl);
            timer.Tick += (s, e) => OnTick();
        }

        /// <summary>The plot control inside (its Plot, UserInputProcessor, CaptureFrame...).</summary>
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public ControlPlot3D PlotControl { get { return plotControl; } }

        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public P3.Plot Plot { get { return plotControl.Plot; } }

        /// <summary>The player (null until <see cref="Load"/>).</summary>
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public AnimationPlayer Player { get; private set; }

        /// <summary>The control bar (null until <see cref="Load"/>).</summary>
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public PlayerOverlay Overlay { get; private set; }

        /// <summary>
        /// Path of ffmpeg. MP4 does not need it on Windows (Media Foundation is used, see <see cref="VideoEncoder"/>);
        /// MOV does. Null uses "ffmpeg" from the PATH.
        /// </summary>
        [DefaultValue(null)]
        public string FfmpegPath { get; set; }

        /// <summary>
        /// Encoder for MP4 exports. Auto (default): Windows Media Foundation, built into Windows, unless
        /// <see cref="FfmpegPath"/> is set; ffmpeg if Media Foundation cannot start.
        /// </summary>
        [DefaultValue(VideoEncoder.Auto)]
        public VideoEncoder VideoEncoder { get; set; } = VideoEncoder.Auto;

        /// <summary>Size of exported frames; 0 uses the control's size.</summary>
        [DefaultValue(0)]
        public int ExportWidth { get; set; }

        /// <summary>Size of exported frames; 0 uses the control's size.</summary>
        [DefaultValue(0)]
        public int ExportHeight { get; set; }

        /// <summary>
        /// Exports at the speed selected in the player (default true): at 4x, a 20 s animation becomes a 5 s file
        /// with a quarter of the frames. False: always real time.
        /// </summary>
        [DefaultValue(true)]
        public bool ExportAtPlaybackSpeed { get; set; } = true;

        /// <summary>
        /// Frames per second of GIF exports (default 15). GIFs grow with every frame and their delays are counted in
        /// hundredths of a second, so 10-15 fps is the usual choice; videos use the player's FrameRate.
        /// </summary>
        [DefaultValue(15.0)]
        public double GifFrameRate { get; set; } = 15;

        /// <summary>True while an export runs.</summary>
        [Browsable(false)]
        public bool IsExporting { get { return writer != null; } }

        /// <summary>Raised when an export ends; the argument's Error is null on success.</summary>
        public event EventHandler<AsyncCompletedEventArgs> ExportCompleted;

        /// <summary>
        /// Shows <paramref name="animation"/> on the current plot, paused at the start. Build the scene in
        /// <see cref="Plot"/> first; the control bar is added on top.
        /// </summary>
        public void Load(Animation animation)
        {
            if (animation == null) throw new ArgumentNullException(nameof(animation));
            P3.Plot plot = Plot;
            if (Player == null || Player.Plot != plot)
            {
                Player = new AnimationPlayer(plot, animation);
                Overlay = new PlayerOverlay(Player);
                Overlay.ExportRequested += (s, e) => ExportWithDialog();
                Overlay.FullscreenRequested += (s, e) => ToggleFullscreen();
                Player.PlayStateChanged += (s, e) => timer.Enabled = true;
                input = new PlayerInputResponse(Overlay);
            }
            else Player.Load(animation);

            lock (plot.Sync)
            {
                if (!plot.Overlays.Contains(Overlay)) plot.Overlays.Add(Overlay);   // over everything, apart from the data
            }
            var responses = plotControl.UserInputProcessor.UserActionResponses;
            responses.Remove(input);
            responses.Insert(0, input);

            Player.Seek(0);
            timer.Start();
            plotControl.Refresh();
        }

        public void Play() { Player?.Play(); }

        public void Pause() { Player?.Pause(); }

        private void OnTick()
        {
            if (Player == null) return;
            if (writer != null)
            {
                ExportStep();
                return;
            }
            bool redraw = Player.Update();
            redraw |= Overlay.NeedsRedraw();
            if (redraw) plotControl.Refresh();

            PlayerElement hover = Overlay.Hover;
            Cursor cursor = hover != PlayerElement.None && hover != PlayerElement.Scene ? Cursors.Hand : Cursors.Default;
            if (plotControl.Cursor != cursor) plotControl.Cursor = cursor;
        }

        #region Export

        /// <summary>Asks for a file (MP4, GIF or MOV) and exports the whole animation to it.</summary>
        public void ExportWithDialog()
        {
            if (Player == null || IsExporting) return;
            Player.Pause();
            using (var dialog = new SaveFileDialog
            {
                Filter = "MP4 video (*.mp4)|*.mp4|Animated GIF (*.gif)|*.gif|QuickTime video (*.mov)|*.mov",
                FileName = "animation.mp4",
                Title = "Export animation",
            })
            {
                if (dialog.ShowDialog(FindForm()) != DialogResult.OK) return;
                Export(dialog.FileName);
            }
        }

        /// <summary>
        /// Exports the whole animation to <paramref name="path"/> (.gif and, on Windows, .mp4 need nothing installed;
        /// .mov/.webm need ffmpeg). Frames are
        /// rendered offscreen at <see cref="ExportWidth"/> × <see cref="ExportHeight"/> (the control's size by
        /// default) and <paramref name="fps"/> (<see cref="GifFrameRate"/> for GIFs, the player's FrameRate for videos,
        /// by default), at the player's speed (<see cref="ExportAtPlaybackSpeed"/>), without the control bar. The export
        /// runs in steps on the UI thread, with progress on the bar; <see cref="ExportCompleted"/> reports the end.
        /// </summary>
        public void Export(string path, double fps = 0)
        {
            if (Player == null) throw new InvalidOperationException("Load an animation first.");
            if (IsExporting) throw new InvalidOperationException("An export is already running.");
            exportWidth = ExportWidth > 0 ? ExportWidth : plotControl.ClientSize.Width;
            exportHeight = ExportHeight > 0 ? ExportHeight : plotControl.ClientSize.Height;
            VideoWriter.FrameSize(path, ref exportWidth, ref exportHeight);
            bool gif = System.IO.Path.GetExtension(path).Equals(".gif", StringComparison.OrdinalIgnoreCase);
            exportFps = fps > 0 ? fps : gif ? GifFrameRate : Player.FrameRate;
            exportSpeed = ExportAtPlaybackSpeed ? Player.Speed : 1;
            // the file lasts Duration / speed; each frame advances the animation by speed / fps
            exportFrames = Math.Max(1, (int)Math.Ceiling(Player.Duration / exportSpeed * exportFps) + 1);
            exportFrame = 0;
            exportPath = path;
            resumePlaying = Player.IsPlaying;
            resumeTime = Player.Time;
            Player.Pause();
            try
            {
                writer = VideoWriter.Create(path, exportWidth, exportHeight, exportFps, FfmpegPath, VideoEncoder);
            }
            catch (Exception ex)
            {
                FinishExport(ex);
                return;
            }
            Overlay.Status = "Exporting… 0%";
            timer.Start();
        }

        private void ExportStep()
        {
            var watch = Stopwatch.StartNew();
            try
            {
                while (exportFrame < exportFrames && watch.ElapsedMilliseconds < 40)
                {
                    Player.ApplyAt(ExportTime(exportFrame));
                    Overlay.IsVisible = false;
                    byte[] rgba;
                    try { rgba = plotControl.CaptureFrame(exportWidth, exportHeight); }
                    finally { Overlay.IsVisible = true; }
                    writer.AddFrame(rgba);
                    exportFrame++;
                }
            }
            catch (Exception ex)
            {
                FinishExport(ex);
                return;
            }

            if (exportFrame >= exportFrames) FinishExport(null);
            else
            {
                Overlay.Status = string.Format("Exporting… {0}%", 100 * exportFrame / exportFrames);
                Player.ApplyAt(ExportTime(exportFrame));   // show where the export is
                plotControl.Refresh();
            }
        }

        /// <summary>Animation time of an exported frame (the last frame lands exactly on the end).</summary>
        private double ExportTime(int frame)
        {
            return Math.Min(Player.Duration, frame * exportSpeed / exportFps);
        }

        private void FinishExport(Exception error)
        {
            if (writer != null)
            {
                try { writer.Dispose(); }
                catch (Exception ex) { if (error == null) error = ex; }
                writer = null;
            }
            Overlay.Status = null;
            Overlay.IsVisible = true;
            Player.Seek(resumeTime);
            if (resumePlaying) Player.Play();
            plotControl.Refresh();

            var handler = ExportCompleted;
            if (handler != null) handler(this, new AsyncCompletedEventArgs(error, false, exportPath));
            else if (error != null)
                MessageBox.Show(FindForm(), "The export failed:\n" + error.Message, "Export", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        #endregion

        #region Fullscreen

        /// <summary>True while the player fills the screen.</summary>
        [Browsable(false)]
        public bool IsFullscreen { get { return fullscreenForm != null; } }

        /// <summary>Fills the screen with the player, or returns it to its place (F, Escape, or the button).</summary>
        public void ToggleFullscreen()
        {
            if (fullscreenForm == null) EnterFullscreen(); else ExitFullscreen();
        }

        private void EnterFullscreen()
        {
            if (Parent == null) return;
            homeParent = Parent;
            homeIndex = Parent.Controls.GetChildIndex(this);
            homeDock = Dock;
            homeBounds = Bounds;
            Form owner = FindForm();

            fullscreenForm = new Form
            {
                FormBorderStyle = FormBorderStyle.None,
                StartPosition = FormStartPosition.Manual,
                Bounds = Screen.FromControl(this).Bounds,
                BackColor = System.Drawing.Color.Black,
                ShowInTaskbar = false,
                Text = owner != null ? owner.Text : "Plot3D",
            };
            fullscreenForm.FormClosing += (s, e) =>
            {
                if (fullscreenForm != null) { e.Cancel = true; ExitFullscreen(); }
            };
            homeParent.Controls.Remove(this);
            Dock = DockStyle.Fill;
            fullscreenForm.Controls.Add(this);
            fullscreenForm.Show(owner);
            if (Overlay != null) Overlay.IsFullscreen = true;
            plotControl.Focus();
        }

        private void ExitFullscreen()
        {
            Form form = fullscreenForm;
            if (form == null) return;
            fullscreenForm = null;
            form.Controls.Remove(this);
            Dock = homeDock;
            Bounds = homeBounds;
            homeParent.Controls.Add(this);
            homeParent.Controls.SetChildIndex(this, homeIndex);
            form.Close();
            form.Dispose();
            if (Overlay != null) Overlay.IsFullscreen = false;
            plotControl.Focus();
        }

        #endregion

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                timer.Dispose();
                if (writer != null) { try { writer.Dispose(); } catch (Exception) { } writer = null; }
            }
            base.Dispose(disposing);
        }
    }
}
