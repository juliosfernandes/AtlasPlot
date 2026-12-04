namespace Plot3D.Rendering.OpenGL
{
    /// <summary>GLSL 3.30 sources used by <see cref="OpenGlBackend"/>.</summary>
    internal static class GlShaders
    {
        // One program for every mesh draw: uniform or per-vertex color, optional lighting, round points.
        public const string MeshVertex = @"#version 330 core
layout(location = 0) in vec3 aPos;
layout(location = 1) in vec4 aColor;
layout(location = 2) in vec3 aNormal;
uniform mat4 uMvp;
uniform float uPointSize;
uniform vec3 uNormalScale;
out vec4 vColor;
out vec3 vNormal;
void main()
{
    gl_Position = uMvp * vec4(aPos, 1.0);
    gl_PointSize = uPointSize;
    vColor = aColor;
    vNormal = aNormal * uNormalScale;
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
uniform float uAmbient;
uniform float uOpacity;
out vec4 FragColor;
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
        float diffuse = abs(dot(normalize(vNormal), normalize(uLightDir)));
        color.rgb *= uAmbient + (1.0 - uAmbient) * diffuse;
    }
    FragColor = vec4(color.rgb, color.a * uOpacity);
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

        public const string TextFragment = @"#version 330 core
in vec2 vUv;
uniform sampler2D uTexture;
uniform vec4 uColor;
out vec4 FragColor;
void main()
{
    float coverage = texture(uTexture, vUv).r;
    FragColor = vec4(uColor.rgb, uColor.a * coverage);
}";
    }
}
