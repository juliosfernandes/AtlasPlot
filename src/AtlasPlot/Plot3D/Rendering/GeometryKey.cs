using System;

namespace AtlasPlot.Plot3D.Rendering
{
    /// <summary>FNV-1a hash builder used to detect when cached geometry is stale.</summary>
    public struct GeometryKey
    {
        private const long Offset = unchecked((long)14695981039346656037UL);
        private const long Prime = 1099511628211L;

        private long hash;
        private bool started;

        public long Value { get { return started ? hash : Offset; } }

        public GeometryKey Add(long value)
        {
            if (!started) { hash = Offset; started = true; }
            unchecked
            {
                for (int i = 0; i < 8; i++)
                {
                    hash ^= (value >> (i * 8)) & 0xFF;
                    hash *= Prime;
                }
            }
            return this;
        }

        public GeometryKey Add(double value) { return Add(BitConverter.DoubleToInt64Bits(value)); }

        public GeometryKey Add(bool value) { return Add(value ? 1L : 0L); }

        public GeometryKey Add(Tick[] ticks)
        {
            var k = Add((long)ticks.Length);
            foreach (var t in ticks) k = k.Add(t.Position);
            return k;
        }
    }

    /// <summary>
    /// A <see cref="MeshData"/> rebuilt only when its <see cref="GeometryKey"/> changes (the modern replacement for an
    /// OpenGL display list). Camera moves only change the draw matrix, so the mesh is reused as is.
    /// </summary>
    public sealed class CachedGeometry
    {
        private long key;
        private bool valid;

        public MeshData Mesh { get; } = new MeshData();

        /// <summary>Number of times the geometry was (re)built; useful to check that caching works.</summary>
        public int BuildCount { get; private set; }

        public bool IsValidFor(long geometryKey) { return valid && key == geometryKey; }

        public void Update(long geometryKey, float[] positions)
        {
            Mesh.Set(positions);
            key = geometryKey;
            valid = true;
            BuildCount++;
        }

        public void Release()
        {
            Mesh.Release();
            valid = false;
        }
    }
}
