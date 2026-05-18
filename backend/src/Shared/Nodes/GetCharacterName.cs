using AdventureGraph.Shared.Models.Character;
using AdventureGraph.Shared.Nodes.Core;

namespace AdventureGraph.Shared.Nodes
{
    public class GetCharacterName : Node
    {
        [In] public Connection<Character> Character => GetConnection<Character>();
        [Outs] public Connections<string> Name => GetConnections<string>();

        public override string DefaultTitle => "Get Character Name";

        public override object GetValue(GraphExecutionContext context, string portName, int portIndex)
        {
            if (portName == "Name")
            {
                return Character.Value?.Name ?? "";
            }
            return GetDefaultPortValue(portName, portIndex);
        }
    }
}
