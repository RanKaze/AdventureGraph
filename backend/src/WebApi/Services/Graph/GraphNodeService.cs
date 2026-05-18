using System.Text.Json;
using AdventureGraph.Shared;
using AdventureGraph.Shared.Models.Graph;
using AdventureGraph.Shared.Nodes;
using AdventureGraph.Shared.Nodes.Core;
using PropertyAttr = AdventureGraph.Shared.Models.Graph.PropertyAttribute;

namespace WebApi.Services.Graph
{
    public class GraphNodeService
    {
        private readonly string _graphsDir;
        private static readonly Dictionary<string, Type> _nodeTypes = new();
        private static readonly Dictionary<string, List<PortInfo>> _nodeTypePorts = new();
        private static readonly Dictionary<string, List<PropertyAttr>> _nodeTypeAttributes = new();

        static GraphNodeService()
        {
            RegisterNodeTypes();
        }

        public GraphNodeService(string graphsDir)
        {
            _graphsDir = graphsDir;
            Directory.CreateDirectory(_graphsDir);
        }

        private string GraphPath(string name) =>
            Path.Combine(_graphsDir, $"{SanitizeFileName(name)}.json");

        private static string SanitizeFileName(string name)
        {
            var invalid = Path.GetInvalidFileNameChars();
            var chars = name.ToCharArray();
            for (int i = 0; i < chars.Length; i++)
            {
                if (Array.IndexOf(invalid, chars[i]) >= 0)
                    chars[i] = '_';
            }
            return new string(chars);
        }

        private static void RegisterNodeTypes()
        {
            var nodeBaseType = typeof(Node);
            var assembly = nodeBaseType.Assembly;
            foreach (var type in assembly.GetTypes())
            {
                if (type.IsAbstract) continue;
                if (nodeBaseType.IsAssignableFrom(type) && type != nodeBaseType)
                {
                    _nodeTypes[type.Name] = type;
                    var instance = (Node)Activator.CreateInstance(type);
                    _nodeTypePorts[type.Name] = instance.Ports;
                    _nodeTypeAttributes[type.Name] = instance.PropertyAttributes;
                }
            }
        }

        public static List<object> GetAvailableNodeTypes()
        {
            var result = new List<object>();
            foreach (var kv in _nodeTypePorts)
            {
                var instance = (Node)Activator.CreateInstance(_nodeTypes[kv.Key]);
                result.Add(new
                {
                    typeName = kv.Key,
                    displayName = instance.DefaultTitle,
                    ports = kv.Value.Select(p => new
                    {
                        p.Name,
                        p.DisplayName,
                        p.Type,
                        p.IsArray,
                        p.PortType,
                        p.BaseTypes
                    }).ToList(),
                    propertyAttributes = (_nodeTypeAttributes.TryGetValue(kv.Key, out var attrs)
                        ? attrs
                        : new List<PropertyAttr>())
                });
            }
            return result;
        }

        public static List<PortInfo> GetPortsForType(string typeName)
        {
            return _nodeTypePorts.TryGetValue(typeName, out var ports) ? ports : new List<PortInfo>();
        }

        public static List<PropertyAttr> GetAttributesForType(string typeName)
        {
            return _nodeTypeAttributes.TryGetValue(typeName, out var attrs) ? attrs : new List<PropertyAttr>();
        }

        public static Dictionary<string, List<string>> GetTypeCompatibilityMatrix()
        {
            // Collect all unique port types
            var allPortTypes = new Dictionary<string, Type>(StringComparer.OrdinalIgnoreCase);
            foreach (var ports in _nodeTypePorts.Values)
            {
                foreach (var port in ports)
                {
                    if (port.ClrType != null && !allPortTypes.ContainsKey(port.PortType))
                    {
                        allPortTypes[port.PortType] = port.ClrType;
                    }
                }
            }

            // Also collect property attribute types
            foreach (var attrs in _nodeTypeAttributes.Values)
            {
                foreach (var attr in attrs)
                {
                    // Try to resolve type from baseTypes or name
                    if (!string.IsNullOrEmpty(attr.Type) && !allPortTypes.ContainsKey(attr.Type))
                    {
                        var resolved = ResolveType(attr.Type, attr.BaseTypes);
                        if (resolved != null)
                        {
                            allPortTypes[attr.Type] = resolved;
                        }
                    }
                }
            }

            var result = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            foreach (var sourceKv in allPortTypes)
            {
                var compatible = new List<string>();
                foreach (var targetKv in allPortTypes)
                {
                    if (targetKv.Value.IsAssignableFrom(sourceKv.Value))
                    {
                        compatible.Add(targetKv.Key);
                    }
                }
                result[sourceKv.Key] = compatible;
            }
            return result;
        }

        public static Type ResolveType(string typeName)
        {
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                var type = assembly.GetTypes().FirstOrDefault(t => t.Name == typeName);
                if (type != null) return type;
            }
            return null;
        }

        private static Type ResolveType(string typeName, List<string> baseTypes)
        {
            return ResolveType(typeName);
        }

        public static List<FieldPathInfo> DiscoverFieldPaths(Type type, string prefix = "", int depth = 0)
        {
            var result = new List<FieldPathInfo>();
            if (type == null || depth > 3) return result;

            var members = type.GetMembers(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance)
                .Where(m => m is System.Reflection.FieldInfo || m is System.Reflection.PropertyInfo)
                .ToList();

            foreach (var member in members)
            {
                System.Type memberType = null;
                if (member is System.Reflection.FieldInfo fi)
                {
                    if (!fi.IsPublic || fi.IsStatic || fi.IsInitOnly) continue;
                    memberType = fi.FieldType;
                }
                else if (member is System.Reflection.PropertyInfo pi)
                {
                    if (pi.GetMethod == null || !pi.GetMethod.IsPublic || pi.GetMethod.IsStatic) continue;
                    memberType = pi.PropertyType;
                }
                else continue;

                if (memberType == null) continue;

                var path = string.IsNullOrEmpty(prefix) ? member.Name : $"{prefix}.{member.Name}";
                var typeName = memberType.Name;

                result.Add(new FieldPathInfo
                {
                    Path = path,
                    DisplayName = member.Name,
                    Type = typeName
                });

                // Recurse for complex types
                if (!IsSimpleTypeForDiscovery(memberType) && depth < 3)
                {
                    result.AddRange(DiscoverFieldPaths(memberType, path, depth + 1));
                }
            }

            return result;
        }

        private static bool IsSimpleTypeForDiscovery(System.Type t)
        {
            if (t == null) return true;
            if (t.IsGenericType && t.GetGenericTypeDefinition() == typeof(System.Nullable<>))
                return IsSimpleTypeForDiscovery(t.GetGenericArguments()[0]);
            if (t.IsPrimitive || t == typeof(string) || t == typeof(decimal)
                || t == typeof(System.DateTime) || t == typeof(System.DateTimeOffset)
                || t == typeof(System.TimeSpan) || t == typeof(System.Guid))
                return true;
            if (t.IsEnum) return true;
            return false;
        }

        public class FieldPathInfo
        {
            public string Path { get; set; }
            public string DisplayName { get; set; }
            public string Type { get; set; }
        }

        private GraphSetting? ReadGraph(string name)
        {
            var path = GraphPath(name);
            if (!File.Exists(path)) return null;
            var json = File.ReadAllText(path);
            return JsonHelper.Deserialize<GraphSetting>(json);
        }

        private void WriteGraph(string name, GraphSetting data)
        {
            var path = GraphPath(name);
            var json = JsonHelper.Serialize(data);
            File.WriteAllText(path, json);
        }

        public async Task<List<string>> ListGraphs()
        {
            var files = Directory.GetFiles(_graphsDir, "*.json");
            var names = files
                .Select(f => Path.GetFileNameWithoutExtension(f)!)
                .OrderBy(n => n)
                .ToList();
            return await Task.FromResult(names);
        }

        public async Task<GraphSetting?> GetGraph(string name)
        {
            var graph = await Task.FromResult(ReadGraph(name));
            if (graph != null)
            {
                // Recompute graph parameters to ensure Fields metadata is up-to-date
                graph.GraphParameters = BuildGraphParameters(graph.GraphNodes);
                SortGraphParameters(graph);
                ComputeDynamicPorts(graph);
            }
            return graph;
        }

        /// <summary>
        /// Returns all GraphParameters marked as interface parameters for the given graph.
        /// </summary>
        private static void ApplyNodeProperties(Node instance, GraphNodeEntity entity)
        {
            if (entity.Properties == null) return;
            var type = instance.GetType();
            var instanceName = $"{type.Name}({entity.Id})";

            foreach (var kvp in entity.Properties)
            {
                // Try Property<T> first
                var propMember = type.GetProperty(kvp.Key, System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.DeclaredOnly)
                              ?? type.GetProperty(kvp.Key, System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
                if (propMember != null && IsPropertyType(propMember.PropertyType))
                {
                    var propObj = propMember.GetValue(instance);
                    if (propObj != null)
                    {
                        var valueProp = propObj.GetType().GetProperty("Value");
                        if (valueProp != null)
                        {
                            var rawValue = kvp.Value;
                            Console.WriteLine($"[ApplyProps] {instanceName}.{kvp.Key}  raw={rawValue}  rawType={rawValue?.GetType().FullName}  targetType={valueProp.PropertyType.Name}  isEnum={valueProp.PropertyType.IsEnum}");
                            var converted = ConvertValue(kvp.Value, valueProp.PropertyType);
                            Console.WriteLine($"[ApplyProps] {instanceName}.{kvp.Key}  converted={converted}  convertedType={converted?.GetType().FullName}");
                            valueProp.SetValue(propObj, converted);
                        }
                    }
                    continue;
                }

                var fieldMember = type.GetField(kvp.Key, System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
                if (fieldMember != null && IsPropertyType(fieldMember.FieldType))
                {
                    var propObj = fieldMember.GetValue(instance);
                    if (propObj != null)
                    {
                        var valueProp = propObj.GetType().GetProperty("Value");
                        if (valueProp != null)
                        {
                            var rawValue = kvp.Value;
                            Console.WriteLine($"[ApplyProps] {instanceName}.{kvp.Key}  raw={rawValue}  rawType={rawValue?.GetType().FullName}  targetType={valueProp.PropertyType.Name}  isEnum={valueProp.PropertyType.IsEnum}");
                            var converted = ConvertValue(kvp.Value, valueProp.PropertyType);
                            Console.WriteLine($"[ApplyProps] {instanceName}.{kvp.Key}  converted={converted}  convertedType={converted?.GetType().FullName}");
                            valueProp.SetValue(propObj, converted);
                        }
                    }
                    continue;
                }

                // Fallback to plain property/field
                if (propMember != null && propMember.CanWrite)
                {
                    try
                    {
                        var value = ConvertValue(kvp.Value, propMember.PropertyType);
                        propMember.SetValue(instance, value);
                    }
                    catch { }
                }
                if (fieldMember != null)
                {
                    try
                    {
                        var value = ConvertValue(kvp.Value, fieldMember.FieldType);
                        fieldMember.SetValue(instance, value);
                    }
                    catch { }
                }
            }
        }

        private static bool IsPropertyType(System.Type t)
        {
            return t.IsGenericType && t.GetGenericTypeDefinition() == typeof(Property<>);
        }

        private static object ConvertValue(object value, System.Type targetType)
        {
            if (value == null) return null;
            if (targetType.IsInstanceOfType(value)) return value;
            if (value is System.Text.Json.JsonElement jsonEl)
            {
                if (targetType == typeof(string)) return jsonEl.GetString();
                if (targetType == typeof(int)) return jsonEl.GetInt32();
                if (targetType == typeof(bool)) return jsonEl.GetBoolean();
                if (targetType == typeof(double)) return jsonEl.GetDouble();
                if (targetType == typeof(long)) return jsonEl.GetInt64();
                if (targetType.IsEnum)
                {
                    Console.WriteLine($"[ConvertValue] JsonElement→Enum  targetType={targetType.Name}  valueKind={jsonEl.ValueKind}  rawText={jsonEl.GetRawText()}");
                    if (jsonEl.ValueKind == System.Text.Json.JsonValueKind.String)
                    {
                        var parsed = Enum.Parse(targetType, jsonEl.GetString()!, ignoreCase: true);
                        Console.WriteLine($"[ConvertValue] JsonElement→Enum  parsed '{jsonEl.GetString()}' → {parsed} ({parsed.GetType().Name})");
                        return parsed;
                    }
                    if (jsonEl.ValueKind == System.Text.Json.JsonValueKind.Number)
                    {
                        var parsed = Enum.ToObject(targetType, jsonEl.GetInt32());
                        Console.WriteLine($"[ConvertValue] JsonElement→Enum  parsed int {jsonEl.GetInt32()} → {parsed}");
                        return parsed;
                    }
                }
                try
                {
                    return System.Text.Json.JsonSerializer.Deserialize(jsonEl.GetRawText(), targetType, JsonHelper.Options);
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[ConvertValue] JsonSerializer.Deserialize failed: {ex.Message}");
                    return targetType.IsValueType ? Activator.CreateInstance(targetType) : null;
                }
            }
            if (targetType.IsEnum && value is string s)
            {
                var parsed = Enum.Parse(targetType, s, ignoreCase: true);
                Console.WriteLine($"[ConvertValue] string→Enum  parsed '{s}' → {parsed}");
                return parsed;
            }
            try
            {
                return System.Convert.ChangeType(value, targetType);
            }
            catch
            {
                return value;
            }
        }

        public async Task<GraphSetting> CreateGraph(string name)
        {
            var existing = ReadGraph(name);
            if (existing != null) return existing;

            var newData = new GraphSetting();
            var onExecuteAttrs = _nodeTypeAttributes.TryGetValue("OnExecuteNode", out var oeAttrs)
                ? oeAttrs
                : new List<PropertyAttr>();
            var onExecuteNode = new GraphNodeEntity
            {
                Id = "on_execute",
                Type = "OnExecuteNode",
                Title = "OnExecute",
                X = 100,
                Y = 80,
                Width = 160,
                Height = 60,
                Shape = "round",
                PropertyAttributes = onExecuteAttrs,
                Properties = new Dictionary<string, object>()
            };
            newData.GraphNodes["on_execute"] = onExecuteNode;

            WriteGraph(name, newData);
            return newData;
        }

        public async Task<bool> DeleteGraph(string name)
        {
            var path = GraphPath(name);
            if (!File.Exists(path)) return false;
            File.Delete(path);
            return await Task.FromResult(true);
        }

        public async Task<GraphSetting?> SaveGraph(string graphName, GraphSetting input)
        {
            var existing = ReadGraph(graphName);
            if (existing == null) return null;

            var data = new GraphSetting();

            foreach (var kv in input.GraphNodes)
            {
                var src = kv.Value;
                var attr = _nodeTypeAttributes.TryGetValue(src.Type, out var typeAttrs)
                    ? typeAttrs
                    : new List<PropertyAttr>();

                var node = new GraphNodeEntity
                {
                    Id = src.Id,
                    Type = src.Type,
                    Title = src.Title ?? src.Type,
                    X = src.X,
                    Y = src.Y,
                    Width = src.Width > 0 ? src.Width : 160,
                    Height = src.Height > 0 ? src.Height : 80,
                    Shape = string.IsNullOrEmpty(src.Shape) ? "round" : src.Shape,
                    PropertyAttributes = attr,
                    Properties = src.Properties ?? new Dictionary<string, object>()
                };
                data.GraphNodes[node.Id] = node;
            }

            data.GraphEdges = input.GraphEdges.Select(e => new GraphEdgeEntity
            {
                Id = e.Id ?? $"e_{Guid.NewGuid():N}".Substring(0, 10),
                OutputPortNodeId = e.OutputPortNodeId,
                OutputPortIndex = e.OutputPortIndex,
                InputPortNodeId = e.InputPortNodeId,
                InputPortIndex = e.InputPortIndex,
                SourceHandle = e.SourceHandle,
                TargetHandle = e.TargetHandle
            }).ToList();

            data.GraphParameters = BuildGraphParameters(data.GraphNodes);
            data.GraphParameterOrder = input.GraphParameterOrder ?? existing.GraphParameterOrder ?? new List<string>();
            SortGraphParameters(data);

            WriteGraph(graphName, data);
            ComputeDynamicPorts(data);
            return data;
        }

        public async Task<GraphSetting?> UpdateGraphNodeProperty(string graphName, string nodeId, string attrName, object value)
        {
            var data = ReadGraph(graphName);
            if (data == null) return null;
            if (!data.GraphNodes.TryGetValue(nodeId, out var node)) return null;

            if (node.Properties == null)
                node.Properties = new Dictionary<string, object>();

            node.Properties[attrName] = value;
            data.GraphParameters = BuildGraphParameters(data.GraphNodes);
            SortGraphParameters(data);
            WriteGraph(graphName, data);
            ComputeDynamicPorts(data);
            return await Task.FromResult(data);
        }

        /// <summary>
        /// Computes dynamic ports from the given graph state without persisting to disk.
        /// Used by the frontend for instant port updates after connection / property changes.
        /// Returns a map of nodeId → dynamicPorts list.
        /// </summary>
        public async Task<Dictionary<string, List<GraphPortData>>> ComputeDynamicPortsPreview(string graphName, GraphSetting input)
        {
            var data = new GraphSetting();

            foreach (var kv in input.GraphNodes)
            {
                var src = kv.Value;
                var attr = _nodeTypeAttributes.TryGetValue(src.Type, out var typeAttrs)
                    ? typeAttrs
                    : new List<PropertyAttr>();

                var node = new GraphNodeEntity
                {
                    Id = src.Id,
                    Type = src.Type,
                    Title = src.Title ?? src.Type,
                    X = src.X,
                    Y = src.Y,
                    Width = src.Width > 0 ? src.Width : 160,
                    Height = src.Height > 0 ? src.Height : 80,
                    Shape = string.IsNullOrEmpty(src.Shape) ? "round" : src.Shape,
                    PropertyAttributes = attr,
                    Properties = src.Properties ?? new Dictionary<string, object>()
                };

                if (src.Properties != null && src.Properties.Count > 0)
                {
                    foreach (var pk in src.Properties)
                    {
                        Console.WriteLine($"[ComputeDynamicPortsPreview] {src.Type}({src.Id}).{pk.Key} = {pk.Value}  type={pk.Value?.GetType().FullName}");
                    }
                }

                data.GraphNodes[node.Id] = node;
            }

            data.GraphEdges = input.GraphEdges.Select(e => new GraphEdgeEntity
            {
                Id = e.Id ?? $"e_{Guid.NewGuid():N}".Substring(0, 10),
                OutputPortNodeId = e.OutputPortNodeId,
                OutputPortIndex = e.OutputPortIndex,
                InputPortNodeId = e.InputPortNodeId,
                InputPortIndex = e.InputPortIndex,
                SourceHandle = e.SourceHandle,
                TargetHandle = e.TargetHandle
            }).ToList();

            ComputeDynamicPorts(data);

            var result = new Dictionary<string, List<GraphPortData>>();
            foreach (var kv in data.GraphNodes)
            {
                result[kv.Key] = kv.Value.DynamicPorts ?? new List<GraphPortData>();
            }
            return await Task.FromResult(result);
        }

        /// <summary>
        /// Computes dynamic ports for all nodes in the graph based on current connections.
        /// Builds a dependency graph: instantiates node prototypes, wires edges, applies
        /// properties, then calls GetDynamicPorts() with connection type mappings.
        /// </summary>
        private static void ComputeDynamicPorts(GraphSetting graph)
        {
            if (graph.GraphNodes == null || graph.GraphNodes.Count == 0) return;

            var instances = new Dictionary<string, Node>();
            foreach (var kv in graph.GraphNodes)
            {
                if (!_nodeTypes.TryGetValue(kv.Value.Type, out var nodeType)) continue;
                var instance = (Node)Activator.CreateInstance(nodeType);
                instance.Entity = kv.Value;
                ApplyNodeProperties(instance, kv.Value);
                instances[kv.Key] = instance;
            }

            // Build connection type mapping: for each node, map port name → connected port's data Type
            var connectionMappings = new Dictionary<string, Dictionary<string, Type>>();
            foreach (var id in instances.Keys)
                connectionMappings[id] = new Dictionary<string, Type>(StringComparer.OrdinalIgnoreCase);

            if (graph.GraphEdges != null)
            {
                foreach (var edge in graph.GraphEdges)
                {
                    if (!instances.TryGetValue(edge.OutputPortNodeId, out var source)) continue;
                    if (!instances.TryGetValue(edge.InputPortNodeId, out var target)) continue;

                    var sourcePortName = edge.SourceHandle;
                    if (string.IsNullOrEmpty(sourcePortName))
                    {
                        var outPorts = source.Ports.Where(p => p.Type == "out").ToList();
                        if (edge.OutputPortIndex >= 0 && edge.OutputPortIndex < outPorts.Count)
                            sourcePortName = outPorts[edge.OutputPortIndex].Name;
                    }
                    var targetPortName = edge.TargetHandle;
                    if (string.IsNullOrEmpty(targetPortName))
                    {
                        var inPorts = target.Ports.Where(p => p.Type == "in").ToList();
                        if (edge.InputPortIndex >= 0 && edge.InputPortIndex < inPorts.Count)
                            targetPortName = inPorts[edge.InputPortIndex].Name;
                    }

                    Type sourcePortType = GetPortType(source, sourcePortName);
                    Type targetPortType = GetPortType(target, targetPortName);

                    if (!string.IsNullOrEmpty(sourcePortName))
                        connectionMappings[edge.OutputPortNodeId][sourcePortName] = targetPortType ?? target.GetType();
                    if (!string.IsNullOrEmpty(targetPortName))
                        connectionMappings[edge.InputPortNodeId][targetPortName] = sourcePortType ?? source.GetType();
                }
            }

            // Call GetDynamicPorts on each node and store results
            foreach (var kv in instances)
            {
                var mapping = connectionMappings[kv.Key];
                var dynamicPorts = kv.Value.GetDynamicPorts(mapping);
                var entity = graph.GraphNodes[kv.Key];
                entity.DynamicPorts = dynamicPorts.Select(p => new GraphPortData
                {
                    PortName = p.PortName,
                    PortIndex = p.PortIndex,
                    Direction = p.Direction.ToString().ToLower(),
                    Capacity = p.Capacity.ToString().ToLower(),
                    PortType = p.PortType?.Name ?? "object"
                }).ToList();
            }
        }

        private static Type GetPortType(Node instance, string portName)
        {
            if (string.IsNullOrEmpty(portName)) return null;
            var port = instance.Ports?.FirstOrDefault(p =>
                string.Equals(p.Name, portName, StringComparison.OrdinalIgnoreCase));
            return port?.ClrType;
        }

        private static List<GraphParameter> BuildGraphParameters(Dictionary<string, GraphNodeEntity> nodes)
        {
            var parameters = new List<GraphParameter>();
            foreach (var kv in nodes)
            {
                var node = kv.Value;
                var props = node.Properties ?? new Dictionary<string, object>();
                var attrs = node.PropertyAttributes ?? new List<PropertyAttr>();
                foreach (var attr in attrs)
                {
                    var isGraphParam = props.TryGetValue($"__param_{attr.Name}", out var flag) &&
                        ((flag is JsonElement jel && jel.ValueKind == JsonValueKind.True) || (flag is bool b && b));
                    if (isGraphParam)
                    {
                        var displayName = attr.DisplayName;
                        if (props.TryGetValue($"__label_{attr.Name}", out var labelOverride) && labelOverride != null)
                        {
                            displayName = labelOverride.ToString();
                        }
                        parameters.Add(new GraphParameter
                        {
                            NodeId = node.Id,
                            NodeTitle = node.Title ?? node.Type,
                            AttrName = attr.Name,
                            DisplayName = displayName,
                            Type = attr.Type,
                            Value = props.TryGetValue(attr.Name, out var val) ? val : attr.DefaultValue,
                            Fields = attr.Fields,
                            IsEnum = attr.IsEnum,
                            EnumValues = attr.EnumValues,
                            IsEnumerableString = attr.IsEnumerableString
                        });
                    }
                }
            }
            return parameters;
        }

        private static void SortGraphParameters(GraphSetting graph)
        {
            if (graph.GraphParameterOrder == null || graph.GraphParameterOrder.Count == 0)
                return;
            var orderMap = new Dictionary<string, int>();
            for (int i = 0; i < graph.GraphParameterOrder.Count; i++)
                orderMap[graph.GraphParameterOrder[i]] = i;
            graph.GraphParameters = graph.GraphParameters
                .OrderBy(p => orderMap.TryGetValue($"{p.NodeId}|{p.AttrName}", out var idx) ? idx : int.MaxValue)
                .ToList();
        }
    }
}
