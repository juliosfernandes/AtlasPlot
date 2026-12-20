using System;
using System.Collections.Generic;
using System.Numerics;
using AtlasPlot.Plot3D.Rendering;
using Color = ScottPlot.Color;
using Colors = ScottPlot.Colors;
using Pixel = ScottPlot.Pixel;
using PixelRect = ScottPlot.PixelRect;
using LegendItem = ScottPlot.LegendItem;
using MarkerShape = ScottPlot.MarkerShape;
using AtlasPlot.Plot3D.Extensibility;

namespace AtlasPlot.Plot3D.Plottables
{
    /// <summary>
    /// Convenience base for plottables: visibility, axes, legend text, geometry caching (<see cref="IPreparable"/>),
    /// resource bookkeeping and an index-based selection set with a highlight pass. Subclasses build
    /// backend-neutral <see cref="MeshData"/> in <see cref="BuildGeometry"/> and draw it through
    /// <c>rp.Graphics</c>, so they work with OpenGL, SVG and Skia alike.
    /// </summary>
    public abstract class Plottable3DBase : IPlottable3D, IPreparable, IGpuResource, IClickable, IHoverable
    {
        private readonly MeshData selectionMesh = new MeshData();
        private readonly MeshData highlightMesh = new MeshData();
        private bool selectionDirty = true;
        private bool geometryDirty = true;

        /// <summary>
        /// Drawing layer, like a figure element's z-order: a plottable is drawn over every plottable of a lower z-order,
        /// whatever their depth; plottables of the same z-order hide each other by depth. Default 0. For layers that
        /// lie on each other, such as a terrain (0), a road on it (1) and the lines painted on the road (2).
        /// </summary>
        public int ZOrder { get; set; }

        /// <summary>The indices of the selected elements.</summary>
        protected readonly HashSet<int> Selected = new HashSet<int>();

        /// <inheritdoc/>
        public bool IsVisible { get; set; } = true;

        /// <inheritdoc/>
        public IAxes3D Axes { get; set; } = new PlotAxes3D();

        private Transform3D transform = new Transform3D();

        /// <summary>
        /// Moves, rotates and scales the plottable without changing its data (identity by default). The data is in
        /// the body frame; the transform places it on the axes. Changing it needs no <see cref="Invalidate"/>: only a
        /// matrix changes, so even large meshes can be animated every frame. Two plottables can share one instance,
        /// and <see cref="Transform3D.Parent"/> chains them (a part that moves with a body).
        /// </summary>
        public Transform3D Transform
        {
            get { return transform; }
            set { transform = value ?? throw new ArgumentNullException(nameof(value)); }
        }

        /// <summary>From the body frame (the data) to clip space: <see cref="Transform"/> then the axes. Use it to draw this plottable's meshes.</summary>
        protected Matrix4x4 ModelToClip
        {
            get
            {
                Matrix4x4 model;
                return TryGetModelMatrix(out model) ? model * Axes.DataToClip : Axes.DataToClip;
            }
        }

        /// <summary>
        /// Keeps this plottable's true proportions when the axes are stretched by
        /// <see cref="AxisManager3D.AxisScale"/> (vertical exaggeration): the stretch is undone around the placed
        /// <see cref="Transform3D.Pivot"/>, so a body on an exaggerated trajectory is not deformed, whatever its
        /// rotation. Off by default.
        /// </summary>
        public bool IgnoreAxisScale { get; set; }

        /// <summary>
        /// From the body frame to data units: <see cref="Transform"/>, then the undoing of the axis stretch with
        /// <see cref="IgnoreAxisScale"/>. False when both leave the data as it is.
        /// </summary>
        protected bool TryGetModelMatrix(out Matrix4x4 model)
        {
            Vector3 k = IgnoreAxisScale && Axes.Scene != null && Axes.Scene.EqualScale ? Axes.Scene.AxisScale : Vector3.One;
            bool stretched = k != Vector3.One;
            if (transform.IsIdentity && !stretched)
            {
                model = Matrix4x4.Identity;
                return false;
            }

            model = transform.Matrix;
            if (stretched)
            {
                Vector3 p = Vector3.Transform(new Vector3((float)transform.Pivot.X, (float)transform.Pivot.Y, (float)transform.Pivot.Z), model);
                model *= Matrix4x4.CreateTranslation(-p) * Matrix4x4.CreateScale(1f / k.X, 1f / k.Y, 1f / k.Z) * Matrix4x4.CreateTranslation(p);
            }
            return true;
        }

        /// <summary>
        /// Normal matrix of the model transform for lit meshes (<see cref="DrawStyle.NormalMatrix"/>): the inverse
        /// transpose of its 3×3 part, so normals stay perpendicular to faces stretched by a non-uniform scale.
        /// </summary>
        protected Matrix4x4 NormalMatrix
        {
            get
            {
                Matrix4x4 m;
                if (!TryGetModelMatrix(out m)) return Matrix4x4.Identity;
                m.M41 = 0; m.M42 = 0; m.M43 = 0;
                Matrix4x4 inverse;
                if (!Matrix4x4.Invert(m, out inverse)) return Matrix4x4.Identity;
                return Matrix4x4.Transpose(inverse);
            }
        }

        /// <summary>Converts a point of the data (body frame) to data units on the axes.</summary>
        protected Coordinates3D ToAxes(Coordinates3D bodyPoint)
        {
            Matrix4x4 m;
            if (!TryGetModelMatrix(out m)) return bodyPoint;
            Vector3 p = Vector3.Transform(new Vector3((float)bodyPoint.X, (float)bodyPoint.Y, (float)bodyPoint.Z), m);
            return new Coordinates3D(p.X, p.Y, p.Z);
        }

        /// <summary>Limits of body-frame limits once placed by <see cref="Transform"/>. Return it from <see cref="GetAxisLimits"/>.</summary>
        protected AxisLimits3D ToAxes(AxisLimits3D bodyLimits)
        {
            Matrix4x4 m;
            if (!bodyLimits.IsReal || !TryGetModelMatrix(out m)) return bodyLimits;
            var result = AxisLimits3D.NoLimits;
            for (int c = 0; c < 8; c++)
            {
                var corner = new Vector3(
                    (float)((c & 1) == 0 ? bodyLimits.XMin : bodyLimits.XMax),
                    (float)((c & 2) == 0 ? bodyLimits.YMin : bodyLimits.YMax),
                    (float)((c & 4) == 0 ? bodyLimits.ZMin : bodyLimits.ZMax));
                Vector3 p = Vector3.Transform(corner, m);
                result = result.Expanded(p.X, p.Y, p.Z);
            }
            return result;
        }

        /// <summary>Text shown in the legend. No legend item is produced when empty.</summary>
        public string LegendText { get; set; }

        /// <inheritdoc/>
        public virtual IEnumerable<LegendItem> LegendItems
        {
            get
            {
                if (string.IsNullOrEmpty(LegendText)) yield break;
                yield return CreateLegendItem();
            }
        }

        /// <summary>The legend entry; override to show the plottable's own look.</summary>
        protected virtual LegendItem CreateLegendItem()
        {
            return new LegendItem { LabelText = LegendText };
        }

        /// <summary>Color of the ring around selected elements (the same as Scatter2D's).</summary>
        public Color SelectionColor { get; set; } = new Color(255, 130, 0);

        /// <summary>Diameter (screen pixels) of the ring around selected points.</summary>
        public float SelectionMarkerSize { get; set; } = 11f;

        #region Selection

        /// <summary>
        /// If true, a click (or a Ctrl + drag rectangle) on this plottable selects its items, a point or a face, when the
        /// plottable can (<see cref="ISelectable"/>, <see cref="ISelectableRegion"/>). Off by default: a surface shown
        /// for its shape should not light up where it is clicked.
        /// </summary>
        public bool IsSelectionEnabled { get; set; }

        #endregion

        #region Pointer: clicks and hover

        /// <summary>
        /// The left button (or a finger) went down on this plottable. Listening to <see cref="Pressed"/>,
        /// <see cref="Released"/> or <see cref="Clicked"/> makes it clickable: a press on it no longer starts a gesture.
        /// </summary>
        public event EventHandler<ItemPointerEventArgs> Pressed;

        /// <summary>The press ended, over the plottable or not (<see cref="ItemPointerEventArgs.IsClick"/>).</summary>
        public event EventHandler<ItemPointerEventArgs> Released;

        /// <summary>Pressed and released over this plottable.</summary>
        public event EventHandler<ItemPointerEventArgs> Clicked;

        /// <summary>The mouse came over this plottable (where nothing in front of it covers it).</summary>
        public event EventHandler<ItemPointerEventArgs> PointerEntered;

        /// <summary>The mouse left this plottable.</summary>
        public event EventHandler<ItemPointerEventArgs> PointerExited;

        /// <summary>True while the mouse is over this plottable (when something listens to the pointer events).</summary>
        public bool IsPointerOver { get; private set; }

        /// <summary>True while this plottable is pressed.</summary>
        public bool IsPressed { get; private set; }

        /// <summary>Something listens to the press events: the axes offers clicks to this plottable.</summary>
        internal bool WantsClicks { get { return Pressed != null || Released != null || Clicked != null; } }

        /// <summary>Something listens to the hover events: the axes tells this plottable when the mouse comes and goes.</summary>
        internal bool WantsHover { get { return PointerEntered != null || PointerExited != null; } }

        void IClickable.OnPressed(ItemPointerEventArgs e)
        {
            IsPressed = true;
            Raise(Pressed, e);
        }

        void IClickable.OnReleased(ItemPointerEventArgs e)
        {
            IsPressed = false;
            Raise(Released, e);
            if (e.IsClick) Raise(Clicked, e);
        }

        void IHoverable.OnPointerEntered(ItemPointerEventArgs e)
        {
            IsPointerOver = true;
            Raise(PointerEntered, e);
        }

        void IHoverable.OnPointerExited(ItemPointerEventArgs e)
        {
            IsPointerOver = false;
            Raise(PointerExited, e);
        }

        private void Raise(EventHandler<ItemPointerEventArgs> handler, ItemPointerEventArgs e)
        {
            if (handler != null) handler(this, e);
        }

        #endregion

        #region Hover highlight

        // Not an interface contract: the hover state lives in Plot.CurrentHover (filled by the MouseMoveHover
        // response from IHitTestable hits). These are just the built-in plottables' own options for drawing it.

        /// <summary>
        /// If true, this plottable highlights the item under the mouse (a point or a face) while it is
        /// <see cref="Plot.CurrentHover"/>. Off by default, as <see cref="IsSelectionEnabled"/>: on a touch screen
        /// every tap is a hover, and a surface or a game piece should not light up where it is touched.
        /// </summary>
        public bool IsHighlightEnabled { get; set; }

        /// <summary>What a hover highlights: the element under the mouse or the whole plottable.</summary>
        public HighlightTarget HighlightTarget { get; set; } = HighlightTarget.Element;

        /// <summary>Color of the highlight.</summary>
        public Color HighlightColor { get; set; } = new Color(255, 190, 0);

        /// <summary>Diameter (screen pixels) of the marker drawn over a highlighted point or vertex.</summary>
        public float HighlightMarkerSize { get; set; } = 10f;

        /// <summary>The hover hit on this plottable in the current frame, or null (also null when highlighting is off).</summary>
        protected HitTestResult GetHover(RenderPack rp)
        {
            HitTestResult hover = rp.Plot.CurrentHover;
            return IsHighlightEnabled && hover != null && hover.Plottable == this ? hover : null;
        }

        /// <summary>Draws hover highlight and selection on top of the plottable. Call at the end of <see cref="Render"/>.</summary>
        protected void RenderInteractionOverlays(RenderPack rp)
        {
            HitTestResult hover = GetHover(rp);
            if (hover != null)
            {
                if (HighlightTarget == HighlightTarget.Plottable) RenderPlottableHighlight(rp, hover);
                else RenderElementHighlight(rp, hover);
            }
            RenderSelection(rp);
        }

        /// <summary>Default element highlight: a ring around the hit element. Override for faces, segments, etc.</summary>
        protected virtual void RenderElementHighlight(RenderPack rp, HitTestResult hit)
        {
            // hit coordinates are on the axes; element coordinates are in the body frame
            Coordinates3D c = hit.Kind == HitElementKind.Face ? hit.Coordinates : ToAxes(GetElementCoordinates(hit.Index));
            highlightMesh.Set(new[] { (float)c.X, (float)c.Y, (float)c.Z });
            // filled, with a black edge, as Scatter2D draws it
            rp.Graphics.Draw(highlightMesh, PrimitiveKind.Points, Axes.DataToClip, new DrawStyle
            {
                Color = HighlightColor, PointSize = HighlightMarkerSize, PointShape = MarkerShape.FilledCircle,
                Depth = DepthMode.Disabled,
            });
            rp.Graphics.Draw(highlightMesh, PrimitiveKind.Points, Axes.DataToClip, new DrawStyle
            {
                Color = Colors.Black, PointSize = HighlightMarkerSize, PointShape = MarkerShape.OpenCircle,
                PointLineWidth = 1f, Depth = DepthMode.Disabled,
            });
        }

        /// <summary>Whole-object highlight. The default rings the element under the cursor; plottables override it.</summary>
        protected virtual void RenderPlottableHighlight(RenderPack rp, HitTestResult hit)
        {
            RenderElementHighlight(rp, hit);
        }

        #endregion

        /// <inheritdoc/>
        public abstract AxisLimits3D GetAxisLimits();
        /// <inheritdoc/>
        public abstract void Render(RenderPack rp);

        #region Geometry (IPreparable)

        /// <inheritdoc/>
        public bool IsPrepared { get { return !geometryDirty; } }

        /// <summary>Rebuilds the geometry if it changed since the last build.</summary>
        public void Prepare(RenderPack rp)
        {
            if (!geometryDirty) return;
            BuildGeometry();
            geometryDirty = false;
        }

        /// <summary>
        /// Marks the geometry as stale. Call after changing data in place or any option baked into the
        /// vertices (colors, colormap...). The rebuild happens once, at the start of the next frame.
        /// </summary>
        public virtual void Invalidate()
        {
            geometryDirty = true;
            selectionDirty = true;
        }

        /// <summary>
        /// Fills this plottable's <see cref="MeshData"/> (in data units). Called only when the data changed —
        /// never because the camera moved. Backends compile the meshes (e.g. into VBOs) when their version changes.
        /// </summary>
        protected abstract void BuildGeometry();

        #endregion

        #region Selection (ISelectable support for subclasses)

        /// <summary>Indices of the selected elements.</summary>
        public IReadOnlyCollection<int> SelectedIndices { get { return Selected; } }

        /// <summary>True if some element is selected.</summary>
        public bool IsSelected { get { return Selected.Count > 0; } }

        /// <summary>Raised when the selection of this plottable changes.</summary>
        public event EventHandler SelectionChanged;

        /// <summary>Raises <see cref="SelectionChanged"/>.</summary>
        protected void OnSelectionChanged()
        {
            EventHandler handler = SelectionChanged;
            if (handler != null) handler(this, EventArgs.Empty);
        }

        /// <summary>Selects the element <paramref name="hit"/> found; <paramref name="add"/> toggles it and keeps the others.</summary>
        public virtual void Select(HitTestResult hit, bool add)
        {
            if (hit == null || hit.Plottable != (object)this) return;
            if (!add) Selected.Clear();
            if (add && Selected.Contains(hit.Index)) Selected.Remove(hit.Index);
            else Selected.Add(hit.Index);
            selectionDirty = true;
            OnSelectionChanged();
        }

        /// <summary>Deselects every element.</summary>
        public virtual void ClearSelection()
        {
            bool had = Selected.Count > 0;
            Selected.Clear();
            selectionDirty = true;
            if (had) OnSelectionChanged();
        }

        /// <summary>
        /// Adds the elements whose projection falls inside <paramref name="region"/> (viewport pixels) to the selection,
        /// or removes them with <paramref name="deselect"/>. Subclasses that are <see cref="global::AtlasPlot.ISelectableRegion"/>
        /// call it with their element count.
        /// </summary>
        protected void SelectElementsInRegion(PixelRect region, bool deselect, int count)
        {
            if (Axes == null || Axes.Scene == null) return;
            var toClip = ModelToClip;
            bool changed = false;
            for (int i = 0; i < count; i++)
            {
                Coordinates3D c = GetElementCoordinates(i);
                if (!c.AreReal) continue;
                Pixel p;
                if (!Axes.Scene.Project(toClip, c.X, c.Y, c.Z, out p) || !region.Contains(p)) continue;
                changed |= deselect ? Selected.Remove(i) : Selected.Add(i);
            }
            selectionDirty = true;
            if (changed) OnSelectionChanged();
        }

        private HashSet<int> previewBase;   // the selection before the rectangle being dragged

        /// <summary>
        /// Shows the selection as if the elements inside <paramref name="region"/> (viewport pixels) were selected or
        /// deselected, without changing it (see <see cref="global::AtlasPlot.ISelectionPreview"/>).
        /// </summary>
        protected void PreviewElementsInRegion(PixelRect region, bool deselect, int count)
        {
            if (Axes == null || Axes.Scene == null) return;
            if (previewBase == null) previewBase = new HashSet<int>(Selected);
            Selected.Clear();
            Selected.UnionWith(previewBase);
            var toClip = ModelToClip;
            for (int i = 0; i < count; i++)
            {
                Coordinates3D c = GetElementCoordinates(i);
                if (!c.AreReal) continue;
                Pixel p;
                if (!Axes.Scene.Project(toClip, c.X, c.Y, c.Z, out p) || !region.Contains(p)) continue;
                if (deselect) Selected.Remove(i); else Selected.Add(i);
            }
            selectionDirty = true;
        }

        /// <summary>Shows the selection as it is again, after <see cref="PreviewElementsInRegion"/>.</summary>
        protected void EndElementPreview()
        {
            if (previewBase == null) return;
            Selected.Clear();
            Selected.UnionWith(previewBase);
            previewBase = null;
            selectionDirty = true;
        }

        /// <summary>Data-space position of element <paramref name="index"/>, used to draw the selection highlight.</summary>
        protected abstract Coordinates3D GetElementCoordinates(int index);

        /// <summary>Call from subclasses when data changes so the selection highlight is rebuilt.</summary>
        protected void InvalidateSelection() { selectionDirty = true; }

        /// <summary>Draws selected elements as large markers on top of everything (override for faces etc.).</summary>
        protected virtual void RenderSelection(RenderPack rp)
        {
            if (Selected.Count == 0) return;

            if (selectionDirty)
            {
                var positions = new List<float>(Selected.Count * 3);
                foreach (int index in Selected)
                {
                    Coordinates3D c = GetElementCoordinates(index);
                    if (!c.AreReal) continue;   // an element not drawn (out of the render range)
                    positions.Add((float)c.X); positions.Add((float)c.Y); positions.Add((float)c.Z);
                }
                selectionMesh.Set(positions.ToArray());
                selectionDirty = false;
            }

            // a ring with a white halo, as Scatter2D draws it
            var mvp = ModelToClip;
            rp.Graphics.Draw(selectionMesh, PrimitiveKind.Points, mvp, new DrawStyle
            {
                Color = Colors.White, PointSize = SelectionMarkerSize, PointShape = MarkerShape.OpenCircle,
                PointLineWidth = 4f, Depth = DepthMode.Disabled,
            });
            rp.Graphics.Draw(selectionMesh, PrimitiveKind.Points, mvp, new DrawStyle
            {
                Color = SelectionColor, PointSize = SelectionMarkerSize, PointShape = MarkerShape.OpenCircle,
                PointLineWidth = 2f, Depth = DepthMode.Disabled,
            });
        }

        #endregion

        /// <summary>Kind reported by <see cref="HitTestElements"/> (points for scatters, vertices for meshes).</summary>
        protected virtual HitElementKind ElementKind { get { return HitElementKind.Point; } }

        /// <summary>Nearest element (by <see cref="GetElementCoordinates"/>) within the tolerance. O(n).</summary>
        /// <summary>
        /// Set by the plot with the scene: lets hit tests skip elements hidden behind opaque surfaces (this plottable's
        /// own faces included). Null disables the check.
        /// </summary>
        public IOcclusionQuery Occlusion { get; set; }

        /// <summary>
        /// Nearest element within the tolerance that is not hidden by an opaque surface (see <see cref="Occlusion"/>).
        /// The result's coordinates are on the axes (after <see cref="Transform"/>).
        /// </summary>
        protected HitTestResult HitTestElements(Pixel pixel, float tolerance, int count)
        {
            if (Axes == null || Axes.Scene == null) return null;

            var toClip = ModelToClip;
            var scene = Axes.Scene;
            int best = -1;
            float bestDistance = tolerance;
            double bestDepth = 0;
            Coordinates3D bestCoordinates = new Coordinates3D();

            for (int i = 0; i < count; i++)
            {
                Coordinates3D c = GetElementCoordinates(i);
                if (!c.AreReal) continue;
                Pixel p;
                if (!scene.Project(toClip, c.X, c.Y, c.Z, out p)) continue;
                float d = p.DistanceFrom(pixel);
                if (d > bestDistance) continue;
                Vector4 clip = MathUtil.Transform(new Vector4((float)c.X, (float)c.Y, (float)c.Z, 1f), toClip);
                double depth = clip.Z / clip.W;
                if (d == bestDistance && best >= 0 && depth >= bestDepth) continue;
                if (Occlusion != null && Occlusion.IsOccluded(p, depth)) continue;
                bestDistance = d;
                best = i;
                bestDepth = depth;
                bestCoordinates = c;
            }
            if (best < 0) return null;
            return new HitTestResult(this, best, ToAxes(bestCoordinates), bestDistance, bestDepth, ElementKind);
        }

        private MeshData depthMesh;
        private int depthMeshVersion = -1;
        private SceneTransform depthScene;
        private Matrix4x4 depthToClip;
        private Pixel[] depthPixels;
        private double[] depthValues;
        private bool[] depthValid;

        /// <summary>
        /// Depth of the nearest triangle of <paramref name="mesh"/> (positions in data units) under the pixel.
        /// Projected vertices are cached until the mesh or the scene changes.
        /// </summary>
        protected bool TryGetFrontDepth(MeshData mesh, Pixel pixel, out double depth)
        {
            depth = double.MaxValue;
            if (mesh == null || mesh.IsEmpty || Axes == null || Axes.Scene == null) return false;
            Matrix4x4 toClip = ModelToClip;
            SceneTransform scene = Axes.Scene;
            if (!ReferenceEquals(mesh, depthMesh) || mesh.Version != depthMeshVersion || !ReferenceEquals(scene, depthScene) || toClip != depthToClip)
            {
                int n = mesh.VertexCount;
                depthPixels = new Pixel[n];
                depthValues = new double[n];
                depthValid = new bool[n];
                for (int v = 0; v < n; v++)
                {
                    Vector3 pos = mesh.GetPosition(v);
                    Vector4 clip = MathUtil.Transform(new Vector4(pos, 1f), toClip);
                    if (clip.W <= 1e-6f || float.IsNaN(clip.X)) continue;
                    depthValid[v] = scene.Project(toClip, pos.X, pos.Y, pos.Z, out depthPixels[v]);
                    depthValues[v] = clip.Z / clip.W;
                }
                depthMesh = mesh; depthMeshVersion = mesh.Version; depthScene = scene; depthToClip = toClip;
            }

            bool found = false;
            int count = mesh.ElementCount;
            for (int e = 0; e + 2 < count; e += 3)
            {
                int a = mesh.GetIndex(e), b = mesh.GetIndex(e + 1), c = mesh.GetIndex(e + 2);
                if (!depthValid[a] || !depthValid[b] || !depthValid[c]) continue;
                Pixel pa = depthPixels[a], pb = depthPixels[b], pc = depthPixels[c];
                double det = (pb.X - pa.X) * (double)(pc.Y - pa.Y) - (pc.X - pa.X) * (double)(pb.Y - pa.Y);
                if (Math.Abs(det) < 1e-12) continue;
                double w1 = ((pixel.X - pa.X) * (double)(pc.Y - pa.Y) - (pc.X - pa.X) * (double)(pixel.Y - pa.Y)) / det;
                double w2 = ((pb.X - pa.X) * (double)(pixel.Y - pa.Y) - (pixel.X - pa.X) * (double)(pb.Y - pa.Y)) / det;
                double w0 = 1 - w1 - w2;
                const double inside = -1e-6;
                if (w0 < inside || w1 < inside || w2 < inside) continue;
                // NDC depth is affine in screen space for orthographic and perspective projections
                double z = w0 * depthValues[a] + w1 * depthValues[b] + w2 * depthValues[c];
                if (z < depth) { depth = z; found = true; }
            }
            return found;
        }

        /// <summary>Asks every backend to free the copies of this plottable's meshes.</summary>
        public virtual void ReleaseGpuResources()
        {
            selectionMesh.Release();
            highlightMesh.Release();
            selectionDirty = true;
            geometryDirty = true;
        }
    }
}
