using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Plot3D.Rendering.Software
{
    public enum Primitive2DKind { Triangle, Line, Point, Text }

    /// <summary>A projected, shaded primitive in pixel space, ready to be painted by a 2D engine.</summary>
    public sealed class Primitive2D
    {
        public Primitive2DKind Kind;
        public Pixel P0, P1, P2;

        /// <summary>Final RGBA (0..1) after lighting and opacity (flat color: average of the vertices).</summary>
        public Vector4 Color;

        /// <summary>Per-vertex colors of a triangle (after lighting), for smooth (Gouraud) shading.</summary>
        public Vector4 C0, C1, C2;

        /// <summary>True when the triangle's vertex colors differ and should be interpolated.</summary>
        public bool Smooth;

        /// <summary>Line width or marker diameter, in screen pixels.</summary>
        public float Size;

        /// <summary>Marker shape (points only).</summary>
        public MarkerShape Shape;

        /// <summary>Marker stroke width in screen pixels (open shapes, cross, eks).</summary>
        public float StrokeWidth;

        public string Text;
        public float FontSize;
        public Alignment Alignment;

        /// <summary>Text drawn in an affine frame (<see cref="TextFrame"/>) instead of upright at <see cref="P0"/>.</summary>
        public bool InFrame;
        public TextFrame Frame;

        /// <summary>Normalized device depth (larger = farther). Only meaningful in layer 0.</summary>
        public double Depth;

        /// <summary>-1 = background (call order), 0 = depth-sorted scene, 1 = overlay (call order), 2 = text (call order).</summary>
        public int Layer;
        public long Order;
    }

    /// <summary>
    /// Base for 2D engines (SVG, Skia...): projects meshes on the CPU, applies the same lighting as the GPU
    /// shader and collects <see cref="Primitive2D"/>s. <see cref="GetSortedPrimitives"/> returns them in
    /// painter's-algorithm order (far to near, then overlays and text), which replaces the depth buffer.
    /// </summary>
    public abstract class SoftwareBackendBase : IRenderBackend
    {
        private readonly List<Primitive2D> items = new List<Primitive2D>();
        private int vpX, vpY, vpW, vpH;
        private long order;

        public abstract string Name { get; }
        public bool IsInteractive { get { return false; } }

        public PixelSize CanvasSize { get; private set; }

        /// <summary>
        /// Interpolate colors inside triangles (Gouraud shading: lighting computed per vertex with the vertex normal),
        /// like the GPU does. When false each triangle gets one flat color.
        /// </summary>
        public bool SmoothShading { get; set; } = true;

        /// <summary>Triangles whose vertex colors differ by less than this (per channel, 0..1) are drawn flat.</summary>
        public float SmoothThreshold { get; set; } = 1.5f / 255f;
        public Color Background { get; private set; } = Colors.White;

        /// <summary>
        /// Depth bias for <see cref="DrawStyle.PushBack"/> geometry, as a fraction of the mesh's depth range, so lines
        /// lying on a surface (wireframe, markers) are painted after the triangles they rest on.
        /// </summary>
        public double PushBackFraction { get; set; } = 0.05;

        /// <summary>Minimum absolute depth bias for <see cref="DrawStyle.PushBack"/> geometry.</summary>
        public double PushBackMinimum { get; set; } = 1e-5;

        public virtual void BeginFrame(PixelSize size)
        {
            CanvasSize = size;
            items.Clear();
            order = 0;
            ResetViewport();
        }

        public virtual void Clear(Color background)
        {
            Background = background;
            items.Clear();
        }

        public virtual void EndFrame() { }

        public void SetViewport(int x, int y, int width, int height)
        {
            vpX = x; vpY = y; vpW = width; vpH = height;
        }

        public void ResetViewport()
        {
            SetViewport(0, 0, CanvasSize.Width, CanvasSize.Height);
        }

        public void Draw(MeshData mesh, PrimitiveKind kind, Matrix4x4 toClip, DrawStyle style)
        {
            if (mesh == null || mesh.IsEmpty) return;
            if (!mesh.HasColors && !style.Color.HasValue) return;

            int n = mesh.VertexCount;
            var pixels = new Pixel[n];
            var depths = new double[n];
            var visible = new bool[n];
            for (int v = 0; v < n; v++)
            {
                Vector4 clip = MathUtil.Transform(new Vector4(mesh.GetPosition(v), 1f), toClip);
                if (clip.W <= 1e-6f) continue;
                float nx = clip.X / clip.W, ny = clip.Y / clip.W;
                pixels[v] = new Pixel(vpX + (nx + 1f) * 0.5f * vpW, vpY + (1f - ny) * 0.5f * vpH);
                depths[v] = clip.Z / clip.W;
                visible[v] = true;
            }

            int layer = style.Background ? -1 : (style.Depth == DepthMode.Disabled ? 1 : 0);
            double bias = 0;
            if (style.PushBack)
            {
                double minDepth = double.MaxValue, maxDepth = double.MinValue;
                for (int v = 0; v < n; v++)
                {
                    if (!visible[v]) continue;
                    minDepth = System.Math.Min(minDepth, depths[v]);
                    maxDepth = System.Math.Max(maxDepth, depths[v]);
                }
                bias = maxDepth > minDepth ? System.Math.Max(PushBackMinimum, (maxDepth - minDepth) * PushBackFraction) : PushBackMinimum;
            }
            int count = mesh.ElementCount;

            switch (kind)
            {
                case PrimitiveKind.Triangles:
                    for (int e = 0; e + 2 < count; e += 3)
                    {
                        int a = mesh.GetIndex(e), b = mesh.GetIndex(e + 1), c = mesh.GetIndex(e + 2);
                        if (!visible[a] || !visible[b] || !visible[c]) continue;
                        // shade each vertex with its own color and normal (Gouraud), flat color = average
                        Vector4 c0 = style.Shade(VertexColor(mesh, a), VertexNormal(mesh, a));
                        Vector4 c1 = style.Shade(VertexColor(mesh, b), VertexNormal(mesh, b));
                        Vector4 c2 = style.Shade(VertexColor(mesh, c), VertexNormal(mesh, c));
                        Vector4 color = (c0 + c1 + c2) / 3f;
                        if (color.W <= 0) continue;
                        Add(new Primitive2D
                        {
                            Kind = Primitive2DKind.Triangle,
                            P0 = pixels[a], P1 = pixels[b], P2 = pixels[c],
                            Color = color,
                            C0 = c0, C1 = c1, C2 = c2,
                            Smooth = SmoothShading && (MaxDifference(c0, c1) > SmoothThreshold || MaxDifference(c0, c2) > SmoothThreshold),
                            Depth = (depths[a] + depths[b] + depths[c]) / 3 + bias,
                            Layer = layer,
                        });
                    }
                    break;

                case PrimitiveKind.Lines:
                case PrimitiveKind.LineStrip:
                    bool strip = kind == PrimitiveKind.LineStrip;
                    for (int e = strip ? 1 : 0; strip ? e < count : e + 1 < count; e += strip ? 1 : 2)
                    {
                        int a = mesh.GetIndex(strip ? e - 1 : e), b = mesh.GetIndex(strip ? e : e + 1);
                        if (!visible[a] || !visible[b]) continue;
                        Vector4 color = style.Shade((VertexColor(mesh, a) + VertexColor(mesh, b)) / 2f, Vector3.UnitZ);
                        if (color.W <= 0) continue;
                        Add(new Primitive2D
                        {
                            Kind = Primitive2DKind.Line,
                            P0 = pixels[a], P1 = pixels[b],
                            Color = color,
                            Size = style.LineWidth,
                            Depth = (depths[a] + depths[b]) / 2 + bias,
                            Layer = layer,
                        });
                    }
                    break;

                case PrimitiveKind.Points:
                    if (style.PointShape == MarkerShape.None || style.PointSize <= 0) break;
                    for (int e = 0; e < count; e++)
                    {
                        int a = mesh.GetIndex(e);
                        if (!visible[a]) continue;
                        Vector4 color = style.Shade(VertexColor(mesh, a), Vector3.UnitZ);
                        if (color.W <= 0) continue;
                        Add(new Primitive2D
                        {
                            Kind = Primitive2DKind.Point,
                            P0 = pixels[a],
                            Color = color,
                            Size = style.PointSize,
                            Shape = style.PointShape,
                            StrokeWidth = style.PointLineWidth,
                            Depth = depths[a] + bias,
                            Layer = layer,
                        });
                    }
                    break;
            }
        }

        public void DrawText(string text, Pixel anchor, float fontSizePx, Color color, Alignment alignment)
        {
            if (string.IsNullOrEmpty(text) || float.IsNaN(anchor.X) || float.IsNaN(anchor.Y)) return;
            Add(new Primitive2D
            {
                Kind = Primitive2DKind.Text,
                P0 = anchor,
                Color = color.ToVector4(),
                Text = text,
                FontSize = fontSizePx,
                Alignment = alignment,
                Layer = 2,
            });
        }

        public void DrawTextInFrame(string text, TextFrame frame, Color color, Alignment alignment, DepthMode depth)
        {
            if (string.IsNullOrEmpty(text) || float.IsNaN(frame.Origin.X) || float.IsNaN(frame.Origin.Y)) return;
            Add(new Primitive2D
            {
                Kind = Primitive2DKind.Text,
                P0 = frame.Origin,
                Color = color.ToVector4(),
                Text = text,
                FontSize = 1f,
                Alignment = alignment,
                InFrame = true,
                Frame = frame,
                Depth = frame.Depth,
                Layer = depth == DepthMode.Disabled ? 2 : 0, // depth-sorted with the scene unless drawn on top
            });
        }

        public virtual PixelSize MeasureText(string text, float fontSizePx)
        {
            return TextMeasurer.Measure(text, fontSizePx);
        }

        /// <summary>Primitives in paint order: background, scene far→near, overlays, text.</summary>
        public IEnumerable<Primitive2D> GetSortedPrimitives()
        {
            return items
                .OrderBy(p => p.Layer)
                .ThenByDescending(p => p.Layer == 0 ? p.Depth : 0.0)
                .ThenBy(p => p.Order);
        }

        public int PrimitiveCount { get { return items.Count; } }

        private void Add(Primitive2D p)
        {
            p.Order = order++;
            items.Add(p);
        }

        private static float MaxDifference(Vector4 a, Vector4 b)
        {
            return System.Math.Max(System.Math.Max(System.Math.Abs(a.X - b.X), System.Math.Abs(a.Y - b.Y)),
                                   System.Math.Max(System.Math.Abs(a.Z - b.Z), System.Math.Abs(a.W - b.W)));
        }

        private static Vector4 VertexColor(MeshData mesh, int v) { return mesh.HasColors ? mesh.GetColor(v) : Vector4.One; }
        private static Vector3 VertexNormal(MeshData mesh, int v) { return mesh.HasNormals ? mesh.GetNormal(v) : Vector3.UnitZ; }

        public virtual void Dispose() { items.Clear(); }
    }
}
