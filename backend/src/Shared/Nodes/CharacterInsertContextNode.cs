using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using AdventureGraph.Shared.Models.Character;
using AdventureGraph.Shared.Models.Common;
using AdventureGraph.Shared.Nodes.Core;

namespace AdventureGraph.Shared.Nodes
{
    public class CharacterInsertContextNode : Node, IExecutionNode
    {
        [In] public Connection<Execution> In => GetConnection<Execution>();
        [Property] public Property<Character> Character => GetProperty<Character>();
        [In] public Connection<string> CurrId => GetConnection<string>();
        [Out] public Connection<string> NextId => GetConnection<string>();
        [Outs] public Connections<Execution> Out => GetConnections<Execution>();

        private string _nextId;

        public override string DefaultTitle => "Character Insert Context";

        public async Task OnExecuteAsync(GraphExecutionContext context)
        {
            var character = Character.Value;
            var currId = CurrId.Value;

            if (character == null)
            {
                Console.WriteLine($"[CharacterInsertContextNode] {Entity?.Id} Character is null, skipping.");
                await Out.Execute();
                return;
            }

            // Default to character's active node if CurrId not provided
            if (string.IsNullOrEmpty(currId))
            {
                currId = character.CharacterActiveNodeId;
            }

            // Fallback to root node
            if (string.IsNullOrEmpty(currId) && character.Nodes != null)
            {
                var root = character.Nodes.Values.FirstOrDefault(n => string.IsNullOrEmpty(n.ParentId));
                currId = root?.Id;
            }

            if (string.IsNullOrEmpty(currId))
            {
                Console.WriteLine($"[CharacterInsertContextNode] {Entity?.Id} No valid CurrId, skipping.");
                await Out.Execute();
                return;
            }

            // Create new node under currId
            var createMethod = context.CharacterService?.GetType().GetMethod("CreateNode", new[] { typeof(string), typeof(string) });
            if (createMethod == null)
            {
                Console.WriteLine($"[CharacterInsertContextNode] {Entity?.Id} CreateNode method not found on CharacterService.");
                await Out.Execute();
                return;
            }

            var task = (System.Threading.Tasks.Task)createMethod.Invoke(context.CharacterService, new object[] { character.Id, currId });
            task.GetAwaiter().GetResult();
            var resultProp = task.GetType().GetProperty("Result");
            var updatedCharacter = resultProp?.GetValue(task) as Character;

            if (updatedCharacter?.Nodes == null)
            {
                Console.WriteLine($"[CharacterInsertContextNode] {Entity?.Id} Failed to create node or no nodes found.");
                await Out.Execute();
                return;
            }

            // Find the newly created node (latest created under currId)
            var newNode = updatedCharacter.Nodes.Values
                .Where(n => n.ParentId == currId)
                .OrderByDescending(n => n.CreatedAt)
                .FirstOrDefault();

            if (newNode == null)
            {
                Console.WriteLine($"[CharacterInsertContextNode] {Entity?.Id} Could not find newly created node under {currId}.");
                await Out.Execute();
                return;
            }

            _nextId = newNode.Id;
            Console.WriteLine($"[CharacterInsertContextNode] {Entity?.Id} Created node {newNode.Id} under {currId}.");

            // Copy context messages from root to currId into new node
            var contextMessages = GetContextMessages(updatedCharacter, currId);
            if (contextMessages.Count > 0)
            {
                var appendMethod = context.CharacterService?.GetType().GetMethod("AppendMessageToNode", new[] { typeof(string), typeof(string), typeof(string), typeof(string), typeof(string) });
                if (appendMethod != null)
                {
                    foreach (var msg in contextMessages)
                    {
                        var appendTask = (System.Threading.Tasks.Task)appendMethod.Invoke(context.CharacterService, new object[] {
                            character.Id, newNode.Id, msg.Role, msg.Content, msg.Reasoning
                        });
                        appendTask.GetAwaiter().GetResult();
                    }
                    Console.WriteLine($"[CharacterInsertContextNode] {Entity?.Id} Copied {contextMessages.Count} messages to {newNode.Id}.");
                }
            }

            await Out.Execute();
        }

        public override object GetValue(GraphExecutionContext context, string portName, int portIndex)
        {
            if (portName == "NextId")
            {
                Console.WriteLine($"[CharacterInsertContextNode] {Entity?.Id} GetValue(NextId) => {_nextId ?? "null"}");
                return _nextId;
            }
            return GetDefaultPortValue(portName, portIndex);
        }

        private static List<Message> GetContextMessages(Character character, string targetNodeId)
        {
            var messages = new List<Message>();
            var path = new List<string>();

            // Build path from root to target
            var current = targetNodeId;
            while (!string.IsNullOrEmpty(current))
            {
                path.Insert(0, current);
                if (character.Nodes?.TryGetValue(current, out var node) == true)
                    current = node.ParentId;
                else
                    break;
            }

            foreach (var nodeId in path)
            {
                if (character.Nodes?.TryGetValue(nodeId, out var node) != true) continue;

                if (!string.IsNullOrEmpty(node.UserMessage))
                {
                    messages.Add(new Message
                    {
                        Id = Guid.NewGuid().ToString("N").Substring(0, 8),
                        Role = "user",
                        Content = node.UserMessage
                    });
                }

                if (node.Messages != null)
                {
                    foreach (var msg in node.Messages)
                    {
                        messages.Add(new Message
                        {
                            Id = Guid.NewGuid().ToString("N").Substring(0, 8),
                            Role = msg.Role,
                            Content = msg.Content,
                            Reasoning = msg.Reasoning
                        });
                    }
                }
            }

            return messages;
        }
    }
}
