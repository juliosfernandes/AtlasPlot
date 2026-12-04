using System.Collections.Generic;
using System.Linq;
using OpenTK;

// Render actions named after their ScottPlot 5 counterparts where one exists.
namespace Plot3D.RenderActions
{
    /// <summary>Clears the canvas with the figure background color.</summary>
    public class ClearCanvas : IRenderAction
    {
        public void Render(RenderPack rp)
        {
            rp.Graphics.Clear(rp.Plot.FigureBackgroundColor);
        }
    }

    /// <summary>Gives plottables with null axes the plot's default axes.</summary>
    public class ReplaceNullAxesWithDefaults : IRenderAction
    {
        public void Render(RenderPack rp)
        {
            var axes = rp.Plot.Axes;
            foreach (var p in rp.Plot.PlottableList)
            {
                if (p.Axes == null) p.Axes = new Axes3D();
                if (p.Axes.XAxis == null) p.Axes.XAxis = axes.XAxis;
                if (p.Axes.YAxis == null) p.Axes.YAxis = axes.YAxis;
                if (p.Axes.ZAxis == null) p.Axes.ZAxis = axes.ZAxis;
            }
        }
    }

    /// <summary>Auto-scales axes whose range was never set (first frame, or after plottables changed).</summary>
    public class AutoScaleUnsetAxes : IRenderAction
    {
        public void Render(RenderPack rp)
        {
            if (rp.Plot.Axes.HasUnsetAxes)
                rp.Plot.Axes.AutoScaleUnset();
        }
    }

    /// <summary>Lets <see cref="IManagesAxisLimits"/> plottables update the limits.</summary>
    public class ExecutePlottableAxisManagers : IRenderAction
    {
        public void Render(RenderPack rp)
        {
            foreach (var p in rp.Plot.PlottableList)
            {
                var manager = p as IManagesAxisLimits;
                if (p.IsVisible && manager != null) manager.UpdateAxisLimits(rp.Plot);
            }
        }
    }

    public class ApplyAxisRules : IRenderAction
    {
        public void Render(RenderPack rp)
        {
            foreach (var rule in rp.Plot.Axes.Rules) rule.Apply(rp);
        }
    }

    /// <summary>
    /// Builds the frame's <see cref="SceneTransform"/> from the camera (the 3D counterpart of ScottPlot's
    /// CalculateLayout) and assigns it to the primary axes and to every plottable's axes.
    /// </summary>
    public class CalculateScene : IRenderAction
    {
        public void Render(RenderPack rp)
        {
            Camera cam = rp.Plot.Camera;
            var axes = rp.Plot.Axes;

            rp.Camera = new CameraState(cam);
            rp.Scene = new SceneTransform(
                rp.Size,
                rp.Camera,
                cam.GetViewMatrix(),
                cam.GetProjectionMatrix(rp.Size.AspectRatio),
                axes.BoxAspect,
                axes.EqualScale);

            rp.Plot.AssignScene(rp.Scene);

            rp.AxesLayout = axes.Primary.GetLimits().IsReal ? AxesLayout.Compute(axes.Primary) : null;
        }
    }

    /// <summary>
    /// Uploads geometry of <see cref="IPreparable"/> plottables whose data changed. While only the camera
    /// moves, nothing is uploaded and every plottable is drawn from its existing GPU buffers.
    /// </summary>
    public class PrepareGpuResources : IRenderAction
    {
        public void Render(RenderPack rp)
        {
            foreach (var p in rp.Plot.PlottableList)
            {
                var preparable = p as IPreparable;
                if (p.IsVisible && preparable != null && !preparable.IsPrepared) preparable.Prepare(rp);
            }
        }
    }

    public class RegenerateTicks : IRenderAction
    {
        public void Render(RenderPack rp)
        {
            foreach (var axis in rp.Plot.Axes.GetAllAxes()) axis.RegenerateTicks();
        }
    }

    public class RenderGridsBelowPlottables : IRenderAction
    {
        public void Render(RenderPack rp)
        {
            foreach (var grid in rp.Plot.Axes.Grids)
                if (grid.IsVisible && grid.IsBeneathPlottables) grid.Render(rp);
        }
    }

    public class RenderGridsAbovePlottables : IRenderAction
    {
        public void Render(RenderPack rp)
        {
            foreach (var grid in rp.Plot.Axes.Grids)
                if (grid.IsVisible && !grid.IsBeneathPlottables) grid.Render(rp);
        }
    }

    /// <summary>
    /// Renders visible plottables: opaque ones in list order, then transparent ones back-to-front
    /// (transparent plottables draw with <see cref="Rendering.DepthMode.ReadOnly"/>).
    /// </summary>
    public class RenderPlottables : IRenderAction
    {
        public void Render(RenderPack rp)
        {
            var transparent = new List<IPlottable3D>();

            foreach (var p in rp.Plot.PlottableList)
            {
                if (!p.IsVisible) continue;
                p.Axes.Scene = rp.Scene; // as ScottPlot assigns Axes.DataRect before Render
                var t = p as ITransparent;
                if (t != null && t.IsTransparent) transparent.Add(p);
                else p.Render(rp);
            }

            if (transparent.Count == 0) return;

            foreach (var p in transparent.OrderByDescending(p => DistanceToEye(rp, p)))
                p.Render(rp);
        }

        private static float DistanceToEye(RenderPack rp, IPlottable3D p)
        {
            AxisLimits3D limits = p.GetAxisLimits();
            if (!limits.IsReal) return 0f;
            Vector3 center = p.Axes.GetWorldPosition(limits.CenterCoordinates);
            return rp.Camera.DistanceTo(center);
        }
    }

    /// <summary>Axis lines, tick labels and titles (axes are panels, drawn here, never as plottables).</summary>
    public class RenderPanels : IRenderAction
    {
        public void Render(RenderPack rp)
        {
            if (rp.AxesLayout == null) return;

            foreach (var panel in rp.Plot.Axes.GetPanels())
                if (panel.IsVisible) panel.Render(rp, rp.Plot.Axes.Primary, rp.AxesLayout);
        }
    }

    public class RenderLegends : IRenderAction
    {
        public void Render(RenderPack rp)
        {
            rp.Plot.Legend.Render(rp);
        }
    }

    /// <summary>Calls <see cref="IRenderLast.RenderLast"/> on plottables (they should draw with DepthMode.Disabled).</summary>
    public class RenderPlottablesLast : IRenderAction
    {
        public void Render(RenderPack rp)
        {
            foreach (var p in rp.Plot.PlottableList)
            {
                var last = p as IRenderLast;
                if (p.IsVisible && last != null) last.RenderLast(rp);
            }
        }
    }
}
