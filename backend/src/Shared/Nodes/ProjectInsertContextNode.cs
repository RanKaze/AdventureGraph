using System;
using System.Threading.Tasks;
using AdventureGraph.Shared.Nodes.Core;

namespace AdventureGraph.Shared.Nodes
{
    public class ProjectInsertContextNode : Node, IExecutionNode
    {
        [In] public Connection<Execution> In => GetConnection<Execution>();
        [Outs] public Connections<Execution> Out => GetConnections<Execution>();

        public override string DefaultTitle => "Project Insert Context";

        public async Task OnExecuteAsync(GraphExecutionContext ctx)
        {
            Console.WriteLine($"[ProjectInsertContext] === START");
            if (ctx.CreateChildNodeAsync == null
                || ctx.ProjectData == null || string.IsNullOrEmpty(ctx.ProjectData.ProjectActiveNodeId))
            {
                Console.WriteLine($"[ProjectInsertContext] FAIL: missing services or activeNodeId");
                return;
            }

            var projectName = ctx.Variables.TryGetValue("project_name", out var pn) ? pn?.ToString() ?? "" : "";
            Console.WriteLine($"[ProjectInsertContext] projectName={projectName} activeNodeId={ctx.ProjectData.ProjectActiveNodeId}");

            if (string.IsNullOrEmpty(projectName))
            {
                Console.WriteLine($"[ProjectInsertContext] FAIL: no projectName");
                return;
            }

            var newId = await ctx.CreateChildNodeAsync(projectName, ctx.ProjectData.ProjectActiveNodeId, ctx.CancellationToken);
            Console.WriteLine($"[ProjectInsertContext] CreateChildNode â†?newId={newId}");

            // Notify frontend to refresh project data immediately
            await ctx.StreamAsync("project_updated", new { nodeId = Entity?.Id, newNodeId = newId });

            await Out.Execute();
            Console.WriteLine($"[ProjectInsertContext] === DONE");
        }

        public override object GetValue(GraphExecutionContext context, string portName, int portIndex)
        {
            return GetDefaultPortValue(portName, portIndex);
        }
    }
}
