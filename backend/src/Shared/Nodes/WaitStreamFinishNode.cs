using System;
using System.Threading.Tasks;
using AdventureGraph.Shared.Nodes.Core;

namespace AdventureGraph.Shared.Nodes
{
    /// <summary>
    /// Waits for the connected StreamHandle to finish before executing downstream nodes.
    /// Use this when you need to ensure a CharacterChatNode (or any streaming node)
    /// has completed its output before continuing the graph execution.
    /// </summary>
    public class WaitStreamFinishNode : Node, IExecutionNode
    {
        [In] public Connection<Execution> In => GetConnection<Execution>();
        [In] public Connection<StreamHandle> Stream => GetConnection<StreamHandle>();
        [Outs] public Connections<Execution> Out => GetConnections<Execution>();

        public override string DefaultTitle => "Wait Stream Finish";

        public async Task OnExecuteAsync(GraphExecutionContext ctx)
        {
            Console.WriteLine($"[WaitStreamFinishNode] == START executing, nodeId={Entity?.Id}");

            var streamHandle = Stream.Value;
            if (streamHandle != null && !streamHandle.Finished)
            {
                Console.WriteLine($"[WaitStreamFinishNode] Waiting for stream to finish...");
                var tcs = new TaskCompletionSource();
                streamHandle.Subscribe(
                    onStream: _ => { /* no-op: we only care about finish */ },
                    onFinish: () =>
                    {
                        Console.WriteLine($"[WaitStreamFinishNode] Stream finished.");
                        tcs.TrySetResult();
                        return Task.CompletedTask;
                    }
                );
                await tcs.Task;
            }
            else
            {
                Console.WriteLine($"[WaitStreamFinishNode] No active stream or already finished.");
            }

            await Out.Execute();
            Console.WriteLine($"[WaitStreamFinishNode] == END executing");
        }

        public override object GetValue(GraphExecutionContext context, string portName, int portIndex)
        {
            return GetDefaultPortValue(portName, portIndex);
        }
    }
}
