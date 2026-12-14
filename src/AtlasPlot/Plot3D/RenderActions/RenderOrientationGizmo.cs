using System.Numerics;
using AtlasPlot.Plot3D.Rendering;
using Color = ScottPlot.Color;
using Colors = ScottPlot.Colors;
using Pixel = ScottPlot.Pixel;
using Alignment = ScottPlot.Alignment;
using AtlasPlot.Plot3D.Extensibility;

namespace AtlasPlot.Plot3D.RenderActions
{
    /// <summary>Small XYZ triad in a corner showing the current camera orientation.</summary>
    public class RenderOrientationGizmo : IRenderAction, IGpuResource
    {
        private readonly MeshData mesh = new MeshData();

        /// <summary>False to hide the gizmo.</summary>
        public bool IsVisible { get; set; } = true;
        /// <summary>Size of the gizmo, in pixels.</summary>
        public int SizePx { get; set; } = 90;
        /// <summary>Space between the gizmo and the corner, in pixels.</summary>
        public int MarginPx { get; set; } = 8;
        /// <summary>Width of the axis lines, in pixels.</summary>
        public float LineWidth { get; set; } = 2f;

        /// <summary>Color of the X arrow.</summary>
        public Color XColor { get; set; } = new Color(214, 39, 40);
        /// <summary>Color of the Y arrow.</summary>
        public Color YColor { get; set; } = new Color(44, 160, 44);
        /// <summary>Color of the Z arrow.</summary>
        public Color ZColor { get; set; } = new Color(31, 119, 180);

        /// <inheritdoc/>
        public void Render(RenderPack rp)
        {
            if (!IsVisible || rp.Scene == null || rp.Size.Width < SizePx * 2 || rp.Size.Height < SizePx * 2) return;

            if (mesh.IsEmpty)
            {
                var positions = new float[] { 0, 0, 0, 1, 0, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 0, 1 };
                var colors = new float[6 * 4];
                Color[] axisColors = { XColor, XColor, YColor, YColor, ZColor, ZColor };
                for (int i = 0; i < 6; i++)
                {
                    Vector4 c = axisColors[i].ToVector4();
                    colors[i * 4] = c.X; colors[i * 4 + 1] = c.Y; colors[i * 4 + 2] = c.Z; colors[i * 4 + 3] = c.W;
                }
                mesh.Set(positions, colors);
            }

            // rotation only, orthographic, drawn in a small bottom-left viewport
            Matrix4x4 mvp = MathUtil.WithoutTranslation(rp.Scene.View) * MathUtil.Orthographic(2.6f, 2.6f, -10f, 10f);
            int top = (int)rp.Size.Height - MarginPx - SizePx;

            rp.Graphics.SetViewport(MarginPx, top, SizePx, SizePx);
            rp.Graphics.Draw(mesh, PrimitiveKind.Lines, mvp, new DrawStyle { LineWidth = LineWidth, Depth = DepthMode.Disabled });
            rp.Graphics.ResetViewport();

            DrawLetter(rp, mvp, top, Vector3.UnitX * 1.18f, "X", XColor);
            DrawLetter(rp, mvp, top, Vector3.UnitY * 1.18f, "Y", YColor);
            DrawLetter(rp, mvp, top, Vector3.UnitZ * 1.18f, "Z", ZColor);
        }

        private void DrawLetter(RenderPack rp, Matrix4x4 mvp, int top, Vector3 tip, string text, Color color)
        {
            Vector4 clip = MathUtil.Transform(new Vector4(tip, 1f), mvp);
            float px = MarginPx + (clip.X / clip.W + 1f) * 0.5f * SizePx;
            float py = top + (1f - clip.Y / clip.W) * 0.5f * SizePx;
            rp.DrawText(text, new Pixel(px, py), 12f, color, Alignment.MiddleCenter);
        }

        /// <inheritdoc/>
        public void ReleaseGpuResources()
        {
            mesh.Release();
        }
    }
}
