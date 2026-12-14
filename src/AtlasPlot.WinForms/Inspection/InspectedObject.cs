using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Reflection;

namespace AtlasPlot.WinForms.Inspection
{
    /// <summary>
    /// What a <see cref="System.Windows.Forms.PropertyGrid"/> shows of any object: every public property and field that
    /// can be read, with the converters and editors of <see cref="Adapters"/> (colors, fonts, line patterns, markers,
    /// colormaps, implementations of an interface, structs rebuilt from their parts). Nested objects expand.
    /// </summary>
    public sealed class InspectedObject : ICustomTypeDescriptor
    {
        /// <summary>Shows <paramref name="target"/>.</summary>
        public InspectedObject(object target)
        {
            if (target == null) throw new ArgumentNullException(nameof(target));
            Target = target;
        }

        /// <summary>The object shown.</summary>
        public object Target { get; private set; }

        #region ICustomTypeDescriptor

        /// <inheritdoc/>
        public PropertyDescriptorCollection GetProperties(Attribute[] attributes) { return Members.Describe(Target); }

        /// <inheritdoc/>
        public PropertyDescriptorCollection GetProperties() { return GetProperties(null); }

        /// <inheritdoc/>
        public object GetPropertyOwner(PropertyDescriptor pd) { return Target; }

        /// <inheritdoc/>
        public AttributeCollection GetAttributes() { return AttributeCollection.Empty; }

        /// <inheritdoc/>
        public string GetClassName() { return Target.GetType().FullName; }

        /// <inheritdoc/>
        public string GetComponentName() { return Target.GetType().Name; }

        /// <inheritdoc/>
        public TypeConverter GetConverter() { return new TypeConverter(); }

        /// <inheritdoc/>
        public EventDescriptor GetDefaultEvent() { return null; }

        /// <inheritdoc/>
        public PropertyDescriptor GetDefaultProperty() { return null; }

        /// <inheritdoc/>
        public object GetEditor(Type editorBaseType) { return null; }

        /// <inheritdoc/>
        public EventDescriptorCollection GetEvents(Attribute[] attributes) { return EventDescriptorCollection.Empty; }

        /// <inheritdoc/>
        public EventDescriptorCollection GetEvents() { return EventDescriptorCollection.Empty; }

        #endregion
    }

    /// <summary>Raised when an editor changes an object in place (a font dialog), which the grid does not see.</summary>
    public static class InspectorChanges
    {
        /// <summary>Something shown in an inspector changed.</summary>
        public static event EventHandler Changed;

        internal static void Raise(object sender)
        {
            EventHandler handler = Changed;
            if (handler != null) handler(sender, EventArgs.Empty);
        }
    }

    /// <summary>The members an inspector shows, and which ones it leaves out.</summary>
    internal static class Members
    {
        // machinery, back references and cycles: not properties a user sets
        private static readonly HashSet<string> SkipNames = new HashSet<string>
        {
            "Parent", "Figure", "Sync", "SyncRoot", "RenderManager", "LastRender", "LastRenderPixelRect", "Benchmark",
            "PlotControl", "Input", "Host", "Owner", "Plottable", "Typeface", "Font", "Image", "Tag",
        };

        private static readonly Dictionary<Type, MemberInfo[]> cache = new Dictionary<Type, MemberInfo[]>();

        public static bool Skipped(string name, Type type)
        {
            if (SkipNames.Contains(name)) return true;
            if (typeof(Delegate).IsAssignableFrom(type)) return true;
            string ns = type.Namespace ?? "";
            return ns.StartsWith("SkiaSharp") && !type.IsEnum;   // native Skia objects: not editable here
        }

        public static MemberInfo[] Of(Type type)
        {
            MemberInfo[] members;
            lock (cache)
                if (cache.TryGetValue(type, out members)) return members;
            var list = new List<MemberInfo>();
            foreach (PropertyInfo p in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                if (p.GetIndexParameters().Length > 0 || p.GetGetMethod() == null) continue;
                if (p.IsDefined(typeof(ObsoleteAttribute), true) || Skipped(p.Name, p.PropertyType)) continue;
                if (list.Any(m => m.Name == p.Name)) continue;   // a `new` property hides the base one
                list.Add(p);
            }
            foreach (FieldInfo f in type.GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                if (f.IsDefined(typeof(ObsoleteAttribute), true) || Skipped(f.Name, f.FieldType)) continue;
                list.Add(f);
            }
            members = list.OrderBy(m => m.Name, StringComparer.OrdinalIgnoreCase).ToArray();
            lock (cache) cache[type] = members;
            return members;
        }

        public static PropertyDescriptorCollection Describe(object target)
        {
            if (target == null) return PropertyDescriptorCollection.Empty;
            var list = new List<PropertyDescriptor>();
            foreach (MemberInfo m in Of(target.GetType())) list.Add(new MemberDescriptor(m));
            return new PropertyDescriptorCollection(list.ToArray(), true);
        }

        public static Type TypeOf(MemberInfo member)
        {
            var p = member as PropertyInfo;
            return p != null ? p.PropertyType : ((FieldInfo)member).FieldType;
        }

        public static bool CanWrite(MemberInfo member)
        {
            var p = member as PropertyInfo;
            if (p != null) return p.GetSetMethod() != null;
            var f = (FieldInfo)member;
            return !f.IsInitOnly && !f.IsLiteral;
        }

        public static object Get(MemberInfo member, object target)
        {
            var p = member as PropertyInfo;
            return p != null ? p.GetValue(target, null) : ((FieldInfo)member).GetValue(target);
        }

        public static void Set(MemberInfo member, object target, object value)
        {
            var p = member as PropertyInfo;
            if (p != null) p.SetValue(target, value, null);
            else ((FieldInfo)member).SetValue(target, value);
        }

        /// <summary>A short text for an object: its label (legend text, title, label, name) and type.</summary>
        public static string Describe(object value, string fallback)
        {
            if (value == null) return fallback;
            string type = value.GetType().Name;
            foreach (string name in new[] { "LegendText", "Label", "Title", "Text", "Name" })
            {
                PropertyInfo p = value.GetType().GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
                if (p == null || p.PropertyType != typeof(string) || p.GetIndexParameters().Length > 0) continue;
                string text;
                try { text = p.GetValue(value, null) as string; }
                catch (Exception) { continue; }
                if (!string.IsNullOrWhiteSpace(text))
                {
                    text = text.Replace('\n', ' ');
                    if (text.Length > 40) text = text.Substring(0, 40) + "…";
                    return type + " \"" + text + "\"";
                }
            }
            return type;
        }

        public static bool IsCollection(Type type)
        {
            return type != typeof(string) && typeof(IEnumerable).IsAssignableFrom(type);
        }
    }

    /// <summary>A property or field of the object shown, with the adapter its type calls for.</summary>
    internal sealed class MemberDescriptor : PropertyDescriptor
    {
        private readonly MemberInfo member;
        private readonly Type type;
        private TypeConverter converter;

        public MemberDescriptor(MemberInfo member) : base(member.Name, null)
        {
            this.member = member;
            type = Members.TypeOf(member);
        }

        public override Type ComponentType { get { return member.DeclaringType; } }
        public override Type PropertyType { get { return type; } }
        public override string Category { get { return member.DeclaringType.Name; } }
        public override string Description { get { return type.Name + (member is FieldInfo ? " field" : "") + " of " + member.DeclaringType.FullName; } }

        // a property without a setter that holds an object can still be edited inside (it expands)
        public override bool IsReadOnly { get { return !Members.CanWrite(member); } }

        public override TypeConverter Converter
        {
            get { return converter ?? (converter = Adapters.ConverterFor(type, member.Name)); }
        }

        public override object GetEditor(Type editorBaseType)
        {
            return Adapters.EditorFor(type, member.Name) ?? base.GetEditor(editorBaseType);
        }

        public override object GetValue(object component)
        {
            try { return Members.Get(member, component); }
            catch (Exception) { return null; }   // a getter that throws in this state: shown empty
        }

        public override void SetValue(object component, object value)
        {
            try { Members.Set(member, component, value); }
            catch (TargetInvocationException ex) { throw ex.InnerException ?? ex; }
            OnValueChanged(component, EventArgs.Empty);
            InspectorChanges.Raise(component);
        }

        public override bool CanResetValue(object component) { return false; }
        public override void ResetValue(object component) { }
        public override bool ShouldSerializeValue(object component) { return false; }
    }
}
