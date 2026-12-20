using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;

namespace AtlasPlot.Animations
{
    /// <summary>Which encoder writes MP4 files (see <see cref="VideoWriter.Create"/>).</summary>
    internal enum VideoEncoder
    {
        /// <summary>
        /// ffmpeg when its path is given; otherwise Windows Media Foundation on Windows (built in, nothing to
        /// install), and ffmpeg from the PATH elsewhere or when Media Foundation cannot start.
        /// </summary>
        Auto,

        /// <summary>Windows Media Foundation (MP4 only, Windows only).</summary>
        MediaFoundation,

        /// <summary>ffmpeg (MP4, MOV, MKV, WebM; must be installed).</summary>
        Ffmpeg,
    }

    /// <summary>
    /// Writes frames (RGBA, 8 bits per channel, rows top to bottom) to an animation file. Create one with
    /// <see cref="Create"/>, call <see cref="AddFrame"/> for each frame and dispose it to finish the file.
    /// </summary>
    internal abstract class VideoWriter : IDisposable
    {
        /// <summary>A writer of <paramref name="width"/> × <paramref name="height"/> frames at <paramref name="fps"/> frames per second.</summary>
        protected VideoWriter(int width, int height, double fps)
        {
            if (width <= 0 || height <= 0) throw new ArgumentOutOfRangeException(nameof(width));
            if (!(fps > 0)) throw new ArgumentOutOfRangeException(nameof(fps));
            Width = width;
            Height = height;
            FrameRate = fps;
        }

        /// <summary>Frame width, in pixels.</summary>
        public int Width { get; }
        /// <summary>Frame height, in pixels.</summary>
        public int Height { get; }
        /// <summary>Frames per second.</summary>
        public double FrameRate { get; }

        /// <summary>Adds one frame: <c>Width × Height × 4</c> bytes in <see cref="PixelFormat"/> (RGBA), first row at the top.</summary>
        public abstract void AddFrame(byte[] rgba);

        /// <summary>The order of the bytes of each pixel <see cref="AddFrame"/> takes (RGBA unless the encoder wants another).</summary>
        public virtual SkiaSharp.SKColorType PixelFormat { get { return SkiaSharp.SKColorType.Rgba8888; } }

        /// <inheritdoc/>
        public abstract void Dispose();

        /// <summary>
        /// A writer for <paramref name="path"/> chosen by its extension: .gif is written here (no dependencies);
        /// .mp4 uses <paramref name="encoder"/> (by default Windows Media Foundation on Windows, so no ffmpeg is
        /// needed there); .mov, .webm and .mkv go through ffmpeg (<paramref name="ffmpegPath"/>, or "ffmpeg" on the
        /// PATH). Video sizes are rounded down to even numbers, which H.264 requires.
        /// </summary>
        public static VideoWriter Create(string path, int width, int height, double fps, string ffmpegPath = null,
            VideoEncoder encoder = VideoEncoder.Auto)
        {
            string ext = Path.GetExtension(path ?? string.Empty).ToLowerInvariant();
            if (ext == ".gif") return new GifWriter(path, width, height, fps);

            bool mp4 = ext == ".mp4";
            if (encoder == VideoEncoder.MediaFoundation)
            {
                if (!mp4) throw new NotSupportedException("Media Foundation writes .mp4 files; use ffmpeg for " + ext + ".");
                return new MediaFoundationWriter(path, width, height, fps);
            }
            if (encoder == VideoEncoder.Auto && mp4 && string.IsNullOrEmpty(ffmpegPath) && MediaFoundationWriter.IsAvailable)
            {
                try
                {
                    return new MediaFoundationWriter(path, width, height, fps);
                }
                catch (Exception mf)
                {
                    try { return new FfmpegWriter(path, width & ~1, height & ~1, fps, ffmpegPath); }
                    catch (Exception ff) { throw new InvalidOperationException("No video encoder could start. Media Foundation: " + mf.Message + " ffmpeg: " + ff.Message, mf); }
                }
            }
            return new FfmpegWriter(path, width & ~1, height & ~1, fps, ffmpegPath);
        }

        /// <summary>The size actually written for a requested size and file (even numbers for videos).</summary>
        public static void FrameSize(string path, ref int width, ref int height)
        {
            if (Path.GetExtension(path ?? string.Empty).ToLowerInvariant() == ".gif") return;
            width &= ~1;
            height &= ~1;
        }
    }

    /// <summary>
    /// Video through ffmpeg (H.264 in .mp4/.mov/.mkv, VP9 in .webm): frames are piped to ffmpeg as raw RGBA, so
    /// nothing is kept in memory. Needs ffmpeg installed.
    /// </summary>
    internal sealed class FfmpegWriter : VideoWriter
    {
        private readonly Process process;
        private readonly Stream input;
        private readonly System.Text.StringBuilder errors = new System.Text.StringBuilder();

        /// <summary>Writes a video with ffmpeg (from <paramref name="ffmpegPath"/>, or found on the PATH); <paramref name="quality"/> is the x264 CRF (lower is better).</summary>
        public FfmpegWriter(string path, int width, int height, double fps, string ffmpegPath = null, int quality = 23)
            : base(width, height, fps)
        {
            bool webm = Path.GetExtension(path).ToLowerInvariant() == ".webm";
            string codec = webm ? "-c:v libvpx-vp9 -b:v 0 -crf 36 -deadline realtime -cpu-used 8 -row-mt 1" : "-c:v libx264 -preset veryfast -tune animation -crf " + quality + " -pix_fmt yuv420p -movflags +faststart";
            string args = string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "-y -loglevel error -f rawvideo -pix_fmt rgba -s {0}x{1} -r {2} -i - {3} \"{4}\"", width, height, fps, codec, path);
            var info = new ProcessStartInfo(string.IsNullOrEmpty(ffmpegPath) ? "ffmpeg" : ffmpegPath, args)
            {
                UseShellExecute = false,
                RedirectStandardInput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
            };
            try
            {
                process = Process.Start(info);
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException("Could not start ffmpeg (install it, or give its path). " + ex.Message, ex);
            }
            process.ErrorDataReceived += (s, e) => { if (e.Data != null) lock (errors) errors.AppendLine(e.Data); };
            process.BeginErrorReadLine();
            input = process.StandardInput.BaseStream;
        }

        /// <inheritdoc/>
        public override void AddFrame(byte[] rgba)
        {
            if (rgba == null || rgba.Length < Width * Height * 4) throw new ArgumentException("Frame is too small.", nameof(rgba));
            try
            {
                input.Write(rgba, 0, Width * Height * 4);
            }
            catch (IOException ex)
            {
                throw new InvalidOperationException("ffmpeg stopped: " + errors, ex);
            }
        }

        /// <inheritdoc/>
        public override void Dispose()
        {
            try { input.Dispose(); } catch (IOException) { }
            process.WaitForExit();
            int code = process.ExitCode;
            process.Dispose();
            if (code != 0) throw new InvalidOperationException("ffmpeg failed (exit code " + code + "): " + errors);
        }
    }

    /// <summary>
    /// Animated GIF written without dependencies: a fixed 252-color palette with ordered (Bayer) dithering, which
    /// keeps smooth colormaps free of banding and is fast. After the first frame only the rectangle that changed is
    /// written, with the unchanged pixels inside it transparent, so a still background costs nothing. GIFs are limited
    /// to 256 colors and get large; prefer a video for long or detailed animations.
    /// </summary>
    internal sealed class GifWriter : VideoWriter
    {
        private readonly Stream stream;
        private readonly int delayCs;
        private double delayError;
        private readonly byte[] indices;
        private byte[] previous;
        private byte[] patch;
        private const byte Transparent = 255;   // the palette entry left out of the colors


        /// <summary>Writes an animated GIF; <paramref name="loop"/> repeats it forever.</summary>
        public GifWriter(string path, int width, int height, double fps, bool loop = true)
            : base(width, height, fps)
        {
            stream = new BufferedStream(File.Create(path), 1 << 16);
            delayCs = (int)Math.Round(100 / fps);
            indices = new byte[width * height];
            this.loop = loop;
        }

        private readonly bool loop;
        private byte[] lut;   // palette index of each 5-5-5 color

        // the header and the palette, made from the first frame's colors: 240 for its colors (a median cut, each the
        // average of the pixels it stands for), 15 spare for colors that come later, and 255 transparent
        private void WriteHeader(byte[] rgba)
        {
            var count = new int[32768];
            var sums = new long[32768 * 3];
            int pixels = Width * Height;
            for (int p = 0, i = 0; p < pixels; p++, i += 4)
            {
                int key = (rgba[i] >> 3) << 10 | (rgba[i + 1] >> 3) << 5 | rgba[i + 2] >> 3;
                count[key]++;
                sums[key * 3] += rgba[i]; sums[key * 3 + 1] += rgba[i + 1]; sums[key * 3 + 2] += rgba[i + 2];
            }
            List<List<int>> boxes;
            List<byte[]> palette = MedianCut(count, sums, 240, out boxes);
            for (int c = 0; c < 8; c++) palette.Add(new[] { (byte)((c & 4) != 0 ? 255 : 0), (byte)((c & 2) != 0 ? 255 : 0), (byte)((c & 1) != 0 ? 255 : 0) });
            for (int g = 1; palette.Count < 255; g++) { byte v = (byte)Math.Min(255, g * 32); palette.Add(new[] { v, v, v }); }

            // the colors of the first frame go to their own box; any other to the nearest palette color
            lut = new byte[32768];
            var placed = new bool[32768];
            for (int k = 0; k < boxes.Count; k++)
                foreach (int key in boxes[k]) { lut[key] = (byte)k; placed[key] = true; }
            for (int key = 0; key < 32768; key++)
            {
                if (placed[key]) continue;
                int r = (key >> 10 << 3) + 4, g = ((key >> 5 & 31) << 3) + 4, b = ((key & 31) << 3) + 4;
                int best = 0, bestDistance = int.MaxValue;
                for (int k = 0; k < palette.Count; k++)
                {
                    int dr = r - palette[k][0], dg = g - palette[k][1], db = b - palette[k][2];
                    int d = 2 * dr * dr + 4 * dg * dg + 3 * db * db;
                    if (d < bestDistance) { bestDistance = d; best = k; }
                }
                lut[key] = (byte)best;
            }

            Write("GIF89a");
            WriteShort(Width);
            WriteShort(Height);
            stream.WriteByte(0xF7);   // global color table, 8 bits, 256 entries
            stream.WriteByte(0);
            stream.WriteByte(0);
            for (int k = 0; k < 256; k++)
            {
                byte[] c = k < palette.Count ? palette[k] : new byte[3];
                stream.WriteByte(c[0]); stream.WriteByte(c[1]); stream.WriteByte(c[2]);
            }
            if (loop)
            {
                stream.WriteByte(0x21); stream.WriteByte(0xFF); stream.WriteByte(11);
                Write("NETSCAPE2.0");
                stream.WriteByte(3); stream.WriteByte(1); WriteShort(0); stream.WriteByte(0);
            }
        }

        // splits the colors present into at most `colors` boxes, the most populous box along its widest channel first
        private static List<byte[]> MedianCut(int[] count, long[] sums, int colors, out List<List<int>> kept)
        {
            var keys = new List<int>();
            for (int k = 0; k < count.Length; k++) if (count[k] > 0) keys.Add(k);
            var boxes = new List<List<int>> { keys };
            while (boxes.Count < colors)
            {
                int pick = -1;
                long most = 0;
                for (int i = 0; i < boxes.Count; i++)
                {
                    if (boxes[i].Count < 2) continue;
                    long n = 0;
                    foreach (int k in boxes[i]) n += count[k];
                    if (n > most) { most = n; pick = i; }
                }
                if (pick < 0) break;
                List<int> box = boxes[pick];
                int shift = Widest(box);
                box.Sort((x, y) => (x >> shift & 31).CompareTo(y >> shift & 31));
                long half = most / 2, run = 0;
                int cut = 1;
                for (int i = 0; i < box.Count - 1; i++)
                {
                    run += count[box[i]];
                    if (run >= half) { cut = i + 1; break; }
                }
                boxes[pick] = box.GetRange(0, cut);
                boxes.Add(box.GetRange(cut, box.Count - cut));
            }
            var palette = new List<byte[]>();
            kept = new List<List<int>>();
            foreach (List<int> box in boxes)
            {
                long n = 0, r = 0, g = 0, b = 0;
                foreach (int k in box) { n += count[k]; r += sums[k * 3]; g += sums[k * 3 + 1]; b += sums[k * 3 + 2]; }
                if (n == 0) continue;
                palette.Add(new[] { (byte)(r / n), (byte)(g / n), (byte)(b / n) });
                kept.Add(box);
            }
            return palette;
        }

        // the shift (10 red, 5 green, 0 blue) of the channel the box spans most
        private static int Widest(List<int> box)
        {
            int best = 0, range = -1;
            foreach (int shift in new[] { 10, 5, 0 })
            {
                int lo = 31, hi = 0;
                foreach (int k in box) { int v = k >> shift & 31; if (v < lo) lo = v; if (v > hi) hi = v; }
                if (hi - lo > range) { range = hi - lo; best = shift; }
            }
            return best;
        }

        /// <inheritdoc/>
        public override void AddFrame(byte[] rgba)
        {
            if (rgba == null || rgba.Length < Width * Height * 4) throw new ArgumentException("Frame is too small.", nameof(rgba));
            if (lut == null) WriteHeader(rgba);
            // the nearest palette color, without dithering: flat areas stay flat and compress well
            int pixelCount = Width * Height;
            for (int p = 0, i = 0; p < pixelCount; p++, i += 4)
                indices[p] = lut[(rgba[i] >> 3) << 10 | (rgba[i + 1] >> 3) << 5 | rgba[i + 2] >> 3];

            // frame delays in hundredths of a second, carrying the rounding error (30 fps: 3, 3, 4, 3, 3, 4...)
            double exact = 100 / FrameRate + delayError;
            int delay = Math.Max(2, (int)Math.Round(exact));
            delayError = exact - delay;

            // the rectangle that changed since the previous frame (the whole frame the first time)
            int x0 = 0, y0 = 0, x1 = Width - 1, y1 = Height - 1;
            bool delta = previous != null;
            if (delta)
            {
                x0 = Width; y0 = Height; x1 = -1; y1 = -1;
                for (int y = 0; y < Height; y++)
                {
                    int row = y * Width;
                    for (int x = 0; x < Width; x++)
                    {
                        if (indices[row + x] == previous[row + x]) continue;
                        if (x < x0) x0 = x;
                        if (x > x1) x1 = x;
                        if (y < y0) y0 = y;
                        y1 = y;
                    }
                }
                if (x1 < 0) { x0 = x1 = y0 = y1 = 0; }   // nothing changed: one transparent pixel
            }
            int w = x1 - x0 + 1, h = y1 - y0 + 1;
            byte[] pixels = indices;
            if (delta)
            {
                if (patch == null || patch.Length != w * h) patch = new byte[w * h];
                pixels = patch;
                for (int y = 0; y < h; y++)
                {
                    int src = (y0 + y) * Width + x0;
                    for (int x = 0; x < w; x++, src++)
                        pixels[y * w + x] = indices[src] == previous[src] ? Transparent : indices[src];
                }
            }

            stream.WriteByte(0x21); stream.WriteByte(0xF9); stream.WriteByte(4);
            stream.WriteByte((byte)(delta ? 0x05 : 0x04));   // dispose: leave in place; transparent index after the first frame
            WriteShort(delay);
            stream.WriteByte(delta ? Transparent : (byte)0); stream.WriteByte(0);

            stream.WriteByte(0x2C);
            WriteShort(x0); WriteShort(y0); WriteShort(w); WriteShort(h);
            stream.WriteByte(0);
            Lzw.Encode(stream, pixels, 8);

            if (previous == null) previous = new byte[indices.Length];
            Buffer.BlockCopy(indices, 0, previous, 0, indices.Length);
        }

        /// <inheritdoc/>
        public override void Dispose()
        {
            if (lut == null) WriteHeader(new byte[Width * Height * 4]);   // no frame: still a valid file
            stream.WriteByte(0x3B);
            stream.Dispose();
        }

        private void Write(string s) { foreach (char c in s) stream.WriteByte((byte)c); }

        private void WriteShort(int v) { stream.WriteByte((byte)(v & 0xFF)); stream.WriteByte((byte)(v >> 8 & 0xFF)); }

        /// <summary>GIF's variable-length LZW, in sub-blocks of up to 255 bytes.</summary>
        private static class Lzw
        {
            // code for (prefix code << 8 | next byte), -1 when absent; only touched entries are reset on a clear
            [ThreadStatic] private static int[] table;
            [ThreadStatic] private static int[] touched;

            public static void Encode(Stream output, byte[] pixels, int colorBits)
            {
                if (table == null)
                {
                    table = new int[4096 << 8];
                    for (int i = 0; i < table.Length; i++) table[i] = -1;
                    touched = new int[4096];
                }
                int touchedCount = 0;

                output.WriteByte((byte)colorBits);
                int clear = 1 << colorBits, end = clear + 1;
                int codeSize = colorBits + 1, next = end + 1;
                var block = new byte[255];
                int blockLength = 0, bitBuffer = 0, bitCount = 0;

                Action<int> emit = code =>
                {
                    bitBuffer |= code << bitCount;
                    bitCount += codeSize;
                    while (bitCount >= 8)
                    {
                        block[blockLength++] = (byte)(bitBuffer & 0xFF);
                        bitBuffer >>= 8;
                        bitCount -= 8;
                        if (blockLength == 255) { output.WriteByte(255); output.Write(block, 0, 255); blockLength = 0; }
                    }
                };

                emit(clear);
                int prefix = pixels.Length > 0 ? pixels[0] : 0;
                for (int i = 1; i < pixels.Length; i++)
                {
                    int c = pixels[i];
                    int key = prefix << 8 | c;
                    int code = table[key];
                    if (code >= 0) { prefix = code; continue; }
                    emit(prefix);
                    if (next < 4096)
                    {
                        table[key] = next++;
                        touched[touchedCount++] = key;
                        if (next > 1 << codeSize && codeSize < 12) codeSize++;
                    }
                    else
                    {
                        emit(clear);
                        for (int k = 0; k < touchedCount; k++) table[touched[k]] = -1;
                        touchedCount = 0;
                        codeSize = colorBits + 1;
                        next = end + 1;
                    }
                    prefix = c;
                }
                emit(prefix);
                emit(end);
                if (bitCount > 0) { block[blockLength++] = (byte)(bitBuffer & 0xFF); }
                if (blockLength > 0) { output.WriteByte((byte)blockLength); output.Write(block, 0, blockLength); }
                output.WriteByte(0);
                for (int k = 0; k < touchedCount; k++) table[touched[k]] = -1;   // ready for the next frame
            }
        }
    }
}
