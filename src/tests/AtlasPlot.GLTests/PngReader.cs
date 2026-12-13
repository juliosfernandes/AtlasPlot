using System;
using System.IO;
using System.IO.Compression;

namespace AtlasPlot.GLTests
{
    /// <summary>Reads 8-bit RGB or RGBA PNG files (non-interlaced), to compare frames without native libraries.</summary>
    internal static class PngReader
    {
        public static byte[] Read(string path, out int width, out int height)
        {
            byte[] file = File.ReadAllBytes(path);
            int pos = 8, colorType = 0;
            width = height = 0;
            var idat = new MemoryStream();
            while (pos < file.Length)
            {
                int length = BigEndian(file, pos);
                string type = System.Text.Encoding.ASCII.GetString(file, pos + 4, 4);
                if (type == "IHDR")
                {
                    width = BigEndian(file, pos + 8);
                    height = BigEndian(file, pos + 12);
                    if (file[pos + 16] != 8 || file[pos + 20] != 0) throw new NotSupportedException("only 8-bit non-interlaced PNG");
                    colorType = file[pos + 17];
                }
                else if (type == "IDAT") idat.Write(file, pos + 8, length);
                else if (type == "IEND") break;
                pos += 12 + length;
            }
            int channels = colorType == 6 ? 4 : colorType == 2 ? 3 : 0;
            if (channels == 0) throw new NotSupportedException("only RGB and RGBA PNG");
            idat.Position = 2;   // zlib header
            var raw = new MemoryStream();
            using (var inflate = new DeflateStream(idat, CompressionMode.Decompress)) inflate.CopyTo(raw);
            byte[] data = raw.ToArray();

            int stride = width * channels;
            var previous = new byte[stride];
            var current = new byte[stride];
            var rgba = new byte[width * height * 4];
            for (int y = 0; y < height; y++)
            {
                int filter = data[y * (stride + 1)];
                Buffer.BlockCopy(data, y * (stride + 1) + 1, current, 0, stride);
                for (int i = 0; i < stride; i++)
                {
                    int a = i >= channels ? current[i - channels] : 0, b = previous[i], c = i >= channels ? previous[i - channels] : 0;
                    int p;
                    switch (filter)
                    {
                        case 1: p = a; break;
                        case 2: p = b; break;
                        case 3: p = (a + b) / 2; break;
                        case 4:
                            int e = a + b - c, pa = Math.Abs(e - a), pb = Math.Abs(e - b), pc = Math.Abs(e - c);
                            p = pa <= pb && pa <= pc ? a : pb <= pc ? b : c;
                            break;
                        default: p = 0; break;
                    }
                    current[i] = (byte)(current[i] + p);
                }
                for (int x = 0; x < width; x++)
                {
                    int o = (y * width + x) * 4, s = x * channels;
                    rgba[o] = current[s]; rgba[o + 1] = current[s + 1]; rgba[o + 2] = current[s + 2];
                    rgba[o + 3] = channels == 4 ? current[s + 3] : (byte)255;
                }
                byte[] swap = previous; previous = current; current = swap;
            }
            return rgba;
        }

        private static int BigEndian(byte[] b, int o) { return b[o] << 24 | b[o + 1] << 16 | b[o + 2] << 8 | b[o + 3]; }
    }
}
