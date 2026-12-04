using System.Collections.Generic;
using OpenTK;
using OpenTK.Graphics.OpenGL4;
using Plot3D.Rendering;

namespace Plot3D.Plottables
{
    /// <summary>
    /// Convenience base for plottables: visibility, label, GPU-resource bookkeeping and an index-based
    /// selection set with a highlight pass. Capabilities are still opt-in through interfaces.
    /// </summary>
    public abstract class Plottable3DBase : IPlottable3D, IGpuResource
    {
        private readonly GpuMesh selectionMesh = new GpuMesh(3, 4);
        private bool selectionDirty = true;

        protected readonly HashSet<int> Selected = new HashSet<int>();

        public bool IsVisible { get; set; } = true;
        public string Label { get; set; }

        public Color SelectionColor { get; set; } = new Color(255, 69, 0);
        public float SelectionMarkerSize { get; set; } = 12f;

        public abstract AxisLimits3D GetAxisLimits();
        public abstract void Render(RenderPack rp);

        /// <summary>Indices of the selected elements.</summary>
        public IReadOnlyCollection<int> SelectedIndices { get { return Selected; } }

        public bool IsSelected { get { return Selected.Count > 0; } }

        public virtual void Select(HitTestResult hit, bool additive)
        {
            if (hit == null) return;
            if (!additive) Selected.Clear();
            if (additive && Selected.Contains(hit.Index)) Selected.Remove(hit.Index);
            else Selected.Add(hit.Index);
            selectionDirty = true;
        }

        public virtual void ClearSelection()
        {
            Selected.Clear();
            selectionDirty = true;
        }

        /// <summary>Data-space position of element <paramref name="index"/>, used to draw the selection highlight.</summary>
        protected abstract Vector3d GetElementPosition(int index);

        /// <summary>Call from subclasses when data changes so the selection highlight is rebuilt.</summary>
        protected void InvalidateSelection() { selectionDirty = true; }

        /// <summary>Draws selected elements as large markers on top of everything.</summary>
        protected void RenderSelection(RenderPack rp)
        {
            if (Selected.Count == 0) return;

            if (selectionDirty)
            {
                var data = new float[Selected.Count * 7];
                int i = 0;
                foreach (int index in Selected)
                {
                    Vector3d p = GetElementPosition(index);
                    data[i++] = (float)p.X; data[i++] = (float)p.Y; data[i++] = (float)p.Z;
                    data[i++] = 1; data[i++] = 1; data[i++] = 1; data[i++] = 1;
                }
                selectionMesh.SetVertices(data);
                selectionDirty = false;
            }

            var shader = rp.Shaders.VertexColor;
            shader.Use();
            shader.Set("uMvp", rp.DataMvp);
            shader.Set("uRoundPoints", 1);

            GL.Disable(EnableCap.DepthTest);
            // white halo, then colored marker
            shader.Set("uPointSize", SelectionMarkerSize + 4f);
            shader.Set("uOverrideColor", Colors.White);
            selectionMesh.Draw(PrimitiveType.Points);
            shader.Set("uPointSize", SelectionMarkerSize);
            shader.Set("uOverrideColor", SelectionColor);
            selectionMesh.Draw(PrimitiveType.Points);
            shader.Set("uOverrideColor", Colors.Transparent);
            GL.Enable(EnableCap.DepthTest);
        }

        public virtual void ReleaseGpuResources()
        {
            selectionMesh.Dispose();
            selectionDirty = true;
        }
    }
}
