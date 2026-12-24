using System;
using ScottPlot.Colormaps;
using AtlasPlot.Plot3D;
using Color = ScottPlot.Color;
using Colormap = ScottPlot.Colormap;

namespace AtlasPlot.Cookbook.Pages
{
    [CookbookCategory(21, "3d-lighting", "3D: Lighting", "One directional light (plot.Lighting) attached to the camera or fixed in the scene, per-surface ambient light, and unlit surfaces.")]
    public static class LightingRecipes
    {
        [Recipe("Default light (camlight right)", "The light follows the camera, 30° right of and 30° above the view direction, like MATLAB's camlight right.")]
        public static void Default(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            var surface = plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 60, 60);
            surface.SolidColor = new Color(0, 114, 189);
            plot.Camera.Elevation = 20;
        }

        [Recipe("Headlight", "AzimuthOffset = ElevationOffset = 0: the light shines from the camera; every face that looks at you is bright.")]
        public static void Headlight(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            var surface = plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 60, 60);
            surface.SolidColor = new Color(0, 114, 189);
            plot.Lighting.AzimuthOffset = 0;
            plot.Lighting.ElevationOffset = 0;
            plot.Camera.Elevation = 20;
        }

        [Recipe("Grazing light", "Large angles emphasize relief (useful for nearly flat surfaces).")]
        public static void Grazing(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            var surface = plot.Add.Function((x, y) => 0.12 * Math.Sin(2 * x) * Math.Cos(1.5 * y) + 0.04 * Math.Sin(3 * x + 2 * y), -3, 3, -3, 3, 90, 90);
            surface.SolidColor = new Color(200, 170, 120);
            surface.Ambient = 0.2f;
            plot.Lighting.AzimuthOffset = 60;
            plot.Lighting.ElevationOffset = 15;
            plot.Camera.Elevation = 45;
        }

        [Recipe("Light fixed in the scene", "Lighting.SetFixed(azimuth, elevation): the light does not follow the camera, so shading changes as you rotate (here the light comes from +x).")]
        public static void FixedInScene(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            var sphere = plot.Add.Sphere(new Coordinates3D(-1.3, 0, 0), 1, 48, 32);
            sphere.SolidColor = new Color(214, 39, 40);
            sphere.ShowEdges = false;
            sphere.Ambient = 0.15f;
            var torus = plot.Add.ParametricSurface((u, v) => new Coordinates3D(
                1.4 + (0.8 + 0.3 * Math.Cos(v)) * Math.Cos(u), (0.8 + 0.3 * Math.Cos(v)) * Math.Sin(u), 0.3 * Math.Sin(v)),
                0, 2 * Math.PI, 0, 2 * Math.PI, 64, 24);
            torus.SolidColor = new Color(44, 160, 44);
            torus.ShowEdges = false;
            torus.Ambient = 0.15f;
            plot.Lighting.SetFixed(0, 20);
            plot.Axes.Frameless();
            plot.Axes.EqualScale = true;
            plot.Axes.FillMode = AxesFillMode.Cube;
        }

        [Recipe("Ambient light", "Per-surface Ambient: 0.1 (strong shadows, left) and 0.8 (almost no shading, right).")]
        public static void Ambient(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            var dark = plot.Add.Function((x, y) => SampleData.Peaks(x + 3.5, y), -6.5, -0.5, -3, 3, 50, 50);
            dark.SolidColor = new Color(255, 127, 14);
            dark.Ambient = 0.1f;
            dark.LegendText = "Ambient = 0.1";
            var soft = plot.Add.Function((x, y) => SampleData.Peaks(x - 3.5, y), 0.5, 6.5, -3, 3, 50, 50);
            soft.SolidColor = new Color(255, 127, 14);
            soft.Ambient = 0.8f;
            soft.LegendText = "Ambient = 0.8";
            plot.Legend.IsVisible = true;
        }

        [Recipe("Unlit", "IsLit = false draws the colormap colors without shading: every point matches the colorbar exactly.")]
        public static void Unlit(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            var surface = plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 60, 60);
            surface.Colormap = new Jet();
            surface.IsLit = false;
            plot.Add.Colorbar(surface, "z");
        }

        [Recipe("Colormap with and without light", "Lighting darkens tilted faces and changes how colors read; lit on the left, unlit on the right.")]
        public static void ColormapLitVsUnlit(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            var lit = plot.Add.Function((x, y) => SampleData.Peaks(x + 3.5, y), -6.5, -0.5, -3, 3, 50, 50);
            lit.Colormap = new Viridis();
            lit.LegendText = "IsLit = true";
            var unlit = plot.Add.Function((x, y) => SampleData.Peaks(x - 3.5, y), 0.5, 6.5, -3, 3, 50, 50);
            unlit.Colormap = new Viridis();
            unlit.IsLit = false;
            unlit.LegendText = "IsLit = false";
            plot.Legend.IsVisible = true;
        }
    }
}
