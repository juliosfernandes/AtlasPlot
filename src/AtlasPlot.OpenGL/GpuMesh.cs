using System;
using AtlasPlot.Plot3D;
using AtlasPlot.Plot3D.Rendering;

namespace AtlasPlot.OpenGL
{
    /// <summary>
    /// VAO + VBO (+ optional EBO) with an interleaved float layout. Attribute i is bound to location i.
    /// GL objects are created lazily on first upload, so instances can be built before a context exists.
    /// </summary>
    internal sealed class GpuMesh : IDisposable
    {
        private readonly int[] attributeSizes;
        private readonly int strideFloats;
        private int vao, vbo, ebo;

        /// <param name="attributeSizes">Components per attribute, e.g. (3, 4) for position + RGBA color.</param>
        public GpuMesh(params int[] attributeSizes)
        {
            if (attributeSizes == null || attributeSizes.Length == 0)
                throw new ArgumentException("At least one attribute is required", nameof(attributeSizes));
            this.attributeSizes = attributeSizes;
            foreach (int s in attributeSizes) strideFloats += s;
        }

        public int StrideFloats { get { return strideFloats; } }
        public int VertexCount { get; private set; }
        public int IndexCount { get; private set; }
        public bool IsCreated { get { return vao != 0; } }

        private void EnsureCreated()
        {
            if (vao != 0) return;

            vao = GL.GenVertexArray();
            vbo = GL.GenBuffer();
            GL.BindVertexArray(vao);
            GL.BindBuffer(BufferTarget.ArrayBuffer, vbo);

            int offset = 0;
            for (int i = 0; i < attributeSizes.Length; i++)
            {
                GL.EnableVertexAttribArray(i);
                GL.VertexAttribPointer(i, attributeSizes[i], VertexAttribPointerType.Float, false,
                    strideFloats * sizeof(float), new IntPtr(offset * sizeof(float)));
                offset += attributeSizes[i];
            }

            GL.BindVertexArray(0);
            GL.BindBuffer(BufferTarget.ArrayBuffer, 0);
        }

        /// <summary>Uploads interleaved vertex data. Length must be a multiple of the stride.</summary>
        public void SetVertices(float[] data)
        {
            EnsureCreated();
            GL.BindBuffer(BufferTarget.ArrayBuffer, vbo);
            GL.BufferData(BufferTarget.ArrayBuffer, new IntPtr(data.Length * sizeof(float)), data, BufferUsageHint.DynamicDraw);
            GL.BindBuffer(BufferTarget.ArrayBuffer, 0);
            VertexCount = data.Length / strideFloats;
        }

        /// <summary>Uploads an index buffer. Once set, <see cref="Draw"/> uses glDrawElements.</summary>
        public void SetIndices(uint[] indices)
        {
            EnsureCreated();
            GL.BindVertexArray(vao);
            if (ebo == 0) ebo = GL.GenBuffer();
            GL.BindBuffer(BufferTarget.ElementArrayBuffer, ebo);
            GL.BufferData(BufferTarget.ElementArrayBuffer, new IntPtr(indices.Length * sizeof(uint)), indices, BufferUsageHint.DynamicDraw);
            GL.BindVertexArray(0);
            IndexCount = indices.Length;
        }

        public void Draw(PrimitiveType primitive)
        {
            if (vao == 0) return;
            GL.BindVertexArray(vao);
            if (ebo != 0)
            {
                if (IndexCount > 0)
                    GL.DrawElements(primitive, IndexCount, DrawElementsType.UnsignedInt, IntPtr.Zero);
            }
            else if (VertexCount > 0)
            {
                GL.DrawArrays(primitive, 0, VertexCount);
            }
            GL.BindVertexArray(0);
        }

        public void Dispose()
        {
            if (ebo != 0) { GL.DeleteBuffer(ebo); ebo = 0; }
            if (vbo != 0) { GL.DeleteBuffer(vbo); vbo = 0; }
            if (vao != 0) { GL.DeleteVertexArray(vao); vao = 0; }
            VertexCount = 0;
            IndexCount = 0;
        }
    }
}
