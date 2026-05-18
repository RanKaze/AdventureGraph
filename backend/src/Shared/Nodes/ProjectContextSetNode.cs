using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using AdventureGraph.Shared.Models.Project;
using AdventureGraph.Shared.Nodes.Core;

namespace AdventureGraph.Shared.Nodes
{
    public class ProjectContextSetNode : Node, IExecutionNode
    {
        [In] public Connection<Execution> In => GetConnection<Execution>();
        [Property] public Property<string> ContextName => GetProperty<string>();
        [Property] public Property<string> Value => GetProperty<string>();
        [Outs] public Connections<Execution> Out => GetConnections<Execution>();

        public override string DefaultTitle => "Project Context Set";

        public override object GetValue(GraphExecutionContext context, string portName, int portIndex)
        {
            return GetDefaultPortValue(portName, portIndex);
        }

        public async Task OnExecuteAsync(GraphExecutionContext context)
        {
            var contextName = ContextName.Value;
            var value = Value.Value;

            var projectData = context.ProjectData;
            if (projectData?.Nodes == null)
            {
                await context.StreamAsync("error", new { error = "Project data not available" });
                await Out.Execute();
                return;
            }

            var activeNodeId = projectData.ProjectActiveNodeId;
            if (string.IsNullOrEmpty(activeNodeId) || !projectData.Nodes.ContainsKey(activeNodeId))
            {
                await context.StreamAsync("error", new { error = "Active node not found" });
                await Out.Execute();
                return;
            }

            var node = projectData.Nodes[activeNodeId];
            if (string.IsNullOrEmpty(node.ParentId))
            {
                await context.StreamAsync("error", new { error = "Cannot set context on root node" });
                await Out.Execute();
                return;
            }

            node.Contexts ??= new Dictionary<string, string>();
            node.Contexts[contextName] = value;

            Console.WriteLine($"[ProjectContextSetNode] {Entity?.Id} Set '{contextName}' = '{value}' on node {activeNodeId}");

            // Save project
            if (context.ProjectService != null && !string.IsNullOrEmpty(context.ProjectName))
            {
                var saveMethod = context.ProjectService.GetType().GetMethod("SaveProject", new[] { typeof(string), typeof(ProjectData) });
                if (saveMethod != null)
                {
                    var task = (System.Threading.Tasks.Task)saveMethod.Invoke(context.ProjectService, new object[] { context.ProjectName, projectData });
                    await task;
                }
            }

            await Out.Execute();
        }
    }
}
