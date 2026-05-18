using System;
using System.Threading.Tasks;
using AdventureGraph.Shared.Nodes.Core;

namespace AdventureGraph.Shared.Nodes
{
    public class WhileNode : Node, IExecutionNode
    {
        [In] public Connection<Execution> Execute => GetConnection<Execution>();
        [In] public Connection<bool> Condition => GetConnection<bool>();
        [Outs] public Connections<Execution> LoopBody => GetConnections<Execution>();
        [Outs] public Connections<Execution> OnFinish => GetConnections<Execution>();

        public override string DefaultTitle => "While";

        public async Task OnExecuteAsync(GraphExecutionContext context)
        {
            int iteration = 0;
            int maxIterations = 1000;

            while (iteration < maxIterations && Condition.Value && LoopBody.Connected)
            {
                iteration++;
                await LoopBody.Execute();
            }

            if (iteration >= maxIterations)
            {
                Console.WriteLine($"[Graph] WhileNode({Entity?.Id}) exceeded max iterations ({maxIterations})");
            }

            await OnFinish.Execute();
        }

        public override object GetValue(GraphExecutionContext context, string portName, int portIndex)
        {
            return GetDefaultPortValue(portName, portIndex);
        }
    }
}
