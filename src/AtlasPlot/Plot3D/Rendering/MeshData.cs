using System;
using System.Numerics;
using Color = ScottPlot.Color;
using Colors = ScottPlot.Colors;
using MarkerShape = ScottPlot.MarkerShape;

namespace AtlasPlot.Plot3D.Rendering
{
    /// <summary>How the vertices of a mesh are joined.</summary>
    public enum PrimitiveKind
    {
        /// <summary>One point per vertex.</summary>
        Points,

        /// <summary>One segment per pair of vertices.</summary>
        Lines,

        /// <summary>A polyline through the vertices in order.</summary>
        LineStrip,

        /// <summary>One triangle per three vertices.</summary>
        Triangles,
    }

    /// <summary>How a draw call interacts with depth.</summary>
    public enum DepthMode
    {
        /// <summary>Depth-tested and written (opaque geometry).</summary>
        Normal,

        /// <summary>Depth-tested but not written (transparent geometry).</summary>
        ReadOnly,

        /// <summary>Drawn on top of everything, in call order (overlays, labels, selection).</summary>
        Disabled,
    }

    /// <summary>
    /// Backend-neutral geometry in data units: positions plus optional per-vertex colors, normals and indices.
    /// Plottables build it once (when their data changes); each <see cref="IRenderBackend"/> compiles it into
    /// its own representation (GPU buffers, CPU arrays...) and recompiles only when <see cref="Version"/> changes.
    /// </summary>
    public sealed class MeshData
    {
        /// <summary>x, y, z of each vertex.</summary>
        public float[] Positions { get; private set; }

        /// <summary>RGBA per vertex (0..1), or null to use <see cref="DrawStyle.Color"/>.</summary>
        public float[] Colors { get; private set; }

        /// <summary>Normal per vertex in data space, or null.</summary>
        public float[] Normals { get; private set; }

        /// <summary>Indices, interpreted according to the <see cref="PrimitiveKind"/> of the draw call; null = sequential.</summary>
        public uint[] Indices { get; private set; }

        /// <summary>
        /// For backends that sort triangles instead of keeping a depth per pixel: how many consecutive triangles make a part
        /// (a face of a box) whose order among the other parts of this mesh is found exactly, as that of different meshes is. 0
        /// (the default) for a smooth surface, whose triangles are small and in order by their distance alone.
        /// </summary>
        internal int TrianglesPerPart { get; set; }

        /// <summary>Incremented on every <see cref="Set"/>; backends compare it with their cached copy.</summary>
        public int Version { get; private set; }

        /// <summary>Set by <see cref="Release"/>; backends free their copy at the start of the next frame.</summary>
        public bool IsReleased { get; private set; }

        /// <summary>Number of vertices.</summary>
        public int VertexCount { get { return Positions == null ? 0 : Positions.Length / 3; } }
        /// <summary>True if there are no vertices.</summary>
        public bool IsEmpty { get { return VertexCount == 0; } }
        /// <summary>True if each vertex has its own color.</summary>
        public bool HasColors { get { return Colors != null; } }
        /// <summary>True if each vertex has a normal (lit meshes).</summary>
        public bool HasNormals { get { return Normals != null; } }

        /// <summary>Replaces the mesh: positions (x, y, z), optional colors (r, g, b, a), normals and indices.</summary>
        public void Set(float[] positions, float[] colors = null, float[] normals = null, uint[] indices = null)
        {
            if (positions == null) throw new ArgumentNullException(nameof(positions));
            int n = positions.Length / 3;
            if (colors != null && colors.Length != n * 4) throw new ArgumentException("colors must have 4 floats per vertex");
            if (normals != null && normals.Length != n * 3) throw new ArgumentException("normals must have 3 floats per vertex");

            Positions = positions;
            Colors = colors;
            Normals = normals;
            Indices = indices;
            Version++;
            IsReleased = false;
        }

        /// <summary>Asks every backend to free its copy (the data itself is kept and can be drawn again).</summary>
        public void Release()
        {
            IsReleased = true;
        }

        /// <summary>Number of elements addressed by a draw call (indices if present, vertices otherwise).</summary>
        public int ElementCount { get { return Indices != null ? Indices.Length : VertexCount; } }

        /// <summary>The vertex index of element <paramref name="element"/> (itself without indices).</summary>
        public int GetIndex(int element) { return Indices != null ? (int)Indices[element] : element; }

        /// <summary>The position of vertex <paramref name="vertex"/>.</summary>
        public Vector3 GetPosition(int vertex)
        {
            return new Vector3(Positions[vertex * 3], Positions[vertex * 3 + 1], Positions[vertex * 3 + 2]);
        }

        /// <summary>The color of vertex <paramref name="vertex"/>.</summary>
        public Vector4 GetColor(int vertex)
        {
            return new Vector4(Colors[vertex * 4], Colors[vertex * 4 + 1], Colors[vertex * 4 + 2], Colors[vertex * 4 + 3]);
        }

        /// <summary>The normal of vertex <paramref name="vertex"/>.</summary>
        public Vector3 GetNormal(int vertex)
        {
            return new Vector3(Normals[vertex * 3], Normals[vertex * 3 + 1], Normals[vertex * 3 + 2]);
        }
    }

    /// <summary>Appearance of one draw call (the backend-neutral equivalent of shader uniforms and GL state).</summary>
    public sealed class DrawStyle
    {
        /// <summary>Uniform color; null uses the per-vertex colors of the mesh.</summary>
        public Color? Color { get; set; }

        /// <summary>Marker diameter in pixels for <see cref="PrimitiveKind.Points"/>.</summary>
        public float PointSize { get; set; } = 1f;

        /// <summary>Marker shape for <see cref="PrimitiveKind.Points"/>.</summary>
        public MarkerShape PointShape { get; set; } = MarkerShape.FilledCircle;

        /// <summary>Stroke width in pixels for open marker shapes, crosses and eks.</summary>
        public float PointLineWidth { get; set; } = 1.5f;
        /// <summary>Width of lines, in pixels.</summary>
        public float LineWidth { get; set; } = 1f;

        /// <summary>Two-sided diffuse lighting using the mesh normals (see <see cref="ViewDirection"/>).</summary>
        public bool Lit { get; set; }

        /// <summary>
        /// Rotates the mesh normals into data space before <see cref="NormalScale"/>: the rotation of the plottable's
        /// <see cref="Transform3D"/> (only its 3×3 part is used). Identity for meshes that are not transformed.
        /// </summary>
        public Matrix4x4 NormalMatrix { get; set; } = Matrix4x4.Identity;

        /// <summary>Converts data-space normals to world space (see <see cref="IAxes3D.NormalScale"/>).</summary>
        public Vector3 NormalScale { get; set; } = Vector3.One;

        /// <summary>Direction towards the light in world space.</summary>
        public Vector3 LightDirection { get; set; } = Vector3.UnitZ;

        /// <summary>
        /// Direction towards the camera in world space (<see cref="SceneTransform.ViewDirection"/>). With it, two-sided
        /// lighting turns each normal towards the camera and lights it with max(0, n·L): the side of a closed body that
        /// faces away from a fixed light gets only the ambient term. Zero: the older |n·L|, which also lit that side
        /// and left a crease where n·L changes sign.
        /// </summary>
        public Vector3 ViewDirection { get; set; }

        /// <summary>Light on every face whatever its direction, 0 to 1.</summary>
        public float Ambient { get; set; } = 0.35f;

        /// <summary>Multiplies the alpha of every color.</summary>
        public float Opacity { get; set; } = 1f;

        /// <summary>How the mesh is depth-tested against the scene.</summary>
        public DepthMode Depth { get; set; } = DepthMode.Normal;

        /// <summary>Pushes filled geometry slightly back so lines lying on it win (panes, surface under wireframe).</summary>
        public bool PushBack { get; set; }

        /// <summary>
        /// Geometry that is always behind the data (back panes, grid). GPU backends depth-test it normally;
        /// painter's-algorithm backends paint it first, in call order, instead of sorting it with the scene
        /// (a large pane has one average depth that would wrongly cover parts of the data).
        /// </summary>
        public bool Background { get; set; }

        /// <summary>Final color of a vertex after uniform/vertex color, lighting and opacity (used by software backends).</summary>
        internal Vector4 Shade(Vector4 vertexColor, Vector3 dataNormal)
        {
            Vector4 c = Color.HasValue ? Color.Value.ToVector4() : vertexColor;
            if (Lit)
            {
                Vector3 n = (NormalMatrix.IsIdentity ? dataNormal : Vector3.TransformNormal(dataNormal, NormalMatrix)) * NormalScale;
                float len = n.Length();
                float diffuse = 1f;
                if (len > 0)
                {
                    Vector3 nn = n / len;
                    float nl = Vector3.Dot(nn, Vector3.Normalize(LightDirection));
                    if (ViewDirection.LengthSquared() > 0)
                        diffuse = Math.Max(0f, Vector3.Dot(nn, ViewDirection) < 0 ? -nl : nl);   // normal faces the camera
                    else
                        diffuse = Math.Abs(nl);
                }
                if (float.IsNaN(diffuse)) diffuse = 1f;
                float light = Ambient + (1f - Ambient) * diffuse;
                c = new Vector4(c.X * light, c.Y * light, c.Z * light, c.W);
            }
            c.W *= Opacity;
            return c;
        }
    }
}
