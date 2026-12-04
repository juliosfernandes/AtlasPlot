using System.Collections.Generic;
using OpenTK.Graphics.OpenGL4;
using Plot3D.Rendering;

namespace Plot3D.Plottables
{
    /// <summary>
    /// Convenience base for plottables: visibility, axes, legend text, GPU geometry caching
    /// (<see cref="IPreparable"/>), resource bookkeeping and an index-based selection set with a highlight pass.
    /// Capabilities are still opt-in through interfaces.
    /// </summary>
    public abstract class Plottable3DBase : IPlottable3D, IPreparable, IGpuResource
    {
        private readonly GpuMesh selectionMesh = new GpuMesh(3, 4);
        private bool selectionDirty = true;
        private bool geometryDirty = true;

        #region GPU geometry (IPreparable)

        public bool IsPrepared { get { return !geometryDirty; } }

        /// <summary>Uploads the geometry if it changed since the last upload.</summary>
        public void Prepare(RenderPack rp)
        {
            if (!geometryDirty) return;
            UploadGeometry(rp);
            geometryDirty = false;
        }

        /// <summary>
        /// Marks the geometry as stale. Call after changing data in place or any option baked into the
        /// vertices (colors, colormap...). The upload happens once, at the start of the next frame.
        /// </summary>
        public virtual void Invalidate()
        {
            geometryDirty = true;
            selectionDirty = true;
        }

        /// <summary>
        /// Builds vertex data in data units and uploads it to GPU buffers. Called only when the data
        /// changed — never because the camera moved (the camera only changes the MVP uniform).
        /// </summary>
        protected abstract void UploadGeometry(RenderPack rp);

        #endregion

        protected readonly HashSet<int> Selected = new HashSet<int>();

        public bool IsVisible { get; set; } = true;

        public IAxes3D Axes { get; set; } = new Axes3D();

        /// <summary>Text shown in the legend. No legend item is produced when empty.</summary>
        public string LegendText { get; set; }

        public virtual IEnumerable<LegendItem> LegendItems
        {
            get
            {
                if (string.IsNullOrEmpty(LegendText)) yield break;
                yield return CreateLegendItem();
            }
        }

        protected virtual LegendItem CreateLegendItem()
        {
            return new LegendItem { LabelText = LegendText };
        }

        public Color SelectionColor { get; set; } = new Color(255, 69, 0);
        public float SelectionMarkerSize { get; set; } = 12f;

        public abstract AxisLimits3D GetAxisLimits();
        public abstract void Render(RenderPack rp);

        #region Selection (ISelectable support for subclasses)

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
        protected abstract Coordinates3D GetElementCoordinates(int index);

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
                    Coordinates3D c = GetElementCoordinates(index);
                    data[i++] = (float)c.X; data[i++] = (float)c.Y; data[i++] = (float)c.Z;
                    data[i++] = 1; data[i++] = 1; data[i++] = 1; data[i++] = 1;
                }
                selectionMesh.SetVertices(data);
                selectionDirty = false;
            }

            var shader = rp.Shaders.VertexColor;
            shader.Use();
            shader.Set("uMvp", Axes.DataToClip);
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

        #endregion

        /// <summary>Nearest element (by <see cref="GetElementCoordinates"/>) within the tolerance. O(n).</summary>
        protected HitTestResult HitTestElements(Pixel pixel, float tolerancePx, int count)
        {
            if (Axes == null || Axes.Scene == null) return null;

            var toClip = Axes.DataToClip;
            var scene = Axes.Scene;
            int best = -1;
            float bestDistance = tolerancePx;
            Coordinates3D bestCoordinates = new Coordinates3D();

            for (int i = 0; i < count; i++)
            {
                Coordinates3D c = GetElementCoordinates(i);
                if (!c.AreReal) continue;
                Pixel p;
                if (!scene.Project(toClip, c.X, c.Y, c.Z, out p)) continue;
                float d = p.DistanceTo(pixel);
                if (d <= bestDistance)
                {
                    bestDistance = d;
                    best = i;
                    bestCoordinates = c;
                }
            }
            return best < 0 ? null : new HitTestResult(this, best, bestCoordinates, bestDistance);
        }

        public virtual void ReleaseGpuResources()
        {
            selectionMesh.Dispose();
            selectionDirty = true;
            geometryDirty = true;
        }
    }
}
