using System;
using System.Collections.Generic;
using System.Linq;
using AdventureGraph.Shared.Models.Common;
using AdventureGraph.Shared.Nodes.Core;
using CharacterModel = AdventureGraph.Shared.Models.Character.Character;
using CharacterNodeModel = AdventureGraph.Shared.Models.Character.CharacterNode;

namespace AdventureGraph.Shared.Nodes
{
    public class CharacterContextNode : Node
    {
        [In] public Connection<CharacterModel> Character => GetConnection<CharacterModel>();
        [Out] public Connection<List<Message>> Messages => GetConnection<List<Message>>();

        public override string DefaultTitle => "Character Context";

        public override object GetValue(GraphExecutionContext context, string portName, int portIndex)
        {
            if (portName == "Messages")
            {
                var character = Character.Value;
                if (character == null)
                {
                    Console.WriteLine($"[CharacterContextNode] Character is null");
                    return null;
                }

                var messages = GetCharacterContextMessages(character);
                Console.WriteLine($"[CharacterContextNode] Returning {messages.Count} messages for character '{character.Name}'");
                return messages;
            }
            return GetDefaultPortValue(portName, portIndex);
        }

        private static string? GetRootNodeId(CharacterModel character)
        {
            if (character.Nodes == null || character.Nodes.Count == 0) return null;
            var root = character.Nodes.Values.FirstOrDefault(n => string.IsNullOrEmpty(n.ParentId));
            return root?.Id;
        }

        private static List<Message> GetCharacterContextMessages(CharacterModel character)
        {
            if (character == null || character.Nodes == null)
                return new List<Message>();

            var currentId = GetRootNodeId(character);
            if (string.IsNullOrEmpty(currentId))
                return new List<Message>();

            // Walk ancestor chain from active node to root
            var path = new List<CharacterNodeModel>();
            while (!string.IsNullOrEmpty(currentId) && character.Nodes.TryGetValue(currentId, out var current))
            {
                path.Insert(0, current);
                currentId = current.ParentId;
            }

            var messages = new List<Message>();
            foreach (var node in path)
            {
                if (!string.IsNullOrEmpty(node.UserMessage))
                {
                    messages.Add(new Message
                    {
                        Id = node.Id + "-user",
                        Role = "user",
                        Content = node.UserMessage
                    });
                }
                if (node.Messages != null)
                {
                    foreach (var msg in node.Messages)
                    {
                        messages.Add(msg);
                    }
                }
            }

            return messages;
        }
    }
}
