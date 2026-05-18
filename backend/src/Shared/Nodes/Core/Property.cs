using System;
using AdventureGraph.Shared.Models.Graph;
namespace AdventureGraph.Shared.Nodes.Core
{
    /// <summary>
    /// Represents a configurable node property in the graph execution runtime.
    /// Used with [Property] attribute.
    /// If a data edge is connected to this property, Connected=true and Value lazily resolves from upstream.
    /// Otherwise Connected=false and Value returns the default set in the graph editor.
    /// </summary>
    public class Property<T>
    {
        /// <summary>The node that owns this property</summary>
        public Node Owner { get; set; }

        /// <summary>The property name on the owner node</summary>
        public string Name { get; set; }

        /// <summary>The upstream output port name (set by GraphExecutor if connected)</summary>
        public string RemotePortName { get; set; }

        /// <summary>The upstream node instance (set by GraphExecutor if connected)</summary>
        public Node Node { get; set; }

        /// <summary>The upstream node data entity (set by GraphExecutor if connected)</summary>
        public GraphNodeEntity Entity { get; set; }

        private T _value;
        private bool _paramChecked;
        private bool _connected;

        /// <summary>Whether this property is overridden by a data connection</summary>
        public bool Connected
        {
            get => _connected;
            set => _connected = value;
        }

        /// <summary>
        /// Resolution order:
        /// 1. Data edge (Connected=true) → directly resolve from upstream node on every access (highest priority)
        /// 2. GraphParameter override → from GraphExecutionContext.TryGetPropertyOverride (checked once)
        /// 3. Default value → set by GraphExecutor.ApplyProperties from graph definition
        /// </summary>
        public T Value
        {
            get
            {
                if (_connected && Node != null)
                {
                    var raw = Node.GetValue(RemotePortName);
                    var result = ConvertValue(raw);
                    Console.WriteLine($"[Graph] ← {Owner?.GetType().Name}({Owner?.Entity?.Id})  resolved Property<{typeof(T).Name}> {Name} from {Node.GetType().Name}({Node.Entity?.Id}).{RemotePortName} = {result}");
                    return result;
                }

                if (!_paramChecked)
                {
                    _paramChecked = true;
                    if (Owner?.Context != null && Owner?.Entity != null)
                    {
                        if (Owner.Context.TryGetPropertyOverride(Owner.Entity.Id, Name, out var overrideVal))
                        {
                            _value = ConvertValue(overrideVal);
                            Console.WriteLine($"[Graph] ← {Owner.GetType().Name}({Owner.Entity.Id})  resolved Property<{typeof(T).Name}> {Name} from GraphParameter override = {_value}");
                        }
                    }
                }

                return _value;
            }
            set
            {
                _value = value;
                _paramChecked = true;
                Console.WriteLine($"[Graph] → {Owner?.GetType().Name}({Owner?.Entity?.Id})  set Property<{typeof(T).Name}> {Name} = {value}  (incomingType={value?.GetType().FullName})");
            }
        }

        private T ConvertValue(object value)
        {
            Console.WriteLine($"[Property.ConvertValue] targetType={typeof(T).FullName} value={value} (type={value?.GetType().FullName ?? "null"})");
            if (value == null) return default;
            if (value is T t) return t;
            if (value is System.Text.Json.JsonElement jsonEl)
            {
                var targetType = typeof(T);
                if (targetType == typeof(string)) return (T)(object)jsonEl.GetString();
                if (targetType == typeof(int)) return (T)(object)jsonEl.GetInt32();
                if (targetType == typeof(bool)) return (T)(object)jsonEl.GetBoolean();
                if (targetType == typeof(double)) return (T)(object)jsonEl.GetDouble();
                if (targetType == typeof(long)) return (T)(object)jsonEl.GetInt64();
                if (targetType.IsEnum)
                {
                    if (jsonEl.ValueKind == System.Text.Json.JsonValueKind.String)
                        return (T)Enum.Parse(targetType, jsonEl.GetString()!, ignoreCase: true);
                    if (jsonEl.ValueKind == System.Text.Json.JsonValueKind.Number)
                        return (T)Enum.ToObject(targetType, jsonEl.GetInt32());
                }
                try { return System.Text.Json.JsonSerializer.Deserialize<T>(jsonEl.GetRawText()); }
                catch { return default; }
            }
            var t2 = typeof(T);
            if (t2.IsEnum && value is string s)
                return (T)Enum.Parse(t2, s, ignoreCase: true);
            try { return (T)System.Convert.ChangeType(value, typeof(T)); }
            catch { return default; }
        }

        public override string ToString() => $"Property<{typeof(T).Name}> '{Name}' = {Value} (Connected={Connected})";
    }
}
