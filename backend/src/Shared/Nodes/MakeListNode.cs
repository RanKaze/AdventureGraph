using System;
using System.Collections.Generic;
using System.Linq;
using AdventureGraph.Shared.Nodes.Core;

namespace AdventureGraph.Shared.Nodes
{
    public class MakeListNode : Node
    {
        public override string DefaultTitle => "Make List";

        public override void PrepareDynamicConnections()
        {
            for (int i = 0; i < 32; i++)
            {
                GetConnection<object>(name: $"In{i}");
            }
            GetConnections<List<object>>(name: "Out");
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
                    if (kv.Value != null)
                        connectedType = kv.Value;
                }
            }

            var sharedType = connectedType ?? typeof(object);
            var listType = typeof(List<>).MakeGenericType(sharedType);

            int totalIn;
            if (connectedSet.Count == 0)
            {
                totalIn = 1; // show In0 only
            }
            else
            {
                var maxConnected = connectedSet.Max;
                totalIn = maxConnected + 2; // max connected + 1 pending
            }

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

            yield return new PortData
            {
                PortName = "Out",
                PortIndex = 0,
                Direction = PortDirection.Output,
                Capacity = PortCapacity.Multi,
                PortType = listType
            };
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
                var connectedSet = new SortedSet<int>();
                for (int i = 0; i < 32; i++)
                {
                    var conn = GetConnection<object>(name: $"In{i}");
                    if (conn.Connected)
                        connectedSet.Add(i);
                }

                var result = new List<object>();
                foreach (var idx in connectedSet.OrderBy(x => x))
                {
                    var conn = GetConnection<object>(name: $"In{idx}");
                    if (conn.Connected)
                        result.Add(conn.Value);
                }

                return result;
            }

            return GetDefaultPortValue(portName, portIndex);
        }
    }
}
