using System;
using System.IO;
using System.IO.Compression;

namespace AtlasPlot.GLTests
{
    /// <summary>Writes and reads 8-bit RGBA PNG files without native libraries (no Skia on the test machines).</summary>
    internal static class PngWriter
    {
        public static void Write(string path, byte[] rgba, int width, int height)
        {
            using (var file = File.Create(path))
            {
                file.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }, 0, 8);
                var header = new byte[13];
                BigEndian(header, 0, width);
                BigEndian(header, 4, height);
                header[8] = 8; header[9] = 6;   // 8 bits, RGBA
                Chunk(file, "IHDR", header);
                using (var raw = new MemoryStream())
                {
                    raw.WriteByte(0x78); raw.WriteByte(0x9C);   // zlib header
                    using (var deflate = new DeflateStream(raw, CompressionLevel.Optimal, true))
                        for (int y = 0; y < height; y++)
                        {
                            deflate.WriteByte(0);   // no filter
                            deflate.Write(rgba, y * width * 4, width * 4);
                        }
                    var adler = new byte[4];
                    BigEndian(adler, 0, (int)Adler32(rgba, width, height));
                    raw.Write(adler, 0, 4);
                    Chunk(file, "IDAT", raw.ToArray());
                }
                Chunk(file, "IEND", new byte[0]);
            }
        }

        private static uint Adler32(byte[] rgba, int width, int height)
        {
            uint a = 1, b = 0;
            for (int y = 0; y < height; y++)
            {
                a = (a + 0) % 65521; b = (b + a) % 65521;   // the filter byte
                for (int i = y * width * 4, end = i + width * 4; i < end; i++) { a = (a + rgba[i]) % 65521; b = (b + a) % 65521; }
            }
            return b << 16 | a;
        }

        private static void Chunk(Stream stream, string type, byte[] data)
        {
            var length = new byte[4];
            BigEndian(length, 0, data.Length);
            stream.Write(length, 0, 4);
            var body = new byte[4 + data.Length];
            for (int i = 0; i < 4; i++) body[i] = (byte)type[i];
            Buffer.BlockCopy(data, 0, body, 4, data.Length);
            stream.Write(body, 0, body.Length);
            var crc = new byte[4];
            BigEndian(crc, 0, (int)Crc(body));
            stream.Write(crc, 0, 4);
        }

        private static uint[] table;

        private static uint Crc(byte[] data)
        {
            if (table == null)
            {
                table = new uint[256];
                for (uint n = 0; n < 256; n++)
                {
                    uint c = n;
                    for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320 ^ (c >> 1) : c >> 1;
                    table[n] = c;
                }
            }
            uint crc = 0xFFFFFFFF;
            foreach (byte b in data) crc = table[(crc ^ b) & 0xFF] ^ (crc >> 8);
            return crc ^ 0xFFFFFFFF;
        }

        private static void BigEndian(byte[] buffer, int offset, int value)
        {
            buffer[offset] = (byte)(value >> 24); buffer[offset + 1] = (byte)(value >> 16);
            buffer[offset + 2] = (byte)(value >> 8); buffer[offset + 3] = (byte)value;
        }
    }
}
