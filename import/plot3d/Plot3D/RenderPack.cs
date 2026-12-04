using System.Diagnostics;
using OpenTK;
using Plot3D.Rendering;

namespace Plot3D
{
    /// <summary>
    /// Everything a render action or renderable needs for the current frame. Created by
    /// <see cref="RenderManager"/>; the matrices are filled in by the CalculateTransforms action.
    /// </summary>
    public sealed class RenderPack
    {
        internal RenderPack(Plot plot, PixelSize size, ShaderLibrary shaders, LabelRenderer labels)
        {
            Plot = plot;
            Size = size;
            Shaders = shaders;
            Labels = labels;
            Stopwatch = Stopwatch.StartNew();
            View = Matrix4.Identity;
            Projection = Matrix4.Identity;
            DataToWorld = Matrix4.Identity;
            NormalScale = Vector3.One;
        }

        public Plot Plot { get; private set; }
        public PixelSize Size { get; private set; }
        public ShaderLibrary Shaders { get; private set; }
        public LabelRenderer Labels { get; private set; }
        public Stopwatch Stopwatch { get; private set; }

        public Matrix4 View { get; set; }
        public Matrix4 Projection { get; set; }

        /// <summary>Maps data coordinates to the normalized world box (scale + translation only).</summary>
        public Matrix4 DataToWorld { get; set; }

        /// <summary>
        /// Factor applied to data-space normals to get world-space normals. Because <see cref="DataToWorld"/>
        /// is a diagonal scale plus a translation, the inverse-transpose reduces to 1/scale per axis.
        /// </summary>
        public Vector3 NormalScale { get; set; }

        /// <summary>Eye position in world coordinates.</summary>
        public Vector3 Eye { get; set; }

        /// <summary>Direction towards the light, in world coordinates (headlight by default).</summary>
        public Vector3 LightDirection { get; set; }

        /// <summary>Model-view-projection for vertices given in data coordinates.</summary>
        public Matrix4 DataMvp { get { return DataToWorld * View * Projection; } }

        /// <summary>View-projection for vertices given in world coordinates.</summary>
        public Matrix4 ViewProjection { get { return View * Projection; } }

        /// <summary>Snapshot of the transforms of this frame (null before CalculateTransforms runs).</summary>
        public PlotTransform Transform { get; set; }
    }
}
