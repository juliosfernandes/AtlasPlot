using System;
using System.Collections.Generic;
using ScottPlot.Colormaps;
using AtlasPlot.Plot3D.Plottables;
using AtlasPlot.Plot3D;
using Color = ScottPlot.Color;

namespace AtlasPlot.Cookbook.Pages
{
    [CookbookCategory(31, "3d-parametric", "3D: Parametric surfaces and models", "ParametricSurface3D: a (u, v) grid mapped to (x, y, z) that can fold and close: spheres, tori, surfaces of revolution. Models read from STL files, meshes, and surfaces colored by a scalar field, with preserved scale.", Section = "3D plots")]
    public static class Parametric
    {
        [Recipe("Sphere", "plot.Add.Sphere builds a sphere of longitudes × latitudes quads.")]
        public static void Sphere(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            var sphere = plot.Add.Sphere(new Coordinates3D(0, 0, 0), 1, 36, 24);
            sphere.ShowEdges = true;
            plot.Axes.EqualScale = true;
        }

        [Recipe("Torus", "Any function (u, v) → Coordinates3D.")]
        public static void Torus(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            var torus = plot.Add.ParametricSurface((u, v) => new Coordinates3D(
                (2 + 0.7 * Math.Cos(v)) * Math.Cos(u),
                (2 + 0.7 * Math.Cos(v)) * Math.Sin(u),
                0.7 * Math.Sin(v)),
                0, 2 * Math.PI, 0, 2 * Math.PI, 60, 30);
            torus.EdgeLineStyle.Color = new Color(0, 0, 0, 50);
            plot.Axes.EqualScale = true;
        }

        [Recipe("Möbius strip", "A non-orientable surface: lighting uses both sides.")]
        public static void Mobius(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            var strip = plot.Add.ParametricSurface((u, v) => new Coordinates3D(
                (1 + v / 2 * Math.Cos(u / 2)) * Math.Cos(u),
                (1 + v / 2 * Math.Cos(u / 2)) * Math.Sin(u),
                v / 2 * Math.Sin(u / 2)),
                0, 2 * Math.PI, -0.6, 0.6, 80, 10);
            strip.SolidColor = new Color(255, 127, 14);
            strip.EdgeLineStyle.Color = new Color(90, 40, 0, 120);
            plot.Axes.EqualScale = true;
        }

        [Recipe("Color by a scalar", "ColorValues colors by any per-node value (here a spherical harmonic) instead of Z.")]
        public static void ColorValues(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            const int nu = 73, nv = 37;
            var xs = new double[nu, nv];
            var ys = new double[nu, nv];
            var zs = new double[nu, nv];
            var values = new double[nu, nv];
            for (int i = 0; i < nu; i++)
                for (int j = 0; j < nv; j++)
                {
                    double phi = 2 * Math.PI * i / (nu - 1), theta = Math.PI * j / (nv - 1);
                    xs[i, j] = Math.Sin(theta) * Math.Cos(phi);
                    ys[i, j] = Math.Sin(theta) * Math.Sin(phi);
                    zs[i, j] = Math.Cos(theta);
                    values[i, j] = Math.Pow(Math.Sin(theta), 3) * Math.Cos(3 * phi);   // Y(3,3)
                }

            var sphere = plot.Add.ParametricSurface(xs, ys, zs);
            sphere.ColorValues = values;
            sphere.Colormap = new Jet();
            sphere.ShowEdges = false;
            plot.Add.Colorbar(sphere, "Re Y₃³");
            plot.Axes.EqualScale = true;
        }

        [Recipe("Utah teapot", "The computer-graphics classic (Martin Newell, 1975): 32 bicubic Bézier patches in one mesh, with exact normals.")]
        public static void Teapot(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            TriSurface3D teapot = UtahTeapot.Add(plot, segments: 12);
            teapot.SolidColor = new Color(84, 132, 186);
            teapot.ShowEdges = false;

            plot.Axes.Frameless();
            plot.Axes.EqualScale = true;
            plot.Axes.FillMode = AxesFillMode.Cube;
            plot.Camera.Azimuth = -60;
            plot.Camera.Elevation = 25;
        }

        [Recipe("Vase (surface of revolution with Shapes.Revolve)", "A (radius, height) profile revolved around Z; the helper lives in Shapes.cs.")]
        public static void Vase(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            var profile = new List<double[]>();
            for (int k = 0; k <= 60; k++)
            {
                double z = 2.0 * k / 60;
                profile.Add(new[] { 0.45 + 0.25 * Math.Sin(2.4 * z + 0.6) + 0.1 * z, z });
            }
            ParametricSurface3D vase = Shapes.Revolve(plot, profile, 64);
            vase.Colormap = new Viridis();
            vase.ShowEdges = true;
            vase.EdgeLineStyle.Color = new Color(0, 0, 0, 40);
            plot.Axes.EqualScale = true;
            plot.Axes.Frameless();
        }
    }

    /// <summary>Geometry helpers used by the recipes.</summary>
    public static class Shapes
    {
        /// <summary>Surface of revolution around Z from a profile of (radius, height) points.</summary>
        public static ParametricSurface3D Revolve(Plot plot, IList<double[]> profile, int segments)
        {
            int nu = segments + 1, nv = profile.Count;
            var xs = new double[nu, nv];
            var ys = new double[nu, nv];
            var zs = new double[nu, nv];
            for (int i = 0; i < nu; i++)
            {
                double a = 2 * Math.PI * i / segments;
                for (int j = 0; j < nv; j++)
                {
                    xs[i, j] = profile[j][0] * Math.Cos(a);
                    ys[i, j] = profile[j][0] * Math.Sin(a);
                    zs[i, j] = profile[j][1];
                }
            }
            var surface = plot.Add.ParametricSurface(xs, ys, zs);
            surface.ShowEdges = false;
            return surface;
        }
    }
}
