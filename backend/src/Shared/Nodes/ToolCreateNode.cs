using AdventureGraph.Shared.Models.Common;
using AdventureGraph.Shared.Nodes.Core;

namespace AdventureGraph.Shared.Nodes
{
    public class ToolCreateNode : Node
    {
        [Property] public Property<string> Name => GetProperty<string>();
        [Property] public Property<string> Description => GetProperty<string>();
        [Out] public Connection<Tool> Out => GetConnection<Tool>();

        public override string DefaultTitle => "Tool Create";

        public override object GetValue(GraphExecutionContext context, string portName, int portIndex)
        {
            if (portName == "Out")
            {
                return new Tool
                {
                    Name = Name.Value ?? "",
                    Description = Description.Value ?? ""
                };
            }
            return GetDefaultPortValue(portName, portIndex);
        }
    }
}
