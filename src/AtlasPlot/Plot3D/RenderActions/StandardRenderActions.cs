using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using PixelSize = ScottPlot.PixelSize;
using AtlasPlot.Plot3D.Extensibility;

// Render actions named after their ScottPlot 5 counterparts where one exists.
namespace AtlasPlot.Plot3D.RenderActions
{
    /// <summary>Clears the canvas with the figure background color.</summary>
    internal class ClearCanvas : IRenderAction
    {
        /// <inheritdoc/>
        public void Render(RenderPack rp)
        {
            rp.Graphics.Clear(rp.Plot.Background);
        }
    }

    /// <summary>Gives plottables with null axes the plot's default axes.</summary>
    internal class ReplaceNullAxesWithDefaults : IRenderAction
    {
        /// <inheritdoc/>
        public void Render(RenderPack rp)
        {
            rp.Plot.Axes.AssignDefaultAxes();
        }
    }

    /// <summary>Auto-scales axes whose range was never set (first frame, or after plottables changed).</summary>
    internal class AutoScaleUnsetAxes : IRenderAction
    {
        /// <inheritdoc/>
        public void Render(RenderPack rp)
        {
            if (rp.Plot.Axes.HasUnsetAxes)
                rp.Plot.Axes.AutoScaleUnset();
        }
    }

    /// <summary>Lets <see cref="IManagesAxisLimits"/> plottables update the limits.</summary>
    internal class ExecutePlottableAxisManagers : IRenderAction
    {
        /// <inheritdoc/>
        public void Render(RenderPack rp)
        {
            foreach (var p in rp.Plot.PlottableList)
            {
                var manager = p as IManagesAxisLimits;
                if (p.IsVisible && manager != null) manager.UpdateAxisLimits(rp.Plot);
            }
        }
    }

    /// <summary>Applies the axis rules (<see cref="AxisManager3D.Rules"/>).</summary>
    internal class ApplyAxisRules : IRenderAction
    {
        /// <inheritdoc/>
        public void Render(RenderPack rp)
        {
            foreach (var rule in rp.Plot.Axes.Rules) rule.Apply(rp);
        }
    }

    /// <summary>
    /// Builds the frame's <see cref="SceneTransform"/> from the camera (the 3D counterpart of ScottPlot's
    /// CalculateLayout) and assigns it to the primary axes and to every plottable's axes.
    /// </summary>
    internal partial class CalculateScene : IRenderAction
    {
        /// <inheritdoc/>
        public void Render(RenderPack rp)
        {
            Camera cam = rp.Plot.Camera;
            var axes = rp.Plot.Axes;

            rp.Camera = new CameraState(cam);
            Padding padding = axes.GetEffectivePadding();
            rp.PlotArea = PrimitiveExtensions.Edges(
                System.Math.Min(padding.Left, rp.Size.Width * 0.4f),
                System.Math.Min(padding.Top, rp.Size.Height * 0.4f),
                rp.Size.Width - System.Math.Min(padding.Right, rp.Size.Width * 0.4f),
                rp.Size.Height - System.Math.Min(padding.Bottom, rp.Size.Height * 0.4f));
            rp.Scene = ComputeScene(rp.Plot, rp.Size);

            rp.Plot.AssignScene(rp.Scene);

            rp.AxesLayout3D = axes.Primary.GetLimits().IsReal ? AxesLayout3D.Compute(axes.Primary) : null;
        }
    }

    /// <summary>
    /// Uploads geometry of <see cref="IPreparable"/> plottables whose data changed. While only the camera
    /// moves, nothing is uploaded and every plottable is drawn from its existing GPU buffers.
    /// </summary>
    internal class PrepareGpuResources : IRenderAction
    {
        /// <inheritdoc/>
        public void Render(RenderPack rp)
        {
            foreach (var p in rp.Plot.PlottableList)
            {
                var preparable = p as IPreparable;
                if (p.IsVisible && preparable != null && !preparable.IsPrepared) preparable.Prepare(rp);
            }
        }
    }

    internal partial class CalculateScene
    {
        /// <summary>
        /// Scene (view and projection, stretch included) the next frame of <paramref name="size"/> pixels would use
        /// for the plot's current camera. Interactions use it to map pixels exactly, without rendering.
        /// </summary>
        public static SceneTransform ComputeScene(Plot plot, PixelSize size)
        {
            Camera cam = plot.Camera;
            var axes = plot.Axes;
            Matrix4x4 projection = cam.GetProjectionMatrix(size.AspectRatio());
            if (axes.FillMode == AxesFillMode.StretchToFill)
                projection = projection * StretchToFill(cam, axes, size, projection);
            else
                projection = projection * FitIntoPlotArea(axes, size);
            var scene = new SceneTransform(size, new CameraState(cam), cam.GetViewMatrix(), projection, axes.BoxAspect, axes.EqualScale, axes.AxisScale);
            scene.LightDirection = plot.Lighting.GetDirection(cam);
            return scene;
        }

        /// <summary>
        /// 2D clip-space transform that maps the projected axis box (camera at the origin, i.e. without pan) onto the
        /// plot area, scaling X and Y independently (MATLAB's stretch-to-fill), then applies the camera zoom around the
        /// plot-area center. Appended to the projection, so everything that projects (rendering, labels, hit tests)
        /// sees the same stretched view.
        /// </summary>
        /// <summary>
        /// Cube mode: uniformly scales and centers the whole view into the plot area (canvas minus the effective
        /// padding), so nothing drawn in the scene overlaps a colorbar or other reserved margins.
        /// </summary>
        public static Matrix4x4 FitIntoPlotArea(AxisManager3D axes, PixelSize size)
        {
            Padding pad = axes.GetEffectivePadding();
            float w = System.Math.Max(size.Width, 1), h = System.Math.Max(size.Height, 1);
            float left = System.Math.Min(pad.Left, w * 0.4f), right = w - System.Math.Min(pad.Right, w * 0.4f);
            float top = System.Math.Min(pad.Top, h * 0.4f), bottom = h - System.Math.Min(pad.Bottom, h * 0.4f);
            float ax0 = 2 * left / w - 1, ax1 = 2 * right / w - 1;
            float ay0 = 1 - 2 * bottom / h, ay1 = 1 - 2 * top / h;
            float s = System.Math.Min((ax1 - ax0) / 2, (ay1 - ay0) / 2);
            return MathUtil.ClipScaleTranslate(s, s, (ax0 + ax1) / 2, (ay0 + ay1) / 2);
        }

        /// <summary>A projection that scales the axis box to fill the plot area, keeping the camera's direction.</summary>
        public static Matrix4x4 StretchToFill(Camera cam, AxisManager3D axes, PixelSize size, Matrix4x4 projection)
        {
            Vector3 half = axes.GetWorldHalfExtents();
            Matrix4x4 viewAtOrigin = MathUtil.LookAt(cam.Eye - cam.Target, Vector3.Zero, Vector3.UnitZ);
            Matrix4x4 toClip = viewAtOrigin * projection;

            float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
            for (int i = 0; i < 8; i++)
            {
                var corner = new Vector4(
                    (i & 1) == 0 ? -half.X : half.X,
                    (i & 2) == 0 ? -half.Y : half.Y,
                    (i & 4) == 0 ? -half.Z : half.Z, 1f);
                Vector4 clip = MathUtil.Transform(corner, toClip);
                if (clip.W <= 1e-6f) continue;
                minX = System.Math.Min(minX, clip.X / clip.W); maxX = System.Math.Max(maxX, clip.X / clip.W);
                minY = System.Math.Min(minY, clip.Y / clip.W); maxY = System.Math.Max(maxY, clip.Y / clip.W);
            }
            if (!(maxX > minX) || !(maxY > minY)) return Matrix4x4.Identity;

            Padding pad = axes.GetEffectivePadding();
            float w = System.Math.Max(size.Width, 1), h = System.Math.Max(size.Height, 1);
            float left = System.Math.Min(pad.Left, w * 0.4f), right = w - System.Math.Min(pad.Right, w * 0.4f);
            float top = System.Math.Min(pad.Top, h * 0.4f), bottom = h - System.Math.Min(pad.Bottom, h * 0.4f);

            // plot area in normalized device coordinates (y up)
            float ax0 = 2 * left / w - 1, ax1 = 2 * right / w - 1;
            float ay0 = 1 - 2 * bottom / h, ay1 = 1 - 2 * top / h;

            float sx = (ax1 - ax0) / (maxX - minX), sy = (ay1 - ay0) / (maxY - minY);
            float tx = ax0 - sx * minX, ty = ay0 - sy * minY;
            if (axes.EqualScale)
            {
                // the projection is already aspect-correct, so equal clip-space factors keep one pixel scale on both
                // screen directions: fit the largest undistorted image, centered in the plot area
                float s = System.Math.Min(sx, sy);
                sx = s; sy = s;
                tx = (ax0 + ax1) / 2 - sx * (minX + maxX) / 2;
                ty = (ay0 + ay1) / 2 - sy * (minY + maxY) / 2;
            }
            else
            {
                // limit the distortion: on a tall or wide area (phones) stretching each screen direction to fill it
                // made the box very thin or very flat; beyond MaxStretch the image keeps its proportions, centered
                float m = System.Math.Max(1f, axes.MaxStretch);
                if (sx > sy * m) { sx = sy * m; tx = (ax0 + ax1) / 2 - sx * (minX + maxX) / 2; }
                else if (sy > sx * m) { sy = sx * m; ty = (ay0 + ay1) / 2 - sy * (minY + maxY) / 2; }
            }
            float k = (float)cam.StretchZoom, cx = (ax0 + ax1) / 2, cy = (ay0 + ay1) / 2;

            // row-vector convention: x' = x * M00 + w * M30 (works for perspective too, since it acts before the divide)
            return MathUtil.ClipScaleTranslate(k * sx, k * sy, k * (tx - cx) + cx, k * (ty - cy) + cy);
        }
    }

    /// <summary>Computes the ticks of every axis for the current limits.</summary>
    internal class RegenerateTicks : IRenderAction
    {
        /// <inheritdoc/>
        public void Render(RenderPack rp)
        {
            foreach (var axis in rp.Plot.Axes.GetAllAxes()) axis.RegenerateTicks();
        }
    }

    /// <summary>Draws the grids that go beneath the plottables.</summary>
    internal class RenderGridsBelowPlottables : IRenderAction
    {
        /// <inheritdoc/>
        public void Render(RenderPack rp)
        {
            foreach (var grid in rp.Plot.Axes.Grids)
                if (grid.IsVisible && grid.IsBeneathPlottables) grid.Render(rp);
        }
    }

    /// <summary>Draws the grids that go above the plottables.</summary>
    internal class RenderGridsAbovePlottables : IRenderAction
    {
        /// <inheritdoc/>
        public void Render(RenderPack rp)
        {
            foreach (var grid in rp.Plot.Axes.Grids)
                if (grid.IsVisible && !grid.IsBeneathPlottables) grid.Render(rp);
        }
    }

    /// <summary>
    /// Renders visible plottables one z-order after another (<see cref="Plottables.Plottable3DBase.ZOrder"/>, lowest
    /// first): in each, opaque ones in list order, then transparent ones back-to-front (transparent plottables draw
    /// with <see cref="Rendering.DepthMode.ReadOnly"/>).
    /// </summary>
    internal class RenderPlottables : IRenderAction
    {
        /// <inheritdoc/>
        public void Render(RenderPack rp)
        {
            var visible = rp.Plot.PlottableList.Where(p => p.IsVisible).ToList();
            foreach (IGrouping<int, IPlottable3D> layer in visible.GroupBy(ZOrderOf).OrderBy(g => g.Key))
            {
                rp.Graphics.ZOrder = layer.Key;
                var transparent = new List<IPlottable3D>();
                foreach (var p in layer)
                {
                    p.Axes.Scene = rp.Scene; // as ScottPlot assigns Axes.DataRect before Render
                    var t = p as ITransparent;
                    if (t != null && t.IsTransparent) transparent.Add(p);
                    else rp.Guard(p, () => p.Render(rp));
                }
                foreach (var p in transparent.OrderByDescending(p => DistanceToEye(rp, p)))
                    rp.Guard(p, () => p.Render(rp));
            }
            rp.Graphics.ZOrder = 0;
        }

        internal static int ZOrderOf(IPlottable3D p)
        {
            var b = p as Plottables.Plottable3DBase;
            return b != null ? b.ZOrder : 0;
        }

        private static float DistanceToEye(RenderPack rp, IPlottable3D p)
        {
            AxisLimits3D limits = p.GetAxisLimits();
            if (!limits.IsReal) return 0f;
            Vector3 center = p.Axes.GetWorldPosition(limits.Center);
            return rp.Camera.DistanceTo(center);
        }
    }

    /// <summary>Axis lines, tick labels and titles (axes are panels, drawn here, never as plottables).</summary>
    internal class RenderPanels : IRenderAction
    {
        /// <inheritdoc/>
        public void Render(RenderPack rp)
        {
            if (rp.AxesLayout3D == null) return;

            foreach (var panel in rp.Plot.Axes.GetPanels())
                if (panel.IsVisible) panel.Render(rp, rp.Plot.Axes.Primary, rp.AxesLayout3D);
        }
    }

    /// <summary>Draws the legend.</summary>
    internal class RenderLegends : IRenderAction
    {
        /// <inheritdoc/>
        public void Render(RenderPack rp)
        {
            rp.Plot.Legend.Render(rp);
        }
    }

    /// <summary>
    /// Calls <see cref="IRenderLast.RenderLast"/> on plottables, in z-order (they should draw with DepthMode.Disabled).
    /// </summary>
    internal class RenderPlottablesLast : IRenderAction
    {
        /// <inheritdoc/>
        public void Render(RenderPack rp)
        {
            // in z-order, like the plottables themselves (OrderBy is stable: list order within a z-order)
            foreach (var p in rp.Plot.PlottableList.OrderBy(RenderPlottables.ZOrderOf))
            {
                var last = p as IRenderLast;
                if (p.IsVisible && last != null) rp.Guard(p, () => last.RenderLast(rp));
            }
        }
    }

    /// <summary>Draws <see cref="Plot.Overlays"/>, the screen layer over everything (title, player bar, HUD).</summary>
    internal class RenderOverlays : IRenderAction
    {
        /// <inheritdoc/>
        public void Render(RenderPack rp)
        {
            foreach (var overlay in rp.Plot.Overlays.ToArray())
            {
                var plottable = overlay as IPlottable3D;
                if (plottable == null || plottable.IsVisible) overlay.RenderLast(rp);
            }
            if (rp.Failures != null)
                new Plottables.Annotation(string.Join("\n", rp.Failures.Distinct()), ScottPlot.Alignment.LowerLeft).RenderLast(rp);
        }
    }
}
