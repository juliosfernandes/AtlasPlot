using OpenTK;
using OpenTK.Graphics.OpenGL4;
using Plot3D.Rendering;

namespace Plot3D.RenderActions
{
    /// <summary>Small XYZ triad in a corner showing the current camera orientation.</summary>
    public class RenderOrientationGizmo : IRenderAction, IGpuResource
    {
        private readonly GpuMesh mesh = new GpuMesh(3, 4);
        private bool uploaded;

        public bool IsVisible { get; set; } = true;
        public int SizePx { get; set; } = 90;
        public int MarginPx { get; set; } = 8;
        public float LineWidth { get; set; } = 2f;

        public Color XColor { get; set; } = Colors.Red;
        public Color YColor { get; set; } = Colors.Green;
        public Color ZColor { get; set; } = Colors.Blue;

        public void Render(RenderPack rp)
        {
            if (!IsVisible || rp.Size.Width < SizePx * 2 || rp.Size.Height < SizePx * 2) return;

            if (!uploaded)
            {
                var data = new float[6 * 7];
                int k = 0;
                AddAxis(data, ref k, Vector3.UnitX, XColor);
                AddAxis(data, ref k, Vector3.UnitY, YColor);
                AddAxis(data, ref k, Vector3.UnitZ, ZColor);
                mesh.SetVertices(data);
                uploaded = true;
            }

            // rotation only, orthographic, drawn in a small bottom-left viewport
            Matrix4 mvp = rp.Scene.View.ClearTranslation() * Matrix4.CreateOrthographic(2.6f, 2.6f, -10f, 10f);

            GL.Viewport(MarginPx, MarginPx, SizePx, SizePx);
            GL.Disable(EnableCap.DepthTest);
            var shader = rp.Shaders.VertexColor;
            shader.Use();
            shader.Set("uMvp", mvp);
            shader.Set("uRoundPoints", 0);
            shader.Set("uPointSize", 1f);
            shader.Set("uOverrideColor", Colors.Transparent);
            GL.LineWidth(LineWidth);
            mesh.Draw(PrimitiveType.Lines);
            GL.LineWidth(1f);
            GL.Viewport(0, 0, rp.Size.Width, rp.Size.Height);

            DrawLetter(rp, mvp, Vector3.UnitX * 1.18f, "X", XColor);
            DrawLetter(rp, mvp, Vector3.UnitY * 1.18f, "Y", YColor);
            DrawLetter(rp, mvp, Vector3.UnitZ * 1.18f, "Z", ZColor);
            GL.Enable(EnableCap.DepthTest);
        }

        private void DrawLetter(RenderPack rp, Matrix4 mvp, Vector3 tip, string text, Color color)
        {
            Vector4 clip = MathUtil.Transform(new Vector4(tip, 1f), mvp);
            float px = MarginPx + (clip.X / clip.W + 1f) * 0.5f * SizePx;
            float py = rp.Size.Height - MarginPx - (clip.Y / clip.W + 1f) * 0.5f * SizePx;
            rp.Labels.DrawText(rp, text, new Pixel(px, py), 12f, color, Alignment.MiddleCenter);
        }

        private static void AddAxis(float[] data, ref int k, Vector3 axis, Color color)
        {
            Vector4 c = color.ToVector4();
            foreach (var p in new[] { Vector3.Zero, axis })
            {
                data[k++] = p.X; data[k++] = p.Y; data[k++] = p.Z;
                data[k++] = c.X; data[k++] = c.Y; data[k++] = c.Z; data[k++] = c.W;
            }
        }

        public void ReleaseGpuResources()
        {
            mesh.Dispose();
            uploaded = false;
        }
    }
}
