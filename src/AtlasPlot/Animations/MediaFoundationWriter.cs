using System;
using System.Runtime.InteropServices;

namespace AtlasPlot.Animations
{
    /// <summary>
    /// MP4 (H.264) video through Windows Media Foundation, the encoder built into Windows 7 and later: nothing to
    /// install, no ffmpeg. Windows only. "N" editions of Windows need the Media Feature Pack, and Windows Server needs
    /// its Media Foundation feature; <see cref="IsAvailable"/> tells whether it can be used.
    /// </summary>
    internal sealed class MediaFoundationWriter : VideoWriter
    {
        private IMFSinkWriter writer;
        private readonly int stream;
        private readonly byte[] bgra;
        private long frameIndex;
        private bool finished;

        /// <summary>Writes an MP4 (H.264) video with Windows Media Foundation.</summary>
        /// <param name="path">The file to write.</param>
        /// <param name="width">Frame width, in pixels.</param>
        /// <param name="height">Frame height, in pixels.</param>
        /// <param name="fps">Frames per second.</param>
        /// <param name="bitrate">Bits per second; 0 picks one from the size and frame rate (about 0.07 bit per pixel per frame: plots are mostly flat colors).</param>
        public MediaFoundationWriter(string path, int width, int height, double fps, int bitrate = 0)
            : base(width & ~1, height & ~1, fps)
        {
            if (!IsWindows) throw new PlatformNotSupportedException("Media Foundation is only available on Windows.");
            bgra = new byte[Width * Height * 4];
            if (bitrate <= 0) bitrate = (int)Math.Min(int.MaxValue, Math.Max(400000, Width * (double)Height * fps * 0.07));

            Check(Native.MFStartup(MfVersion, 0), "MFStartup");
            IntPtr attributes = IntPtr.Zero, output = IntPtr.Zero, input = IntPtr.Zero, sink = IntPtr.Zero;
            try
            {
                Check(Native.MFCreateAttributes(out attributes, 2), "MFCreateAttributes");
                var attrs = (IMFAttributes)Marshal.GetObjectForIUnknown(attributes);
                attrs.SetUINT32(Guids.ReadwriteEnableHardwareTransforms, 1);
                attrs.SetUINT32(Guids.SinkWriterDisableThrottling, 1);

                Check(Native.MFCreateSinkWriterFromURL(path, IntPtr.Zero, attributes, out sink), "MFCreateSinkWriterFromURL");
                writer = (IMFSinkWriter)Marshal.GetObjectForIUnknown(sink);

                long frameSize = (long)Width << 32 | (uint)Height;
                long frameRate = Ratio(fps);

                Check(Native.MFCreateMediaType(out output), "MFCreateMediaType");
                var o = (IMFAttributes)Marshal.GetObjectForIUnknown(output);
                o.SetGUID(Guids.MajorType, Guids.MediaTypeVideo);
                o.SetGUID(Guids.Subtype, Guids.VideoFormatH264);
                o.SetUINT32(Guids.AvgBitrate, bitrate);
                o.SetUINT32(Guids.InterlaceMode, 2);   // progressive
                o.SetUINT32(Guids.Mpeg2Profile, 77);   // H.264 Main profile: plays everywhere
                o.SetUINT64(Guids.FrameSize, frameSize);
                o.SetUINT64(Guids.FrameRate, frameRate);
                o.SetUINT64(Guids.PixelAspectRatio, 1L << 32 | 1);
                int index;
                writer.AddStream(output, out index);
                stream = index;

                Check(Native.MFCreateMediaType(out input), "MFCreateMediaType");
                var i = (IMFAttributes)Marshal.GetObjectForIUnknown(input);
                i.SetGUID(Guids.MajorType, Guids.MediaTypeVideo);
                i.SetGUID(Guids.Subtype, Guids.VideoFormatRgb32);
                i.SetUINT32(Guids.InterlaceMode, 2);
                i.SetUINT32(Guids.DefaultStride, Width * 4);   // positive: first row at the top
                i.SetUINT64(Guids.FrameSize, frameSize);
                i.SetUINT64(Guids.FrameRate, frameRate);
                i.SetUINT64(Guids.PixelAspectRatio, 1L << 32 | 1);
                writer.SetInputMediaType(stream, input, IntPtr.Zero);

                writer.BeginWriting();
            }
            catch
            {
                if (writer != null) { Marshal.ReleaseComObject(writer); writer = null; }
                Native.MFShutdown();
                throw;
            }
            finally
            {
                if (attributes != IntPtr.Zero) Marshal.Release(attributes);
                if (output != IntPtr.Zero) Marshal.Release(output);
                if (input != IntPtr.Zero) Marshal.Release(input);
                if (sink != IntPtr.Zero) Marshal.Release(sink);
            }
        }

        /// <summary>True on Windows when Media Foundation's H.264 encoder can be started.</summary>
        public static bool IsAvailable
        {
            get
            {
                if (!IsWindows) return false;
                try
                {
                    if (Native.MFStartup(MfVersion, 0) < 0) return false;
                    Native.MFShutdown();
                    return true;
                }
                catch (DllNotFoundException) { return false; }
                catch (EntryPointNotFoundException) { return false; }
            }
        }

        private static bool IsWindows { get { return Environment.OSVersion.Platform == PlatformID.Win32NT; } }

        /// <inheritdoc/>
        public override void AddFrame(byte[] rgba)
        {
            if (finished) throw new ObjectDisposedException(nameof(MediaFoundationWriter));
            if (rgba == null || rgba.Length < Width * Height * 4) throw new ArgumentException("Frame is too small.", nameof(rgba));

            // RGBA → BGRX (Media Foundation's RGB32)
            int n = Width * Height * 4;
            for (int k = 0; k < n; k += 4)
            {
                bgra[k] = rgba[k + 2];
                bgra[k + 1] = rgba[k + 1];
                bgra[k + 2] = rgba[k];
                bgra[k + 3] = 255;
            }

            IntPtr buffer = IntPtr.Zero, sample = IntPtr.Zero;
            try
            {
                Check(Native.MFCreateMemoryBuffer(n, out buffer), "MFCreateMemoryBuffer");
                var mb = (IMFMediaBuffer)Marshal.GetObjectForIUnknown(buffer);
                IntPtr data;
                int max, current;
                mb.Lock(out data, out max, out current);
                try { Marshal.Copy(bgra, 0, data, n); }
                finally { mb.Unlock(); }
                mb.SetCurrentLength(n);

                Check(Native.MFCreateSample(out sample), "MFCreateSample");
                var s = (IMFSample)Marshal.GetObjectForIUnknown(sample);
                s.AddBuffer(buffer);
                long start = (long)Math.Round(frameIndex * 1e7 / FrameRate), end = (long)Math.Round((frameIndex + 1) * 1e7 / FrameRate);
                s.SetSampleTime(start);       // 100-nanosecond units
                s.SetSampleDuration(end - start);
                writer.WriteSample(stream, sample);
                frameIndex++;
            }
            finally
            {
                if (buffer != IntPtr.Zero) Marshal.Release(buffer);
                if (sample != IntPtr.Zero) Marshal.Release(sample);
            }
        }

        /// <inheritdoc/>
        public override void Dispose()
        {
            if (finished) return;
            finished = true;
            try
            {
                if (writer != null && frameIndex > 0) writer.DoFinalize();
            }
            finally
            {
                if (writer != null) { Marshal.ReleaseComObject(writer); writer = null; }
                Native.MFShutdown();
            }
        }

        private static long Ratio(double fps)
        {
            // 29.97 → 30000/1001; integers stay n/1
            if (Math.Abs(fps - Math.Round(fps)) < 1e-6) return (long)Math.Round(fps) << 32 | 1;
            return (long)Math.Round(fps * 1000) << 32 | 1000;
        }

        private static void Check(int hr, string what)
        {
            if (hr < 0) throw new InvalidOperationException(string.Format("Media Foundation: {0} failed (0x{1:X8}).", what, hr));
        }

        private const int MfVersion = 0x00020070;

        private static class Native
        {
            [DllImport("mfplat.dll", ExactSpelling = true)] public static extern int MFStartup(int version, int flags);
            [DllImport("mfplat.dll", ExactSpelling = true)] public static extern int MFShutdown();
            [DllImport("mfplat.dll", ExactSpelling = true)] public static extern int MFCreateAttributes(out IntPtr attributes, int initialSize);
            [DllImport("mfplat.dll", ExactSpelling = true)] public static extern int MFCreateMediaType(out IntPtr mediaType);
            [DllImport("mfplat.dll", ExactSpelling = true)] public static extern int MFCreateSample(out IntPtr sample);
            [DllImport("mfplat.dll", ExactSpelling = true)] public static extern int MFCreateMemoryBuffer(int maxLength, out IntPtr buffer);
            [DllImport("mfreadwrite.dll", ExactSpelling = true)]
            public static extern int MFCreateSinkWriterFromURL([MarshalAs(UnmanagedType.LPWStr)] string url, IntPtr byteStream, IntPtr attributes, out IntPtr sinkWriter);
        }

        private static class Guids
        {
            public static readonly Guid MajorType = new Guid("48eba18e-f8c9-4687-bf11-0a74c9f96a8f");
            public static readonly Guid Subtype = new Guid("f7e34c9a-42e8-4714-b74b-cb29d72c35e5");
            public static readonly Guid AvgBitrate = new Guid("20332624-fb0d-4d9e-bd0d-cbf6786c102e");
            public static readonly Guid InterlaceMode = new Guid("e2724bb8-e676-4806-b4b2-a8d6efb44ccd");
            public static readonly Guid FrameSize = new Guid("1652c33d-d6b2-4012-b834-72030849a37d");
            public static readonly Guid FrameRate = new Guid("c459a2e8-3d2c-4e44-b132-fee5156c7bb0");
            public static readonly Guid PixelAspectRatio = new Guid("c6376a1e-8d0a-4027-be45-6d9a0ad39bb6");
            public static readonly Guid DefaultStride = new Guid("644b4e48-1e02-4516-b0eb-c01ca9d49ac6");
            public static readonly Guid Mpeg2Profile = new Guid("ad76a80b-2d5c-4e0b-b375-64e520137036");
            public static readonly Guid MediaTypeVideo = new Guid("73646976-0000-0010-8000-00aa00389b71");
            public static readonly Guid VideoFormatH264 = new Guid("34363248-0000-0010-8000-00aa00389b71");
            public static readonly Guid VideoFormatRgb32 = new Guid("00000016-0000-0010-8000-00aa00389b71");
            public static readonly Guid SinkWriterDisableThrottling = new Guid("08b845d8-2b74-4afe-9d53-be16d2d5ae4f");
            public static readonly Guid ReadwriteEnableHardwareTransforms = new Guid("a634a91c-822b-41b9-a494-4de4643612b0");
        }

        // ---- COM interfaces (vtable order matters; unused slots are placeholders) ----

        [ComImport, Guid("2cd2d921-c447-44a7-a13c-4adabfc247e3"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMFAttributes
        {
            void GetItem(); void GetItemType(); void CompareItem(); void Compare(); void GetUINT32(); void GetUINT64();
            void GetDouble(); void GetGUID(); void GetStringLength(); void GetString(); void GetAllocatedString();
            void GetBlobSize(); void GetBlob(); void GetAllocatedBlob(); void GetUnknown(); void SetItem(); void DeleteItem();
            void DeleteAllItems();
            void SetUINT32([In, MarshalAs(UnmanagedType.LPStruct)] Guid key, int value);
            void SetUINT64([In, MarshalAs(UnmanagedType.LPStruct)] Guid key, long value);
            void SetDouble();
            void SetGUID([In, MarshalAs(UnmanagedType.LPStruct)] Guid key, [In, MarshalAs(UnmanagedType.LPStruct)] Guid value);
            void SetString(); void SetBlob(); void SetUnknown(); void LockStore(); void UnlockStore(); void GetCount();
            void GetItemByIndex(); void CopyAllItems();
        }

        [ComImport, Guid("c40a00f2-b93a-4d80-ae8c-5a1c634f58e4"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMFSample
        {
            // IMFAttributes (30 slots)
            void A00(); void A01(); void A02(); void A03(); void A04(); void A05(); void A06(); void A07(); void A08(); void A09();
            void A10(); void A11(); void A12(); void A13(); void A14(); void A15(); void A16(); void A17(); void A18(); void A19();
            void A20(); void A21(); void A22(); void A23(); void A24(); void A25(); void A26(); void A27(); void A28(); void A29();
            // IMFSample
            void GetSampleFlags(); void SetSampleFlags(); void GetSampleTime();
            void SetSampleTime(long time);
            void GetSampleDuration();
            void SetSampleDuration(long duration);
            void GetBufferCount(); void GetBufferByIndex(); void ConvertToContiguousBuffer();
            void AddBuffer(IntPtr buffer);
        }

        [ComImport, Guid("045fa593-8799-42b8-bc8d-8968c6453507"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMFMediaBuffer
        {
            void Lock(out IntPtr buffer, out int maxLength, out int currentLength);
            void Unlock();
            void GetCurrentLength(out int length);
            void SetCurrentLength(int length);
        }

        [ComImport, Guid("3137f1cd-fe5e-4805-a5d8-fb477448cb3d"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMFSinkWriter
        {
            void AddStream(IntPtr targetMediaType, out int streamIndex);
            void SetInputMediaType(int streamIndex, IntPtr inputMediaType, IntPtr encodingParameters);
            void BeginWriting();
            void WriteSample(int streamIndex, IntPtr sample);
            void SendStreamTick(); void PlaceMarker(); void NotifyEndOfSegment(); void Flush();
            void DoFinalize();   // IMFSinkWriter::Finalize
        }
    }
}
