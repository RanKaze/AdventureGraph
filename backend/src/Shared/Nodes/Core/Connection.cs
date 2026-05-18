using System;
using System.Collections.Generic;
using AdventureGraph.Shared.Models.Graph;
namespace AdventureGraph.Shared.Nodes.Core
{
    /// <summary>
    /// Represents a single In or Out port connection in the graph execution runtime.
    /// Must be paired with [In] or [Out] attribute on the declaring property.
    /// For multi-connection ports, use Connections&lt;T&gt; with [Ins] / [Outs].
    /// </summary>
    public class Connection<T>
    {
        /// <summary>The node that owns this connection</summary>
        public Node Owner { get; set; }

        /// <summary>The port name on the owner node</summary>
        public string Name { get; set; }

        /// <summary>
        /// For In connections: the upstream output port name.
        /// For Out connections: the downstream input port name.
        /// Set by GraphExecutor during initialization.
        /// </summary>
        public string RemotePortName { get; set; }

        /// <summary>
        /// True if this is an input connection (receives value from upstream).
        /// False if this is an output connection (provides value to downstream).
        /// Set by GraphExecutor during initialization.
        /// </summary>
        public bool IsInput { get; set; }

        /// <summary>
        /// For In: the upstream node instance.
        /// For Out: the downstream node instance.
        /// </summary>
        public Node Node { get; set; }

        /// <summary>
        /// For In: the upstream node data entity.
        /// For Out: the downstream node data entity.
        /// </summary>
        public GraphNodeEntity Entity { get; set; }

        private T _value;

        /// <summary>
        /// The value of this connection.
        /// For In connections: directly calls Node.GetValue(RemotePortName) on every access.
        /// For Out connections: returns the value set by the node (or direct computation via GetValue).
        /// </summary>
        public T Value
        {
            get
            {
                if (IsInput && Node != null)
                {
                    var raw = Node.GetValue(RemotePortName);
                    // Fallback: if RemotePortName (possibly a handle ID) yields null,
                    // try the port's declared property name for node implementations
                    // that match on property name rather than handle ID.
                    if (raw == null && !string.Equals(RemotePortName, Name, StringComparison.OrdinalIgnoreCase))
                    {
                        raw = Node.GetValue(Name);
                    }
                    var result = ConvertValue(raw);
                    Console.WriteLine($"[Graph] ← {Owner?.GetType().Name}({Owner?.Entity?.Id})  resolved {typeof(T).Name} {Name} from {Node.GetType().Name}({Node.Entity?.Id}).{RemotePortName} = {result}");
                    return result;
                }
                return _value;
            }
            set
            {
                _value = value;
                Console.WriteLine($"[Graph] → {Owner?.GetType().Name}({Owner?.Entity?.Id})  set {typeof(T).Name} {Name} = {value}");
            }
        }

        /// <summary>Whether this port has an active connection</summary>
        public bool Connected => Node != null;

        private T ConvertValue(object value)
        {
            Console.WriteLine($"[Connection.ConvertValue] targetType={typeof(T).FullName} value={value} (type={value?.GetType().FullName ?? "null"})");
            if (value == null) return default;
            if (value is T t) return t;

            // Support conversion from List<object> / IList to List<TElement>
            if (typeof(T).IsGenericType && typeof(T).GetGenericTypeDefinition() == typeof(List<>))
            {
                var elementType = typeof(T).GetGenericArguments()[0];
                if (value is System.Collections.IList sourceList)
                {
                    var targetList = (System.Collections.IList)System.Activator.CreateInstance(typeof(List<>).MakeGenericType(elementType));
                    foreach (var item in sourceList)
                    {
                        if (item == null)
                        {
                            targetList.Add(null);
                        }
                        else if (elementType.IsAssignableFrom(item.GetType()))
                        {
                            targetList.Add(item);
                        }
                        else
                        {
                            try { targetList.Add(System.Convert.ChangeType(item, elementType)); }
                            catch { targetList.Add(null); }
                        }
                    }
                    return (T)targetList;
                }
            }

            try { return (T)System.Convert.ChangeType(value, typeof(T)); }
            catch { return default; }
        }

        public override string ToString() => $"Connection<{typeof(T).Name}> '{Name}' = {Value}";
    }
}
