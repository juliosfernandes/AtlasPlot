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

        /// <summary>Data → normalized world box. Scale and translation only.</summary>
        Matrix4x4 DataToWorld { get; }

        /// <summary>Data → clip space (DataToWorld · View · Projection). Use as the uMvp shader uniform.</summary>
        Matrix4x4 DataToClip { get; }

        /// <summary>Per-axis data→world scale factors.</summary>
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
