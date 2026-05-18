using System;
using System.Collections.Generic;
using System.Linq;
using AdventureGraph.Shared.Nodes.Core;

namespace AdventureGraph.Shared.Nodes
{
    public class SwitchNode : Node
    {
        [Property] public Property<int> SelectionIndex => GetProperty<int>();
        [Outs] public Connections<object> Out => GetConnections<object>();

        public override string DefaultTitle => "Switch";

        public override void PrepareDynamicConnections()
        {
            for (int i = 0; i < 32; i++)
            {
                GetConnection<object>(name: $"In{i}");
            }
            GetConnections<object>(name: "Out");
        }

        public override IEnumerable<PortData> GetDynamicPorts(Dictionary<string, Type> connectionTypeMapping)
        {
            var connectedSet = new SortedSet<int>();
            Type connectedType = null;
            foreach (var kv in connectionTypeMapping)
            {
                if (kv.Key.StartsWith("In", StringComparison.OrdinalIgnoreCase)
                    && kv.Key.Length > 2
                    && int.TryParse(kv.Key.Substring(2), out var idx))
                {
                    connectedSet.Add(idx);
                    connectedType = kv.Value;
                }
            }

            if (connectedSet.Count == 0)
            {
                // No connections yet: show In0 only, type=object
                yield return new PortData
                {
                    PortName = "In0",
                    PortIndex = 0,
                    Direction = PortDirection.Input,
                    Capacity = PortCapacity.Single,
                    PortType = typeof(object)
                };
                yield break;
            }

            // shared type from last connected input
            var sharedType = connectedType ?? typeof(object);

            // max connected + 1 pending
            var maxConnected = connectedSet.Max;
            var totalIn = maxConnected + 2;

            for (int i = 0; i < totalIn; i++)
            {
                yield return new PortData
                {
                    PortName = $"In{i}",
                    PortIndex = i,
                    Direction = PortDirection.Input,
                    Capacity = PortCapacity.Single,
                    PortType = sharedType
                };
            }
        }

        public override object GetValue(GraphExecutionContext context, string portName, int portIndex)
        {
            if (portName.StartsWith("In", StringComparison.OrdinalIgnoreCase)
                && int.TryParse(portName.Substring(2), out var _))
            {
                return GetConnection<object>(name: portName).Value;
            }
            if (portName == "Out")
            {
                var selection = SelectionIndex.Value;
                var conn = GetConnection<object>(name: $"In{selection}");
                if (conn.Connected)
                    return conn.Value;
                return null;
            }
            return GetDefaultPortValue(portName, portIndex);
        }
    }
}
