using System;
using System.Collections.Generic;
using ScottPlot.Colormaps;
using AtlasPlot.Plot3D.Plottables;
using AtlasPlot.Plot3D.Rendering;
using AtlasPlot.Plot3D;
using Color = ScottPlot.Color;
using Pixel = ScottPlot.Pixel;
using CoordinateRange = ScottPlot.CoordinateRange;
using IColormap = ScottPlot.IColormap;
using Colormap = ScottPlot.Colormap;
using LegendItem = ScottPlot.LegendItem;

namespace AtlasPlot.Cookbook
{
    /// <summary>How the arrows of a <see cref="Quiver3D"/> are sized.</summary>
    public enum ArrowSizeMode
    {
        /// <summary>Length = vector × <see cref="Quiver3D.Scale"/>, in data units: a velocity drawn to the model's scale (zooms with it).</summary>
        Data,

        /// <summary>Length in screen pixels (<see cref="Quiver3D.ArrowLengthPx"/>), the same at any zoom; color shows the magnitude.</summary>
        Pixels,
    }

    /// <summary>
    /// Example of a user-defined plottable: a 3D vector field drawn as arrows colored by magnitude.
    /// <para>
    /// Plottable3DBase does the bookkeeping (visibility, axes, legend text, geometry caching, selection and hover
    /// drawing). A subclass only says what its data limits are, how to build its geometry (in data units, once per
    /// data change) and how to draw it (every frame, through <c>rp.Graphics</c>, so it works with OpenGL, SVG, Skia
    /// and PDF). Implementing <see cref="IHitTestable"/>/<see cref="ISelectable"/> adds hover and click selection.
    /// </para>
    /// </summary>
    public class Quiver3D : Plottable3DBase, IHitTestable, ISelectable, IHasColorAxis
    {
        private readonly MeshData arrows = new MeshData();
        private Coordinates3D[] origins;
        private Coordinates3D[] vectors;

        public Quiver3D(Coordinates3D[] origins, Coordinates3D[] vectors)
        {
            SetData(origins, vectors);
        }

        /// <summary>Arrow length = vector × Scale (data units), in <see cref="ArrowSizeMode.Data"/> mode.</summary>
        public double Scale { get; set; } = 1;

        /// <summary>Data units (default) or screen pixels.</summary>
        public ArrowSizeMode SizeMode { get; set; } = ArrowSizeMode.Data;

        /// <summary>Arrow length on screen in <see cref="ArrowSizeMode.Pixels"/> mode.</summary>
        public float ArrowLengthPx { get; set; } = 20f;

        /// <summary>In pixel mode, scale each arrow by |v| / max |v| (the longest is <see cref="ArrowLengthPx"/>).</summary>
        public bool PixelLengthByMagnitude { get; set; }

        /// <summary>Arrowhead length as a fraction of the arrow.</summary>
        public double HeadFraction { get; set; } = 0.3;

        public float LineWidth { get; set; } = 1.5f;

        public IColormap Colormap { get; set; } = new Viridis();

        public void SetData(Coordinates3D[] origins, Coordinates3D[] vectors)
        {
            if (origins == null || vectors == null || origins.Length != vectors.Length)
                throw new ArgumentException("origins and vectors must have the same length");
            this.origins = origins;
            this.vectors = vectors;
            ClearSelection();
            Invalidate(); // geometry is rebuilt once, at the start of the next frame
        }

        public CoordinateRange GetColorRange()
        {
            var range = CoordinateRange.NoLimits;
            foreach (var v in vectors) range = range.Including(Length(v));
            return range;
        }

        // 1) data limits: used by autoscale
        public override AxisLimits3D GetAxisLimits()
        {
            var limits = AxisLimits3D.NoLimits;
            for (int i = 0; i < origins.Length; i++)
            {
                Coordinates3D o = origins[i], v = vectors[i];
                limits = limits.Expanded(o.X, o.Y, o.Z);
                if (SizeMode == ArrowSizeMode.Data) limits = limits.Expanded(o.X + v.X * Scale, o.Y + v.Y * Scale, o.Z + v.Z * Scale);
            }
            return limits;
        }

        // 2) geometry, in data units: called only when the data changed, never when the camera moves
        protected override void BuildGeometry()
        {
            // arrows depend on the camera (heads face it; pixel lengths), so they are built in Render
        }

        /// <summary>
        /// Arrow segments in data units. <paramref name="dataLength"/> gives the length of arrow i in data units
        /// (pixel mode: computed from the current projection); null: |v| × Scale.
        /// </summary>
        private void BuildArrows(Func<int, double> dataLength, Func<Coordinates3D, Coordinates3D> viewDirection)
        {
            var positions = new List<float>();
            var colors = new List<float>();
            CoordinateRange range = GetColorRange();

            for (int i = 0; i < origins.Length; i++)
            {
                Coordinates3D o = origins[i], v = vectors[i];
                double length = Length(v);
                if (length <= 0) continue;
                double arrow = dataLength != null ? dataLength(i) : length * Scale;
                if (!(arrow > 0) || double.IsInfinity(arrow)) continue;
                double dx = v.X / length, dy = v.Y / length, dz = v.Z / length;
                var tip = new Coordinates3D(o.X + dx * arrow, o.Y + dy * arrow, o.Z + dz * arrow);

                // the two head segments open perpendicular to both the arrow and the line of sight, so the head
                // always lies in a plane facing the camera (never seen edge-on)
                Coordinates3D view = viewDirection(tip);
                double px = dy * view.Z - dz * view.Y, py = dz * view.X - dx * view.Z, pz = dx * view.Y - dy * view.X;
                double pl = Math.Sqrt(px * px + py * py + pz * pz);
                if (pl < 1e-12) { px = -dy; py = dx; pz = 0; pl = Math.Sqrt(px * px + py * py); if (pl < 1e-12) { px = 1; py = 0; pz = 0; pl = 1; } }
                px /= pl; py /= pl; pz /= pl;
                double h = arrow * HeadFraction;

                Color c = Colormap.GetColor(range.Normalize(length));
                Action<Coordinates3D> add = p =>
                {
                    positions.Add((float)p.X); positions.Add((float)p.Y); positions.Add((float)p.Z);
                    colors.Add(c.R / 255f); colors.Add(c.G / 255f); colors.Add(c.B / 255f); colors.Add(c.A / 255f);
                };

                add(o); add(tip);                                       // shaft
                add(tip); add(new Coordinates3D(tip.X - h * (dx - 0.4 * px), tip.Y - h * (dy - 0.4 * py), tip.Z - h * (dz - 0.4 * pz)));
                add(tip); add(new Coordinates3D(tip.X - h * (dx + 0.4 * px), tip.Y - h * (dy + 0.4 * py), tip.Z - h * (dz + 0.4 * pz)));
            }
            arrows.Set(positions.ToArray(), colors.ToArray());
        }

        /// <summary>
        /// Pixel mode: <see cref="ArrowLengthPx"/> is the length the arrow has on screen when seen face-on (perpendicular
        /// to the line of sight). The scale (pixels per world unit across the view) is measured at each origin with a
        /// short step perpendicular to the line of sight, so the size does not change with zoom, while an arrow that
        /// points towards the camera is foreshortened like any 3D object. (Measuring along the arrow itself made
        /// arrows seen almost end-on stretch without bound.) Recomputed every frame, because it depends on the camera.
        /// </summary>
        private void BuildPixelArrows(RenderPack rp)
        {
            double maxLength = 0;
            foreach (var v in vectors) maxLength = Math.Max(maxLength, Length(v));
            AxisLimits3D limits = GetAxisLimits();
            double span = Math.Max(Math.Max(limits.XSpan, limits.YSpan), Math.Max(limits.ZSpan, 1e-9));
            double step = span * 1e-3;
            System.Numerics.Vector3 scale = Axes.DataScale;   // world units per data unit, per axis
            Func<Coordinates3D, Coordinates3D> viewDirection = ViewDirection(rp);
            BuildArrows(i =>
            {
                Coordinates3D o = origins[i], v = vectors[i];
                double length = Length(v);
                double dx = v.X / length, dy = v.Y / length, dz = v.Z / length;

                // a direction perpendicular to the line of sight (and to the arrow), in data units
                Coordinates3D view = viewDirection(o);
                double px = dy * view.Z - dz * view.Y, py = dz * view.X - dx * view.Z, pz = dx * view.Y - dy * view.X;
                double pl = Math.Sqrt(px * px + py * py + pz * pz);
                if (pl < 1e-12) { px = -view.Y; py = view.X; pz = 0; pl = Math.Sqrt(px * px + py * py); if (pl < 1e-12) { px = 1; py = 0; pz = 0; pl = 1; } }
                px /= pl; py /= pl; pz /= pl;

                Pixel a, b;
                if (!rp.Scene.Project(Axes.DataToClip, o.X, o.Y, o.Z, out a)) return 0;
                if (!rp.Scene.Project(Axes.DataToClip, o.X + px * step, o.Y + py * step, o.Z + pz * step, out b)) return 0;
                double screen = Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Y - a.Y) * (b.Y - a.Y));
                double worldPerp = step * Math.Sqrt(px * px * scale.X * scale.X + py * py * scale.Y * scale.Y + pz * pz * scale.Z * scale.Z);
                if (screen < 1e-9 || worldPerp < 1e-12) return 0;
                double pixelsPerWorld = screen / worldPerp;
                // world length of one data unit along the arrow
                double worldPerData = Math.Sqrt(dx * dx * scale.X * scale.X + dy * dy * scale.Y * scale.Y + dz * dz * scale.Z * scale.Z);

                double wanted = ArrowLengthPx * (PixelLengthByMagnitude && maxLength > 0 ? length / maxLength : 1);
                return wanted / (pixelsPerWorld * worldPerData);
            }, viewDirection);
        }

        /// <summary>
        /// Line of sight at a data point, in data units: the two ends of the clip-space depth range at the point's
        /// screen position, mapped back through the inverse of DataToClip (works for orthographic and perspective
        /// cameras, and for stretched axes).
        /// </summary>
        private Func<Coordinates3D, Coordinates3D> ViewDirection(RenderPack rp)
        {
            System.Numerics.Matrix4x4 toClip = Axes.DataToClip, inverse;
            if (!System.Numerics.Matrix4x4.Invert(toClip, out inverse)) return p => new Coordinates3D(0, 0, 1);
            return p =>
            {
                var clip = System.Numerics.Vector4.Transform(new System.Numerics.Vector4((float)p.X, (float)p.Y, (float)p.Z, 1f), toClip);
                if (Math.Abs(clip.W) < 1e-12f) return new Coordinates3D(0, 0, 1);
                float nx = clip.X / clip.W, ny = clip.Y / clip.W;
                var near = System.Numerics.Vector4.Transform(new System.Numerics.Vector4(nx, ny, -1f, 1f), inverse);
                var far = System.Numerics.Vector4.Transform(new System.Numerics.Vector4(nx, ny, 1f, 1f), inverse);
                double ax = near.X / near.W, ay = near.Y / near.W, az = near.Z / near.W;
                double bx = far.X / far.W - ax, by = far.Y / far.W - ay, bz = far.Z / far.W - az;
                double l = Math.Sqrt(bx * bx + by * by + bz * bz);
                return l > 0 ? new Coordinates3D(bx / l, by / l, bz / l) : new Coordinates3D(0, 0, 1);
            };
        }

        // 3) drawing, every frame: just hand the cached mesh to the backend
        public override void Render(RenderPack rp)
        {
            Prepare(rp); // no-op unless the data changed
            if (SizeMode == ArrowSizeMode.Pixels) BuildPixelArrows(rp);
            else BuildArrows(null, ViewDirection(rp));   // heads face the camera: rebuilt every frame (cheap)
            rp.Graphics.Draw(arrows, PrimitiveKind.Lines, Axes.DataToClip, new DrawStyle { LineWidth = LineWidth });
            RenderInteractionOverlays(rp); // hover ring + selection markers from the base class
        }

        // 4) interaction: elements are the arrow origins
        public HitTestResult HitTest(Pixel pixel, float tolerance)
        {
            return HitTestElements(pixel, tolerance, origins.Length);
        }

        protected override Coordinates3D GetElementCoordinates(int index) { return origins[index]; }

        protected override LegendItem CreateLegendItem()
        {
            return new LegendItem { LabelText = LegendText, LineColor = Colormap.GetColor(0.7), LineWidth = 2 };
        }

        private static double Length(Coordinates3D v) { return Math.Sqrt(v.X * v.X + v.Y * v.Y + v.Z * v.Z); }
    }
}
