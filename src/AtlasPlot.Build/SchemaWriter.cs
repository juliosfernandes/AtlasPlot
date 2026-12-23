// An XML schema of what a page can write, for completion and checks in Visual Studio's XML editor: an element per type
// a page can create, an attribute per property, event and attached property, the values of the enums.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Xml.Linq;
using AtlasPlot.Xml;

namespace AtlasPlot.Build
{
    internal static class SchemaWriter
    {
        private static readonly XNamespace Xs = "http://www.w3.org/2001/XMLSchema";

        /// <summary>The schema of <paramref name="xmlNamespace"/>, or null when nothing maps it.</summary>
        public static XDocument Write(IAxmlTypes types, string xmlNamespace)
        {
            IList<KeyValuePair<Assembly, string>> maps = types.Namespaces(xmlNamespace);
            if (maps.Count == 0) return null;
            // one type per name, the one a page gets (the first namespace that has it)
            List<Type> all = maps.SelectMany(p => AxmlBinder.ExportedTypes(p.Key).Where(t => t.Namespace == p.Value))
                .GroupBy(t => t.Name).Select(g => g.First()).ToList();
            var elements = new HashSet<Type>(all.Where(t => AxmlBinder.CanCreate(t) && (AxmlBinder.DerivesFrom(t, "AtlasPlot.FigureElement") || t.FullName == "AtlasPlot.Figure")));
            // what goes in their lists: menu items, rows of a grid, tree items...
            foreach (Type t in elements.ToList())
                foreach (PropertyInfo p in t.GetProperties(BindingFlags.Public | BindingFlags.Instance))
                {
                    MethodInfo add = AxmlBinder.AddMethod(p.PropertyType);
                    Type item = add == null ? null : add.GetParameters()[0].ParameterType;
                    if (item == null) continue;
                    foreach (Type candidate in all)
                        if (AxmlBinder.CanCreate(candidate) && item.IsAssignableFrom(candidate)) elements.Add(candidate);
                }
            var attached = new List<Tuple<string, Type, Type>>();   // name, target type, value type
            foreach (Type owner in all)
                foreach (MethodInfo m in owner.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly))
                    if (m.Name.StartsWith("Set", StringComparison.Ordinal) && m.Name.Length > 3 && m.GetParameters().Length == 2 && !m.GetParameters()[0].ParameterType.IsValueType)
                        attached.Add(Tuple.Create(owner.Name + "." + m.Name.Substring(3), m.GetParameters()[0].ParameterType, m.GetParameters()[1].ParameterType));

            var schema = new XElement(Xs + "schema",
                new XAttribute(XNamespace.Xmlns + "xs", Xs.NamespaceName),
                new XAttribute("xmlns", xmlNamespace),
                new XAttribute("targetNamespace", xmlNamespace),
                new XAttribute("elementFormDefault", "qualified"));
            schema.Add(new XComment(" Made by AtlasPlot.Build at each build from the referenced assemblies: do not edit. "));
            schema.Add(new XElement(Xs + "simpleType", new XAttribute("name", "markup"),
                Doc("A markup extension: {Binding Path, Mode=TwoWay}, {x:Static ...}, {x:Null}"),
                new XElement(Xs + "restriction", new XAttribute("base", "xs:string"), new XElement(Xs + "pattern", new XAttribute("value", @"\{.*\}")))));
            schema.Add(new XElement(Xs + "simpleType", new XAttribute("name", "boolean-or-markup"),
                new XElement(Xs + "union", new XAttribute("memberTypes", "xs:boolean markup"))));

            var enums = new HashSet<Type>();
            foreach (Type type in elements.OrderBy(t => t.Name))
            {
                PropertyInfo content = AxmlBinder.ContentProperty(type);
                var complex = new XElement(Xs + "complexType", new XAttribute("name", type.Name));
                complex.Add(new XAttribute("mixed", "true"));   // text inside, and the whitespace between elements
                complex.Add(new XElement(Xs + "sequence", new XElement(Xs + "any",
                    new XAttribute("namespace", "##any"), new XAttribute("processContents", "lax"),
                    new XAttribute("minOccurs", "0"), new XAttribute("maxOccurs", "unbounded"))));

                var seen = new HashSet<string>();
                foreach (PropertyInfo p in type.GetProperties(BindingFlags.Public | BindingFlags.Instance).OrderBy(p => p.Name))
                {
                    if (p.GetIndexParameters().Length > 0 || !seen.Add(p.Name)) continue;
                    MethodInfo add = AxmlBinder.AddMethod(p.PropertyType);
                    bool textList = p.GetSetMethod() == null && add != null && add.GetParameters()[0].ParameterType.FullName == "System.String";
                    if (p.GetSetMethod() == null && !textList) continue;
                    complex.Add(Attribute(p.Name, textList ? typeof(string) : p.PropertyType, enums,
                        (textList ? "Texts separated by commas" : p.PropertyType.Name) + ": property of " + p.DeclaringType.Name));
                }
                foreach (EventInfo ev in type.GetEvents(BindingFlags.Public | BindingFlags.Instance).OrderBy(x => x.Name))
                    if (seen.Add(ev.Name))
                        complex.Add(new XElement(Xs + "attribute", new XAttribute("name", ev.Name), new XAttribute("type", "xs:string"),
                            Doc("Event of " + ev.DeclaringType.Name + ": the name of a method of the code-behind")));
                foreach (Tuple<string, Type, Type> a in attached)
                    if (a.Item2.IsAssignableFrom(type) && seen.Add(a.Item1))
                        complex.Add(Attribute(a.Item1, a.Item3, enums, "Attached property (" + a.Item3.Name + ")"));
                complex.Add(new XElement(Xs + "anyAttribute", new XAttribute("namespace", "##other"), new XAttribute("processContents", "skip")));

                schema.Add(new XElement(Xs + "element", new XAttribute("name", type.Name), new XAttribute("type", type.Name),
                    Doc(type.FullName + (content != null ? " (inside it: " + content.Name + ")" : ""))));
                schema.Add(complex);
            }
            foreach (Type e in enums.OrderBy(x => x.Name))
            {
                var restriction = new XElement(Xs + "restriction", new XAttribute("base", "xs:string"));
                foreach (FieldInfo f in e.GetFields(BindingFlags.Public | BindingFlags.Static))
                    restriction.Add(new XElement(Xs + "enumeration", new XAttribute("value", f.Name)));
                schema.Add(new XElement(Xs + "simpleType", new XAttribute("name", "enum-" + e.FullName.Replace('+', '.')),
                    new XElement(Xs + "union", new XAttribute("memberTypes", "markup"), new XElement(Xs + "simpleType", restriction))));
            }
            return new XDocument(new XDeclaration("1.0", "utf-8", null), schema);
        }

        private static XElement Attribute(string name, Type type, HashSet<Type> enums, string doc)
        {
            Type t = AxmlBinder.Plain(type);
            string xsType = "xs:string";
            if (t.FullName == "System.Boolean") xsType = "boolean-or-markup";
            else if (t.IsEnum && !AxmlBinder.HasAttribute(t, "FlagsAttribute")) { enums.Add(t); xsType = "enum-" + t.FullName.Replace('+', '.'); }
            return new XElement(Xs + "attribute", new XAttribute("name", name), new XAttribute("type", xsType), Doc(doc));
        }

        private static XElement Doc(string text)
        {
            return new XElement(Xs + "annotation", new XElement(Xs + "documentation", text));
        }
    }
}
