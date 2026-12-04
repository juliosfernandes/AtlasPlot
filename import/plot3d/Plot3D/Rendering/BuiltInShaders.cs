namespace Plot3D.Rendering
{
    /// <summary>GLSL 3.30 sources of the shaders shipped with the library.</summary>
    internal static class BuiltInShaders
    {
        // Position only, one color for the whole draw call (grid, box, panes, wireframes).
        public const string UniformColorVertex = @"#version 330 core
layout(location = 0) in vec3 aPos;
uniform mat4 uMvp;
void main() { gl_Position = uMvp * vec4(aPos, 1.0); }";

        public const string UniformColorFragment = @"#version 330 core
uniform vec4 uColor;
out vec4 FragColor;
void main() { FragColor = uColor; }";

        // Position + per-vertex RGBA. Used for lines and point markers (round when uRoundPoints == 1).
        public const string VertexColorVertex = @"#version 330 core
layout(location = 0) in vec3 aPos;
layout(location = 1) in vec4 aColor;
uniform mat4 uMvp;
uniform float uPointSize;
out vec4 vColor;
void main()
{
    gl_Position = uMvp * vec4(aPos, 1.0);
    gl_PointSize = uPointSize;
    vColor = aColor;
}";

        public const string VertexColorFragment = @"#version 330 core
in vec4 vColor;
uniform int uRoundPoints;
uniform vec4 uOverrideColor; // used when alpha > 0 (e.g. selection highlight)
out vec4 FragColor;
void main()
{
    if (uRoundPoints == 1)
    {
        vec2 c = gl_PointCoord - vec2(0.5);
        if (dot(c, c) > 0.25) discard;
    }
    FragColor = uOverrideColor.a > 0.0 ? uOverrideColor : vColor;
}";

        // Position + normal + RGBA, two-sided diffuse lighting. Normals are given in data space
        // and converted to world space with uNormalScale (inverse of the per-axis data scale).
        public const string LitVertex = @"#version 330 core
layout(location = 0) in vec3 aPos;
layout(location = 1) in vec3 aNormal;
layout(location = 2) in vec4 aColor;
uniform mat4 uMvp;
uniform vec3 uNormalScale;
out vec3 vNormal;
out vec4 vColor;
void main()
{
    gl_Position = uMvp * vec4(aPos, 1.0);
    vNormal = aNormal * uNormalScale;
    vColor = aColor;
}";

        public const string LitFragment = @"#version 330 core
in vec3 vNormal;
in vec4 vColor;
uniform vec3 uLightDir;
uniform float uAmbient;
uniform float uOpacity;
out vec4 FragColor;
void main()
{
    float diffuse = abs(dot(normalize(vNormal), normalize(uLightDir)));
    float light = uAmbient + (1.0 - uAmbient) * diffuse;
    FragColor = vec4(vColor.rgb * light, vColor.a * uOpacity);
}";

        // Screen-space textured quads for text. The texture holds white glyphs on black,
        // so the red channel is used as coverage.
        public const string TextVertex = @"#version 330 core
layout(location = 0) in vec2 aPos;
layout(location = 1) in vec2 aUv;
uniform mat4 uProjection;
out vec2 vUv;
void main()
{
    gl_Position = uProjection * vec4(aPos, 0.0, 1.0);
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
