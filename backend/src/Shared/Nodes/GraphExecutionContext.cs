using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using AdventureGraph.Shared.Nodes.Core;

namespace AdventureGraph.Shared.Nodes
{
    public class GraphExecutionContext
    {
        public Models.Graph.GraphSetting GraphSetting { get; set; }
        public Models.Project.ProjectData ProjectData { get; set; }
        public Models.Project.ProjectSettings ProjectSettings { get; set; }
        public CancellationToken CancellationToken { get; set; }

        public Dictionary<string, object> PortValues { get; set; } = new Dictionary<string, object>();
        public Dictionary<string, object> Variables { get; set; } = new Dictionary<string, object>();
        public IServiceProvider ServiceProvider { get; set; }

        public object LlmClient { get; set; }
        public object CharacterService { get; set; }
        public object ProjectService { get; set; }
        public string ProjectName { get; set; }

        public Func<string, object, CancellationToken, Task> OnStream { get; set; }

        public async Task StreamAsync(string type, object data)
        {
            if (OnStream != null)
                await OnStream(type, data, CancellationToken);
        }

        /// <summary>
        /// Creates a child node under the given parent. Set by the execution host.
        /// Returns the new node's ID. Also updates ProjectData.ProjectActiveNodeId.
        /// </summary>
        public Func<string, string, CancellationToken, Task<string>> CreateChildNodeAsync { get; set; }

        /// <summary>
        /// Appends a message to the given node. Set by the execution host.
        /// Parameters: (projectName, nodeId, role, content, ct).
        /// </summary>
        public Func<string, string, string, string, CancellationToken, Task> AppendMessageAsync { get; set; }

        /// <summary>
        /// Appends a character message to the given node. Set by the execution host.
        /// Parameters: (projectName, nodeId, role, content, characterId, ct).
        /// </summary>
        public Func<string, string, string, string, string, CancellationToken, Task> AppendCharacterAsync { get; set; }

        /// <summary>
        /// Saves a bubble to the given node. Set by the execution host.
        /// Parameters: (projectName, nodeId, bubbleId, name, role, content, ct).
        /// </summary>
        public Func<string, string, string, string, Role, string, CancellationToken, Task> SaveBubbleAsync { get; set; }

        /// <summary>
        /// Graph Execution Runtime:
        /// Tries to get a project-level property override value for the given node and attribute.
        /// Checks GraphParameterValues for project-level overrides.
        /// Returns true if an override exists, false otherwise.
        /// </summary>
        public bool TryGetPropertyOverride(string nodeId, string attrName, out object value)
        {
            value = null;
            var key = $"{nodeId}|{attrName}";
            if (ProjectSettings?.GraphParameterValues != null &&
                ProjectSettings.GraphParameterValues.TryGetValue(key, out value))
                return true;
            return false;
        }
    }
}
