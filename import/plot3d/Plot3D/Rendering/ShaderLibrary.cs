using System;
using System.Collections.Generic;

namespace Plot3D.Rendering
{
    /// <summary>
    /// Lazily compiles and caches shader programs for one GL context. Custom plottables can register
    /// their own programs with <see cref="GetOrCreate"/>.
    /// </summary>
    public sealed class ShaderLibrary : IDisposable
    {
        private readonly Dictionary<string, ShaderProgram> programs = new Dictionary<string, ShaderProgram>();

        public ShaderProgram UniformColor
        {
            get { return GetOrCreate("UniformColor", BuiltInShaders.UniformColorVertex, BuiltInShaders.UniformColorFragment); }
        }

        public ShaderProgram VertexColor
        {
            get { return GetOrCreate("VertexColor", BuiltInShaders.VertexColorVertex, BuiltInShaders.VertexColorFragment); }
        }

        public ShaderProgram Lit
        {
            get { return GetOrCreate("Lit", BuiltInShaders.LitVertex, BuiltInShaders.LitFragment); }
        }

        public ShaderProgram Text
        {
            get { return GetOrCreate("Text", BuiltInShaders.TextVertex, BuiltInShaders.TextFragment); }
        }

        public ShaderProgram GetOrCreate(string name, string vertexSource, string fragmentSource)
        {
            ShaderProgram program;
            if (!programs.TryGetValue(name, out program))
            {
                program = new ShaderProgram(name, vertexSource, fragmentSource);
                programs[name] = program;
            }
            return program;
        }

        public void Dispose()
        {
            foreach (var p in programs.Values) p.Dispose();
            programs.Clear();
        }
    }
}
