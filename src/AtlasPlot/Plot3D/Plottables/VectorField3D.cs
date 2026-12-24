using System;
using System.Collections.Generic;
using System.Numerics;
using AtlasPlot.Plot3D.Extensibility;
using AtlasPlot.Plot3D.Rendering;
using AtlasPlot.Plot3D.TickGenerators;
using Color = ScottPlot.Color;
using Colors = ScottPlot.Colors;
using Pixel = ScottPlot.Pixel;
using CoordinateRange = ScottPlot.CoordinateRange;
using IColormap = ScottPlot.IColormap;
using LineStyle = ScottPlot.LineStyle;
using LegendItem = ScottPlot.LegendItem;

namespace AtlasPlot.Plot3D.Plottables
{
    /// <summary>How the arrows of a <see cref="VectorField3D"/> are sized.</summary>
    public enum ArrowSizing
    {
        /// <summary>Length = vector × <see cref="VectorField3D.Scale"/>, in data units: a velocity drawn to the model's scale, that grows with the zoom.</summary>
        Data,

        /// <summary>Length in screen pixels (<see cref="VectorField3D.ArrowLength"/>), the same at any zoom; the color shows the magnitude.</summary>
        Pixels,
    }

    /// <summary>
    /// Arrows from points along vectors (a velocity, a force, a gradient), colored by their magnitude. Their heads always
    /// face the camera. The origins can be hit, highlighted and selected.
    /// </summary>
    public class VectorField3D : Plottable3DBase, IHasLegendText, IHasColormap, IHasColorAxis, IHitTestable, ISelectable, ISelectableRegion
    {
        private readonly MeshData arrows = new MeshData();
        private IColormap colormap = new ScottPlot.Colormaps.Viridis();
        private bool stale = true;
        private Matrix4x4 builtFor;

        /// <summary>An arrow from each of <paramref name="origins"/> along the vector of the same index; the arrays are used, not copied.</summary>
        public VectorField3D(Coordinates3D[] origins, Coordinates3D[] vectors)
        {
            SetData(origins, vectors);
        }

        /// <summary>Where the arrows start.</summary>
        public Coordinates3D[] Origins { get; private set; }

        /// <summary>The vectors, in data units.</summary>
        public Coordinates3D[] Vectors { get; private set; }

        /// <summary>Replaces the arrows.</summary>
        public void SetData(Coordinates3D[] origins, Coordinates3D[] vectors)
        {
            if (origins == null || vectors == null) throw new ArgumentNullException();
            if (origins.Length != vectors.Length) throw new ArgumentException("origins and vectors must have the same length");
            Origins = origins;
            Vectors = vectors;
            ClearSelection();
            Invalidate();
        }

        private double scale = 1;
        private ArrowSizing sizeMode;
        private float arrowLength = 20;
        private bool lengthByMagnitude;
        private float headFraction = 0.3f;

        /// <summary>Data units (the default) or screen pixels.</summary>
        public ArrowSizing SizeMode { get { return sizeMode; } set { sizeMode = value; Invalidate(); } }

        /// <summary>In <see cref="ArrowSizing.Data"/>, what the vectors are multiplied by to be drawn. Default 1.</summary>
        public double Scale { get { return scale; } set { scale = value; Invalidate(); } }

        /// <summary>In <see cref="ArrowSizing.Pixels"/>, the length of an arrow seen from the side. Default 20.</summary>
        public float ArrowLength { get { return arrowLength; } set { arrowLength = value; Invalidate(); } }

        /// <summary>In <see cref="ArrowSizing.Pixels"/>, makes <see cref="ArrowLength"/> that of the longest vector and the others shorter in proportion.</summary>
        public bool LengthByMagnitude { get { return lengthByMagnitude; } set { lengthByMagnitude = value; Invalidate(); } }

        /// <summary>The length of the head as a fraction of the arrow. Default 0.3.</summary>
        public float HeadFraction { get { return headFraction; } set { headFraction = value; Invalidate(); } }

        /// <summary>The lines of the arrows: their width, in pixels, and their color when <see cref="Colormap"/> is null.</summary>
        public LineStyle LineStyle { get; } = new LineStyle { Width = 1.5f, Color = new Color(40, 40, 40) };

        /// <summary>Colors the arrows by the magnitude of their vectors (Viridis by default); null draws all in the color of <see cref="LineStyle"/>.</summary>
        public IColormap Colormap { get { return colormap; } set { colormap = value; Invalidate(); } }

        private static double Length(Coordinates3D v) { return Math.Sqrt(v.X * v.X + v.Y * v.Y + v.Z * v.Z); }

        /// <inheritdoc/>
        public CoordinateRange GetColorRange()
        {
            var range = CoordinateRange.NoLimits;
            foreach (Coordinates3D v in Vectors) range = range.Including(Length(v));
            return range;
        }

        private Coordinates3D Tip(int i)
        {
            Coordinates3D o = Origins[i], v = Vectors[i];
            return new Coordinates3D(o.X + v.X * scale, o.Y + v.Y * scale, o.Z + v.Z * scale);
        }

        /// <inheritdoc/>
        public override AxisLimits3D GetAxisLimits()
        {
            var limits = AxisLimits3D.NoLimits;
            for (int i = 0; i < Origins.Length; i++)
            {
                limits = Include(limits, Origins[i].X, Origins[i].Y, Origins[i].Z);
                if (sizeMode != ArrowSizing.Data) continue;
                Coordinates3D tip = Tip(i);
                limits = Include(limits, tip.X, tip.Y, tip.Z);
            }
            return ToAxes(limits);
        }

        /// <inheritdoc/>
        protected override void BuildGeometry() { stale = true; }   // the arrows follow the camera: Render builds them

        // in the world box the camera looks at, where distances are those on screen whatever the scales of the axes
        private void BuildArrows(SceneTransform scene)
        {
            CoordinateRange range = GetColorRange();
            var positions = new List<float>();
            List<float> colors = colormap != null ? new List<float>() : null;
            Matrix4x4 toClip = scene.ViewProjection, fromClip;
            if (!Matrix4x4.Invert(toClip, out fromClip)) fromClip = Matrix4x4.Identity;
            for (int i = 0; i < Origins.Length; i++)
            {
                double magnitude = Length(Vectors[i]);
                if (!(magnitude > 0) || double.IsInfinity(magnitude)) continue;
                Vector3 from = Axes.GetWorldPosition(ToAxes(Origins[i])), arrow = Axes.GetWorldPosition(ToAxes(Tip(i))) - from;
                float length = arrow.Length();
                if (!(length > 0) || float.IsInfinity(length)) continue;
                Vector3 direction = arrow / length;
                Vector3 sight = Sight(from, toClip, fromClip);
                Vector3 side = Vector3.Cross(direction, sight);
                if (side.LengthSquared() < 1e-12f) side = Vector3.Cross(direction, Math.Abs(direction.Z) < 0.9f ? Vector3.UnitZ : Vector3.UnitX);
                side = Vector3.Normalize(side);
                if (sizeMode == ArrowSizing.Pixels)
                {
                    // the pixels of a short step across the line of sight: the size there, not shortened by perspective
                    Pixel a, b;
                    const float step = 1e-2f;
                    if (!scene.TryGetPixelFromWorld(from, out a) || !scene.TryGetPixelFromWorld(from + side * step, out b)) continue;
                    float pixels = a.DistanceFrom(b) / step;
                    if (!(pixels > 0)) continue;
                    length = arrowLength * (float)(lengthByMagnitude && range.Max > 0 ? magnitude / range.Max : 1) / pixels;
                }
                Vector3 tip = from + direction * length, back = direction * length * headFraction, spread = side * length * headFraction * 0.4f;
                Add(positions, from); Add(positions, tip);
                Add(positions, tip); Add(positions, tip - back + spread);
                Add(positions, tip); Add(positions, tip - back - spread);
                if (colors == null) continue;
                Color c = colormap.ColorAt(range.Normalize(magnitude));
                for (int k = 0; k < 6; k++) { colors.Add(c.R / 255f); colors.Add(c.G / 255f); colors.Add(c.B / 255f); colors.Add(c.A / 255f); }
            }
            arrows.Set(positions.ToArray(), colors != null ? colors.ToArray() : null);
        }

        // the line of sight through a point, for any projection: between the near and far ends of its pixel
        private static Vector3 Sight(Vector3 point, Matrix4x4 toClip, Matrix4x4 fromClip)
        {
            Vector4 clip = MathUtil.Transform(new Vector4(point, 1), toClip);
            if (Math.Abs(clip.W) < 1e-9f) return Vector3.UnitZ;
            Vector4 near = MathUtil.Transform(new Vector4(clip.X / clip.W, clip.Y / clip.W, -1, 1), fromClip);
            Vector4 far = MathUtil.Transform(new Vector4(clip.X / clip.W, clip.Y / clip.W, 1, 1), fromClip);
            Vector3 d = new Vector3(far.X, far.Y, far.Z) / far.W - new Vector3(near.X, near.Y, near.Z) / near.W;
            return d.LengthSquared() > 0 ? Vector3.Normalize(d) : Vector3.UnitZ;
        }

        private static void Add(List<float> list, Vector3 v) { list.Add(v.X); list.Add(v.Y); list.Add(v.Z); }

        /// <inheritdoc/>
        public override void Render(RenderPack rp)
        {
            Prepare(rp);
            // the arrows depend on the camera, the limits and the transform, all of them in this matrix
            Matrix4x4 view = MeshToClip;
            if (stale || view != builtFor)
            {
                BuildArrows(rp.Scene);
                builtFor = view;
                stale = false;
            }
            if (LineStyle.CanBeRendered && !arrows.IsEmpty)
                rp.Graphics.Draw(arrows, PrimitiveKind.Lines, rp.Scene.ViewProjection, new DrawStyle
                {
                    Color = colormap != null ? (Color?)null : LineStyle.Color, LineWidth = LineStyle.Width, Depth = DepthMode.Normal,
                });
            RenderInteractionOverlays(rp);
        }

        /// <inheritdoc/>
        protected override Coordinates3D GetElementCoordinates(int index) { return Origins[index]; }

        /// <summary>The arrow whose origin is nearest to the pixel.</summary>
        public HitTestResult HitTest(Pixel pixel, float tolerance) { return HitTestElements(pixel, tolerance, Origins.Length); }

        /// <inheritdoc/>
        public void SelectRegion(ScottPlot.PixelRect region, bool deselect) { SelectElementsInRegion(region, deselect, Origins.Length); }

        /// <inheritdoc/>
        protected override LegendItem CreateLegendItem()
        {
            return new LegendItem { LabelText = LegendText, LineColor = colormap != null ? colormap.ColorAt(0.5) : LineStyle.Color, LineWidth = LineStyle.Width };
        }

        /// <inheritdoc/>
        public override void ReleaseGpuResources()
        {
            base.ReleaseGpuResources();
            arrows.Release();
        }
    }
}
