using System;
using System.Collections.Generic;
using System.Numerics;
using AtlasPlot.Plot3D.Rendering;
using AtlasPlot.Plot3D.Rendering.Software;
using AtlasPlot.Plot3D;
using SkiaSharp;
using Color = ScottPlot.Color;
using Colors = ScottPlot.Colors;
using Pixel = ScottPlot.Pixel;
using PixelSize = ScottPlot.PixelSize;
using Alignment = ScottPlot.Alignment;
using MarkerStyle = ScottPlot.MarkerStyle;

namespace AtlasPlot.Skia.Plot3D
{
    /// <summary>
    /// Raster/vector export backend on SkiaSharp. Geometry is projected and depth-sorted on the CPU
    /// (painter's algorithm, triangle by triangle, so transparency blends correctly) and painted with
    /// anti-aliasing on any <see cref="SKCanvas"/>: bitmap (PNG/JPEG), PDF document or SKSvgCanvas.
    /// Marker sizes and line widths are screen pixels.
    /// </summary>
    internal sealed class SkiaBackend3D : SoftwareBackendBase
    {
        /// <inheritdoc/>
        public override string Name { get { return "Skia"; } }

        /// <summary>Font of 3D text (axis labels, annotations); the embedded Liberation Sans when it is not installed.</summary>
        public string FontFamily { get; set; } = "Segoe UI";

        /// <summary>Smooths the edges of lines, text and translucent triangles.</summary>
        public bool Antialias { get; set; } = true;

        /// <summary>
        /// Strokes opaque triangles with their own color so anti-aliased edges do not leave hairline seams
        /// between neighbors (translucent triangles are not stroked, to avoid double blending).
        /// </summary>
        public bool HideSeams { get; set; } = true;

        /// <summary>
        /// Vector targets (PDF): Skia's PDF backend does not support per-vertex colors (DrawVertices), so smooth
        /// triangles are drawn as linear-gradient pieces instead. Set for SVG and PDF export.
        /// </summary>
        public bool VectorOutput { get; set; }

        /// <summary>For vector output: largest color error, as a fraction of 255, before a smooth triangle is split.</summary>
        public float MaxGradientError { get; set; } = 4f / 255f;
        /// <summary>For vector output: how many times a smooth triangle may be split.</summary>
        public int MaxSubdivisionDepth { get; set; } = 4;
        /// <summary>For vector output: smallest triangle side, in pixels, that is still split.</summary>
        public float MinSubdivisionSizePx { get; set; } = 16f;

        static SkiaBackend3D() { NativeSkia.EnsureLoaded(); }   // before SkiaSharp's first native call (.NET Framework)

        private static readonly Dictionary<string, SKTypeface> typefaces = new Dictionary<string, SKTypeface>();
        private static SKTypeface embeddedFont;

        /// <summary>
        /// Liberation Sans (SIL OFL 1.1, Arial metrics, the font the layout measures with), embedded in this assembly:
        /// text is drawn even where no font is installed (containers, minimal Linux images).
        /// </summary>
        internal static SKTypeface EmbeddedTypeface
        {
            get
            {
                lock (typefaces)
                {
                    if (embeddedFont != null) return embeddedFont;
                    var assembly = typeof(SkiaBackend3D).Assembly;
                    foreach (string name in assembly.GetManifestResourceNames())
                    {
                        if (!name.EndsWith("LiberationSans-Regular.ttf", StringComparison.OrdinalIgnoreCase)) continue;
                        using (var stream = assembly.GetManifestResourceStream(name))
                        using (var buffer = new System.IO.MemoryStream())
                        {
                            stream.CopyTo(buffer);
                            embeddedFont = SKTypeface.FromData(SKData.CreateCopy(buffer.ToArray()));
                        }
                    }
                    return embeddedFont;
                }
            }
        }

        /// <summary>The installed family if it exists, otherwise the embedded Liberation Sans (never an empty font).</summary>
        private static SKTypeface ResolveTypeface(string family)
        {
            lock (typefaces)
            {
                SKTypeface typeface;
                if (typefaces.TryGetValue(family ?? "", out typeface)) return typeface;
                typeface = string.IsNullOrEmpty(family) ? null : SKTypeface.FromFamilyName(family);
                bool found = typeface != null && string.Equals(typeface.FamilyName, family, StringComparison.OrdinalIgnoreCase)
                             && typeface.GlyphCount > 0;
                if (!found) typeface = EmbeddedTypeface ?? typeface;
                typefaces[family ?? ""] = typeface;
                return typeface;
            }
        }

        /// <inheritdoc/>
        protected override PixelSize MeasureLine(string text, float fontSizePx)
        {
            if (string.IsNullOrEmpty(text)) return new PixelSize(0, 0);
            using (var paint = TextPaint(fontSizePx, Colors.Black, Alignment.UpperLeft))
            {
                float width = paint.MeasureText(text);
                SKFontMetrics m = paint.FontMetrics;
                return new PixelSize((int)Math.Ceiling(width) + 2, (int)Math.Ceiling(m.Descent - m.Ascent) + 2);
            }
        }

        /// <summary>Paints the primitives collected by the last render onto <paramref name="canvas"/>.</summary>
        public void Paint(SKCanvas canvas)
        {
            canvas.Clear(ToSk(Background.ToVector4()));

            using (var fill = new SKPaint { IsAntialias = Antialias, Style = SKPaintStyle.Fill })
            using (var stroke = new SKPaint { IsAntialias = Antialias, Style = SKPaintStyle.Stroke, StrokeCap = SKStrokeCap.Round, StrokeJoin = SKStrokeJoin.Round })
            using (var path = new SKPath())
            {
                var batch = new Batch(canvas, fill, stroke);
                foreach (Primitive2D p in GetSortedPrimitives())
                {
                    // consecutive triangles drawn without anti-aliasing, and consecutive lines of the same color and width,
                    // go to Skia in one call: far fewer calls (much faster in WebAssembly) and no pixel gaps between
                    // triangles of one mesh. Paint order is unchanged.
                    // every raster triangle goes to the batch (one watertight mesh): drawing some with anti-aliasing and
                    // others without left the background showing through where the two kinds meet. Silhouettes are
                    // smoothed by supersampling in GetImage; only anti-aliased translucent triangles (HideSeams off) and
                    // vector output (PDF) are painted one by one.
                    if (p.Kind == Primitive2DKind.Triangle && !VectorOutput && Batch.Safe(p) && (p.Smooth || p.Color.W >= 0.999f || !TriangleAntialias(p)))
                    {
                        batch.AddTriangle(p);
                        continue;
                    }
                    if (p.Kind == Primitive2DKind.Line && BatchStrokes && Batch.Safe(p))
                    {
                        batch.AddLine(p);
                        continue;
                    }
                    batch.Flush();
                    switch (p.Kind)
                    {
                        case Primitive2DKind.Triangle when p.Smooth && VectorOutput:
                            PaintGradientTriangle(canvas, p, fill, path);
                            break;

                        case Primitive2DKind.Triangle when p.Smooth:
                            // Gouraud: Skia interpolates the vertex colors (white paint keeps them unchanged)
                            fill.Color = SKColors.White;
                            DrawTriangles(canvas,
                                new[] { new SKPoint(p.P0.X, p.P0.Y), new SKPoint(p.P1.X, p.P1.Y), new SKPoint(p.P2.X, p.P2.Y) },
                                new[] { ToSk(p.C0), ToSk(p.C1), ToSk(p.C2) },
                                fill);
                            break;

                        case Primitive2DKind.Triangle:
                            path.Reset();
                            path.MoveTo(p.P0.X, p.P0.Y);
                            path.LineTo(p.P1.X, p.P1.Y);
                            path.LineTo(p.P2.X, p.P2.Y);
                            path.Close();
                            bool opaque = p.Color.W >= 0.999f;
                            bool seams = HideSeams && opaque;
                            fill.Color = ToSk(p.Color);
                            // translucent: no AA, so triangles sharing an edge cover each pixel exactly once (AA would
                            // leave lighter seams where two partial coverages combine)
                            fill.IsAntialias = Antialias && (opaque || !HideSeams);
                            fill.Style = seams ? SKPaintStyle.StrokeAndFill : SKPaintStyle.Fill;
                            fill.StrokeWidth = seams ? 0.5f : 0f;
                            canvas.DrawPath(path, fill);
                            fill.Style = SKPaintStyle.Fill;
                            fill.IsAntialias = Antialias;
                            break;

                        case Primitive2DKind.Line:
                            stroke.Color = ToSk(p.Color);
                            stroke.StrokeWidth = p.Size;
                            canvas.DrawLine(p.P0.X, p.P0.Y, p.P1.X, p.P1.Y, stroke);
                            break;

                        case Primitive2DKind.Point:
                            PaintMarker(canvas, p, fill, stroke, path);
                            break;

                        case Primitive2DKind.Text when p.InFrame:
                            {
                                const float reference = 64f;
                                TextFrame f = p.Frame;
                                var m = new SKMatrix
                                {
                                    ScaleX = f.EmRight.X / reference, SkewX = f.EmDown.X / reference, TransX = f.Origin.X,
                                    SkewY = f.EmRight.Y / reference, ScaleY = f.EmDown.Y / reference, TransY = f.Origin.Y,
                                    Persp0 = 0, Persp1 = 0, Persp2 = 1,
                                };
                                canvas.Save();
                                canvas.Concat(ref m);
                                using (var paint = TextPaint(reference, Colors.Black, p.Alignment))
                                {
                                    paint.Color = ToSk(p.Color);
                                    canvas.DrawText(p.Text, 0, BaselineOffset(paint, p.Alignment), paint);
                                }
                                canvas.Restore();
                            }
                            break;

                        case Primitive2DKind.Text:
                            using (var paint = TextPaint(p.FontSize, Colors.Black, p.Alignment))
                            {
                                paint.Color = ToSk(p.Color);
                                canvas.DrawText(p.Text, p.P0.X, p.P0.Y + BaselineOffset(paint, p.Alignment), paint);
                            }
                            break;
                    }
                }
                batch.Flush();
            }
        }

        /// <summary>
        /// Gouraud triangles with per-vertex colors. SkiaSharp 2.88's DrawVertices(mode, points, colors, paint) builds an
        /// SKVertices it does not keep alive during the native call, so the garbage collector can finalize it while Skia
        /// is still reading it (an intermittent AccessViolationException, more likely with large batches). Here the
        /// vertices are owned and disposed only after the draw.
        /// </summary>
        private static void DrawTriangles(SKCanvas canvas, SKPoint[] positions, SKColor[] colors, SKPaint paint)
        {
            using (SKVertices vertices = SKVertices.CreateCopy(SKVertexMode.Triangles, positions, colors))
            {
                canvas.DrawVertices(vertices, SKBlendMode.Modulate, paint);
                GC.KeepAlive(vertices);
            }
        }

        /// <summary>Draws consecutive lines of the same color and width in one call (default true).</summary>
        public bool BatchStrokes { get; set; } = true;

        /// <summary>Whether a flat triangle is painted with anti-aliasing (as a path) rather than in a batch.</summary>
        private bool TriangleAntialias(Primitive2D p)
        {
            bool opaque = p.Color.W >= 0.999f;
            return Antialias && (opaque || !HideSeams);
        }

        /// <summary>Accumulates triangles (DrawVertices) or lines (DrawPoints) and flushes them in one Skia call.</summary>
        private sealed class Batch
        {
            private readonly SKCanvas canvas;
            private readonly SKPaint fill, stroke;
            private readonly List<SKPoint> positions = new List<SKPoint>();
            private readonly List<SKColor> colors = new List<SKColor>();
            private readonly List<SKPoint> lines = new List<SKPoint>();
            private SKColor lineColor;
            private float lineWidth;

            public Batch(SKCanvas canvas, SKPaint fill, SKPaint stroke)
            {
                this.canvas = canvas;
                this.fill = fill;
                this.stroke = stroke;
            }

            /// <summary>Vertices per DrawVertices call: Skia's native code crashed with very large batches (Windows).</summary>
            private const int MaxBatchVertices = 12000;

            /// <summary>
            /// Largest coordinate sent to DrawVertices/DrawPoints. Skia's native batch rasterizers have crashed on
            /// Windows with non-finite or very distant vertices (geometry crossing the near plane); such primitives
            /// are drawn one by one as paths instead.
            /// </summary>
            private const float MaxCoordinate = 1e5f;

            private static bool Ok(float v) { return !float.IsNaN(v) && v > -MaxCoordinate && v < MaxCoordinate; }

            private static bool Ok(Vector4 c) { return !float.IsNaN(c.X) && !float.IsNaN(c.Y) && !float.IsNaN(c.Z) && !float.IsNaN(c.W); }

            public static bool Safe(Primitive2D p)
            {
                if (!Ok(p.P0.X) || !Ok(p.P0.Y) || !Ok(p.P1.X) || !Ok(p.P1.Y) || !Ok(p.Color)) return false;
                if (p.Kind == Primitive2DKind.Triangle)
                {
                    if (!Ok(p.P2.X) || !Ok(p.P2.Y)) return false;
                    if (p.Smooth && (!Ok(p.C0) || !Ok(p.C1) || !Ok(p.C2))) return false;
                }
                return true;
            }

            public void AddTriangle(Primitive2D p)
            {
                if (lines.Count > 0 || positions.Count >= MaxBatchVertices) Flush();
                positions.Add(new SKPoint(p.P0.X, p.P0.Y));
                positions.Add(new SKPoint(p.P1.X, p.P1.Y));
                positions.Add(new SKPoint(p.P2.X, p.P2.Y));
                if (p.Smooth)
                {
                    colors.Add(ToSk(p.C0)); colors.Add(ToSk(p.C1)); colors.Add(ToSk(p.C2));
                }
                else
                {
                    SKColor c = ToSk(p.Color);
                    colors.Add(c); colors.Add(c); colors.Add(c);
                }
            }

            public void AddLine(Primitive2D p)
            {
                SKColor c = ToSk(p.Color);
                if (positions.Count > 0 || lines.Count >= MaxBatchVertices || (lines.Count > 0 && (c != lineColor || p.Size != lineWidth))) Flush();
                lineColor = c;
                lineWidth = p.Size;
                lines.Add(new SKPoint(p.P0.X, p.P0.Y));
                lines.Add(new SKPoint(p.P1.X, p.P1.Y));
            }

            public void Flush()
            {
                if (positions.Count > 0)
                {
                    // vertex colors are used as they are with a white paint
                    var color = fill.Color;
                    bool antialias = fill.IsAntialias;
                    fill.Color = SKColors.White;
                    fill.IsAntialias = false;
                    DrawTriangles(canvas, positions.ToArray(), colors.ToArray(), fill);
                    fill.Color = color;
                    fill.IsAntialias = antialias;
                    positions.Clear();
                    colors.Clear();
                }
                if (lines.Count > 0)
                {
                    stroke.Color = lineColor;
                    stroke.StrokeWidth = lineWidth;
                    canvas.DrawPoints(SKPointMode.Lines, lines.ToArray(), stroke);
                    lines.Clear();
                }
            }
        }

        /// <summary>Vertical offset from the anchor to the baseline for the given alignment.</summary>
        private static float BaselineOffset(SKPaint paint, Alignment alignment)
        {
            SKFontMetrics m = paint.FontMetrics;
            switch (alignment)
            {
                case Alignment.UpperLeft: case Alignment.UpperCenter: case Alignment.UpperRight: return -m.Ascent;
                case Alignment.LowerLeft: case Alignment.LowerCenter: case Alignment.LowerRight: return -m.Descent;
                default: return -(m.Ascent + m.Descent) / 2;
            }
        }

        /// <summary>Markers in screen pixels: p.Size is the diameter, p.StrokeWidth the outline width.</summary>
        private static void PaintMarker(SKCanvas canvas, Primitive2D p, SKPaint fill, SKPaint stroke, SKPath path)
        {
            float cx = p.P0.X, cy = p.P0.Y, size = p.Size;
            bool open = p.Shape.IsOpen();
            SKColor color = ToSk(p.Color);
            stroke.Color = color;
            stroke.StrokeWidth = p.StrokeWidth;
            fill.Color = color;

            if (MarkerGeometry.IsCircle(p.Shape))
            {
                if (open) canvas.DrawCircle(cx, cy, Math.Max((size - p.StrokeWidth) / 2, 0.1f), stroke);
                else canvas.DrawCircle(cx, cy, size / 2, fill);
                return;
            }

            if (MarkerGeometry.IsSegments(p.Shape))
            {
                Pixel[] s = MarkerGeometry.Segments(p.Shape, cx, cy, size);
                canvas.DrawLine(s[0].X, s[0].Y, s[1].X, s[1].Y, stroke);
                canvas.DrawLine(s[2].X, s[2].Y, s[3].X, s[3].Y, stroke);
                return;
            }

            Pixel[] poly = MarkerGeometry.Polygon(p.Shape, cx, cy, open ? size - p.StrokeWidth : size);
            if (poly.Length == 0) return;
            path.Reset();
            path.MoveTo(poly[0].X, poly[0].Y);
            for (int i = 1; i < poly.Length; i++) path.LineTo(poly[i].X, poly[i].Y);
            path.Close();
            canvas.DrawPath(path, open ? stroke : fill);
        }

        private SKPaint TextPaint(float size, Color color, Alignment alignment)
        {
            SKTextAlign align;
            switch (alignment)
            {
                case Alignment.UpperLeft: case Alignment.MiddleLeft: case Alignment.LowerLeft: align = SKTextAlign.Left; break;
                case Alignment.UpperRight: case Alignment.MiddleRight: case Alignment.LowerRight: align = SKTextAlign.Right; break;
                default: align = SKTextAlign.Center; break;
            }
            return new SKPaint
            {
                IsAntialias = Antialias,
                TextSize = size,
                TextAlign = align,
                Typeface = ResolveTypeface(FontFamily),
                Color = ToSk(color.ToVector4()),
            };
        }

        private void PaintGradientTriangle(SKCanvas canvas, Primitive2D p, SKPaint fill, SKPath path)
        {
            bool opaque = p.Color.W >= 0.999f;
            LinearGradientTessellator.Tessellate(
                new[] { p.P0, p.P1, p.P2 }, new[] { p.C0, p.C1, p.C2 },
                MaxGradientError, MaxSubdivisionDepth, MinSubdivisionSizePx,
                piece =>
                {
                    path.Reset();
                    path.MoveTo(piece.P0.X, piece.P0.Y);
                    path.LineTo(piece.P1.X, piece.P1.Y);
                    path.LineTo(piece.P2.X, piece.P2.Y);
                    path.Close();

                    SKShader shader = null;
                    if (piece.IsGradient)
                    {
                        // opaque stops + one alpha on the paint: translucent gradients with per-stop alpha come out
                        // too faint in PDF viewers (the alpha ends up applied twice); opacity is uniform per surface
                        shader = SKShader.CreateLinearGradient(
                            new SKPoint(piece.Start.X, piece.Start.Y), new SKPoint(piece.End.X, piece.End.Y),
                            new[] { ToSk(Opaque(piece.Colors[0])), ToSk(Opaque(piece.Colors[1])), ToSk(Opaque(piece.Colors[2])) },
                            piece.Offsets, SKShaderTileMode.Clamp);
                    }
                    fill.Shader = shader;
                    fill.Color = shader != null ? SKColors.White.WithAlpha(ToByte(piece.Average.W)) : ToSk(piece.Average);
                    bool seams = HideSeams && opaque;
                    fill.Style = seams ? SKPaintStyle.StrokeAndFill : SKPaintStyle.Fill;
                    fill.StrokeWidth = seams ? 0.5f : 0f;
                    canvas.DrawPath(path, fill);
                    fill.Shader = null;
                    fill.Style = SKPaintStyle.Fill;
                    if (shader != null) shader.Dispose();
                });
        }

        private static Vector4 Opaque(Vector4 c) { return new Vector4(c.X, c.Y, c.Z, 1f); }

        private static SKColor ToSk(Vector4 c)
        {
            return new SKColor(ToByte(c.X), ToByte(c.Y), ToByte(c.Z), ToByte(c.W));
        }

        private static byte ToByte(float v)
        {
            return (byte)Math.Round((v < 0 ? 0 : (v > 1 ? 1 : v)) * 255);
        }
    }
}
