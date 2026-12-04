using System;
using OpenTK;
using OpenTK.Graphics.OpenGL4;

namespace Plot3D.Rendering
{
    /// <summary>
    /// Position-only mesh that is rebuilt only when its <see cref="GeometryKey"/> changes — the modern
    /// replacement for an OpenGL display list. Camera moves (pan, rotate, zoom) only change the MVP
    /// uniform, so cached geometry is drawn without touching the CPU-side vertices.
    /// </summary>
    public sealed class CachedMesh : IDisposable
    {
        private readonly GpuMesh mesh = new GpuMesh(3);
        private long key;
        private bool valid;

        /// <summary>Number of times the geometry was (re)built; useful to check that caching works.</summary>
        public int BuildCount { get; private set; }

        public bool IsValidFor(long geometryKey) { return valid && key == geometryKey; }

        public void Update(long geometryKey, float[] vertices)
        {
            mesh.SetVertices(vertices);
            key = geometryKey;
            valid = true;
            BuildCount++;
        }

        public void Invalidate() { valid = false; }

        public void Draw(RenderPack rp, Matrix4 mvp, Color color, PrimitiveType primitive)
        {
            if (!valid) return;
            var shader = rp.Shaders.UniformColor;
            shader.Use();
            shader.Set("uMvp", mvp);
            shader.Set("uColor", color);
            mesh.Draw(primitive);
        }

        public void Dispose()
        {
            mesh.Dispose();
            valid = false;
        }
    }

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
}
