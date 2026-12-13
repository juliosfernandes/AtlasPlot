using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace AtlasPlot.Plot3D
{
    /// <summary>
    /// The triangles of an STL file (binary or text). Every triangle has its own three vertices, as in the file, so
    /// a mesh made from them is flat-shaded: each face keeps one shade, the look of a model made of flat faces.
    /// </summary>
    public sealed class StlModel
    {
        private StlModel(double[] xs, double[] ys, double[] zs)
        {
            Xs = xs;
            Ys = ys;
            Zs = zs;
            Triangles = new int[xs.Length];
            for (int i = 0; i < Triangles.Length; i++) Triangles[i] = i;
        }

        /// <summary>X of each vertex, three per triangle.</summary>
        public double[] Xs { get; }

        /// <summary>Y of each vertex, three per triangle.</summary>
        public double[] Ys { get; }

        /// <summary>Z of each vertex, three per triangle.</summary>
        public double[] Zs { get; }

        /// <summary>Vertex indices, three per triangle (0, 1, 2, 3...).</summary>
        public int[] Triangles { get; }

        /// <summary>Number of triangles.</summary>
        public int TriangleCount { get { return Xs.Length / 3; } }

        /// <summary>Reads an STL file.</summary>
        public static StlModel Read(string path)
        {
            using (var stream = File.OpenRead(path))
                return Read(stream);
        }

        /// <summary>
        /// Reads an STL model from <paramref name="stream"/>: binary (an 80-byte header, a triangle count, 50 bytes per
        /// triangle) or text ("solid ... facet normal ... vertex x y z ... endsolid").
        /// </summary>
        public static StlModel Read(Stream stream)
        {
            if (stream == null) throw new ArgumentNullException(nameof(stream));
            byte[] bytes;
            using (var copy = new MemoryStream())
            {
                stream.CopyTo(copy);
                bytes = copy.ToArray();
            }
            if (bytes.Length >= 84)
            {
                uint count = BitConverter.ToUInt32(bytes, 80);
                if (84 + 50L * count == bytes.Length) return ReadBinary(bytes, (int)count);
            }
            return ReadText(Encoding.ASCII.GetString(bytes));
        }

        private static StlModel ReadBinary(byte[] bytes, int count)
        {
            var xs = new double[count * 3];
            var ys = new double[count * 3];
            var zs = new double[count * 3];
            for (int t = 0; t < count; t++)
            {
                int offset = 84 + 50 * t + 12;   // after the facet normal
                for (int v = 0; v < 3; v++)
                {
                    int k = t * 3 + v, o = offset + 12 * v;
                    xs[k] = BitConverter.ToSingle(bytes, o);
                    ys[k] = BitConverter.ToSingle(bytes, o + 4);
                    zs[k] = BitConverter.ToSingle(bytes, o + 8);
                }
            }
            return new StlModel(xs, ys, zs);
        }

        private static StlModel ReadText(string text)
        {
            var xs = new List<double>();
            var ys = new List<double>();
            var zs = new List<double>();
            foreach (string raw in text.Split('\n'))
            {
                string line = raw.Trim();
                if (!line.StartsWith("vertex", StringComparison.OrdinalIgnoreCase)) continue;
                string[] parts = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length < 4) throw new InvalidDataException("bad STL vertex line: " + line);
                xs.Add(double.Parse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture));
                ys.Add(double.Parse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture));
                zs.Add(double.Parse(parts[3], NumberStyles.Float, CultureInfo.InvariantCulture));
            }
            if (xs.Count == 0 || xs.Count % 3 != 0) throw new InvalidDataException("not an STL file (no triangles found)");
            return new StlModel(xs.ToArray(), ys.ToArray(), zs.ToArray());
        }
    }
}
