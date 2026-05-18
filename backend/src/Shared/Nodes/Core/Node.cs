using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using AdventureGraph.Shared.Models.Common;
using AdventureGraph.Shared.Models.Graph;
namespace AdventureGraph.Shared.Nodes.Core
{
    public abstract class Node
    {
        public string Id { get; set; }
        public string Type => GetType().Name;
        public double X { get; set; }
        public double Y { get; set; }

        /// <summary>Graph Execution Runtime: the execution context for this node</summary>
        public GraphExecutionContext Context { get; set; }

        /// <summary>Graph Execution Runtime: the graph data entity for this node</summary>
        public GraphNodeEntity Entity { get; set; }

        /// <summary>
        /// Dynamic ports: computed at graph load time based on this node's properties
        /// and the types of connected nodes. Called after edges are wired and properties
        /// are applied. Override to declare ports that depend on connection context.
        /// Keys are port names, values are the Type of the connected node on the other
        /// end (input connections map to upstream node types, output connections map
        /// to downstream node types).
        /// </summary>
        public virtual IEnumerable<PortData> GetDynamicPorts(Dictionary<string, Type> connectionTypeMapping)
        {
            return Enumerable.Empty<PortData>();
        }

        /// <summary>
        /// Called by GraphExecutor after properties are applied and before edges are wired.
        /// Subclasses can override this to pre-populate dynamic connections (e.g., by calling
        /// GetConnection&lt;T&gt;(name: "...") for each dynamic port) so that the executor can
        /// find them during edge wiring.
        /// </summary>
        public virtual void PrepareDynamicConnections() { }

        /// <summary>
        /// Default title for this node type. Used as the node's title when first created
        /// and displayed in the "Create Node" list in the graph editor.
        /// </summary>
        public abstract string DefaultTitle { get; }

        private List<PortInfo> _ports;
        public List<PortInfo> Ports
        {
            get
            {
                if (_ports == null)
                    _ports = DiscoverPorts();
                return _ports;
            }
        }

        private List<Models.Graph.PropertyAttribute> _propertyAttributes;
        public List<Models.Graph.PropertyAttribute> PropertyAttributes
        {
            get
            {
                if (_propertyAttributes == null)
                    _propertyAttributes = DiscoverPropertyAttributes();
                return _propertyAttributes;
            }
        }

        private readonly Dictionary<string, object> _connections = new Dictionary<string, object>();
        private readonly Dictionary<string, object> _properties = new Dictionary<string, object>();

        /// <summary>
        /// Graph Execution Runtime:
        /// Gets the value of the specified output port on this node.
        /// </summary>
        public object GetValue(string portName)
        {
            Console.WriteLine($"[Node.GetValue] {GetType().Name}({Entity?.Id}).GetValue({portName}) calling abstract GetValue(Context, {portName}, 0)");
            var result = GetValue(Context, portName, 0);
            Console.WriteLine($"[Node.GetValue] {GetType().Name}({Entity?.Id}).GetValue({portName}) => {result} (type={result?.GetType().FullName ?? "null"})");
            return result;
        }

        /// <summary>
        /// Graph Execution Runtime:
        /// Resolves the value of the specified output port. Subclasses must implement
        /// this to return the appropriate port value.
        /// portIndex is used for array ports (Connections&lt;T&gt; with [Outs] attribute)
        /// to select which downstream connection's output to read.
        /// </summary>

        public abstract object GetValue(GraphExecutionContext context, string portName, int portIndex);

        /// <summary>
        /// Default reflection-based port value resolution. Subclasses may call this
        /// from within their GetValue override. Handles both Connection&lt;T&gt; and
        /// Connections&lt;T&gt; ports, using portIndex to select specific items from
        /// Connections&lt;T&gt;.
        /// </summary>
        protected object GetDefaultPortValue(string portName, int portIndex)
        {
            var nodeType = GetType();

            // Try property — prefer most derived (DeclaredOnly) to avoid ambiguity with base class members
            var prop = nodeType.GetProperty(portName, BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                    ?? nodeType.GetProperty(portName, BindingFlags.Public | BindingFlags.Instance);
            if (prop != null)
            {
                var val = prop.GetValue(this);
                if (val != null)
                {
                    var valType = val.GetType();
                    if (valType.IsGenericType)
                    {
                        var genericDef = valType.GetGenericTypeDefinition();
                        if (genericDef == typeof(Connection<>))
                        {
                            // Read the underlying _value field directly to avoid triggering Value getter recursion
                            var valueField = valType.GetField("_value", BindingFlags.Instance | BindingFlags.NonPublic);
                            return valueField?.GetValue(val);
                        }
                        if (genericDef == typeof(Connections<>))
                        {
                            var itemsProp = valType.GetProperty("Items");
                            if (itemsProp?.GetValue(val) is System.Collections.IList items && items.Count > portIndex)
                            {
                                var item = items[portIndex];
                                var itemType = item.GetType();
                                // Read _value field directly to avoid recursion
                                var valueField = itemType.GetField("_value", BindingFlags.Instance | BindingFlags.NonPublic);
                                return valueField?.GetValue(item);
                            }
                            return null;
                        }
                    }
                }
                return val;
            }

            // Try field
            var field = nodeType.GetField(portName, BindingFlags.Public | BindingFlags.Instance);
            if (field != null)
            {
                var val = field.GetValue(this);
                if (val != null)
                {
                    var valType = val.GetType();
                    if (valType.IsGenericType)
                    {
                        var genericDef = valType.GetGenericTypeDefinition();
                        if (genericDef == typeof(Connection<>))
                        {
                            var valueField = valType.GetField("_value", BindingFlags.Instance | BindingFlags.NonPublic);
                            return valueField?.GetValue(val);
                        }
                        if (genericDef == typeof(Connections<>))
                        {
                            var itemsProp = valType.GetProperty("Items");
                            if (itemsProp?.GetValue(val) is System.Collections.IList items && items.Count > portIndex)
                            {
                                var item = items[portIndex];
                                var itemType = item.GetType();
                                var valueField = itemType.GetField("_value", BindingFlags.Instance | BindingFlags.NonPublic);
                                return valueField?.GetValue(item);
                            }
                            return null;
                        }
                    }
                }
                return val;
            }

            return null;
        }

        private string NodeLabel()
        {
            var title = DefaultTitle ?? Type;
            var id = Entity?.Id ?? Id;
            return string.IsNullOrEmpty(id) ? title : $"{title}({id})";
        }


        /// <summary>
        /// Graph Execution Runtime:
        /// Gets or creates a Connection&lt;T&gt; for the caller member (port).
        /// Use with [In]/[Out] attributes.
        /// </summary>
        protected Connection<T> GetConnection<T>([CallerMemberName] string name = null)
        {
            if (name == null) throw new ArgumentNullException(nameof(name));
            if (!_connections.TryGetValue(name, out var conn))
            {
                conn = new Connection<T> { Owner = this, Name = name };
                _connections[name] = conn;
            }
            return (Connection<T>)conn;
        }

        /// <summary>
        /// Graph Execution Runtime:
        /// Looks up a port connection from the internal connections dictionary. Used by GraphExecutor
        /// to find dynamically-created ports (populated via GetConnection&lt;T&gt;(name:) in
        /// PrepareDynamicConnections).
        /// </summary>
        internal bool TryGetPortConnection(string portName, out object connection)
        {
            return _connections.TryGetValue(portName, out connection);
        }

        /// <summary>
        /// Graph Execution Runtime:
        /// Gets or creates a Connections&lt;T&gt; for the caller member (port array).
        /// Use with [Ins]/[Outs] attributes.
        /// </summary>
        protected Connections<T> GetConnections<T>([CallerMemberName] string name = null)
        {
            if (name == null) throw new ArgumentNullException(nameof(name));
            if (!_connections.TryGetValue(name, out var conn))
            {
                conn = new Connections<T> { Owner = this, Name = name, Items = new List<Connection<T>>() };
                _connections[name] = conn;
            }
            return (Connections<T>)conn;
        }

        /// <summary>
        /// Graph Execution Runtime:
        /// Gets or creates a Property&lt;T&gt; for the caller member (property).
        /// Use with [Property] attribute.
        /// </summary>
        protected Property<T> GetProperty<T>([CallerMemberName] string name = null)
        {
            if (name == null) throw new ArgumentNullException(nameof(name));
            if (!_properties.TryGetValue(name, out var prop))
            {
                prop = new Property<T> { Owner = this, Name = name };
                _properties[name] = prop;
            }
            return (Property<T>)prop;
        }

        private static string GetTypeName(Type t)
        {
            if (t.IsGenericType)
            {
                var genericDef = t.GetGenericTypeDefinition();
                if (genericDef == typeof(Nullable<>))
                    return GetTypeName(t.GetGenericArguments()[0]) + "?";
                var name = genericDef.Name;
                var backtickIdx = name.IndexOf('`');
                if (backtickIdx > 0) name = name.Substring(0, backtickIdx);
                var args = string.Join(",", t.GetGenericArguments().Select(GetTypeName));
                return $"{name}<{args}>";
            }
            if (t.IsArray)
                return $"{GetTypeName(t.GetElementType())}[]";
            return t.Name;
        }

        private static bool IsEnumerableString(Type t)
        {
            if (t == typeof(string)) return false;
            if (t.IsArray && t.GetElementType() == typeof(string)) return true;
            if (t.IsGenericType)
            {
                var genericDef = t.GetGenericTypeDefinition();
                if (genericDef == typeof(IEnumerable<string>) ||
                    genericDef == typeof(List<string>) ||
                    genericDef == typeof(ICollection<string>) ||
                    genericDef == typeof(IList<string>))
                    return true;
            }
            if (t.GetInterfaces().Any(i => i.IsGenericType &&
                i.GetGenericTypeDefinition() == typeof(IEnumerable<>) &&
                i.GetGenericArguments()[0] == typeof(string)))
                return true;
            return false;
        }

        private static bool IsGenericList(Type t)
        {
            if (t == typeof(string)) return false;
            if (t.IsArray) return t.GetElementType() != typeof(string);
            if (t.IsGenericType)
            {
                var genericDef = t.GetGenericTypeDefinition();
                if (genericDef == typeof(List<>) ||
                    genericDef == typeof(IList<>) ||
                    genericDef == typeof(ICollection<>) ||
                    genericDef == typeof(IEnumerable<>))
                    return true;
            }
            if (t.GetInterfaces().Any(i => i.IsGenericType &&
                i.GetGenericTypeDefinition() == typeof(IEnumerable<>) &&
                i.GetGenericArguments()[0] != typeof(string)))
                return true;
            return false;
        }

        private static List<string> GetBaseTypes(Type t)
        {
            var result = new List<string>();
            if (t == null) return result;

            // Unwrap nullable
            if (t.IsGenericType && t.GetGenericTypeDefinition() == typeof(Nullable<>))
                t = t.GetGenericArguments()[0];

            // For arrays, get element type
            if (t.IsArray)
                t = t.GetElementType();

            // Unwrap Connection<T>, Connections<T> and Property<T>
            if (t.IsGenericType)
            {
                var genericDef = t.GetGenericTypeDefinition();
                if (genericDef == typeof(Connection<>) || genericDef == typeof(Connections<>) || genericDef == typeof(Property<>))
                    t = t.GetGenericArguments()[0];
            }

            // Add base class chain
            var baseType = t.BaseType;
            while (baseType != null)
            {
                result.Add(GetTypeName(baseType));
                if (baseType == typeof(object)) break;
                baseType = baseType.BaseType;
            }

            // Add interfaces
            foreach (var iface in t.GetInterfaces())
            {
                result.Add(GetTypeName(iface));
            }

            return result;
        }

        private static void AddPort(List<PortInfo> ports, MemberInfo member, string displayName, string direction, bool isArray)
        {
            Type memberType = null;
            if (member is PropertyInfo pi) memberType = pi.PropertyType;
            else if (member is FieldInfo fi) memberType = fi.FieldType;

            // Unwrap Connection<T> or Connections<T> to get the actual port type
            var actualType = memberType;
            if (memberType != null && memberType.IsGenericType)
            {
                var genericDef = memberType.GetGenericTypeDefinition();
                if (genericDef == typeof(Connection<>) || genericDef == typeof(Connections<>))
                {
                    actualType = memberType.GetGenericArguments()[0];
                }
            }

            ports.Add(new PortInfo
            {
                Name = member.Name,
                DisplayName = displayName ?? member.Name,
                Type = direction,
                IsArray = isArray,
                PortType = actualType != null ? GetTypeName(actualType) : "object",
                BaseTypes = actualType != null ? GetBaseTypes(actualType) : new List<string>(),
                ClrType = actualType ?? typeof(object)
            });
        }

        private List<PortInfo> DiscoverPorts()
        {
            var ports = new List<PortInfo>();
            var type = GetType();

            foreach (var prop in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                if (prop.GetCustomAttribute<InAttribute>() != null)
                    AddPort(ports, prop, prop.GetCustomAttribute<InAttribute>().DisplayName, "in", false);

                foreach (var attr in prop.GetCustomAttributes<InsAttribute>())
                    AddPort(ports, prop, attr.DisplayName, "in", true);

                if (prop.GetCustomAttribute<OutAttribute>() != null)
                    AddPort(ports, prop, prop.GetCustomAttribute<OutAttribute>().DisplayName, "out", false);

                foreach (var attr in prop.GetCustomAttributes<OutsAttribute>())
                    AddPort(ports, prop, attr.DisplayName, "out", true);
            }

            foreach (var field in type.GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                if (field.GetCustomAttribute<InAttribute>() != null)
                    AddPort(ports, field, field.GetCustomAttribute<InAttribute>().DisplayName, "in", false);

                foreach (var attr in field.GetCustomAttributes<InsAttribute>())
                    AddPort(ports, field, attr.DisplayName, "in", true);

                if (field.GetCustomAttribute<OutAttribute>() != null)
                    AddPort(ports, field, field.GetCustomAttribute<OutAttribute>().DisplayName, "out", false);

                foreach (var attr in field.GetCustomAttributes<OutsAttribute>())
                    AddPort(ports, field, attr.DisplayName, "out", true);
            }

            return ports;
        }

        private List<Models.Graph.PropertyAttribute> DiscoverPropertyAttributes()
        {
            var attrs = new List<Models.Graph.PropertyAttribute>();
            var type = GetType();

            foreach (var prop in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                var attr = prop.GetCustomAttribute<PropertyAttribute>();
                if (attr != null)
                {
                    var propType = prop.PropertyType;
                    // Unwrap Property<T> to get the actual type
                    if (propType.IsGenericType && propType.GetGenericTypeDefinition() == typeof(Property<>))
                    {
                        propType = propType.GetGenericArguments()[0];
                    }

                    var isEnum = propType.IsEnum;
                    var isEnumerableStr = IsEnumerableString(propType);
                    var defaultValue = GetPropertyDefaultValue(prop);
                    List<string> enumValues = null;
                    if (isEnum)
                        enumValues = Enum.GetNames(propType).ToList();
                    else if (isEnumerableStr && defaultValue is System.Collections.Generic.IEnumerable<string> strEnum)
                        enumValues = strEnum.ToList();
                    attrs.Add(new Models.Graph.PropertyAttribute
                    {
                        Name = prop.Name,
                        DisplayName = attr.DisplayName ?? prop.Name,
                        Type = GetTypeName(propType),
                        DefaultValue = defaultValue,
                        IsEnum = isEnum,
                        EnumValues = enumValues,
                        IsEnumerableString = isEnumerableStr,
                        BaseTypes = GetBaseTypes(propType),
                        Fields = DiscoverFields(propType)
                    });
                }
            }

            foreach (var field in type.GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                var attr = field.GetCustomAttribute<PropertyAttribute>();
                if (attr != null)
                {
                    var fieldType = field.FieldType;
                    // Unwrap Property<T> to get the actual type
                    if (fieldType.IsGenericType && fieldType.GetGenericTypeDefinition() == typeof(Property<>))
                    {
                        fieldType = fieldType.GetGenericArguments()[0];
                    }

                    var isEnum = fieldType.IsEnum;
                    var isEnumerableStr = IsEnumerableString(fieldType);
                    var defaultValue = GetFieldDefaultValue(field);
                    List<string> enumValues = null;
                    if (isEnum)
                        enumValues = Enum.GetNames(fieldType).ToList();
                    else if (isEnumerableStr && defaultValue is System.Collections.Generic.IEnumerable<string> strEnum)
                        enumValues = strEnum.ToList();
                    attrs.Add(new Models.Graph.PropertyAttribute
                    {
                        Name = field.Name,
                        DisplayName = attr.DisplayName ?? field.Name,
                        Type = GetTypeName(fieldType),
                        DefaultValue = defaultValue,
                        IsEnum = isEnum,
                        EnumValues = enumValues,
                        IsEnumerableString = isEnumerableStr,
                        BaseTypes = GetBaseTypes(fieldType),
                        Fields = DiscoverFields(fieldType)
                    });
                }
            }

            return attrs;
        }

        private object GetPropertyDefaultValue(PropertyInfo prop)
        {
            // For Property<T>, try to create default instance
            if (prop.PropertyType.IsGenericType && prop.PropertyType.GetGenericTypeDefinition() == typeof(Property<>))
            {
                var t = prop.PropertyType.GetGenericArguments()[0];
                if (t.IsValueType)
                {
                    var defaultVal = Activator.CreateInstance(t);
                    if (t.IsEnum)
                        return defaultVal.ToString();
                    return defaultVal;
                }
                return GetDefaultValue(t);
            }
            // For backward compatibility, try get from existing instance
            try
            {
                var instance = Activator.CreateInstance(GetType());
                return prop.GetValue(instance);
            }
            catch
            {
                if (prop.PropertyType.IsValueType)
                {
                    var defaultVal = Activator.CreateInstance(prop.PropertyType);
                    if (prop.PropertyType.IsEnum)
                        return defaultVal.ToString();
                    return defaultVal;
                }
                return null;
            }
        }

        private object GetFieldDefaultValue(FieldInfo field)
        {
            if (field.FieldType.IsGenericType && field.FieldType.GetGenericTypeDefinition() == typeof(Property<>))
            {
                var t = field.FieldType.GetGenericArguments()[0];
                if (t.IsValueType)
                {
                    var defaultVal = Activator.CreateInstance(t);
                    if (t.IsEnum)
                        return defaultVal.ToString();
                    return defaultVal;
                }
                return GetDefaultValue(t);
            }
            try
            {
                var instance = Activator.CreateInstance(GetType());
                return field.GetValue(instance);
            }
            catch
            {
                if (field.FieldType.IsValueType)
                {
                    var defaultVal = Activator.CreateInstance(field.FieldType);
                    if (field.FieldType.IsEnum)
                        return defaultVal.ToString();
                    return defaultVal;
                }
                return null;
            }
        }

        private static readonly HashSet<string> _drawerTargetTypeNames = new HashSet<string>();
        private static bool _drawerTypesScanned = false;

        private static void EnsureDrawerTypesScanned()
        {
            if (_drawerTypesScanned) return;
            _drawerTypesScanned = true;

            var drawerBase = typeof(PropertyDrawer);
            var assembly = typeof(Node).Assembly;

            IEnumerable<System.Type> types;
            try
            {
                types = assembly.GetExportedTypes();
            }
            catch
            {
                return;
            }

            foreach (var type in types)
            {
                if (type.IsAbstract || !drawerBase.IsAssignableFrom(type)) continue;
                var attrs = type.GetCustomAttributes<CustomPropertyDrawerAttribute>();
                foreach (var attr in attrs)
                {
                    if (attr.TargetType != null)
                        _drawerTargetTypeNames.Add(attr.TargetType.FullName);
                }
            }
        }

        private static bool IsSimpleType(Type t)
        {
            if (t == null) return true;
            // Nullable<T> → check T
            if (t.IsGenericType && t.GetGenericTypeDefinition() == typeof(Nullable<>))
                return IsSimpleType(t.GetGenericArguments()[0]);
            // Primitives
            if (t.IsPrimitive || t == typeof(string) || t == typeof(decimal)
                || t == typeof(DateTime) || t == typeof(DateTimeOffset)
                || t == typeof(TimeSpan) || t == typeof(Guid))
                return true;
            // Enums
            if (t.IsEnum) return true;
            // Types with a dedicated [CustomPropertyDrawer] have custom frontend editors
            EnsureDrawerTypesScanned();
            if (_drawerTargetTypeNames.Contains(t.FullName)) return true;
            // Collections (handled by ListEditor)
            if (IsGenericList(t)) return true;
            return false;
        }

        private static List<Models.Graph.NestedField> DiscoverFields(Type t, int depth = 0)
        {
            if (depth > 3) return null;
            if (IsSimpleType(t)) return null;

            var fields = new List<Models.Graph.NestedField>();
            var members = t.GetMembers(BindingFlags.Public | BindingFlags.Instance)
                .Where(m => m is FieldInfo || m is PropertyInfo)
                .ToList();

            foreach (var member in members)
            {
                Type memberType = null;
                if (member is FieldInfo fi)
                {
                    if (!fi.IsPublic || fi.IsStatic || fi.IsInitOnly) continue;
                    memberType = fi.FieldType;
                }
                else if (member is PropertyInfo pi)
                {
                    if (pi.GetMethod == null || !pi.GetMethod.IsPublic || pi.GetMethod.IsStatic) continue;
                    if (!pi.CanWrite) continue; // skip read-only properties
                    memberType = pi.PropertyType;
                }
                else continue;

                // Unwrap Property<T>
                if (memberType.IsGenericType && memberType.GetGenericTypeDefinition() == typeof(Property<>))
                    memberType = memberType.GetGenericArguments()[0];

                if (memberType == null) continue;

                var isEnum = memberType.IsEnum;
                var isEnumerableStr = IsEnumerableString(memberType);
                List<string> enumValues = null;
                if (isEnum)
                    enumValues = Enum.GetNames(memberType).ToList();

                fields.Add(new Models.Graph.NestedField
                {
                    Name = member.Name,
                    DisplayName = member.Name,
                    Type = GetTypeName(memberType),
                    DefaultValue = GetDefaultValue(memberType),
                    IsEnum = isEnum,
                    EnumValues = enumValues,
                    IsEnumerableString = isEnumerableStr,
                    Fields = DiscoverFields(memberType, depth + 1)
                });
            }

            return fields.Count > 0 ? fields : null;
        }

        private static object GetDefaultValue(Type t)
        {
            if (t == null) return null;
            if (t.IsGenericType && t.GetGenericTypeDefinition() == typeof(Nullable<>))
                return null;
            if (t.IsEnum)
                return Enum.GetNames(t)[0];
            if (t == typeof(string)) return "";
            if (t == typeof(bool)) return false;
            if (t == typeof(int) || t == typeof(short) || t == typeof(byte) || t == typeof(long)
                || t == typeof(uint) || t == typeof(ushort) || t == typeof(ulong) || t == typeof(sbyte))
                return 0;
            if (t == typeof(float) || t == typeof(double) || t == typeof(decimal))
                return 0;
            if (t == typeof(DateTime) || t == typeof(DateTimeOffset)) return DateTime.Now;
            if (t == typeof(TimeSpan)) return TimeSpan.Zero;
            if (t == typeof(Guid)) return Guid.Empty.ToString();
            if (IsGenericList(t)) return new List<object>();
            if (t == typeof(Path)) return "";
            if (t == typeof(FieldPath)) return new FieldPath();

            // Complex type: build default object with all fields
            if (!IsSimpleType(t))
            {
                try
                {
                    var instance = Activator.CreateInstance(t);
                    var subFields = DiscoverFields(t, 0);
                    if (subFields != null)
                    {
                        foreach (var sf in subFields)
                        {
                            var member = t.GetMember(sf.Name, BindingFlags.Public | BindingFlags.Instance)
                                .FirstOrDefault();
                            if (member is FieldInfo fi)
                            {
                                var def = GetDefaultValue(fi.FieldType);
                                if (def != null) fi.SetValue(instance, def);
                            }
                            else if (member is PropertyInfo pi && pi.CanWrite)
                            {
                                var def = GetDefaultValue(pi.PropertyType);
                                if (def != null) pi.SetValue(instance, def);
                            }
                        }
                    }
                    return instance;
                }
                catch { return null; }
            }

            return null;
        }
    }

}
