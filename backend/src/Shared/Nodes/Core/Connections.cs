using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
namespace AdventureGraph.Shared.Nodes.Core
{
    /// <summary>
    /// Represents multiple In or Out port connections in the graph execution runtime.
    /// Must be paired with [Ins] or [Outs] attribute on the declaring property.
    /// For single-connection ports, use Connection&lt;T&gt; with [In] / [Out].
    /// </summary>
    public class Connections<T>
    {
        /// <summary>The node that owns these connections</summary>
        public Node Owner { get; internal set; }

        /// <summary>The port name on the owner node</summary>
        public string Name { get; internal set; }

        /// <summary>The individual connection items</summary>
        public List<Connection<T>> Items { get; internal set; } = new List<Connection<T>>();

        /// <summary>All resolved values from connected upstream nodes</summary>
        public List<T> Values => Items.Select(i => i.Value).ToList();

        /// <summary>All connected nodes</summary>
        public List<Node> Nodes => Items.Select(i => i.Node).Where(n => n != null).ToList();

        /// <summary>Whether any of the connections are active</summary>
        public bool Connected => Items.Any(i => i.Connected);

        /// <summary>
        /// Sets the same value on all connected output connections.
        /// Shorthand for the common pattern of propagating a data value to all downstream nodes.
        /// </summary>
        public T Value
        {
            get
            {
                var result = Items.Count > 0 ? Items[0].Value : default;
                Console.WriteLine($"[Connections.Value.GET] {Owner?.GetType().Name}({Owner?.Entity?.Id}).{Name} Items.Count={Items.Count} returning {result} (type={result?.GetType().FullName ?? "null"})");
                return result;
            }
            set
            {
                Console.WriteLine($"[Connections.Value.SET] {Owner?.GetType().Name}({Owner?.Entity?.Id}).{Name} Items.Count={Items.Count} setting all items to {value}");
                foreach (var item in Items)
                    item.Value = value;
            }
        }

        /// <summary>
        /// Returns the first item's Node, or null if no items exist.
        /// Convenience mirror of Connection&lt;T&gt;.Node for back-compat.
        /// </summary>
        public Node FirstNode => Items.FirstOrDefault()?.Node;

        /// <summary>
        /// For Execution type only: sequentially triggers all downstream nodes.
        /// </summary>
        public async Task Execute()
        {
            if (typeof(T) != typeof(Execution))
                throw new InvalidOperationException("Execute() can only be called on Connections<Execution>.");

            foreach (var item in Items)
            {
                if (item.Node is IExecutionNode execNode)
                    await execNode.OnExecuteAsync(item.Node.Context);
            }
        }

        /// <summary>
        /// Adds a new Connection<T> to Items and returns it.
        /// Used by GraphExecutor during wire-up.
        /// </summary>
        internal Connection<T> AddConnection()
        {
            var conn = new Connection<T> { Owner = Owner, Name = Name };
            Items.Add(conn);
            return conn;
        }

        public override string ToString() => $"Connections<{typeof(T).Name}> '{Name}' Count={Items.Count}";
    }
}
