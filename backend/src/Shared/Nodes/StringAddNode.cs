using System;
using AdventureGraph.Shared.Nodes.Core;

namespace AdventureGraph.Shared.Nodes
{
    public class StringAddNode : Node
    {
        [Property] public Property<string> In0 => GetProperty<string>();
        [Property] public Property<string> In1 => GetProperty<string>();
        [Outs] public Connections<string> Out => GetConnections<string>();

        public override string DefaultTitle => "String Add";

        public override object GetValue(GraphExecutionContext context, string portName, int portIndex)
        {
            if (portName == "Out")
                return (In0.Value ?? "") + (In1.Value ?? "");
            return GetDefaultPortValue(portName, portIndex);
        }
    }
}
