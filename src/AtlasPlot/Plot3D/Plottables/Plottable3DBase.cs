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

        /// <summary>
        /// From mesh units to clip space: <see cref="Transform"/> then the axes. Draws the meshes built with
        /// <see cref="IAxes3D.ToMesh"/>. On a logarithmic axis the transform moves, turns and scales the logarithms.
        /// </summary>
        protected Matrix4x4 MeshToClip
        {
            get
            {
                Vector3d origin = PlotAxes3D.MeshOrigin(Axes);
                Matrix4x4 model;
                if (origin.LengthSquared == 0) return TryGetModelMatrix(out model) ? model * Axes.MeshToClip : Axes.MeshToClip;
                Affine3D a;
                return TryGetModel(out a) ? a.ToMatrix(origin) * Axes.MeshToClip : Axes.MeshToClip;
            }
        }

        // the model transform in double precision, with the undoing of the axis stretch; false when it leaves the data as it is
        private bool TryGetModel(out Affine3D model)
        {
            Vector3 k = IgnoreAxisScale && Axes.Scene != null && Axes.Scene.EqualScale ? Axes.Scene.AxisScale : Vector3.One;
            bool stretched = k != Vector3.One;
            model = Affine3D.Identity;
            if (transform.IsIdentity && !stretched) return false;
            model = transform.ToAffine();
            if (stretched)
                model = model.Then(Affine3D.Create(model.Apply(transform.Pivot), new Vector3(1f / k.X, 1f / k.Y, 1f / k.Z), Quaternion.Identity, new Coordinates3D()));
            return true;
        }

        /// <summary>
        /// From the body frame (the data) to clip space: <see cref="Transform"/> then the axes, for meshes built in data
        /// units. It has the restrictions of <see cref="IAxes3D.DataToWorld"/>; <see cref="MeshToClip"/> has none.
        /// </summary>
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
            Affine3D m;
            return TryGetModel(out m) ? Apply(m, bodyPoint) : bodyPoint;
        }

        // on the logarithms where an axis has them
        private Coordinates3D Apply(Affine3D m, Coordinates3D point)
        {
            Vector3d o = PlotAxes3D.MeshOrigin(Axes);
            Coordinates3D p = Axes.ToMesh(point);
            Vector3d q = m.Apply(new Vector3d(p.X + o.X, p.Y + o.Y, p.Z + o.Z));
            return Axes.FromMesh(new Coordinates3D(q.X - o.X, q.Y - o.Y, q.Z - o.Z));
        }

        /// <summary>
        /// The limits grown to include a point of the data, if the axes can show it (a logarithmic axis has no zero nor
        /// negative values). Use it in <see cref="GetAxisLimits"/>.
        /// </summary>
        protected AxisLimits3D Include(AxisLimits3D limits, double x, double y, double z)
        {
            return CanShow(Axes.XAxis, x) && CanShow(Axes.YAxis, y) && CanShow(Axes.ZAxis, z) ? limits.Expanded(x, y, z) : limits;
        }

        private static bool CanShow(IAxis3D axis, double value) { return value > 0 || axis == null || axis.Scale == AxisScaleType.Linear; }

        /// <summary>The values along one axis in mesh units (<see cref="IAxis3D.ToMesh"/>): a new array.</summary>
        protected static double[] ToMesh(IAxis3D axis, double[] values)
        {
            var mapped = new double[values.Length];
            for (int i = 0; i < values.Length; i++) mapped[i] = axis != null ? axis.ToMesh(values[i]) : values[i];
            return mapped;
        }

        /// <summary>The values of a grid along one axis in mesh units (<see cref="IAxis3D.ToMesh"/>): a new array.</summary>
        protected static double[,] ToMesh(IAxis3D axis, double[,] values)
        {
            int rows = values.GetLength(0), columns = values.GetLength(1);
            var mapped = new double[rows, columns];
            for (int i = 0; i < rows; i++)
                for (int j = 0; j < columns; j++)
                    mapped[i, j] = axis != null ? axis.ToMesh(values[i, j]) : values[i, j];
            return mapped;
        }

        /// <summary>The positions of points for a mesh, x, y, z of each (<see cref="IAxes3D.ToMesh"/>); what the axes cannot show is NaN.</summary>
        protected float[] ToMeshPositions(IReadOnlyList<Coordinates3D> points)
        {
            var positions = new float[points.Count * 3];
            for (int i = 0; i < points.Count; i++)
            {
                Coordinates3D p = Axes.ToMesh(points[i]);
                positions[i * 3] = (float)p.X; positions[i * 3 + 1] = (float)p.Y; positions[i * 3 + 2] = (float)p.Z;
            }
            return positions;
        }

        /// <summary>Limits of body-frame limits once placed by <see cref="Transform"/>. Return it from <see cref="GetAxisLimits"/>.</summary>
        protected AxisLimits3D ToAxes(AxisLimits3D bodyLimits)
        {
            Affine3D m;
            if (!bodyLimits.IsReal || !TryGetModel(out m)) return bodyLimits;
            var result = AxisLimits3D.NoLimits;
            for (int c = 0; c < 8; c++)
            {
                Coordinates3D p = Apply(m, new Coordinates3D(
                    (c & 1) == 0 ? bodyLimits.XMin : bodyLimits.XMax,
                    (c & 2) == 0 ? bodyLimits.YMin : bodyLimits.YMax,
                    (c & 4) == 0 ? bodyLimits.ZMin : bodyLimits.ZMax));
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
            highlightMesh.Set(ToMeshPositions(new[] { c }));
            // filled, with a black edge, as Scatter2D draws it
            rp.Graphics.Draw(highlightMesh, PrimitiveKind.Points, Axes.MeshToClip, new DrawStyle
            {
                Color = HighlightColor, PointSize = HighlightMarkerSize, PointShape = MarkerShape.FilledCircle,
                Depth = DepthMode.Disabled,
            });
            rp.Graphics.Draw(highlightMesh, PrimitiveKind.Points, Axes.MeshToClip, new DrawStyle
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
        public bool IsPrepared { get { return !geometryDirty && builtFrame == Axes.MeshFrame; } }

        private long builtFrame;
        private int geometryVersion;

        /// <summary>Rebuilds the geometry if it changed since the last build.</summary>
        public void Prepare(RenderPack rp)
        {
            if (IsPrepared) return;
            if (!geometryDirty) Invalidate();   // an axis changed its scale, or the limits went far away
            builtFrame = Axes.MeshFrame;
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
            geometryVersion++;
        }

        /// <summary>
        /// Fills this plottable's <see cref="MeshData"/>: in mesh units (<see cref="IAxes3D.ToMesh"/>), drawn with
        /// <see cref="MeshToClip"/>, or in data units, drawn with <see cref="ModelToClip"/>. Called only when the data changed
        /// (or the scale of an axis) — never because the camera moved. Backends compile the meshes (e.g. into VBOs) when their version changes.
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
            ProjectElements(count);
            for (int i = 0; i < count; i++)
            {
                Pixel p = elementPixels[i];
                if (float.IsNaN(p.X) || !region.Contains(p)) continue;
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
                var points = new List<Coordinates3D>(Selected.Count);
                foreach (int index in Selected)
                {
                    Coordinates3D c = GetElementCoordinates(index);
                    if (Axes.ToMesh(c).AreReal) points.Add(c);   // not one that is not drawn (out of the render range)
                }
                selectionMesh.Set(ToMeshPositions(points));
                selectionDirty = false;
            }

            // a ring with a white halo, as Scatter2D draws it
            var mvp = MeshToClip;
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

        // where each element is on screen (NaN: nowhere) and how deep, kept until the data or the view changes; the index
        // finds those near a pixel, so moving the mouse over a dense plot does not look at every element each time
        private Pixel[] elementPixels;
        private double[] elementDepths;
        private ScreenIndex elementIndex;
        private Matrix4x4 elementsToClip;
        private ScottPlot.PixelSize elementsSize;
        private int elementsVersion = -1;

        /// <summary>Fewer elements than this are looked at one by one.</summary>
        private const int IndexedCount = 512;

        private void ProjectElements(int count)
        {
            Matrix4x4 toClip = MeshToClip;
            SceneTransform scene = Axes.Scene;
            if (elementPixels != null && elementPixels.Length == count && elementsVersion == geometryVersion
                && toClip == elementsToClip && SameSize(scene.Size, elementsSize)) return;
            var pixels = new Pixel[count];
            var depths = new double[count];
            for (int i = 0; i < count; i++)
            {
                pixels[i] = new Pixel(float.NaN, float.NaN);
                Coordinates3D c = GetElementCoordinates(i);
                if (!c.AreReal) continue;
                c = Axes.ToMesh(c);
                Pixel p;
                if (!c.AreReal || !scene.Project(toClip, c.X, c.Y, c.Z, out p)) continue;
                Vector4 clip = MathUtil.Transform(new Vector4((float)c.X, (float)c.Y, (float)c.Z, 1f), toClip);
                pixels[i] = p;
                depths[i] = clip.Z / clip.W;
            }
            elementPixels = pixels;
            elementDepths = depths;
            elementIndex = null;
            elementsToClip = toClip;
            elementsSize = scene.Size;
            elementsVersion = geometryVersion;
        }

        private static bool SameSize(ScottPlot.PixelSize a, ScottPlot.PixelSize b) { return a.Width == b.Width && a.Height == b.Height; }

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

            ProjectElements(count);
            List<int> near = null;
            if (count >= IndexedCount && tolerance <= ScreenIndex.Margin)
            {
                if (elementIndex == null)
                {
                    var xs = new float[count];
                    var ys = new float[count];
                    for (int i = 0; i < count; i++) { xs[i] = elementPixels[i].X; ys[i] = elementPixels[i].Y; }
                    elementIndex = new ScreenIndex(xs, xs, ys, ys, elementsSize.Width, elementsSize.Height);
                }
                near = elementIndex.Near(pixel.X, pixel.Y, tolerance);
            }

            int best = -1;
            float bestDistance = tolerance;
            double bestDepth = 0;

            for (int k = 0, candidates = near != null ? near.Count : count; k < candidates; k++)
            {
                int i = near != null ? near[k] : k;
                Pixel p = elementPixels[i];
                float d = p.DistanceFrom(pixel);
                if (!(d <= bestDistance)) continue;   // too far, or not on screen (NaN)
                double depth = elementDepths[i];
                if (d == bestDistance && best >= 0 && depth >= bestDepth) continue;
                if (Occlusion != null && Occlusion.IsOccluded(p, depth)) continue;
                bestDistance = d;
                best = i;
                bestDepth = depth;
            }
            if (best < 0) return null;
            return new HitTestResult(this, best, ToAxes(GetElementCoordinates(best)), bestDistance, bestDepth, ElementKind);
        }

        private MeshData depthMesh;
        private int depthMeshVersion = -1;
        private ScottPlot.PixelSize depthSize;
        private Matrix4x4 depthToClip;
        private Pixel[] depthPixels;
        private double[] depthValues;
        private bool[] depthValid;
        private ScreenIndex depthIndex;   // of the triangles

        private ScreenIndex IndexTriangles(MeshData mesh)
        {
            int n = mesh.ElementCount / 3;
            var x0 = new float[n]; var x1 = new float[n]; var y0 = new float[n]; var y1 = new float[n];
            for (int t = 0; t < n; t++)
            {
                int a = mesh.GetIndex(3 * t), b = mesh.GetIndex(3 * t + 1), c = mesh.GetIndex(3 * t + 2);
                if (!depthValid[a] || !depthValid[b] || !depthValid[c]) { x0[t] = x1[t] = y0[t] = y1[t] = float.NaN; continue; }
                Pixel pa = depthPixels[a], pb = depthPixels[b], pc = depthPixels[c];
                x0[t] = Math.Min(pa.X, Math.Min(pb.X, pc.X)); x1[t] = Math.Max(pa.X, Math.Max(pb.X, pc.X));
                y0[t] = Math.Min(pa.Y, Math.Min(pb.Y, pc.Y)); y1[t] = Math.Max(pa.Y, Math.Max(pb.Y, pc.Y));
            }
            return new ScreenIndex(x0, x1, y0, y1, depthSize.Width, depthSize.Height);
        }

        /// <summary>
        /// Depth of the nearest triangle of <paramref name="mesh"/> (in mesh units) under the pixel.
        /// Projected vertices are cached until the mesh or the scene changes.
        /// </summary>
        protected bool TryGetFrontDepth(MeshData mesh, Pixel pixel, out double depth)
        {
            int triangle;
            Coordinates3D point;
            return TryGetFrontTriangle(mesh, pixel, out depth, out triangle, out point);
        }

        /// <summary>
        /// The nearest triangle of <paramref name="mesh"/> (in mesh units) under the pixel, its depth there and the point of the
        /// data (body frame) it shows.
        /// </summary>
        protected bool TryGetFrontTriangle(MeshData mesh, Pixel pixel, out double depth, out int triangle, out Coordinates3D point)
        {
            triangle = -1;
            point = new Coordinates3D();
            depth = double.MaxValue;
            if (mesh == null || mesh.IsEmpty || Axes == null || Axes.Scene == null) return false;
            Matrix4x4 toClip = MeshToClip;
            SceneTransform scene = Axes.Scene;
            if (!ReferenceEquals(mesh, depthMesh) || mesh.Version != depthMeshVersion || !SameSize(scene.Size, depthSize) || toClip != depthToClip)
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
                depthMesh = mesh; depthMeshVersion = mesh.Version; depthSize = scene.Size; depthToClip = toClip;
                depthIndex = null;
            }

            bool found = false;
            double f0 = 0, f1 = 0, f2 = 0;
            int count = mesh.ElementCount;
            List<int> near = null;
            if (count / 3 >= IndexedCount)
            {
                if (depthIndex == null) depthIndex = IndexTriangles(mesh);
                near = depthIndex.Near(pixel.X, pixel.Y, 0);
            }
            for (int t = 0, candidates = near != null ? near.Count : count / 3; t < candidates; t++)
            {
                int e = 3 * (near != null ? near[t] : t);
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
                if (!(z < depth)) continue;
                depth = z;
                found = true;
                triangle = e / 3;
                f0 = w0; f1 = w1; f2 = w2;
            }
            if (found)
            {
                Vector3 p = mesh.GetPosition(mesh.GetIndex(3 * triangle)) * (float)f0 + mesh.GetPosition(mesh.GetIndex(3 * triangle + 1)) * (float)f1
                          + mesh.GetPosition(mesh.GetIndex(3 * triangle + 2)) * (float)f2;
                point = Axes.FromMesh(new Coordinates3D(p.X, p.Y, p.Z));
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
