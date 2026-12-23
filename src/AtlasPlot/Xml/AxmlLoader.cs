using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Xml;
using System.Xml.Linq;
using AtlasPlot.Controls;

namespace AtlasPlot.Xml
{
    /// <summary>
    /// Builds the objects a page of XML describes, at run time, as Avalonia's runtime loader: the same pages the build
    /// compiles (an <c>AtlasPlotXml</c> item, with AtlasPlot.Build), read from a text. A page is an element of the figure
    /// (a panel, usually) or a <see cref="Figure"/>, with the elements inside it:
    /// <code>
    /// &lt;StackPanel xmlns="https://github.com/juliosfernandes/AtlasPlot"
    ///             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" Spacing="6"&gt;
    ///   &lt;TextBox x:Name="name" Text="{Binding Name}" /&gt;
    ///   &lt;Button Click="OnSave"&gt;Save&lt;/Button&gt;
    /// &lt;/StackPanel&gt;
    /// </code>
    /// Attributes set properties (texts, numbers, enums, colors, thicknesses...), name event handlers, or set attached
    /// properties (<c>Grid.Row="1"</c>); <c>{Binding}</c>, <c>{RelativeSource}</c>, <c>{x:Static}</c>, <c>{x:Type}</c>
    /// and <c>{x:Null}</c> are markup extensions; <c>x:Name</c> names an element (a field of the code-behind, when it
    /// has one); what is written inside an element goes into its <see cref="ContentAttribute">[Content]</see> property;
    /// <c>&lt;Grid.RowDefinitions&gt;</c> sets a property with elements. An error says where it is in the page
    /// (<see cref="AxmlException"/>).
    /// </summary>
    public static class AxmlLoader
    {
        /// <summary>The XML namespace of AtlasPlot's types (the elements, controls and panels).</summary>
        public const string Namespace = AxmlBinder.AtlasPlotNamespace;

        /// <summary>The XML namespace of x:Name, x:Class and the x: markup extensions, as in XAML.</summary>
        public const string XamlNamespace = AxmlBinder.XamlNamespace;

        /// <summary>
        /// The objects of the page in <paramref name="xml"/>; its root is returned. <paramref name="codeBehind"/> has the
        /// methods its events name, and gets the elements named with x:Name in fields of the same names, when it has them.
        /// </summary>
        public static object Load(string xml, object codeBehind = null)
        {
            AxmlDocument document = Bind(xml, null, null);
            var run = new Runner(document, codeBehind);
            return run.Evaluate(document.Root);
        }

        /// <summary>The objects of the page in <paramref name="xml"/>, whose root is a <typeparamref name="T"/>.</summary>
        public static T Load<T>(string xml, object codeBehind = null)
        {
            object root = Load(xml, codeBehind);
            if (root is T) return (T)root;
            throw new AxmlException(new[] { new AxmlError("AXML004", "The page is a " + root.GetType().Name + ", not a " + typeof(T).Name + ".", null, 1, 1) });
        }

        /// <summary>The page in the file at <paramref name="path"/> (see <see cref="Load(string, object)"/>).</summary>
        public static object LoadFile(string path, object codeBehind = null)
        {
            AxmlDocument document = Bind(File.ReadAllText(path), null, path);
            return new Runner(document, codeBehind).Evaluate(document.Root);
        }

        /// <summary>
        /// Fills <paramref name="root"/> with the page in <paramref name="xml"/>, whose root element is its type or a base
        /// of it: what the build does in <c>InitializeComponent</c>, at run time. The handlers and the named fields are
        /// those of <paramref name="root"/>.
        /// </summary>
        public static void Populate(object root, string xml)
        {
            if (root == null) throw new ArgumentNullException(nameof(root));
            AxmlDocument document = Bind(xml, root.GetType(), null);
            new Runner(document, root).Apply(document.Root, root);
        }

        private static AxmlDocument Bind(string xml, Type rootType, string file)
        {
            XDocument parsed;
            try { parsed = XDocument.Parse(xml, LoadOptions.SetLineInfo); }
            catch (XmlException ex) { throw new AxmlException(new[] { new AxmlError("AXML001", ex.Message, file, ex.LineNumber, ex.LinePosition) }); }
            var binder = new AxmlBinder(RuntimeTypes.Instance, file);
            AxmlDocument document = binder.Bind(parsed.Root, false, rootType);
            if (binder.HasErrors)
                throw new AxmlException(binder.Diagnostics.Where(d => !d.IsWarning).Select(d => new AxmlError(d.Code, d.Message, d.File, d.Line, d.Column)));
            return document;
        }

        // builds the objects of a checked page
        private sealed class Runner
        {
            private readonly AxmlDocument document;
            private readonly object codeBehind;

            public Runner(AxmlDocument document, object codeBehind)
            {
                this.document = document;
                this.codeBehind = codeBehind;
            }

            private AxmlException Fail(XObject where, string code, string message, Exception inner = null)
            {
                var info = where as IXmlLineInfo;
                int line = info != null && info.HasLineInfo() ? info.LineNumber : 0, column = info != null && info.HasLineInfo() ? info.LinePosition : 0;
                return new AxmlException(new[] { new AxmlError(code, message, document.File, line, column) }, inner);
            }

            public object Evaluate(AxmlValue value)
            {
                var text = value as AxmlText;
                if (text != null) return Convert(text);
                if (value is AxmlNull) return null;
                var type = value as AxmlTypeValue;
                if (type != null) return type.Value;
                var member = value as AxmlStatic;
                if (member != null)
                {
                    var p = member.Member as PropertyInfo;
                    return p != null ? p.GetValue(null, null) : ((FieldInfo)member.Member).GetValue(null);
                }
                var o = (AxmlObject)value;
                object instance;
                try { instance = o.Constructor.Invoke(Arguments(o)); }
                catch (TargetInvocationException ex) { throw Fail(o.Where, "AXML004", o.Type.Name + " could not be created: " + ex.InnerException.Message, ex.InnerException); }
                Apply(o, instance);
                return instance;
            }

            // the values written in the page, then the defaults of the optional parameters, or an empty params array
            private object[] Arguments(AxmlObject o)
            {
                ParameterInfo[] parameters = o.Constructor.GetParameters();
                var values = new object[parameters.Length];
                for (int i = 0; i < parameters.Length; i++)
                {
                    if (i < o.Arguments.Count) values[i] = Evaluate(o.Arguments[i]);
                    else if (parameters[i].IsOptional) values[i] = parameters[i].DefaultValue;
                    else values[i] = Array.CreateInstance(parameters[i].ParameterType.GetElementType(), 0);
                }
                return values;
            }

            public void Apply(AxmlObject o, object instance)
            {
                if (o.Name != null) Field(o, instance);
                foreach (AxmlMember m in o.Members)
                {
                    try
                    {
                        switch (m.Kind)
                        {
                            case AxmlMemberKind.Property:
                                m.Property.SetValue(instance, Evaluate(m.Value), null);
                                break;
                            case AxmlMemberKind.Add:
                                m.Method.Invoke(m.Property.GetValue(instance, null), new[] { Evaluate(m.Value) });
                                break;
                            case AxmlMemberKind.Attached:
                                m.Method.Invoke(null, new[] { instance, Evaluate(m.Value) });
                                break;
                            case AxmlMemberKind.Bind:
                                ((FigureElement)instance).Bind(m.Property.Name, (Binding)Evaluate(m.Value));
                                break;
                            case AxmlMemberKind.Event:
                                m.Event.AddEventHandler(instance, Handler(m));
                                break;
                        }
                    }
                    catch (TargetInvocationException ex) { throw Fail(m.Where, "AXML008", ex.InnerException.Message, ex.InnerException); }
                    catch (Exception ex) when (!(ex is AxmlException)) { throw Fail(m.Where, "AXML008", ex.Message, ex); }
                }
            }

            private Delegate Handler(AxmlMember m)
            {
                if (codeBehind == null) throw Fail(m.Where, "AXML006", "The page names the handler " + m.Handler + ": load it with an object that has the method (codeBehind).");
                Type delegateType = m.Event.EventHandlerType;
                foreach (MethodInfo method in codeBehind.GetType().GetMethods(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic))
                {
                    if (method.Name != m.Handler) continue;
                    Delegate d = method.IsStatic ? Delegate.CreateDelegate(delegateType, method, false) : Delegate.CreateDelegate(delegateType, codeBehind, method, false);
                    if (d != null) return d;
                }
                throw Fail(m.Where, "AXML006", codeBehind.GetType().Name + " has no method " + m.Handler + " that " + m.Event.Name + " can call.");
            }

            // the code-behind's field called as the element, when it has one
            private void Field(AxmlObject o, object instance)
            {
                if (codeBehind == null) return;
                FieldInfo field = codeBehind.GetType().GetField(o.Name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (field != null && field.FieldType.IsInstanceOfType(instance)) field.SetValue(codeBehind, instance);
            }

            private object Convert(AxmlText t)
            {
                Type type = AxmlBinder.Plain(t.Type);
                CultureInfo inv = CultureInfo.InvariantCulture;
                try
                {
                    switch (t.Conversion)
                    {
                        case AxmlConversion.String: return t.Text;
                        case AxmlConversion.Boolean: return bool.Parse(t.Normalized);
                        case AxmlConversion.Char: return t.Text[0];
                        case AxmlConversion.Int32: return int.Parse(t.Normalized, inv);
                        case AxmlConversion.Int64: return long.Parse(t.Normalized, inv);
                        case AxmlConversion.Byte: return byte.Parse(t.Normalized, inv);
                        case AxmlConversion.Single: return float.Parse(t.Normalized, inv);
                        case AxmlConversion.Double: return double.Parse(t.Normalized, inv);
                        case AxmlConversion.Decimal: return decimal.Parse(t.Normalized, inv);
                        case AxmlConversion.Enum:
                            long bits = 0;
                            foreach (string name in t.Normalized.Split('|')) bits |= System.Convert.ToInt64(Enum.Parse(type, name), inv);
                            return Enum.ToObject(type, bits);
                        case AxmlConversion.Parse:
                        case AxmlConversion.ValueParser:
                            return ((MethodInfo)t.Method).Invoke(null, new object[] { t.Text });
                        case AxmlConversion.Constructor:
                            return ((ConstructorInfo)t.Method).Invoke(new object[] { t.Text });
                    }
                }
                catch (TargetInvocationException ex) { throw Fail(t.Where, "AXML008", "\"" + t.Text + "\" is not a " + type.Name + ": " + ex.InnerException.Message, ex.InnerException); }
                throw Fail(t.Where, "AXML008", "\"" + t.Text + "\" is not a " + type.Name + ".");
            }
        }

        // the XML namespaces of the assemblies loaded now (their [XmlnsDefinition]), and clr-namespace: ones
        private sealed class RuntimeTypes : IAxmlTypes
        {
            public static readonly RuntimeTypes Instance = new RuntimeTypes();
            private readonly object gate = new object();
            private Dictionary<string, List<KeyValuePair<Assembly, string>>> map;
            private int scanned = -1;

            public IEnumerable<Assembly> Assemblies
            {
                get
                {
                    Scan();
                    lock (gate) return map.Values.SelectMany(l => l.Select(p => p.Key)).Distinct().ToList();
                }
            }

            public IList<KeyValuePair<Assembly, string>> Namespaces(string xmlNamespace)
            {
                Scan();
                lock (gate)
                {
                    List<KeyValuePair<Assembly, string>> list;
                    if (map.TryGetValue(xmlNamespace, out list)) return list;
                    const string prefix = "clr-namespace:";
                    list = new List<KeyValuePair<Assembly, string>>();
                    if (xmlNamespace.StartsWith(prefix, StringComparison.Ordinal))
                    {
                        string rest = xmlNamespace.Substring(prefix.Length);
                        int semi = rest.IndexOf(';');
                        string clr = semi < 0 ? rest : rest.Substring(0, semi);
                        string assemblyName = semi < 0 ? null : rest.Substring(semi + 1).Replace("assembly=", "").Trim();
                        Assembly assembly = null;
                        if (string.IsNullOrEmpty(assemblyName)) assembly = Assembly.GetEntryAssembly();
                        else
                        {
                            assembly = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == assemblyName);
                            if (assembly == null) { try { assembly = Assembly.Load(new AssemblyName(assemblyName)); } catch (Exception) { } }
                        }
                        if (assembly != null) list.Add(new KeyValuePair<Assembly, string>(assembly, clr));
                        map[xmlNamespace] = list;
                    }
                    return list;
                }
            }

            private void Scan()
            {
                Assembly[] loaded = AppDomain.CurrentDomain.GetAssemblies();
                lock (gate)
                {
                    if (map != null && loaded.Length == scanned) return;
                    var fresh = new Dictionary<string, List<KeyValuePair<Assembly, string>>>(StringComparer.Ordinal);
                    if (map != null)
                        foreach (KeyValuePair<string, List<KeyValuePair<Assembly, string>>> kept in map)
                            if (kept.Key.StartsWith("clr-namespace:", StringComparison.Ordinal)) fresh[kept.Key] = kept.Value;
                    foreach (Assembly assembly in loaded)
                    {
                        if (assembly.IsDynamic) continue;
                        object[] definitions;
                        try { definitions = assembly.GetCustomAttributes(typeof(XmlnsDefinitionAttribute), false); }
                        catch (Exception) { continue; }
                        foreach (XmlnsDefinitionAttribute d in definitions)
                        {
                            List<KeyValuePair<Assembly, string>> list;
                            if (!fresh.TryGetValue(d.XmlNamespace, out list)) fresh[d.XmlNamespace] = list = new List<KeyValuePair<Assembly, string>>();
                            list.Add(new KeyValuePair<Assembly, string>(assembly, d.ClrNamespace));
                        }
                    }
                    map = fresh;
                    scanned = loaded.Length;
                }
            }
        }
    }

    /// <summary>An error in a page of XML, with where it is.</summary>
    public sealed class AxmlError
    {
        /// <summary>An error <paramref name="code"/> with its message, at a line and column of a file.</summary>
        public AxmlError(string code, string message, string file, int line, int column)
        {
            Code = code;
            Message = message;
            File = file;
            Line = line;
            Column = column;
        }

        /// <summary>The kind of error: AXML001 (not XML), AXML002 (no such property), AXML003 (no such element)...</summary>
        public string Code { get; private set; }

        /// <summary>What is wrong, and often how to write it.</summary>
        public string Message { get; private set; }

        /// <summary>The file of the page, or null for a page given as text.</summary>
        public string File { get; private set; }

        /// <summary>The line, from 1.</summary>
        public int Line { get; private set; }

        /// <summary>The column, from 1.</summary>
        public int Column { get; private set; }

        /// <summary>"file(line,column): error CODE: message", as a compiler writes it.</summary>
        public override string ToString() { return (File ?? "page") + "(" + Line + "," + Column + "): error " + Code + ": " + Message; }
    }

    /// <summary>A page of XML could not be loaded: <see cref="Errors"/> says where and why.</summary>
    public sealed class AxmlException : Exception
    {
        /// <summary>The errors found.</summary>
        public AxmlException(IEnumerable<AxmlError> errors, Exception inner = null)
            : base(string.Join(Environment.NewLine, errors.Select(e => e.ToString())), inner)
        {
            Errors = errors.ToList().AsReadOnly();
        }

        /// <summary>Every error of the page, in order.</summary>
        public IReadOnlyList<AxmlError> Errors { get; private set; }
    }
}
