using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using AdventureGraph.Shared.Models.Graph;
using AdventureGraph.Shared.Nodes;
using AdventureGraph.Shared.Nodes.Core;
using WebApi.Models;
using WebApi.Services.Project;
using PropertyAttr = AdventureGraph.Shared.Models.Graph.PropertyAttribute;

namespace WebApi.Services.Graph
{
    /// <summary>
    /// Graph Execution Runtime:
    /// Initializes all node instances, connects their ports, and starts execution
    /// from the OnExecuteNode entry point. Each node is responsible for its own
    /// execution logic and for calling downstream nodes via Connection.Node.ExecuteAsync().
    /// </summary>
    public class GraphExecutor
    {
        public async Task ExecuteAsync(GraphSetting graph, GraphExecutionContext context)
        {
            // 1. Create all node instances
            var instances = new Dictionary<string, Node>();
            foreach (var kv in graph.GraphNodes)
            {
                var instance = CreateNodeInstance(kv.Value.Type);
                if (instance == null) continue;
                instance.Entity = kv.Value;
                instance.Context = context;

                // Apply project-level property overrides before node properties
                if (context.ProjectSettings != null)
                {
                    if (context.ProjectSettings.GraphParameterValues != null)
                    {
                        foreach (var overrideKvp in context.ProjectSettings.GraphParameterValues)
                        {
                            var parts = overrideKvp.Key.Split('|', 2);
                            if (parts.Length == 2 && parts[0] == kv.Key)
                            {
                                if (kv.Value.Properties == null)
                                    kv.Value.Properties = new Dictionary<string, object>();
                                kv.Value.Properties[parts[1]] = overrideKvp.Value;
                            }
                        }
                    }
                }

                ApplyProperties(instance, kv.Value);
                instance.PrepareDynamicConnections();
                instances[kv.Key] = instance;
            }

            // 2. Connect edges (set Connection.Node/Entity/IsInput/RemotePortName and Property.Connected)
            foreach (var edge in graph.GraphEdges)
            {
                if (!instances.TryGetValue(edge.OutputPortNodeId, out var source)) continue;
                if (!instances.TryGetValue(edge.InputPortNodeId, out var target)) continue;

                var sourcePortName = GetSourcePortName(edge, graph);
                var targetPortName = GetTargetPortName(edge, graph);

                Console.WriteLine($"[GraphExecutor] ===== Edge: {source.GetType().Name}({edge.OutputPortNodeId}).{sourcePortName} -> {target.GetType().Name}({edge.InputPortNodeId}).{targetPortName}");
                Console.WriteLine($"[GraphExecutor] edge.SourceHandle={edge.SourceHandle} edge.TargetHandle={edge.TargetHandle} edge.OutputPortIndex={edge.OutputPortIndex} edge.InputPortIndex={edge.InputPortIndex}");

                // Source Out connection: Node points downstream
                var sourceConn = GetConnection(source, sourcePortName);
                if (sourceConn != null)
                {
                    Console.WriteLine($"[GraphExecutor] sourceConn FOUND type={sourceConn.GetType().Name}");
                    var actualSourceConn = EnsureSingleConnection(sourceConn);
                    Console.WriteLine($"[GraphExecutor] actualSourceConn type={actualSourceConn?.GetType().Name ?? "null"}");
                    if (actualSourceConn != null)
                    {
                        SetConnectionNode(actualSourceConn, target, graph.GraphNodes[edge.InputPortNodeId]);
                        SetConnectionIsInput(actualSourceConn, false);
                        Console.WriteLine($"[GraphExecutor] source out connected: Node={target.GetType().Name} IsInput=false");
                    }
                }
                else
                {
                    Console.WriteLine($"[GraphExecutor] sourceConn NOT FOUND for portName={sourcePortName}");
                }

                // Target In connection: Node points upstream, RemotePortName is upstream output port
                var targetConn = GetConnection(target, targetPortName);
                if (targetConn != null)
                {
                    Console.WriteLine($"[GraphExecutor] targetConn FOUND type={targetConn.GetType().Name}");
                    var actualTargetConn = EnsureSingleConnection(targetConn);
                    Console.WriteLine($"[GraphExecutor] actualTargetConn type={actualTargetConn?.GetType().Name ?? "null"}");
                    if (actualTargetConn != null)
                    {
                        SetConnectionNode(actualTargetConn, source, graph.GraphNodes[edge.OutputPortNodeId]);
                        SetConnectionIsInput(actualTargetConn, true);
                        SetConnectionRemotePortName(actualTargetConn, sourcePortName);
                        Console.WriteLine($"[GraphExecutor] target in connected: Node={source.GetType().Name} IsInput=true RemotePortName={sourcePortName}");
                    }
                }
                else
                {
                    Console.WriteLine($"[GraphExecutor] targetConn NOT FOUND for portName={targetPortName} (will try Property)");
                }

                // Target Property: mark as connected and set upstream info for lazy resolution
                var targetProp = GetProperty(target, targetPortName);
                if (targetProp != null)
                {
                    Console.WriteLine($"[GraphExecutor] targetProp FOUND type={targetProp.GetType().Name}");
                    SetPropertyNode(targetProp, source, graph.GraphNodes[edge.OutputPortNodeId]);
                    SetPropertyRemotePortName(targetProp, sourcePortName);
                    SetPropertyConnected(targetProp, true);
                    Console.WriteLine($"[GraphExecutor] target property connected: Node={source.GetType().Name} RemotePortName={sourcePortName} Connected=true");
                }
                else
                {
                    Console.WriteLine($"[GraphExecutor] targetProp NOT FOUND for portHandle={targetPortName}");
                }
            }

            // 2. Setup service delegates on context (replaces PostExecute pattern)
            SetupContextDelegates(context);

            await context.StreamAsync("execution_started", new { graphNodeCount = instances.Count });

            // 3. Execute from entry node
            var entry = instances.Values.FirstOrDefault(n => n is OnExecuteNode);
            if (entry == null)
                throw new Exception("Graph has no OnExecuteNode entry point.");

            Console.WriteLine($"[GraphExecutor] Starting execution from {entry.GetType().Name}({entry.Entity?.Id})");
            if (entry is IExecutionNode execEntry)
                await execEntry.OnExecuteAsync(entry.Context);
            Console.WriteLine($"[GraphExecutor] Execution completed");
        }

        private Node CreateNodeInstance(string typeName)
        {
            var nodeBaseType = typeof(Node);
            var assembly = nodeBaseType.Assembly;
            var type = assembly.GetTypes().FirstOrDefault(t => t.Name == typeName && nodeBaseType.IsAssignableFrom(t) && !t.IsAbstract);
            if (type == null) return null;
            return (Node)Activator.CreateInstance(type);
        }

        private void ApplyProperties(Node instance, GraphNodeEntity entity)
        {
            if (entity.Properties == null) return;
            var type = instance.GetType();
            var instanceName = $"{type.Name}({entity.Id})";

            foreach (var kvp in entity.Properties)
            {
                // Try Property<T> first
                var propMember = type.GetProperty(kvp.Key, BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                              ?? type.GetProperty(kvp.Key, BindingFlags.Public | BindingFlags.Instance);
                if (propMember != null && IsPropertyType(propMember.PropertyType))
                {
                    var propObj = propMember.GetValue(instance);
                    if (propObj != null)
                    {
                        var valueProp = propObj.GetType().GetProperty("Value");
                        if (valueProp != null)
                        {
                            var rawValue = kvp.Value;
                            Console.WriteLine($"[GraphExecutor.ApplyProps] {instanceName}.{kvp.Key}  raw={rawValue}  rawType={rawValue?.GetType().FullName}  targetType={valueProp.PropertyType.Name}  isEnum={valueProp.PropertyType.IsEnum}");
                            var converted = ConvertValue(kvp.Value, valueProp.PropertyType);
                            Console.WriteLine($"[GraphExecutor.ApplyProps] {instanceName}.{kvp.Key}  converted={converted}  convertedType={converted?.GetType().FullName}");
                            valueProp.SetValue(propObj, converted);
                        }
                    }
                    continue;
                }

                var fieldMember = type.GetField(kvp.Key, BindingFlags.Public | BindingFlags.Instance);
                if (fieldMember != null && IsPropertyType(fieldMember.FieldType))
                {
                    var propObj = fieldMember.GetValue(instance);
                    if (propObj != null)
                    {
                        var valueProp = propObj.GetType().GetProperty("Value");
                        if (valueProp != null)
                        {
                            var rawValue = kvp.Value;
                            Console.WriteLine($"[GraphExecutor.ApplyProps] {instanceName}.{kvp.Key}(field)  raw={rawValue}  rawType={rawValue?.GetType().FullName}  targetType={valueProp.PropertyType.Name}  isEnum={valueProp.PropertyType.IsEnum}");
                            var converted = ConvertValue(kvp.Value, valueProp.PropertyType);
                            Console.WriteLine($"[GraphExecutor.ApplyProps] {instanceName}.{kvp.Key}(field)  converted={converted}  convertedType={converted?.GetType().FullName}");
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

        private object ConvertValue(object value, Type targetType)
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
                    Console.WriteLine($"[GraphExecutor.ConvertValue] JsonElement?Enum  targetType={targetType.Name}  valueKind={jsonEl.ValueKind}  rawText={jsonEl.GetRawText()}");
                    if (jsonEl.ValueKind == System.Text.Json.JsonValueKind.String)
                    {
                        var parsed = Enum.Parse(targetType, jsonEl.GetString()!, ignoreCase: true);
                        Console.WriteLine($"[GraphExecutor.ConvertValue] JsonElement?Enum  parsed '{jsonEl.GetString()}' ? {parsed}");
                        return parsed;
                    }
                    if (jsonEl.ValueKind == System.Text.Json.JsonValueKind.Number)
                    {
                        var parsed = Enum.ToObject(targetType, jsonEl.GetInt32());
                        Console.WriteLine($"[GraphExecutor.ConvertValue] JsonElement?Enum  parsed int ? {parsed}");
                        return parsed;
                    }
                }
                try
                {
                    return System.Text.Json.JsonSerializer.Deserialize(jsonEl.GetRawText(), targetType);
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[GraphExecutor.ConvertValue] JsonSerializer.Deserialize failed: {ex.Message}");
                    return targetType.IsValueType ? Activator.CreateInstance(targetType) : null;
                }
            }
            if (targetType.IsEnum && value is string s)
            {
                var parsed = Enum.Parse(targetType, s, ignoreCase: true);
                Console.WriteLine($"[GraphExecutor.ConvertValue] string?Enum  parsed '{s}' ? {parsed}");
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

        private bool IsPropertyType(Type t)
        {
            return t.IsGenericType && t.GetGenericTypeDefinition() == typeof(Property<>);
        }

        private object GetConnection(Node instance, string portName)
        {
            var type = instance.GetType();
            var prop = type.GetProperty(portName, BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                    ?? type.GetProperty(portName, BindingFlags.Public | BindingFlags.Instance);
            if (prop != null)
            {
                var val = prop.GetValue(instance);
                if (val != null && val.GetType().IsGenericType)
                {
                    var genericDef = val.GetType().GetGenericTypeDefinition();
                    if (genericDef == typeof(Connection<>) || genericDef == typeof(Connections<>))
                        return val;
                }
            }
            var field = type.GetField(portName, BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                     ?? type.GetField(portName, BindingFlags.Public | BindingFlags.Instance);
            if (field != null)
            {
                var val = field.GetValue(instance);
                if (val != null && val.GetType().IsGenericType)
                {
                    var genericDef = val.GetType().GetGenericTypeDefinition();
                    if (genericDef == typeof(Connection<>) || genericDef == typeof(Connections<>))
                        return val;
                }
            }

            // Fallback: dynamic ports populated via PrepareDynamicConnections
            if (instance.TryGetPortConnection(portName, out var dynConn))
                return dynConn;

            return null;
        }

        private object EnsureSingleConnection(object connOrConnections)
        {
            var type = connOrConnections.GetType();
            if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(Connections<>))
            {
                var addMethod = type.GetMethod("AddConnection", BindingFlags.Instance | BindingFlags.NonPublic);
                return addMethod?.Invoke(connOrConnections, null);
            }
            return connOrConnections;
        }

        private object GetProperty(Node instance, string portHandle)
        {
            // Strip the "__prop_" prefix used by frontend property handle IDs
            var propName = portHandle.StartsWith("__prop_") ? portHandle.Substring("__prop_".Length) : portHandle;

            var type = instance.GetType();
            var prop = type.GetProperty(propName, BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                    ?? type.GetProperty(propName, BindingFlags.Public | BindingFlags.Instance);
            if (prop != null)
            {
                var val = prop.GetValue(instance);
                if (val != null && val.GetType().IsGenericType && val.GetType().GetGenericTypeDefinition() == typeof(Property<>))
                    return val;
            }
            var field = type.GetField(propName, BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                     ?? type.GetField(propName, BindingFlags.Public | BindingFlags.Instance);
            if (field != null)
            {
                var val = field.GetValue(instance);
                if (val != null && val.GetType().IsGenericType && val.GetType().GetGenericTypeDefinition() == typeof(Property<>))
                    return val;
            }
            return null;
        }

        private void SetConnectionNode(object connObj, Node node, GraphNodeEntity entity)
        {
            connObj.GetType().GetProperty("Node")?.SetValue(connObj, node);
            connObj.GetType().GetProperty("Entity")?.SetValue(connObj, entity);
        }

        private void SetConnectionIsInput(object connObj, bool isInput)
        {
            var prop = connObj.GetType().GetProperty("IsInput");
            if (prop != null && prop.CanWrite)
                prop.SetValue(connObj, isInput);
            else
                Console.WriteLine($"[Graph]   �?SetConnectionIsInput skipped: prop={prop != null}, CanWrite={prop?.CanWrite}");
        }

        private void SetConnectionRemotePortName(object connObj, string name)
        {
            var prop = connObj.GetType().GetProperty("RemotePortName");
            if (prop != null && prop.CanWrite)
                prop.SetValue(connObj, name);
            else
                Console.WriteLine($"[Graph]   �?SetConnectionRemotePortName skipped: prop={prop != null}, CanWrite={prop?.CanWrite}");
        }

        private void SetPropertyNode(object propObj, Node node, GraphNodeEntity entity)
        {
            var nodeProp = propObj.GetType().GetProperty("Node");
            if (nodeProp != null && nodeProp.CanWrite)
                nodeProp.SetValue(propObj, node);
            else
                Console.WriteLine($"[Graph]   �?SetPropertyNode skipped: Node prop={nodeProp != null}, CanWrite={nodeProp?.CanWrite}");
            var entityProp = propObj.GetType().GetProperty("Entity");
            if (entityProp != null && entityProp.CanWrite)
                entityProp.SetValue(propObj, entity);
        }

        private void SetPropertyRemotePortName(object propObj, string name)
        {
            var prop = propObj.GetType().GetProperty("RemotePortName");
            if (prop != null && prop.CanWrite)
                prop.SetValue(propObj, name);
            else
                Console.WriteLine($"[Graph]   �?SetPropertyRemotePortName skipped: prop={prop != null}, CanWrite={prop?.CanWrite}");
        }

        private void SetPropertyConnected(object propObj, bool connected)
        {
            var prop = propObj.GetType().GetProperty("Connected");
            if (prop != null && prop.CanWrite)
                prop.SetValue(propObj, connected);
            else
                Console.WriteLine($"[Graph]   �?SetPropertyConnected skipped: prop={prop != null}, CanWrite={prop?.CanWrite}");
        }

        private string GetSourcePortName(GraphEdgeEntity edge, GraphSetting graph)
        {
            if (!string.IsNullOrEmpty(edge.SourceHandle)) return edge.SourceHandle;
            if (graph.GraphNodes.TryGetValue(edge.OutputPortNodeId, out var sourceNode))
            {
                var nodeType = GetNodeType(sourceNode.Type);
                if (nodeType != null)
                {
                    var outPorts = nodeType.Ports.Where(p => p.Type == "out").ToList();
                    if (edge.OutputPortIndex >= 0 && edge.OutputPortIndex < outPorts.Count)
                        return outPorts[edge.OutputPortIndex].Name;
                }
            }
            return "";
        }

        private string GetTargetPortName(GraphEdgeEntity edge, GraphSetting graph)
        {
            if (!string.IsNullOrEmpty(edge.TargetHandle)) return edge.TargetHandle;
            if (graph.GraphNodes.TryGetValue(edge.InputPortNodeId, out var targetNode))
            {
                var nodeType = GetNodeType(targetNode.Type);
                if (nodeType != null)
                {
                    var inPorts = nodeType.Ports.Where(p => p.Type == "in").ToList();
                    if (edge.InputPortIndex >= 0 && edge.InputPortIndex < inPorts.Count)
                        return inPorts[edge.InputPortIndex].Name;
                }
            }
            return "";
        }

        private void SetupContextDelegates(GraphExecutionContext context)
        {
            var projService = context.ProjectService as ProjectService;

            context.CreateChildNodeAsync = async (projectName, parentId, ct) =>
            {
                if (projService == null) return null;
                var data = await projService.CreateChildNode(projectName, parentId);
                if (data != null)
                {
                    context.ProjectData.ProjectActiveNodeId = data.ProjectActiveNodeId;
                    context.ProjectData.Nodes = data.Nodes;
                }
                return data?.ProjectActiveNodeId;
            };

            context.AppendMessageAsync = async (projectName, nodeId, role, content, ct) =>
            {
                if (projService == null) return;
                var data = await projService.AppendMessage(projectName, nodeId, role, content);
                if (data != null)
                {
                    context.ProjectData.ProjectActiveNodeId = data.ProjectActiveNodeId;
                    context.ProjectData.Nodes = data.Nodes;
                }
            };

            context.AppendCharacterAsync = async (projectName, nodeId, role, content, characterId, ct) =>
            {
                if (projService == null) return;
                var data = await projService.AppendMessage(projectName, nodeId, role, content, null, characterId);
                if (data != null)
                {
                    context.ProjectData.ProjectActiveNodeId = data.ProjectActiveNodeId;
                    context.ProjectData.Nodes = data.Nodes;
                }
            };

            context.SaveBubbleAsync = async (projectName, nodeId, bubbleId, name, role, content, ct) =>
            {
                if (projService == null) return;
                var data = await projService.AddBubble(projectName, nodeId, bubbleId, name, role, content);
                if (data != null)
                {
                    context.ProjectData.ProjectActiveNodeId = data.ProjectActiveNodeId;
                    context.ProjectData.Nodes = data.Nodes;
                }
            };
        }

        private Node GetNodeType(string typeName)
        {
            var nodeBaseType = typeof(Node);
            var assembly = nodeBaseType.Assembly;
            var type = assembly.GetTypes().FirstOrDefault(t => t.Name == typeName && nodeBaseType.IsAssignableFrom(t) && !t.IsAbstract);
            if (type == null) return null;
            return (Node)Activator.CreateInstance(type);
        }
    }
}
