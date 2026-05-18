using AdventureGraph.Shared.Models.Common;
using AdventureGraph.Shared.Nodes.Core;

namespace AdventureGraph.Shared.Nodes
{
    public class MessageCreateNode : Node
    {
        [Property] public Property<Role> Role => GetProperty<Role>();
        [Property] public Property<string> Content => GetProperty<string>();
        [Outs] public Connections<Message> Out => GetConnections<Message>();

        public override string DefaultTitle => "Message Create";

        public override object GetValue(GraphExecutionContext context, string portName, int portIndex)
        {
            if (portName == "Out")
            {
                return new Message
                {
                    Role = Role.Value.ToString().ToLower(),
                    Content = Content.Value ?? ""
                };
            }
            return GetDefaultPortValue(portName, portIndex);
        }
    }
}
