using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Xml.Linq;
using Plot3D.Colormaps;
using Plot3D.Plottables;
using Plot3D.Rendering;
using Plot3D.Rendering.Svg;
using Plot3D.Skia;

namespace Plot3D.RenderTests
{
    /// <summary>
    /// Renders sample plots to SVG without any GPU (software backend) and checks the output.
    /// Usage: Plot3D.RenderTests.exe [outputFolder]. Exit code 0 = all checks passed.
    /// </summary>
    internal static class Program
    {
        private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";
        private const int Width = 900, Height = 700;
        private static int failures;

        private static int Main(string[] args)
        {
            string outDir = args.Length > 0 ? args[0] : "output";
            Directory.CreateDirectory(outDir);

            Run(outDir, "surface", SurfacePlot());
            Run(outDir, "surface_xy_view", WithView(SurfacePlot(), ViewPreset.XY));
            Run(outDir, "surface_transparent_scatter", TransparentAndScatter());
            Run(outDir, "trisurface_delaunay", DelaunayPlot());
            Octants(outDir);
            SphereHitTest(outDir);
            HoverTests(outDir);
            SmoothColorTests(outDir);
            TextTests(outDir);
            MatlabStyle(outDir);
            MatlabReplica(outDir);
            AxesOptionsGallery(outDir);
            PeaksVariants(outDir);
            GridTicksGallery(outDir);
            CfdFrameless(outDir);
            PanZoomAnchoring();
            HitTestOcclusion();
            SkiaTextIsDrawn(outDir);
            ZoomAtKeepsThePixel();
            SeamNormalsAreShared();
            BackPanesDependOnlyOnOctant();
            AutoPlotDetection();
            RotationSnaps();
            TranslucentColorsAreTransparent();
            TransformPlacesTheData();
            PlayerPlaysAndTakesInput();
            MediaFoundationWritesMp4();
            CookbookFigures(outDir);
            BuiltInTextMetricsCheck();
            Headless(outDir);

            Console.WriteLine(failures == 0 ? "ALL CHECKS PASSED" : failures + " CHECK(S) FAILED");
            return failures == 0 ? 0 : 1;
        }

        /// <summary>Regular grid with the quad edges drawn.</summary>
        private static Plot SurfacePlot()
        {
            var plot = new Plot();
            var surface = plot.Add.Function((x, y) => Math.Sin(x) * Math.Cos(y), -3, 3, -3, 3, 30, 30);
            surface.Colormap = new Viridis();
            surface.ShowEdges = true;
            surface.EdgeLineStyle.Color = new Color(0, 0, 0, 150);
            surface.EdgeLineStyle.Width = 0.8f;
            surface.LegendText = "sin(x)·cos(y)";
            plot.Axes.SetLabels("X", "Y", "Z");
            plot.Legend.IsVisible = true;
            return plot;
        }

        /// <summary>Irregular grid: scattered samples triangulated with Delaunay.</summary>
        private static Plot DelaunayPlot()
        {
            var rng = new Random(1);
            int n = 400;
            var xs = new double[n];
            var ys = new double[n];
            var zs = new double[n];
            for (int i = 0; i < n; i++)
            {
                // random points in a disk, denser near the center
                double r = 3 * Math.Pow(rng.NextDouble(), 0.75);
                double t = 2 * Math.PI * rng.NextDouble();
                xs[i] = r * Math.Cos(t);
                ys[i] = r * Math.Sin(t);
                zs[i] = Math.Exp(-0.4 * r * r) * Math.Cos(2.5 * r);
            }

            var plot = new Plot();
            TriSurface3D surface = plot.Add.TriSurface(xs, ys, zs);
            surface.Colormap = new Viridis();
            surface.EdgeLineStyle.Color = new Color(0, 0, 0, 140);
            surface.EdgeLineStyle.Width = 0.7f;
            surface.ShowMarkers(MarkerShape.FilledCircle, 3);
            surface.MarkersUseColormap = false;
            surface.MarkerColor = new Color(20, 20, 20);
            surface.LegendText = "Delaunay (" + surface.TriangleCount + " triangles)";
            plot.Axes.SetLabels("X", "Y", "Z");
            plot.Legend.IsVisible = true;

            Check("trisurface_delaunay", "triangulation produced triangles", surface.TriangleCount > n);
            return plot;
        }

        private static Plot WithView(Plot plot, ViewPreset preset)
        {
            plot.SetView(preset);
            return plot;
        }

        private static Plot TransparentAndScatter()
        {
            var plot = new Plot();
            var bowl = plot.Add.Function((x, y) => 0.05 * (x * x + y * y), -4, 4, -4, 4, 30, 30);
            bowl.SolidColor = new Color(214, 39, 40);
            bowl.Opacity = 0.4f;
            bowl.LegendText = "Paraboloid 40%";

            int n = 120;
            var xs = new double[n];
            var ys = new double[n];
            var zs = new double[n];
            for (int i = 0; i < n; i++)
            {
                double t = i * 4 * Math.PI / (n - 1);
                xs[i] = 3 * Math.Cos(t);
                ys[i] = 3 * Math.Sin(t);
                zs[i] = 1.6 * i / (n - 1);
            }
            var helix = plot.Add.Scatter(xs, ys, zs);
            helix.Colormap = new Jet();
            helix.MarkerShape = MarkerShape.OpenDiamond;
            helix.MarkerSize = 8;
            helix.LegendText = "Helix";
            plot.Legend.IsVisible = true;
            return plot;
        }

        /// <summary>The same surface seen from each of the 8 octants (azimuth 45/135/225/315°, elevation ±30°).</summary>
        private static void Octants(string outDir)
        {
            var panels = new List<KeyValuePair<string, string>>();
            int index = 1;
            foreach (float elevation in new[] { 30f, -30f })
            {
                foreach (float azimuth in new[] { 45f, 135f, 225f, 315f })
                {
                    Plot plot = SurfacePlot();
                    plot.Legend.IsVisible = false;
                    plot.Camera.Azimuth = azimuth;
                    plot.Camera.Elevation = elevation;
                    plot.AutoZoom();

                    double az = azimuth * Math.PI / 180;
                    string octant = string.Format("{0}x {1}y {2}z",
                        Math.Cos(az) > 0 ? "+" : "-", Math.Sin(az) > 0 ? "+" : "-", elevation > 0 ? "+" : "-");
                    string name = string.Format(CultureInfo.InvariantCulture, "octant_{0}_az{1:000}_el{2:+00;-00}", index++, azimuth, elevation);
                    string path = Run(outDir, name, plot);
                    if (path != null)
                        panels.Add(new KeyValuePair<string, string>(
                            string.Format(CultureInfo.InvariantCulture, "Octante {0}  (az {1}°, el {2}°)", octant, azimuth, elevation), path));
                }
            }
            WriteContactSheet(Path.Combine(outDir, "octants_grid.svg"), panels, 4);
        }

        /// <summary>Combines several SVG files into one grid of panels (nested &lt;svg&gt; elements).</summary>
        private static void WriteContactSheet(string path, List<KeyValuePair<string, string>> panels, int columns)
        {
            const int panelW = 450, panelH = 350, titleH = 26;
            int rows = (panels.Count + columns - 1) / columns;
            var root = new XElement(Svg + "svg",
                new XAttribute("width", columns * panelW),
                new XAttribute("height", rows * (panelH + titleH)),
                new XElement(Svg + "rect", new XAttribute("width", "100%"), new XAttribute("height", "100%"), new XAttribute("fill", "#FFFFFF")));

            for (int i = 0; i < panels.Count; i++)
            {
                int x = (i % columns) * panelW, y = (i / columns) * (panelH + titleH);
                root.Add(new XElement(Svg + "text",
                    new XAttribute("x", x + panelW / 2), new XAttribute("y", y + 18),
                    new XAttribute("text-anchor", "middle"), new XAttribute("font-family", "Segoe UI, Helvetica, Arial, sans-serif"),
                    new XAttribute("font-size", 14), new XAttribute("fill", "#202020"), panels[i].Key));

                XElement panel = XDocument.Load(panels[i].Value).Root;
                root.Add(new XElement(Svg + "svg",
                    new XAttribute("x", x), new XAttribute("y", y + titleH),
                    new XAttribute("width", panelW), new XAttribute("height", panelH),
                    new XAttribute("viewBox", "0 0 " + Width + " " + Height),
                    panel.Elements()));
            }
            new XDocument(root).Save(path);
            Console.WriteLine("octants_grid: {0} panels -> {1}", panels.Count, path);
        }

        /// <summary>
        /// Sphere + face hit test: picks a pixel where the front and the back of the sphere overlap and checks that
        /// the selected quad is the one nearest to the camera. The SVG shows the pixel and the highlighted quad.
        /// </summary>
        private static void SphereHitTest(string outDir)
        {
            const string name = "sphere_hit_test";
            var plot = new Plot();
            plot.Axes.EqualScale = true;
            ParametricSurface3D sphere = plot.Add.Sphere(new Coordinates3D(0, 0, 0), 1.0, 24, 16);
            sphere.EdgeLineStyle.Color = new Color(0, 0, 0, 120);
            sphere.LegendText = "Sphere (24 × 16 quads)";
            plot.Axes.SetLabels("X", "Y", "Z");
            plot.Legend.IsVisible = true;

            // "screen" render: registers the scene (camera + viewport) used by hit testing
            plot.RenderManager.Backend = new SvgBackend();
            plot.Render(Width, Height);

            var pick = new Pixel(Width * 0.455f, Height * 0.56f);
            List<HitTestResult> allFaces = sphere.HitTestAllFaces(pick);
            HitTestResult hit = plot.SelectAt(pick, false);

            Check(name, "hit found", hit != null);
            if (hit != null)
            {
                var info = hit.Tag as QuadHitInfo;
                Console.WriteLine("{0}: pixel ({1}, {2}) -> {3} faces under the pixel; selected {4} ({5}), depth {6:F4}",
                    name, pick.X, pick.Y, allFaces.Count, hit, info, hit.Depth);
                foreach (HitTestResult h in allFaces)
                    Console.WriteLine("    candidate quad #{0} depth {1:F4} at {2}", h.Index, h.Depth, h.Coordinates);

                Check(name, "hit is a face", hit.Kind == HitElementKind.Face);
                Check(name, "front and back of the sphere are under the pixel", allFaces.Count >= 2);
                Check(name, "selected quad is the nearest one", allFaces.Count > 0 && hit.Index == allFaces[0].Index);
                Check(name, "nearest depth is the minimum", allFaces.All(h => hit.Depth <= h.Depth + 1e-9));
                Check(name, "tag carries quad details", info != null);

                // the hit point must be on the hemisphere facing the camera
                var eye = plot.LastRender.Camera.Position;
                Coordinates3D p = hit.Coordinates;
                Check(name, "hit point faces the camera", p.X * eye.X + p.Y * eye.Y + p.Z * eye.Z > 0);
                Check(name, "only one quad selected", sphere.SelectedIndices.Count == 1);
            }

            plot.Add.Plottable(new PixelMarker(pick));
            Run(outDir, name, plot);
        }

        /// <summary>
        /// Hover highlighting driven by the real UserInputProcessor (fake control): face hover on a sphere and
        /// whole-object hover on a scatter next to a surface.
        /// </summary>
        private static void HoverTests(string outDir)
        {
            // 1) sphere, element (face) highlight through mouse-move events
            {
                const string name = "hover_sphere_face";
                var plot = new Plot();
                plot.Axes.EqualScale = true;
                ParametricSurface3D sphere = plot.Add.Sphere(new Coordinates3D(0, 0, 0), 1.0, 24, 16);
                sphere.EdgeLineStyle.Color = new Color(0, 0, 0, 120);
                sphere.IsHighlightEnabled = true;
                plot.RenderManager.Backend = new SvgBackend();
                plot.Render(Width, Height);

                var control = new FakeControl(plot);
                int changes = 0;
                plot.HoverChanged += (s, e) => changes++;

                var pixel = new Pixel(Width * 0.52f, Height * 0.47f);
                control.UserInputProcessor.ProcessMouseMove(pixel);
                HitTestResult hover = plot.CurrentHover;
                Check(name, "mouse move hovers a face of the sphere", hover != null && hover.Plottable == sphere && hover.Kind == HitElementKind.Face);
                Check(name, "redraw requested once", control.RefreshCount == 1);
                List<HitTestResult> faces = sphere.HitTestAllFaces(pixel);
                Check(name, "hovered face is the front-most", hover != null && faces.Count >= 2 && hover.Index == faces[0].Index);

                control.UserInputProcessor.ProcessMouseMove(new Pixel(pixel.X + 0.5f, pixel.Y));
                Check(name, "moving inside the same face does not redraw", control.RefreshCount == 1);

                int refreshBeforeLeave = control.RefreshCount;
                control.UserInputProcessor.ProcessMouseLeave();
                Check(name, "mouse leave clears the hover", plot.CurrentHover == null && control.RefreshCount == refreshBeforeLeave + 1);

                control.UserInputProcessor.ProcessMouseMove(pixel); // highlight again for the picture
                Console.WriteLine("{0}: {1} hover changes, hovered {2}", name, changes, plot.CurrentHover);
                plot.Add.Plottable(new PixelMarker(pixel));
                Run(outDir, name, plot);
            }

            // 2) surface + scatter, whole-object highlight on the scatter
            {
                const string name = "hover_scatter_whole";
                var plot = new Plot();
                var surface = plot.Add.Function((x, y) => 0.3 * Math.Sin(x) * Math.Cos(y), -4, 4, -4, 4, 25, 25);
                surface.ShowEdges = true;
                surface.IsHighlightEnabled = true;
                surface.HighlightTarget = HighlightTarget.Plottable;

                int n = 80;
                var xs = new double[n];
                var ys = new double[n];
                var zs = new double[n];
                for (int i = 0; i < n; i++)
                {
                    double t = i * 4 * Math.PI / (n - 1);
                    xs[i] = 3 * Math.Cos(t); ys[i] = 3 * Math.Sin(t); zs[i] = 0.5 + 1.0 * i / (n - 1);
                }
                var helix = plot.Add.Scatter(xs, ys, zs, new Color(31, 119, 180));
                helix.IsHighlightEnabled = true;
                helix.HighlightTarget = HighlightTarget.Plottable;
                helix.LegendText = "Helix (hover)";
                plot.Legend.IsVisible = true;

                plot.RenderManager.Backend = new SvgBackend();
                plot.Render(Width, Height);
                var control = new FakeControl(plot);

                Pixel onHelix;
                helix.Axes.TryGetPixel(new Coordinates3D(xs[60], ys[60], zs[60]), out onHelix);
                control.UserInputProcessor.ProcessMouseMove(onHelix);
                Check(name, "scatter hovered", plot.CurrentHover != null && plot.CurrentHover.Plottable == helix);

                Pixel offHelix;
                helix.Axes.TryGetPixel(new Coordinates3D(xs[61], ys[61], zs[61]), out offHelix);
                int before = control.RefreshCount;
                control.UserInputProcessor.ProcessMouseMove(offHelix);
                Check(name, "hover follows to another point of the same scatter", plot.CurrentHover != null
                    && plot.CurrentHover.Plottable == helix && plot.CurrentHover.Index == 61 && control.RefreshCount == before + 1);

                // filter: only the surface takes part in hovering
                var hover = control.UserInputProcessor.UserActionResponses.OfType<Interactivity.UserActionResponses.MouseMoveHover>().First();
                hover.Filter = p => p == surface;
                control.UserInputProcessor.ProcessMouseMove(new Pixel(offHelix.X + 1, offHelix.Y));
                Check(name, "filter excludes the scatter", plot.CurrentHover == null || plot.CurrentHover.Plottable == surface);
                hover.Filter = null;
                control.UserInputProcessor.ProcessMouseMove(offHelix);

                Console.WriteLine("{0}: hovered {1}", name, plot.CurrentHover);
                plot.Add.Plottable(new PixelMarker(offHelix));
                Run(outDir, name, plot);
            }
        }

        /// <summary>
        /// Smooth (Gouraud) colors in SVG and PNG: one triangle with red/green/blue vertices, a quad with four colors,
        /// and the lit surface exported to PNG with Skia.
        /// </summary>
        private static void SmoothColorTests(string outDir)
        {
            // RGB triangle + 4-color quad, seen from above
            var plot = new Plot();
            var triangle = plot.Add.TriSurface(
                new[] { 0.0, 2.0, 1.0 }, new[] { 0.0, 0.0, 1.7 }, new[] { 0.0, 0.0, 0.0 }, new[] { 0, 1, 2 });
            triangle.VertexColors = new[] { new Color(255, 0, 0), new Color(0, 200, 0), new Color(0, 0, 255) };
            triangle.Ambient = 1f; // unlit: show the pure vertex colors

            var quad = plot.Add.TriSurface(
                new[] { 2.6, 4.6, 4.6, 2.6 }, new[] { 0.0, 0.0, 1.7, 1.7 }, new[] { 0.0, 0.0, 0.0, 0.0 }, new[] { 0, 1, 2, 0, 2, 3 });
            quad.VertexColors = new[] { new Color(255, 0, 0), new Color(255, 220, 0), new Color(0, 0, 255), new Color(0, 200, 0) };
            quad.Ambient = 1f;

            triangle.ShowEdges = false;
            quad.ShowEdges = false;
            plot.Axes.SetLimitsZ(-1, 1);
            plot.SetView(ViewPreset.XY);

            string svgPath = Path.Combine(outDir, "smooth_vertex_colors.svg");
            plot.SaveSvg(svgPath, Width, Height);
            int gradients = XDocument.Load(svgPath).Descendants(Svg + "linearGradient").Count();
            Console.WriteLine("smooth_vertex_colors: {0} gradient-filled triangles -> {1}", gradients, svgPath);
            Check("smooth_vertex_colors", "each colored triangle uses a gradient", gradients >= 3);
            plot.SavePng(Path.Combine(outDir, "smooth_vertex_colors.png"), Width, Height);

            // the lit surface, flat vs smooth, in PNG (Skia) and SVG
            Plot surface = SurfacePlot();
            surface.SavePng(Path.Combine(outDir, "surface_smooth.png"), Width, Height);
            string smoothSvg = Run(outDir, "surface_smooth", surface);
            if (smoothSvg != null)
                Check("surface_smooth", "lit surface triangles use gradients",
                    XDocument.Load(smoothSvg).Descendants(Svg + "linearGradient").Count() > 100);

            Check("png", "PNG files written", File.Exists(Path.Combine(outDir, "surface_smooth.png"))
                && new FileInfo(Path.Combine(outDir, "surface_smooth.png")).Length > 10000);
            Console.WriteLine("png: surface_smooth.png {0} bytes", new FileInfo(Path.Combine(outDir, "surface_smooth.png")).Length);
        }

        /// <summary>
        /// The three kinds of text: screen annotations (2D), billboards at data points (always facing the screen, one
        /// occluded by the surface) and text lying in 3D planes (rotating with the camera), from two viewpoints.
        /// </summary>
        private static void TextTests(string outDir)
        {
            foreach (float azimuth in new[] { -60f, 150f })
            {
                Plot plot = SurfacePlot();
                plot.Legend.IsVisible = false;

                // 2D screen text
                var title = plot.Add.Annotation("Text: screen (2D), 3D point (billboard) and 3D plane", Alignment.UpperCenter);
                title.FontSize = 16;
                var note = plot.Add.Annotation("annotation in the lower right corner", Alignment.LowerRight);
                note.FontSize = 12;

                // billboards at data points (pixel-sized, face the screen)
                var peak = plot.Add.Text("maximum (π/2, 0, 1)", Math.PI / 2, 0, 1);
                peak.BackgroundColor = new Color(255, 255, 255, 210);
                peak.BorderStyle.IsVisible = true;
                var valley = plot.Add.Text("minimum (−π/2, 0, −1)", -Math.PI / 2, 0, -1);
                valley.FontColor = new Color(120, 0, 120);
                var hidden = plot.Add.Text("hidden by the surface", 0, 2, -0.9);
                hidden.IsOccludable = true;
                hidden.FontColor = new Color(200, 0, 0);

                // text lying in planes (data coordinates, rotates/foreshortens with the camera)
                var floor = plot.Add.PlaneText("plane z = −1.1 (floor)", new Coordinates3D(-2.9, -3.0, -1.09), new Vector3d(1, 0, 0), new Vector3d(0, 1, 0), 0.45);
                floor.FontColor = new Color(31, 119, 180);
                var wall = plot.Add.PlaneText("plane x = −3.3 (wall)", new Coordinates3D(-3.29, -2.6, 0.6), new Vector3d(0, 1, 0), new Vector3d(0, 0, 1), 0.18);
                wall.FontColor = new Color(214, 39, 40);

                plot.Camera.Azimuth = azimuth;
                plot.AutoZoom();

                string name = "text_kinds_az" + ((int)azimuth).ToString("+000;-000");
                Run(outDir, name, plot);
                plot.SavePng(Path.Combine(outDir, name + ".png"), Width, Height);
            }
        }

        /// <summary>MATLAB-like "peaks" surface: stretch-to-fill (default) vs cube fill mode.</summary>
        private static void MatlabStyle(string outDir)
        {
            foreach (AxesFillMode mode in new[] { AxesFillMode.StretchToFill, AxesFillMode.Cube })
            {
                var plot = new Plot();
                plot.Axes.FillMode = mode;
                var surface = plot.Add.Function(Peaks, -3, 3, -3, 3, 40, 40);
                surface.Colormap = new Viridis();
                surface.ShowEdges = true;
                surface.EdgeLineStyle.Color = new Color(0, 0, 0, 160);
                surface.EdgeLineStyle.Width = 0.6f;
                plot.Axes.SetLabels("x", "y", "Intensity");
                var title = plot.Add.Annotation("Peaks", Alignment.UpperCenter);
                title.FontSize = 16;
                title.BackgroundColor = Colors.Transparent;
                title.BorderStyle.IsVisible = false;

                plot.Camera.Azimuth = -37.5f; // MATLAB's default 3-D view
                plot.Camera.Elevation = 30f;
                plot.AutoZoom();

                string name = mode == AxesFillMode.StretchToFill ? "matlab_peaks_stretch" : "matlab_peaks_cube";
                Run(outDir, name, plot);
                plot.SavePng(Path.Combine(outDir, name + ".png"), Width, Height);
            }
        }

        /// <summary>Replica of the MATLAB example: peaks on a disk, title, labels and a colorbar.</summary>
        private static void MatlabReplica(string outDir)
        {
            var plot = new Plot();
            plot.Axes.ApplyStyle(AxesStyle.Matlab);
            var disk = plot.Add.ParametricSurface((theta, r) =>
            {
                double x = r * Math.Cos(theta), y = r * Math.Sin(theta);
                return new Coordinates3D(x, y, Peaks(x * 0.75, y * 0.75));
            }, 0, 2 * Math.PI, 0, 4, 90, 40);
            disk.ShowEdges = false;
            disk.Colormap = new Viridis();
            plot.Axes.SetLimitsZ(-10, 10);
            plot.Axes.SetLabels("Radius", "", "Intensity");
            plot.Add.Colorbar(disk, "Lux");
            var title = plot.Add.Annotation("Peaks", Alignment.UpperCenter);
            title.FontSize = 15;
            title.BackgroundColor = Colors.Transparent;
            title.BorderStyle.IsVisible = false;
            plot.Camera.Azimuth = -37.5f;
            plot.Camera.Elevation = 30f;
            plot.AutoZoom();

            Run(outDir, "matlab_replica", plot);
            plot.SavePng(Path.Combine(outDir, "matlab_replica.png"), Width, Height);
        }

        /// <summary>Tick directions, tick lengths, minor ticks, major/minor grids, line patterns and box styles.</summary>
        private static void AxesOptionsGallery(string outDir)
        {
            var panels = new List<KeyValuePair<string, string>>();
            for (int variant = 0; variant < 4; variant++)
            {
                var plot = new Plot();
                var surface = plot.Add.Function(Peaks, -3, 3, -3, 3, 30, 30);
                surface.ShowEdges = true;
                surface.EdgeLineStyle.Color = new Color(0, 0, 0, 90);
                var grid = plot.Axes.DefaultGrid;
                IAxis3D[] axes = { plot.Axes.XAxis, plot.Axes.YAxis, plot.Axes.ZAxis };
                string caption;

                switch (variant)
                {
                    case 0:
                        plot.Axes.ApplyStyle(AxesStyle.Matlab);
                        foreach (var a in axes) a.ShowMinorTicks = true;
                        grid.SetMinor(true);
                        caption = "MATLAB: ticks 'out' + minor ticks + minor grid ':'";
                        break;
                    case 1:
                        plot.Axes.ApplyStyle(AxesStyle.Matlab);
                        foreach (var a in axes) { a.TickDirection = TickDirection.In; a.TickLength = 0.04f; }
                        grid.MajorLineStyle.Pattern = LinePattern.Dashed;
                        grid.MajorLineStyle.Color = new Color(0, 0, 0, 90);
                        caption = "ticks 'in' (0.04) + major grid '--'";
                        break;
                    case 2:
                        plot.Axes.ApplyStyle(AxesStyle.Matlab);
                        foreach (var a in axes) { a.TickDirection = TickDirection.Both; a.ShowMinorTicks = true; }
                        grid.BoxStyle = BoxStyle.Full;
                        grid.MajorLineStyle.Pattern = LinePattern.DashDot;
                        grid.MajorLineStyle.Color = new Color(0, 0, 0, 90);
                        caption = "ticks 'both' + BoxStyle 'full' + grid '-.'";
                        break;
                    default:
                        plot.Axes.ApplyStyle(AxesStyle.Matplotlib);
                        foreach (var a in axes) a.TickLength = 0.05f;
                        grid.ZMajor = false;
                        grid.XMinor = grid.YMinor = true;
                        caption = "matplotlib: panes, ticks 0.05, no Z grid, XY minor grid";
                        break;
                }

                plot.Camera.Azimuth = -37.5f;
                plot.Camera.Elevation = 30f;
                plot.AutoZoom();
                string name = "axes_options_" + variant;
                string path = Run(outDir, name, plot);
                if (path != null) panels.Add(new KeyValuePair<string, string>(caption, path));
            }
            WriteContactSheet(Path.Combine(outDir, "axes_options_grid.svg"), panels, 2);
        }

        private static string RunBoth(string outDir, string name, Plot plot)
        {
            string svg = Run(outDir, name, plot);
            plot.SavePng(Path.Combine(outDir, name + ".png"), Width, Height);
            plot.SavePdf(Path.Combine(outDir, name + ".pdf"), Width, Height);
            return svg;
        }

        private static Surface3D PeaksPlot(Plot plot, int n = 40)
        {
            var surface = plot.Add.Function(Peaks, -3, 3, -3, 3, n, n);
            plot.Axes.ApplyStyle(AxesStyle.Matlab);
            plot.Axes.SetLabels("x", "y", "z");
            plot.Camera.Azimuth = -37.5f;
            plot.Camera.Elevation = 30f;
            return surface;
        }

        private static void AddTitle(Plot plot, string text)
        {
            var title = plot.Add.Annotation(text, Alignment.UpperCenter);
            title.FontSize = 15;
            title.BackgroundColor = Colors.Transparent;
            title.BorderStyle.IsVisible = false;
        }

        /// <summary>Peaks: colormap + transparency + edges, solid color + transparency + edges, colormap without edges.</summary>
        private static void PeaksVariants(string outDir)
        {
            {
                var plot = new Plot();
                var s = PeaksPlot(plot);
                s.Opacity = 0.6f;
                s.ShowEdges = true;
                s.EdgeLineStyle.Color = new Color(0, 0, 0, 110);
                plot.Add.Colorbar(s);
                AddTitle(plot, "Colormap, opacity 0.6, edges");
                plot.AutoZoom();
                RunBoth(outDir, "peaks_1_colormap_transparent_edges", plot);
            }
            {
                var plot = new Plot();
                var s = PeaksPlot(plot);
                s.SolidColor = new Color(0, 114, 189);
                s.Opacity = 0.45f;
                s.ShowEdges = true;
                s.EdgeLineStyle.Color = new Color(0, 40, 90, 150);
                AddTitle(plot, "Solid color, opacity 0.45, edges");
                plot.AutoZoom();
                RunBoth(outDir, "peaks_2_solid_transparent_edges", plot);
            }
            {
                var plot = new Plot();
                var s = PeaksPlot(plot, 80);
                s.ShowEdges = false;
                s.Colormap = new Viridis();
                plot.Add.Colorbar(s, "z");
                AddTitle(plot, "Colormap, no edges");
                plot.AutoZoom();
                RunBoth(outDir, "peaks_3_colormap_no_edges", plot);
            }
        }

        /// <summary>Grid and tick configurations, each saved as SVG and PNG.</summary>
        private static void GridTicksGallery(string outDir)
        {
            var panels = new List<KeyValuePair<string, string>>();
            for (int variant = 0; variant < 6; variant++)
            {
                var plot = new Plot();
                var s = PeaksPlot(plot, 30);
                s.ShowEdges = true;
                s.EdgeLineStyle.Color = new Color(0, 0, 0, 80);
                var grid = plot.Axes.DefaultGrid;
                IAxis3D[] axes = { plot.Axes.XAxis, plot.Axes.YAxis, plot.Axes.ZAxis };
                string caption;
                switch (variant)
                {
                    case 0:
                        caption = "MATLAB default: ticks out, major grid";
                        break;
                    case 1:
                        foreach (var a in axes) a.ShowMinorTicks = true;
                        grid.SetMinor(true);
                        caption = "minor ticks + minor grid ':'";
                        break;
                    case 2:
                        foreach (var a in axes) { a.TickDirection = TickDirection.In; a.TickLength = 0.04f; }
                        grid.MajorLineStyle.Pattern = LinePattern.Dashed;
                        grid.MajorLineStyle.Color = new Color(0, 0, 0, 90);
                        caption = "ticks in (0.04) + grid '--'";
                        break;
                    case 3:
                        foreach (var a in axes) { a.TickDirection = TickDirection.Both; a.ShowMinorTicks = true; }
                        grid.BoxStyle = BoxStyle.Full;
                        caption = "ticks both + minor ticks + box full";
                        break;
                    case 4:
                        foreach (var a in axes) a.TickDirection = TickDirection.None;
                        grid.SetMajor(false);
                        grid.BoxStyle = BoxStyle.None;
                        caption = "no ticks, no grid, no box";
                        break;
                    default:
                        plot.Axes.ApplyStyle(AxesStyle.Matplotlib);
                        foreach (var a in axes) a.TickLength = 0.05f;
                        grid.ZMajor = false;
                        grid.XMinor = grid.YMinor = true;
                        caption = "matplotlib panes, no Z grid, XY minor grid";
                        break;
                }
                AddTitle(plot, caption);
                plot.AutoZoom();
                string path = RunBoth(outDir, "grid_ticks_" + variant, plot);
                if (path != null) panels.Add(new KeyValuePair<string, string>(caption, path));
            }
            WriteContactSheet(Path.Combine(outDir, "grid_ticks_sheet.svg"), panels, 3);
        }

        /// <summary>
        /// CFD-like view: elongated body (ellipsoid 4 x 1 x 0.5) with a pseudo pressure coefficient, a sphere of
        /// radius 0.5 beside it, no axes, equal scale. The sphere must look round in every mode.
        /// </summary>
        private static void CfdFrameless(string outDir)
        {
            for (int mode = 0; mode < 2; mode++)
            {
                var plot = new Plot();
                var body = plot.Add.ParametricSurface((u, v) => new Coordinates3D(
                    4 * Math.Cos(u) * Math.Sin(v), 1 * Math.Sin(u) * Math.Sin(v), 0.5 * Math.Cos(v)),
                    0, 2 * Math.PI, 0, Math.PI, 96, 48);
                body.ShowEdges = false;
                body.Colormap = new Jet();
                var ball = plot.Add.Sphere(new Coordinates3D(0, 2.5, 0), 0.5, 48, 32);
                ball.ShowEdges = true;
                plot.Add.Colorbar(body, "z");
                plot.Axes.Frameless();
                plot.Axes.EqualScale = true;
                plot.Axes.FillMode = mode == 0 ? AxesFillMode.StretchToFill : AxesFillMode.Cube;
                plot.Camera.Azimuth = -50f;
                plot.Camera.Elevation = 25f;
                plot.AutoZoom();
                RunBoth(outDir, mode == 0 ? "cfd_frameless_stretch" : "cfd_frameless_cube", plot);
            }
        }

        private static double Peaks(double x, double y)
        {
            return 3 * (1 - x) * (1 - x) * Math.Exp(-x * x - (y + 1) * (y + 1))
                 - 10 * (x / 5 - x * x * x - Math.Pow(y, 5)) * Math.Exp(-x * x - y * y)
                 - Math.Exp(-(x + 1) * (x + 1) - y * y) / 3;
        }

        private static string Run(string outDir, string name, Plot plot)
        {
            string path = Path.Combine(outDir, name + ".svg");
            try
            {
                plot.SaveSvg(path, Width, Height);
                XDocument doc = XDocument.Load(path);

                int polygons = doc.Descendants(Svg + "polygon").Count();
                int lines = doc.Descendants(Svg + "line").Count();
                var texts = new HashSet<string>(doc.Descendants(Svg + "text").Select(t => t.Value));

                Console.WriteLine("{0}: {1} polygons, {2} lines, {3} texts -> {4}", name, polygons, lines, texts.Count, path);
                Check(name, "has triangles", polygons > 100);
                Check(name, "has grid/axis lines", lines > 10);
                Check(name, "has tick labels", texts.Count > 5);
                Check(name, "no NaN coordinates", !File.ReadAllText(path).Contains("NaN"));
                return path;
            }
            catch (Exception ex)
            {
                failures++;
                Console.WriteLine("{0}: EXCEPTION {1}", name, ex);
                return null;
            }
        }

        /// <summary>
        /// Pan must move every point exactly by the mouse delta, and wheel zoom must keep the point under the cursor
        /// fixed, in stretch-to-fill and cube modes (checked with the projection the next frame will use).
        /// </summary>
        private static void PanZoomAnchoring()
        {
            foreach (AxesFillMode mode in new[] { AxesFillMode.StretchToFill, AxesFillMode.Cube })
            {
                string name = "pan_zoom_" + mode;
                var plot = new Plot();
                plot.Add.Function(Peaks, -3, 3, -3, 3, 20, 20);
                plot.Axes.FillMode = mode;
                plot.Camera.Azimuth = -37.5f;
                plot.Camera.Elevation = 30f;
                plot.AutoZoom();
                plot.RenderManager.Backend = new SvgBackend();
                plot.Render(Width, Height);

                var probes = new[] { new System.Numerics.Vector3(0.7f, -0.4f, 0.3f), new System.Numerics.Vector3(-0.9f, 0.8f, -0.6f) };
                Func<System.Numerics.Vector3, Pixel> project = w =>
                {
                    Pixel p;
                    Plot3D.RenderActions.CalculateScene.ComputeScene(plot, new PixelSize(Width, Height)).TryGetPixelFromWorld(w, out p);
                    return p;
                };

                // pan: every probe moves by exactly the mouse delta
                Pixel[] before = probes.Select(project).ToArray();
                plot.PanBy(37f, -21f);
                for (int i = 0; i < probes.Length; i++)
                {
                    Pixel after = project(probes[i]);
                    float ex = after.X - before[i].X - 37f, ey = after.Y - before[i].Y + 21f;
                    Console.WriteLine("{0}: pan error probe {1} = ({2:0.0000}, {3:0.0000}) px", name, i, ex, ey);
                    Check(name, "pan is one-to-one", Math.Abs(ex) < 0.01 && Math.Abs(ey) < 0.01);
                }

                // zoom at the pixel of probe 0: probe 0 stays put, probe 1 moves
                Pixel cursor = project(probes[0]);
                Pixel other = project(probes[1]);
                plot.ZoomAt(cursor, 1f / 1.15f);
                plot.ZoomAt(cursor, 1f / 1.15f);
                plot.ZoomAt(cursor, 1.15f);
                Pixel fixedAfter = project(probes[0]);
                Pixel otherAfter = project(probes[1]);
                float zx = fixedAfter.X - cursor.X, zy = fixedAfter.Y - cursor.Y;
                Console.WriteLine("{0}: zoom anchor drift = ({1:0.0000}, {2:0.0000}) px, other point moved {3:0.0} px",
                    name, zx, zy, otherAfter.DistanceTo(other));
                Check(name, "zoom keeps the pixel under the cursor", Math.Abs(zx) < 0.01 && Math.Abs(zy) < 0.01);
                Check(name, "zoom changes the scale", otherAfter.DistanceTo(other) > 5);
            }
        }

        /// <summary>
        /// Hit tests must not return vertices hidden behind the surface itself. Reference: a vertex of a height field
        /// is hidden if the ray from it to the (orthographic) camera passes below the surface somewhere.
        /// </summary>
        private static void HitTestOcclusion()
        {
            const string name = "hit_occlusion";
            Func<double, double, double> f = (x, y) => 4 * Math.Exp(-(x * x + y * y));
            int[] hiddenHits = new int[2];
            int totalHits = 0;
            for (int pass = 0; pass < 2; pass++)
            {
                var plot = new Plot();
                plot.Add.Function(f, -3, 3, -3, 3, 31, 31);
                plot.HitTestOcclusion = pass == 0;
                plot.Camera.Azimuth = -37.5f;
                plot.Camera.Elevation = 12f;
                plot.AutoZoom();
                plot.RenderManager.Backend = new SvgBackend();
                plot.Render(Width, Height);

                System.Numerics.Vector3 s = plot.Axes.Primary.DataScale;
                System.Numerics.Vector3 w = System.Numerics.Vector3.Normalize(plot.Camera.Eye - plot.Camera.Target);
                var dir = new System.Numerics.Vector3(w.X / s.X, w.Y / s.Y, w.Z / s.Z); // towards the camera, in data units
                dir = System.Numerics.Vector3.Normalize(dir);

                // largest amount the ray to the camera passes below the analytic surface
                Func<Coordinates3D, double> depthBelow = c =>
                {
                    double worst = 0;
                    for (double t = 0.05; t < 20; t += 0.01)
                    {
                        double x = c.X + dir.X * t, y = c.Y + dir.Y * t, z = c.Z + dir.Z * t;
                        if (Math.Abs(x) > 3 || Math.Abs(y) > 3) break;
                        worst = Math.Max(worst, f(x, y) - z);
                    }
                    return worst;
                };
                // the mesh is linear between nodes 0.2 apart: it can sit up to ~h^2/8 * |f''| = 0.04 below f
                const double meshTolerance = 0.05;
                Func<Coordinates3D, bool> hidden = c =>
                {
                    double below = depthBelow(c);
                    if (pass == 0 && below > 1e-3) Console.WriteLine("{0}: grazing pick {1}, ray below the analytic surface by {2:0.0000}", name, c, below);
                    return below > meshTolerance;
                };

                for (int py = 0; py < Height; py += 6)
                {
                    for (int px = 0; px < Width; px += 6)
                    {
                        var hit = plot.HitTest(new Pixel(px, py), 6f);
                        if (hit == null) continue;
                        if (pass == 0) totalHits++;
                        if (hidden(hit.Coordinates)) hiddenHits[pass]++;
                    }
                }
            }
            Console.WriteLine("{0}: hits {1}, hidden vertices returned with occlusion {2}, without {3}", name, totalHits, hiddenHits[0], hiddenHits[1]);
            Check(name, "the reference finds hidden picks when occlusion is off", hiddenHits[1] > 0);
            Check(name, "no hidden vertex is picked", hiddenHits[0] == 0);
        }

        /// <summary>
        /// Renders every cookbook recipe (examples/Plot3D.Examples) to render-output/cookbook: PNG always, SVG when
        /// the recipe asks for it. tools/make_docs.py turns these into docs/images and the docs pages.
        /// </summary>
        private static readonly string[] FormatComparison =
        {
            "cfd-transparent-layers", "legend-colorbar-legend", "surfaces-transparency", "parametric-teapot", "axes-matlab-style",
        };

        private static void CookbookFigures(string outDir)
        {
            string dir = Path.Combine(outDir, "cookbook");
            Directory.CreateDirectory(dir);
            foreach (var recipe in Plot3D.Examples.Cookbook.All)
            {
                try
                {
                    Plot plot = recipe.CreatePlot();
                    plot.SavePng(Path.Combine(dir, recipe.Slug + ".png"), 800, 600);
                    if (recipe.Svg) plot.SaveSvg(Path.Combine(dir, recipe.Slug + ".svg"), 800, 600);
                    if (Array.IndexOf(FormatComparison, recipe.Slug) >= 0)
                    {
                        // the same figure in every software format, to compare with the OpenGL render (CI job gl-linux)
                        string formats = Path.Combine(outDir, "formats");
                        Directory.CreateDirectory(formats);
                        plot.SavePng(Path.Combine(formats, recipe.Slug + "-skia.png"), 800, 600);
                        plot.SaveSvg(Path.Combine(formats, recipe.Slug + ".svg"), 800, 600);
                        plot.SavePdf(Path.Combine(formats, recipe.Slug + ".pdf"), 800, 600);
                    }
                    Check("cookbook " + recipe.Slug, "plot has plottables", plot.PlottableList.Count > 0);
                    Console.WriteLine("cookbook {0}: ok ({1} plottables)", recipe.Slug, plot.PlottableList.Count);

                    if (recipe.Slug == "custom-vortex-quiver")
                    {
                        // the user-defined plottable takes part in hit testing like the built-in ones
                        plot.RenderManager.Backend = new SvgBackend();
                        plot.Render(800, 600);
                        Pixel p;
                        plot.TryGetPixel(new Coordinates3D(2, 2, 2), out p);
                        var hit = plot.HitTest(p, 6);
                        Console.WriteLine("cookbook {0}: hit at arrow origin -> {1}", recipe.Slug, hit);
                        Check("cookbook " + recipe.Slug, "Quiver3D is hit-testable", hit != null && hit.Plottable is Plot3D.Examples.Quiver3D);
                    }
                }
                catch (Exception ex)
                {
                    failures++;
                    Console.WriteLine("cookbook {0}: EXCEPTION {1}", recipe.Slug, ex);
                }
            }
        }

        /// <summary>Runs the headless examples (docs/headless.md) and checks what they produce.</summary>
        private static void Headless(string outDir)
        {
            string dir = Path.Combine(outDir, "headless");
            Directory.CreateDirectory(dir);
            try
            {
                HeadlessExamples.SaveFigure(dir);
                HeadlessExamples.Turntable(dir);
                HeadlessExamples.ParameterSweep(dir);
                string svg;
                byte[] png;
                HeadlessExamples.InMemory(out svg, out png);

                foreach (string f in new[] { "peaks.svg", "peaks.png", "peaks.pdf", "turntable_00.png", "turntable_71.png", "sweep_k2.0.png" })
                    Check("headless", f + " written", File.Exists(Path.Combine(dir, f)) && new FileInfo(Path.Combine(dir, f)).Length > 1000);
                Check("headless", "SVG in memory", svg.Contains("<svg"));
                Check("headless", "PNG in memory", png.Length > 8 && png[0] == 0x89 && png[1] == (byte)'P' && png[2] == (byte)'N' && png[3] == (byte)'G');
                Console.WriteLine("headless: {0} files, in-memory SVG {1} chars, PNG {2} bytes", Directory.GetFiles(dir).Length, svg.Length, png.Length);
            }
            catch (Exception ex)
            {
                failures++;
                Console.WriteLine("headless: EXCEPTION {0}", ex);
            }
        }

        /// <summary>Built-in text measurement (no System.Drawing): known Arial advance widths.</summary>
        private static void BuiltInTextMetricsCheck()
        {
            var measurer = new Plot3D.Rendering.BuiltInTextMeasurer();
            PixelSize hello = measurer.Measure("Hello", 100);           // H e l l o = 1479+1139+455+455+1139 = 4667 / 2048 em
            PixelSize empty = measurer.Measure("", 12);
            PixelSize accents = measurer.Measure("Façade α₃ −1", 14);
            Console.WriteLine("text metrics: Hello@100 = {0}x{1}, accents@14 = {2}x{3}", hello.Width, hello.Height, accents.Width, accents.Height);
            Check("text metrics", "Hello@100 is 228 px wide (+2 padding)", hello.Width == 230);
            Check("text metrics", "line height = (ascent + descent) at 100 px", hello.Height == 114);
            Check("text metrics", "empty text", empty.Width == 0 && empty.Height == 0);
            Check("text metrics", "accents, Greek, subscripts, minus are measured", accents.Width > 40);
        }

        /// <summary>
        /// Zoom at a pixel keeps that pixel fixed for any canvas size, also when the host renders the screen with its
        /// own backend each frame (Blazor, Avalonia Skia): RenderScreen must update LastRender (it used 800x600).
        /// </summary>
        private static void ZoomAtKeepsThePixel()
        {
            foreach (var size in new[] { new[] { 800, 600 }, new[] { 393, 393 }, new[] { 600, 800 } })
            {
                var plot = Plot3D.Examples.Cookbook.Get("axes-matlab-style").CreatePlot();
                plot.RenderScreen(new SvgBackend(), size[0], size[1]);
                var probes = new[] { new Coordinates3D(0, 0, 0), new Coordinates3D(2, 2, 0) };
                Pixel a0, b0, a1, b1;
                plot.TryGetPixel(probes[0], out a0); plot.TryGetPixel(probes[1], out b0);
                var anchor = new Pixel(120, 260);
                plot.ZoomAt(anchor, 0.8f);
                plot.RenderScreen(new SvgBackend(), size[0], size[1]);
                plot.TryGetPixel(probes[0], out a1); plot.TryGetPixel(probes[1], out b1);
                // c = f + k (b - f): the fixed point f must be the anchor
                double k = Math.Sqrt(Math.Pow(a1.X - b1.X, 2) + Math.Pow(a1.Y - b1.Y, 2)) / Math.Sqrt(Math.Pow(a0.X - b0.X, 2) + Math.Pow(a0.Y - b0.Y, 2));
                double fx = (a1.X - k * a0.X) / (1 - k), fy = (a1.Y - k * a0.Y) / (1 - k);
                Console.WriteLine("zoom at pixel {0}x{1}: scale {2:0.000}, fixed point ({3:0.0}, {4:0.0})", size[0], size[1], k, fx, fy);
                Check("zoom at pixel " + size[0] + "x" + size[1], "the anchor stays fixed", Math.Abs(fx - 120) < 1 && Math.Abs(fy - 260) < 1);
            }
        }

        /// <summary>Records the meshes a plot draws.</summary>
        private sealed class MeshRecorder : IRenderBackend
        {
            public readonly List<MeshData> Meshes = new List<MeshData>();
            public string Name { get { return "recorder"; } }
            public bool IsInteractive { get { return false; } }
            public void BeginFrame(PixelSize size) { }
            public void Clear(Color background) { }
            public void EndFrame() { }
            public void SetViewport(int x, int y, int width, int height) { }
            public void ResetViewport() { }
            public void Draw(MeshData mesh, PrimitiveKind kind, System.Numerics.Matrix4x4 toClip, DrawStyle style) { if (mesh.HasNormals) Meshes.Add(mesh); }
            public void DrawText(string text, Pixel anchor, float fontSizePx, Color color, Alignment alignment) { }
            public PixelSize MeasureText(string text, float fontSizePx) { return new PixelSize((int)(text.Length * fontSizePx * 0.5f), (int)fontSizePx); }
            public void DrawTextInFrame(string text, TextFrame frame, Color color, Alignment alignment, DepthMode depth) { }
            public void Dispose() { }
        }

        /// <summary>
        /// The panes and grids drawn at the back of the box depend only on the camera's octant (azimuth and
        /// elevation), not on where the eye is: a big pan or a close perspective eye must not swap them.
        /// </summary>
        private static void BackPanesDependOnlyOnOctant()
        {
            int changed = 0;
            foreach (float az in new[] { -60f, 30f, 120f, 210f })
                foreach (float el in new[] { 25f, -25f })
                {
                    var plot = new Plot();
                    plot.Add.Function((x, y) => Math.Sin(x) * Math.Cos(y), -3, 3, -3, 3, 20, 20);
                    plot.Camera.Azimuth = az;
                    plot.Camera.Elevation = el;
                    plot.AutoZoom();
                    string reference = BackPanes(plot);
                    plot.PanBy(500, 350);
                    string panned = BackPanes(plot);
                    plot.Camera.Orthographic = false;
                    plot.Camera.Distance = plot.Camera.MinDistance * 4;
                    string close = BackPanes(plot);
                    if (panned != reference || close != reference) changed++;
                }
            Check("back panes", "depend only on the camera octant (pan and a close perspective eye change nothing)", changed == 0);
        }

        private sealed class TestControl : IPlotControl3D
        {
            public Plot Plot { get; set; }
            public Plot3D.Interactivity.UserInputProcessor UserInputProcessor { get; set; }
            public void Refresh() { Plot.RenderScreen(new SvgBackend(), 800, 600); }
        }

        private static bool Near(Coordinates3D c, double x, double y, double z)
        {
            return Math.Abs(c.X - x) < 1e-4 && Math.Abs(c.Y - y) < 1e-4 && Math.Abs(c.Z - z) < 1e-4;
        }

        /// <summary>Transform3D math, and a transformed plottable's limits, hit test and lighting.</summary>
        private static void TransformPlacesTheData()
        {
            const string name = "transform";
            var t = new Transform3D { Pivot = new Coordinates3D(1, 0, 0) };
            Check(name, "a pivot alone moves nothing", t.IsIdentity && Near(t.Apply(new Coordinates3D(2, 0, 0)), 2, 0, 0));
            t.SetRotation(0, 0, 90);
            Check(name, "yaw 90 about the pivot: (2,0,0) -> (1,1,0)", Near(t.Apply(new Coordinates3D(2, 0, 0)), 1, 1, 0));
            Check(name, "inverse round trip", Near(t.ApplyInverse(t.Apply(new Coordinates3D(0.3, -2, 5))), 0.3, -2, 5));

            var pitch = new Transform3D();
            pitch.SetRotation(0, 90, 0);
            Check(name, "positive pitch lowers the nose (+X) to -Z", Near(pitch.Apply(new Coordinates3D(1, 0, 0)), 0, 0, -1));
            var roll = new Transform3D();
            roll.SetRotation(90, 0, 0);
            Check(name, "positive roll turns +Y to +Z", Near(roll.Apply(new Coordinates3D(0, 1, 0)), 0, 0, 1));

            var child = new Transform3D { Parent = t, Translation = new Coordinates3D(0, 0, 1) };
            Check(name, "child moves with its parent", Near(child.Apply(new Coordinates3D(2, 0, 0)), 1, 1, 1));
            bool refused = false;
            try { t.Parent = child; } catch (ArgumentException) { refused = true; }
            Check(name, "a cycle of parents is refused", refused);

            var plot = new Plot();
            var scatter = plot.Add.Scatter(new double[] { 0, 1 }, new double[] { 0, 0 }, new double[] { 0, 0 });
            scatter.Transform.SetRotation(0, 0, 90);
            scatter.Transform.Translation = new Coordinates3D(0, 0, 2);
            AxisLimits3D limits = scatter.GetAxisLimits();
            Check(name, "limits follow the transform", Math.Abs(limits.XMax) < 1e-4 && Math.Abs(limits.YMax - 1) < 1e-4 && Math.Abs(limits.ZMin - 2) < 1e-4);

            plot.Axes.SetLimits(-3, 3, -3, 3, -3, 3);
            var control = new TestControl { Plot = plot };
            control.Refresh();
            Pixel pixel;
            bool projected = plot.TryGetPixel(new Coordinates3D(0, 1, 2), out pixel);
            HitTestResult hit = projected ? scatter.HitTest(pixel, 6) : null;
            Check(name, "hit test finds the moved point, with coordinates on the axes",
                hit != null && hit.Index == 1 && Near(hit.Coordinates, 0, 1, 2));
            Pixel original;
            plot.TryGetPixel(new Coordinates3D(1, 0, 0), out original);
            Check(name, "nothing is left where the data was", scatter.HitTest(original, 6) == null);

            var lit = new Plot3D.Rendering.DrawStyle { Lit = true, LightDirection = Vector3.UnitZ, ViewDirection = Vector3.UnitZ, Ambient = 0.2f };
            float plain = lit.Shade(Vector4.One, Vector3.UnitZ).X;
            lit.NormalMatrix = Matrix4x4.CreateFromQuaternion(Transform3D.FromAxisAngle(Vector3.UnitX, 90));
            float turned = lit.Shade(Vector4.One, Vector3.UnitZ).X;
            Check(name, "normals turn with the body (lighting)", Math.Abs(plain - 1f) < 1e-4 && Math.Abs(turned - 0.2f) < 1e-4);

            // per-axis scale, with normals kept perpendicular (inverse transpose)
            var stretched = new ProbeScatter();
            stretched.Transform.Scale = new Vector3(1, 1, 2);
            Check(name, "per-axis scale stretches the body", Near(stretched.Transform.Apply(new Coordinates3D(1, 1, 1)), 1, 1, 2));
            Vector3 n = Vector3.Normalize(Vector3.TransformNormal(Vector3.Normalize(new Vector3(0, 1, 1)), stretched.Normals));
            Vector3 expected = Vector3.Normalize(new Vector3(0, 2, 1));   // the plane y + z = 0 stretched to y + z/2 = 0
            Check(name, "normals of a stretched body stay perpendicular", Vector3.Distance(n, expected) < 1e-4);

            // axis stretch, and plottables that ignore it
            var exaggerated = new Plot();
            exaggerated.Axes.EqualScale = true;
            exaggerated.Axes.AxisScale = new Vector3(1, 1, 2);
            var body = new ProbeScatter();
            body.Transform.Translation = new Coordinates3D(1, 0, 0);
            exaggerated.Add.Plottable(body);
            exaggerated.Axes.SetLimits(-2, 2, -2, 2, -2, 2);   // after adding: adding auto-scales
            new TestControl { Plot = exaggerated }.Refresh();
            Vector3 half = exaggerated.Axes.GetWorldHalfExtents();
            Check(name, "AxisScale makes Z twice as long per unit", Math.Abs(half.Z / half.X - 2) < 1e-3);
            bool stretchedByAxes = Near(body.Placed(new Coordinates3D(0, 0, 1)), 1, 0, 1);
            body.IgnoreAxisScale = true;
            bool trueShape = Near(body.Placed(new Coordinates3D(0, 0, 1)), 1, 0, 0.5) && Near(body.Placed(new Coordinates3D(1, 0, 0)), 2, 0, 0);
            Check(name, "IgnoreAxisScale undoes the stretch around the placed pivot", stretchedByAxes && trueShape);
        }

        /// <summary>Animation tracks, the player's clock and camera offset, the control bar's input and the GIF writer.</summary>
        private static void PlayerPlaysAndTakesInput()
        {
            const string name = "player";
            var plot = new Plot();
            plot.Add.Function((x, y) => Math.Sin(x) * Math.Cos(y), -3, 3, -3, 3, 20, 20);
            var animation = new Plot3D.Animations.Animation();
            animation.Camera.Add(0, new Plot3D.Animations.CameraPose(-60, 30)).Add(10, new Plot3D.Animations.CameraPose(300, 30), Plot3D.Animations.Easing.Linear);
            double value = -1;
            animation.Value((p, v) => value = v).Add(0, 0, Plot3D.Animations.Easing.Linear).Add(10, 100);
            animation.Marker(4, "Turn");
            var control = new TestControl { Plot = plot };
            control.UserInputProcessor = new Plot3D.Interactivity.UserInputProcessor(control);
            control.Refresh();

            var player = new Plot3D.Animations.AnimationPlayer(plot, animation);
            player.Seek(5);
            Check(name, "tracks are interpolated", Math.Abs(value - 50) < 1e-9 && Math.Abs(plot.Camera.Azimuth - 120) < 1e-3);
            plot.Camera.Azimuth += 20;
            player.Seek(10);
            Check(name, "the user's rotation is kept on top of the animation's camera", Math.Abs(plot.Camera.Azimuth - 320) < 1e-3);
            player.ResetCameraOffset();
            Check(name, "ResetCameraOffset returns to the animation's view", Math.Abs(plot.Camera.Azimuth - 300) < 1e-3);
            player.Seek(2);
            player.StepFrame(3);
            Check(name, "frame steps at 30 fps", Math.Abs(player.Time - 2.1) < 1e-9);

            var overlay = new Plot3D.Animations.PlayerOverlay(player);
            plot.Overlays.Add(overlay);
            control.UserInputProcessor.UserActionResponses.Insert(0, new Plot3D.Animations.PlayerInputResponse(overlay));
            player.Seek(4);
            control.Refresh();
            var left = Plot3D.Interactivity.StandardMouseButtons.Left;
            var play = new Pixel(26, 582);   // play button: bottom-left of the 800×600 canvas
            control.UserInputProcessor.ProcessMouseMove(play);
            control.UserInputProcessor.ProcessMouseDown(play, left);
            control.UserInputProcessor.ProcessMouseUp(play, left);
            bool playing = player.IsPlaying;
            player.Pause();
            Pixel from = new Pixel(12 + 0.75f * 776, 554), to = new Pixel(12 + 0.5f * 776, 556);   // progress bar
            control.UserInputProcessor.ProcessMouseMove(from);
            control.UserInputProcessor.ProcessMouseDown(from, left);
            control.UserInputProcessor.ProcessMouseMove(to);
            control.UserInputProcessor.ProcessMouseUp(to, left);
            Check(name, "the play button plays and the progress bar scrubs", playing && Math.Abs(player.Time - 5) < 0.05);
            control.UserInputProcessor.ProcessKeyDown(Plot3D.Interactivity.StandardKeys.Character('1'));
            Check(name, "digit keys seek and do not reach the view presets", Math.Abs(player.Time - 1) < 1e-6 && plot.Camera.Elevation < 80);
            float azimuth = plot.Camera.Azimuth;
            control.UserInputProcessor.ProcessMouseDown(new Pixel(400, 300), Plot3D.Interactivity.StandardMouseButtons.Right);
            control.UserInputProcessor.ProcessMouseMove(new Pixel(450, 300));
            control.UserInputProcessor.ProcessMouseUp(new Pixel(450, 300), Plot3D.Interactivity.StandardMouseButtons.Right);
            Check(name, "rotating the scene still works", Math.Abs(plot.Camera.Azimuth - azimuth) > 1);

            string gif = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "plot3d-test.gif");
            using (var writer = new Plot3D.Animations.GifWriter(gif, 32, 24, 10))
                for (int f = 0; f < 3; f++) writer.AddFrame(Enumerable.Repeat((byte)(80 * f), 32 * 24 * 4).ToArray());
            byte[] bytes = System.IO.File.ReadAllBytes(gif);
            plot.PlottableList.Clear();
            Check(name, "clearing the plottables keeps the overlays", plot.Overlays.Contains(overlay));

            // settings menu: gear opens it, a switch flips, a choice opens its page, a disabled button does nothing
            bool flag = true;
            int picked = 0, clicked = 0;
            overlay.ShowSettings = true;
            overlay.SettingsMenu.Add(new Plot3D.Animations.MenuToggle("Flag", () => flag, v => flag = v));
            overlay.SettingsMenu.Add(new Plot3D.Animations.MenuChoice("Pick", new[] { "a", "b", "c" }, 0, i => picked = i));
            overlay.SettingsMenu.Add(new Plot3D.Animations.MenuAction("Off", () => clicked++) { IsEnabled = false });
            control.Refresh();
            Action<Pixel> click = p =>
            {
                control.UserInputProcessor.ProcessMouseMove(p);
                control.UserInputProcessor.ProcessMouseDown(p, left);
                control.UserInputProcessor.ProcessMouseUp(p, left);
                control.Refresh();
            };
            click(new Pixel(738, 582));   // gear: left of the fullscreen button
            PixelRect row;
            bool opened = overlay.IsMenuOpen && overlay.TryGetMenuItemBounds(overlay.SettingsMenu[0], out row);
            overlay.TryGetMenuItemBounds(overlay.SettingsMenu[0], out row);
            click(row.Center);
            overlay.TryGetMenuItemBounds(overlay.SettingsMenu[1], out row);
            click(row.Center);
            overlay.TryGetMenuOptionBounds(2, out row);
            click(row.Center);
            overlay.TryGetMenuItemBounds(overlay.SettingsMenu[2], out row);
            click(row.Center);
            Check(name, "settings menu: opens, switches, picks an option, ignores a disabled row",
                opened && !flag && picked == 2 && clicked == 0 && overlay.IsMenuOpen);
            click(new Pixel(300, 200));
            Check(name, "a click outside closes the menu without playing", !overlay.IsMenuOpen && !player.IsPlaying);
            Check(name, "GIF file is complete", bytes.Length > 800 && System.Text.Encoding.ASCII.GetString(bytes, 0, 6) == "GIF89a" && bytes[bytes.Length - 1] == 0x3B);
        }

        /// <summary>On Windows, an MP4 written by Media Foundation (no ffmpeg) is a real H.264 file.</summary>
        private static void MediaFoundationWritesMp4()
        {
            if (Environment.OSVersion.Platform != PlatformID.Win32NT) return;
            if (!Plot3D.Animations.MediaFoundationWriter.IsAvailable)
            {
                Console.WriteLine("  media foundation: not available on this machine, skipped");
                return;
            }
            string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "plot3d-test.mp4");
            const int w = 160, h = 120;
            using (var writer = Plot3D.Animations.VideoWriter.Create(path, w, h, 30))
            {
                Check("media foundation", "Auto picks Media Foundation for .mp4 on Windows", writer is Plot3D.Animations.MediaFoundationWriter);
                var frame = new byte[w * h * 4];
                for (int f = 0; f < 30; f++)
                {
                    for (int i = 0; i < frame.Length; i += 4)
                    {
                        int x = i / 4 % w;
                        frame[i] = (byte)(x * 255 / w); frame[i + 1] = (byte)(f * 8); frame[i + 2] = 128; frame[i + 3] = 255;
                    }
                    writer.AddFrame(frame);
                }
            }
            byte[] bytes = System.IO.File.ReadAllBytes(path);
            string text = System.Text.Encoding.ASCII.GetString(bytes);
            bool ok = bytes.Length > 2000 && text.Substring(4, 4) == "ftyp" && text.Contains("avc1") && text.Contains("mdat");
            Console.WriteLine("  media foundation: wrote " + bytes.Length + " bytes, H.264 MP4: " + ok);
            Check("media foundation", "the MP4 has an ftyp box, H.264 (avc1) video and media data", ok);
        }

        /// <summary>A scatter that shows what Plottable3DBase computes for its transform.</summary>
        private sealed class ProbeScatter : Plot3D.Plottables.Scatter3D
        {
            public ProbeScatter() : base(new double[] { 0, 1 }, new double[] { 0, 0 }, new double[] { 0, 0 }) { }
            public Matrix4x4 Normals { get { return NormalMatrix; } }
            public Coordinates3D Placed(Coordinates3D bodyPoint) { return ToAxes(bodyPoint); }
        }

        /// <summary>A color with alpha makes a surface transparent, not only Opacity below 1.</summary>
        private static void TranslucentColorsAreTransparent()
        {
            var plot = new Plot();
            var surface = plot.Add.Function((x, y) => Math.Sin(x) * Math.Cos(y), -3, 3, -3, 3, 20, 20);
            var control = new TestControl { Plot = plot };
            control.Refresh();
            Check("translucent colors", "opaque colors and Opacity 1: opaque", !surface.IsTransparent);

            surface.SolidColor = new Color(30, 120, 200, 128);
            control.Refresh();
            Check("translucent colors", "solid color with alpha: transparent (sorted, no depth writes)", surface.IsTransparent);

            surface.SolidColor = new Color(30, 120, 200);
            control.Refresh();
            Check("translucent colors", "back to an opaque color: opaque", !surface.IsTransparent);
        }

        /// <summary>With Camera.Snap, a rotation drag lands on multiples of SnapAngle; without it, rotation is free.</summary>
        private static void RotationSnaps()
        {
            var control = new TestControl { Plot = new Plot() };
            control.Plot.Add.Function((x, y) => Math.Sin(x) * Math.Cos(y), -3, 3, -3, 3, 20, 20);
            control.UserInputProcessor = new Plot3D.Interactivity.UserInputProcessor(control);
            control.Refresh();
            Camera camera = control.Plot.Camera;

            Action<int, int> drag = (dx, dy) =>
            {
                var start = new Pixel(400, 300);
                control.UserInputProcessor.ProcessMouseDown(start, Plot3D.Interactivity.StandardMouseButtons.Right);
                for (int k = 1; k <= 10; k++)
                    control.UserInputProcessor.ProcessMouseMove(new Pixel(400 + dx * k / 10f, 300 + dy * k / 10f));
                control.UserInputProcessor.ProcessMouseUp(new Pixel(400 + dx, 300 + dy), Plot3D.Interactivity.StandardMouseButtons.Right);
            };

            drag(13, 0);
            Check("rotation snap", "off by default: rotation is free", Math.Abs(camera.Azimuth % 15) > 0.1f);

            camera.Azimuth = -60;
            camera.Elevation = 30;
            camera.Snap = true;
            drag(13, 0);   // 5.2°: stays on the step
            bool stays = Math.Abs(camera.Azimuth + 60) < 1e-3;
            drag(20, 0);   // 8°: next step
            bool steps = Math.Abs(camera.Azimuth + 75) < 1e-3;
            drag(0, -300); // up to the top view
            bool top = camera.Elevation > 89.8f;
            Check("rotation snap", "15° steps: small drags stay, larger ones step, the top view is reachable", stays && steps && top);

            camera.Snap = false;
            camera.MinElevation = 0;   // never from below
            drag(0, 600);              // drag far down
            bool floor = Math.Abs(camera.Elevation) < 1e-3;
            camera.Elevation = -45;
            bool code = Math.Abs(camera.Elevation) < 1e-3;
            camera.MinAzimuth = -90;
            camera.MaxAzimuth = -30;
            drag(800, 0);
            bool azMin = Math.Abs(camera.Azimuth + 90) < 1e-3;
            drag(-1600, 0);
            bool azMax = Math.Abs(camera.Azimuth + 30) < 1e-3;
            camera.ClearRotationLimits();
            camera.Elevation = -45;
            bool cleared = Math.Abs(camera.Elevation + 45) < 1e-3;
            Check("camera limits", "elevation and azimuth stay within the limits for drags and code; clearing removes them",
                floor && code && azMin && azMax && cleared);
        }

        /// <summary>AutoPlot3D picks grid, Delaunay or line from the layout of the points.</summary>
        private static void AutoPlotDetection()
        {
            Func<double, double, double> f = Plot3D.Examples.SampleData.Peaks;
            var rand = new Random(2);
            var gx = new List<double>(); var gy = new List<double>(); var gz = new List<double>();
            for (int i = 0; i < 30; i++)
                for (int j = 0; j < 25; j++)
                {
                    double x = -3 + 6.0 * i / 29, y = -2 + 5.0 * j / 24;
                    gx.Add(x); gy.Add(y); gz.Add(f(x, y));
                }
            int[] order = Enumerable.Range(0, gx.Count).OrderBy(_ => rand.Next()).ToArray();
            Expect("shuffled grid", order.Select(k => gx[k]), order.Select(k => gy[k]), order.Select(k => gz[k]), AutoPlotKind.Grid);
            Expect("grid missing a point (row order)", gx.Skip(1), gy.Skip(1), gz.Skip(1), AutoPlotKind.Delaunay);

            var sx = Enumerable.Range(0, 500).Select(_ => -3 + 6 * rand.NextDouble()).ToArray();
            var sy = Enumerable.Range(0, 500).Select(_ => -3 + 6 * rand.NextDouble()).ToArray();
            Expect("scattered samples", sx, sy, sx.Select((x, k) => f(x, sy[k])), AutoPlotKind.Delaunay);

            var t = Enumerable.Range(0, 400).Select(k => k * 0.1).ToArray();
            Expect("helix", t.Select(Math.Cos), t.Select(Math.Sin), t.Select(v => v * 0.2), AutoPlotKind.ScatterLine);

            var lx = new List<double>(); var ly = new List<double>(); var lz = new List<double>();
            double a = 1, b = 1, c = 1;
            for (int k = 0; k < 3000; k++)
            {
                double dx = 10 * (b - a), dy = a * (28 - c) - b, dz = a * b - 8.0 / 3 * c;
                a += 0.005 * dx; b += 0.005 * dy; c += 0.005 * dz;
                lx.Add(a); ly.Add(b); lz.Add(c);
            }
            Expect("Lorenz attractor", lx, ly, lz, AutoPlotKind.ScatterLine);
        }

        private static void Expect(string name, IEnumerable<double> xs, IEnumerable<double> ys, IEnumerable<double> zs, AutoPlotKind expected)
        {
            string reason;
            AutoPlot3D.Grid grid;
            AutoPlotKind kind = AutoPlot3D.Detect(xs.ToArray(), ys.ToArray(), zs.ToArray(), out reason, out grid);
            Console.WriteLine("auto plot, {0}: {1} ({2})", name, kind, reason);
            Check("auto plot", name + " is drawn as " + expected, kind == expected);
        }

        private static string BackPanes(Plot plot)
        {
            plot.RenderScreen(new SvgBackend(), 800, 600);
            AxesLayout layout = AxesLayout.Compute(plot.Axes.Primary);
            return layout.BackX + "," + layout.BackY + "," + layout.BackZ;
        }

        /// <summary>
        /// Vertices that coincide on the seam of a closed surface (sphere, torus) must have the same normal, or
        /// the shading shows a line. The torus seam has z = -7e-17 on one side and 0 on the other: a string key
        /// split them on .NET Core, which formats -0 as "-0".
        /// </summary>
        private static void SeamNormalsAreShared()
        {
            var plot = Plot3D.Examples.Cookbook.Get("lighting-fixed-in-scene").CreatePlot();
            var rec = new MeshRecorder();
            plot.RenderScreen(rec, 400, 400);
            int meshes = 0;
            foreach (MeshData m in rec.Meshes)
            {
                meshes++;
                var first = new Dictionary<string, int>();
                double worst = 0;
                int shared = 0;
                for (int v = 0; v < m.VertexCount; v++)
                {
                    string key = (long)Math.Round(m.Positions[3 * v] * 1e4) + "," + (long)Math.Round(m.Positions[3 * v + 1] * 1e4) + "," + (long)Math.Round(m.Positions[3 * v + 2] * 1e4);
                    int w;
                    if (!first.TryGetValue(key, out w)) { first[key] = v; continue; }
                    shared++;
                    double dot = 0, la = 0, lb = 0;
                    for (int k = 0; k < 3; k++)
                    {
                        double a = m.Normals[3 * v + k], b = m.Normals[3 * w + k];
                        dot += a * b; la += a * a; lb += b * b;
                    }
                    double c = Math.Abs(dot) / Math.Sqrt(la * lb);
                    worst = Math.Max(worst, 1 - c);
                }
                Console.WriteLine("seam normals, mesh {0}: {1} coincident vertices, worst 1-|cos| = {2:E2}", meshes, shared, worst);
                Check("seam normals mesh " + meshes, "coincident vertices share the normal", shared > 0 && worst < 1e-6);
            }
            Check("seam normals", "two lit meshes recorded", meshes == 2);
        }

        /// <summary>
        /// Skia must draw text even where the requested font is not installed (containers): the embedded Liberation
        /// Sans is the fallback. Counts dark pixels where the title goes.
        /// </summary>
        private static void SkiaTextIsDrawn(string outDir)
        {
            foreach (string family in new[] { "Segoe UI", "No Such Font Family" })
            {
                var plot = new Plot();
                plot.Add.Function((x, y) => 0, -1, 1, -1, 1, 4, 4);
                plot.Title("Test text ÅÇÕ 0123");
                var backend = new SkiaBackend { FontFamily = family };
                plot.Render(backend, 400, 300);
                int dark = 0;
                using (var bitmap = new SkiaSharp.SKBitmap(400, 300))
                using (var canvas = new SkiaSharp.SKCanvas(bitmap))
                {
                    canvas.Clear(SkiaSharp.SKColors.White);
                    backend.Paint(canvas);
                    for (int y = 0; y < 40; y++)
                        for (int x = 0; x < 400; x++)
                            if (bitmap.GetPixel(x, y).Red < 128) dark++;
                }
                Console.WriteLine("skia text with font '{0}': {1} dark pixels in the title band", family, dark);
                Check("skia text", "title drawn with font '" + family + "'", dark > 50);
            }
        }

                private static void Check(string name, string what, bool ok)
        {
            if (ok) return;
            failures++;
            Console.WriteLine("  FAIL [{0}] {1}", name, what);
        }
    }

    /// <summary>Test helper: crosshair at a fixed pixel, drawn on top (IRenderLast).</summary>
    internal sealed class PixelMarker : IPlottable3D, IRenderLast
    {
        private readonly Pixel pixel;

        public PixelMarker(Pixel pixel) { this.pixel = pixel; }

        public bool IsVisible { get; set; } = true;
        public IAxes3D Axes { get; set; } = new Axes3D();
        public IEnumerable<LegendItem> LegendItems { get { return Enumerable.Empty<LegendItem>(); } }
        public AxisLimits3D GetAxisLimits() { return AxisLimits3D.NoLimits; }
        public void Render(RenderPack rp) { }

        public void RenderLast(RenderPack rp)
        {
            var prim = rp.Primitives;
            var mvp = PrimitiveRenderer.PixelProjection(rp.Size);
            const float r = 16, gap = 0;
            prim.Line(pixel.X - r, pixel.Y, 0, pixel.X - gap, pixel.Y, 0);
            prim.Line(pixel.X + gap, pixel.Y, 0, pixel.X + r, pixel.Y, 0);
            prim.Line(pixel.X, pixel.Y - r, 0, pixel.X, pixel.Y - gap, 0);
            prim.Line(pixel.X, pixel.Y + gap, 0, pixel.X, pixel.Y + r, 0);
            prim.DrawLines(rp, mvp, new LineStyle { Color = new Color(220, 0, 0), Width = 1.5f }, DepthMode.Disabled);
            rp.DrawText(string.Format("pixel ({0:0}, {1:0})", pixel.X, pixel.Y), new Pixel(pixel.X + r + 4, pixel.Y - r),
                13f, new Color(220, 0, 0), Alignment.LowerLeft);
        }
    }

    /// <summary>Test helper: an IPlotControl3D without a window that counts refresh requests.</summary>
    internal sealed class FakeControl : IPlotControl3D
    {
        public FakeControl(Plot plot)
        {
            Plot = plot;
            UserInputProcessor = new Interactivity.UserInputProcessor(this);
        }

        public Plot Plot { get; private set; }
        public Interactivity.UserInputProcessor UserInputProcessor { get; private set; }
        public int RefreshCount { get; private set; }
        public void Refresh() { RefreshCount++; }
    }
}
