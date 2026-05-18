using System;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Threading.Tasks;
using AdventureGraph.Shared.Nodes.Core;

namespace AdventureGraph.Shared.Nodes
{
    public class DebugNode : Node, IExecutionNode
    {
        [In] public Connection<Execution> In => GetConnection<Execution>();
        [In] public Connection<object> Target => GetConnection<object>();
        [Property] public Property<string> Info => GetProperty<string>();
        [Outs] public Connections<Execution> Out => GetConnections<Execution>();

        public override string DefaultTitle => "Debug";

        public async Task OnExecuteAsync(GraphExecutionContext context)
        {
            Console.WriteLine($"[DebugNode.OnExecuteAsync] {Entity?.Id} Info.Value='{Info.Value}' Target.Connected={Target.Connected}");
            var info = Info.Value ?? "";
            object targetJson = null;
            if (Target.Connected)
            {
                Console.WriteLine($"[DebugNode.OnExecuteAsync] {Entity?.Id} Target is connected, reading Target.Value...");
            }
            if (Target.Connected && Target.Value != null)
            {
                try
                {
                    targetJson = JsonSerializer.SerializeToElement(Target.Value, new JsonSerializerOptions
                    {
                        WriteIndented = true,
                        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
                    });
                }
                catch (Exception ex)
                {
                    targetJson = $"[Serialize Error: {ex.Message}]";
                }
            }

            await context.StreamAsync("debug_modal", new
            {
                nodeId = Entity?.Id,
                nodeType = Type,
                info,
                targetJson
            });

            await Out.Execute();
        }

        public override object GetValue(GraphExecutionContext context, string portName, int portIndex)
        {
            return GetDefaultPortValue(portName, portIndex);
        }
    }
}
