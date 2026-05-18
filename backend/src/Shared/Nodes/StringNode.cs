using System;
using AdventureGraph.Shared.Nodes.Core;

namespace AdventureGraph.Shared.Nodes
{
    public class StringNode : Node
    {
        [Property] public Property<string> Data => GetProperty<string>();
        [Outs] public Connections<string> Out => GetConnections<string>();

        public override string DefaultTitle => "String";

        public override object GetValue(GraphExecutionContext context, string portName, int portIndex)
        {
            if (portName == "Out")
                return Data.Value;
            return GetDefaultPortValue(portName, portIndex);
        }
    }
}
