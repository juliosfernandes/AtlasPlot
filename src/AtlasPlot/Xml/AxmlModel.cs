// What a page of XML says, checked against the types it names: the objects to create, the properties to set, the
// events to hook, the bindings. The same model serves AxmlLoader (which builds the objects at run time) and the build
// task of AtlasPlot.Build (which writes C# for them, with the types loaded for reflection only): this file is compiled
// into both, so it uses nothing but System.Type and compares types by name.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace AtlasPlot.Xml
{
    /// <summary>An error or warning about a page, where it is.</summary>
    internal sealed class AxmlDiagnostic
    {
        public string Code;
        public string Message;
        public string File;
        public int Line;
        public int Column;
        public bool IsWarning;

        public override string ToString()
        {
            return (File ?? "page") + "(" + Line + "," + Column + "): " + (IsWarning ? "warning " : "error ") + Code + ": " + Message;
        }
    }

    /// <summary>The types a page can name: the CLR namespaces of an XML namespace.</summary>
    internal interface IAxmlTypes
    {
        /// <summary>The assemblies and CLR namespaces of <paramref name="xmlNamespace"/> (empty when unknown).</summary>
        IList<KeyValuePair<Assembly, string>> Namespaces(string xmlNamespace);

        /// <summary>The assemblies whose <c>[ValueParser]</c> methods read values.</summary>
        IEnumerable<Assembly> Assemblies { get; }
    }

    // ---- the model ----

    /// <summary>A value: a text read as a type, an object, a static member, a type, or null.</summary>
    internal abstract class AxmlValue
    {
        /// <summary>Where the page writes it.</summary>
        public XObject Where;

        /// <summary>The type of the value.</summary>
        public Type Type;
    }

    /// <summary>How a text becomes a value.</summary>
    internal enum AxmlConversion
    {
        String, Boolean, Int32, Int64, Single, Double, Decimal, Byte, Char, Enum,
        /// <summary>The type's static Parse(string).</summary>
        Parse,
        /// <summary>A [ValueParser] method.</summary>
        ValueParser,
        /// <summary>The type's constructor that takes a string.</summary>
        Constructor,
    }

    internal sealed class AxmlText : AxmlValue
    {
        public string Text;
        public AxmlConversion Conversion;
        /// <summary>The number or boolean written back in invariant form; the enum names joined by '|'.</summary>
        public string Normalized;
        /// <summary>Parse, the [ValueParser] method or the constructor.</summary>
        public MethodBase Method;
    }

    internal sealed class AxmlObject : AxmlValue
    {
        public XElement Element;
        /// <summary>A page of the same project (the build): the class to create, of which <see cref="AxmlValue.Type"/> is the base.</summary>
        public string ClassName;
        /// <summary>x:Name: a field of the page.</summary>
        public string Name;
        public string FieldModifier;
        /// <summary>The root of the page: not created, it is the page itself.</summary>
        public bool IsRoot;
        /// <summary>Made by a markup extension ({Binding ...}).</summary>
        public bool IsMarkup;
        public ConstructorInfo Constructor;
        public readonly List<AxmlValue> Arguments = new List<AxmlValue>();
        public readonly List<AxmlMember> Members = new List<AxmlMember>();
    }

    internal sealed class AxmlStatic : AxmlValue
    {
        public MemberInfo Member;
    }

    internal sealed class AxmlTypeValue : AxmlValue
    {
        public Type Value;
    }

    internal sealed class AxmlNull : AxmlValue
    {
    }

    internal enum AxmlMemberKind
    {
        /// <summary>object.Property = value</summary>
        Property,
        /// <summary>object.Property.Add(value)</summary>
        Add,
        /// <summary>object.Event += handler of the code-behind</summary>
        Event,
        /// <summary>Owner.SetProperty(object, value)</summary>
        Attached,
        /// <summary>object.Bind("Property", binding)</summary>
        Bind,
    }

    internal sealed class AxmlMember
    {
        public AxmlMemberKind Kind;
        public XObject Where;
        public PropertyInfo Property;
        public EventInfo Event;
        /// <summary>The Add method, or the attached property's setter.</summary>
        public MethodInfo Method;
        public string Handler;
        public AxmlValue Value;
    }

    /// <summary>A page of the same project, known before it is compiled: its class and the type of its root.</summary>
    internal sealed class AxmlLocalType
    {
        public string ClassName;
        public Type BaseType;
    }

    internal sealed class AxmlDocument
    {
        public string File;
        /// <summary>x:Class, the class of the code-behind (null at run time).</summary>
        public string ClassName;
        public AxmlObject Root;
        public readonly List<AxmlObject> Named = new List<AxmlObject>();
    }

    // ---- markup extensions: {Name positional, Key=Value} ----

    internal sealed class MarkupNode
    {
        public string Name;
        public readonly List<MarkupArg> Positional = new List<MarkupArg>();
        public readonly List<KeyValuePair<string, MarkupArg>> Named = new List<KeyValuePair<string, MarkupArg>>();
    }

    internal sealed class MarkupArg
    {
        public string Text;
        public MarkupNode Node;
    }

    internal static class MarkupParser
    {
        /// <summary>The markup extension written in <paramref name="text"/>, which starts with '{'; null and an error message when it is not one.</summary>
        public static MarkupNode Parse(string text, out string error)
        {
            int i = 0;
            error = null;
            MarkupNode node = Node(text, ref i, ref error);
            if (node != null && error == null)
            {
                SkipSpace(text, ref i);
                if (i < text.Length) error = "Text after the end of the markup extension: \"" + text.Substring(i) + "\".";
            }
            return error == null ? node : null;
        }

        private static void SkipSpace(string s, ref int i) { while (i < s.Length && char.IsWhiteSpace(s[i])) i++; }

        private static MarkupNode Node(string s, ref int i, ref string error)
        {
            i++;   // '{'
            SkipSpace(s, ref i);
            int start = i;
            while (i < s.Length && !char.IsWhiteSpace(s[i]) && s[i] != ',' && s[i] != '}' && s[i] != '{') i++;
            var node = new MarkupNode { Name = s.Substring(start, i - start) };
            if (node.Name.Length == 0) { error = "A markup extension starts with its name: {Binding Path}."; return null; }
            SkipSpace(s, ref i);
            while (true)
            {
                if (i >= s.Length) { error = "The markup extension {" + node.Name + " ...} is not closed by '}'."; return null; }
                if (s[i] == '}') { i++; return node; }
                string key = null;
                int save = i;
                if (char.IsLetter(s[i]) || s[i] == '_')
                {
                    while (i < s.Length && (char.IsLetterOrDigit(s[i]) || s[i] == '_' || s[i] == '.' || s[i] == ':')) i++;
                    string word = s.Substring(save, i - save);
                    SkipSpace(s, ref i);
                    if (i < s.Length && s[i] == '=') { key = word; i++; SkipSpace(s, ref i); }
                    else i = save;
                }
                MarkupArg value = Value(s, ref i, ref error);
                if (value == null) return null;
                if (key == null)
                {
                    if (node.Named.Count > 0) { error = "In {" + node.Name + " ...}, the values without a name come first."; return null; }
                    node.Positional.Add(value);
                }
                else node.Named.Add(new KeyValuePair<string, MarkupArg>(key, value));
                SkipSpace(s, ref i);
                if (i < s.Length && s[i] == ',') { i++; SkipSpace(s, ref i); }
                else if (i < s.Length && s[i] != '}') { error = "Expected ',' or '}' in {" + node.Name + " ...} at \"" + s.Substring(i) + "\"."; return null; }
            }
        }

        private static MarkupArg Value(string s, ref int i, ref string error)
        {
            if (i >= s.Length) { error = "A value is missing."; return null; }
            var text = new StringBuilder();
            if (s[i] == '{' && i + 1 < s.Length && s[i + 1] == '}')
            {
                // {} : the rest is a text, braces and all, up to a ',' or '}' outside them (StringFormat={}{0:F2})
                i += 2;
                int depth = 0;
                while (i < s.Length)
                {
                    char c = s[i];
                    if (c == '{') depth++;
                    else if (c == '}') { if (depth == 0) break; depth--; }
                    else if (c == ',' && depth == 0) break;
                    text.Append(c);
                    i++;
                }
                return new MarkupArg { Text = text.ToString().TrimEnd() };
            }
            if (s[i] == '{')
            {
                MarkupNode node = Node(s, ref i, ref error);
                return node == null ? null : new MarkupArg { Node = node };
            }
            if (s[i] == '\'' || s[i] == '"')
            {
                char quote = s[i++];
                while (i < s.Length && s[i] != quote)
                {
                    if (s[i] == '\\' && i + 1 < s.Length) i++;
                    text.Append(s[i++]);
                }
                if (i >= s.Length) { error = "A quoted value is not closed by " + quote + "."; return null; }
                i++;
                return new MarkupArg { Text = text.ToString() };
            }
            while (i < s.Length && s[i] != ',' && s[i] != '}') text.Append(s[i++]);
            return new MarkupArg { Text = text.ToString().Trim() };
        }
    }

    // ---- checking a page against the types ----

    internal sealed class AxmlBinder
    {
        public const string AtlasPlotNamespace = "https://github.com/juliosfernandes/AtlasPlot";
        public const string XamlNamespace = "http://schemas.microsoft.com/winfx/2006/xaml";
        public static readonly XNamespace X = XamlNamespace;
        public static readonly XNamespace Xsi = "http://www.w3.org/2001/XMLSchema-instance";
        private static readonly Regex Identifier = new Regex(@"^[A-Za-z_][A-Za-z0-9_]*$");

        private readonly IAxmlTypes types;
        private readonly string file;
        private readonly HashSet<string> names = new HashSet<string>();
        private Dictionary<string, MethodInfo> valueParsers;
        private AxmlDocument document;

        public AxmlBinder(IAxmlTypes types, string file)
        {
            this.types = types;
            this.file = file;
        }

        public readonly List<AxmlDiagnostic> Diagnostics = new List<AxmlDiagnostic>();

        /// <summary>
        /// The pages of the same project, by "XML namespace|name" (clr-namespace:MyApp|Card): the build knows them before
        /// they are compiled, so a page can use another as an element.
        /// </summary>
        public readonly Dictionary<string, AxmlLocalType> LocalTypes = new Dictionary<string, AxmlLocalType>(StringComparer.Ordinal);

        public bool HasErrors { get { return Diagnostics.Any(d => !d.IsWarning); } }

        private void Error(string code, XObject where, string message)
        {
            var info = where as IXmlLineInfo;
            Diagnostics.Add(new AxmlDiagnostic
            {
                Code = code, Message = message, File = file,
                Line = info != null && info.HasLineInfo() ? info.LineNumber : 0,
                Column = info != null && info.HasLineInfo() ? info.LinePosition : 0,
            });
        }

        /// <summary>
        /// The model of a page. <paramref name="needsClass"/> (the build) asks for x:Class; <paramref name="rootType"/>
        /// (AxmlLoader.Populate) is the type of an object that is the root, which then is not created.
        /// </summary>
        public AxmlDocument Bind(XElement root, bool needsClass, Type rootType = null)
        {
            document = new AxmlDocument { File = file };
            XAttribute cls = root.Attribute(X + "Class");
            if (needsClass)
            {
                if (cls == null || !Regex.IsMatch(cls.Value, @"^[A-Za-z_]\w*(\.[A-Za-z_]\w*)*$"))
                {
                    Error("AXML010", cls ?? (XObject)root, "The root needs x:Class: the full name of the class of the code-behind, as \"MyApp.MainWindow\".");
                    return document;
                }
                document.ClassName = cls.Value;
            }
            string rootClass;
            Type type = ElementType(root, out rootClass);
            if (type == null) return document;
            if (needsClass && type.IsSealed) Error("AXML004", root, type.Name + " is sealed: a page cannot derive from it.");
            if (rootType != null && !type.IsAssignableFrom(rootType)) Error("AXML004", root, "The page is a " + type.Name + ", and " + rootType.Name + " is not one.");
            bool created = !needsClass && rootType == null;
            if (created && !CanCreate(type)) Error("AXML004", root, type.Name + " cannot be created: it is abstract or has no public constructor without parameters.");
            document.Root = new AxmlObject { Element = root, Type = type, Where = root, IsRoot = !created, ClassName = rootClass, Constructor = created ? DefaultConstructor(type) : null };
            Fill(document.Root);
            return document;
        }

        // ---- types ----

        internal Type FindType(XName name)
        {
            foreach (KeyValuePair<Assembly, string> p in types.Namespaces(name.NamespaceName))
            {
                Type type = p.Key.GetType(p.Value + "." + name.LocalName, false);
                if (type != null && type.IsPublic) return type;
            }
            return null;
        }

        private Type ElementType(XElement e)
        {
            string ignored;
            return ElementType(e, out ignored);
        }

        private Type ElementType(XElement e, out string className)
        {
            className = null;
            Type type = FindType(e.Name);
            if (type != null) return type;
            AxmlLocalType local;
            if (LocalTypes.TryGetValue(e.Name.NamespaceName + "|" + e.Name.LocalName, out local))
            {
                className = local.ClassName;
                return local.BaseType;
            }
            IList<KeyValuePair<Assembly, string>> spaces = types.Namespaces(e.Name.NamespaceName);
            bool ofPages = LocalTypes.Keys.Any(k => k.StartsWith(e.Name.NamespaceName + "|", StringComparison.Ordinal));
            if (spaces.Count == 0 && !ofPages && e.Name.NamespaceName.StartsWith("clr-namespace:", StringComparison.Ordinal) && e.Name.NamespaceName.IndexOf(';') < 0)
                Error("AXML003", e, e.Name.LocalName + " is in the project itself (\"" + e.Name.NamespaceName + "\" names no assembly): the build sees only its pages " +
                      "(x:Class) and the assemblies it references. Write the class as a page, or put it in a library that the project references.");
            else if (spaces.Count == 0 && !ofPages)
                Error("AXML003", e, "No assembly maps the XML namespace \"" + e.Name.NamespaceName + "\" of " + e.Name.LocalName +
                      " (use xmlns=\"" + AtlasPlotNamespace + "\", or clr-namespace:Namespace;assembly=Assembly for your own types; build the projects it references first).");
            else
            {
                string near = Nearest(e.Name.LocalName, spaces.SelectMany(p => ExportedTypes(p.Key).Where(t => t.Namespace == p.Value && CanCreate(t)).Select(t => t.Name)));
                Error("AXML003", e, "Unknown element " + e.Name.LocalName + "." + (near != null ? " Did you mean " + near + "?" : ""));
            }
            return null;
        }

        // the type named "prefix:Name" or "Name" where scope is
        private Type TypeNamed(string qualified, XElement scope, XObject where)
        {
            int colon = qualified.IndexOf(':');
            XNamespace ns = colon < 0 ? scope.GetDefaultNamespace() : scope.GetNamespaceOfPrefix(qualified.Substring(0, colon));
            if (ns == null) { Error("AXML003", where, "Unknown prefix in " + qualified + "."); return null; }
            string local = colon < 0 ? qualified : qualified.Substring(colon + 1);
            Type type = FindType(ns + local);
            if (type == null) Error("AXML003", where, "Unknown type " + qualified + ".");
            return type;
        }

        internal static IEnumerable<Type> ExportedTypes(Assembly assembly)
        {
            try { return assembly.GetExportedTypes(); }
            catch (ReflectionTypeLoadException ex) { return ex.Types.Where(t => t != null && t.IsPublic); }
            catch (Exception) { return Enumerable.Empty<Type>(); }
        }

        internal static bool CanCreate(Type type)
        {
            return type.IsClass && !type.IsAbstract && !type.ContainsGenericParameters && DefaultConstructor(type) != null;
        }

        /// <summary>
        /// The constructor that C# calls for <c>new T()</c>: none, or only optional ones and a params array
        /// (<c>TextBlock(string text = null)</c>, <c>ComboBox(params string[] items)</c>).
        /// </summary>
        internal static ConstructorInfo DefaultConstructor(Type type)
        {
            ConstructorInfo empty = type.GetConstructor(Type.EmptyTypes);
            if (empty != null) return empty;
            return type.GetConstructors()
                .Where(c => c.GetParameters().Select((p, i) => p.IsOptional || (i == c.GetParameters().Length - 1 && HasAttribute(p, "ParamArrayAttribute"))).All(ok => ok))
                .OrderBy(c => c.GetParameters().Length).FirstOrDefault();
        }

        internal static bool HasAttribute(ParameterInfo parameter, string name)
        {
            try { return CustomAttributeData.GetCustomAttributes(parameter).Any(a => a.AttributeType.Name == name); }
            catch (Exception) { return false; }
        }

        internal static Type Plain(Type type)
        {
            return type.IsGenericType && type.GetGenericTypeDefinition().FullName == "System.Nullable`1" ? type.GetGenericArguments()[0] : type;
        }

        internal static bool DerivesFrom(Type type, string fullName)
        {
            for (Type t = type; t != null; t = t.BaseType) if (t.FullName == fullName) return true;
            return false;
        }

        internal static PropertyInfo Property(Type type, string name)
        {
            // the most derived one, when one hides another
            for (Type t = type; t != null; t = t.BaseType)
            {
                PropertyInfo p = t.GetProperty(name, BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);
                if (p != null && p.GetIndexParameters().Length == 0) return p;
            }
            return null;
        }

        internal static bool HasAttribute(MemberInfo member, string name)
        {
            try { return CustomAttributeData.GetCustomAttributes(member).Any(a => a.AttributeType.Name == name); }
            catch (Exception) { return false; }
        }

        /// <summary>The [Content] property, the most derived one.</summary>
        internal static PropertyInfo ContentProperty(Type type)
        {
            for (Type t = type; t != null; t = t.BaseType)
                foreach (PropertyInfo p in t.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
                    if (HasAttribute(p, "ContentAttribute")) return Property(type, p.Name);
            return null;
        }

        internal static MethodInfo AddMethod(Type collection)
        {
            if (collection.FullName == "System.String") return null;
            return collection.GetMethods(BindingFlags.Public | BindingFlags.Instance).FirstOrDefault(m => m.Name == "Add" && m.GetParameters().Length == 1);
        }

        internal static MethodInfo AttachedSetter(Type owner, string property)
        {
            return owner.GetMethods(BindingFlags.Public | BindingFlags.Static).FirstOrDefault(m => m.Name == "Set" + property && m.GetParameters().Length == 2);
        }

        internal static bool Assignable(Type target, Type value)
        {
            return target.IsAssignableFrom(value) || Plain(target).IsAssignableFrom(value);
        }

        // ---- an element ----

        private AxmlValue Create(XElement e)
        {
            if (e.Name.Namespace == X) return Intrinsic(e);
            string className;
            Type type = ElementType(e, out className);
            if (type == null) return null;
            if (className != null)
            {
                // a page of the project: its class is made with the page, with a constructor that calls InitializeComponent
                var page = new AxmlObject { Element = e, Type = type, Where = e, ClassName = className };
                Fill(page);
                return page;
            }
            if (!CanCreate(type))
            {
                Error("AXML004", e, type.Name + " cannot be created here: it is abstract or has no public constructor without parameters.");
                return null;
            }
            var o = new AxmlObject { Element = e, Type = type, Where = e, Constructor = DefaultConstructor(type) };
            Fill(o);
            return o;
        }

        // <x:String>text</x:String>, x:Int32, x:Double, x:Boolean
        private AxmlValue Intrinsic(XElement e)
        {
            Type type;
            switch (e.Name.LocalName)
            {
                case "String": type = typeof(string); break;
                case "Int32": type = typeof(int); break;
                case "Double": type = typeof(double); break;
                case "Boolean": type = typeof(bool); break;
                default:
                    Error("AXML003", e, "Unknown element x:" + e.Name.LocalName + ": x:String, x:Int32, x:Double and x:Boolean are values.");
                    return null;
            }
            if (e.HasElements || e.HasAttributes && e.Attributes().Any(a => !a.IsNamespaceDeclaration)) Error("AXML009", e, "x:" + e.Name.LocalName + " holds only its text.");
            return Text(e.Value, type, e);
        }

        private void Fill(AxmlObject o)
        {
            XElement e = o.Element;
            XAttribute name = e.Attribute(X + "Name");
            if (name != null)
            {
                if (o.IsRoot && document.ClassName != null) Error("AXML011", name, "The root is the page itself (this): it has no x:Name.");
                else if (!Identifier.IsMatch(name.Value)) Error("AXML006", name, "x:Name must be a C# name: \"" + name.Value + "\" is not.");
                else if (!names.Add(name.Value)) Error("AXML013", name, "Another element is already called " + name.Value + ".");
                else
                {
                    o.Name = name.Value;
                    XAttribute modifier = e.Attribute(X + "FieldModifier");
                    o.FieldModifier = modifier == null ? null : modifier.Value.ToLowerInvariant();
                    if (o.FieldModifier != null && !new[] { "public", "internal", "private", "protected" }.Contains(o.FieldModifier))
                        Error("AXML008", modifier, "x:FieldModifier is public, internal, protected or private.");
                    document.Named.Add(o);
                    PropertyInfo p = Property(o.Type, "Name");
                    if (p != null && p.PropertyType.FullName == "System.String" && p.GetSetMethod() != null)
                        o.Members.Add(new AxmlMember { Kind = AxmlMemberKind.Property, Where = name, Property = p, Value = new AxmlText { Text = name.Value, Type = p.PropertyType, Conversion = AxmlConversion.String, Where = name } });
                }
            }
            foreach (XAttribute a in e.Attributes()) Attribute(o, a);
            Content(o);
        }

        private void Attribute(AxmlObject o, XAttribute a)
        {
            if (a.IsNamespaceDeclaration || a.Name.Namespace == Xsi) return;
            string local = a.Name.LocalName;
            if (a.Name.Namespace == X)
            {
                if (local == "Name" || local == "FieldModifier" || (local == "Class" && o.Element.Parent == null)) return;
                Error("AXML011", a, "Unknown attribute x:" + local + " here: x:Name and x:FieldModifier on an element, x:Class on the root.");
                return;
            }
            int dot = local.IndexOf('.');
            if (dot > 0)
            {
                XNamespace ns = a.Name.Namespace == XNamespace.None ? o.Element.Name.Namespace : a.Name.Namespace;
                Attached(o, a, ns, local.Substring(0, dot), local.Substring(dot + 1));
                return;
            }
            if (a.Name.Namespace != XNamespace.None) { Error("AXML002", a, "Unknown attribute " + a.Name + "."); return; }

            PropertyInfo p = Property(o.Type, local);
            if (p != null)
            {
                Set(o, p, a.Value, a);
                return;
            }
            EventInfo ev = o.Type.GetEvent(local, BindingFlags.Public | BindingFlags.Instance);
            if (ev != null)
            {
                if (!Identifier.IsMatch(a.Value)) Error("AXML006", a, "An event takes the name of a method of the code-behind: \"" + a.Value + "\" is not a name.");
                else o.Members.Add(new AxmlMember { Kind = AxmlMemberKind.Event, Where = a, Event = ev, Handler = a.Value });
                return;
            }
            IEnumerable<string> members = o.Type.GetProperties(BindingFlags.Public | BindingFlags.Instance).Select(q => q.Name)
                .Concat(o.Type.GetEvents(BindingFlags.Public | BindingFlags.Instance).Select(q => q.Name));
            string near = Nearest(local, members);
            Error("AXML002", a, o.Type.Name + " has no property or event " + local + "." + (near != null ? " Did you mean " + near + "?" : ""));
        }

        // a property from the text of an attribute (or of a property element)
        private void Set(AxmlObject o, PropertyInfo p, string text, XObject where)
        {
            bool settable = p.GetSetMethod() != null;
            if (text.StartsWith("{", StringComparison.Ordinal) && !text.StartsWith("{}", StringComparison.Ordinal))
            {
                AxmlValue value = Markup(text, where, o.Element, p.PropertyType, allowBinding: true);
                if (value == null) return;
                if (IsBinding(value.Type) && !IsBinding(p.PropertyType))
                {
                    if (!DerivesFrom(o.Type, "AtlasPlot.FigureElement")) { Error("AXML007", where, o.Type.Name + " is not an element of a figure: it cannot be bound."); return; }
                    o.Members.Add(new AxmlMember { Kind = AxmlMemberKind.Bind, Where = where, Property = p, Value = value });
                    return;
                }
                if (!settable) { Error("AXML005", where, o.Type.Name + "." + p.Name + " cannot be set."); return; }
                if (!Fits(value, p.PropertyType, where, p.Name)) return;
                o.Members.Add(new AxmlMember { Kind = AxmlMemberKind.Property, Where = where, Property = p, Value = value });
                return;
            }
            if (text.StartsWith("{}", StringComparison.Ordinal)) text = text.Substring(2);
            if (!settable)
            {
                // a list of texts that cannot be replaced: Items="Apples, Pears"
                MethodInfo add = AddMethod(p.PropertyType);
                if (add != null && add.GetParameters()[0].ParameterType.FullName == "System.String")
                {
                    foreach (string item in text.Split(','))
                        if (item.Trim().Length > 0)
                            o.Members.Add(new AxmlMember { Kind = AxmlMemberKind.Add, Where = where, Property = p, Method = add, Value = new AxmlText { Text = item.Trim(), Type = add.GetParameters()[0].ParameterType, Conversion = AxmlConversion.String, Where = where } });
                    return;
                }
                Error("AXML005", where, o.Type.Name + "." + p.Name + " cannot be set.");
                return;
            }
            AxmlText t = Text(text, p.PropertyType, where);
            if (t != null) o.Members.Add(new AxmlMember { Kind = AxmlMemberKind.Property, Where = where, Property = p, Value = t });
        }

        private static bool IsBinding(Type type) { return type != null && DerivesFrom(type, "AtlasPlot.Controls.Binding"); }

        private bool Fits(AxmlValue value, Type target, XObject where, string what)
        {
            if (value is AxmlNull)
            {
                if (target.IsValueType && Plain(target) == target) { Error("AXML008", where, what + " cannot be null."); return false; }
                return true;
            }
            if (value is AxmlText || Assignable(target, value.Type)) return true;
            Error("AXML008", where, what + " is a " + target.Name + ", and the value is a " + value.Type.Name + ".");
            return false;
        }

        private void Attached(AxmlObject o, XAttribute a, XNamespace ns, string ownerName, string property)
        {
            Type owner = FindType(ns + ownerName);
            if (owner == null) { Error("AXML002", a, "Unknown type " + ownerName + " for the attached property " + a.Name.LocalName + "."); return; }
            MethodInfo set = AttachedSetter(owner, property);
            if (set == null) { Error("AXML002", a, owner.Name + " has no attached property " + property + " (a static Set" + property + " method)."); return; }
            if (!set.GetParameters()[0].ParameterType.IsAssignableFrom(o.Type)) { Error("AXML005", a, owner.Name + "." + property + " cannot be set on " + o.Type.Name + "."); return; }
            Type valueType = set.GetParameters()[1].ParameterType;
            AxmlValue value;
            if (a.Value.StartsWith("{", StringComparison.Ordinal) && !a.Value.StartsWith("{}", StringComparison.Ordinal))
            {
                value = Markup(a.Value, a, o.Element, valueType, allowBinding: false);
                if (value == null || !Fits(value, valueType, a, a.Name.LocalName)) return;
            }
            else value = Text(a.Value.StartsWith("{}", StringComparison.Ordinal) ? a.Value.Substring(2) : a.Value, valueType, a);
            if (value != null) o.Members.Add(new AxmlMember { Kind = AxmlMemberKind.Attached, Where = a, Method = set, Value = value });
        }

        // ---- what is written inside an element ----

        private void Content(AxmlObject o)
        {
            XElement e = o.Element;
            var children = new List<XElement>();
            foreach (XElement child in e.Elements())
            {
                int dot = child.Name.LocalName.IndexOf('.');
                if (dot > 0 && child.Name.Namespace != X) PropertyElement(o, child, child.Name.LocalName.Substring(0, dot), child.Name.LocalName.Substring(dot + 1));
                else children.Add(child);
            }
            XText firstText = e.Nodes().OfType<XText>().FirstOrDefault(t => t.Value.Trim().Length > 0);
            string text = Normalize(e.Nodes().OfType<XText>());
            if (children.Count == 0 && text.Length == 0) return;

            PropertyInfo content = ContentProperty(o.Type);
            if (content == null)
            {
                Error("AXML009", children.Count > 0 ? children[0] : (XObject)firstText, o.Type.Name + " takes nothing inside it: use attributes.");
                return;
            }
            if (text.Length > 0 && children.Count > 0) { Error("AXML009", firstText, o.Type.Name + " takes a text or elements inside it, not both."); return; }
            Into(o, content, children, text, firstText, e);
        }

        // <Grid.RowDefinitions>...</Grid.RowDefinitions>
        private void PropertyElement(AxmlObject o, XElement child, string ownerName, string property)
        {
            Type owner = FindType(child.Name.Namespace + ownerName);
            if (owner == null || !owner.IsAssignableFrom(o.Type))
            {
                Error("AXML012", child, child.Name.LocalName + " is not a property of " + o.Type.Name + ": write " + o.Type.Name + "." + property + ".");
                return;
            }
            PropertyInfo p = Property(o.Type, property);
            if (p == null) { Error("AXML002", child, o.Type.Name + " has no property " + property + "."); return; }
            if (child.Attributes().Any(a => !a.IsNamespaceDeclaration)) Error("AXML012", child, "A property element has no attributes.");
            List<XElement> elements = child.Elements().ToList();
            XText firstText = child.Nodes().OfType<XText>().FirstOrDefault(t => t.Value.Trim().Length > 0);
            string text = Normalize(child.Nodes().OfType<XText>());
            if (elements.Count > 0 && text.Length > 0) { Error("AXML009", firstText, child.Name.LocalName + " takes a text or elements, not both."); return; }
            if (elements.Count == 0 && text.Length == 0) return;
            Into(o, p, elements, text, firstText, child);
        }

        private void Into(AxmlObject o, PropertyInfo p, List<XElement> elements, string text, XText firstText, XElement where)
        {
            MethodInfo add = AddMethod(p.PropertyType);
            bool settable = p.GetSetMethod() != null;
            if (text.Length > 0)
            {
                if (add != null && !settable) Add(o, p, add, Text(text, add.GetParameters()[0].ParameterType, firstText), firstText);
                else if (settable) { AxmlText t = Text(text, p.PropertyType, firstText); if (t != null) o.Members.Add(new AxmlMember { Kind = AxmlMemberKind.Property, Where = firstText, Property = p, Value = t }); }
                else Error("AXML005", firstText, o.Type.Name + "." + p.Name + " cannot be set.");
                return;
            }
            var values = elements.Select(Create).ToList();
            // a single object of the property's own type replaces it; else each goes in with Add
            if (add != null && !(settable && values.Count == 1 && values[0] != null && Assignable(p.PropertyType, values[0].Type)))
            {
                for (int i = 0; i < values.Count; i++) Add(o, p, add, values[i], elements[i]);
                return;
            }
            if (!settable) { Error("AXML005", where, o.Type.Name + "." + p.Name + " cannot be set."); return; }
            if (values.Count > 1) Error("AXML009", elements[1], o.Type.Name + "." + p.Name + " takes a single element.");
            if (values[0] == null || !Fits(values[0], p.PropertyType, elements[0], o.Type.Name + "." + p.Name)) return;
            o.Members.Add(new AxmlMember { Kind = AxmlMemberKind.Property, Where = elements[0], Property = p, Value = values[0] });
        }

        private void Add(AxmlObject o, PropertyInfo p, MethodInfo add, AxmlValue value, XObject where)
        {
            if (value == null) return;
            Type item = add.GetParameters()[0].ParameterType;
            if (!(value is AxmlText) && !Assignable(item, value.Type))
            {
                Error("AXML009", where, o.Type.Name + "." + p.Name + " takes " + item.Name + " items, and " + value.Type.Name + " is not one.");
                return;
            }
            o.Members.Add(new AxmlMember { Kind = AxmlMemberKind.Add, Where = where, Property = p, Method = add, Value = value });
        }

        private static string Normalize(IEnumerable<XText> texts)
        {
            string text = string.Join(" ", texts.Select(t => t.Value.Trim()).Where(t => t.Length > 0));
            return text.Length == 0 ? text : Regex.Replace(text, @"\s+", " ");
        }

        // ---- markup extensions ----

        private AxmlValue Markup(string text, XObject where, XElement scope, Type expected, bool allowBinding)
        {
            string error;
            MarkupNode node = MarkupParser.Parse(text, out error);
            if (node == null) { Error("AXML007", where, error); return null; }
            AxmlValue value = Markup(node, where, scope);
            if (value != null && IsBinding(value.Type) && !allowBinding && !IsBinding(expected)) { Error("AXML007", where, "{Binding} binds properties of an element, not this."); return null; }
            return value;
        }

        private AxmlValue Markup(MarkupNode node, XObject where, XElement scope)
        {
            int colon = node.Name.IndexOf(':');
            XNamespace ns = colon < 0 ? scope.GetDefaultNamespace() : scope.GetNamespaceOfPrefix(node.Name.Substring(0, colon));
            string local = colon < 0 ? node.Name : node.Name.Substring(colon + 1);
            if (ns == null) { Error("AXML007", where, "Unknown prefix in {" + node.Name + "}."); return null; }
            if (ns == X)
            {
                switch (local)
                {
                    case "Null":
                        return new AxmlNull { Where = where, Type = typeof(object) };
                    case "Type":
                    {
                        string name = Single(node, where);
                        Type type = name == null ? null : TypeNamed(name, scope, where);
                        return type == null ? null : new AxmlTypeValue { Where = where, Type = typeof(Type), Value = type };
                    }
                    case "Static":
                    {
                        string name = Single(node, where);
                        int dot = name == null ? -1 : name.LastIndexOf('.');
                        if (dot <= 0) { if (name != null) Error("AXML007", where, "{x:Static} names a static member: {x:Static local:Converters.Celsius}."); return null; }
                        Type type = TypeNamed(name.Substring(0, dot), scope, where);
                        if (type == null) return null;
                        string memberName = name.Substring(dot + 1);
                        PropertyInfo p = type.GetProperty(memberName, BindingFlags.Public | BindingFlags.Static);
                        if (p != null) return new AxmlStatic { Where = where, Type = p.PropertyType, Member = p };
                        FieldInfo f = type.GetField(memberName, BindingFlags.Public | BindingFlags.Static);
                        if (f != null) return new AxmlStatic { Where = where, Type = f.FieldType, Member = f };
                        Error("AXML007", where, type.Name + " has no public static " + memberName + ".");
                        return null;
                    }
                }
                Error("AXML007", where, "Unknown markup extension {x:" + local + "}: {x:Null}, {x:Type} and {x:Static} are known.");
                return null;
            }
            Type extension = FindType(ns + local) ?? FindType(ns + (local + "Extension"));
            if (extension == null) { Error("AXML007", where, "Unknown markup extension {" + node.Name + "}."); return null; }
            ConstructorInfo ctor = extension.GetConstructors().FirstOrDefault(c => c.GetParameters().Length == node.Positional.Count);
            if (ctor == null) { Error("AXML007", where, extension.Name + " has no constructor that takes " + node.Positional.Count + " values."); return null; }
            var o = new AxmlObject { Where = where, Type = extension, IsMarkup = true, Constructor = ctor, Element = scope };
            ParameterInfo[] parameters = ctor.GetParameters();
            for (int i = 0; i < parameters.Length; i++)
            {
                AxmlValue v = Argument(node.Positional[i], parameters[i].ParameterType, where, scope, extension.Name + "(" + parameters[i].Name + ")");
                if (v == null) return null;
                o.Arguments.Add(v);
            }
            foreach (KeyValuePair<string, MarkupArg> named in node.Named)
            {
                PropertyInfo p = Property(extension, named.Key);
                if (p == null || p.GetSetMethod() == null)
                {
                    string near = Nearest(named.Key, extension.GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(q => q.GetSetMethod() != null).Select(q => q.Name));
                    Error("AXML007", where, extension.Name + " has no property " + named.Key + " to set." + (near != null ? " Did you mean " + near + "?" : ""));
                    return null;
                }
                AxmlValue v = Argument(named.Value, p.PropertyType, where, scope, extension.Name + "." + p.Name);
                if (v == null) return null;
                o.Members.Add(new AxmlMember { Kind = AxmlMemberKind.Property, Where = where, Property = p, Value = v });
            }
            return o;
        }

        private string Single(MarkupNode node, XObject where)
        {
            if (node.Positional.Count == 1 && node.Named.Count == 0 && node.Positional[0].Text != null) return node.Positional[0].Text;
            Error("AXML007", where, "{" + node.Name + "} takes one name.");
            return null;
        }

        private AxmlValue Argument(MarkupArg arg, Type type, XObject where, XElement scope, string what)
        {
            if (arg.Node == null) return Text(arg.Text, type, where);
            AxmlValue v = Markup(arg.Node, where, scope);
            return v != null && Fits(v, type, where, what) ? v : null;
        }

        // ---- a text read as a type ----

        internal AxmlText Text(string text, Type type, XObject where)
        {
            Type t = Plain(type);
            var result = new AxmlText { Text = text, Type = type, Where = where };
            CultureInfo inv = CultureInfo.InvariantCulture;
            string trimmed = text.Trim();
            switch (t.FullName)
            {
                case "System.String":
                case "System.Object":
                    result.Conversion = AxmlConversion.String;
                    return result;
                case "System.Boolean":
                    bool b;
                    if (!bool.TryParse(trimmed, out b)) break;
                    result.Conversion = AxmlConversion.Boolean;
                    result.Normalized = b ? "true" : "false";
                    return result;
                case "System.Char":
                    if (text.Length != 1) break;
                    result.Conversion = AxmlConversion.Char;
                    return result;
                case "System.Int32":
                case "System.Int64":
                case "System.Byte":
                    long l;
                    if (!long.TryParse(trimmed, NumberStyles.Integer, inv, out l)) break;
                    if (t.FullName == "System.Int32" && (l < int.MinValue || l > int.MaxValue) || t.FullName == "System.Byte" && (l < 0 || l > 255)) break;
                    result.Conversion = t.FullName == "System.Int32" ? AxmlConversion.Int32 : t.FullName == "System.Int64" ? AxmlConversion.Int64 : AxmlConversion.Byte;
                    result.Normalized = l.ToString(inv);
                    return result;
                case "System.Single":
                case "System.Double":
                    double d;
                    if (!double.TryParse(trimmed, NumberStyles.Float, inv, out d)) break;
                    result.Conversion = t.FullName == "System.Single" ? AxmlConversion.Single : AxmlConversion.Double;
                    result.Normalized = d.ToString("R", inv);
                    return result;
                case "System.Decimal":
                    decimal m;
                    if (!decimal.TryParse(trimmed, NumberStyles.Number, inv, out m)) break;
                    result.Conversion = AxmlConversion.Decimal;
                    result.Normalized = m.ToString(inv);
                    return result;
                default:
                    if (t.IsEnum)
                    {
                        string[] known = t.GetFields(BindingFlags.Public | BindingFlags.Static).Select(f => f.Name).ToArray();
                        var parts = new List<string>();
                        foreach (string part in trimmed.Split(',', '|'))
                        {
                            string p = part.Trim();
                            string match = known.FirstOrDefault(n => n == p) ?? known.FirstOrDefault(n => string.Equals(n, p, StringComparison.OrdinalIgnoreCase));
                            if (match == null)
                            {
                                Error("AXML008", where, "\"" + p + "\" is not a " + t.Name + ": " + string.Join(", ", known) + ".");
                                return null;
                            }
                            parts.Add(match);
                        }
                        result.Conversion = AxmlConversion.Enum;
                        result.Normalized = string.Join("|", parts);
                        return result;
                    }
                    MethodInfo parse = t.GetMethod("Parse", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(string) }, null);
                    if (parse != null && parse.ReturnType == t)
                    {
                        result.Conversion = AxmlConversion.Parse;
                        result.Method = parse;
                        return result;
                    }
                    MethodInfo parser = ValueParser(t);
                    if (parser != null)
                    {
                        result.Conversion = AxmlConversion.ValueParser;
                        result.Method = parser;
                        return result;
                    }
                    ConstructorInfo ctor = t.GetConstructor(new[] { typeof(string) });
                    if (ctor != null)
                    {
                        result.Conversion = AxmlConversion.Constructor;
                        result.Method = ctor;
                        return result;
                    }
                    Error("AXML008", where, "A page cannot write a " + t.Name + " as text: use a markup extension ({x:Static ...}) or the code-behind.");
                    return null;
            }
            Error("AXML008", where, "\"" + text + "\" is not a " + t.Name + ".");
            return null;
        }

        private MethodInfo ValueParser(Type type)
        {
            if (valueParsers == null)
            {
                valueParsers = new Dictionary<string, MethodInfo>();
                foreach (Assembly assembly in types.Assemblies)
                    foreach (Type t in ExportedTypes(assembly))
                        foreach (MethodInfo m in t.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly))
                            if (m.GetParameters().Length == 1 && m.GetParameters()[0].ParameterType.FullName == "System.String" && HasAttribute(m, "ValueParserAttribute"))
                                valueParsers[m.ReturnType.FullName] = m;
            }
            MethodInfo found;
            return valueParsers.TryGetValue(type.FullName, out found) ? found : null;
        }

        /// <summary>The nearest of <paramref name="candidates"/> to <paramref name="name"/>, for "did you mean".</summary>
        internal static string Nearest(string name, IEnumerable<string> candidates)
        {
            string best = null;
            int bestDistance = int.MaxValue;
            foreach (string candidate in candidates.Distinct())
            {
                int d = Distance(name.ToLowerInvariant(), candidate.ToLowerInvariant());
                if (d < bestDistance) { best = candidate; bestDistance = d; }
            }
            return bestDistance <= Math.Max(2, name.Length / 3) ? best : null;
        }

        private static int Distance(string a, string b)
        {
            var d = new int[a.Length + 1, b.Length + 1];
            for (int i = 0; i <= a.Length; i++) d[i, 0] = i;
            for (int j = 0; j <= b.Length; j++) d[0, j] = j;
            for (int i = 1; i <= a.Length; i++)
                for (int j = 1; j <= b.Length; j++)
                    d[i, j] = Math.Min(Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1), d[i - 1, j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
            return d[a.Length, b.Length];
        }
    }
}
