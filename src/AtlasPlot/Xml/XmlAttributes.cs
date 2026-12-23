using System;

[assembly: AtlasPlot.Xml.XmlnsDefinition(AtlasPlot.Xml.AxmlLoader.Namespace, "AtlasPlot")]
[assembly: AtlasPlot.Xml.XmlnsDefinition(AtlasPlot.Xml.AxmlLoader.Namespace, "AtlasPlot.Controls")]
[assembly: AtlasPlot.Xml.XmlnsDefinition(AtlasPlot.Xml.AxmlLoader.Namespace, "AtlasPlot.Layout")]
[assembly: AtlasPlot.Xml.XmlnsDefinition(AtlasPlot.Xml.AxmlLoader.Namespace, "AtlasPlot.Overlays")]

namespace AtlasPlot.Xml
{
    /// <summary>
    /// Maps an XML namespace to a namespace of this assembly, as Avalonia's: the elements of a page in that XML namespace
    /// are the types of the CLR namespace. Several CLR namespaces can share one XML namespace.
    /// </summary>
    [AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true)]
    public sealed class XmlnsDefinitionAttribute : Attribute
    {
        /// <summary>Maps <paramref name="xmlNamespace"/> to <paramref name="clrNamespace"/>.</summary>
        public XmlnsDefinitionAttribute(string xmlNamespace, string clrNamespace)
        {
            XmlNamespace = xmlNamespace;
            ClrNamespace = clrNamespace;
        }

        /// <summary>The XML namespace, a URI.</summary>
        public string XmlNamespace { get; private set; }

        /// <summary>The CLR namespace of the types.</summary>
        public string ClrNamespace { get; private set; }
    }

    /// <summary>
    /// Marks the property that takes what is written inside an element of a page, as Avalonia's: the children of a panel,
    /// the text of a button, the items of a menu.
    /// </summary>
    [AttributeUsage(AttributeTargets.Property)]
    public sealed class ContentAttribute : Attribute
    {
    }

    /// <summary>
    /// Marks a public static method that reads a value of its return type from the text of an attribute, for a type that
    /// has no <c>Parse(string)</c> of its own (a color of ScottPlot, say). Its only parameter is the text.
    /// </summary>
    [AttributeUsage(AttributeTargets.Method)]
    public sealed class ValueParserAttribute : Attribute
    {
    }
}
