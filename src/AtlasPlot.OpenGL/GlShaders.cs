using AtlasPlot.Plot3D;
using AtlasPlot.Plot3D.Rendering;
using MarkerShape = ScottPlot.MarkerShape;
namespace AtlasPlot.OpenGL
{
    /// <summary>Shading language and feature set the OpenGL backend targets.</summary>
    public enum GlProfile
    {
        /// <summary>Desktop OpenGL 3.3 core (Windows, Linux, macOS).</summary>
        Core33,

        /// <summary>OpenGL ES 3.0 / WebGL2 (GLSL 300 es): phones, browsers, embedded devices.</summary>
        Es30,
    }

    /// <summary>GLSL 3.30 sources used by <see cref="GlBackend3D"/>.</summary>
    internal static class GlShaders
    {
        /// <summary>
        /// The sources are written once in GLSL 3.30; for GLSL 300 es only the header changes (version line and default
        /// precisions). Everything else used here (explicit attribute locations, fwidth, texture, integer uniforms)
        /// is common to both.
        /// </summary>
        public static string For(GlProfile profile, string source)
        {
            if (profile != GlProfile.Es30) return source;
            return source.Replace("#version 330 core", "#version 300 es\nprecision highp float;\nprecision highp int;");
        }

        /// <summary>
        /// The number <c>markerDistance</c> takes for a marker shape (1 FilledCircle … 10 Eks; 0 = a square). Shapes the
        /// shader has no outline for are drawn as the nearest one it has.
        /// </summary>
        public static int MarkerCode(MarkerShape shape)
        {
            switch (shape)
            {
                case MarkerShape.FilledCircle: return 1;
                case MarkerShape.OpenCircle: case MarkerShape.OpenCircleWithDot: case MarkerShape.OpenCircleWithCross:
                case MarkerShape.OpenCircleWithEks: case MarkerShape.CircleWithLineLeft: case MarkerShape.CircleWithLineRight: return 2;
                case MarkerShape.FilledSquare: return 3;
                case MarkerShape.OpenSquare: return 4;
                case MarkerShape.FilledDiamond: return 5;
                case MarkerShape.OpenDiamond: return 6;
                case MarkerShape.FilledTriangleUp: case MarkerShape.FilledTriangleDown: return 7;
                case MarkerShape.OpenTriangleUp: case MarkerShape.OpenTriangleDown: case MarkerShape.TriangleWithLineLeft:
                case MarkerShape.TriangleWithLineRight: case MarkerShape.TriUp: case MarkerShape.TriDown: return 8;
                case MarkerShape.Cross: case MarkerShape.HashTag: case MarkerShape.VerticalBar: case MarkerShape.HorizontalBar: return 9;
                case MarkerShape.Eks: case MarkerShape.Asterisk: return 10;
                default: return 0;
            }
        }

        private const string MarkerFunctions = @"
// Signed distance (in point-sprite units, sprite spans [-0.5, 0.5]) to a marker shape; negative inside.
// Shape numbers follow the MarkerShape enum.
float sdBox(vec2 p, vec2 b) { vec2 q = abs(p) - b; return length(max(q, 0.0)) + min(max(q.x, q.y), 0.0); }
float sdCross(vec2 p, float t) { return min(sdBox(p, vec2(0.5, t)), sdBox(p, vec2(t, 0.5))); }
float sdTriangleUp(vec2 p)
{
    // apex at the top (gl_PointCoord y grows downward), base near the bottom
    float base = p.y - 0.4;
    float side = (abs(p.x) * 0.9 - (p.y + 0.5) * 0.5) / 1.0296;
    return max(base, side);
}
float markerDistance(vec2 p, int shape, float stroke)
{
    float r = 0.5 - stroke * 0.5;
    if (shape == 1) return length(p) - 0.5;                              // FilledCircle
    if (shape == 2) return abs(length(p) - r) - stroke * 0.5;            // OpenCircle
    if (shape == 3) return sdBox(p, vec2(0.5));                          // FilledSquare
    if (shape == 4) return abs(sdBox(p, vec2(r))) - stroke * 0.5;        // OpenSquare
    if (shape == 5) return (abs(p.x) + abs(p.y) - 0.5) * 0.7071;         // FilledDiamond
    if (shape == 6) return abs((abs(p.x) + abs(p.y) - r) * 0.7071) - stroke * 0.5; // OpenDiamond
    if (shape == 7) return sdTriangleUp(p);                              // FilledTriangleUp
    if (shape == 8) return abs(sdTriangleUp(p * (0.5 / r))) - stroke * 0.5; // OpenTriangleUp
    if (shape == 9) return sdCross(p, stroke * 0.5);                     // Cross
    vec2 q = vec2(p.x + p.y, p.y - p.x) * 0.7071;                       // Eks (cross rotated 45 degrees)
    return sdCross(q, stroke * 0.5);
}
";

        // One program for every mesh draw: uniform or per-vertex color, optional lighting, round points.
        public const string MeshVertex = @"#version 330 core
layout(location = 0) in vec3 aPos;
layout(location = 1) in vec4 aColor;
layout(location = 2) in vec3 aNormal;
uniform mat4 uMvp;
uniform float uPointSize;
uniform mat4 uNormalMatrix;   // rotation of the plottable's transform
uniform vec3 uNormalScale;
out vec4 vColor;
out vec3 vNormal;
void main()
{
    gl_Position = uMvp * vec4(aPos, 1.0);
    gl_PointSize = uPointSize;
    vColor = aColor;
    vNormal = (mat3(uNormalMatrix) * aNormal) * uNormalScale;
}";

        public const string MeshFragment = @"#version 330 core
in vec4 vColor;
in vec3 vNormal;
uniform int uUseVertexColor;
uniform vec4 uColor;
uniform int uPointShape;      // 0 = not a point draw, otherwise MarkerShape
uniform float uPointStroke;   // stroke width as a fraction of the point size
uniform int uLit;
uniform vec3 uLightDir;
uniform vec3 uViewDir;        // towards the camera; zero: |n.L| (older two-sided lighting)
uniform float uAmbient;
uniform float uOpacity;
out vec4 FragColor;
" + MarkerFunctions + @"
void main()
{
    vec4 color = uUseVertexColor == 1 ? vColor : uColor;
    if (uPointShape > 0)
    {
        float d = markerDistance(gl_PointCoord - vec2(0.5), uPointShape, uPointStroke);
        float aa = max(fwidth(d), 1e-4);
        float coverage = 1.0 - smoothstep(-aa, aa, d); // anti-aliased edge
        if (coverage <= 0.0) discard;
        color.a *= coverage;
    }
    if (uLit == 1)
    {
        vec3 n = normalize(vNormal);
        float nl = dot(n, normalize(uLightDir));
        float diffuse;
        if (dot(uViewDir, uViewDir) > 0.0)
            diffuse = max(dot(n, uViewDir) < 0.0 ? -nl : nl, 0.0);   // normal turned towards the camera
        else
            diffuse = abs(nl);
        color.rgb *= uAmbient + (1.0 - uAmbient) * diffuse;
    }
    FragColor = vec4(color.rgb, color.a * uOpacity);
}";

        // Lines and markers as screen-space quads (GlStrokeMesh, GlStrokeBatch): widths and sizes in pixels, round
        // line caps, anti-aliased edges computed from the distance to the segment or to the marker shape. The style of
        // each quad comes with its vertices (aStyle), so a batch of many plottables is one draw call; a mesh drawn on
        // its own leaves the attribute array off and sets aStyle with glVertexAttrib4f.
        public const string StrokeVertex = @"#version 330 core
layout(location = 0) in vec3 aPos;
layout(location = 1) in vec4 aColor;
layout(location = 3) in vec3 aOther;
layout(location = 4) in vec2 aCorner;
layout(location = 5) in vec4 aStyle; // x: line width or marker size (pixels), y: -1 line, 0 square marker, > 0 marker shape, z: marker stroke, w: opacity
uniform mat4 uMvp;
uniform vec2 uViewport;      // pixels of the current viewport
out vec4 vColor;
out vec2 vLocal;             // pixels: lines (along, across) from the first end; markers (x, y down) from the center
out float vLength;
flat out vec4 vStyle;
void main()
{
    vec4 clip = uMvp * vec4(aPos, 1.0);
    vec2 halfViewport = uViewport * 0.5;
    vColor = aColor;
    vStyle = aStyle;
    vec2 offset;
    if (aStyle.y > -0.5)
    {
        float h = aStyle.x * 0.5 + 1.0;
        offset = aCorner * h;
        vLocal = vec2(aCorner.x, -aCorner.y) * h;
        vLength = 0.0;
    }
    else
    {
        vec4 other = uMvp * vec4(aOther, 1.0);
        vec2 p = clip.xy / clip.w * halfViewport;
        vec2 q = other.xy / other.w * halfViewport;
        vec2 d = aCorner.x < 0.5 ? q - p : p - q;   // first end -> second end
        float len = length(d);
        vec2 dir = len > 1e-6 ? d / len : vec2(1.0, 0.0);
        vec2 normal = vec2(-dir.y, dir.x);
        float h = aStyle.x * 0.5 + 1.0;
        offset = normal * aCorner.y * h + dir * (aCorner.x < 0.5 ? -h : h);
        vLocal = vec2(aCorner.x < 0.5 ? -h : len + h, aCorner.y * h);
        vLength = len;
    }
    gl_Position = clip;
    gl_Position.xy += offset / halfViewport * clip.w;
}";

        public const string StrokeFragment = @"#version 330 core
in vec4 vColor;
in vec2 vLocal;
in float vLength;
flat in vec4 vStyle;
uniform int uUseVertexColor;
uniform vec4 uColor;
uniform int uPass;           // 0 = everything, 1 = solid core only (writes depth), 2 = anti-aliased fringe only
out vec4 FragColor;
" + MarkerFunctions + @"
void main()
{
    vec4 color = uUseVertexColor == 1 ? vColor : uColor;
    float size = vStyle.x;
    float coverage;
    if (vStyle.y > -0.5)
    {
        vec2 p = vLocal / max(size, 1e-3);
        int shape = int(vStyle.y + 0.5);
        float d = shape > 0 ? markerDistance(p, shape, vStyle.z) : sdBox(p, vec2(0.5));
        float aa = max(fwidth(d), 1e-4);
        coverage = 1.0 - smoothstep(-aa, aa, d);
    }
    else
    {
        float a = vLocal.x;
        float dist = a < 0.0 ? length(vLocal) : (a > vLength ? length(vec2(a - vLength, vLocal.y)) : abs(vLocal.y));
        coverage = clamp(max(size, 1.0) * 0.5 + 0.5 - dist, 0.0, 1.0) * min(size, 1.0);
    }
    if (coverage <= 0.0) discard;
    // the fringe of one segment must not hide the core of the next one through the depth buffer
    if (uPass == 1 && coverage < 0.5) discard;
    if (uPass == 2 && coverage >= 0.5) discard;
    FragColor = vec4(color.rgb, color.a * coverage * vStyle.w);
}";

        // Screen-space textured quads for text: white glyphs on black, red channel = coverage.
        public const string TextVertex = @"#version 330 core
layout(location = 0) in vec2 aPos;
layout(location = 1) in vec2 aUv;
uniform mat4 uProjection;
uniform float uDepth; // normalized device depth (text in 3D planes / billboards with occlusion)
out vec2 vUv;
void main()
{
    gl_Position = uProjection * vec4(aPos, 0.0, 1.0);
    gl_Position.z = uDepth * gl_Position.w;
    vUv = aUv;
}";

        // Glyphs from the signed distance field atlas (FontAtlas): 0.5 on the outline, anti-aliased by the
        // screen-space rate of change, so the same texture works at any size, rotation or perspective.
        public const string TextFragment = @"#version 330 core
in vec2 vUv;
uniform sampler2D uTexture;
uniform vec4 uColor;
uniform float uEmbolden;
out vec4 FragColor;
void main()
{
    float d = texture(uTexture, vUv).r;
    float g = max(length(vec2(dFdx(d), dFdy(d))), 1e-5);   // distance units per screen pixel
    // outline moved out by uEmbolden pixels (small text matches hinted rasterizers), 1 px wide anti-aliasing
    float coverage = clamp((d - 0.5) / g + uEmbolden + 0.5, 0.0, 1.0);
    if (coverage <= 0.0) discard;
    FragColor = vec4(uColor.rgb, uColor.a * coverage);
}";
    }
}
