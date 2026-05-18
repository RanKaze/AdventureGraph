using System;
using System.Collections.Generic;
using System.Linq;
using AdventureGraph.Shared.Models.Common;
using AdventureGraph.Shared.Models.Project;
using AdventureGraph.Shared.Nodes.Core;

namespace AdventureGraph.Shared.Nodes
{
    public class ProjectContextNode : Node
    {
        [Outs] public Connections<List<Message>> Messages => GetConnections<List<Message>>();

        public override string DefaultTitle => "Project Context";

        public override object GetValue(GraphExecutionContext graphCtx, string portName, int portIndex)
        {
            if (portName != "Messages")
                return GetDefaultPortValue(portName, portIndex);

            var result = new List<Message>();
            var data = graphCtx.ProjectData;
            if (data?.Nodes == null || string.IsNullOrEmpty(data.ProjectActiveNodeId) || !data.Nodes.ContainsKey(data.ProjectActiveNodeId))
            {
                return result;
            }

            var path = new List<TreeNode>();
            TreeNode current = data.Nodes[data.ProjectActiveNodeId];
            while (current != null)
            {
                path.Insert(0, current);
                current = !string.IsNullOrEmpty(current.ParentId) && data.Nodes.ContainsKey(current.ParentId)
                    ? data.Nodes[current.ParentId] : null;
            }

            foreach (var node in path)
            {
                if (!string.IsNullOrEmpty(node.UserMessage))
                    result.Add(new Message { Role = "user", Content = node.UserMessage });
                if (node.Messages != null)
                {
                    foreach (var msg in node.Messages)
                    {
                        var content = msg.Content ?? "";
                        if (msg.Blocks != null && msg.Blocks.Count > 0)
                            content = string.Join("", msg.Blocks.Select(b => b.Modify?.Content ?? b.Text ?? ""));
                        result.Add(new Message
                        {
                            Id = msg.Id,
                            Role = msg.Role?.ToLower(),
                            Content = content,
                            Reasoning = msg.Reasoning,
                            CharacterId = msg.CharacterId
                        });
                    }
                }
            }

            return result;
        }
    }
}
