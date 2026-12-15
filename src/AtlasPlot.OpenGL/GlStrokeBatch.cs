using System;
using System.Collections.Generic;
using System.Numerics;
using AtlasPlot.Plot3D.Rendering;
using Color = ScottPlot.Color;

namespace AtlasPlot.OpenGL
{
    /// <summary>
    /// Consecutive lines and markers of small meshes (<see cref="GlStrokeMesh.MaxBatchedQuads"/>) with the same transform,
    /// viewport and depth mode, gathered into one vertex buffer with their style per vertex, so that a figure of many
    /// plottables costs a few draw calls instead of a few per plottable. The order of the quads is the order of the
    /// draws, so blending comes out the same. A batch is rebuilt only when its content changes: the k-th batch of a
    /// frame keeps its buffer, and turning or zooming the view (which changes only the transform) uploads nothing.
    /// </summary>
    internal sealed class GlStrokeBatch : IDisposable
    {
        private const int Stride = GlStrokeMesh.Stride + 4;   // + style(4)
        private const int MaxQuads = 16384;                    // per batch

        private struct Entry : IEquatable<Entry>
        {
            public GlStrokeMesh Quads;
            public int Serial;
            public Vector4 Style;   // as aStyle in the stroke shader
            public Vector4 Color;
            public bool OwnColor;   // the style's color replaces the mesh's

            public bool Equals(Entry o)
            {
                return ReferenceEquals(Quads, o.Quads) && Serial == o.Serial && Style == o.Style && OwnColor == o.OwnColor && (!OwnColor || Color == o.Color);
            }
        }

        private sealed class Slot
        {
            public int Vao, Vbo, QuadCount;
            public readonly List<Entry> Entries = new List<Entry>();
        }

        private readonly List<Entry> pending = new List<Entry>();
        private readonly List<Slot> slots = new List<Slot>();
        private int pendingQuads, nextSlot, indexBuffer, indexVao, indexQuads;
        private float[] staging = new float[0];

        /// <summary>True while quads wait for <see cref="Take"/>.</summary>
        public bool HasPending { get { return pending.Count > 0; } }

        /// <summary>Transform, viewport and depth mode of the pending quads.</summary>
        public Matrix4x4 ToClip { get; private set; }
        public Vector2 Viewport { get; private set; }
        public DepthMode Depth { get; private set; }

        /// <summary>A new frame: batches are matched with last frame's from the first one again.</summary>
        public void BeginFrame() { nextSlot = 0; pending.Clear(); pendingQuads = 0; }

        /// <summary>
        /// True if <paramref name="quads"/> waits in the pending batch: its vertices are read when the batch is taken,
        /// so it must not be uploaded again before.
        /// </summary>
        public bool Contains(GlStrokeMesh quads)
        {
            foreach (Entry e in pending) if (ReferenceEquals(e.Quads, quads)) return true;
            return false;
        }

        /// <summary>True if <paramref name="quads"/> can join the pending batch (else take the batch first).</summary>
        public bool Fits(GlStrokeMesh quads, Matrix4x4 toClip, Vector2 viewport, DepthMode depth)
        {
            if (pending.Count == 0) return true;
            return toClip == ToClip && viewport == Viewport && depth == Depth && pendingQuads + quads.QuadCount <= MaxQuads;
        }

        public void Add(GlStrokeMesh quads, Matrix4x4 toClip, Vector2 viewport, DepthMode depth, Vector4 style, Color? color)
        {
            ToClip = toClip;
            Viewport = viewport;
            Depth = depth;
            pending.Add(new Entry
            {
                Quads = quads, Serial = quads.Serial, Style = style,
                OwnColor = color.HasValue, Color = color.HasValue ? color.Value.ToVector4() : Vector4.Zero,
            });
            pendingQuads += quads.QuadCount;
        }

        /// <summary>
        /// The vertex array of the pending quads (uploaded unless last frame's batch at this place was the same) and the
        /// number of indices to draw; the batch is then empty.
        /// </summary>
        public int Take(out int indexCount, out bool uploaded)
        {
            if (nextSlot == slots.Count) slots.Add(new Slot());
            Slot slot = slots[nextSlot++];
            EnsureIndices(pendingQuads);
            uploaded = !Same(slot.Entries, pending);
            if (uploaded) Upload(slot);
            indexCount = pendingQuads * 6;
            pending.Clear();
            pendingQuads = 0;
            return slot.Vao;
        }

        private static bool Same(List<Entry> a, List<Entry> b)
        {
            if (a.Count != b.Count) return false;
            for (int i = 0; i < a.Count; i++) if (!a[i].Equals(b[i])) return false;
            return true;
        }

        private void Upload(Slot slot)
        {
            int floats = pendingQuads * 4 * Stride;
            if (staging.Length < floats) staging = new float[Math.Max(floats, staging.Length * 2)];
            int o = 0;
            foreach (Entry e in pending)
            {
                float[] v = e.Quads.Vertices;
                for (int i = 0; i < v.Length; i += GlStrokeMesh.Stride)
                {
                    staging[o] = v[i]; staging[o + 1] = v[i + 1]; staging[o + 2] = v[i + 2];
                    if (e.OwnColor) { staging[o + 3] = e.Color.X; staging[o + 4] = e.Color.Y; staging[o + 5] = e.Color.Z; staging[o + 6] = e.Color.W; }
                    else { staging[o + 3] = v[i + 3]; staging[o + 4] = v[i + 4]; staging[o + 5] = v[i + 5]; staging[o + 6] = v[i + 6]; }
                    staging[o + 7] = v[i + 7]; staging[o + 8] = v[i + 8]; staging[o + 9] = v[i + 9];
                    staging[o + 10] = v[i + 10]; staging[o + 11] = v[i + 11];
                    staging[o + 12] = e.Style.X; staging[o + 13] = e.Style.Y; staging[o + 14] = e.Style.Z; staging[o + 15] = e.Style.W;
                    o += Stride;
                }
            }

            if (slot.Vao == 0)
            {
                slot.Vao = GL.GenVertexArray();
                slot.Vbo = GL.GenBuffer();
                GL.BindVertexArray(slot.Vao);
                GL.BindBuffer(BufferTarget.ArrayBuffer, slot.Vbo);
                Attribute(0, 3, 0);
                Attribute(1, 4, 3);
                Attribute(3, 3, 7);
                Attribute(4, 2, 10);
                Attribute(5, 4, 12);
                GL.BindBuffer(BufferTarget.ElementArrayBuffer, indexBuffer);
                GL.BindVertexArray(0);
            }
            GL.BindBuffer(BufferTarget.ArrayBuffer, slot.Vbo);
            GL.BufferData(BufferTarget.ArrayBuffer, new IntPtr(o * sizeof(float)), staging, BufferUsageHint.DynamicDraw);
            GL.BindBuffer(BufferTarget.ArrayBuffer, 0);
            slot.QuadCount = pendingQuads;
            slot.Entries.Clear();
            slot.Entries.AddRange(pending);
        }

        // one index buffer for every batch: quad i is vertices 4i..4i+3, as in GlStrokeMesh
        private void EnsureIndices(int quads)
        {
            if (indexBuffer == 0) indexBuffer = GL.GenBuffer();
            if (quads <= indexQuads) return;
            int n = Math.Max(MaxQuads, quads);
            var idx = new uint[n * 6];
            for (uint q = 0; q < n; q++)
            {
                uint f = q * 4, i = q * 6;
                idx[i] = f; idx[i + 1] = f + 1; idx[i + 2] = f + 2;
                idx[i + 3] = f + 1; idx[i + 4] = f + 3; idx[i + 5] = f + 2;
            }
            // the element binding belongs to a vertex array: one of its own (core profiles have no default one), and
            // never as GL_ARRAY_BUFFER (WebGL and ANGLE keep a buffer to the first kind it was bound as)
            if (indexVao == 0) indexVao = GL.GenVertexArray();
            GL.BindVertexArray(indexVao);
            GL.BindBuffer(BufferTarget.ElementArrayBuffer, indexBuffer);
            GL.BufferData(BufferTarget.ElementArrayBuffer, new IntPtr(idx.Length * sizeof(uint)), idx, BufferUsageHint.StaticDraw);
            GL.BindVertexArray(0);
            indexQuads = n;
        }

        private static void Attribute(int location, int size, int offset)
        {
            GL.EnableVertexAttribArray(location);
            GL.VertexAttribPointer(location, size, VertexAttribPointerType.Float, false, Stride * sizeof(float), new IntPtr(offset * sizeof(float)));
        }

        public void Dispose()
        {
            foreach (Slot slot in slots)
            {
                if (slot.Vbo != 0) GL.DeleteBuffer(slot.Vbo);
                if (slot.Vao != 0) GL.DeleteVertexArray(slot.Vao);
            }
            slots.Clear();
            if (indexBuffer != 0) GL.DeleteBuffer(indexBuffer);
            if (indexVao != 0) GL.DeleteVertexArray(indexVao);
            indexBuffer = indexVao = indexQuads = 0;
        }
    }
}
