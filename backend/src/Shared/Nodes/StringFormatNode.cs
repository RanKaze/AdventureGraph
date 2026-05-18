using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using AdventureGraph.Shared.Nodes.Core;

namespace AdventureGraph.Shared.Nodes
{
    public class StringFormatNode : Node
    {
        [Property] public Property<string> Format => GetProperty<string>();
        [Outs] public Connections<string> Out => GetConnections<string>();

        public override string DefaultTitle => "String Format";

        public override void PrepareDynamicConnections()
        {
            var format = Format.Value ?? "";
            var matches = Regex.Matches(format, @"\{(\d+)\}");
            var seen = new HashSet<int>();
            foreach (Match m in matches)
            {
                if (int.TryParse(m.Groups[1].Value, out var idx) && seen.Add(idx))
                {
                    GetConnection<object>(name: $"Arg{idx}");
                }
            }
        }

        public override IEnumerable<PortData> GetDynamicPorts(Dictionary<string, Type> connectionTypeMapping)
        {
            var format = Format.Value ?? "";
            var matches = Regex.Matches(format, @"\{(\d+)\}");
            var seen = new HashSet<int>();
            foreach (Match m in matches)
            {
                if (int.TryParse(m.Groups[1].Value, out var idx) && seen.Add(idx))
                {
                    // Use the actual connected upstream type if available, so the
                    // frontend type-checking allows e.g. int -> Arg0 connections.
                    var portType = connectionTypeMapping.TryGetValue($"Arg{idx}", out var mappedType)
                        ? mappedType
                        : typeof(string);
                    yield return new PortData
                    {
                        PortName = $"Arg{idx}",
                        PortIndex = idx,
                        Direction = PortDirection.Input,
                        Capacity = PortCapacity.Single,
                        PortType = portType
                    };
                }
            }
        }

        private string ComputeFormattedString()
        {
            var format = Format.Value ?? "";
            var matches = Regex.Matches(format, @"\{(\d+)\}");
            var maxIdx = -1;
            var seen = new HashSet<int>();
            foreach (Match m in matches)
            {
                if (int.TryParse(m.Groups[1].Value, out var idx))
                {
                    seen.Add(idx);
                    if (idx > maxIdx) maxIdx = idx;
                }
            }

            var args = new object[maxIdx + 1];
            for (int i = 0; i <= maxIdx; i++)
            {
                var conn = GetConnection<object>(name: $"Arg{i}");
                var val = seen.Contains(i) && conn.Connected ? conn.Value : null;
                args[i] = val ?? $"{{{i}}}";
            }

            return string.Format(format, args);
        }

        public override object GetValue(GraphExecutionContext context, string portName, int portIndex)
        {
            if (portName.StartsWith("Arg") && int.TryParse(portName.Substring(3), out var idx))
            {
                return GetConnection<object>(name: portName).Value;
            }
            if (portName == "Out")
            {
                return ComputeFormattedString();
            }
            return GetDefaultPortValue(portName, portIndex);
        }
    }
}
