using System;
using System.Numerics;

namespace AtlasPlot.Plot3D
{
    /// <summary>Where the light is anchored.</summary>
    public enum LightMode
    {
        /// <summary>Moves with the camera, offset by <see cref="Lighting.AzimuthOffset"/>/<see cref="Lighting.ElevationOffset"/> (MATLAB camlight).</summary>
        CameraRelative,

        /// <summary>Fixed in the scene along <see cref="Lighting.Direction"/>: shading changes as you rotate (MATLAB light).</summary>
        Fixed,
    }

    /// <summary>
    /// One directional light shared by every lit plottable. Shading is diffuse plus ambient:
    /// <c>color × (ambient + (1 − ambient) · max(0, n · L))</c>, with the normal n turned towards the camera and the
    /// ambient set per plottable (<c>Ambient</c>). Both sides of an open sheet are lit; the side of a closed body
    /// facing away from a fixed light gets only the ambient term.
    /// </summary>
    public sealed class Lighting
    {
        /// <summary>Whether the light follows the camera or stays fixed in the scene.</summary>
        public LightMode Mode { get; set; } = LightMode.CameraRelative;

        /// <summary>Degrees to the right of the viewing direction (camera-relative mode). 0 and 0 = headlight.</summary>
        public double AzimuthOffset { get; set; } = 30;

        /// <summary>Degrees above the viewing direction (camera-relative mode).</summary>
        public double ElevationOffset { get; set; } = 30;

        /// <summary>Direction towards the light in world (axis box) coordinates, for <see cref="LightMode.Fixed"/>.</summary>
        public Vector3 Direction { get; set; } = new Vector3(-1f, -0.6f, 1.2f);

        /// <summary>Sets a fixed light from <paramref name="azimuth"/> and <paramref name="elevation"/> in degrees (same convention as the camera).</summary>
        public void SetFixed(double azimuth, double elevation)
        {
            double az = azimuth * Math.PI / 180, el = elevation * Math.PI / 180;
            Mode = LightMode.Fixed;
            Direction = new Vector3((float)(Math.Cos(el) * Math.Cos(az)), (float)(Math.Cos(el) * Math.Sin(az)), (float)Math.Sin(el));
        }

        /// <summary>Light direction (unit, world coordinates) for the given camera.</summary>
        public Vector3 GetDirection(Camera camera)
        {
            if (Mode == LightMode.Fixed)
                return Direction.LengthSquared() > 0 ? Vector3.Normalize(Direction) : Vector3.UnitZ;

            Vector3 toEye = camera.Eye - camera.Target;
            toEye = toEye.LengthSquared() > 0 ? Vector3.Normalize(toEye) : Vector3.UnitZ;
            double az = AzimuthOffset * Math.PI / 180, el = ElevationOffset * Math.PI / 180;
            Vector3 horizontal = (float)Math.Cos(az) * toEye + (float)Math.Sin(az) * camera.Right;
            Vector3 light = (float)Math.Cos(el) * horizontal + (float)Math.Sin(el) * camera.Up;
            return light.LengthSquared() > 0 ? Vector3.Normalize(light) : toEye;
        }
    }
}
