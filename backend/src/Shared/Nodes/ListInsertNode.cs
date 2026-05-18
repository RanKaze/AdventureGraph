using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using AdventureGraph.Shared.Nodes.Core;

namespace AdventureGraph.Shared.Nodes
{
    public class ListInsertNode : Node
    {
        [Property] public Property<int> InsertIndex => GetProperty<int>();

        public override string DefaultTitle => "List Insert";

        public override void PrepareDynamicConnections()
        {
            GetConnection<object>(name: "List");
            GetConnection<object>(name: "Item");
            GetConnections<List<object>>(name: "Out");
        }

        public override IEnumerable<PortData> GetDynamicPorts(Dictionary<string, Type> connectionTypeMapping)
        {
            var listConnected = connectionTypeMapping.TryGetValue("List", out var listConnType);
            var itemConnected = connectionTypeMapping.TryGetValue("Item", out var itemConnType);

            Type itemType = null;

            if (listConnected && listConnType != null)
            {
                itemType = ExtractElementType(listConnType);
            }

            if (itemConnected && itemConnType != null)
            {
                // If both connected: Item port determines the element type
                itemType = itemConnType;
            }

            itemType ??= typeof(object);
            var listType = typeof(List<>).MakeGenericType(itemType);

            yield return new PortData
            {
                PortName = "List",
                PortIndex = 0,
                Direction = PortDirection.Input,
                Capacity = PortCapacity.Single,
                PortType = listType
            };

            yield return new PortData
            {
                PortName = "Item",
                PortIndex = 1,
                Direction = PortDirection.Input,
                Capacity = PortCapacity.Single,
                PortType = itemType
            };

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
            if (portName == "List")
                return GetConnection<object>(name: "List").Value;
            if (portName == "Item")
                return GetConnection<object>(name: "Item").Value;
            if (portName == "Out")
            {
                var insertIndex = InsertIndex.Value;

                var listConn = GetConnection<object>(name: "List");
                var sourceList = listConn.Connected ? listConn.Value : null;

                var targetList = new List<object>();
                if (sourceList is IList existingList)
                {
                    foreach (var x in existingList)
                        targetList.Add(x);
                }

                var itemConn = GetConnection<object>(name: "Item");
                if (itemConn.Connected)
                {
                    var item = itemConn.Value;
                    var pos = insertIndex;
                    if (pos < 0) pos = Math.Max(0, targetList.Count + 1 + pos);
                    pos = Math.Min(pos, targetList.Count);
                    targetList.Insert(pos, item);
                }

                return targetList;
            }
            return GetDefaultPortValue(portName, portIndex);
        }

        private static Type ExtractElementType(Type type)
        {
            if (type.IsGenericType)
            {
                var gd = type.GetGenericTypeDefinition();
                if (gd == typeof(List<>) || gd == typeof(IList<>) || gd == typeof(ICollection<>) || gd == typeof(IEnumerable<>))
                    return type.GetGenericArguments()[0];
            }
            foreach (var iface in type.GetInterfaces())
            {
                if (iface.IsGenericType)
                {
                    var gd = iface.GetGenericTypeDefinition();
                    if (gd == typeof(IList<>) || gd == typeof(IEnumerable<>))
                        return iface.GetGenericArguments()[0];
                }
            }
            return typeof(object);
        }
    }
}
