using System.Threading.Tasks;
using AdventureGraph.Shared.Nodes.Core;

namespace AdventureGraph.Shared.Nodes
{
    public class OnExecuteNode : Node, IExecutionNode
    {
        [Outs] public Connections<Execution> Execute => GetConnections<Execution>();

        public override string DefaultTitle => "On Execute";

        public async Task OnExecuteAsync(GraphExecutionContext context)
        {
            await Execute.Execute();
        }

        public override object GetValue(GraphExecutionContext context, string portName, int portIndex)
        {
            return GetDefaultPortValue(portName, portIndex);
        }
    }
}
