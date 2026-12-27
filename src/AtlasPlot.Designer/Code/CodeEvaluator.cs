using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using AtlasPlot.Icons;

namespace AtlasPlot.Designer.Code
{
    /// <summary>An expression the designer cannot work out (it is kept as written, and not shown in the preview).</summary>
    public sealed class EvaluationException : Exception
    {
        /// <summary>Why.</summary>
        public EvaluationException(string message, Exception inner = null) : base(message, inner) { }
    }

    /// <summary>
    /// Works out the value of a C# expression of a designer file by reflection, for the preview: literals, enums,
    /// <c>new T(...)</c> with initializers, static and instance members and methods (extension methods too),
    /// <c>typeof</c>, casts, arithmetic and <c>|</c>, and the other controls of the file (<c>this.name</c>). Icons are
    /// found even before the project is built: an embedded resource, a file of the project, an image of a .resx.
    /// </summary>
    public sealed class CodeEvaluator
    {
        /// <summary>What <c>typeof(T).Assembly</c> gives for a type of the project not loaded: its resources are its files.</summary>
        public sealed class ProjectAssembly
        {
            private ProjectAssembly() { }

            /// <summary>The one.</summary>
            public static readonly ProjectAssembly Instance = new ProjectAssembly();
        }

        // a type named in the code that is not loaded: a type of the project not built yet
        private sealed class MissingType
        {
            public string Name;
        }

        private sealed class Token
        {
            public char Kind;      // 'i' identifier, 'n' number, 's' string, 'c' char, 'p' punctuation, 'e' end
            public string Text;
            public int Position;
            public override string ToString() { return Text; }
        }

        private readonly TypeResolver types;
        private List<Token> tokens;
        private int at;
        private static Dictionary<string, List<MethodInfo>> extensions;

        /// <summary>An evaluator for a file with these usings.</summary>
        public CodeEvaluator(TypeResolver types) { this.types = types; }

        /// <summary>The live object of a field of the file (<c>this.name</c>), or null.</summary>
        public Func<string, object> Field { get; set; }

        /// <summary>A path of the code made absolute: relative paths are those of the program at run time.</summary>
        public Func<string, string> ResolvePath { get; set; }

        /// <summary>A resource of the project by its name (or the end of it), read from its file: null if none.</summary>
        public Func<string, Stream> OpenResource { get; set; }

        /// <summary>The value of Properties.Resources.<i>name</i> read from the .resx of the project: null if none.</summary>
        public Func<string, object> ResxValue { get; set; }

        /// <summary>The value of <paramref name="code"/>, converted to <paramref name="type"/> when it is given.</summary>
        public object Evaluate(string code, Type type = null)
        {
            tokens = Tokenize(code);
            at = 0;
            object value = Expression();
            if (Peek.Kind != 'e') throw new EvaluationException("unexpected " + Peek.Text);
            if (value is MissingType) throw new EvaluationException("unknown type " + ((MissingType)value).Name);
            return type == null ? value : Convert(value, type);
        }

        /// <summary>Like <see cref="Evaluate"/>, but false instead of an exception.</summary>
        public bool TryEvaluate(string code, Type type, out object value, out string error)
        {
            try
            {
                value = Evaluate(code, type);
                error = null;
                return true;
            }
            catch (Exception e)
            {
                value = null;
                Exception inner = e is TargetInvocationException && e.InnerException != null ? e.InnerException : e;
                error = inner.Message;
                return false;
            }
        }

        #region Tokens

        private static List<Token> Tokenize(string code)
        {
            var list = new List<Token>();
            int i = 0;
            while (i < code.Length)
            {
                char c = code[i];
                if (char.IsWhiteSpace(c)) { i++; continue; }
                int start = i;
                if (c == '"' || (c == '@' && i + 1 < code.Length && code[i + 1] == '"'))
                {
                    i = CSharpText.SkipLiteral(code, i);
                    list.Add(new Token { Kind = 's', Text = code.Substring(start, i - start), Position = start });
                    continue;
                }
                if (c == '$') throw new EvaluationException("interpolated strings are not worked out");
                if (c == '\'')
                {
                    i = CSharpText.SkipLiteral(code, i);
                    list.Add(new Token { Kind = 'c', Text = code.Substring(start, i - start), Position = start });
                    continue;
                }
                if (char.IsDigit(c) || (c == '.' && i + 1 < code.Length && char.IsDigit(code[i + 1])))
                {
                    if (c == '0' && i + 1 < code.Length && (code[i + 1] == 'x' || code[i + 1] == 'X'))
                    {
                        i += 2;
                        while (i < code.Length && (Uri.IsHexDigit(code[i]) || code[i] == '_')) i++;
                    }
                    else
                    {
                        while (i < code.Length && (char.IsDigit(code[i]) || code[i] == '.' || code[i] == '_' ||
                               ((code[i] == 'e' || code[i] == 'E') && i + 1 < code.Length && (char.IsDigit(code[i + 1]) || code[i + 1] == '-' || code[i + 1] == '+')) ||
                               ((code[i] == '-' || code[i] == '+') && (code[i - 1] == 'e' || code[i - 1] == 'E'))))
                        {
                            if (code[i] == '.' && (i + 1 >= code.Length || !char.IsDigit(code[i + 1]))) break;   // 1.ToString()
                            i++;
                        }
                    }
                    while (i < code.Length && "fFdDmMuUlL".IndexOf(code[i]) >= 0) i++;
                    list.Add(new Token { Kind = 'n', Text = code.Substring(start, i - start), Position = start });
                    continue;
                }
                if (char.IsLetter(c) || c == '_' || c == '@')
                {
                    i++;
                    while (i < code.Length && (char.IsLetterOrDigit(code[i]) || code[i] == '_')) i++;
                    string word = code.Substring(start, i - start).TrimStart('@');
                    if (word == "global" && i + 1 < code.Length && code[i] == ':' && code[i + 1] == ':') { i += 2; continue; }
                    list.Add(new Token { Kind = 'i', Text = word, Position = start });
                    continue;
                }
                string two = i + 1 < code.Length ? code.Substring(i, 2) : "";
                if (two == "=>" || two == "&&" || two == "||" || two == "==" || two == "!=" || two == "<=" || two == ">=" || two == "??" || two == "<<" || two == ">>")
                {
                    list.Add(new Token { Kind = 'p', Text = two, Position = start });
                    i += 2;
                    continue;
                }
                list.Add(new Token { Kind = 'p', Text = c.ToString(), Position = start });
                i++;
            }
            list.Add(new Token { Kind = 'e', Text = "(end)", Position = code.Length });
            return list;
        }

        private Token Peek { get { return tokens[at]; } }
        private Token PeekAt(int ahead) { return tokens[Math.Min(at + ahead, tokens.Count - 1)]; }
        private Token Next() { return tokens[at++]; }
        private bool IsPunct(string p) { return Peek.Kind == 'p' && Peek.Text == p; }
        private bool Accept(string p)
        {
            if (!IsPunct(p)) return false;
            at++;
            return true;
        }
        private void Expect(string p)
        {
            if (!Accept(p)) throw new EvaluationException("'" + p + "' expected, not " + Peek.Text);
        }

        #endregion

        #region Expressions

        private object Expression()
        {
            if (IsLambda()) throw new EvaluationException("a lambda is not worked out");
            object value = Coalesce();
            if (Accept("?"))
            {
                object yes = Expression();
                Expect(":");
                object no = Expression();
                return Equals(value, true) ? yes : no;
            }
            return value;
        }

        private bool IsLambda()
        {
            if (Peek.Kind == 'i' && PeekAt(1).Text == "=>") return true;
            if (!IsPunct("(")) return false;
            int depth = 0;
            for (int i = at; i < tokens.Count; i++)
            {
                if (tokens[i].Text == "(") depth++;
                else if (tokens[i].Text == ")" && --depth == 0) return i + 1 < tokens.Count && tokens[i + 1].Text == "=>";
            }
            return false;
        }

        private object Coalesce()
        {
            object value = Or();
            while (Accept("??"))
            {
                object other = Or();
                if (value == null) value = other;
            }
            return value;
        }

        private object Or()
        {
            object value = Xor();
            while (IsPunct("|") || IsPunct("||"))
            {
                bool logical = Next().Text == "||";
                object right = Xor();
                value = logical ? (object)(Equals(value, true) || Equals(right, true)) : Bitwise(value, right, '|');
            }
            return value;
        }

        private object Xor()
        {
            object value = And();
            while (Accept("^")) value = Bitwise(value, And(), '^');
            return value;
        }

        private object And()
        {
            object value = Comparison();
            while (IsPunct("&") || IsPunct("&&"))
            {
                bool logical = Next().Text == "&&";
                object right = Comparison();
                value = logical ? (object)(Equals(value, true) && Equals(right, true)) : Bitwise(value, right, '&');
            }
            return value;
        }

        private object Comparison()
        {
            object value = Additive();
            while (IsPunct("==") || IsPunct("!="))
            {
                bool equal = Next().Text == "==";
                object right = Additive();
                value = equal == Equals(value, right);
            }
            return value;
        }

        private object Additive()
        {
            object value = Multiplicative();
            while (IsPunct("+") || IsPunct("-"))
            {
                char op = Next().Text[0];
                object right = Multiplicative();
                if (op == '+' && (value is string || right is string)) value = string.Concat(value, right);
                else value = Arithmetic(value, right, op);
            }
            return value;
        }

        private object Multiplicative()
        {
            object value = Unary();
            while (IsPunct("*") || IsPunct("/") || IsPunct("%")) { char op = Next().Text[0]; value = Arithmetic(value, Unary(), op); }
            return value;
        }

        private object Unary()
        {
            if (Accept("-")) return Arithmetic(0, Unary(), '-');
            if (Accept("+")) return Unary();
            if (Accept("!")) return !Equals(Unary(), true);
            if (Accept("~"))
            {
                object v = Unary();
                if (v is Enum) return Enum.ToObject(v.GetType(), ~System.Convert.ToInt64(v));
                return ~System.Convert.ToInt64(v);
            }
            if (IsPunct("(") && IsCast())
            {
                Next();
                Type t = TypeName();
                Expect(")");
                return Convert(Unary(), t);
            }
            return Postfix(Primary());
        }

        // (T)x: the parentheses hold a type and are followed by what starts a value
        private bool IsCast()
        {
            int save = at;
            try
            {
                Next();
                if (Peek.Kind != 'i') return false;
                var name = new List<string>();
                while (true)
                {
                    if (Peek.Kind != 'i') return false;
                    name.Add(Next().Text);
                    if (!Accept(".")) break;
                }
                Accept("?");
                if (!Accept(")")) return false;
                Type t = types.Resolve(string.Join(".", name));
                if (t == null) return false;
                Token after = Peek;
                return after.Kind == 'i' || after.Kind == 'n' || after.Kind == 's' || after.Kind == 'c' || after.Text == "(" || after.Text == "-";
            }
            finally { at = save; }
        }

        private Type TypeName()
        {
            var parts = new List<string>();
            while (true)
            {
                if (Peek.Kind != 'i') throw new EvaluationException("a type expected, not " + Peek.Text);
                parts.Add(Next().Text);
                if (!IsPunct(".") || PeekAt(1).Kind != 'i') break;
                Next();
            }
            if (IsPunct("<")) throw new EvaluationException("generic types are not worked out");
            string name = string.Join(".", parts);
            if (Accept("?")) name += "?";
            if (IsPunct("[") && PeekAt(1).Text == "]") { Next(); Next(); Type element = types.Resolve(name); if (element == null) throw new EvaluationException("unknown type " + name); return element.MakeArrayType(); }
            Type t = types.Resolve(name);
            if (t == null) throw new EvaluationException("unknown type " + name);
            return t;
        }

        private object Primary()
        {
            Token t = Peek;
            if (t.Kind == 'n') { Next(); return Number(t.Text); }
            if (t.Kind == 's') { Next(); return CSharpText.Unquote(t.Text); }
            if (t.Kind == 'c')
            {
                Next();
                string inner = CSharpText.Unquote("\"" + t.Text.Substring(1, t.Text.Length - 2).Replace("\"", "\\\"") + "\"");
                if (string.IsNullOrEmpty(inner)) throw new EvaluationException("bad character " + t.Text);
                return inner[0];
            }
            if (Accept("("))
            {
                object v = Expression();
                Expect(")");
                return v;
            }
            if (t.Kind != 'i') throw new EvaluationException("unexpected " + t.Text);
            switch (t.Text)
            {
                case "null": Next(); return null;
                case "true": Next(); return true;
                case "false": Next(); return false;
                case "new": Next(); return New();
                case "typeof":
                    {
                        Next();
                        Expect("(");
                        int save = at;
                        Type type;
                        try { type = TypeName(); }
                        catch (EvaluationException)
                        {
                            at = save;
                            var parts = new List<string>();
                            while (Peek.Kind == 'i' || IsPunct(".")) parts.Add(Next().Text);
                            Expect(")");
                            return new MissingType { Name = string.Concat(parts) };
                        }
                        Expect(")");
                        return type;
                    }
                case "nameof":
                    {
                        Next();
                        Expect("(");
                        string last = null;
                        while (!IsPunct(")") && Peek.Kind != 'e') { Token n = Next(); if (n.Kind == 'i') last = n.Text; }
                        Expect(")");
                        return last;
                    }
                case "default":
                    {
                        Next();
                        Expect("(");
                        Type type = TypeName();
                        Expect(")");
                        return type.IsValueType ? Activator.CreateInstance(type) : null;
                    }
                case "this":
                    {
                        Next();
                        if (!Accept(".")) throw new EvaluationException("'this' alone is not worked out");
                        string field = Next().Text;
                        object live = Field != null ? Field(field) : null;
                        if (live == null) throw new EvaluationException("no field " + field);
                        return live;
                    }
            }
            return Name();
        }

        // a dotted name: the longest start that is a type, then its members; or a field of the file
        private object Name()
        {
            var parts = new List<string> { Next().Text };
            int end = at;
            while (IsPunct(".") && PeekAt(1).Kind == 'i')
            {
                Next();
                parts.Add(Next().Text);
            }
            // a field of the file named without this.
            if (Field != null)
            {
                object live = Field(parts[0]);
                if (live != null)
                {
                    object value = live;
                    for (int i = 1; i < parts.Count; i++) value = MemberOrCall(value, value.GetType(), parts[i], i == parts.Count - 1);
                    return value;
                }
            }
            for (int n = parts.Count; n >= 1; n--)
            {
                string name = string.Join(".", parts.Take(n));
                Type type = types.Resolve(name);
                if (type == null) continue;
                object value = type;
                bool isType = true;
                for (int i = n; i < parts.Count; i++)
                {
                    value = isType ? Static((Type)value, parts[i], i == parts.Count - 1) : MemberOrCall(value, value == null ? null : value.GetType(), parts[i], i == parts.Count - 1);
                    isType = false;
                }
                if (isType && IsPunct("(")) throw new EvaluationException(name + " is a type");
                return value;
            }
            // Properties.Resources.Name of a .resx, before the project is built
            int resources = parts.LastIndexOf("Resources");
            if (resources >= 0 && resources + 1 < parts.Count && ResxValue != null)
            {
                object value = ResxValue(parts[resources + 1]);
                if (value != null)
                {
                    for (int i = resources + 2; i < parts.Count; i++) value = MemberOrCall(value, value.GetType(), parts[i], i == parts.Count - 1);
                    return value;
                }
            }
            throw new EvaluationException("unknown name " + string.Join(".", parts));
        }

        // a static member of a type, or a call if '(' follows and this is the last part
        private object Static(Type type, string member, bool last)
        {
            if (last && IsPunct("(")) return Call(type, null, member);
            const BindingFlags flags = BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy;
            if (type.IsEnum)
            {
                if (!Enum.GetNames(type).Contains(member)) throw new EvaluationException("no " + member + " in " + type.Name);
                return Enum.Parse(type, member);
            }
            PropertyInfo p = type.GetProperty(member, flags);
            if (p != null) return p.GetValue(null);
            FieldInfo f = type.GetField(member, flags);
            if (f != null) return f.GetValue(null);
            Type nested = type.GetNestedType(member, BindingFlags.Public);
            if (nested != null) return nested;
            throw new EvaluationException("no " + member + " in " + type.Name);
        }

        private object MemberOrCall(object target, Type type, string member, bool last)
        {
            if (last && IsPunct("(")) return Call(type, target, member);
            return Member(target, member);
        }

        private object Member(object target, string member)
        {
            if (target == null) throw new EvaluationException("null has no " + member);
            var missing = target as MissingType;
            if (missing != null)
            {
                if (member == "Assembly") return ProjectAssembly.Instance;
                throw new EvaluationException("unknown type " + missing.Name);
            }
            if (target is ProjectAssembly) throw new EvaluationException("the project is not built");
            Type type = target.GetType();
            var asType = target as Type;
            if (asType != null && member == "Assembly")
            {
                // a type of the project: its resources are read from the files while the build is not loaded
                return asType.Assembly;
            }
            PropertyInfo p = type.GetProperty(member, BindingFlags.Public | BindingFlags.Instance);
            if (p != null && p.GetIndexParameters().Length == 0) return p.GetValue(target);
            FieldInfo f = type.GetField(member, BindingFlags.Public | BindingFlags.Instance);
            if (f != null) return f.GetValue(target);
            throw new EvaluationException("no " + member + " in " + type.Name);
        }

        private object Postfix(object value)
        {
            while (true)
            {
                if (IsPunct(".") && PeekAt(1).Kind == 'i')
                {
                    Next();
                    string member = Next().Text;
                    var type = value as Type;
                    if (type != null && !IsPunct("(") && member != "Assembly" && member != "Name" && member != "FullName") value = Static(type, member, true);
                    else if (IsPunct("(")) value = type != null && type.GetMethods(BindingFlags.Public | BindingFlags.Static).Any(m => m.Name == member) ? Call(type, null, member) : Call(value == null ? null : value.GetType(), value, member);
                    else value = Member(value, member);
                    continue;
                }
                if (IsPunct("["))
                {
                    Next();
                    List<object> index = Arguments("]");
                    if (value is Array) { value = ((Array)value).GetValue(index.Select(i => System.Convert.ToInt32(i)).ToArray()); continue; }
                    if (value is IList && index.Count == 1 && index[0] is int) { value = ((IList)value)[(int)index[0]]; continue; }
                    PropertyInfo indexer = value == null ? null : value.GetType().GetProperties().FirstOrDefault(p => p.GetIndexParameters().Length == index.Count);
                    if (indexer == null) throw new EvaluationException("no indexer");
                    value = indexer.GetValue(value, index.ToArray());
                    continue;
                }
                return value;
            }
        }

        private List<object> Arguments(string close)
        {
            var list = new List<object>();
            if (Accept(close)) return list;
            while (true)
            {
                if (Peek.Kind == 'i' && PeekAt(1).Text == ":" ) { Next(); Next(); }   // a named argument: in order is enough here
                list.Add(Expression());
                if (Accept(close)) return list;
                Expect(",");
            }
        }

        private object New()
        {
            if (Accept("["))
            {
                // new[] { "a", "b" }: an array of the type of its items
                Expect("]");
                Expect("{");
                List<object> items = Arguments("}");
                Type element = items.Where(i => i != null).Select(i => i.GetType()).Distinct().Count() == 1 ? items.First(i => i != null).GetType() : typeof(object);
                Array array = Array.CreateInstance(element, items.Count);
                for (int i = 0; i < items.Count; i++) array.SetValue(items[i], i);
                return array;
            }
            Type type = TypeName();
            object made;
            if (type.IsArray)
            {
                Expect("{");
                List<object> items = Arguments("}");
                Array array = Array.CreateInstance(type.GetElementType(), items.Count);
                for (int i = 0; i < items.Count; i++) array.SetValue(Convert(items[i], type.GetElementType()), i);
                return array;
            }
            if (Accept("("))
            {
                List<object> args = Arguments(")");
                made = Construct(type, args);
            }
            else made = Construct(type, new List<object>());
            if (Accept("{"))
            {
                if (Accept("}")) return made;
                bool members = Peek.Kind == 'i' && PeekAt(1).Text == "=";
                while (true)
                {
                    if (members)
                    {
                        string member = Next().Text;
                        Expect("=");
                        // Items = { a, b }: added to the list the member already holds
                        if (Accept("{")) AddAll(Member(made, member), member);
                        else Assign(made, member, Expression());
                    }
                    else AddOne(made, Expression(), type.Name);
                    if (Accept("}")) break;
                    Expect(",");
                    if (Accept("}")) break;
                }
            }
            return made;
        }

        // the items of a collection initializer, after its "{", added one by one
        private void AddAll(object list, string what)
        {
            if (list == null) throw new EvaluationException("no " + what + " to add to");
            if (Accept("}")) return;
            while (true)
            {
                AddOne(list, Expression(), what);
                if (Accept("}")) return;
                Expect(",");
                if (Accept("}")) return;
            }
        }

        private static void AddOne(object list, object item, string what)
        {
            MethodInfo add = list.GetType().GetMethods().FirstOrDefault(m => m.Name == "Add" && m.GetParameters().Length == 1 && Fits(item, m.GetParameters()[0].ParameterType));
            if (add == null) throw new EvaluationException("no Add in " + what);
            add.Invoke(list, new[] { Convert(item, add.GetParameters()[0].ParameterType) });
        }

        /// <summary>Sets <paramref name="member"/> of <paramref name="target"/> to <paramref name="value"/>, converted to its type.</summary>
        public static void Assign(object target, string member, object value)
        {
            Type type = target.GetType();
            PropertyInfo p = type.GetProperty(member, BindingFlags.Public | BindingFlags.Instance);
            if (p != null && p.CanWrite) { p.SetValue(target, Convert(value, p.PropertyType)); return; }
            FieldInfo f = type.GetField(member, BindingFlags.Public | BindingFlags.Instance);
            if (f != null) { f.SetValue(target, Convert(value, f.FieldType)); return; }
            throw new EvaluationException("no " + member + " to set in " + type.Name);
        }

        private object Construct(Type type, List<object> args)
        {
            if (type.IsValueType && args.Count == 0) return Activator.CreateInstance(type);
            ConstructorInfo[] ctors = type.GetConstructors();
            object[] given;
            MethodBase best = Choose(ctors, args, out given);
            if (best == null) throw new EvaluationException("no constructor of " + type.Name + " for " + args.Count + " arguments");
            try { return ((ConstructorInfo)best).Invoke(given); }
            catch (TargetInvocationException e) { throw new EvaluationException(e.InnerException != null ? e.InnerException.Message : e.Message, e.InnerException); }
        }

        /// <summary>A new object of <paramref name="type"/> with no arguments, optional parameters left at their defaults.</summary>
        public static object Create(Type type)
        {
            if (type.IsValueType) return Activator.CreateInstance(type);
            ConstructorInfo ctor = type.GetConstructor(Type.EmptyTypes);
            if (ctor != null) return ctor.Invoke(null);
            ctor = type.GetConstructors().Where(c => c.GetParameters().All(Omittable)).OrderBy(c => c.GetParameters().Length).FirstOrDefault();
            if (ctor == null) throw new EvaluationException(type.Name + " needs arguments to be made");
            return ctor.Invoke(ctor.GetParameters().Select(p => IsParams(p) ? Array.CreateInstance(p.ParameterType.GetElementType(), 0) : p.DefaultValue is DBNull ? null : p.DefaultValue).ToArray());
        }

        // a parameter a call can leave out: optional, or params (new ComboBox() is ComboBox(params string[]) with none)
        private static bool Omittable(ParameterInfo p) { return p.IsOptional || IsParams(p); }

        private static bool IsParams(ParameterInfo p) { return p.ParameterType.IsArray && p.IsDefined(typeof(ParamArrayAttribute), false); }

        /// <summary>True if <see cref="Create"/> can make one.</summary>
        public static bool CanCreate(Type type)
        {
            if (type.IsAbstract || type.IsGenericTypeDefinition) return false;
            return type.IsValueType || type.GetConstructors().Any(c => c.GetParameters().All(Omittable));
        }

        private object Call(Type type, object target, string name)
        {
            Expect("(");
            int start = at;
            List<object> args;
            try { args = Arguments(")"); }
            catch (EvaluationException) when (name == "FromResource")
            {
                // FromResource(typeof(ViewOfTheProject).Assembly, ...) with the project not built: its resources are its files
                at = start;
                args = ResourceArguments();
            }
            if (type == typeof(IconSource) || type == typeof(SvgIcon))
            {
                object icon = IconCall(name, args);
                if (icon != null) return icon;
            }
            if (target is MissingType && name == "GetTypeInfo") return target;
            if (type == null) throw new EvaluationException("null has no " + name);
            const BindingFlags flags = BindingFlags.Public | BindingFlags.FlattenHierarchy;
            IEnumerable<MethodInfo> candidates = type.GetMethods(flags | (target == null ? BindingFlags.Static : BindingFlags.Instance)).Where(m => m.Name == name && !m.IsGenericMethodDefinition);
            object[] given;
            MethodBase best = Choose(candidates.Cast<MethodBase>().ToArray(), args, out given);
            object self = target;
            if (best == null && target != null)
            {
                // an extension method: the target is its first argument
                var withSelf = new List<object> { target };
                withSelf.AddRange(args);
                best = Choose(Extensions(name).Cast<MethodBase>().ToArray(), withSelf, out given);
                self = null;
            }
            if (best == null && type == typeof(Assembly) && (name == "GetExecutingAssembly" || name == "GetEntryAssembly" || name == "GetCallingAssembly")) return ProjectAssembly.Instance;
            if (best == null) throw new EvaluationException("no " + name + " in " + type.Name + " for " + args.Count + " arguments");
            // a relative path of the program: where the build or the project has it
            ParameterInfo[] ps = best.GetParameters();
            for (int i = 0; i < ps.Length && i < given.Length; i++)
            {
                string pn = (ps[i].Name ?? "").ToLowerInvariant();
                var text = given[i] as string;
                if (text != null && (pn.Contains("path") || pn.Contains("file")) && text.Length > 0 && !System.IO.Path.IsPathRooted(text)) given[i] = Path(text);
            }
            try { return ((MethodInfo)best).Invoke(self, given); }
            catch (TargetInvocationException e)
            {
                if (name == "FromResource" && args.Count == 2 && args[1] is string)
                {
                    object icon = ResourceIcon((string)args[1]);
                    if (icon != null) return icon;
                }
                throw new EvaluationException(e.InnerException != null ? e.InnerException.Message : e.Message, e.InnerException);
            }
        }

        // the arguments of FromResource whose assembly cannot be worked out: the project, and its name
        private List<object> ResourceArguments()
        {
            int depth = 0;
            while (Peek.Kind != 'e' && !(depth == 0 && IsPunct(",")))
            {
                if (IsPunct("(")) depth++;
                else if (IsPunct(")")) depth--;
                Next();
            }
            Expect(",");
            object name = Expression();
            Expect(")");
            return new List<object> { ProjectAssembly.Instance, name };
        }

        // icons of files and resources of the project: paths of the program, resources not built yet
        private object IconCall(string name, List<object> args)
        {
            if (name == "FromResource" && args.Count == 2 && args[1] is string && !(args[0] is Assembly))
                return ResourceIcon((string)args[1]) ?? Throw("no resource " + args[1] + " in the project");
            if (name == "FromSvgFile" && args.Count == 1 && args[0] is string)
            {
                string path = Path((string)args[0]);
                return IconSource.FromSvgFile(path);
            }
            return null;
        }

        private static object Throw(string message) { throw new EvaluationException(message); }

        private object ResourceIcon(string name)
        {
            if (OpenResource == null) return null;
            using (Stream stream = OpenResource(name))
                return stream == null ? null : IconSource.FromStream(stream, name);
        }

        private string Path(string path)
        {
            return ResolvePath != null ? ResolvePath(path) : path;
        }

        private static IEnumerable<MethodInfo> Extensions(string name)
        {
            if (extensions == null)
            {
                extensions = new Dictionary<string, List<MethodInfo>>();
                foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
                {
                    if (a.IsDynamic) continue;
                    foreach (Type t in TypeResolver.TypesOf(a))
                    {
                        if (!t.IsPublic || !t.IsSealed || !t.IsAbstract || !t.IsDefined(typeof(ExtensionAttribute), false)) continue;
                        foreach (MethodInfo m in t.GetMethods(BindingFlags.Public | BindingFlags.Static))
                        {
                            if (!m.IsDefined(typeof(ExtensionAttribute), false) || m.IsGenericMethodDefinition) continue;
                            List<MethodInfo> list;
                            if (!extensions.TryGetValue(m.Name, out list)) extensions[m.Name] = list = new List<MethodInfo>();
                            list.Add(m);
                        }
                    }
                }
            }
            List<MethodInfo> found;
            return extensions.TryGetValue(name, out found) ? found : Enumerable.Empty<MethodInfo>();
        }

        /// <summary>Forgets the extension methods found, after assemblies were loaded.</summary>
        public static void ResetExtensions() { extensions = null; }

        // the method whose parameters take the arguments (optional ones filled in), the one with the fewest conversions
        private static MethodBase Choose(MethodBase[] methods, List<object> args, out object[] given)
        {
            given = null;
            MethodBase best = null;
            int bestCost = int.MaxValue;
            foreach (MethodBase m in methods)
            {
                ParameterInfo[] ps = m.GetParameters();
                if (args.Count > ps.Length) continue;
                bool ok = true;
                int cost = 0;
                var values = new object[ps.Length];
                for (int i = 0; i < ps.Length && ok; i++)
                {
                    if (i < args.Count)
                    {
                        Type pt = ps[i].ParameterType;
                        if (!Fits(args[i], pt)) { ok = false; break; }
                        if (args[i] != null && args[i].GetType() != pt) cost++;
                        try { values[i] = Convert(args[i], pt); }
                        catch (Exception) { ok = false; }
                    }
                    else if (IsParams(ps[i])) values[i] = Array.CreateInstance(ps[i].ParameterType.GetElementType(), 0);
                    else if (ps[i].IsOptional) values[i] = ps[i].DefaultValue is DBNull ? null : ps[i].DefaultValue;
                    else ok = false;
                }
                cost += ps.Length - args.Count;
                if (ok && cost < bestCost)
                {
                    best = m;
                    bestCost = cost;
                    given = values;
                }
            }
            // a params array given as separate arguments: new ComboBox("a", "b")
            foreach (MethodBase m in methods)
            {
                ParameterInfo[] ps = m.GetParameters();
                if (ps.Length == 0 || !IsParams(ps[ps.Length - 1]) || args.Count < ps.Length - 1) continue;
                int fixedCount = ps.Length - 1;
                Type element = ps[fixedCount].ParameterType.GetElementType();
                if (args.Count == ps.Length && args[fixedCount] != null && ps[fixedCount].ParameterType.IsInstanceOfType(args[fixedCount])) continue;   // the array itself: done above
                bool ok = true;
                int cost = 1;
                var values = new object[ps.Length];
                for (int i = 0; i < fixedCount && ok; i++)
                {
                    if (!Fits(args[i], ps[i].ParameterType)) { ok = false; break; }
                    if (args[i] != null && args[i].GetType() != ps[i].ParameterType) cost++;
                    try { values[i] = Convert(args[i], ps[i].ParameterType); }
                    catch (Exception) { ok = false; }
                }
                Array rest = Array.CreateInstance(element, args.Count - fixedCount);
                for (int i = fixedCount; i < args.Count && ok; i++)
                {
                    if (!Fits(args[i], element)) { ok = false; break; }
                    if (args[i] != null && args[i].GetType() != element) cost++;
                    try { rest.SetValue(Convert(args[i], element), i - fixedCount); }
                    catch (Exception) { ok = false; }
                }
                values[fixedCount] = rest;
                if (ok && cost < bestCost)
                {
                    best = m;
                    bestCost = cost;
                    given = values;
                }
            }
            return best;
        }

        private static bool Fits(object value, Type type)
        {
            if (value == null) return !type.IsValueType || Nullable.GetUnderlyingType(type) != null;
            Type bare = Nullable.GetUnderlyingType(type) ?? type;
            Type vt = value.GetType();
            if (bare.IsAssignableFrom(vt)) return true;
            if (IsNumeric(vt) && (IsNumeric(bare) || bare.IsEnum)) return true;
            if (vt.IsEnum && IsNumeric(bare)) return false;
            return Implicit(vt, bare) != null;
        }

        private static MethodInfo Implicit(Type from, Type to)
        {
            foreach (Type t in new[] { to, from })
                foreach (MethodInfo m in t.GetMethods(BindingFlags.Public | BindingFlags.Static))
                    if ((m.Name == "op_Implicit" || m.Name == "op_Explicit") && m.ReturnType == to && m.GetParameters().Length == 1 && m.GetParameters()[0].ParameterType.IsAssignableFrom(from))
                        return m;
            return null;
        }

        /// <summary><paramref name="value"/> as a <paramref name="type"/>: numbers converted, implicit operators applied.</summary>
        public static object Convert(object value, Type type)
        {
            if (type == null || type == typeof(object)) return value;
            if (value is MissingType) throw new EvaluationException("unknown type " + ((MissingType)value).Name);
            if (value is ProjectAssembly) throw new EvaluationException("the project is not built");
            if (value == null)
            {
                if (type.IsValueType && Nullable.GetUnderlyingType(type) == null) throw new EvaluationException("null is not a " + type.Name);
                return null;
            }
            Type bare = Nullable.GetUnderlyingType(type) ?? type;
            if (bare.IsInstanceOfType(value)) return value;
            if (bare.IsEnum && IsNumeric(value.GetType())) return Enum.ToObject(bare, value);
            if (IsNumeric(bare) && IsNumeric(value.GetType())) return System.Convert.ChangeType(value, bare, CultureInfo.InvariantCulture);
            MethodInfo op = Implicit(value.GetType(), bare);
            if (op != null) return op.Invoke(null, new[] { value });
            throw new EvaluationException("a " + value.GetType().Name + " is not a " + bare.Name);
        }

        private static bool IsNumeric(Type t)
        {
            return t == typeof(int) || t == typeof(float) || t == typeof(double) || t == typeof(long) || t == typeof(decimal) || t == typeof(short)
                || t == typeof(byte) || t == typeof(uint) || t == typeof(ulong) || t == typeof(ushort) || t == typeof(sbyte) || t == typeof(char);
        }

        private static object Number(string text)
        {
            string t = text.Replace("_", "");
            string suffix = "";
            while (t.Length > 0 && "fFdDmMuUlL".IndexOf(t[t.Length - 1]) >= 0 && !(t.StartsWith("0x", StringComparison.OrdinalIgnoreCase) && "dDfF".IndexOf(t[t.Length - 1]) >= 0))
            {
                suffix = char.ToLowerInvariant(t[t.Length - 1]) + suffix;
                t = t.Substring(0, t.Length - 1);
            }
            CultureInfo inv = CultureInfo.InvariantCulture;
            if (t.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            {
                ulong hex = ulong.Parse(t.Substring(2), NumberStyles.HexNumber, inv);
                if (suffix.Contains("u") || suffix.Contains("l") || hex > int.MaxValue) return hex <= uint.MaxValue && !suffix.Contains("l") ? (object)(uint)hex : hex;
                return (int)hex;
            }
            if (suffix == "f") return float.Parse(t, NumberStyles.Float, inv);
            if (suffix == "d") return double.Parse(t, NumberStyles.Float, inv);
            if (suffix == "m") return decimal.Parse(t, NumberStyles.Float, inv);
            if (t.IndexOfAny(new[] { '.', 'e', 'E' }) >= 0) return double.Parse(t, NumberStyles.Float, inv);
            if (suffix.Contains("l") || suffix.Contains("u"))
            {
                if (suffix.Contains("u")) return suffix.Contains("l") ? (object)ulong.Parse(t, inv) : uint.Parse(t, inv);
                return long.Parse(t, inv);
            }
            long n = long.Parse(t, inv);
            return n >= int.MinValue && n <= int.MaxValue ? (object)(int)n : n;
        }

        private static object Arithmetic(object a, object b, char op)
        {
            if (a == null || b == null) throw new EvaluationException("arithmetic with null");
            Type ta = a.GetType(), tb = b.GetType();
            if (!IsNumeric(ta) || !IsNumeric(tb))
            {
                // an operator of the type: Pixel + Pixel, Thickness * 2
                string name = op == '+' ? "op_Addition" : op == '-' ? "op_Subtraction" : op == '*' ? "op_Multiply" : op == '/' ? "op_Division" : "op_Modulus";
                foreach (Type t in new[] { ta, tb })
                {
                    MethodInfo m = t.GetMethods(BindingFlags.Public | BindingFlags.Static).FirstOrDefault(x => x.Name == name && x.GetParameters().Length == 2
                        && Fits(a, x.GetParameters()[0].ParameterType) && Fits(b, x.GetParameters()[1].ParameterType));
                    if (m != null) return m.Invoke(null, new[] { Convert(a, m.GetParameters()[0].ParameterType), Convert(b, m.GetParameters()[1].ParameterType) });
                }
                throw new EvaluationException("no " + op + " for " + ta.Name + " and " + tb.Name);
            }
            Type wide = Wider(ta, tb);
            if (wide == typeof(decimal))
            {
                decimal x = System.Convert.ToDecimal(a, CultureInfo.InvariantCulture), y = System.Convert.ToDecimal(b, CultureInfo.InvariantCulture);
                return op == '+' ? x + y : op == '-' ? x - y : op == '*' ? x * y : op == '/' ? x / y : x % y;
            }
            if (wide == typeof(double) || wide == typeof(float))
            {
                double x = System.Convert.ToDouble(a, CultureInfo.InvariantCulture), y = System.Convert.ToDouble(b, CultureInfo.InvariantCulture);
                double r = op == '+' ? x + y : op == '-' ? x - y : op == '*' ? x * y : op == '/' ? x / y : x % y;
                return wide == typeof(float) ? (object)(float)r : r;
            }
            long i = System.Convert.ToInt64(a, CultureInfo.InvariantCulture), j = System.Convert.ToInt64(b, CultureInfo.InvariantCulture);
            long k = op == '+' ? i + j : op == '-' ? i - j : op == '*' ? i * j : op == '/' ? i / j : i % j;
            return wide == typeof(long) ? (object)k : (int)k;
        }

        private static Type Wider(Type a, Type b)
        {
            Type[] order = { typeof(decimal), typeof(double), typeof(float), typeof(ulong), typeof(long), typeof(uint) };
            foreach (Type t in order) if (a == t || b == t) return t == typeof(ulong) || t == typeof(uint) ? typeof(long) : t;
            return typeof(int);
        }

        private static object Bitwise(object a, object b, char op)
        {
            Type enumType = a is Enum ? a.GetType() : b is Enum ? b.GetType() : null;
            long x = System.Convert.ToInt64(a, CultureInfo.InvariantCulture), y = System.Convert.ToInt64(b, CultureInfo.InvariantCulture);
            long r = op == '|' ? x | y : op == '&' ? x & y : x ^ y;
            if (enumType != null) return Enum.ToObject(enumType, r);
            if (a is bool && b is bool) return op == '|' ? (bool)a | (bool)b : op == '&' ? (bool)a & (bool)b : (bool)a ^ (bool)b;
            return a is long || b is long ? (object)r : (int)r;
        }

        #endregion
    }
}
