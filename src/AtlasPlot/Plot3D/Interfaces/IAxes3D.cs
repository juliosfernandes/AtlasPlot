using System.Numerics;
using Pixel = ScottPlot.Pixel;

namespace AtlasPlot.Plot3D
{
    /// <summary>
    /// The three axes a plottable is drawn on, plus the scene of the current frame. This is the 3D
    /// counterpart of ScottPlot's IAxes (XAxis, YAxis, DataRect, GetPixel, GetCoordinates):
    /// render actions assign <see cref="Scene"/> each frame and plottables use the transforms below
    /// to go from data units to clip space and pixels.
    /// </summary>
    public interface IAxes3D
    {
        /// <summary>The X axis.</summary>
        IAxis3D XAxis { get; set; }
        /// <summary>The Y axis.</summary>
        IAxis3D YAxis { get; set; }
        /// <summary>The Z axis.</summary>
        IAxis3D ZAxis { get; set; }

        /// <summary>Camera and viewport of the frame being rendered (or of the last one, between frames).</summary>
        SceneTransform Scene { get; set; }

        /// <summary>
        /// Data coordinates in the units meshes are built in (see <see cref="IAxis3D.ToMesh"/>): give a mesh these
        /// positions and draw it with <see cref="MeshToClip"/>, and it is right on logarithmic axes and at any distance
        /// from zero. A coordinate is NaN where its axis has no such value.
        /// </summary>
        Coordinates3D ToMesh(Coordinates3D coordinates);

        /// <summary>The data coordinates of a mesh position: the opposite of <see cref="ToMesh"/>.</summary>
        Coordinates3D FromMesh(Coordinates3D position);

        /// <summary>Mesh units → clip space, for meshes built with <see cref="ToMesh"/>.</summary>
        Matrix4x4 MeshToClip { get; }

        /// <summary>
        /// Changes when <see cref="ToMesh"/> does (an axis became logarithmic, the limits moved far away): meshes made with
        /// it are to be built again. <see cref="Plottables.Plottable3DBase"/> does.
        /// </summary>
        long MeshFrame { get; }

        /// <summary>
        /// Data → normalized world box. Scale and translation only, in single precision: for linear axes whose limits are not
        /// far from zero. <see cref="ToMesh"/> and <see cref="MeshToClip"/> have no such restriction.
        /// </summary>
        Matrix4x4 DataToWorld { get; }

        /// <summary>Data → clip space (DataToWorld · View · Projection), with the restrictions of <see cref="DataToWorld"/>.</summary>
        Matrix4x4 DataToClip { get; }

        /// <summary>Per-axis scale factors from mesh units (data units on a linear axis) to the world box.</summary>
        Vector3 DataScale { get; }

        /// <summary>Factor that converts data-space normals to world space (1 / <see cref="DataScale"/>).</summary>
        Vector3 NormalScale { get; }

        /// <summary>The limits of the three axes.</summary>
        AxisLimits3D GetLimits();

        /// <summary>Where <paramref name="coordinates"/> are in the normalized scene the camera looks at.</summary>
        Vector3 GetWorldPosition(Coordinates3D coordinates);

        /// <summary>Projects data coordinates to a pixel. False if the point is behind the camera.</summary>
        bool TryGetPixel(Coordinates3D coordinates, out Pixel pixel);
    }
}
