using System.Collections.Generic;
using System.Linq;
using OpenTK;
using OpenTK.Graphics.OpenGL4;

namespace Plot3D.RenderActions
{
    /// <summary>Sets the viewport and default GL state, and clears color + depth.</summary>
    public class ClearCanvas : IRenderAction
    {
        public void Render(RenderPack rp)
        {
            GL.Viewport(0, 0, rp.Size.Width, rp.Size.Height);
            Vector4 bg = rp.Plot.BackgroundColor.ToVector4();
            GL.ClearColor(bg.X, bg.Y, bg.Z, bg.W);

            GL.Enable(EnableCap.DepthTest);
            GL.DepthFunc(DepthFunction.Lequal);
            GL.DepthMask(true);
            GL.Enable(EnableCap.Blend);
            GL.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);
            GL.Enable(EnableCap.ProgramPointSize);
            GL.Enable(EnableCap.Multisample);
            GL.Disable(EnableCap.CullFace);

            GL.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);
        }
    }

    /// <summary>Auto-scales the axes when no limits are defined (first frame, or after plottables changed).</summary>
    public class AutoScaleIfNeeded : IRenderAction
    {
        public void Render(RenderPack rp)
        {
            if (!rp.Plot.Axes.Limits.IsReal)
                rp.Plot.Axes.AutoScale();
        }
    }

    /// <summary>Computes view, projection and data→world matrices and the <see cref="PlotTransform"/> snapshot.</summary>
    public class CalculateTransforms : IRenderAction
    {
        public void Render(RenderPack rp)
        {
            Camera cam = rp.Plot.Camera;
            Matrix4 dataToWorld;
            Vector3 scale;
            rp.Plot.Axes.GetDataToWorld(out dataToWorld, out scale);

            rp.View = cam.GetViewMatrix();
            rp.Projection = cam.GetProjectionMatrix(rp.Size.AspectRatio);
            rp.DataToWorld = dataToWorld;
            rp.NormalScale = new Vector3(1f / scale.X, 1f / scale.Y, 1f / scale.Z);
            rp.Eye = cam.Eye;
            rp.LightDirection = Vector3.Normalize(cam.Eye - cam.Target);
            rp.Transform = new PlotTransform(rp.Size, dataToWorld, rp.View, rp.Projection, rp.Eye);
        }
    }

    /// <summary>Renders visible plottables that are not transparent, in list order.</summary>
    public class RenderPlottables : IRenderAction
    {
        public void Render(RenderPack rp)
        {
            foreach (var p in rp.Plot.PlottableList)
            {
                if (!p.IsVisible) continue;
                var t = p as ITransparent;
                if (t != null && t.IsTransparent) continue;
                p.Render(rp);
            }
        }
    }

    /// <summary>Renders transparent plottables back-to-front with depth writes disabled.</summary>
    public class RenderTransparentPlottables : IRenderAction
    {
        public void Render(RenderPack rp)
        {
            var transparent = new List<IPlottable3D>();
            foreach (var p in rp.Plot.PlottableList)
            {
                var t = p as ITransparent;
                if (p.IsVisible && t != null && t.IsTransparent) transparent.Add(p);
            }
            if (transparent.Count == 0) return;

            var sorted = transparent.OrderByDescending(p => DistanceToEye(rp, p)).ToList();

            GL.DepthMask(false);
            foreach (var p in sorted) p.Render(rp);
            GL.DepthMask(true);
        }

        private static float DistanceToEye(RenderPack rp, IPlottable3D p)
        {
            var limits = p.GetAxisLimits();
            if (!limits.IsReal || rp.Transform == null) return 0f;
            Vector3 center = rp.Transform.DataToWorldPoint(limits.Center);
            return (center - rp.Eye).Length;
        }
    }

    /// <summary>Screen-space pass for plottables implementing <see cref="IHasOverlay"/>.</summary>
    public class RenderPlottableOverlays : IRenderAction
    {
        public void Render(RenderPack rp)
        {
            GL.Disable(EnableCap.DepthTest);
            foreach (var p in rp.Plot.PlottableList)
            {
                var overlay = p as IHasOverlay;
                if (p.IsVisible && overlay != null) overlay.RenderOverlay(rp);
            }
            GL.Enable(EnableCap.DepthTest);
        }
    }
}
