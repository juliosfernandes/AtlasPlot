using System;
using AtlasPlot.Plot3D;
using AtlasPlot.Plot3D.Rendering;

namespace AtlasPlot.OpenGL
{
    /// <summary>
    /// GPU copy of a <see cref="MeshData"/>: one VAO with separate VBOs for positions (location 0),
    /// colors (1) and normals (2), plus an optional EBO.
    /// </summary>
    internal sealed class GlMesh : IDisposable
    {
        private int vao, positions, colors, normals, ebo, sortedEbo;

        public int UploadedVersion { get; private set; } = -1;
        public int VertexCount { get; private set; }
        public int IndexCount { get; private set; }
        public bool HasColors { get; private set; }
        public bool HasNormals { get; private set; }

        /// <summary>Frame number of the last draw (used to evict meshes that are no longer drawn).</summary>
        public long LastUsedFrame { get; set; }

        public void Upload(MeshData data)
        {
            if (vao == 0) vao = GL.GenVertexArray();
            GL.BindVertexArray(vao);

            positions = UploadAttribute(positions, 0, 3, data.Positions);
            HasColors = data.HasColors;
            HasNormals = data.HasNormals;
            colors = HasColors ? UploadAttribute(colors, 1, 4, data.Colors) : DisableAttribute(colors, 1);
            normals = HasNormals ? UploadAttribute(normals, 2, 3, data.Normals) : DisableAttribute(normals, 2);

            if (data.Indices != null)
            {
                if (ebo == 0) ebo = GL.GenBuffer();
                GL.BindBuffer(BufferTarget.ElementArrayBuffer, ebo);
                GL.BufferData(BufferTarget.ElementArrayBuffer, new IntPtr(data.Indices.Length * sizeof(uint)), data.Indices, BufferUsageHint.StaticDraw);
                IndexCount = data.Indices.Length;
            }
            else
            {
                if (ebo != 0) { GL.DeleteBuffer(ebo); ebo = 0; }
                IndexCount = 0;
            }

            GL.BindVertexArray(0);
            GL.BindBuffer(BufferTarget.ArrayBuffer, 0);
            VertexCount = data.VertexCount;
            UploadedVersion = data.Version;
        }

        private static int UploadAttribute(int buffer, int location, int size, float[] values)
        {
            if (buffer == 0) buffer = GL.GenBuffer();
            GL.BindBuffer(BufferTarget.ArrayBuffer, buffer);
            GL.BufferData(BufferTarget.ArrayBuffer, new IntPtr(values.Length * sizeof(float)), values, BufferUsageHint.StaticDraw);
            GL.EnableVertexAttribArray(location);
            GL.VertexAttribPointer(location, size, VertexAttribPointerType.Float, false, size * sizeof(float), IntPtr.Zero);
            return buffer;
        }

        private static int DisableAttribute(int buffer, int location)
        {
            GL.DisableVertexAttribArray(location);
            if (buffer != 0) GL.DeleteBuffer(buffer);
            return 0;
        }

        public void Draw(PrimitiveType primitive)
        {
            if (vao == 0) return;
            GL.BindVertexArray(vao);
            if (IndexCount > 0) GL.DrawElements(primitive, IndexCount, DrawElementsType.UnsignedInt, IntPtr.Zero);
            else if (ebo == 0 && VertexCount > 0) GL.DrawArrays(primitive, 0, VertexCount);
            GL.BindVertexArray(0);
        }

        /// <summary>
        /// Draws with a temporary index buffer (e.g. triangles re-sorted back-to-front for transparency).
        /// Only the indices are uploaded; the vertex buffers are reused.
        /// </summary>
        public void DrawWithIndices(PrimitiveType primitive, uint[] indices)
        {
            if (vao == 0 || indices.Length == 0) return;
            GL.BindVertexArray(vao);
            if (sortedEbo == 0) sortedEbo = GL.GenBuffer();
            GL.BindBuffer(BufferTarget.ElementArrayBuffer, sortedEbo);
            GL.BufferData(BufferTarget.ElementArrayBuffer, new IntPtr(indices.Length * sizeof(uint)), indices, BufferUsageHint.StreamDraw);
            GL.DrawElements(primitive, indices.Length, DrawElementsType.UnsignedInt, IntPtr.Zero);
            // restore the mesh's own index buffer in the VAO
            GL.BindBuffer(BufferTarget.ElementArrayBuffer, ebo);
            GL.BindVertexArray(0);
        }

        public void Dispose()
        {
            if (sortedEbo != 0) { GL.DeleteBuffer(sortedEbo); sortedEbo = 0; }
            if (ebo != 0) { GL.DeleteBuffer(ebo); ebo = 0; }
            if (normals != 0) { GL.DeleteBuffer(normals); normals = 0; }
            if (colors != 0) { GL.DeleteBuffer(colors); colors = 0; }
            if (positions != 0) { GL.DeleteBuffer(positions); positions = 0; }
            if (vao != 0) { GL.DeleteVertexArray(vao); vao = 0; }
            UploadedVersion = -1;
        }
    }
}
