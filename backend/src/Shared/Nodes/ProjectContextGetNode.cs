using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using AdventureGraph.Shared.Nodes.Core;

namespace AdventureGraph.Shared.Nodes
{
    public class ProjectContextGetNode : Node, IExecutionNode
    {
        [In] public Connection<Execution> In => GetConnection<Execution>();
        [Property] public Property<string> ContextName => GetProperty<string>();
        [Out] public Connection<string> Value => GetConnection<string>();
        [Outs] public Connections<Execution> Out => GetConnections<Execution>();

        private string _cachedValue;

        public override string DefaultTitle => "Project Context Get";

        public async Task OnExecuteAsync(GraphExecutionContext context)
        {
            var contextName = ContextName.Value;
            _cachedValue = GetMergedContextValue(context, contextName);
            Console.WriteLine($"[ProjectContextGetNode] {Entity?.Id} ContextName='{contextName}' => '{_cachedValue ?? "null"}'");
            await Out.Execute();
        }

        public override object GetValue(GraphExecutionContext context, string portName, int portIndex)
        {
            if (portName == "Value")
                return _cachedValue;
            return GetDefaultPortValue(portName, portIndex);
        }

        private static string GetMergedContextValue(GraphExecutionContext context, string contextName)
        {
            if (string.IsNullOrEmpty(contextName))
                return null;

            var projectData = context.ProjectData;
            if (projectData?.Nodes == null)
                return null;

            var activeNodeId = projectData.ProjectActiveNodeId;
            if (string.IsNullOrEmpty(activeNodeId) || !projectData.Nodes.ContainsKey(activeNodeId))
                return null;

            // Build path from root to active node
            var path = new List<string>();
            var current = activeNodeId;
            while (!string.IsNullOrEmpty(current))
            {
                path.Insert(0, current);
                if (projectData.Nodes.TryGetValue(current, out var node))
                    current = node.ParentId;
                else
                    break;
            }

            string result = null;
            foreach (var nodeId in path)
            {
                if (projectData.Nodes.TryGetValue(nodeId, out var node) &&
                    node.Contexts != null &&
                    node.Contexts.TryGetValue(contextName, out var val))
                {
                    result = val;
                }
            }
            return result;
        }
    }
}
